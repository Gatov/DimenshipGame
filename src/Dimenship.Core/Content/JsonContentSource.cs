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
        "targets.json",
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
        var targets = Parse(catalogFiles["targets.json"], ContentJsonContext.Default.TargetKindsFile, errors);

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
            programs!, strata!, targets!, catalogFiles, errors);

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
        TargetKindsFile targets,
        IReadOnlyDictionary<string, string> paths,
        List<ContentError> errors)
    {
        var kindList = LinkTargetKinds(targets, paths["targets.json"], errors);
        var itemList = LinkItems(items, paths["items.json"], kindList, errors, out var scrap);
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
        var stratumList = LinkStrata(strata, paths["strata.json"], known, bots, itemList, facilityList, kindList, errors);
        CheckPieceWeights(itemList, schematicList, paths["items.json"], errors);
        CheckBots(itemList, schematicList, facilityList, stratumList, paths, errors);

        var programList = LinkPrograms(programs, paths["programs.json"], itemList, schematicList, facilityList, kindList, errors);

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
            TargetKinds = kindList,
        };
    }

    /// <summary>
    /// The kinds of thing a bot can target (target picker spec, Decision 2), in file order. A number property is in
    /// <c>kg</c>, <c>m</c> or <c>count</c> and lists no values; a tag lists its values and has no unit. A kind may not
    /// declare <c>distance</c> or <c>locks</c>, which the engine works out for every kind: declared too, a program could
    /// read one value and the engine fly by another.
    /// </summary>
    private static IReadOnlyList<TargetKind> LinkTargetKinds(TargetKindsFile file, string path, List<ContentError> errors)
    {
        var result = new List<TargetKind>();
        var seen = new HashSet<string>();
        for (var i = 0; i < (file.TargetKinds?.Count ?? 0); i++)
        {
            var dto = file.TargetKinds![i];
            var at = $"targetKinds[{i}]";
            var before = errors.Count;
            var id = Id(dto.Id, path, at, seen, errors);
            var label = Required(dto.Label, path, $"{at}.label", errors);
            var properties = new List<TargetProperty>();
            var named = new HashSet<string>();
            for (var j = 0; j < (dto.Properties?.Count ?? 0); j++)
            {
                if (Property(dto.Properties![j], $"{at}.properties[{j}]", named) is { } property)
                {
                    properties.Add(property);
                }
            }

            if (errors.Count == before && id is not null && label is not null)
            {
                result.Add(new TargetKind(new TargetKindId(id), label, properties));
            }
        }

        return result;

        TargetProperty? Property(TargetPropertyDto dto, string at, HashSet<string> named)
        {
            var before = errors.Count;
            var id = Id(dto.Id, path, at, named, errors);
            if (id is not null && TargetProperties.Derived.Any(p => p.Id == id))
            {
                errors.Add(new ContentError(path, $"{at}.id", $"'{id}' is worked out by the engine for every kind; a kind does not declare it."));
            }

            var label = Required(dto.Label, path, $"{at}.label", errors);
            PropertyType? type = dto.Type switch
            {
                "number" => PropertyType.Number,
                "tag" => PropertyType.Tag,
                _ => null,
            };
            if (type is null)
            {
                errors.Add(new ContentError(path, $"{at}.type", dto.Type is null ? "is required." : $"'{dto.Type}' is not one of number, tag."));
            }
            else if (type == PropertyType.Number)
            {
                if (dto.Unit is null || !TargetProperty.Units.Contains(dto.Unit))
                {
                    errors.Add(new ContentError(path, $"{at}.unit",
                        dto.Unit is null ? "is required on a number." : $"'{dto.Unit}' is not one of {string.Join(", ", TargetProperty.Units)}."));
                }

                if (dto.Values is not null)
                {
                    errors.Add(new ContentError(path, $"{at}.values", "is for a tag; a number has no list of values."));
                }
            }
            else
            {
                if (dto.Unit is not null)
                {
                    errors.Add(new ContentError(path, $"{at}.unit", "is for a number; a tag has no unit."));
                }

                if (dto.Values is not { Count: > 0 })
                {
                    errors.Add(new ContentError(path, $"{at}.values", "is required on a tag: the ids it may be."));
                }
                else
                {
                    var values = new HashSet<string>();
                    for (var k = 0; k < dto.Values.Count; k++)
                    {
                        if (dto.Values[k] is not { } value || !IdPattern.IsMatch(value) || !values.Add(value))
                        {
                            errors.Add(new ContentError(path, $"{at}.values[{k}]", $"'{dto.Values[k]}' is no new id matching {ContentCatalog.IdPattern}."));
                        }
                    }
                }
            }

            return errors.Count == before
                ? new TargetProperty(id!, label!, type!.Value, dto.Unit, dto.Values ?? Array.Empty<string>())
                : null;
        }
    }

    /// <summary>The kinds of facility a program may be for, by the names <see cref="FacilityTypes"/> has.</summary>
    private static readonly IReadOnlyDictionary<string, FacilityType> ProgramKinds =
        FacilityTypes.Where(t => ProgramCheck.HasPrograms(t.Value)).ToDictionary(t => t.Key, t => t.Value);

    /// <summary>
    /// What a program's <c>for</c> names: a kind of facility by its type word, or a bot by its item id (mining bot
    /// programs spec, Decision 2). An item that is no bot, and any other word, is an error naming the path.
    /// </summary>
    private static ProgramFor? ProgramKindOf(
        string? word, IReadOnlyList<ItemDefinition> items, string path, string at, List<ContentError> errors)
    {
        if (word is not null && ProgramKinds.TryGetValue(word, out var facility))
        {
            return ProgramFor.Of(facility);
        }

        if (word is not null && items.FirstOrDefault(i => i.Id.Value == word) is { } item)
        {
            if (item.Bot)
            {
                return ProgramFor.OfBot(item.Id);
            }

            errors.Add(new ContentError(path, at, $"'{word}' is an item and no bot; a program is for a kind of facility or a bot."));
            return null;
        }

        return Named(ProgramKinds, "kind of facility or bot a program can be for", word, path, at, errors) is { } named
            ? ProgramFor.Of(named)
            : null;
    }

    /// <summary>
    /// The programs (facility programs spec, Decisions 1 and 8), in file order. Each
    /// says which kind of facility it is for, and the first of a kind is what that kind starts on, so every
    /// kind of commandable facility needs one. The words are <see cref="ProgramJson"/>'s and what they may say is
    /// <see cref="ProgramCheck"/>'s, the same two a save and the player's draft go through, so a misspelled word
    /// or a factory told to unload is a collected error naming its path, never a step a facility silently skips.
    /// </summary>
    private static IReadOnlyList<FacilityProgram> LinkPrograms(
        ProgramsFile file, string path, IReadOnlyList<ItemDefinition> items, IReadOnlyList<SchematicDefinition> schematics,
        IReadOnlyList<FacilityArchetype> facilities, IReadOnlyList<TargetKind> kinds, List<ContentError> errors)
    {
        var result = new List<FacilityProgram>();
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
            var rules = ProgramJson.Read(dto.Rules, (where, message) => errors.Add(new ContentError(path, $"{at}.{where}", message)));
            if (ProgramKindOf(dto.For, items, path, $"{at}.for", errors) is { } kind && rules is not null)
            {
                errors.AddRange(ProgramCheck.Faults(kind, rules, items, schematics, kinds)
                    .Select(f => new ContentError(path, $"{at}.{f.Path}", f.Message)));
                if (errors.Count == before)
                {
                    result.Add(new FacilityProgram(new ProgramId(id!), label!, kind, rules));
                }
            }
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

    private static IReadOnlyList<ItemDefinition> LinkItems(
        ItemsFile file, string path, IReadOnlyList<TargetKind> kinds, List<ContentError> errors, out ItemId? scrap)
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

            // A bot's, for a rock field; nothing else goes to one.
            BotMining? mining = null;
            if (dto.Mining is { } mines)
            {
                if (bot == false)
                {
                    errors.Add(new ContentError(path, $"{at}.mining", "is for a bot; nothing else mines."));
                }

                var carries = Positive(mines.Carries, path, $"{at}.mining.carries", errors);
                var cuts = Positive(mines.CutsPerTick, path, $"{at}.mining.cutsPerTick", errors);
                var thrust = Positive(mines.Thrust, path, $"{at}.mining.thrust", errors);
                var turn = NonNegative(mines.TurnTicks, path, $"{at}.mining.turnTicks", errors);
                AtMost(turn, FieldRules.LongestTicks, "ticks; a flight turns for at most", path, $"{at}.mining.turnTicks", errors);

                // A stronger one has nothing left to save on a field this wide, and one near the top of a long wraps the flight's sums.
                AtMost(thrust, FieldRules.LongestDistance, "mm; a thrust is at most", path, $"{at}.mining.thrust", errors);
                mining = new BotMining(carries ?? 0, cuts ?? 0, thrust ?? 0, turn ?? 0);
            }

            // The kinds a bot's program may target; nothing else picks a target.
            List<TargetKindId>? targets = null;
            if (dto.Targets is { } named)
            {
                if (bot == false)
                {
                    errors.Add(new ContentError(path, $"{at}.targets", "is for a bot; nothing else targets anything."));
                }

                targets = new List<TargetKindId>();
                for (var j = 0; j < named.Count; j++)
                {
                    if (kinds.FirstOrDefault(k => k.Id.Value == named[j]) is { } kind)
                    {
                        targets.Add(kind.Id);
                    }
                    else
                    {
                        errors.Add(new ContentError(path, $"{at}.targets[{j}]", $"'{named[j]}' is no kind of target in targets.json."));
                    }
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
                new ItemId(id), label, capacity.Value, unit.Value, bot.Value, dto.PieceWeight, targets, mining));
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
        StrataFile file, string path, HashSet<ItemId> items, HashSet<ItemId> bots, IReadOnlyList<ItemDefinition> itemList,
        IReadOnlyList<FacilityArchetype> facilities, IReadOnlyList<TargetKind> kinds, List<ContentError> errors)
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
            var (work, field, workValid) = Work(dto, path, at, kinds, errors);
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

            if (field is not null && dto.Yields?.Count != 1)
            {
                errors.Add(new ContentError(path, $"{at}.yields", "a field site yields exactly one item."));
                workValid = false;
            }
            else if (field is not null && yields.Count == 1 && yields[0].Quantity != field.LeastTotal)
            {
                errors.Add(new ContentError(path, $"{at}.yields",
                    $"is {yields[0].Quantity}; a field site yields its least total, {field.LeastTotal}."));
                workValid = false;
            }

            // A trip lands what the least total and the craft's hold both allow. With no hold the smaller of the two, no
            // trip is ever stopped by a full craft, and a field richer than its least would leave rocks for no reason the
            // report could give.
            var holds = facilities.Where(f => f.CraftHold is not null).Select(f => f.CraftHold!.Value).ToList();
            if (field is not null && holds.Count > 0 && holds.All(hold => hold >= field.LeastTotal))
            {
                errors.Add(new ContentError(path, $"{at}.field.leastTotal",
                    $"is {field.LeastTotal}; it has to be more than the smallest craft's hold, {holds.Min()}, or no trip fills one."));
                workValid = false;
            }

            if (field is not null && botLimit > FieldRun.PlacesAtARock)
            {
                errors.Add(new ContentError(path, $"{at}.botLimit",
                    $"is {botLimit}; bots work a rock from {FieldRun.PlacesAtARock} places round it, so no more go to a field."));
                workValid = false;
            }

            // A field is worked by bots flying their programs: a field site that asks for none would launch an empty craft
            // and land nothing, with nothing said.
            if (field is not null && dto.Requires is { Count: 0 })
            {
                errors.Add(new ContentError(path, $"{at}.requires", "names no bot; a field site is worked by one."));
                workValid = false;
            }

            // A field's trip is flights and cuts, by the bot's own numbers.
            if (field is not null && requires is [var crew] && bots.Contains(crew.Item)
                && itemList.FirstOrDefault(i => i.Id == crew.Item) is { Mining: null })
            {
                errors.Add(new ContentError(path, $"{at}.requires[0]",
                    $"'{crew.Item}' has no mining; a bot that goes to a field site cuts rocks, and its item says how."));
                workValid = false;
            }

            // And picks its rocks by a program for its kind: a bot that cannot target them would fly nowhere.
            if (field is not null && requires is [var miner] && bots.Contains(miner.Item)
                && itemList.FirstOrDefault(i => i.Id == miner.Item) is { } minerItem && !(minerItem.Targets?.Contains(field.Kind) ?? false))
            {
                errors.Add(new ContentError(path, $"{at}.requires[0]",
                    $"'{miner.Item}' cannot target {field.Kind}; a bot that works a field lists its kind in its targets."));
                workValid = false;
            }

            if (id is null || label is null || kind is null || dto.Requires is null || transit is null
                || !workValid || energy is null || hazard is null || botLimit is null || !unlockValid)
            {
                continue;
            }

            result.Add(new StratumDefinition(
                new StratumId(id), label, kind.Value, requires, yields, transit.Value,
                work, energy.Value, hazard.Value, botLimit.Value, dto.Unlock, field));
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
    /// A site's work, authored exactly one way: <c>workTicks</c> for a timed site or <c>field</c> for a rock field.
    /// Both, or neither, is an error naming the site, never a silent choice of one, because the two say different
    /// things about how long the craft is away.
    /// </summary>
    private static (long? Work, FieldRules? Field, bool Valid) Work(
        StratumDto dto, string path, string at, IReadOnlyList<TargetKind> kinds, List<ContentError> errors)
    {
        if (dto.Field is not null && dto.WorkTicks is not null)
        {
            errors.Add(new ContentError(path, $"{at}.field", "a site authors workTicks or field, not both."));
            return (null, null, false);
        }

        if (dto.Field is { } field)
        {
            var rules = Field(field, path, $"{at}.field", kinds, errors);
            return (null, rules, rules is not null);
        }

        if (dto.WorkTicks is null)
        {
            errors.Add(new ContentError(path, $"{at}.workTicks", "is required, unless the site authors a field."));
            return (null, null, false);
        }

        var work = Positive(dto.WorkTicks, path, $"{at}.workTicks", errors);
        return (work, null, work is not null);
    }

    /// <summary>
    /// A rock field (seeded rock field spec, Decision 2): the rules its rocks are grown by, each required. What is refused
    /// is what would leave a trip with a field that breaks its own rules, and be found out only by the seed that does it:
    /// sizes no load can be drawn between, a least total the rocks allowed cannot reach, and an area with no room for them.
    /// The last is counted on a grid of <c>gap</c> cells, whose corners are places that far apart. The most any number may
    /// be (<see cref="FieldRules.LargestLoad"/> and those beside it) is what lets a launch grow a field and work its trip out
    /// for any seed, with no sum wrapping and no wait the player would notice.
    /// </summary>
    private static FieldRules? Field(RockFieldDto dto, string path, string at, IReadOnlyList<TargetKind> kinds, List<ContentError> errors)
    {
        var before = errors.Count;

        // Its rocks are a kind of target, and carry only what a rock carries, or a program asking the kind for more
        // would have no value to compare.
        var kind = kinds.FirstOrDefault(k => k.Id.Value == dto.Kind);
        if (kind is null)
        {
            errors.Add(new ContentError(path, $"{at}.kind", dto.Kind is null ? "is required: the kind of target its rocks are." : $"'{dto.Kind}' is no kind of target in targets.json."));
        }
        else if (kind.Properties.FirstOrDefault(p => !FieldRock.Carried.Contains(p.Id)) is { } missing)
        {
            errors.Add(new ContentError(path, $"{at}.kind",
                $"'{kind.Id}' declares '{missing.Id}', which a field's rocks do not carry; they carry {string.Join(", ", FieldRock.Carried)}."));
        }

        var sizes = Sizes(dto.Sizes, path, $"{at}.sizes", errors);
        var total = Positive(dto.LeastTotal, path, $"{at}.leastTotal", errors);
        if (total % Units.MilliPerUnit > 0)
        {
            // The load that makes the total up is raised by what is missing, and would be the one rock not in whole kilograms.
            errors.Add(new ContentError(path, $"{at}.leastTotal", $"is {total}; a field's total is a whole number of kilograms."));
        }

        var fewest = Count(dto.Fewest, path, $"{at}.fewest", errors);
        var most = Count(dto.Most, path, $"{at}.most", errors);
        AtMost(most, FieldRules.MostRocks, "rocks; a field has at most", path, $"{at}.most", errors);
        var near = Distance(dto.Near, path, $"{at}.near", errors);
        var far = Distance(dto.Far, path, $"{at}.far", errors);
        var side = Distance(dto.Side, path, $"{at}.side", errors);
        var gap = Distance(dto.Gap, path, $"{at}.gap", errors);
        var stand = Distance(dto.Stand, path, $"{at}.stand", errors);
        if (stand < FieldRules.LeastStand)
        {
            errors.Add(new ContentError(path, $"{at}.stand",
                $"is {stand} mm; a bot stands {FieldRules.LeastStand} mm or more from a rock's centre, or the places round it run together."));
        }

        var unload = Positive(dto.UnloadTicks, path, $"{at}.unloadTicks", errors);
        AtMost(unload, FieldRules.LongestTicks, "ticks; an unloading lasts at most", path, $"{at}.unloadTicks", errors);
        var limit = Positive(dto.WorkLimit, path, $"{at}.workLimit", errors);
        AtMost(limit, FieldRules.LongestTicks, "ticks; a field's work lasts at most", path, $"{at}.workLimit", errors);
        if (errors.Count > before || total is not { } least || fewest is not { } few || most is not { } many
            || near is not { } from || far is not { } to || side is not { } half || gap is not { } apart
            || stand is not { } standing || unload is not { } unloading || limit is not { } worked)
        {
            return null;
        }

        if (few > many)
        {
            errors.Add(new ContentError(path, $"{at}.fewest", $"is {few}, more than the most rocks, {many}."));
        }

        // In 128 bits, because a size is any number an author types and a product that wrapped would pass.
        if ((Int128)many * sizes[^1] < least)
        {
            errors.Add(new ContentError(path, $"{at}.most",
                $"is {many}; that many rocks of the largest size, {sizes[^1]}, do not reach the least total, {least}."));
        }

        if (to < from)
        {
            errors.Add(new ContentError(path, $"{at}.far", $"is {to}, nearer than the nearest a rock lies, {from}."));
        }
        else if (((to - from) / apart + 1) * (2 * half / apart + 1) is var room && room < many)
        {
            errors.Add(new ContentError(path, $"{at}.gap", $"is {apart}; the area has room for {room} rocks that far apart, not {many}."));
        }

        return errors.Count > before
            ? null
            : new FieldRules(kind!.Id, sizes, least, few, many, from, to, half, apart, standing, unloading, worked);
    }

    /// <summary>
    /// A field's rock loads: at least two, rising, each a whole number of kilograms, because a load is drawn in whole
    /// kilograms between two neighbours and one of half a kilogram would be drawn as a rock of nothing.
    /// </summary>
    private static IReadOnlyList<long> Sizes(IReadOnlyList<long>? authored, string path, string at, List<ContentError> errors)
    {
        if (authored is not { Count: >= 2 })
        {
            errors.Add(new ContentError(path, at, $"lists {authored?.Count ?? 0} sizes; a rock's load is drawn between two."));
            return Array.Empty<long>();
        }

        for (var j = 0; j < authored.Count; j++)
        {
            if (authored[j] <= 0 || authored[j] % Units.MilliPerUnit != 0)
            {
                errors.Add(new ContentError(path, $"{at}[{j}]", $"is {authored[j]}; a load is a whole number of kilograms, 1000 or more."));
            }
            else if (authored[j] > FieldRules.LargestLoad)
            {
                errors.Add(new ContentError(path, $"{at}[{j}]", $"is {authored[j]}; a rock's load is at most {FieldRules.LargestLoad}."));
            }
            else if (j > 0 && authored[j] <= authored[j - 1])
            {
                errors.Add(new ContentError(path, $"{at}[{j}]", $"is {authored[j]}, not more than the size before it, {authored[j - 1]}; sizes rise."));
            }
        }

        return authored;
    }

    /// <summary>
    /// Reports a number past the most it may be, worded <c>is 4000 ticks; a field's work lasts at most 3600.</c> A missing one
    /// has been reported already.
    /// </summary>
    private static void AtMost(long? value, long most, string words, string path, string at, List<ContentError> errors)
    {
        if (value > most)
        {
            errors.Add(new ContentError(path, at, $"is {value} {words} {most}."));
        }
    }

    /// <summary>A distance of a field, in millimetres: positive, and no longer than a flight's sums allow.</summary>
    private static long? Distance(long? value, string path, string at, List<ContentError> errors)
    {
        var distance = Positive(value, path, at, errors);
        if (distance > FieldRules.LongestDistance)
        {
            errors.Add(new ContentError(path, at, $"is {distance} mm; a field's distances are at most {FieldRules.LongestDistance} mm."));
            return null;
        }

        return distance;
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

            // With its campaign fields applied before anything is based on it, so a scenario based on it
            // opens as it does unless it says otherwise.
            linked[i] = LinkScenario(catalog, file, path, errors) is { } own
                ? WithCampaign(catalog, own, file, path, errors)
                : null;
            if (linked[i] is { } scenario)
            {
                vessels.TryAdd(scenario.Id, scenario);
            }
        }

        for (var i = 0; i < sources.Count; i++)
        {
            var (path, file) = sources[i];
            if (file.BasedOn is null)
            {
                continue;
            }

            // A based scenario's campaign fields are checked against the vessel it takes, so they are
            // applied after it is taken; an own vessel's were, after its vessel linked clean. Applied to
            // the linked record in both cases, which keeps one set of rules for the two.
            linked[i] = LinkBasedScenario(file, path, vessels, ownVessel, based, errors) is { } taken
                ? WithCampaign(catalog, taken, file, path, errors)
                : null;
        }

        return linked.OfType<Scenario>().ToList();
    }

    /// <summary>
    /// A scenario's <c>unfinished</c> applied to its linked vessel, or null when it is refused
    /// (unfinished vessel spec, Decision 6). It is a campaign's and not a vessel's, which is why it is
    /// allowed beside <c>basedOn</c>. A file that leaves it out keeps the base's.
    /// <para>
    /// Applied to the linked record, after the vessel's own rules have passed, rather than inside
    /// <see cref="LinkScenario"/>: a based scenario has no storages or routes of its own to check
    /// against, and two copies of these rules, one per kind of scenario, would drift.
    /// </para>
    /// </summary>
    private static Scenario? WithCampaign(
        ContentCatalog catalog, Scenario scenario, ScenarioFile file, string path, List<ContentError> errors)
    {
        if (file.Unfinished is null)
        {
            return scenario;
        }

        var before = errors.Count;
        var acceptance = ItemAcceptance.For(
            catalog,
            scenario.Facilities.Select(f => (f.LocalStorage, catalog.Facility(f.Archetype)!.Type, f.Hangar)));
        var unfinished = LinkUnfinished(catalog, scenario, file.Unfinished, acceptance, file.BasedOn, path, errors);

        return errors.Count > before ? null : scenario with { Unfinished = unfinished };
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
    /// knows it was based on anything. Its <c>unfinished</c>, the campaign's
    /// too, is applied afterwards by <see cref="WithCampaign"/> over the base's own, which comes with the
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
