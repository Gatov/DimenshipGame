using System.Text.Json;
using System.Text.RegularExpressions;
using Dimenship.Core.Content.Json;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Content;

/// <summary>
/// Reads a content tree into a catalog and its scenarios.
/// <para>
/// Two phases, and the second is the point. <b>Parse</b> turns each file into records: malformed
/// JSON, an unknown field, a fractional number and an unknown enum name are all errors here.
/// <b>Link</b> resolves every id against every other file and checks every invariant.
/// </para>
/// <para>
/// Errors are <b>collected, not thrown on the first one</b>. A content author fixing eleven
/// dangling item ids should see eleven messages, not eleven runs. That is the difference between
/// this and the engine constructor, which still throws — a constructor is meeting a programmer,
/// and an exception is the right shape for a programmer error.
/// </para>
/// </summary>
public sealed class JsonContentSource : IContentSource
{
    public const string ManifestPath = "manifest.json";

    /// <summary>
    /// The catalog files that must be listed and must exist. A catalog field with no file is a
    /// field the loader cannot load, so the set is fixed here rather than inferred from whatever
    /// the manifest happens to name.
    /// </summary>
    public static readonly IReadOnlyList<string> RequiredCatalogFiles = new[]
    {
        "items.json",
        "schematics.json",
        "facilities.json",
        "transports.json",
        "storages.json",
        "sinks.json",
        "reactors.json",
        "programs.json",
        "strata.json",
    };

    private static readonly Regex IdPattern = new(ContentCatalog.IdPattern, RegexOptions.Compiled);

    private static readonly IReadOnlyDictionary<string, FacilityType> FacilityTypes =
        new Dictionary<string, FacilityType>
        {
            ["extractor"] = FacilityType.Extractor,
            ["matter_reactor"] = FacilityType.MatterReactor,
            ["factory"] = FacilityType.Factory,
            ["mission_dock"] = FacilityType.MissionDock,
        };

    /// <summary>
    /// A stratum's kind by its JSON name, in <see cref="MissionKind"/>'s declaration order so the
    /// refusal lists them in the order the enum does. A table rather than <c>Enum.TryParse</c>,
    /// for the reason <see cref="FacilityTypes"/> is one: <c>TryParse</c> accepts <c>"42"</c>.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, MissionKind> MissionKinds =
        new Dictionary<string, MissionKind>
        {
            ["mining"] = MissionKind.Mining,
            ["scavenging"] = MissionKind.Scavenging,
            ["investigation"] = MissionKind.Investigation,
        };

    /// <summary>
    /// What a <c>when</c> or an <c>if</c> may test, by its JSON name, for the reason
    /// <see cref="FacilityTypes"/> is a table. Private to the loader as <see cref="ProgramGet"/> is, because
    /// the tree holds one record per kind of condition.
    /// </summary>
    private enum ProgramTest
    {
        RoomIsEmpty,
        TotalNeededFitsRoom,
        StockIsOrdered,
        Need,
        Stock,
    }

    private static readonly IReadOnlyDictionary<string, ProgramTest> ProgramTests =
        new Dictionary<string, ProgramTest>
        {
            ["room_is_empty"] = ProgramTest.RoomIsEmpty,
            ["total_needed_fits_room"] = ProgramTest.TotalNeededFitsRoom,
            ["stock_is_ordered"] = ProgramTest.StockIsOrdered,
            ["need"] = ProgramTest.Need,
            ["stock"] = ProgramTest.Stock,
        };

    /// <summary>What a <c>make</c> makes, private for the reason <see cref="ProgramGet"/> is.</summary>
    private enum ProgramMake
    {
        Recipe,
        OrderedStock,
    }

    private static readonly IReadOnlyDictionary<string, ProgramMake> ProgramMakes =
        new Dictionary<string, ProgramMake>
        {
            ["recipe"] = ProgramMake.Recipe,
            ["ordered_stock"] = ProgramMake.OrderedStock,
        };

    /// <summary>How much a <c>make</c> makes at a time: all that fits, or a batch of <c>runs</c>.</summary>
    private enum ProgramAmount
    {
        Fill,
        Batch,
    }

    private static readonly IReadOnlyDictionary<string, ProgramAmount> ProgramAmounts =
        new Dictionary<string, ProgramAmount>
        {
            ["fill"] = ProgramAmount.Fill,
            ["batch"] = ProgramAmount.Batch,
        };

    /// <summary>
    /// What a <c>get</c> may name. An enum private to the loader, because the tree holds one record
    /// per word (<see cref="GetBatchStep"/>, <see cref="GetTotalNeededStep"/>) and this only lets
    /// <see cref="Named{T}"/> refuse an unknown word with the known ones listed, as every other table does.
    /// </summary>
    private enum ProgramGet
    {
        Batch,
        TotalNeeded,
    }

    private static readonly IReadOnlyDictionary<string, ProgramGet> ProgramGets =
        new Dictionary<string, ProgramGet>
        {
            ["batch"] = ProgramGet.Batch,
            ["total_needed"] = ProgramGet.TotalNeeded,
        };

    private readonly IContentFileSystem _files;

    public JsonContentSource(IContentFileSystem files) => _files = files;

    public ContentLoadResult Load()
    {
        var errors = new List<ContentError>();

        var manifest = Parse(ManifestPath, ContentJsonContext.Default.ManifestFile, errors);
        if (manifest is null)
        {
            return ContentLoadResult.Failed(errors);
        }

        var version = Required(manifest.ContentVersion, ManifestPath, "contentVersion", errors);
        var catalogFiles = ManifestCatalogFiles(manifest, errors);
        var scenarioFiles = manifest.Scenarios ?? Array.Empty<string>();
        if (manifest.Scenarios is null || manifest.Scenarios.Count == 0)
        {
            errors.Add(new ContentError(ManifestPath, "scenarios", "no scenarios are listed."));
        }

        if (errors.Count > 0)
        {
            return ContentLoadResult.Failed(errors);
        }

        // Parse everything before linking anything. Linking against a file that failed to parse
        // reports the same dangling id once per reference, which buries the one error that matters.
        var items = Parse(catalogFiles["items.json"], ContentJsonContext.Default.ItemsFile, errors);
        var schematics = Parse(catalogFiles["schematics.json"], ContentJsonContext.Default.SchematicsFile, errors);
        var facilities = Parse(catalogFiles["facilities.json"], ContentJsonContext.Default.FacilitiesFile, errors);
        var transports = Parse(catalogFiles["transports.json"], ContentJsonContext.Default.TransportsFile, errors);
        var storages = Parse(catalogFiles["storages.json"], ContentJsonContext.Default.StoragesFile, errors);
        var sinks = Parse(catalogFiles["sinks.json"], ContentJsonContext.Default.SinksFile, errors);
        var reactors = Parse(catalogFiles["reactors.json"], ContentJsonContext.Default.ReactorsFile, errors);
        var programs = Parse(catalogFiles["programs.json"], ContentJsonContext.Default.ProgramsFile, errors);
        var strata = Parse(catalogFiles["strata.json"], ContentJsonContext.Default.StrataFile, errors);

        var scenarioSources = new List<(string Path, ScenarioFile File)>();
        foreach (var relative in scenarioFiles)
        {
            var path = $"scenarios/{relative}";
            var parsed = Parse(path, ContentJsonContext.Default.ScenarioFile, errors);
            if (parsed is not null)
            {
                scenarioSources.Add((path, parsed));
            }
        }

        if (errors.Count > 0)
        {
            return ContentLoadResult.Failed(errors);
        }

        var catalog = Link(
            version!, items!, schematics!, facilities!, transports!, storages!, sinks!, reactors!,
            programs!, strata!, catalogFiles, errors);

        var scenarios = LinkScenarios(catalog, scenarioSources, errors);

        return errors.Count > 0
            ? ContentLoadResult.Failed(errors)
            : new ContentLoadResult(catalog, scenarios, errors);
    }

    private IReadOnlyDictionary<string, string> ManifestCatalogFiles(
        ManifestFile manifest, List<ContentError> errors)
    {
        var listed = manifest.Catalog ?? Array.Empty<string>();
        var byName = new Dictionary<string, string>();

        foreach (var relative in listed)
        {
            var name = relative.Split('/')[^1];
            if (!RequiredCatalogFiles.Contains(name))
            {
                errors.Add(new ContentError(
                    ManifestPath, "catalog", $"'{relative}' is not a catalog file this loader reads."));
                continue;
            }

            byName[name] = $"catalog/{relative}";
        }

        foreach (var required in RequiredCatalogFiles)
        {
            if (!byName.ContainsKey(required))
            {
                errors.Add(new ContentError(
                    ManifestPath, "catalog", $"'{required}' is not listed."));
                continue;
            }

            if (!_files.Exists(byName[required]))
            {
                errors.Add(new ContentError(
                    ManifestPath, "catalog", $"'{required}' is listed but not present."));
            }
        }

        return byName;
    }

    private T? Parse<T>(string path, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type,
        List<ContentError> errors)
        where T : class
    {
        if (!_files.Exists(path))
        {
            errors.Add(new ContentError(path, string.Empty, "the file is missing."));
            return null;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize(_files.ReadAllText(path), type);
            if (parsed is null)
            {
                errors.Add(new ContentError(path, string.Empty, "the file is empty."));
            }

            return parsed;
        }
        catch (JsonException failure)
        {
            // The message carries the position and the offending member; the path carries the file.
            errors.Add(new ContentError(path, failure.Path ?? string.Empty, failure.Message));
            return null;
        }
    }

    private static ContentCatalog Link(
        string version,
        ItemsFile items,
        SchematicsFile schematics,
        FacilitiesFile facilities,
        TransportsFile transports,
        StoragesFile storages,
        SinksFile sinks,
        ReactorsFile reactors,
        ProgramsFile programs,
        StrataFile strata,
        IReadOnlyDictionary<string, string> paths,
        List<ContentError> errors)
    {
        var itemList = LinkItems(items, paths["items.json"], errors, out var scrap);
        var known = new HashSet<ItemId>();
        foreach (var item in itemList)
        {
            known.Add(item.Id);
        }

        var schematicList = LinkSchematics(schematics, paths["schematics.json"], known, errors);
        var facilityList = LinkFacilities(facilities, paths["facilities.json"], known, errors);
        var transportList = LinkTransports(transports, paths["transports.json"], errors);
        var storageList = LinkStorages(storages, paths["storages.json"], errors);
        var sinkList = LinkSinks(sinks, paths["sinks.json"], errors);
        var reactorList = LinkReactors(reactors, paths["reactors.json"], known, errors);
        var bots = itemList.Where(i => i.Bot).Select(i => i.Id).ToHashSet();
        var stratumList = LinkStrata(strata, paths["strata.json"], known, bots, errors);
        CheckPieceWeights(itemList, schematicList, paths["items.json"], errors);
        CheckBots(itemList, schematicList, facilityList, stratumList, paths, errors);

        var programList = LinkPrograms(programs, paths["programs.json"], known, schematicList, facilityList, errors);

        return new ContentCatalog(
            version,
            new SchematicCatalog(schematicList),
            itemList,
            storageList,
            facilityList,
            transportList,
            sinkList,
            reactorList,
            stratumList,
            programList)
        {
            Scrap = scrap,
        };
    }

    /// <summary>
    /// What a program's steps are checked against: the kind it is for, which decides its words, and the items
    /// and recipes there are. One value rather than four arguments down every branch of the tree.
    /// </summary>
    private sealed record ProgramScope(
        FacilityType Kind, HashSet<ItemId> Items, IReadOnlyDictionary<SchematicId, FacilityType> Recipes,
        string Path, List<ContentError> Errors)
    {
        public void Refuse(string at, string message) => Errors.Add(new ContentError(Path, at, message));

        /// <summary>A field that is there and has no meaning where it stands, reported rather than ignored.</summary>
        public void Stray(object? field, bool stray, string at, string message)
        {
            if (field is not null && stray)
            {
                Refuse(at, message);
            }
        }
    }

    /// <summary>The kinds of facility a program may be for, by the names <see cref="FacilityTypes"/> has.</summary>
    private static readonly IReadOnlyDictionary<string, FacilityType> ProgramKinds =
        FacilityTypes.Where(t => t.Value != FacilityType.Extractor).ToDictionary(t => t.Key, t => t.Value);

    /// <summary>
    /// The programs (room programs spec, Decision 10; reactor program spec, Decision 8), in file order. Each
    /// says which kind of facility it is for, and the first of a kind is what that kind starts on, so every
    /// kind of commandable facility needs one: a factory or reactor with none would call nothing and wait for
    /// good. Every word is checked against the language of its kind, so a misspelled reading, an unknown
    /// <c>get</c> or a factory asked what is needed is a collected error naming its path, never a step a room
    /// silently skips.
    /// </summary>
    private static IReadOnlyList<RoomProgram> LinkPrograms(
        ProgramsFile file, string path, HashSet<ItemId> items, IReadOnlyList<SchematicDefinition> schematics,
        IReadOnlyList<FacilityArchetype> facilities, List<ContentError> errors)
    {
        var recipes = new Dictionary<SchematicId, FacilityType>();
        foreach (var schematic in schematics)
        {
            recipes[schematic.Id] = schematic.RequiredFacilityType;
        }

        var result = new List<RoomProgram>();
        var seen = new HashSet<string>();
        if (file.Programs is not { Count: > 0 })
        {
            errors.Add(new ContentError(
                path, "programs", "declares no program; the first for a kind of facility is what that kind starts on."));
            return result;
        }

        for (var i = 0; i < file.Programs.Count; i++)
        {
            var dto = file.Programs[i];
            var at = $"programs[{i}]";
            var before = errors.Count;
            var id = Id(dto.Id, path, at, seen, errors);
            var label = Required(dto.Label, path, $"{at}.label", errors);
            if (Named(ProgramKinds, "kind of facility a program can be for", dto.For, path, $"{at}.for", errors) is not { } kind)
            {
                continue;
            }

            var scope = new ProgramScope(kind, items, recipes, path, errors);
            var body = kind == FacilityType.MissionDock ? NoSteps(dto.Body, $"{at}.body", scope) : Steps(dto.Body, $"{at}.body", scope);

            if (errors.Count > before || id is null || label is null || body is null)
            {
                continue;
            }

            result.Add(new RoomProgram(new ProgramId(id), label, kind, body));
        }

        // Read off what the file says and not off what linked, so a kind whose one program was refused is
        // told about the program and not also that it has none.
        foreach (var (name, kind) in ProgramKinds)
        {
            if (facilities.FirstOrDefault(f => f.Commandable && f.Type == kind) is { } facility
                && file.Programs.All(p => p.For != name))
            {
                errors.Add(new ContentError(
                    path, "programs", $"has no program for {name}, and {facility.Label} needs one to start on."));
            }
        }

        return result;
    }

    /// <summary>
    /// A launch pad's body: present and empty. No word means anything to a pad yet, so any step is refused
    /// rather than carried as text that does nothing, and leaving the body out is refused because an author
    /// who forgot it and one who meant it would otherwise read the same.
    /// </summary>
    private static IReadOnlyList<ProgramStep>? NoSteps(
        IReadOnlyList<ProgramStepDto>? steps, string at, ProgramScope scope)
    {
        if (steps is { Count: 0 })
        {
            return Array.Empty<ProgramStep>();
        }

        scope.Refuse(at, steps is null ? "is required." : "has to be empty: no word means anything to a launch pad yet.");
        return null;
    }

    /// <summary>
    /// A list of steps: required and never empty, since an empty <c>do</c>, branch or body is a
    /// program that reads as doing something and does nothing. Null when any step is refused.
    /// </summary>
    private static IReadOnlyList<ProgramStep>? Steps(
        IReadOnlyList<ProgramStepDto>? steps, string at, ProgramScope scope)
    {
        if (steps is not { Count: > 0 })
        {
            scope.Refuse(at, "needs at least one step.");
            return null;
        }

        var result = new List<ProgramStep>();
        var valid = true;
        for (var i = 0; i < steps.Count; i++)
        {
            if (Step(steps[i], $"{at}[{i}]", scope) is { } step)
            {
                result.Add(step);
            }
            else
            {
                valid = false;
            }
        }

        return valid ? result : null;
    }

    /// <summary>
    /// One step: exactly one of <c>when</c>, <c>if</c>, <c>get</c> or <c>make</c>, and only the fields its
    /// verb takes. A step with two verbs is refused rather than read as either, because the text would
    /// show one and the player could not tell the other was dropped.
    /// </summary>
    private static ProgramStep? Step(
        ProgramStepDto dto, string at, ProgramScope scope)
    {
        var verbs = new[] { ("when", dto.When), ("if", dto.If), ("get", dto.Get), ("make", dto.Make) }
            .Where(v => v.Item2 is not null)
            .Select(v => v.Item1)
            .ToList();
        if (verbs.Count != 1)
        {
            scope.Refuse(
                at,
                verbs.Count == 0
                    ? "names no verb; a step is one of when, if, get or make."
                    : $"names {string.Join(" and ", verbs)}; a step is exactly one of when, if, get or make.");
            return null;
        }

        var before = scope.Errors.Count;
        var verb = verbs[0];
        var tests = verb is "when" or "if";
        scope.Stray(dto.Do, verb != "when", $"{at}.do", "only a when has do.");
        scope.Stray(dto.Then, verb != "if", $"{at}.then", "only an if has then.");
        scope.Stray(dto.Else, verb != "if", $"{at}.else", "only an if has else.");
        scope.Stray(dto.Item, !tests, $"{at}.item", "only a when or an if names an item.");
        scope.Stray(dto.AtLeast, !tests, $"{at}.atLeast", "only a when or an if of stock has atLeast.");
        scope.Stray(dto.Recipe, verb != "make", $"{at}.recipe", "only a make has recipe.");
        scope.Stray(dto.Amount, verb != "make", $"{at}.amount", "only a make has amount.");
        scope.Stray(dto.Runs, verb != "make", $"{at}.runs", "only a make has runs.");

        ProgramStep? step = null;
        switch (verb)
        {
            case "when":
            {
                var condition = Condition(dto, dto.When, at, "when", scope);
                var todo = Steps(dto.Do, $"{at}.do", scope);
                if (condition is not null && todo is not null)
                {
                    step = new WhenStep(condition, todo);
                }

                break;
            }

            case "if":
            {
                var condition = Condition(dto, dto.If, at, "if", scope);
                var then = Steps(dto.Then, $"{at}.then", scope);

                // Left out, there is no else. Present and empty, it reads as a choice that does nothing.
                var otherwise = dto.Else is null
                    ? Array.Empty<ProgramStep>()
                    : Steps(dto.Else, $"{at}.else", scope);
                if (condition is not null && then is not null && otherwise is not null)
                {
                    step = new IfStep(condition, then, otherwise);
                }

                break;
            }

            case "make":
                // A factory makes its orders' jobs, so a make there would be work no order asked for.
                scope.Stray(dto.Make, scope.Kind != FacilityType.MatterReactor, $"{at}.make", "only a reactor's program has make.");
                step = MakeOf(dto, at, scope);
                break;

            default:
                // A reactor works from what every order needs, so it has no job whose kits it could get.
                scope.Stray(dto.Get, scope.Kind == FacilityType.MatterReactor, $"{at}.get", "only a factory's program has get.");
                step = Named(ProgramGets, "thing a room can get", dto.Get, scope.Path, $"{at}.get", scope.Errors) switch
                {
                    ProgramGet.Batch => new GetBatchStep(),
                    ProgramGet.TotalNeeded => new GetTotalNeededStep(),
                    _ => null,
                };
                break;
        }

        return scope.Errors.Count > before ? null : step;
    }

    /// <summary>
    /// What a <c>when</c> or an <c>if</c> tests, with the operands its word takes and no other: an item
    /// beside a word that reads none would look like part of the condition and change nothing.
    /// </summary>
    private static ProgramCondition? Condition(
        ProgramStepDto dto, string? word, string at, string verb, ProgramScope scope)
    {
        if (Named(ProgramTests, "reading", word, scope.Path, $"{at}.{verb}", scope.Errors) is not { } test)
        {
            return null;
        }

        // The words of a kind: what every order needs and what storage holds are a reactor's to read, and
        // what is left of a job is a factory's, since a reactor working from need has no job.
        var speaker = test is ProgramTest.Need or ProgramTest.Stock or ProgramTest.StockIsOrdered ? FacilityType.MatterReactor
            : test is ProgramTest.TotalNeededFitsRoom ? FacilityType.Factory
            : scope.Kind;
        scope.Stray(word, speaker != scope.Kind, $"{at}.{verb}", $"{word} is a word for {ProgramText.Kind(speaker)}.");

        var namesItem = test is ProgramTest.Need or ProgramTest.Stock;
        scope.Stray(dto.Item, !namesItem, $"{at}.item", $"{word} names no item.");
        scope.Stray(dto.AtLeast, test != ProgramTest.Stock, $"{at}.atLeast", "only stock has atLeast.");

        ItemId? item = null;
        if (namesItem && Required(dto.Item, scope.Path, $"{at}.item", scope.Errors) is { } name)
        {
            item = new ItemId(name);
            if (!scope.Items.Contains(item.Value))
            {
                scope.Refuse($"{at}.item", $"names no item '{name}'.");
                item = null;
            }
        }

        switch (test)
        {
            case ProgramTest.Need:
                return item is { } needed ? new ItemNeeded(needed) : null;
            case ProgramTest.Stock:
                var atLeast = Positive(dto.AtLeast, scope.Path, $"{at}.atLeast", scope.Errors);
                return item is { } held && atLeast is { } quantity ? new StockAtLeast(held, quantity) : null;
            default:
                return new ReadingHolds(test switch
                {
                    ProgramTest.RoomIsEmpty => ProgramReading.RoomIsEmpty,
                    ProgramTest.TotalNeededFitsRoom => ProgramReading.TotalNeededFitsRoom,
                    _ => ProgramReading.StockIsOrdered,
                });
        }
    }

    /// <summary>A <c>make</c>: a recipe or the ordered stock, and how much at a time, always said and never defaulted.</summary>
    private static ProgramStep? MakeOf(
        ProgramStepDto dto, string at, ProgramScope scope)
    {
        var before = scope.Errors.Count;
        var make = Named(ProgramMakes, "thing a reactor can make", dto.Make, scope.Path, $"{at}.make", scope.Errors);
        var amount = Named(ProgramAmounts, "amount", dto.Amount, scope.Path, $"{at}.amount", scope.Errors);
        var runs = amount == ProgramAmount.Batch ? Count(dto.Runs, scope.Path, $"{at}.runs", scope.Errors) : null;
        scope.Stray(dto.Runs, amount == ProgramAmount.Fill, $"{at}.runs", "fill has no runs.");
        scope.Stray(dto.Recipe, make == ProgramMake.OrderedStock, $"{at}.recipe", "ordered stock is made by the order's own recipe.");

        SchematicId? recipe = null;
        if (make == ProgramMake.Recipe && Required(dto.Recipe, scope.Path, $"{at}.recipe", scope.Errors) is { } name)
        {
            recipe = new SchematicId(name);
            if (!scope.Recipes.TryGetValue(recipe.Value, out var runsIn))
            {
                scope.Refuse($"{at}.recipe", $"names no schematic '{name}'.");
            }
            else if (runsIn != scope.Kind)
            {
                scope.Refuse($"{at}.recipe", $"'{name}' does not run in {ProgramText.Kind(scope.Kind)}.");
            }
        }

        if (scope.Errors.Count > before)
        {
            return null;
        }

        return recipe is { } made ? new MakeStep(made, runs) : new MakeOrderedStockStep(runs);
    }

    private static IReadOnlyList<ItemDefinition> LinkItems(
        ItemsFile file, string path, List<ContentError> errors, out ItemId? scrap)
    {
        var result = new List<ItemDefinition>();
        var seen = new HashSet<string>();
        scrap = null;

        for (var i = 0; i < (file.Items?.Count ?? 0); i++)
        {
            var dto = file.Items![i];
            var at = $"items[{i}]";
            var before = errors.Count;
            var id = Id(dto.Id, path, at, seen, errors);
            var label = Required(dto.Label, path, $"{at}.label", errors);
            var capacity = Positive(dto.HoldCapacity, path, $"{at}.holdCapacity", errors);

            // Required, never defaulted: a bot whose author forgot the flag would be an ordinary
            // stored good, and nothing would say a launch could not find it.
            var bot = Flag(dto.Bot, path, $"{at}.bot", errors);

            // Required as well: an item whose author forgot its unit would be written in one nobody
            // chose. Exactly two spellings, so a "t" or a "KG" is a collected error and not a guess.
            var unit = ItemUnitOf(dto.Unit, path, $"{at}.unit", errors);

            // Whether a counted item needs one depends on the schematics, which are linked after the
            // items (CheckPieceWeights). What can be said here is that a weight is a weight.
            if (dto.PieceWeight is { } weight)
            {
                if (unit == ItemUnit.Kilogram)
                {
                    errors.Add(new ContentError(
                        path, $"{at}.pieceWeight", "is for a counted item; a kilogram already weighs a kilogram."));
                }
                else if (weight <= 0)
                {
                    errors.Add(new ContentError(path, $"{at}.pieceWeight", $"is {weight}; it has to be positive."));
                }
            }

            if (errors.Count > before || id is null || label is null || capacity is null || bot is null
                || unit is null)
            {
                continue;
            }

            // At most one: a cancelled run leaves one kind of Scrap, and two would leave it a choice
            // nobody made (room programs spec, Decision 9).
            // And weighed, and stored: a cancel adds the weight of a run's inputs to the room's scrap
            // and sends it home through storage, so counted scrap would turn 820 kg into 820 pieces,
            // and a bot scrap would have no storage that takes it but the hangar.
            if (dto.Scrap == true && unit != ItemUnit.Kilogram)
            {
                errors.Add(new ContentError(
                    path, $"{at}.scrap", "is for a weighed item: a cancelled run's scrap is its inputs' weight in kilograms."));
            }
            else if (dto.Scrap == true && bot.Value)
            {
                errors.Add(new ContentError(
                    path, $"{at}.scrap", "is not a bot: scrap goes home to storage, which takes no bot."));
            }
            else if (dto.Scrap == true)
            {
                if (scrap is not null)
                {
                    errors.Add(new ContentError(
                        path, $"{at}.scrap", $"'{scrap}' is already the vessel's scrap; only one item may be."));
                }
                else
                {
                    scrap = new ItemId(id);
                }
            }

            result.Add(new ItemDefinition(
                new ItemId(id), label, capacity.Value, unit.Value, bot.Value, dto.PieceWeight));
        }

        return result;
    }

    /// <summary>
    /// Every counted item a factory consumes says what a piece weighs (room programs spec, Decision 9).
    /// A cancelled factory run becomes Scrap weighing the run's inputs, so a part with no weight would
    /// leave a cancel unable to say how much Scrap it made. A reactor's run finishes instead of being
    /// scrapped, so what only a reactor consumes needs none.
    /// </summary>
    private static void CheckPieceWeights(
        IReadOnlyList<ItemDefinition> items,
        IReadOnlyList<SchematicDefinition> schematics,
        string path,
        List<ContentError> errors)
    {
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (item.Unit != ItemUnit.Count || item.PieceWeight is not null)
            {
                continue;
            }

            var user = schematics.FirstOrDefault(s =>
                s.RequiredFacilityType == FacilityType.Factory && s.Inputs.Any(input => input.Item == item.Id));
            if (user is not null)
            {
                errors.Add(new ContentError(
                    path, $"items[{i}].pieceWeight",
                    $"is required: '{item.Id}' is counted and '{user.Id}' consumes it in a factory, " +
                    "and a cancelled run is scrapped by weight."));
            }
        }
    }

    private static ItemUnit? ItemUnitOf(string? value, string path, string at, List<ContentError> errors)
    {
        switch (value)
        {
            case "kg":
                return ItemUnit.Kilogram;
            case "count":
                return ItemUnit.Count;
            case null:
                errors.Add(new ContentError(path, at, "is required: the unit an item is measured in, \"kg\" or \"count\"."));
                return null;
            default:
                errors.Add(new ContentError(
                    path, at, $"Unknown unit '{value}': an item is measured in \"kg\" or \"count\"."));
                return null;
        }
    }

    /// <summary>
    /// The catalog's bot rules. A bot is made by some schematic: one nothing makes could never
    /// exist, and a hangar waiting on it would wait for good. It is never a construction unit, which commissions a slot out of a facility's own
    /// buffer and so would never reach the hangar. And it is never a stratum yield, because a
    /// mission lands its yield in a pad's hold, which takes no bot. A bot is allowed in a stratum's
    /// requirements, which is what a bot is for.
    /// </summary>
    private static void CheckBots(
        IReadOnlyList<ItemDefinition> items,
        IReadOnlyList<SchematicDefinition> schematics,
        IReadOnlyList<FacilityArchetype> facilities,
        IReadOnlyList<StratumDefinition> strata,
        IReadOnlyDictionary<string, string> paths,
        List<ContentError> errors)
    {
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            if (!item.Bot)
            {
                continue;
            }

            var at = $"items[{i}]";
            if (!schematics.Any(s => s.Output.Item == item.Id))
            {
                errors.Add(new ContentError(
                    paths["items.json"], at,
                    $"'{item.Id}' is a bot and no schematic produces it, so it could never exist."));
            }

            for (var f = 0; f < facilities.Count; f++)
            {
                if (facilities[f].ConstructionUnit == item.Id)
                {
                    errors.Add(new ContentError(
                        paths["facilities.json"], $"facilities[{f}].constructionUnit",
                        $"'{item.Id}' is a bot, and a construction unit is built into a slot and never reaches the hangar."));
                }
            }

            for (var s = 0; s < strata.Count; s++)
            {
                if (strata[s].Yields.Any(y => y.Item == item.Id))
                {
                    errors.Add(new ContentError(
                        paths["strata.json"], $"strata[{s}].yields",
                        $"'{item.Id}' is a bot, and a mission lands its yield in a pad's hold, which takes none."));
                }
            }
        }
    }

    private static IReadOnlyList<SchematicDefinition> LinkSchematics(
        SchematicsFile file, string path, HashSet<ItemId> items, List<ContentError> errors)
    {
        var result = new List<SchematicDefinition>();
        var seen = new HashSet<string>();

        for (var i = 0; i < (file.Schematics?.Count ?? 0); i++)
        {
            var dto = file.Schematics![i];
            var at = $"schematics[{i}]";
            var id = Id(dto.Id, path, at, seen, errors);
            var output = Amount(dto.Output, path, $"{at}.output", items, errors);
            var effort = Positive(dto.EffortPerRun, path, $"{at}.effortPerRun", errors);
            var energy = NonNegative(dto.EnergyPerRun, path, $"{at}.energyPerRun", errors);
            var type = FacilityTypeOf(dto.RequiredFacilityType, path, $"{at}.requiredFacilityType", errors);

            var inputs = new List<ItemAmount>();
            for (var j = 0; j < (dto.Inputs?.Count ?? 0); j++)
            {
                var input = Amount(dto.Inputs![j], path, $"{at}.inputs[{j}]", items, errors);
                if (input is { } value)
                {
                    inputs.Add(value);
                }
            }

            if (output is { } produced)
            {
                foreach (var input in inputs)
                {
                    if (input.Item == produced.Item)
                    {
                        // Longer cycles stay the planner's business; it already reports them as a
                        // cyclic-schematic shortage. A schematic that eats its own output is the
                        // one case no plan can route around.
                        errors.Add(new ContentError(
                            path, at, $"consumes its own output '{produced.Item}'."));
                    }
                }
            }

            if (id is null || output is null || effort is null || energy is null || type is null)
            {
                continue;
            }

            result.Add(new SchematicDefinition
            {
                Id = new SchematicId(id),
                Output = output.Value,
                Inputs = inputs,
                EffortPerRun = new WorkAmount(effort.Value),
                EnergyPerRun = new EnergyAmount(energy.Value),
                RequiredFacilityType = type.Value,
                ByRequestOnly = dto.ByRequestOnly ?? false,
            });
        }

        return result;
    }

    private static IReadOnlyList<FacilityArchetype> LinkFacilities(
        FacilitiesFile file, string path, HashSet<ItemId> items, List<ContentError> errors)
    {
        var result = new List<FacilityArchetype>();
        var seen = new HashSet<string>();

        for (var i = 0; i < (file.Facilities?.Count ?? 0); i++)
        {
            var dto = file.Facilities![i];
            var at = $"facilities[{i}]";
            var id = Id(dto.Id, path, at, seen, errors);
            var label = Required(dto.Label, path, $"{at}.label", errors);
            var type = FacilityTypeOf(dto.Type, path, $"{at}.type", errors);
            var rate = Positive(dto.WorkRatePerTick, path, $"{at}.workRatePerTick", errors);
            var draw = NonNegative(dto.StandingPowerDraw, path, $"{at}.standingPowerDraw", errors);
            var switchOver = NonNegative(dto.SwitchOverTicks, path, $"{at}.switchOverTicks", errors);
            var buffer = Positive(dto.BufferPermille, path, $"{at}.bufferPermille", errors);
            var commandable = Flag(dto.Commandable, path, $"{at}.commandable", errors);
            var purpose = Required(dto.Purpose, path, $"{at}.purpose", errors);

            ItemId? constructionUnit = null;
            if (dto.ConstructionUnit is { } unitId)
            {
                var item = new ItemId(unitId);
                if (!items.Contains(item))
                {
                    errors.Add(new ContentError(
                        path, $"{at}.constructionUnit", $"no item '{unitId}'."));
                }
                else
                {
                    constructionUnit = item;
                }
            }

            // A craft hold belongs to the pad that launches the craft, so a dock must say how much
            // its craft carries and nothing else may claim one.
            long? craftHold = null;
            if (type == FacilityType.MissionDock)
            {
                craftHold = Positive(dto.CraftHold, path, $"{at}.craftHold", errors);
            }
            else if (dto.CraftHold is not null)
            {
                errors.Add(new ContentError(path, $"{at}.craftHold", "only a mission_dock has a craft hold."));
            }

            // The bays are the craft's too, so they follow the hold's rule exactly: a dock says how
            // many, positive, and nothing else may claim any.
            int? craftBays = null;
            if (type == FacilityType.MissionDock)
            {
                craftBays = Count(dto.CraftBays, path, $"{at}.craftBays", errors);
            }
            else if (dto.CraftBays is not null)
            {
                errors.Add(new ContentError(path, $"{at}.craftBays", "only a mission_dock has craft bays."));
            }

            if (id is null || label is null || type is null || rate is null || draw is null
                || switchOver is null || buffer is null || commandable is null || purpose is null
                || (type == FacilityType.MissionDock && (craftHold is null || craftBays is null)))
            {
                continue;
            }

            result.Add(new FacilityArchetype(
                new FacilityArchetypeId(id), label, type.Value, rate.Value, draw.Value,
                switchOver.Value, buffer.Value, commandable.Value, constructionUnit, purpose, craftHold, craftBays));
        }

        return result;
    }

    private static IReadOnlyList<TransportArchetype> LinkTransports(
        TransportsFile file, string path, List<ContentError> errors)
    {
        var result = new List<TransportArchetype>();
        var seen = new HashSet<string>();

        for (var i = 0; i < (file.Transports?.Count ?? 0); i++)
        {
            var dto = file.Transports![i];
            var at = $"transports[{i}]";
            var id = Id(dto.Id, path, at, seen, errors);
            var label = Required(dto.Label, path, $"{at}.label", errors);
            var throughput = Positive(dto.ThroughputPerTick, path, $"{at}.throughputPerTick", errors);
            var draw = NonNegative(dto.StandingPowerDraw, path, $"{at}.standingPowerDraw", errors);

            if (id is null || label is null || throughput is null || draw is null)
            {
                continue;
            }

            result.Add(new TransportArchetype(
                new TransportArchetypeId(id), label, throughput.Value, draw.Value));
        }

        return result;
    }

    private static IReadOnlyList<StorageArchetype> LinkStorages(
        StoragesFile file, string path, List<ContentError> errors)
    {
        var result = new List<StorageArchetype>();
        var seen = new HashSet<string>();

        for (var i = 0; i < (file.Storages?.Count ?? 0); i++)
        {
            var dto = file.Storages![i];
            var at = $"storages[{i}]";
            var id = Id(dto.Id, path, at, seen, errors);
            var label = Required(dto.Label, path, $"{at}.label", errors);
            var capacity = Positive(dto.CapacityPermille, path, $"{at}.capacityPermille", errors);

            if (id is null || label is null || capacity is null)
            {
                continue;
            }

            result.Add(new StorageArchetype(new StorageArchetypeId(id), label, capacity.Value));
        }

        return result;
    }

    private static IReadOnlyList<PowerSinkDefinition> LinkSinks(
        SinksFile file, string path, List<ContentError> errors)
    {
        var result = new List<PowerSinkDefinition>();
        var seen = new HashSet<string>();

        for (var i = 0; i < (file.Sinks?.Count ?? 0); i++)
        {
            var dto = file.Sinks![i];
            var at = $"sinks[{i}]";
            var id = Id(dto.Id, path, at, seen, errors);
            var label = Required(dto.Label, path, $"{at}.label", errors);
            var draw = NonNegative(dto.PowerDraw, path, $"{at}.powerDraw", errors);

            if (id is null || label is null || draw is null)
            {
                continue;
            }

            result.Add(new PowerSinkDefinition(new PowerSinkId(id), label, draw.Value));
        }

        return result;
    }

    private static IReadOnlyList<ReactorArchetype> LinkReactors(
        ReactorsFile file, string path, HashSet<ItemId> items, List<ContentError> errors)
    {
        var result = new List<ReactorArchetype>();
        var seen = new HashSet<string>();

        for (var i = 0; i < (file.Reactors?.Count ?? 0); i++)
        {
            var dto = file.Reactors![i];
            var at = $"reactors[{i}]";
            var id = Id(dto.Id, path, at, seen, errors);
            var label = Required(dto.Label, path, $"{at}.label", errors);
            var fuel = KnownItem(dto.Fuel, path, $"{at}.fuel", items, errors);
            var perTick = Positive(dto.FuelPerTick, path, $"{at}.fuelPerTick", errors);
            var perFuel = Positive(dto.EnergyPerFuel, path, $"{at}.energyPerFuel", errors);
            var ceiling = Positive(dto.CapacityCeiling, path, $"{at}.capacityCeiling", errors);

            if (id is null || label is null || fuel is null || perTick is null || perFuel is null
                || ceiling is null)
            {
                continue;
            }

            result.Add(new ReactorArchetype(
                new ReactorArchetypeId(id), label, fuel.Value, perTick.Value, perFuel.Value,
                ceiling.Value));
        }

        return result;
    }

    private static IReadOnlyList<StratumDefinition> LinkStrata(
        StrataFile file, string path, HashSet<ItemId> items, HashSet<ItemId> bots, List<ContentError> errors)
    {
        var result = new List<StratumDefinition>();
        var seen = new HashSet<string>();

        for (var i = 0; i < (file.Strata?.Count ?? 0); i++)
        {
            var dto = file.Strata![i];
            var at = $"strata[{i}]";
            var id = Id(dto.Id, path, at, seen, errors);
            var label = Required(dto.Label, path, $"{at}.label", errors);
            var transit = Positive(dto.TransitTicks, path, $"{at}.transitTicks", errors);
            var (work, sortie, workValid) = Work(dto, path, at, errors);
            var energy = NonNegative(dto.EnergyCost, path, $"{at}.energyCost", errors);
            var hazard = NonNegative(dto.HazardPermille, path, $"{at}.hazardPermille", errors);
            var kind = MissionKindOf(dto.Kind, path, $"{at}.kind", errors);
            var botLimit = Count(dto.BotLimit, path, $"{at}.botLimit", errors);
            var unlockValid = true;
            if (dto.Unlock is { } unlock && !IdPattern.IsMatch(unlock))
            {
                errors.Add(new ContentError(
                    path, $"{at}.unlock", $"'{unlock}' does not match {ContentCatalog.IdPattern}; it names a story flag."));
                unlockValid = false;
            }

            // Required, though it may be empty: a site that asks for nothing should say so, and an
            // omitted field defaulting to nothing would launch an expedition with no one aboard.
            if (dto.Requires is null)
            {
                errors.Add(new ContentError(path, $"{at}.requires", "is required."));
            }

            var requires = new List<ItemAmount>();
            for (var j = 0; j < (dto.Requires?.Count ?? 0); j++)
            {
                var required = Amount(dto.Requires![j], path, $"{at}.requires[{j}]", items, errors);
                if (required is { } value)
                {
                    requires.Add(value);
                }
            }

            CheckCrew(dto.Requires, requires, bots, path, at, errors);

            var yields = new List<ItemAmount>();
            for (var j = 0; j < (dto.Yields?.Count ?? 0); j++)
            {
                var yielded = Amount(dto.Yields![j], path, $"{at}.yields[{j}]", items, errors);
                if (yielded is { } value)
                {
                    yields.Add(value);
                }
            }

            if (sortie is not null && dto.Yields?.Count != 1)
            {
                errors.Add(new ContentError(path, $"{at}.yields", "a sortie site yields exactly one item."));
                workValid = false;
            }
            else if (sortie is not null && yields.Count == 1)
            {
                var sorties = SiteWork.SortiesFor(yields[0].Quantity, sortie.Load);
                if (sorties > SiteWork.MaxSorties)
                {
                    errors.Add(new ContentError(path, $"{at}.sortie.load",
                        $"carries the yield in {sorties} sorties; a trip is at most {SiteWork.MaxSorties}."));
                    workValid = false;
                }
            }

            if (id is null || label is null || kind is null || dto.Requires is null || transit is null
                || !workValid || energy is null || hazard is null || botLimit is null || !unlockValid)
            {
                continue;
            }

            result.Add(new StratumDefinition(
                new StratumId(id), label, kind.Value, requires, yields, transit.Value,
                work, energy.Value, hazard.Value, botLimit.Value, sortie, dto.Unlock));
        }

        return result;
    }

    /// <summary>
    /// A site is crewed by one whole bot or by nobody (launch holoscreen spec Decision 7): its
    /// <c>requires</c> holds at most one entry, and that entry is a bot at
    /// <see cref="Units.MilliPerUnit"/>. A launch withdraws the requirement from the pad's hangar,
    /// which holds bots only, and lands it back there; anything else named would be refused at
    /// every launch, or, if it once left, could never land. Part of a bot, or two entries, would
    /// be a crew the step's one-bot launch cannot send. An empty <c>requires</c> still loads.
    /// </summary>
    private static void CheckCrew(
        IReadOnlyList<ItemAmountDto>? authored, IReadOnlyList<ItemAmount> requires, HashSet<ItemId> bots,
        string path, string at, List<ContentError> errors)
    {
        if (authored is not { Count: > 0 })
        {
            return;
        }

        if (authored.Count > 1)
        {
            errors.Add(new ContentError(path, $"{at}.requires",
                $"names {authored.Count} entries; a site is crewed by one bot, or by nobody."));
            return;
        }

        if (requires is not [var crew])
        {
            return;
        }

        if (!bots.Contains(crew.Item))
        {
            errors.Add(new ContentError(path, $"{at}.requires[0]",
                $"'{crew.Item}' is not a bot; a site is crewed from the hangar, which holds bots only."));
        }
        else if (crew.Quantity != Units.MilliPerUnit)
        {
            errors.Add(new ContentError(path, $"{at}.requires[0]",
                $"asks for {crew.Quantity} milli-units of '{crew.Item}'; a site takes one whole bot ({Units.MilliPerUnit})."));
        }
    }

    /// <summary>
    /// A site's work, authored exactly one way: <c>workTicks</c> for a timed site or
    /// <c>sortie</c> for a sortie site. Both, or neither, is an error naming the site, never a
    /// silent choice of one, because the two say different things about how long the craft is away.
    /// </summary>
    private static (long? Work, SortiePlan? Sortie, bool Valid) Work(
        StratumDto dto, string path, string at, List<ContentError> errors)
    {
        if (dto.WorkTicks is not null && dto.Sortie is not null)
        {
            errors.Add(new ContentError(path, $"{at}.sortie", "a site authors workTicks or sortie, not both."));
            return (null, null, false);
        }

        if (dto.Sortie is { } sortie)
        {
            var load = Positive(sortie.Load, path, $"{at}.sortie.load", errors);
            var ticks = Positive(sortie.Ticks, path, $"{at}.sortie.ticks", errors);
            return load is null || ticks is null
                ? (null, null, false)
                : (null, new SortiePlan(load.Value, ticks.Value), true);
        }

        if (dto.WorkTicks is null)
        {
            errors.Add(new ContentError(path, $"{at}.workTicks", "is required, unless the site authors a sortie."));
            return (null, null, false);
        }

        var work = Positive(dto.WorkTicks, path, $"{at}.workTicks", errors);
        return (work, null, work is not null);
    }

    /// <summary>
    /// Links every scenario and returns them in manifest order, which is the order the start screen
    /// offers them in. A scenario with a vessel of its own links first, so that one based on it can
    /// take that vessel whole; the result keeps declaration order regardless.
    /// <para>
    /// Ids are checked across files here, because a save names its scenario by id alone: two
    /// scenarios sharing one would load a game of one as the other, with nothing reported.
    /// </para>
    /// </summary>
    private static List<Scenario> LinkScenarios(
        ContentCatalog catalog, List<(string Path, ScenarioFile File)> sources, List<ContentError> errors)
    {
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (path, file) in sources)
        {
            if (file.Id is { } id && !owners.TryAdd(id, path))
            {
                errors.Add(new ContentError(
                    path,
                    "id",
                    $"'{id}' is also the id of {owners[id]}; a save names its scenario by id, so one would load as the other."));
            }
        }

        var linked = new Scenario?[sources.Count];
        var vessels = new Dictionary<string, Scenario>(StringComparer.Ordinal);
        var ownVessel = new HashSet<string>(StringComparer.Ordinal);
        var based = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < sources.Count; i++)
        {
            var (path, file) = sources[i];
            if (file.BasedOn is not null)
            {
                if (file.Id is { } basedId)
                {
                    based.Add(basedId);
                }

                continue;
            }

            if (file.Id is { } id)
            {
                ownVessel.Add(id);
            }

            linked[i] = LinkScenario(catalog, file, path, errors);
            if (linked[i] is { } scenario)
            {
                vessels.TryAdd(scenario.Id, scenario);
            }
        }

        for (var i = 0; i < sources.Count; i++)
        {
            var (path, file) = sources[i];
            if (file.BasedOn is not null)
            {
                linked[i] = LinkBasedScenario(file, path, vessels, ownVessel, based, errors);
            }

            // A based scenario's campaign fields are checked against the vessel it takes, so they are
            // applied after it is taken; an own vessel's, after its vessel links clean. Applied to the
            // linked record in both cases, which keeps one set of rules for the two.
            if (linked[i] is { } vessel)
            {
                linked[i] = WithCampaign(catalog, vessel, file, path, errors);
            }
        }

        return linked.OfType<Scenario>().ToList();
    }

    /// <summary>
    /// A scenario's <c>openingStock</c> and <c>unfinished</c> applied to its linked vessel, or null
    /// when either is refused (unfinished vessel spec, Decision 6). Both are a campaign's and not a
    /// vessel's, which is why they are allowed beside <c>basedOn</c>: the unfinished vessel takes
    /// Free play's whole, so a layout edit reaches both, and differs only in what it opens with.
    /// <para>
    /// Applied to the linked record, after the vessel's own rules have passed, rather than inside
    /// <see cref="LinkScenario"/>: a based scenario has no storages or routes of its own to check
    /// against, and two copies of these rules, one per kind of scenario, would drift.
    /// </para>
    /// </summary>
    private static Scenario? WithCampaign(
        ContentCatalog catalog, Scenario scenario, ScenarioFile file, string path, List<ContentError> errors)
    {
        if (file.OpeningStock is null && file.Unfinished is null)
        {
            return scenario;
        }

        var before = errors.Count;
        var acceptance = ItemAcceptance.For(
            catalog,
            scenario.Facilities.Select(f => (f.LocalStorage, catalog.Facility(f.Archetype)!.Type, f.Hangar)));
        var storages = file.OpeningStock is null
            ? scenario.Storages
            : LinkOpeningStock(catalog, scenario, file.OpeningStock, acceptance, path, errors);
        var unfinished = file.Unfinished is null
            ? null
            : LinkUnfinished(catalog, scenario, file.Unfinished, acceptance, file.BasedOn, path, errors);

        return errors.Count > before ? null : scenario with { Storages = storages, Unfinished = unfinished };
    }

    /// <summary>
    /// The storages with <c>openingStock</c> in place of every <c>initial</c>: a storage it lists
    /// opens with that list, and every other opens empty. Replacing all of it rather than merging was
    /// chosen because a merge would let the base's stock reach this campaign by a storage someone
    /// forgot to list, and the unfinished vessel's opening hold is the balance it is built around.
    /// Each amount is held to the rules a storage's own <c>initial</c> is: it fits, and it is accepted.
    /// </summary>
    private static IReadOnlyList<ScenarioStorage> LinkOpeningStock(
        ContentCatalog catalog,
        Scenario scenario,
        IReadOnlyList<OpeningStockDto> opening,
        ItemAcceptance acceptance,
        string path,
        List<ContentError> errors)
    {
        var listed = new Dictionary<StorageId, List<ItemAmount>>();
        for (var i = 0; i < opening.Count; i++)
        {
            var dto = opening[i];
            var at = $"openingStock[{i}]";
            ScenarioStorage? storage = null;
            if (Required(dto.Storage, path, $"{at}.storage", errors) is { } name)
            {
                storage = scenario.Storages.FirstOrDefault(s => s.Id.Value == name);
                if (storage is null)
                {
                    errors.Add(new ContentError(path, $"{at}.storage", $"no storage '{name}' in this scenario."));
                }
                else if (listed.ContainsKey(storage.Id))
                {
                    errors.Add(new ContentError(
                        path, $"{at}.storage",
                        $"'{name}' is listed twice; one entry gives a storage its whole opening stock."));
                    storage = null;
                }
            }

            if (dto.Initial is null)
            {
                errors.Add(new ContentError(path, $"{at}.initial", "is required; an empty list opens the storage empty."));
                continue;
            }

            var initial = new List<ItemAmount>();
            for (var j = 0; j < dto.Initial.Count; j++)
            {
                if (Amount(dto.Initial[j], path, $"{at}.initial[{j}]", null, errors) is not { } stock)
                {
                    continue;
                }

                var item = catalog.Item(stock.Item);
                if (item is null)
                {
                    errors.Add(new ContentError(path, $"{at}.initial[{j}].item", $"no item '{stock.Item}'."));
                    continue;
                }

                if (storage is not null)
                {
                    // The same arithmetic a storage's own initial is held to, and the same sentence.
                    var room = item.HoldCapacity * catalog.Storage(storage.Archetype)!.CapacityPermille
                        / StorageArchetype.FullHold;
                    if (stock.Quantity > room)
                    {
                        errors.Add(new ContentError(
                            path, $"{at}.initial[{j}]",
                            $"starts with {stock.Quantity} {stock.Item} but holds at most {room}."));
                    }

                    if (!acceptance.Accepts(storage.Id, stock.Item))
                    {
                        errors.Add(new ContentError(
                            path, $"{at}.initial[{j}]", acceptance.Refusal(stock.Item, storage.Id)));
                    }
                }

                initial.Add(stock);
            }

            if (storage is not null)
            {
                listed[storage.Id] = initial;
            }
        }

        return scenario.Storages
            .Select(s => s with
            {
                Initial = listed.TryGetValue(s.Id, out var stock) ? stock : Array.Empty<ItemAmount>(),
            })
            .ToList();
    }

    /// <summary>
    /// The scenario's bare slots and what preparing them costs (unfinished vessel spec, Decision 6).
    /// Every rule here is one whose breach the kernel would meet as a slot that could be started and
    /// never finished, which is the design's first anti-goal: a slot already built has no hull to
    /// prepare; one with no construction unit could never be built once prepared; a supply line that
    /// does not run from the hold to the slot's buffer would carry the material nowhere it is fitted;
    /// a price list one short leaves the last start with no price; a price that is not whole units
    /// is one no order of whole bulkheads can meet; and a material the buffer refuses never arrives.
    /// A price lower than the one before is refused because the list is indexed by starts, and a
    /// cheaper later start would reward waiting.
    /// <para>
    /// The lines left unbuilt must open unbuilt, since preparation builds lines and never unbuilds
    /// one. And an initial transfer on a line touching a bare slot is refused: the seeder opens that
    /// line unbuilt, so the transfer would never run, and the material sent into the buffer by one
    /// would pass round the kernel's refusal of a surplus.
    /// </para>
    /// </summary>
    private static ScenarioUnfinished? LinkUnfinished(
        ContentCatalog catalog,
        Scenario scenario,
        UnfinishedDto dto,
        ItemAcceptance acceptance,
        string? baseId,
        string path,
        List<ContentError> errors)
    {
        var before = errors.Count;

        ItemId? material = null;
        if (Required(dto.Material, path, "unfinished.material", errors) is { } materialName)
        {
            if (catalog.Item(new ItemId(materialName)) is null)
            {
                errors.Add(new ContentError(path, "unfinished.material", $"no item '{materialName}'."));
            }
            else
            {
                material = new ItemId(materialName);
            }
        }

        var slots = new List<BareSlot>();
        var buffers = new List<StorageId>();
        var seen = new HashSet<ExecutorId>();
        if (dto.Slots is null || dto.Slots.Count == 0)
        {
            errors.Add(new ContentError(
                path, "unfinished.slots", "needs at least one bare slot; a vessel with none is whole and omits unfinished."));
        }

        for (var i = 0; i < (dto.Slots?.Count ?? 0); i++)
        {
            var slot = dto.Slots![i];
            var at = $"unfinished.slots[{i}]";
            var history = Required(slot.History, path, $"{at}.history", errors);
            if (history is not null && string.IsNullOrWhiteSpace(history))
            {
                errors.Add(new ContentError(path, $"{at}.history", "is blank; the inspector shows it as why the slot is bare."));
                history = null;
            }

            ScenarioFacility? facility = null;
            if (Required(slot.Facility, path, $"{at}.facility", errors) is { } facilityName)
            {
                facility = scenario.Facilities.FirstOrDefault(f => f.Id.Value == facilityName);
                if (facility is null)
                {
                    errors.Add(new ContentError(path, $"{at}.facility", $"no facility '{facilityName}' in this scenario."));
                }
                else if (!seen.Add(facility.Id))
                {
                    errors.Add(new ContentError(path, $"{at}.facility", $"'{facilityName}' is listed twice; a slot is bare once."));
                    continue;
                }
                else if (facility.BuiltAtStart)
                {
                    errors.Add(new ContentError(
                        path, $"{at}.facility", $"'{facilityName}' is built at start, so there is no bare hull to prepare."));
                    facility = null;
                }
                else if (catalog.Facility(facility.Archetype)!.ConstructionUnit is null)
                {
                    errors.Add(new ContentError(
                        path, $"{at}.facility",
                        $"'{facilityName}' is a {facility.Archetype}, which has no construction unit, so its space " +
                        "could be prepared and never built in."));
                    facility = null;
                }
            }

            ScenarioRoute? supply = null;
            if (Required(slot.SupplyLine, path, $"{at}.supplyLine", errors) is { } lineName)
            {
                supply = scenario.Routes.FirstOrDefault(r => r.Id.Value == lineName);
                if (supply is null)
                {
                    errors.Add(new ContentError(path, $"{at}.supplyLine", $"no transport line '{lineName}' in this scenario."));
                }
                else if (facility is not null && (supply.From != scenario.Hold || supply.To != facility.LocalStorage))
                {
                    errors.Add(new ContentError(
                        path, $"{at}.supplyLine",
                        $"'{lineName}' runs '{supply.From}' to '{supply.To}', and a supply line runs from the hold " +
                        $"'{scenario.Hold}' to the slot's buffer '{facility.LocalStorage}'."));
                    supply = null;
                }
            }

            if (facility is not null && supply is not null && history is not null)
            {
                slots.Add(new BareSlot(facility.Id, supply.Id, history));
                buffers.Add(facility.LocalStorage);
            }
        }

        var prices = new List<long>();
        if (dto.Prices is null)
        {
            errors.Add(new ContentError(path, "unfinished.prices", "is required."));
        }
        else
        {
            var slotCount = dto.Slots?.Count ?? 0;
            if (dto.Prices.Count != slotCount)
            {
                errors.Add(new ContentError(
                    path, "unfinished.prices",
                    $"has {dto.Prices.Count} prices for {slotCount} bare slots; there is one price per bare slot, " +
                    "indexed by how many spaces have been started."));
            }

            for (var i = 0; i < dto.Prices.Count; i++)
            {
                var price = dto.Prices[i];
                var at = $"unfinished.prices[{i}]";
                if (price <= 0)
                {
                    errors.Add(new ContentError(path, at, $"is {price}; a price has to be positive."));
                }
                else if (price % Units.MilliPerUnit != 0)
                {
                    errors.Add(new ContentError(
                        path, at,
                        $"is {price} milli-units, not a whole number of units; a slot is prepared with whole ones."));
                }
                else if (i > 0 && price < dto.Prices[i - 1])
                {
                    errors.Add(new ContentError(
                        path, at,
                        $"is {price}, lower than the {dto.Prices[i - 1]} before it; a later start never costs less."));
                }
                else
                {
                    prices.Add(price);
                }
            }
        }

        var left = new List<ExecutorId>();
        if (dto.LinesLeftUnbuilt is null)
        {
            errors.Add(new ContentError(path, "unfinished.linesLeftUnbuilt", "is required; an empty list leaves none."));
        }

        for (var i = 0; i < (dto.LinesLeftUnbuilt?.Count ?? 0); i++)
        {
            var at = $"unfinished.linesLeftUnbuilt[{i}]";
            var name = dto.LinesLeftUnbuilt![i];
            var route = scenario.Routes.FirstOrDefault(r => r.Id.Value == name);
            if (route is null)
            {
                errors.Add(new ContentError(path, at, $"no transport line '{name}' in this scenario."));
            }
            else if (route.BuiltAtStart)
            {
                errors.Add(new ContentError(
                    path, at,
                    $"'{name}' is built at start; a line preparation leaves unbuilt has to open unbuilt, since " +
                    "preparing a slot builds lines and never unbuilds one."));
            }
            else
            {
                left.Add(route.Id);
            }
        }

        if (material is { } accepted)
        {
            foreach (var buffer in buffers)
            {
                if (!acceptance.Accepts(buffer, accepted))
                {
                    errors.Add(new ContentError(path, "unfinished.material", acceptance.Refusal(accepted, buffer)));
                }
            }
        }

        for (var j = 0; j < scenario.InitialTransfers.Count; j++)
        {
            var transfer = scenario.InitialTransfers[j];
            var route = scenario.Routes.First(r => r.Id == transfer.Executor);
            var bare = buffers.Contains(route.From) ? route.From : buffers.Contains(route.To) ? route.To : (StorageId?)null;
            if (bare is null)
            {
                continue;
            }

            var whose = baseId is null ? "" : $"This transfer is '{baseId}''s: ";
            var bypass = transfer.Item == material
                ? $", and {transfer.Item} sent into a bare slot would pass round the refusal of more than it still needs"
                : "";
            errors.Add(new ContentError(
                path, $"initialTransfers[{j}]",
                $"{whose}'{route.Id}' touches '{bare}', which opens as bare hull, so the line opens unbuilt and the " +
                $"transfer would never run{bypass}."));
        }

        return errors.Count > before ? null : new ScenarioUnfinished(material!.Value, prices, left, slots);
    }

    /// <summary>
    /// A scenario that names another's vessel instead of authoring one: the Introduction is the
    /// shipped vessel with an intro. It takes the base's vessel whole and gives only its own id,
    /// label, intro and <c>storyLocks</c> (the campaign's, not the vessel's), so nothing downstream (the seeder, the engine, a save, the replay harness)
    /// knows it was based on anything. Its <c>openingStock</c> and <c>unfinished</c>, the campaign's
    /// too, are applied afterwards by <see cref="WithCampaign"/>; a base's own are not taken with its
    /// vessel, as its intro is not.
    /// <para>
    /// Copying the vessel instead was rejected: two copies of one vessel drift, a layout edit
    /// reaching one and not the other, and the symptom would be an introduction teaching a vessel
    /// the player then does not get. One level only, so there are no chains to walk and no cycle
    /// to detect; a scenario that needs a different vessel authors one.
    /// </para>
    /// </summary>
    private static Scenario? LinkBasedScenario(
        ScenarioFile file,
        string path,
        IReadOnlyDictionary<string, Scenario> vessels,
        IReadOnlySet<string> ownVessel,
        IReadOnlySet<string> based,
        List<ContentError> errors)
    {
        var before = errors.Count;
        var id = Id(file.Id, path, "id", new HashSet<string>(), errors);
        var label = Required(file.Label, path, "label", errors);
        var intro = LinkIntro(file.Intro, path, errors);
        var baseId = file.BasedOn!;

        foreach (var (field, given) in VesselFields(file))
        {
            if (given)
            {
                errors.Add(new ContentError(
                    path, field, $"cannot be given beside basedOn: this scenario's vessel is '{baseId}''s."));
            }
        }

        vessels.TryGetValue(baseId, out var vessel);
        if (vessel is null && based.Contains(baseId))
        {
            errors.Add(new ContentError(
                path,
                "basedOn",
                $"'{baseId}' is itself based on another scenario; a scenario may be based only on one with a vessel of its own."));
        }
        else if (vessel is null && !ownVessel.Contains(baseId))
        {
            errors.Add(new ContentError(path, "basedOn", $"no scenario '{baseId}' is listed in the manifest."));
        }

        // A base that is listed but failed to link adds nothing here: its own errors say why, and a
        // second message per scenario based on it would bury them.
        if (errors.Count > before || id is null || label is null || vessel is null)
        {
            return null;
        }

        return vessel with { Id = id, Label = label, Intro = intro, StoryLocks = file.StoryLocks ?? false };
    }

    /// <summary>Every scenario field that authors a vessel, and whether this file gives it.</summary>
    private static IEnumerable<(string Field, bool Given)> VesselFields(ScenarioFile file) => new[]
    {
        ("energyCapacity", file.EnergyCapacity is not null),
        ("hold", file.Hold is not null),
        ("storages", file.Storages is not null),
        ("facilities", file.Facilities is not null),
        ("routes", file.Routes is not null),
        ("power", file.Power is not null),
        ("sinks", file.Sinks is not null),
        ("unlockedSchematics", file.UnlockedSchematics is not null),
        ("initialTransfers", file.InitialTransfers is not null),
    };

    /// <summary>
    /// A scenario's opening text, or null when it has none. The lengths are the panel's: copy that
    /// does not fit fails here with the field named, rather than being clipped on screen.
    /// </summary>
    private static ScenarioIntro? LinkIntro(ScenarioIntroDto? dto, string path, List<ContentError> errors)
    {
        if (dto is null)
        {
            return null;
        }

        var before = errors.Count;
        var kicker = IntroText(dto.Kicker, path, "intro.kicker", ScenarioIntro.MaxKickerLength, errors);
        var title = IntroText(dto.Title, path, "intro.title", ScenarioIntro.MaxTitleLength, errors);
        var body = new List<IntroParagraph>();
        if (dto.Body is null || dto.Body.Count == 0)
        {
            errors.Add(new ContentError(
                path, "intro.body", $"needs one to {ScenarioIntro.MaxParagraphs} paragraphs."));
        }
        else if (dto.Body.Count > ScenarioIntro.MaxParagraphs)
        {
            errors.Add(new ContentError(
                path,
                "intro.body",
                $"has {dto.Body.Count} paragraphs; at most {ScenarioIntro.MaxParagraphs} fit the panel."));
        }
        else
        {
            for (var i = 0; i < dto.Body.Count; i++)
            {
                var at = $"intro.body[{i}]";
                var text = IntroText(dto.Body[i].Text, path, $"{at}.text", ScenarioIntro.MaxParagraphLength, errors);
                var art = dto.Body[i].Art;
                if (art is not null && !IdPattern.IsMatch(art))
                {
                    errors.Add(new ContentError(
                        path, $"{at}.art", $"'{art}' does not match {ContentCatalog.IdPattern}; it names a drawing, not a path."));
                }
                else if (text is not null)
                {
                    body.Add(new IntroParagraph(text, art));
                }
            }
        }

        return errors.Count > before ? null : new ScenarioIntro(kicker!, title!, body);
    }

    /// <summary>
    /// One line or paragraph of intro text: present, not blank, within its length, and plain. A
    /// line break is refused because a paragraph is one entry, and brackets and angle brackets
    /// because they read as markup to whoever edits the file next, and would be shown literally.
    /// </summary>
    private static string? IntroText(string? value, string path, string at, int max, List<ContentError> errors)
    {
        var text = Required(value, path, at, errors);
        if (text is null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            errors.Add(new ContentError(path, at, "is blank."));
            return null;
        }

        var valid = true;
        if (text.Length > max)
        {
            errors.Add(new ContentError(path, at, $"is {text.Length} characters; at most {max} fit the panel."));
            valid = false;
        }

        foreach (var c in text)
        {
            if (char.IsControl(c) || c is '[' or ']' or '<' or '>')
            {
                var named = c == '\n' ? "a line break" : char.IsControl(c) ? $"U+{(int)c:X4}" : $"'{c}'";
                errors.Add(new ContentError(
                    path, at, $"contains {named}; intro text is plain, one paragraph per entry, with no markup."));
                valid = false;
                break;
            }
        }

        return valid ? text : null;
    }

    private static Scenario? LinkScenario(
        ContentCatalog catalog, ScenarioFile file, string path, List<ContentError> errors)
    {
        var before = errors.Count;
        var intro = LinkIntro(file.Intro, path, errors);

        var id = Id(file.Id, path, "id", new HashSet<string>(), errors);
        var label = Required(file.Label, path, "label", errors);
        var capacity = Positive(file.EnergyCapacity, path, "energyCapacity", errors);

        var storages = new List<ScenarioStorage>();
        var storageIds = new HashSet<StorageId>();
        var storageArchetypes = new Dictionary<StorageId, StorageArchetype>();
        var seenStorages = new HashSet<string>();

        for (var i = 0; i < (file.Storages?.Count ?? 0); i++)
        {
            var dto = file.Storages![i];
            var at = $"storages[{i}]";
            var storageId = Id(dto.Id, path, at, seenStorages, errors);
            var archetypeId = Required(dto.Archetype, path, $"{at}.archetype", errors);
            var archetype = archetypeId is null
                ? null
                : catalog.Storage(new StorageArchetypeId(archetypeId));

            if (archetypeId is not null && archetype is null)
            {
                errors.Add(new ContentError(
                    path, $"{at}.archetype", $"no storage archetype '{archetypeId}'."));
            }

            var initial = new List<ItemAmount>();
            for (var j = 0; j < (dto.Initial?.Count ?? 0); j++)
            {
                var stock = Amount(dto.Initial![j], path, $"{at}.initial[{j}]", null, errors);
                if (stock is not { } value)
                {
                    continue;
                }

                var item = catalog.Item(value.Item);
                if (item is null)
                {
                    errors.Add(new ContentError(
                        path, $"{at}.initial[{j}].item", $"no item '{value.Item}'."));
                }
                else if (archetype is not null)
                {
                    // The same arithmetic the engine uses, met where a content author can act on it.
                    var room = item.HoldCapacity * archetype.CapacityPermille
                        / StorageArchetype.FullHold;
                    if (value.Quantity > room)
                    {
                        errors.Add(new ContentError(
                            path,
                            $"{at}.initial[{j}]",
                            $"starts with {value.Quantity} {value.Item} but holds at most {room}."));
                    }
                }

                initial.Add(value);
            }

            if (storageId is null || archetype is null)
            {
                continue;
            }

            var placed = Placement(dto.Placement, path, $"{at}.placement", errors);
            var storage = new ScenarioStorage(
                new StorageId(storageId), archetype.Id, dto.NameOverride, initial, placed);

            storages.Add(storage);
            storageIds.Add(storage.Id);
            storageArchetypes[storage.Id] = archetype;
        }

        var facilities = new List<ScenarioFacility>();
        var facilityArchetypes = new Dictionary<ExecutorId, FacilityArchetype>();
        var buffers = new HashSet<StorageId>();
        var seenExecutors = new HashSet<string>();
        var hangars = new List<(string At, StorageId Storage)>();

        for (var i = 0; i < (file.Facilities?.Count ?? 0); i++)
        {
            var dto = file.Facilities![i];
            var at = $"facilities[{i}]";
            var facilityId = Id(dto.Id, path, at, seenExecutors, errors);
            var archetypeId = Required(dto.Archetype, path, $"{at}.archetype", errors);
            var archetype = archetypeId is null
                ? null
                : catalog.Facility(new FacilityArchetypeId(archetypeId));

            if (archetypeId is not null && archetype is null)
            {
                errors.Add(new ContentError(
                    path, $"{at}.archetype", $"no facility archetype '{archetypeId}'."));
            }

            var local = Required(dto.LocalStorage, path, $"{at}.localStorage", errors);
            if (local is not null && !storageIds.Contains(new StorageId(local)))
            {
                errors.Add(new ContentError(
                    path, $"{at}.localStorage", $"no storage '{local}' in this scenario."));
                local = null;
            }

            // A mission dock draws its bots from a hangar and no other facility has one. Required
            // of a dock, so a pad with nobody to send is met here and not at its first launch.
            StorageId? hangar = null;
            if (archetype is { Type: FacilityType.MissionDock })
            {
                var named = Required(dto.Hangar, path, $"{at}.hangar", errors);
                if (named is not null && !storageIds.Contains(new StorageId(named)))
                {
                    errors.Add(new ContentError(
                        path, $"{at}.hangar", $"no storage '{named}' in this scenario."));
                }
                else if (named is not null)
                {
                    hangar = new StorageId(named);
                    hangars.Add((at, hangar.Value));
                }
            }
            else if (dto.Hangar is not null && archetype is not null)
            {
                errors.Add(new ContentError(
                    path, $"{at}.hangar", "only a mission_dock has a hangar."));
            }

            SchematicId? initialSchematic = null;
            if (dto.InitialSchematic is { } schematicId)
            {
                if (!catalog.Schematics.TryGet(new SchematicId(schematicId), out var schematic))
                {
                    errors.Add(new ContentError(
                        path, $"{at}.initialSchematic", $"no schematic '{schematicId}'."));
                }
                else
                {
                    if (archetype is not null && schematic.RequiredFacilityType != archetype.Type)
                    {
                        errors.Add(new ContentError(
                            path,
                            $"{at}.initialSchematic",
                            $"'{schematicId}' needs a {schematic.RequiredFacilityType} and " +
                            $"'{archetype.Id}' is a {archetype.Type}."));
                    }

                    initialSchematic = schematic.Id;
                }
            }

            var built = Flag(dto.BuiltAtStart, path, $"{at}.builtAtStart", errors);
            var placed = Placement(dto.Placement, path, $"{at}.placement", errors);
            if (dto.Placement is null)
            {
                errors.Add(new ContentError(
                    path, $"{at}.placement", "a facility has a card, so it needs a cell."));
            }

            if (facilityId is null || archetype is null || local is null || built is null
                || placed is null)
            {
                continue;
            }

            var facility = new ScenarioFacility(
                new ExecutorId(facilityId), archetype.Id, dto.NameOverride, new StorageId(local),
                initialSchematic, built.Value, placed)
            {
                Hangar = hangar,
            };

            facilities.Add(facility);
            facilityArchetypes[facility.Id] = archetype;
            buffers.Add(facility.LocalStorage);
        }

        // The hangar is a storage of its own, placed, and nothing a facility works. One that is a
        // facility's local storage would be a buffer with a crew in it.
        foreach (var (at, storage) in hangars)
        {
            if (buffers.Contains(storage))
            {
                errors.Add(new ContentError(
                    path, $"{at}.hangar",
                    $"'{storage}' is a facility's local storage, and a hangar is a storage of its own."));
            }
        }

        // A storage with no cell of its own must be drawn inside some facility's card. One that is
        // neither placed nor claimed would be dropped from the graph silently, which is the failure
        // BaseGraphNodes returns nothing for rather than guessing at.
        foreach (var storage in storages)
        {
            if (storage.Placement is null && !buffers.Contains(storage.Id))
            {
                errors.Add(new ContentError(
                    path,
                    $"storages[{storages.IndexOf(storage)}].placement",
                    $"'{storage.Id}' has no cell and is no facility's local storage, so nothing " +
                    "would draw it."));
            }
        }

        var power = Placement(file.Power, path, "power", errors);
        if (file.Power is null)
        {
            errors.Add(new ContentError(
                path, "power", "the power core has a card, so it needs a cell."));
        }

        var cells = new Dictionary<(int Column, int Row), string>();
        if (power is not null)
        {
            Occupy(cells, power, "power", path, errors);
        }

        foreach (var facility in facilities)
        {
            Occupy(cells, facility.Placement, facility.Id.Value, path, errors);
        }

        foreach (var storage in storages)
        {
            if (storage.Placement is { } placement)
            {
                Occupy(cells, placement, storage.Id.Value, path, errors);
            }
        }

        var routes = new List<ScenarioRoute>();
        for (var i = 0; i < (file.Routes?.Count ?? 0); i++)
        {
            var dto = file.Routes![i];
            var at = $"routes[{i}]";
            var routeId = Id(dto.Id, path, at, seenExecutors, errors);
            var archetypeId = Required(dto.Archetype, path, $"{at}.archetype", errors);
            var archetype = archetypeId is null
                ? null
                : catalog.Transport(new TransportArchetypeId(archetypeId));

            if (archetypeId is not null && archetype is null)
            {
                errors.Add(new ContentError(
                    path, $"{at}.archetype", $"no transport archetype '{archetypeId}'."));
            }

            var from = Endpoint(dto.From, path, $"{at}.from", storageIds, errors);
            var to = Endpoint(dto.To, path, $"{at}.to", storageIds, errors);
            if (from is not null && from == to)
            {
                errors.Add(new ContentError(
                    path, at, $"runs from '{from}' to itself, which would move nothing."));
            }

            var built = Flag(dto.BuiltAtStart, path, $"{at}.builtAtStart", errors);

            // Absent is one tick, the shortest a belt can be. Zero is not a shorter belt, it is a
            // line with nowhere to put anything, so it is rejected the way a line that moves
            // nothing per tick is.
            var length = dto.LengthTicks ?? 1;
            if (length < 1)
            {
                errors.Add(new ContentError(
                    path, $"{at}.lengthTicks", $"is {length}; a line has to be at least one tick long."));
                continue;
            }

            if (routeId is null || archetype is null || from is null || to is null || built is null)
            {
                continue;
            }

            routes.Add(new ScenarioRoute(
                new ExecutorId(routeId), archetype.Id, dto.NameOverride, from.Value, to.Value,
                length, built.Value));

            if (Card(from.Value, storages, facilities) is { } one &&
                Card(to.Value, storages, facilities) is { } other &&
                Misses(one, other) is var (narrow, wide))
            {
                errors.Add(new ContentError(
                    path,
                    at,
                    $"'{routeId}' joins '{narrow.Owner}' at column {narrow.Cell.Column} to " +
                    $"'{wide.Owner}', which spans columns {wide.Cell.Column} to " +
                    $"{wide.Cell.Column + wide.Cell.Span - 1}."));
            }
        }

        // A docking clamp is drawn from a dock's card to its hangar's, so it is held to the same
        // rule as a line: the pad added without lengthening the hangar is refused here, not drawn
        // with its clamp running sideways under its neighbours.
        foreach (var facility in facilities)
        {
            if (facility.Hangar is { } dock &&
                Card(dock, storages, facilities) is { } hangarCard &&
                Misses((facility.Id.Value, facility.Placement), hangarCard) is var (narrow, wide))
            {
                errors.Add(new ContentError(
                    path,
                    $"{hangars.First(h => h.Storage == dock).At}.hangar",
                    $"'{narrow.Owner}' at column {narrow.Cell.Column} docks to '{wide.Owner}', " +
                    $"which spans columns {wide.Cell.Column} to {wide.Cell.Column + wide.Cell.Span - 1}."));
            }
        }

        var sinks = new List<PowerSinkId>();
        var standing = 0L;
        for (var i = 0; i < (file.Sinks?.Count ?? 0); i++)
        {
            var sinkId = new PowerSinkId(file.Sinks![i]);
            PowerSinkDefinition? sink = null;
            foreach (var candidate in catalog.Sinks)
            {
                if (candidate.Id == sinkId)
                {
                    sink = candidate;
                    break;
                }
            }

            if (sink is null)
            {
                errors.Add(new ContentError(path, $"sinks[{i}]", $"no power sink '{sinkId}'."));
                continue;
            }

            sinks.Add(sinkId);
            standing += sink.PowerDraw;
        }

        // Two sums, because a scenario authors two vessels: the one it opens with and the one it
        // can reach. Unbuilt slots draw nothing until they are commissioned, so the opening sum
        // skips them; the authored sum counts every slot and line the campaign will ever be able to
        // build. A campaign that authors more than it can ever power is a content mistake an author
        // can fix here, not a brownout a player discovers hours in with no way back.
        var authored = standing;

        foreach (var facility in facilities)
        {
            var draw = facilityArchetypes[facility.Id].StandingPowerDraw;
            authored += draw;
            if (facility.BuiltAtStart)
            {
                standing += draw;
            }
        }

        foreach (var route in routes)
        {
            var draw = catalog.Transport(route.Archetype)!.StandingPowerDraw;
            authored += draw;
            if (route.BuiltAtStart)
            {
                standing += draw;
            }
        }

        if (capacity is { } limit)
        {
            if (standing > limit)
            {
                errors.Add(new ContentError(
                    path,
                    "energyCapacity",
                    $"standing draw is {standing} against a capacity of {limit}. Sinks and idle " +
                    "executors must fit within capacity."));
            }
            else if (authored > limit)
            {
                // Reported only when the opening draw fits, so an author reads one error about the
                // vessel they wrote rather than two about the same overdraw.
                errors.Add(new ContentError(
                    path,
                    "energyCapacity",
                    $"standing draw is {standing} at the opening but {authored} with every " +
                    $"authored facility and route built, against a capacity of {limit}. A campaign " +
                    "may not author more than it can power."));
            }
        }

        var unlocked = new List<SchematicId>();
        for (var i = 0; i < (file.UnlockedSchematics?.Count ?? 0); i++)
        {
            var schematicId = new SchematicId(file.UnlockedSchematics![i]);
            if (!catalog.Schematics.TryGet(schematicId, out _))
            {
                errors.Add(new ContentError(
                    path, $"unlockedSchematics[{i}]", $"no schematic '{schematicId}'."));
                continue;
            }

            unlocked.Add(schematicId);
        }

        var transfers = new List<ScenarioTransfer>();
        for (var i = 0; i < (file.InitialTransfers?.Count ?? 0); i++)
        {
            var dto = file.InitialTransfers![i];
            var at = $"initialTransfers[{i}]";
            var itemId = Required(dto.Item, path, $"{at}.item", errors);
            var executorId = Required(dto.Executor, path, $"{at}.executor", errors);
            var from = Endpoint(dto.From, path, $"{at}.from", storageIds, errors);
            var to = Endpoint(dto.To, path, $"{at}.to", storageIds, errors);

            if (dto.Quantity is { } quantity && quantity <= 0)
            {
                errors.Add(new ContentError(
                    path,
                    $"{at}.quantity",
                    "a transfer must move at least one unit. Omit it for a standing order."));
            }

            if (itemId is not null && catalog.Item(new ItemId(itemId)) is null)
            {
                errors.Add(new ContentError(path, $"{at}.item", $"no item '{itemId}'."));
                itemId = null;
            }

            ScenarioRoute? route = null;
            if (executorId is not null)
            {
                foreach (var candidate in routes)
                {
                    if (candidate.Id.Value == executorId)
                    {
                        route = candidate;
                        break;
                    }
                }

                if (route is null)
                {
                    errors.Add(new ContentError(
                        path, $"{at}.executor", $"no transport line '{executorId}' in this scenario."));
                }
                else if (!route.BuiltAtStart)
                {
                    errors.Add(new ContentError(
                        path,
                        $"{at}.executor",
                        $"'{executorId}' is unbuilt. A scenario may not queue a transfer on a " +
                        "line that has not been built."));
                }
                else if (from is not null && to is not null
                    && (route.From != from || route.To != to))
                {
                    // A line runs a fixed route, so a transfer it could never make would sit in a
                    // queue no line aboard can serve — which reads as a stalled vessel rather than
                    // as the authoring mistake it is.
                    errors.Add(new ContentError(
                        path,
                        at,
                        $"'{executorId}' runs '{route.From}' to '{route.To}', not '{from}' to '{to}'."));
                }
            }

            if (itemId is null || executorId is null || from is null || to is null || route is null)
            {
                continue;
            }

            transfers.Add(new ScenarioTransfer(
                new ItemId(itemId), dto.Quantity, from.Value, to.Value, new ExecutorId(executorId)));
        }

        var hold = Required(file.Hold, path, "hold", errors);
        if (hold is not null && !storageIds.Contains(new StorageId(hold)))
        {
            errors.Add(new ContentError(
                path,
                "hold",
                $"'{hold}' is not one of this scenario's storages. The hold is the storage every " +
                "plan routes material through, so it has to be one this vessel has."));
            hold = null;
        }

        if (hold is not null)
        {
            var holdId = new StorageId(hold);
            foreach (var (at, storage) in hangars)
            {
                if (storage == holdId)
                {
                    errors.Add(new ContentError(
                        path, $"{at}.hangar",
                        $"'{storage}' is the hold, and a hangar is a storage of its own: the hold takes no bot."));
                }
            }

            for (var i = 0; i < facilities.Count; i++)
            {
                var facility = facilities[i];
                var archetype = facilityArchetypes[facility.Id];
                if (!archetype.Commandable)
                {
                    continue;
                }

                var local = facility.LocalStorage;
                var hasFeed = false;
                var hasReturn = false;
                foreach (var route in routes)
                {
                    if (!route.BuiltAtStart)
                    {
                        continue;
                    }

                    if (route.From == holdId && route.To == local)
                    {
                        hasFeed = true;
                    }

                    if (route.From == local && route.To == holdId)
                    {
                        hasReturn = true;
                    }
                }

                if (!hasFeed || !hasReturn)
                {
                    // Without both legs the planner reports "no line" at runtime for work that was
                    // authored as reachable. Catching it here makes that a content error.
                    var missing = !hasFeed && !hasReturn
                        ? $"a built route from '{hold}' to '{local}' and a built route back"
                        : !hasFeed
                            ? $"a built route from '{hold}' to '{local}'"
                            : $"a built route from '{local}' to '{hold}'";
                    errors.Add(new ContentError(
                        path,
                        $"facilities[{i}]",
                        $"'{facility.Id}' is commandable and needs {missing}."));
                }
            }
        }

        // A scenario may not open with a bot somewhere that will never accept it, or anything else
        // in a hangar, or queue one there (launch holoscreen Decision 2). Checked by the same
        // derived rule the engine enforces, so a hangar stocked with ore is met here.
        var acceptance = ItemAcceptance.For(
            catalog, facilities.Select(f => (f.LocalStorage, facilityArchetypes[f.Id].Type, f.Hangar)));
        for (var i = 0; i < storages.Count; i++)
        {
            foreach (var stock in storages[i].Initial)
            {
                if (!acceptance.Accepts(storages[i].Id, stock.Item))
                {
                    errors.Add(new ContentError(
                        path, $"storages[{i}].initial", acceptance.Refusal(stock.Item, storages[i].Id)));
                }
            }
        }

        for (var i = 0; i < transfers.Count; i++)
        {
            if (!acceptance.Accepts(transfers[i].To, transfers[i].Item))
            {
                errors.Add(new ContentError(
                    path, $"initialTransfers[{i}]", acceptance.Refusal(transfers[i].Item, transfers[i].To)));
            }
        }

        if (errors.Count > before || id is null || label is null || capacity is null || hold is null
            || power is null)
        {
            return null;
        }

        return new Scenario(
            id, label, capacity.Value, new StorageId(hold), storages, facilities, routes, power,
            sinks, unlocked, transfers)
        {
            Intro = intro,
            StoryLocks = file.StoryLocks ?? false,
        };
    }

    private static void Occupy(
        Dictionary<(int Column, int Row), string> cells,
        NodePlacement placement,
        string owner,
        string path,
        List<ContentError> errors)
    {
        // Every column the card covers, so a spanning card and one standing in its third column
        // are reported as the overlap they are, by the column they share.
        for (var column = placement.Column; column < placement.Column + placement.Span; column++)
        {
            var cell = (column, placement.Row);
            if (cells.TryGetValue(cell, out var taken))
            {
                errors.Add(new ContentError(
                    path,
                    "placement",
                    $"'{owner}' and '{taken}' both sit at column {column}, row {placement.Row}."));
                return;
            }
        }

        for (var column = placement.Column; column < placement.Column + placement.Span; column++)
        {
            cells[(column, placement.Row)] = owner;
        }
    }

    /// <summary>
    /// The card a storage is drawn on, and whose it is: its own if it is placed, else the card of
    /// the facility that works it, which is the rule <see cref="BaseGraphNodes"/> draws by. Null
    /// for a storage nothing draws, which is reported where it is found and not again here.
    /// </summary>
    private static (string Owner, NodePlacement Cell)? Card(
        StorageId storage, List<ScenarioStorage> storages, List<ScenarioFacility> facilities)
    {
        foreach (var candidate in storages)
        {
            if (candidate.Id == storage && candidate.Placement is { } placement)
            {
                return (candidate.Id.Value, placement);
            }
        }

        foreach (var facility in facilities)
        {
            if (facility.LocalStorage == storage)
            {
                return (facility.Id.Value, facility.Placement);
            }
        }

        return null;
    }

    /// <summary>
    /// Whether one of two joined cards stands against the other, a spanning one, outside its span,
    /// and which is which. Two cards in neighbouring rows, exactly one of them spanning, are joined
    /// by a straight stub from the narrow card's own column, so that column has to be one the wide
    /// card covers; outside it there is no stub to draw and the line would run sideways along the
    /// card it is meant to drop onto. Cards in one row, or two rows and more apart, are the
    /// router's to take round whatever stands between and are not this rule's business, and nor are two spanning
    /// cards, which no shipped layout joins.
    /// </summary>
    private static ((string Owner, NodePlacement Cell) Narrow, (string Owner, NodePlacement Cell) Wide)? Misses(
        (string Owner, NodePlacement Cell) one, (string Owner, NodePlacement Cell) other)
    {
        if (Math.Abs(one.Cell.Row - other.Cell.Row) != 1 || (one.Cell.Span > 1) == (other.Cell.Span > 1))
        {
            return null;
        }

        var (narrow, wide) = one.Cell.Span > 1 ? (other, one) : (one, other);
        var inside = narrow.Cell.Column >= wide.Cell.Column &&
                     narrow.Cell.Column < wide.Cell.Column + wide.Cell.Span;

        return inside ? null : (narrow, wide);
    }

    private static StorageId? Endpoint(
        string? value, string path, string at, HashSet<StorageId> storages, List<ContentError> errors)
    {
        var name = Required(value, path, at, errors);
        if (name is null)
        {
            return null;
        }

        var storage = new StorageId(name);
        if (!storages.Contains(storage))
        {
            errors.Add(new ContentError(path, at, $"no storage '{name}' in this scenario."));
            return null;
        }

        return storage;
    }

    private static NodePlacement? Placement(
        PlacementDto? dto, string path, string at, List<ContentError> errors)
    {
        if (dto is null)
        {
            return null;
        }

        var badge = Required(dto.Badge, path, $"{at}.badge", errors);
        if (dto.Column is null)
        {
            errors.Add(new ContentError(path, $"{at}.column", "is required."));
        }

        if (dto.Row is null)
        {
            errors.Add(new ContentError(path, $"{at}.row", "is required."));
        }

        // Absent is one column, which is every card but a hub. Below one is no card at all.
        var span = dto.Span ?? 1;
        if (span < 1)
        {
            errors.Add(new ContentError(path, $"{at}.span", "a span is at least one column."));
        }

        if (badge is null || dto.Column is null || dto.Row is null || span < 1)
        {
            return null;
        }

        return new NodePlacement(dto.Column.Value, dto.Row.Value, badge, span);
    }

    private static ItemAmount? Amount(
        ItemAmountDto? dto, string path, string at, HashSet<ItemId>? items, List<ContentError> errors)
    {
        if (dto is null)
        {
            errors.Add(new ContentError(path, at, "is required."));
            return null;
        }

        var item = Required(dto.Item, path, $"{at}.item", errors);
        var quantity = Positive(dto.Quantity, path, $"{at}.quantity", errors);

        if (item is null || quantity is null)
        {
            return null;
        }

        var id = new ItemId(item);
        if (items is not null && !items.Contains(id))
        {
            errors.Add(new ContentError(path, $"{at}.item", $"no item '{item}'."));
            return null;
        }

        return new ItemAmount(id, quantity.Value);
    }

    private static ItemId? KnownItem(
        string? value, string path, string at, HashSet<ItemId> items, List<ContentError> errors)
    {
        var name = Required(value, path, at, errors);
        if (name is null)
        {
            return null;
        }

        var id = new ItemId(name);
        if (!items.Contains(id))
        {
            errors.Add(new ContentError(path, at, $"no item '{name}'."));
            return null;
        }

        return id;
    }

    private static MissionKind? MissionKindOf(
        string? value, string path, string at, List<ContentError> errors) =>
        Named(MissionKinds, "mission kind", value, path, at, errors);

    private static FacilityType? FacilityTypeOf(
        string? value, string path, string at, List<ContentError> errors) =>
        Named(FacilityTypes, "facility type", value, path, at, errors);

    /// <summary>
    /// A required JSON name looked up in one of the loader's enum tables, refused with every name
    /// the table knows. A table rather than <c>Enum.TryParse</c>, which accepts <c>"42"</c>.
    /// </summary>
    private static T? Named<T>(
        IReadOnlyDictionary<string, T> table, string noun, string? value, string path, string at,
        List<ContentError> errors)
        where T : struct, Enum
    {
        var name = Required(value, path, at, errors);
        if (name is null)
        {
            return null;
        }

        if (!table.TryGetValue(name, out var found))
        {
            errors.Add(new ContentError(
                path, at, $"'{name}' is not a {noun}. Known: {string.Join(", ", table.Keys)}."));
            return null;
        }

        return found;
    }

    private static string? Id(
        string? value, string path, string at, HashSet<string> seen, List<ContentError> errors)
    {
        var id = Required(value, path, $"{at}.id", errors);
        if (id is null)
        {
            return null;
        }

        if (!IdPattern.IsMatch(id))
        {
            errors.Add(new ContentError(
                path, $"{at}.id", $"'{id}' does not match {ContentCatalog.IdPattern}."));
            return null;
        }

        if (!seen.Add(id))
        {
            errors.Add(new ContentError(path, $"{at}.id", $"'{id}' is declared twice."));
            return null;
        }

        return id;
    }

    private static string? Required(string? value, string path, string at, List<ContentError> errors)
    {
        if (!string.IsNullOrEmpty(value))
        {
            return value;
        }

        errors.Add(new ContentError(path, at, "is required."));
        return null;
    }

    private static bool? Flag(bool? value, string path, string at, List<ContentError> errors)
    {
        if (value is null)
        {
            errors.Add(new ContentError(path, at, "is required."));
        }

        return value;
    }

    private static long? Positive(long? value, string path, string at, List<ContentError> errors)
    {
        if (value is null)
        {
            errors.Add(new ContentError(path, at, "is required."));
            return null;
        }

        if (value <= 0)
        {
            errors.Add(new ContentError(path, at, $"is {value}; it has to be positive."));
            return null;
        }

        return value;
    }

    /// <summary>
    /// A positive count of things (bays, bots), read as an int because it is a count and no quantity,
    /// and refused past <see cref="int.MaxValue"/> rather than truncated: a limit that wrapped to a
    /// small or negative number would silently change how many a trip may carry.
    /// </summary>
    private static int? Count(long? value, string path, string at, List<ContentError> errors)
    {
        var positive = Positive(value, path, at, errors);
        if (positive is null)
        {
            return null;
        }

        if (positive > int.MaxValue)
        {
            errors.Add(new ContentError(path, at, $"is {positive}; it is a count and cannot pass {int.MaxValue}."));
            return null;
        }

        return (int)positive.Value;
    }

    private static long? NonNegative(long? value, string path, string at, List<ContentError> errors)
    {
        if (value is null)
        {
            errors.Add(new ContentError(path, at, "is required."));
            return null;
        }

        if (value < 0)
        {
            errors.Add(new ContentError(path, at, $"is {value}; it cannot be negative."));
            return null;
        }

        return value;
    }
}
