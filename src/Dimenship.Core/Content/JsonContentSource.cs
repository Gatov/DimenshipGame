using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Dimenship.Core.Content.Json;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Content;

/// <summary>
/// Reads a content tree into a catalog and its scenarios.
/// <para>
/// Two phases, and the second is the point. <b>Parse</b> turns each file into records: malformed
/// JSON, an unknown field and a fractional number are all errors here. <b>Link</b> looks up every
/// enum name, resolves every id against every other file and checks every invariant.
/// </para>
/// <para>
/// Errors are <b>collected, not thrown on the first one</b>. A content author fixing eleven
/// dangling item ids should see eleven messages, not eleven runs. That is the difference between
/// this and the engine constructor, which still throws — a constructor is meeting a programmer,
/// and an exception is the right shape for a programmer error.
/// </para>
/// </summary>
public sealed partial class JsonContentSource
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
        "targets.json",
        "tactics.json",
        "fittings.json",
        "purposes.json",
        "computers.json",
        "patterns.json",
    };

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
            ["combat"] = MissionKind.Combat,
        };

    private readonly IContentFileSystem _files;

    public JsonContentSource(IContentFileSystem files) => _files = files;

    public ContentLoadResult Load()
    {
        var errors = new List<ContentError>();

        var read = new ContentFields(ManifestPath, errors);
        var manifest = Parse(read, ContentJsonContext.Default.ManifestFile);
        if (manifest is null)
        {
            return ContentLoadResult.Failed(errors);
        }

        var version = read.Required(manifest.ContentVersion, "contentVersion");
        var files = ManifestCatalogFiles(manifest, read, errors);
        if (manifest.Scenarios is not { Count: > 0 })
        {
            read.Refuse("scenarios", "no scenarios are listed.");
        }

        if (errors.Count > 0)
        {
            return ContentLoadResult.Failed(errors);
        }

        // Parse everything before linking anything. Linking against a file that failed to parse
        // reports the same dangling id once per reference, which buries the one error that matters.
        var items = Parse(files["items.json"], ContentJsonContext.Default.ItemsFile);
        var schematics = Parse(files["schematics.json"], ContentJsonContext.Default.SchematicsFile);
        var facilities = Parse(files["facilities.json"], ContentJsonContext.Default.FacilitiesFile);
        var transports = Parse(files["transports.json"], ContentJsonContext.Default.TransportsFile);
        var storages = Parse(files["storages.json"], ContentJsonContext.Default.StoragesFile);
        var sinks = Parse(files["sinks.json"], ContentJsonContext.Default.SinksFile);
        var reactors = Parse(files["reactors.json"], ContentJsonContext.Default.ReactorsFile);
        var programs = Parse(files["programs.json"], ContentJsonContext.Default.ProgramsFile);
        var strata = Parse(files["strata.json"], ContentJsonContext.Default.StrataFile);
        var targets = Parse(files["targets.json"], ContentJsonContext.Default.TargetKindsFile);
        var tactics = Parse(files["tactics.json"], ContentJsonContext.Default.TacticsFile);
        var fittings = Parse(files["fittings.json"], ContentJsonContext.Default.FittingsFile);
        var purposes = Parse(files["purposes.json"], ContentJsonContext.Default.PurposesFile);
        var computers = Parse(files["computers.json"], ContentJsonContext.Default.ComputersFile);
        var patterns = Parse(files["patterns.json"], ContentJsonContext.Default.PatternsFile);

        var scenarioSources = new List<(ScenarioFile File, ContentFields Read)>();
        foreach (var relative in manifest.Scenarios!)
        {
            var scenario = new ContentFields($"scenarios/{relative}", errors);
            if (Parse(scenario, ContentJsonContext.Default.ScenarioFile) is { } parsed)
            {
                scenarioSources.Add((parsed, scenario));
            }
        }

        if (errors.Count > 0)
        {
            return ContentLoadResult.Failed(errors);
        }

        var catalog = Link(
            version!, items!, schematics!, facilities!, transports!, storages!, sinks!, reactors!,
            programs!, strata!, targets!, tactics!, fittings!, purposes!, computers!, patterns!, files);

        var scenarios = LinkScenarios(catalog, scenarioSources);

        return errors.Count > 0
            ? ContentLoadResult.Failed(errors)
            : new ContentLoadResult(catalog, scenarios, errors);
    }

    /// <summary>The reader of each catalog file, by its name without a folder.</summary>
    private IReadOnlyDictionary<string, ContentFields> ManifestCatalogFiles(
        ManifestFile manifest, ContentFields read, List<ContentError> errors)
    {
        var byName = new Dictionary<string, ContentFields>();
        foreach (var relative in manifest.Catalog ?? Array.Empty<string>())
        {
            var name = relative.Split('/')[^1];
            if (!RequiredCatalogFiles.Contains(name))
            {
                read.Refuse("catalog", $"'{relative}' is not a catalog file this loader reads.");
                continue;
            }

            byName[name] = new ContentFields($"catalog/{relative}", errors);
        }

        foreach (var required in RequiredCatalogFiles)
        {
            if (!byName.TryGetValue(required, out var listed))
            {
                read.Refuse("catalog", $"'{required}' is not listed.");
            }
            else if (!_files.Exists(listed.File))
            {
                read.Refuse("catalog", $"'{required}' is listed but not present.");
            }
        }

        return byName;
    }

    private T? Parse<T>(ContentFields read, JsonTypeInfo<T> type) where T : class
    {
        if (!_files.Exists(read.File))
        {
            read.Refuse(string.Empty, "the file is missing.");
            return null;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize(_files.ReadAllText(read.File), type);
            if (parsed is null)
            {
                read.Refuse(string.Empty, "the file is empty.");
            }

            return parsed;
        }
        catch (JsonException failure)
        {
            // The message carries the position and the offending member; the reader carries the file.
            read.Refuse(failure.Path ?? string.Empty, failure.Message);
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
        TargetKindsFile targets,
        TacticsFile tactics,
        FittingsFile fittings,
        PurposesFile purposes,
        ComputersFile computers,
        PatternsFile patterns,
        IReadOnlyDictionary<string, ContentFields> read)
    {
        var kindList = LinkTargetKinds(targets, read["targets.json"]);
        var tacticList = LinkTactics(tactics, read["tactics.json"]);
        var itemList = LinkFrames(items, LinkItems(items, read["items.json"], out var scrap), read["items.json"]);
        var fittingList = LinkFittings(
            fittings, itemList, purposes.Purposes ?? Array.Empty<PurposeDto>(), scrap, read["fittings.json"]);
        var purposeList = LinkPurposes(purposes, itemList, fittingList, kindList, tacticList, read["purposes.json"]);
        var known = itemList.Select(i => i.Id).ToHashSet();
        var schematicList = LinkSchematics(schematics, known, read["schematics.json"]);
        var facilityList = LinkFacilities(facilities, known, read["facilities.json"]);
        var transportList = LinkTransports(transports, read["transports.json"]);
        var storageList = LinkStorages(storages, read["storages.json"]);
        var sinkList = LinkSinks(sinks, read["sinks.json"]);
        var reactorList = LinkReactors(reactors, itemList, read["reactors.json"]);
        var computerList = LinkComputers(computers, read["computers.json"]);
        var patternList = LinkPatterns(patterns, read["patterns.json"]);
        var stratumList = LinkStrata(strata, known, scrap, purposeList, facilityList, kindList, patternList, read["strata.json"]);
        CheckPieceWeights(itemList, schematicList, read["items.json"]);
        CheckLots(itemList, schematicList, read["schematics.json"]);
        CheckBots(itemList, schematicList, facilityList, stratumList, read);

        var (programList, swarmList) = LinkPrograms(
            programs, itemList, schematicList, facilityList, kindList, purposeList, tacticList, read["programs.json"]);
        CheckUnlocks(stratumList, strata, purposeList, purposes, fittingList, fittings, read);
        CheckFields(strata, stratumList, fittings, fittingList, programs, swarmList, read);

        var catalog = new ContentCatalog(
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
            TargetKinds = kindList,
            Tactics = tacticList,
            Fittings = fittingList,
            Purposes = purposeList,
            SwarmPrograms = swarmList,
            Computers = computerList,
            Patterns = patternList,
        };
        CheckFinds(catalog, tactics, targets, programs, strata, read);
        return catalog;
    }

    /// <summary>
    /// The kinds of thing a bot can target (target picker spec, Decision 2), in file order. A number property is in
    /// <c>kg</c>, <c>m</c> or <c>count</c> and lists no values; a tag lists its values and has no unit. A kind may not
    /// declare <c>distance</c> or <c>locks</c>, which the engine works out for every kind: declared too, a program could
    /// read one value and the engine fly by another.
    /// </summary>
    private static IReadOnlyList<TargetKind> LinkTargetKinds(TargetKindsFile file, ContentFields read)
    {
        var result = new List<TargetKind>();
        var seen = new HashSet<string>();
        foreach (var (dto, at) in read.Each(file.TargetKinds, "targetKinds"))
        {
            var before = read.Faults;
            var id = read.Id(dto.Id, at, seen);
            var label = read.Required(dto.Label, $"{at}.label");
            var properties = new List<TargetProperty>();
            var named = new HashSet<string>();
            foreach (var (written, where) in read.Each(dto.Properties, $"{at}.properties"))
            {
                if (Property(written, where, named) is { } property)
                {
                    properties.Add(property);
                }
            }

            if (read.Faults == before)
            {
                result.Add(new TargetKind(new TargetKindId(id!), label!, properties));
            }
        }

        return result;

        TargetProperty? Property(TargetPropertyDto dto, string at, HashSet<string> named)
        {
            var before = read.Faults;
            var id = read.Id(dto.Id, at, named);
            if (id is not null && TargetProperties.Derived.Any(p => p.Id == id))
            {
                read.Refuse($"{at}.id", $"'{id}' is worked out by the engine for every kind; a kind does not declare it.");
            }

            var label = read.Required(dto.Label, $"{at}.label");
            PropertyType? type = dto.Type switch
            {
                "number" => PropertyType.Number,
                "tag" => PropertyType.Tag,
                _ => null,
            };
            if (type is null)
            {
                read.Refuse($"{at}.type", dto.Type is null ? "is required." : $"'{dto.Type}' is not one of number, tag.");
            }
            else if (type == PropertyType.Number)
            {
                if (dto.Unit is null || !TargetProperty.Units.Contains(dto.Unit))
                {
                    read.Refuse(
                        $"{at}.unit",
                        dto.Unit is null ? "is required on a number." : $"'{dto.Unit}' is not one of {string.Join(", ", TargetProperty.Units)}.");
                }

                if (dto.Values is not null)
                {
                    read.Refuse($"{at}.values", "is for a tag; a number has no list of values.");
                }
            }
            else
            {
                if (dto.Unit is not null)
                {
                    read.Refuse($"{at}.unit", "is for a number; a tag has no unit.");
                }

                if (dto.Values is not { Count: > 0 })
                {
                    read.Refuse($"{at}.values", "is required on a tag: the ids it may be.");
                }
                else
                {
                    var values = new HashSet<string>();
                    for (var k = 0; k < dto.Values.Count; k++)
                    {
                        if (dto.Values[k] is not { } value || !ContentFields.IsId(value) || !values.Add(value))
                        {
                            read.Refuse($"{at}.values[{k}]", $"'{dto.Values[k]}' is no new id matching {ContentCatalog.IdPattern}.");
                        }
                    }
                }
            }

            return read.Faults == before
                ? new TargetProperty(id!, label!, type!.Value, dto.Unit, dto.Values ?? Array.Empty<string>()) { ToFind = dto.Find == true }
                : null;
        }
    }

    /// <summary>The kinds of facility a program may be for, by the names <see cref="FacilityTypes"/> has.</summary>
    private static readonly IReadOnlyDictionary<string, FacilityType> ProgramKinds =
        FacilityTypes.Where(t => ProgramCheck.HasPrograms(t.Value)).ToDictionary(t => t.Key, t => t.Value);

    /// <summary>
    /// What a program's <c>for</c> names: a kind of facility by its type word, or a purpose by its id (bot equipment spec,
    /// Decision 4). Any other word, a frame's id with them, is an error naming the path.
    /// </summary>
    private static ProgramFor? ProgramKindOf(
        string? word, IReadOnlyList<PurposeDefinition> purposes, string at, ContentFields read)
    {
        if (word is not null && ProgramKinds.TryGetValue(word, out var facility))
        {
            return ProgramFor.Of(facility);
        }

        if (word is not null && purposes.FirstOrDefault(p => p.Id.Value == word) is { } purpose)
        {
            return ProgramFor.OfPurpose(purpose.Id);
        }

        // It names neither, and the refusal lists the kinds of facility.
        read.Named(ProgramKinds, "kind of facility or purpose a program can be for", word, at);
        return null;
    }

    /// <summary>
    /// The programs (facility programs spec, Decisions 1 and 8), in file order. Each
    /// says which kind of facility it is for, and the first of a kind is what that kind starts on, so every
    /// kind of commandable facility needs one. The words are <see cref="ProgramJson"/>'s and what they may say is
    /// <see cref="ProgramCheck"/>'s, the same two a save and the player's draft go through, so a misspelled word
    /// or a factory told to unload is a collected error naming its path, never a step a facility silently skips.
    /// <para>
    /// The swarms' programs (drone swarm spec, Decision 10) are read by the same rules into a list of their own. No id is in
    /// both, or a find that put one in the player's library would give the library two of a name.
    /// </para>
    /// </summary>
    private static (IReadOnlyList<FacilityProgram> Programs, IReadOnlyList<FacilityProgram> Swarm) LinkPrograms(
        ProgramsFile file, IReadOnlyList<ItemDefinition> items, IReadOnlyList<SchematicDefinition> schematics,
        IReadOnlyList<FacilityArchetype> facilities, IReadOnlyList<TargetKind> kinds, IReadOnlyList<PurposeDefinition> purposes,
        IReadOnlyList<TacticDefinition> tactics, ContentFields read)
    {
        var seen = new HashSet<string>();
        if (file.Programs is not { Count: > 0 })
        {
            read.Refuse("programs", "declares no program; the first for a kind of facility is what that kind starts on.");
            return (Array.Empty<FacilityProgram>(), Array.Empty<FacilityProgram>());
        }

        List<FacilityProgram> Read(IReadOnlyList<ProgramDto>? written, string list)
        {
            var result = new List<FacilityProgram>();
            foreach (var (dto, at) in read.Each(written, list))
            {
                var before = read.Faults;
                var id = read.Id(dto.Id, at, seen);
                var label = read.Required(dto.Label, $"{at}.label");
                var rules = ProgramJson.Read(dto.Rules, (where, message) => read.Refuse($"{at}.{where}", message));
                if (ProgramKindOf(dto.For, purposes, $"{at}.for", read) is { } kind && rules is not null)
                {
                    foreach (var fault in ProgramCheck.Faults(kind, rules, items, schematics, kinds, purposes, tactics))
                    {
                        read.Refuse($"{at}.{fault.Path}", fault.Message);
                    }

                    if (read.Faults == before)
                    {
                        result.Add(new FacilityProgram(new ProgramId(id!), label!, kind, rules));
                    }
                }
            }

            return result;
        }

        var programs = Read(file.Programs, "programs");
        var swarm = Read(file.SwarmPrograms, "swarmPrograms");

        // Read off what the file says and not off what linked, so a kind whose one program was refused is
        // told about the program and not also that it has none.
        foreach (var (name, kind) in ProgramKinds)
        {
            if (facilities.FirstOrDefault(f => f.Commandable && f.Type == kind) is { } facility
                && file.Programs.All(p => p.For != name))
            {
                read.Refuse("programs", $"has no program for {name}, and {facility.Label} needs one to start on.");
            }
        }

        return (programs, swarm);
    }

    private static IReadOnlyList<ItemDefinition> LinkItems(ItemsFile file, ContentFields read, out ItemId? scrap)
    {
        var result = new List<ItemDefinition>();
        var seen = new HashSet<string>();
        scrap = null;

        foreach (var (dto, at) in read.Each(file.Items, "items"))
        {
            var before = read.Faults;
            var id = read.Id(dto.Id, at, seen);
            var label = read.Required(dto.Label, $"{at}.label");
            var capacity = read.Positive(dto.HoldCapacity, $"{at}.holdCapacity");

            // Required, never defaulted: a bot whose author forgot the flag would be an ordinary
            // stored good, and nothing would say a launch could not find it.
            var bot = read.Required(dto.Bot, $"{at}.bot");

            // Required as well: an item whose author forgot its unit would be written in one nobody
            // chose. Exactly two spellings, so a "t" or a "KG" is a collected error and not a guess.
            var unit = ItemUnitOf(dto.Unit, $"{at}.unit", read);

            // Whether a counted item needs one depends on the schematics, which are linked after the
            // items (CheckPieceWeights). What can be said here is that a weight is a weight.
            if (dto.PieceWeight is { } weight)
            {
                if (unit == ItemUnit.Kilogram)
                {
                    read.Refuse($"{at}.pieceWeight", "is for a counted item; a kilogram already weighs a kilogram.");
                }
                else if (weight <= 0)
                {
                    read.Refuse($"{at}.pieceWeight", $"is {weight}; it has to be positive.");
                }
            }

            if (read.Faults > before)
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
                read.Refuse($"{at}.scrap", "is for a weighed item: a cancelled run's scrap is its inputs' weight in kilograms.");
            }
            else if (dto.Scrap == true && bot!.Value)
            {
                read.Refuse($"{at}.scrap", "is not a bot: scrap goes home to storage, which takes no bot.");
            }
            else if (dto.Scrap == true && scrap is not null)
            {
                read.Refuse($"{at}.scrap", $"'{scrap}' is already the vessel's scrap; only one item may be.");
            }
            else if (dto.Scrap == true)
            {
                scrap = new ItemId(id!);
            }

            result.Add(new ItemDefinition(new ItemId(id!), label!, capacity!.Value, unit!.Value, bot!.Value, dto.PieceWeight));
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
        ContentFields read)
    {
        foreach (var (item, at) in read.Each(items, "items"))
        {
            if (item.Unit != ItemUnit.Count || item.PieceWeight is not null)
            {
                continue;
            }

            var user = schematics.FirstOrDefault(s =>
                s.RequiredFacilityType == FacilityType.Factory && s.Inputs.Any(input => input.Item == item.Id));
            if (user is not null)
            {
                read.Refuse(
                    $"{at}.pieceWeight",
                    $"is required: '{item.Id}' is counted and '{user.Id}' consumes it in a factory, " +
                    "and a cancelled run is scrapped by weight.");
            }
        }
    }

    private static ItemUnit? ItemUnitOf(string? value, string at, ContentFields read)
    {
        switch (value)
        {
            case "kg":
                return ItemUnit.Kilogram;
            case "count":
                return ItemUnit.Count;
            case null:
                read.Refuse(at, "is required: the unit an item is measured in, \"kg\" or \"count\".");
                return null;
            default:
                read.Refuse(at, $"Unknown unit '{value}': an item is measured in \"kg\" or \"count\".");
                return null;
        }
    }

    /// <summary>
    /// A product counted in pieces is made in whole pieces (batch size spec, Decision 2). A lot of half a piece would put half a
    /// bulkhead in storage, which nothing can take, whenever a run was of an odd number of them.
    /// </summary>
    private static void CheckLots(
        IReadOnlyList<ItemDefinition> items, IReadOnlyList<SchematicDefinition> schematics, ContentFields read)
    {
        foreach (var (recipe, at) in read.Each(schematics, "schematics"))
        {
            var made = recipe.Output;
            if (made.Quantity % Units.MilliPerUnit != 0 && items.FirstOrDefault(i => i.Id == made.Item)?.Unit == ItemUnit.Count)
            {
                read.Refuse(
                    $"{at}.output.quantity",
                    $"'{made.Item}' is counted in pieces, so it is made in whole ones, not {made.Quantity} milli-units.");
            }
        }
    }

    /// <summary>
    /// The catalog's bot rules. No schematic makes or takes a bot: one is built from a design, and a unit a recipe made would
    /// reach the hangar with nothing to say what it was fitted with. It is never a construction unit, which commissions a slot out of a facility's own
    /// buffer and so would never reach the hangar. And it is never a stratum yield, because a
    /// mission lands its yield in a pad's hold, which takes no bot.
    /// </summary>
    private static void CheckBots(
        IReadOnlyList<ItemDefinition> items,
        IReadOnlyList<SchematicDefinition> schematics,
        IReadOnlyList<FacilityArchetype> facilities,
        IReadOnlyList<StratumDefinition> strata,
        IReadOnlyDictionary<string, ContentFields> read)
    {
        var recipes = read["schematics.json"];
        var machines = read["facilities.json"];
        var sites = read["strata.json"];
        foreach (var item in items.Where(i => i.Bot))
        {
            foreach (var (recipe, at) in recipes.Each(schematics, "schematics"))
            {
                if (recipe.Output.Item == item.Id)
                {
                    recipes.Refuse($"{at}.output", $"'{item.Id}' is a bot, and a bot is built from its frame and fittings, never by a schematic.");
                }

                if (recipe.Inputs.Any(input => input.Item == item.Id))
                {
                    recipes.Refuse($"{at}.inputs", $"'{item.Id}' is a bot, and a bot is no material.");
                }
            }

            foreach (var (facility, at) in machines.Each(facilities, "facilities"))
            {
                if (facility.ConstructionUnit == item.Id)
                {
                    machines.Refuse(
                        $"{at}.constructionUnit",
                        $"'{item.Id}' is a bot, and a construction unit is built into a slot and never reaches the hangar.");
                }
            }

            foreach (var (site, at) in sites.Each(strata, "strata"))
            {
                if (site.Yields.Any(y => y.Item == item.Id))
                {
                    sites.Refuse(
                        $"{at}.yields", $"'{item.Id}' is a bot, and a mission lands its yield in a pad's hold, which takes none.");
                }
            }
        }
    }

    private static IReadOnlyList<SchematicDefinition> LinkSchematics(
        SchematicsFile file, HashSet<ItemId> items, ContentFields read)
    {
        var result = new List<SchematicDefinition>();
        var seen = new HashSet<string>();

        foreach (var (dto, at) in read.Each(file.Schematics, "schematics"))
        {
            var id = read.Id(dto.Id, at, seen);
            var output = read.Amount(dto.Output, $"{at}.output", items);
            var energy = read.Positive(dto.Energy, $"{at}.energy");
            var type = read.Named(FacilityTypes, "facility type", dto.RequiredFacilityType, $"{at}.requiredFacilityType");

            var inputs = new List<ItemAmount>();
            foreach (var (written, where) in read.Each(dto.Inputs, $"{at}.inputs"))
            {
                if (read.Amount(written, where, items) is { } input)
                {
                    inputs.Add(input);
                }
            }

            // Longer cycles stay the planner's business; it already reports them as a
            // cyclic-schematic shortage. A schematic that eats its own output is the
            // one case no plan can route around.
            foreach (var input in inputs.Where(i => i.Item == output?.Item))
            {
                read.Refuse(at, $"consumes its own output '{input.Item}'.");
            }

            if (id is null || output is null || energy is null || type is null)
            {
                continue;
            }

            result.Add(new SchematicDefinition
            {
                Id = new SchematicId(id),
                Output = output.Value,
                Inputs = inputs,
                Energy = new EnergyAmount(energy.Value),
                RequiredFacilityType = type.Value,
                ByRequestOnly = dto.ByRequestOnly ?? false,
            });
        }

        return result;
    }

    private static IReadOnlyList<FacilityArchetype> LinkFacilities(
        FacilitiesFile file, HashSet<ItemId> items, ContentFields read)
    {
        var result = new List<FacilityArchetype>();
        var seen = new HashSet<string>();

        foreach (var (dto, at) in read.Each(file.Facilities, "facilities"))
        {
            var id = read.Id(dto.Id, at, seen);
            var label = read.Required(dto.Label, $"{at}.label");
            var type = read.Named(FacilityTypes, "facility type", dto.Type, $"{at}.type");
            var draw = read.NonNegative(dto.StandingPowerDraw, $"{at}.standingPowerDraw");
            var switchOver = read.NonNegative(dto.SwitchOverTicks, $"{at}.switchOverTicks");
            var buffer = read.Positive(dto.BufferPermille, $"{at}.bufferPermille");
            var coresStanding = read.NonNegative(dto.CoresStanding, $"{at}.coresStanding");
            var coresWorking = CoresWorking(dto.CoresWorking, type, $"{at}.coresWorking", read);
            var commandable = read.Required(dto.Commandable, $"{at}.commandable");
            var purpose = read.Required(dto.Purpose, $"{at}.purpose");

            ItemId? constructionUnit = null;
            if (dto.ConstructionUnit is { } unitId)
            {
                var item = new ItemId(unitId);
                if (!items.Contains(item))
                {
                    read.Refuse($"{at}.constructionUnit", $"no item '{unitId}'.");
                }
                else
                {
                    constructionUnit = item;
                }
            }

            // A dock makes nothing, so it has no run, and a machine that makes anything has both numbers of one. The craft
            // belongs to the pad that launches it, so a dock must say how much its craft carries and how many bays it has,
            // and nothing else may claim either.
            MachineRun? run = null;
            long? craftHold = null;
            int? craftBays = null;
            if (type == FacilityType.MissionDock)
            {
                Refuse(dto.RunTicks, "runTicks", "a mission_dock makes nothing, so it has no run.");
                Refuse(dto.RunEnergy, "runEnergy", "a mission_dock makes nothing, so it has no run.");
                craftHold = read.Positive(dto.CraftHold, $"{at}.craftHold");
                craftBays = read.Count(dto.CraftBays, $"{at}.craftBays");
            }
            else
            {
                var ticks = read.Positive(dto.RunTicks, $"{at}.runTicks");
                var energy = read.Positive(dto.RunEnergy, $"{at}.runEnergy");
                run = ticks is { } takes && energy is { } delivers ? new MachineRun(takes, delivers) : null;
                Refuse(dto.CraftHold, "craftHold", "only a mission_dock has a craft hold.");
                Refuse(dto.CraftBays, "craftBays", "only a mission_dock has craft bays.");
            }

            void Refuse(long? value, string field, string why)
            {
                if (value is not null)
                {
                    read.Refuse($"{at}.{field}", why);
                }
            }

            if (id is null || label is null || type is null || draw is null
                || switchOver is null || buffer is null || commandable is null || purpose is null
                || coresStanding is null || coresWorking is null
                || (run is null && (craftHold is null || craftBays is null)))
            {
                continue;
            }

            result.Add(new FacilityArchetype(
                new FacilityArchetypeId(id), label, type.Value, run, draw.Value,
                switchOver.Value, buffer.Value, commandable.Value, constructionUnit, purpose, craftHold, craftBays)
            {
                CoresStanding = coresStanding.Value,
                CoresWorking = coresWorking.Value,
            });
        }

        return result;
    }

    /// <summary>
    /// What a facility uses of the computer while it works (micro-cores spec, Decision 2). A dock says 0, since it is never
    /// working and any other number would be one nobody reads; every other type says more, since one that worked for nothing
    /// would never wait and the computer's limit would not hold for it.
    /// </summary>
    private static long? CoresWorking(long? value, FacilityType? type, string at, ContentFields read)
    {
        if (type != FacilityType.MissionDock)
        {
            return read.Positive(value, at);
        }

        if (value > 0)
        {
            read.Refuse(at, $"is {value}; a mission_dock is never working, so it has to be 0.");
            return null;
        }

        return read.NonNegative(value, at);
    }

    /// <summary>
    /// The computers in file order, which may be none: a vessel may have no computer. Neither service may need more than the
    /// computer has, or its button would stay off for a reason no player could do anything about.
    /// </summary>
    private static IReadOnlyList<ComputerDefinition> LinkComputers(ComputersFile file, ContentFields read)
    {
        var result = new List<ComputerDefinition>();
        var seen = new HashSet<string>();

        foreach (var (dto, at) in read.Each(file.Computers, "computers"))
        {
            var id = read.Id(dto.Id, at, seen);
            var label = read.Required(dto.Label, $"{at}.label");
            var capacity = read.Positive(dto.Capacity, $"{at}.capacity");
            var draw = read.NonNegative(dto.PowerDraw, $"{at}.powerDraw");
            var perCore = read.NonNegative(dto.PowerPerCore, $"{at}.powerPerCore");
            var perStep = read.NonNegative(dto.PerProgramStep, $"{at}.perProgramStep");
            var simulation = Need(dto.Simulation, "simulation");
            var research = Need(dto.Research, "research");
            var scan = ScanOf(dto.Scan, $"{at}.scan", read);

            if (id is null || label is null || capacity is null || draw is null || perCore is null || perStep is null
                || simulation is null || research is null || scan is null)
            {
                continue;
            }

            result.Add(new ComputerDefinition(
                new ComputerId(id), label, capacity.Value, draw.Value, perCore.Value, perStep.Value, simulation.Value, research.Value,
                scan));

            long? Need(long? value, string field)
            {
                var need = read.Positive(value, $"{at}.{field}");
                if (need > capacity)
                {
                    read.Refuse($"{at}.{field}", $"needs {need} and the computer has {capacity}, so it could never start.");
                    return null;
                }

                return need;
            }
        }

        return result;
    }

    /// <summary>
    /// A computer's scan. Required, since a computer that said nothing of one would leave a site that has to be found with no way to it.
    /// </summary>
    private static ComputerScan? ScanOf(ComputerScanDto? dto, string at, ContentFields read)
    {
        if (dto is null)
        {
            read.Refuse(at, "is required.");
            return null;
        }

        var work = read.Positive(dto.WorkTicks, $"{at}.workTicks");
        var unlockValid = read.StoryFlag(dto.Unlock, $"{at}.unlock");
        return work is null || !unlockValid ? null : new ComputerScan(work.Value, dto.Unlock);
    }

    private static IReadOnlyList<TransportArchetype> LinkTransports(TransportsFile file, ContentFields read)
    {
        var result = new List<TransportArchetype>();
        var seen = new HashSet<string>();

        foreach (var (dto, at) in read.Each(file.Transports, "transports"))
        {
            var id = read.Id(dto.Id, at, seen);
            var label = read.Required(dto.Label, $"{at}.label");
            var throughput = read.Positive(dto.ThroughputPerTick, $"{at}.throughputPerTick");
            var draw = read.NonNegative(dto.StandingPowerDraw, $"{at}.standingPowerDraw");

            if (id is not null && label is not null && throughput is not null && draw is not null)
            {
                result.Add(new TransportArchetype(new TransportArchetypeId(id), label, throughput.Value, draw.Value));
            }
        }

        return result;
    }

    private static IReadOnlyList<StorageArchetype> LinkStorages(StoragesFile file, ContentFields read)
    {
        var result = new List<StorageArchetype>();
        var seen = new HashSet<string>();

        foreach (var (dto, at) in read.Each(file.Storages, "storages"))
        {
            var id = read.Id(dto.Id, at, seen);
            var label = read.Required(dto.Label, $"{at}.label");
            var capacity = read.Positive(dto.CapacityPermille, $"{at}.capacityPermille");

            if (id is not null && label is not null && capacity is not null)
            {
                result.Add(new StorageArchetype(new StorageArchetypeId(id), label, capacity.Value));
            }
        }

        return result;
    }

    private static IReadOnlyList<PowerSinkDefinition> LinkSinks(SinksFile file, ContentFields read)
    {
        var result = new List<PowerSinkDefinition>();
        var seen = new HashSet<string>();

        foreach (var (dto, at) in read.Each(file.Sinks, "sinks"))
        {
            var id = read.Id(dto.Id, at, seen);
            var label = read.Required(dto.Label, $"{at}.label");
            var draw = read.NonNegative(dto.PowerDraw, $"{at}.powerDraw");

            if (id is not null && label is not null && draw is not null)
            {
                result.Add(new PowerSinkDefinition(new PowerSinkId(id), label, draw.Value));
            }
        }

        return result;
    }

    private static IReadOnlyList<ReactorArchetype> LinkReactors(
        ReactorsFile file, IReadOnlyList<ItemDefinition> items, ContentFields read)
    {
        var result = new List<ReactorArchetype>();
        var seen = new HashSet<string>();

        foreach (var (dto, at) in read.Each(file.Reactors, "reactors"))
        {
            var id = read.Id(dto.Id, at, seen);
            var label = read.Required(dto.Label, $"{at}.label");
            var fuel = read.Known(dto.Fuel, "item", $"{at}.fuel", name => items.FirstOrDefault(i => i.Id.Value == name));
            var perTick = read.Positive(dto.FuelPerTick, $"{at}.fuelPerTick");
            var perFuel = read.Positive(dto.EnergyPerFuel, $"{at}.energyPerFuel");
            var ceiling = read.Positive(dto.CapacityCeiling, $"{at}.capacityCeiling");

            if (id is not null && label is not null && fuel is not null && perTick is not null && perFuel is not null && ceiling is not null)
            {
                result.Add(new ReactorArchetype(
                    new ReactorArchetypeId(id), label, fuel.Id, perTick.Value, perFuel.Value, ceiling.Value));
            }
        }

        return result;
    }

    private static IReadOnlyList<StratumDefinition> LinkStrata(
        StrataFile file, HashSet<ItemId> items, ItemId? scrap, IReadOnlyList<PurposeDefinition> purposes,
        IReadOnlyList<FacilityArchetype> facilities, IReadOnlyList<TargetKind> kinds, IReadOnlyList<PatternDefinition> patterns, ContentFields read)
    {
        var result = new List<StratumDefinition>();
        var seen = new HashSet<string>();
        var toFind = new HashSet<string>();

        foreach (var (dto, at) in read.Each(file.Strata, "strata"))
        {
            var id = read.Id(dto.Id, at, seen);
            var label = read.Required(dto.Label, $"{at}.label");
            var transit = read.Positive(dto.TransitTicks, $"{at}.transitTicks");
            var (work, field) = Work(dto, at, kinds, read);
            var energy = read.NonNegative(dto.EnergyCost, $"{at}.energyCost");
            var hazard = read.NonNegative(dto.HazardPermille, $"{at}.hazardPermille");
            var kind = read.Named(MissionKinds, "mission kind", dto.Kind, $"{at}.kind");
            var botLimit = read.Count(dto.BotLimit, $"{at}.botLimit");
            var unlockValid = read.StoryFlag(dto.Unlock, $"{at}.unlock");
            var disguiseValid = Disguise(dto, patterns, $"{at}.disguise", read);
            if (dto.Gravity == true && dto.Field is not null)
            {
                read.Refuse($"{at}.gravity", "is on a field, whose bots fly through the void; only a timed site has it.");
            }

            long? goodFor = null;
            if (dto.Scan is { } found)
            {
                goodFor = read.Positive(found.GoodForTicks, $"{at}.scan.goodForTicks");

                // Above it, so the first waits for none and no two wait for each other: a scan always has something to find.
                if (found.After is { } after && !toFind.Contains(after))
                {
                    read.Refuse($"{at}.scan.after", $"'{after}' is no site above this one that a scan finds.");
                }

                if (dto.Id is { } named)
                {
                    toFind.Add(named);
                }
            }

            var purpose = SitePurpose(dto.Purpose, purposes, $"{at}.purpose", read);

            var yields = new List<ItemAmount>();
            foreach (var (written, where) in read.Each(dto.Yields, $"{at}.yields"))
            {
                if (read.Amount(written, where, items, dto.Field is { } authored && IsWithoutRocks(authored)) is { } yielded)
                {
                    yields.Add(yielded);
                }
            }

            // From here on every fault is one the site is left out for. A yield that could not be read is told of and the
            // site kept.
            var before = read.Faults;
            if (field is not null && dto.Yields?.Count != 1)
            {
                read.Refuse($"{at}.yields", "a field site yields exactly one item.");
            }
            else if (field is not null && yields.Count == 1 && yields[0].Quantity != field.LeastTotal)
            {
                read.Refuse($"{at}.yields", $"is {yields[0].Quantity}; a field site yields its least total, {field.LeastTotal}.");
            }

            // One trip lands one item, and what a drone leaves is Scrap wherever it is.
            if (field?.Swarm is { Drone.Scrap: > 0 } && yields.Count == 1 && yields[0].Item != scrap)
            {
                read.Refuse(
                    $"{at}.yields", $"'{yields[0].Item}' is not the vessel's scrap, which is what the drones there leave; a trip lands one item.");
            }

            // A trip lands what the least total and the craft's hold both allow. With no hold the smaller of the two, no
            // trip is ever stopped by a full craft, and a field richer than its least would leave rocks for no reason the
            // report could give. Of the rocks alone, where a swarm leaves scrap too: a field is as rich as its seed makes it,
            // and scrap is there only once it is fought for.
            if (field is { HasRocks: true } && facilities.Min(f => f.CraftHold) is { } smallest && smallest >= field.LeastTotal)
            {
                read.Refuse(
                    $"{at}.field.leastTotal",
                    $"is {field.LeastTotal}; it has to be more than the smallest craft's hold, {smallest}, or no trip fills one.");
            }

            if (field is not null && botLimit > FieldRules.PlacesAtARock)
            {
                read.Refuse(
                    $"{at}.botLimit", $"is {botLimit}; bots work a rock from {FieldRules.PlacesAtARock} places round it, so no more go to a field.");
            }

            // A field is worked by bots flying their programs: a field site that takes none would launch an empty craft
            // and land nothing, with nothing said. And they pick its rocks by a program for their purpose, so one that
            // cannot target them would fly nowhere.
            if (field is not null && dto.Purpose is { Length: 0 })
            {
                read.Refuse($"{at}.purpose", "is empty; a field site is worked by bots.");
            }
            else if (field is { HasRocks: true } && purpose is { } sent && !sent.Targets.Contains(field.Kind))
            {
                read.Refuse($"{at}.purpose", $"'{sent.Id}' does not target {field.Kind}; the purpose of a field site lists its kind in its targets.");
            }
            else if (field?.Swarm is { } swarm && purpose is { } fights && !fights.Targets.Contains(swarm.Kind))
            {
                read.Refuse(
                    $"{at}.purpose", $"'{fights.Id}' does not target {swarm.Kind}; the purpose of a site with a swarm lists its kind in its targets.");
            }
            else if (field?.Swarm is { Drone.Scrap: > 0 } leaves && purpose is { } hauls && !hauls.Targets.Contains(leaves.ScrapKind))
            {
                // Nobody could write a program that fetches it, the pad's hold would keep room for it all the same, and a crew
                // that won would wait over it to the work limit.
                read.Refuse(
                    $"{at}.purpose",
                    $"'{hauls.Id}' does not target {leaves.ScrapKind}; the purpose of a site whose drones leave scrap lists its kind in its targets.");
            }

            if (read.Faults > before || id is null || label is null || kind is null || transit is null
                || (work is null && field is null) || (purpose is null && dto.Purpose is not { Length: 0 })
                || energy is null || hazard is null || botLimit is null || !unlockValid || !disguiseValid
                || (dto.Scan is not null && goodFor is null))
            {
                continue;
            }

            result.Add(new StratumDefinition(
                new StratumId(id), label, kind.Value, purpose?.Id, yields, transit.Value,
                work, energy.Value, hazard.Value, botLimit.Value, dto.Unlock, field,
                dto.Disguise is { } worn ? new PatternId(worn) : null,
                goodFor is { } lasts ? new SiteScan(lasts, dto.Scan?.After is { } waits ? new StratumId(waits) : null) : null,
                dto.Gravity ?? false));
        }

        return result;
    }

    /// <summary>
    /// Whether a site's disguise can be worn there: a pattern <c>patterns.json</c> lists, at a timed site. A field that named one
    /// would promise a disguise for bots that fly about in the open.
    /// </summary>
    private static bool Disguise(StratumDto dto, IReadOnlyList<PatternDefinition> patterns, string at, ContentFields read)
    {
        if (dto.Disguise is not { } word)
        {
            return true;
        }

        var before = read.Faults;
        if (patterns.All(p => p.Id.Value != word))
        {
            read.Refuse(at, $"no pattern '{word}' in patterns.json.");
        }

        if (dto.Field is not null)
        {
            read.Refuse(at, "is on a field, whose bots work in the open; only a timed site has one.");
        }

        return read.Faults == before;
    }

    /// <summary>
    /// The purpose a site takes bots of (bot equipment spec, Decision 4), or null for one that takes none, which it says by an
    /// empty word. Required: a site whose author forgot the line would launch a craft with nobody aboard.
    /// </summary>
    private static PurposeDefinition? SitePurpose(
        string? word, IReadOnlyList<PurposeDefinition> purposes, string at, ContentFields read)
    {
        if (word is null)
        {
            read.Refuse(at, "is required: the purpose of the bots the site takes, or \"\" for none.");
            return null;
        }

        var purpose = purposes.FirstOrDefault(p => p.Id.Value == word);
        if (word.Length > 0 && purpose is null)
        {
            read.Refuse(at, $"'{word}' is no purpose in purposes.json.");
        }

        return purpose;
    }

    /// <summary>
    /// A site's work, authored exactly one way: <c>workTicks</c> for a timed site or <c>field</c> for a rock field.
    /// Both, or neither, is an error naming the site, never a silent choice of one, because the two say different
    /// things about how long the craft is away. Neither is answered when what was authored was refused.
    /// </summary>
    private static (long? Work, FieldRules? Field) Work(
        StratumDto dto, string at, IReadOnlyList<TargetKind> kinds, ContentFields read)
    {
        if (dto.Field is not null && dto.WorkTicks is not null)
        {
            read.Refuse($"{at}.field", "a site authors workTicks or field, not both.");
            return (null, null);
        }

        if (dto.Field is { } field)
        {
            return (null, Field(field, $"{at}.field", kinds, read));
        }

        if (dto.WorkTicks is null)
        {
            read.Refuse($"{at}.workTicks", "is required, unless the site authors a field.");
            return (null, null);
        }

        return (read.Positive(dto.WorkTicks, $"{at}.workTicks"), null);
    }

    /// <summary>
    /// A rock field (seeded rock field spec, Decision 2): the rules its rocks are grown by, each required. What is refused
    /// is what would leave a trip with a field that breaks its own rules, and be found out only by the seed that does it:
    /// sizes no load can be drawn between, a least total the rocks allowed cannot reach, and an area with no room for them.
    /// The last is counted on a grid of <c>gap</c> cells, whose corners are places that far apart. The most any number may
    /// be (<see cref="FieldRules.LargestLoad"/> and those beside it) is what lets a launch grow a field and work its trip out
    /// for any seed, with no sum wrapping and no wait the player would notice.
    /// <para>
    /// A field with a swarm may leave its rocks out, all their numbers together (<see cref="IsWithoutRocks"/>).
    /// </para>
    /// </summary>
    private static FieldRules? Field(RockFieldDto dto, string at, IReadOnlyList<TargetKind> kinds, ContentFields read)
    {
        var before = read.Faults;
        var unload = read.Positive(dto.UnloadTicks, FieldRules.LongestTicks, "ticks; an unloading lasts at most", $"{at}.unloadTicks");
        var limit = read.Positive(dto.WorkLimit, FieldRules.LongestWork, "ticks; a field's work lasts at most", $"{at}.workLimit");
        if (IsWithoutRocks(dto))
        {
            var alone = Swarm(dto.Swarm!, null, $"{at}.swarm", kinds, read);
            return read.Faults > before ? null : FieldRules.WithoutRocks(unload!.Value, limit!.Value, alone!);
        }

        var kind = Kind(dto.Kind, FieldRock.Carried, "rocks", $"{at}.kind", kinds, read);
        var sizes = Sizes(dto.Sizes, $"{at}.sizes", read);
        var total = read.Positive(dto.LeastTotal, $"{at}.leastTotal");
        if (total % Units.MilliPerUnit > 0)
        {
            // The load that makes the total up is raised by what is missing, and would be the one rock not in whole kilograms.
            read.Refuse($"{at}.leastTotal", $"is {total}; a field's total is a whole number of kilograms.");
        }

        var fewest = read.Count(dto.Fewest, $"{at}.fewest");
        var most = read.Count(dto.Most, $"{at}.most");
        read.AtMost(most, FieldRules.MostRocks, "rocks; a field has at most", $"{at}.most");
        var near = Distance(dto.Near, $"{at}.near", read);
        var far = Distance(dto.Far, $"{at}.far", read);
        var side = Distance(dto.Side, $"{at}.side", read);
        var gap = Distance(dto.Gap, $"{at}.gap", read);
        var stand = Distance(dto.Stand, $"{at}.stand", read);
        if (stand < FieldRules.LeastStand)
        {
            read.Refuse(
                $"{at}.stand",
                $"is {stand} mm; a bot stands {FieldRules.LeastStand} mm or more from a rock's centre, or the places round it run together.");
        }

        var swarm = dto.Swarm is { } drones ? Swarm(drones, kind?.Id, $"{at}.swarm", kinds, read) : null;
        if (read.Faults > before || total is not { } least || fewest is not { } few || most is not { } many
            || near is not { } from || far is not { } to || side is not { } half || gap is not { } apart
            || stand is not { } standing || unload is not { } unloading || limit is not { } worked)
        {
            return null;
        }

        if (few > many)
        {
            read.Refuse($"{at}.fewest", $"is {few}, more than the most rocks, {many}.");
        }

        // In 128 bits, because a size is any number an author types and a product that wrapped would pass.
        if ((Int128)many * sizes[^1] < least)
        {
            read.Refuse($"{at}.most", $"is {many}; that many rocks of the largest size, {sizes[^1]}, do not reach the least total, {least}.");
        }

        if (to < from)
        {
            read.Refuse($"{at}.far", $"is {to}, nearer than the nearest a rock lies, {from}.");
        }
        else if (((to - from) / apart + 1) * (2 * half / apart + 1) is var room && room < many)
        {
            read.Refuse($"{at}.gap", $"is {apart}; the area has room for {room} rocks that far apart, not {many}.");
        }

        return read.Faults > before
            ? null
            : new FieldRules(kind!.Id, sizes, least, few, many, from, to, half, apart, standing, unloading, worked, swarm);
    }

    /// <summary>
    /// The kind of target a field's rocks or drones are. It may declare only what they carry, or a program asking the kind
    /// for more would have no value to compare. The kind is answered even so, since what it is called is still known.
    /// </summary>
    private static TargetKind? Kind(
        string? word, IReadOnlyList<string> carried, string things, string at, IReadOnlyList<TargetKind> kinds, ContentFields read)
    {
        var kind = kinds.FirstOrDefault(k => k.Id.Value == word);
        if (kind is null)
        {
            read.Refuse(at, word is null ? $"is required: the kind of target its {things} are." : $"'{word}' is no kind of target in targets.json.");
        }
        else if (kind.Properties.FirstOrDefault(p => !carried.Contains(p.Id)) is { } missing)
        {
            var all = carried.Count == 0 ? "nothing" : string.Join(", ", carried);
            read.Refuse(at, $"'{kind.Id}' declares '{missing.Id}', which a field's {things} do not carry; they carry {all}.");
        }
        else if (kind.Properties.FirstOrDefault(p => p.Id == SwarmRules.AimsProperty) is { } aims && !aims.Values.SequenceEqual(SwarmRules.AimsValues))
        {
            read.Refuse(at, $"'{kind.Id}' declares '{aims.Id}', which is a tag of {string.Join(", ", SwarmRules.AimsValues)}, in that order.");
        }

        return kind;
    }

    /// <summary>
    /// A field's rock loads: at least two, rising, each a whole number of kilograms, because a load is drawn in whole
    /// kilograms between two neighbours and one of half a kilogram would be drawn as a rock of nothing.
    /// </summary>
    private static IReadOnlyList<long> Sizes(IReadOnlyList<long>? authored, string at, ContentFields read)
    {
        if (authored is not { Count: >= 2 })
        {
            read.Refuse(at, $"lists {authored?.Count ?? 0} sizes; a rock's load is drawn between two.");
            return Array.Empty<long>();
        }

        for (var j = 0; j < authored.Count; j++)
        {
            if (authored[j] <= 0 || authored[j] % Units.MilliPerUnit != 0)
            {
                read.Refuse($"{at}[{j}]", $"is {authored[j]}; a load is a whole number of kilograms, 1000 or more.");
            }
            else if (authored[j] > FieldRules.LargestLoad)
            {
                read.Refuse($"{at}[{j}]", $"is {authored[j]}; a rock's load is at most {FieldRules.LargestLoad}.");
            }
            else if (j > 0 && authored[j] <= authored[j - 1])
            {
                read.Refuse($"{at}[{j}]", $"is {authored[j]}, not more than the size before it, {authored[j - 1]}; sizes rise.");
            }
        }

        return authored;
    }

    /// <summary>A distance of a field, in millimetres: positive, and no longer than a flight's sums allow.</summary>
    private static long? Distance(long? value, string at, ContentFields read) =>
        read.Positive(value, FieldRules.LongestDistance, "mm; a field's distances are at most", at);

    /// <summary>
    /// Links every scenario and returns them in manifest order, which is the order the start screen
    /// offers them in. A scenario with a vessel of its own links first, so that one based on it can
    /// take that vessel whole; the result keeps declaration order regardless.
    /// <para>
    /// Ids are checked across files here, because a save names its scenario by id alone: two
    /// scenarios sharing one would load a game of one as the other, with nothing reported.
    /// </para>
    /// </summary>
    private static List<Scenario> LinkScenarios(ContentCatalog catalog, List<(ScenarioFile File, ContentFields Read)> sources)
    {
        var owners = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (file, read) in sources)
        {
            if (file.Id is { } id && !owners.TryAdd(id, read.File))
            {
                read.Refuse("id", $"'{id}' is also the id of {owners[id]}; a save names its scenario by id, so one would load as the other.");
            }
        }

        var linked = new Scenario?[sources.Count];
        var vessels = new Dictionary<string, Scenario>(StringComparer.Ordinal);
        for (var i = 0; i < sources.Count; i++)
        {
            var (file, read) = sources[i];
            if (file.BasedOn is not null)
            {
                continue;
            }

            // With its campaign fields applied before anything is based on it, so a scenario based on it
            // opens as it does unless it says otherwise.
            linked[i] = new VesselLink(catalog, file, read).Link() is { } own
                ? WithCampaign(catalog, own, file, read)
                : null;
            if (linked[i] is { } scenario)
            {
                vessels.TryAdd(scenario.Id, scenario);
            }
        }

        for (var i = 0; i < sources.Count; i++)
        {
            var (file, read) = sources[i];
            if (file.BasedOn is null)
            {
                continue;
            }

            // A based scenario's campaign fields are checked against the vessel it takes, so they are
            // applied after it is taken; an own vessel's were, after its vessel linked clean. Applied to
            // the linked record in both cases, which keeps one set of rules for the two.
            linked[i] = LinkBasedScenario(file, vessels, sources, read) is { } taken
                ? WithCampaign(catalog, taken, file, read)
                : null;
        }

        return linked.OfType<Scenario>().ToList();
    }

    /// <summary>
    /// What a scenario says of its campaign and not of its vessel, applied to the linked vessel, or null when any of it is refused: its
    /// <c>unfinished</c> (unfinished vessel spec, Decision 6), its <c>bots</c> and its <c>startSeed</c>
    /// (<c>docs/superpowers/specs/2026-12-30-pgc-demo-fights-design.md</c>, Decisions 1 and 6). That is why each is allowed beside
    /// <c>basedOn</c>. A file that leaves out the first two keeps the base's; a list of bots given replaces it.
    /// <para>
    /// Applied to the linked record, after the vessel's own rules have passed, rather than inside
    /// <see cref="VesselLink"/>: a based scenario has no storages or routes of its own to check
    /// against, and two copies of these rules, one per kind of scenario, would drift.
    /// </para>
    /// </summary>
    private static Scenario? WithCampaign(ContentCatalog catalog, Scenario scenario, ScenarioFile file, ContentFields read)
    {
        var before = read.Faults;
        var bots = file.Bots is null ? scenario.Bots : LinkBots(catalog, scenario, file.Bots, read);
        var seed = file.StartSeed is null ? null : read.Positive(file.StartSeed, "startSeed");
        var unfinished = file.Unfinished is null
            ? scenario.Unfinished
            : LinkUnfinished(catalog, scenario, file.Unfinished, ItemAcceptance.For(catalog, scenario.Facilities), file.BasedOn, read);

        return read.Faults > before || bots is null
            ? null
            : scenario with { Bots = bots, StartSeed = (ulong?)seed, Unfinished = unfinished };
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
        ContentFields read)
    {
        var before = read.Faults;
        var material = read.Known(dto.Material, "item", "unfinished.material", name => catalog.Item(new ItemId(name)))?.Id;
        var (slots, buffers) = BareSlots(catalog, scenario, dto, read);
        var prices = StartPrices(dto, read);
        var left = LinesLeftUnbuilt(scenario, dto, read);

        if (material is { } accepted)
        {
            foreach (var buffer in buffers)
            {
                if (!acceptance.Accepts(buffer, accepted))
                {
                    read.Refuse("unfinished.material", acceptance.Refusal(accepted, buffer));
                }
            }
        }

        CheckBareTransfers(scenario, material, buffers, baseId, read);

        return read.Faults > before ? null : new ScenarioUnfinished(material!.Value, prices, left, slots);
    }

    /// <summary>The slots that open as bare hull, and the storage each is fed through.</summary>
    private static (List<BareSlot> Slots, List<StorageId> Buffers) BareSlots(
        ContentCatalog catalog, Scenario scenario, UnfinishedDto dto, ContentFields read)
    {
        var slots = new List<BareSlot>();
        var buffers = new List<StorageId>();
        var seen = new HashSet<ExecutorId>();
        if (dto.Slots is not { Count: > 0 })
        {
            read.Refuse("unfinished.slots", "needs at least one bare slot; a vessel with none is whole and omits unfinished.");
        }

        foreach (var (slot, at) in read.Each(dto.Slots, "unfinished.slots"))
        {
            var history = read.Required(slot.History, $"{at}.history");
            if (history is not null && string.IsNullOrWhiteSpace(history))
            {
                read.Refuse($"{at}.history", "is blank; the inspector shows it as why the slot is bare.");
                history = null;
            }

            var facility = read.Known(
                slot.Facility, "facility", $"{at}.facility",
                name => scenario.Facilities.FirstOrDefault(f => f.Id.Value == name), " in this scenario");
            if (facility is not null && !seen.Add(facility.Id))
            {
                read.Refuse($"{at}.facility", $"'{facility.Id}' is listed twice; a slot is bare once.");
                continue;
            }

            if (facility is { BuiltAtStart: true })
            {
                read.Refuse($"{at}.facility", $"'{facility.Id}' is built at start, so there is no bare hull to prepare.");
                facility = null;
            }
            else if (facility is not null && catalog.Facility(facility.Archetype)!.ConstructionUnit is null)
            {
                read.Refuse(
                    $"{at}.facility",
                    $"'{facility.Id}' is a {facility.Archetype}, which has no construction unit, so its space " +
                    "could be prepared and never built in.");
                facility = null;
            }

            var supply = read.Known(
                slot.SupplyLine, "transport line", $"{at}.supplyLine",
                name => scenario.Routes.FirstOrDefault(r => r.Id.Value == name), " in this scenario");
            if (facility is not null && supply is not null
                && (supply.From != scenario.Hold || supply.To != facility.LocalStorage))
            {
                read.Refuse(
                    $"{at}.supplyLine",
                    $"'{supply.Id}' runs '{supply.From}' to '{supply.To}', and a supply line runs from the hold " +
                    $"'{scenario.Hold}' to the slot's buffer '{facility.LocalStorage}'.");
                supply = null;
            }

            if (facility is not null && supply is not null && history is not null)
            {
                slots.Add(new BareSlot(facility.Id, supply.Id, history));
                buffers.Add(facility.LocalStorage);
            }
        }

        return (slots, buffers);
    }

    /// <summary>What each start costs, by how many went before it.</summary>
    private static List<long> StartPrices(UnfinishedDto dto, ContentFields read)
    {
        var prices = new List<long>();
        if (dto.Prices is null)
        {
            read.Refuse("unfinished.prices", "is required.");
        }
        else
        {
            var slotCount = dto.Slots?.Count ?? 0;
            if (dto.Prices.Count != slotCount)
            {
                read.Refuse(
                    "unfinished.prices",
                    $"has {dto.Prices.Count} prices for {slotCount} bare slots; there is one price per bare slot, " +
                    "indexed by how many spaces have been started.");
            }

            for (var i = 0; i < dto.Prices.Count; i++)
            {
                var price = dto.Prices[i];
                var at = $"unfinished.prices[{i}]";
                if (price <= 0)
                {
                    read.Refuse(at, $"is {price}; a price has to be positive.");
                }
                else if (price % Units.MilliPerUnit != 0)
                {
                    read.Refuse(at, $"is {price} milli-units, not a whole number of units; a slot is prepared with whole ones.");
                }
                else if (i > 0 && price < dto.Prices[i - 1])
                {
                    read.Refuse(at, $"is {price}, lower than the {dto.Prices[i - 1]} before it; a later start never costs less.");
                }
                else
                {
                    prices.Add(price);
                }
            }
        }

        return prices;
    }

    /// <summary>The lines that preparing a slot does not build.</summary>
    private static List<ExecutorId> LinesLeftUnbuilt(Scenario scenario, UnfinishedDto dto, ContentFields read)
    {
        var left = new List<ExecutorId>();
        if (dto.LinesLeftUnbuilt is null)
        {
            read.Refuse("unfinished.linesLeftUnbuilt", "is required; an empty list leaves none.");
        }

        foreach (var (name, at) in read.Each(dto.LinesLeftUnbuilt, "unfinished.linesLeftUnbuilt"))
        {
            var route = scenario.Routes.FirstOrDefault(r => r.Id.Value == name);
            if (route is null)
            {
                read.Refuse(at, $"no transport line '{name}' in this scenario.");
            }
            else if (route.BuiltAtStart)
            {
                read.Refuse(
                    at,
                    $"'{name}' is built at start; a line preparation leaves unbuilt has to open unbuilt, since " +
                    "preparing a slot builds lines and never unbuilds one.");
            }
            else
            {
                left.Add(route.Id);
            }
        }

        return left;
    }

    /// <summary>No opening transfer rides a line that touches a bare slot.</summary>
    private static void CheckBareTransfers(
        Scenario scenario, ItemId? material, List<StorageId> buffers, string? baseId, ContentFields read)
    {
        foreach (var (transfer, at) in read.Each(scenario.InitialTransfers, "initialTransfers"))
        {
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
            read.Refuse(
                at,
                $"{whose}'{route.Id}' touches '{bare}', which opens as bare hull, so the line opens unbuilt and the " +
                $"transfer would never run{bypass}.");
        }
    }

    /// <summary>
    /// A scenario that names another's vessel instead of authoring one: the Introduction is the
    /// shipped vessel with an intro. It takes the base's vessel whole and gives only its own id,
    /// label, intro and <c>storyLocks</c> (the campaign's, not the vessel's), so nothing downstream (the seeder, the engine, a save, the replay harness)
    /// knows it was based on anything. Its <c>unfinished</c>, <c>bots</c> and <c>startSeed</c>, the campaign's
    /// too, are applied afterwards by <see cref="WithCampaign"/>, the first over the base's own, which comes with the
    /// vessel: the bare slots are how the default vessel opens, and a copy of the list per scenario would
    /// drift as a copy of the vessel would. The base's intro and story locks are not taken.
    /// <para>
    /// Copying the vessel instead was rejected: two copies of one vessel drift, a layout edit
    /// reaching one and not the other, and the symptom would be an introduction teaching a vessel
    /// the player then does not get. One level only, so there are no chains to walk and no cycle
    /// to detect; a scenario that needs a different vessel authors one.
    /// </para>
    /// </summary>
    private static Scenario? LinkBasedScenario(
        ScenarioFile file,
        IReadOnlyDictionary<string, Scenario> vessels,
        IReadOnlyList<(ScenarioFile File, ContentFields Read)> sources,
        ContentFields read)
    {
        var before = read.Faults;
        var id = read.Id(file.Id, "id", new HashSet<string>());
        var label = read.Required(file.Label, "label");
        var intro = LinkIntro(file.Intro, read);
        var baseId = file.BasedOn!;

        foreach (var (field, given) in VesselFields(file))
        {
            if (given)
            {
                read.Refuse(field, $"cannot be given beside basedOn: this scenario's vessel is '{baseId}''s.");
            }
        }

        vessels.TryGetValue(baseId, out var vessel);
        if (vessel is null && sources.Any(s => s.File.Id == baseId && s.File.BasedOn is not null))
        {
            read.Refuse("basedOn", $"'{baseId}' is itself based on another scenario; a scenario may be based only on one with a vessel of its own.");
        }
        else if (vessel is null && sources.All(s => s.File.Id != baseId))
        {
            read.Refuse("basedOn", $"no scenario '{baseId}' is listed in the manifest.");
        }

        // A base that is listed but failed to link adds nothing here: its own errors say why, and a
        // second message per scenario based on it would bury them.
        if (read.Faults > before || vessel is null)
        {
            return null;
        }

        return vessel with { Id = id!, Label = label!, Intro = intro, StoryLocks = file.StoryLocks ?? false };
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
        ("computing", file.Computing is not null),
        ("sinks", file.Sinks is not null),
        ("unlockedSchematics", file.UnlockedSchematics is not null),
        ("initialTransfers", file.InitialTransfers is not null),
    };

    /// <summary>
    /// A scenario's opening text, or null when it has none. The lengths are the panel's: copy that
    /// does not fit fails here with the field named, rather than being clipped on screen.
    /// </summary>
    private static ScenarioIntro? LinkIntro(ScenarioIntroDto? dto, ContentFields read)
    {
        if (dto is null)
        {
            return null;
        }

        var before = read.Faults;
        var kicker = IntroText(dto.Kicker, "intro.kicker", ScenarioIntro.MaxKickerLength, read);
        var title = IntroText(dto.Title, "intro.title", ScenarioIntro.MaxTitleLength, read);
        var body = new List<IntroParagraph>();
        if (dto.Body is not { Count: > 0 })
        {
            read.Refuse("intro.body", $"needs one to {ScenarioIntro.MaxParagraphs} paragraphs.");
        }
        else if (dto.Body.Count > ScenarioIntro.MaxParagraphs)
        {
            read.Refuse("intro.body", $"has {dto.Body.Count} paragraphs; at most {ScenarioIntro.MaxParagraphs} fit the panel.");
        }
        else
        {
            foreach (var (paragraph, at) in read.Each(dto.Body, "intro.body"))
            {
                var text = IntroText(paragraph.Text, $"{at}.text", ScenarioIntro.MaxParagraphLength, read);
                var art = paragraph.Art;
                if (art is not null && !ContentFields.IsId(art))
                {
                    read.Refuse($"{at}.art", $"'{art}' does not match {ContentCatalog.IdPattern}; it names a drawing, not a path.");
                }
                else if (text is not null)
                {
                    body.Add(new IntroParagraph(text, art));
                }
            }
        }

        return read.Faults > before ? null : new ScenarioIntro(kicker!, title!, body);
    }

    /// <summary>
    /// One line or paragraph of intro text: present, not blank, within its length, and plain. A
    /// line break is refused because a paragraph is one entry, and brackets and angle brackets
    /// because they read as markup to whoever edits the file next, and would be shown literally.
    /// </summary>
    private static string? IntroText(string? value, string at, int max, ContentFields read)
    {
        var text = read.Required(value, at);
        if (text is null)
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            read.Refuse(at, "is blank.");
            return null;
        }

        var valid = true;
        if (text.Length > max)
        {
            read.Refuse(at, $"is {text.Length} characters; at most {max} fit the panel.");
            valid = false;
        }

        foreach (var c in text)
        {
            if (char.IsControl(c) || c is '[' or ']' or '<' or '>')
            {
                var named = c == '\n' ? "a line break" : char.IsControl(c) ? $"U+{(int)c:X4}" : $"'{c}'";
                read.Refuse(at, $"contains {named}; intro text is plain, one paragraph per entry, with no markup.");
                valid = false;
                break;
            }
        }

        return valid ? text : null;
    }
}
