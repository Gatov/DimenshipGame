using Dimenship.Core.Content.Json;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>What a bot is made of (bot equipment spec, Decision 1): the frames on the items, the fittings and the purposes.</summary>
public sealed partial class JsonContentSource
{
    private static readonly IReadOnlyDictionary<string, SocketKind> SocketKinds =
        new Dictionary<string, SocketKind>
        {
            ["tool"] = SocketKind.Tool,
            ["thruster"] = SocketKind.Thruster,
            ["power"] = SocketKind.Power,
            ["sensor"] = SocketKind.Sensor,
            ["defense"] = SocketKind.Defense,
        };

    /// <summary>
    /// The items with each bot's frame on it. After the items and not with them, because a frame costs items that may be
    /// declared below it. Required on a bot, since one with no volume, sockets or cost could be neither built nor fitted, and
    /// refused on anything else.
    /// </summary>
    private static IReadOnlyList<ItemDefinition> LinkFrames(
        ItemsFile file, string path, IReadOnlyList<ItemDefinition> items, List<ContentError> errors)
    {
        var frames = new Dictionary<ItemId, FrameDefinition>();
        var letters = new Dictionary<char, string?>();
        for (var i = 0; i < (file.Items?.Count ?? 0); i++)
        {
            var dto = file.Items![i];
            var at = $"items[{i}].frame";
            if (dto.Frame is not { } authored)
            {
                if (dto.Bot == true)
                {
                    errors.Add(new ContentError(path, at, "is required on a bot: its space, its sockets and what it takes to build."));
                }

                continue;
            }

            if (dto.Bot == false)
            {
                errors.Add(new ContentError(path, at, "is for a bot; nothing else has sockets."));
                continue;
            }

            if (Frame(authored, dto.Id, letters, items, path, at, errors) is { } frame && dto.Id is { } id)
            {
                frames[new ItemId(id)] = frame;
            }
        }

        return items.Select(item => frames.TryGetValue(item.Id, out var frame) ? item with { Frame = frame } : item).ToList();
    }

    private static FrameDefinition? Frame(
        FrameDto dto, string? item, Dictionary<char, string?> letters, IReadOnlyList<ItemDefinition> items,
        string path, string at, List<ContentError> errors)
    {
        var before = errors.Count;
        var letter = Letter(dto.Letter, item, letters, "frames", path, $"{at}.letter", errors);
        var volume = Kilograms(dto.Volume, "volume", path, $"{at}.volume", errors);
        var mass = Kilograms(dto.Mass, "mass", path, $"{at}.mass", errors);
        var power = Power(dto.Power, path, $"{at}.power", errors);
        var cost = Cost(dto.Cost, items, path, $"{at}.cost", errors);
        var energy = Positive(dto.Energy, path, $"{at}.energy", errors);
        var sockets = Sockets(dto.Sockets, path, $"{at}.sockets", errors);

        return errors.Count > before
            ? null
            : new FrameDefinition(
                letter!.Value, volume!.Value, mass!.Value, power!.Value, cost,
                new EnergyAmount(energy!.Value), sockets);
    }

    /// <summary>
    /// A frame's sockets in file order. A name is an id, since a save writes it, and is the frame's only one. A frame has at
    /// most one socket for a tool and one for a thruster: what a bot is for and how it flies are read off one of each
    /// (<see cref="BotReading"/>), so a second would be paid for, carried, and do nothing.
    /// </summary>
    private static IReadOnlyList<SocketDefinition> Sockets(
        IReadOnlyList<SocketDto>? authored, string path, string at, List<ContentError> errors)
    {
        var result = new List<SocketDefinition>();
        if (authored is null)
        {
            errors.Add(new ContentError(path, at, "is required."));
            return result;
        }

        var names = new HashSet<string>();
        var single = new HashSet<SocketKind>();
        for (var j = 0; j < authored.Count; j++)
        {
            var name = Required(authored[j].Name, path, $"{at}[{j}].name", errors);
            if (name is not null && !IdPattern.IsMatch(name))
            {
                errors.Add(new ContentError(path, $"{at}[{j}].name", $"'{name}' does not match {ContentCatalog.IdPattern}."));
            }
            else if (name is not null && !names.Add(name))
            {
                errors.Add(new ContentError(path, $"{at}[{j}].name", $"'{name}' is on this frame twice; a socket is known by its name."));
            }

            var kind = Named(SocketKinds, "socket kind", authored[j].Kind, path, $"{at}[{j}].kind", errors);
            if (kind is SocketKind.Tool or SocketKind.Thruster && !single.Add(kind.Value))
            {
                errors.Add(new ContentError(
                    path, $"{at}[{j}].kind", $"is a second {authored[j].Kind} socket; a bot works with one tool and flies on one thruster."));
            }

            if (name is not null && kind is { } known)
            {
                result.Add(new SocketDefinition(name, known));
            }
        }

        return result;
    }

    /// <summary>
    /// The fittings in file order. <paramref name="purposes"/> are the ones <c>purposes.json</c> declares and not the ones that
    /// linked, so a purpose refused there is not also said to be missing here.
    /// </summary>
    private static IReadOnlyList<FittingDefinition> LinkFittings(
        FittingsFile file, string path, IReadOnlyList<ItemDefinition> items, IReadOnlyList<PurposeDto> purposes, ItemId? scrap,
        List<ContentError> errors)
    {
        var result = new List<FittingDefinition>();
        var seen = new HashSet<string>();
        if (file.Fittings is { Count: > 0 } && scrap is null)
        {
            errors.Add(new ContentError(
                path, "fittings", "need an item marked scrap in items.json: a fitting taken out of a bot leaves as Scrap."));
        }

        for (var i = 0; i < (file.Fittings?.Count ?? 0); i++)
        {
            var dto = file.Fittings![i];
            var at = $"fittings[{i}]";
            var before = errors.Count;
            var id = Id(dto.Id, path, at, seen, errors);
            var label = Required(dto.Label, path, $"{at}.label", errors);
            var kind = Named(SocketKinds, "socket kind", dto.Kind, path, $"{at}.kind", errors);
            var volume = Kilograms(dto.Volume, "volume", path, $"{at}.volume", errors);
            var mass = Kilograms(dto.Mass, "mass", path, $"{at}.mass", errors);
            var power = Power(dto.Power, path, $"{at}.power", errors);
            var cost = Cost(dto.Cost, items, path, $"{at}.cost", errors);
            var energy = Positive(dto.Energy, path, $"{at}.energy", errors);
            var tool = Tool(dto.Tool, kind, purposes, path, $"{at}.tool", errors);
            var thruster = Thruster(dto.Thruster, kind, path, $"{at}.thruster", errors);
            CheckAcceleration(thruster, mass, items, path, $"{at}.thruster.force", errors);
            var strength = dto.Strength is null ? null : Strength(dto.Strength, path, $"{at}.strength", errors);
            Flag(dto.Unlock, path, $"{at}.unlock", errors);
            if (dto.Unlock is not null && kind == SocketKind.Tool)
            {
                errors.Add(new ContentError(path, $"{at}.unlock", "is on a tool, which waits with the purpose it is for."));
            }

            if (dto.Camouflage == true && kind is { } hides && hides != SocketKind.Defense)
            {
                errors.Add(new ContentError(path, $"{at}.camouflage", "is only for a defense fitting."));
            }

            if (errors.Count > before)
            {
                continue;
            }

            result.Add(new FittingDefinition(
                new FittingId(id!), label!, kind!.Value, volume!.Value, mass!.Value, power!.Value, cost,
                new EnergyAmount(energy!.Value), tool, thruster, strength, dto.Unlock, dto.Camouflage == true));
        }

        return result;
    }

    /// <summary>What camouflage can pass for, in file order (camouflage spec, Decision 3). None at all is a vessel whose sites ask for no disguise.</summary>
    private static IReadOnlyList<PatternDefinition> LinkPatterns(PatternsFile file, string path, List<ContentError> errors)
    {
        var result = new List<PatternDefinition>();
        var seen = new HashSet<string>();
        for (var i = 0; i < (file.Patterns?.Count ?? 0); i++)
        {
            var dto = file.Patterns![i];
            var at = $"patterns[{i}]";
            var id = Id(dto.Id, path, at, seen, errors);
            var label = Required(dto.Label, path, $"{at}.label", errors);
            if (id is not null && label is not null)
            {
                result.Add(new PatternDefinition(new PatternId(id), label));
            }
        }

        return result;
    }

    private static ToolPart? Tool(
        ToolDto? dto, SocketKind? kind, IReadOnlyList<PurposeDto> purposes, string path, string at, List<ContentError> errors)
    {
        if (!Belongs(dto is not null, kind, SocketKind.Tool, "tool", path, at, errors))
        {
            return null;
        }

        var purpose = Required(dto!.Purpose, path, $"{at}.purpose", errors);
        var named = purposes.FirstOrDefault(p => p.Id is not null && p.Id == purpose);
        if (purpose is not null && named is null)
        {
            errors.Add(new ContentError(path, $"{at}.purpose", $"no purpose '{purpose}' in purposes.json."));
        }

        // Zero for a tool that cuts nothing, a camera, and still written, so that a laser is never one by an omission.
        var cuts = NonNegative(dto.CutsPerTick, path, $"{at}.cutsPerTick", errors);
        var weapon = dto.Weapon is { } written ? Weapon(written, path, $"{at}.weapon", errors) : null;
        if (cuts == 0 && dto.Weapon is null && named?.Targets is { Count: > 0 })
        {
            errors.Add(new ContentError(
                path, $"{at}.cutsPerTick", $"is 0, and '{purpose}' has targets; its bot would stand at one to the work limit and take nothing."));
        }

        return purpose is null || cuts is null ? null : new ToolPart(new PurposeId(purpose), cuts.Value, weapon);
    }

    private static ThrusterPart? Thruster(ThrusterDto? dto, SocketKind? kind, string path, string at, List<ContentError> errors)
    {
        if (!Belongs(dto is not null, kind, SocketKind.Thruster, "thruster", path, at, errors))
        {
            return null;
        }

        var force = Positive(dto!.Force, path, $"{at}.force", errors);
        AtMost(force, BotPartLimits.MostForce, "kg·mm per tick²; a force is at most", path, $"{at}.force", errors);
        var turn = Positive(dto.TurnTicks, path, $"{at}.turnTicks", errors);
        AtMost(turn, FieldRules.LongestTicks, "ticks; a flight turns for at most", path, $"{at}.turnTicks", errors);
        return force is null || turn is null ? null : new ThrusterPart(force.Value, turn.Value);
    }

    /// <summary>
    /// No thruster may fly any frame it fits past <see cref="FieldRules.LongestDistance"/> a tick, every tick, with nothing
    /// else fitted, which is as light as a bot that flies can be. A stronger one has nothing left to save on a field that
    /// wide, and <see cref="Trips.Flight"/>'s sums, which multiply the acceleration by a time squared, hold only up to there.
    /// </summary>
    private static void CheckAcceleration(
        ThrusterPart? thruster, long? mass, IReadOnlyList<ItemDefinition> items, string path, string at, List<ContentError> errors)
    {
        if (thruster is not { Force: > 0 and <= BotPartLimits.MostForce } || mass is not (> 0 and <= BotPartLimits.MostKilograms))
        {
            return;
        }

        foreach (var item in items)
        {
            if (item.Frame is { } frame && frame.Sockets.Any(s => s.Kind == SocketKind.Thruster)
                && BotReading.Accelerates(thruster.Force, frame.Mass + mass.Value) is var acceleration and > FieldRules.LongestDistance)
            {
                errors.Add(new ContentError(
                    path, at, $"is {thruster.Force}, which flies {item.WithArticle()} at {acceleration} mm per tick²; a bot flies at most at {FieldRules.LongestDistance}."));
                return;
            }
        }
    }

    /// <summary>
    /// Whether a tool's or a thruster's own numbers are there to read. A fitting of that kind has them and no other does, and
    /// one whose kind could not be read has had its error.
    /// </summary>
    private static bool Belongs(
        bool given, SocketKind? kind, SocketKind owner, string word, string path, string at, List<ContentError> errors)
    {
        if (kind is null)
        {
            return false;
        }

        if (given != (kind == owner))
        {
            errors.Add(new ContentError(path, at, given ? $"is for a {word}; this fitting is none." : $"is required on a {word}."));
            return false;
        }

        return given;
    }

    /// <summary>The purposes in file order, each with the basic set of every frame it can be built on.</summary>
    private static IReadOnlyList<PurposeDefinition> LinkPurposes(
        PurposesFile file, string path, IReadOnlyList<ItemDefinition> items, IReadOnlyList<FittingDefinition> fittings,
        IReadOnlyList<TargetKind> kinds, List<ContentError> errors)
    {
        var result = new List<PurposeDefinition>();
        var seen = new HashSet<string>();
        var letters = new Dictionary<char, string?>();
        for (var i = 0; i < (file.Purposes?.Count ?? 0); i++)
        {
            var dto = file.Purposes![i];
            var at = $"purposes[{i}]";
            var before = errors.Count;
            var id = Id(dto.Id, path, at, seen, errors);
            var label = Required(dto.Label, path, $"{at}.label", errors);
            var letter = Letter(dto.Letter, dto.Id, letters, "purposes", path, $"{at}.letter", errors);

            // Required, though it may be empty: a purpose whose author forgot its targets would be one no program could serve.
            var targets = new List<TargetKindId>();
            if (dto.Targets is null)
            {
                errors.Add(new ContentError(path, $"{at}.targets", "is required: the kinds of target its programs may name, or none."));
            }

            for (var j = 0; j < (dto.Targets?.Count ?? 0); j++)
            {
                if (kinds.FirstOrDefault(k => k.Id.Value == dto.Targets![j]) is { } kind)
                {
                    targets.Add(kind.Id);
                }
                else
                {
                    errors.Add(new ContentError(path, $"{at}.targets[{j}]", $"'{dto.Targets![j]}' is no kind of target in targets.json."));
                }
            }

            var sets = BasicSets(dto.BasicSets, items, fittings, path, $"{at}.basicSets", errors);
            Flag(dto.Unlock, path, $"{at}.unlock", errors);
            if (errors.Count == before)
            {
                result.Add(new PurposeDefinition(new PurposeId(id!), label!, letter!.Value, targets, sets, dto.Unlock));
            }
        }

        return result;
    }

    /// <summary>Whether a story flag content names could be one: null, or written as an id is.</summary>
    private static bool Flag(string? unlock, string path, string at, List<ContentError> errors)
    {
        if (unlock is null || IdPattern.IsMatch(unlock))
        {
            return true;
        }

        errors.Add(new ContentError(path, at, $"'{unlock}' does not match {ContentCatalog.IdPattern}; it names a story flag."));
        return false;
    }

    /// <summary>
    /// What the story keeps back has to come open together (drone swarm spec, Decision 20). A flag no site waits for is one no world
    /// may record, so what named it would stay closed for good. A site whose work waits must wait for the same flag, or the story would open
    /// a place nobody can be sent to. And a basic set of work that is open may hold no part that waits, since a screen would offer a bot the
    /// kernel refuses.
    /// </summary>
    private static void CheckUnlocks(
        IReadOnlyList<StratumDefinition> strata, StrataFile strataFile, IReadOnlyList<PurposeDefinition> purposes, PurposesFile purposesFile,
        IReadOnlyList<FittingDefinition> fittings, FittingsFile fittingsFile, IReadOnlyDictionary<string, string> paths, List<ContentError> errors)
    {
        // Read off what the files say, so a site refused for a fault of its own is not also said to be missing here.
        var recorded = (strataFile.Strata ?? Array.Empty<StratumDto>()).Select(s => s.Unlock).OfType<string>().ToHashSet();
        string Place<T>(string list, IReadOnlyList<T>? file, Func<T, bool> named) =>
            $"{list}[{(file ?? Array.Empty<T>()).TakeWhile(dto => !named(dto)).Count()}]";

        foreach (var purpose in purposes)
        {
            var at = Place("purposes", purposesFile.Purposes, dto => dto.Id == purpose.Id.Value);
            if (purpose.Unlock is { } flag && !recorded.Contains(flag))
            {
                errors.Add(new ContentError(paths["purposes.json"], $"{at}.unlock", $"no site waits for '{flag}', so nothing could record it."));
            }

            for (var i = 0; i < purpose.BasicSets.Count; i++)
            {
                foreach (var id in purpose.BasicSets[i].Sockets.Select(s => s.Fitting))
                {
                    // A tool waits with its purpose and says so nowhere itself.
                    var part = fittings.FirstOrDefault(f => f.Id == id);
                    var flagOf = part?.Tool is { } tool ? purposes.FirstOrDefault(p => p.Id == tool.Purpose)?.Unlock : part?.Unlock;
                    if (part is not null && flagOf is { } waits && waits != purpose.Unlock)
                    {
                        errors.Add(new ContentError(
                            paths["purposes.json"], $"{at}.basicSets[{i}]", $"holds {part.Label}, which waits for '{waits}', and the purpose does not."));
                    }
                }
            }
        }

        foreach (var fitting in fittings.Where(f => f.Unlock is { } flag && !recorded.Contains(flag)))
        {
            var at = Place("fittings", fittingsFile.Fittings, dto => dto.Id == fitting.Id.Value);
            errors.Add(new ContentError(paths["fittings.json"], $"{at}.unlock", $"no site waits for '{fitting.Unlock}', so nothing could record it."));
        }

        foreach (var site in strata)
        {
            if (site.Purpose is { } work && purposes.First(p => p.Id == work).Unlock is { } flag && site.Unlock != flag)
            {
                var at = Place("strata", strataFile.Strata, dto => dto.Id == site.Id.Value);
                errors.Add(new ContentError(paths["strata.json"], $"{at}.unlock", $"has to be '{flag}', which '{work}' waits for: nobody could be sent there before."));
            }
        }
    }

    /// <summary>
    /// A purpose's basic sets, at least one and at most one a frame: a purpose with none could be asked for by name and fit
    /// nothing, and of two for a frame nothing would say which. A set names only the sockets it fills, and is held to
    /// <see cref="BotBuilds.Fault"/>, the same rule the player's builds are.
    /// </summary>
    private static IReadOnlyList<BotBuild> BasicSets(
        IReadOnlyList<BasicSetDto>? authored, IReadOnlyList<ItemDefinition> items, IReadOnlyList<FittingDefinition> fittings,
        string path, string at, List<ContentError> errors)
    {
        var result = new List<BotBuild>();
        if (authored is not { Count: > 0 })
        {
            errors.Add(new ContentError(path, at, "is required: the basic set of at least one frame."));
            return result;
        }

        var frames = new HashSet<string>();
        for (var j = 0; j < authored.Count; j++)
        {
            var set = $"{at}[{j}]";
            var name = Required(authored[j].Frame, path, $"{set}.frame", errors);
            if (name is null)
            {
                continue;
            }

            if (!frames.Add(name))
            {
                errors.Add(new ContentError(path, $"{set}.frame", $"'{name}' already has a basic set for this purpose."));
                continue;
            }

            var item = items.FirstOrDefault(k => k.Id.Value == name);
            if (item is not { Bot: true })
            {
                errors.Add(new ContentError(path, $"{set}.frame", $"'{name}' is no frame; a frame is a bot in items.json."));
                continue;
            }

            // A bot whose frame did not link has had its error, and its sockets are not known.
            if (item.Frame is { } frame)
            {
                result.Add(BasicSet(authored[j], BotBuilds.Empty(item.Id, frame), items, fittings, path, set, errors));
            }
        }

        return result;
    }

    private static BotBuild BasicSet(
        BasicSetDto dto, BotBuild build, IReadOnlyList<ItemDefinition> items, IReadOnlyList<FittingDefinition> fittings,
        string path, string at, List<ContentError> errors)
    {
        var before = errors.Count;
        if (dto.Fittings is null)
        {
            errors.Add(new ContentError(path, $"{at}.fittings", "is required."));
        }

        var filled = new HashSet<string>();
        for (var k = 0; k < (dto.Fittings?.Count ?? 0); k++)
        {
            var one = $"{at}.fittings[{k}]";
            var socket = Required(dto.Fittings![k].Socket, path, $"{one}.socket", errors);
            var fitting = Required(dto.Fittings[k].Fitting, path, $"{one}.fitting", errors);
            if (socket is not null && fitting is not null)
            {
                build = Fit(build, socket, fitting, filled, fittings, path, $"{one}.socket", $"{one}.fitting", errors);
            }
        }

        CheckBuild(build, before, items, fittings, path, at, errors);
        return build;
    }

    /// <summary>The build with one authored fitting in its socket, or as it was where the fitting may not go there by name.</summary>
    private static BotBuild Fit(
        BotBuild build, string socket, string fitting, HashSet<string> filled, IReadOnlyList<FittingDefinition> fittings,
        string path, string socketAt, string fittingAt, List<ContentError> errors)
    {
        if (build.Sockets.All(s => s.Socket != socket))
        {
            errors.Add(new ContentError(path, socketAt, $"no socket '{socket}' on '{build.Frame}'."));
        }
        else if (!filled.Add(socket))
        {
            errors.Add(new ContentError(path, socketAt, $"'{socket}' is filled twice."));
        }
        else if (fittings.All(f => f.Id.Value != fitting))
        {
            errors.Add(new ContentError(path, fittingAt, $"no fitting '{fitting}'."));
        }
        else
        {
            return build.With(socket, new FittingId(fitting));
        }

        return build;
    }

    /// <summary>Holds an authored build to the rule the player's builds are held to, once nothing in it was refused by name.</summary>
    private static void CheckBuild(
        BotBuild build, int before, IReadOnlyList<ItemDefinition> items, IReadOnlyList<FittingDefinition> fittings,
        string path, string at, List<ContentError> errors)
    {
        if (errors.Count == before && BotBuilds.Fault(items, fittings, build) is { } fault)
        {
            errors.Add(new ContentError(path, at, fault));
        }
    }

    /// <summary>
    /// What a part is built from. Required, though it may be empty. A bot is refused, being no material, and so is a counted
    /// item with no piece weight, because a part taken out leaves as Scrap as heavy as what it was built from.
    /// </summary>
    private static IReadOnlyList<ItemAmount> Cost(
        IReadOnlyList<ItemAmountDto>? authored, IReadOnlyList<ItemDefinition> items, string path, string at, List<ContentError> errors)
    {
        var result = new List<ItemAmount>();
        if (authored is null)
        {
            errors.Add(new ContentError(path, at, "is required."));
            return result;
        }

        var known = items.Select(i => i.Id).ToHashSet();
        for (var j = 0; j < authored.Count; j++)
        {
            if (Amount(authored[j], path, $"{at}[{j}]", known, errors) is not { } amount)
            {
                continue;
            }

            var item = items.First(i => i.Id == amount.Item);
            if (item.Bot)
            {
                errors.Add(new ContentError(path, $"{at}[{j}].item", $"'{item.Id}' is a bot, and no part is built from one."));
            }
            else if (item.Unit == ItemUnit.Count && item.PieceWeight is null)
            {
                errors.Add(new ContentError(
                    path, $"{at}[{j}].item", $"'{item.Id}' has no weight; a part taken out becomes Scrap by the weight of what it cost."));
            }

            result.Add(amount);
        }

        return result;
    }

    /// <summary>
    /// The one capital a frame or a purpose gives a new bot's name. No two frames share one, nor two purposes, or two kinds
    /// of bot would read as one.
    /// </summary>
    private static char? Letter(
        string? word, string? owner, Dictionary<char, string?> taken, string kind, string path, string at, List<ContentError> errors)
    {
        if (Required(word, path, at, errors) is not { } letter)
        {
            return null;
        }

        if (letter.Length != 1 || letter[0] is < 'A' or > 'Z')
        {
            errors.Add(new ContentError(path, at, $"is '{letter}'; it has to be one capital letter, A to Z."));
            return null;
        }

        if (!taken.TryAdd(letter[0], owner))
        {
            errors.Add(new ContentError(path, at, $"'{taken[letter[0]]}' already has {letter}; no two {kind} share a letter."));
            return null;
        }

        return letter[0];
    }

    private static long? Kilograms(long? value, string word, string path, string at, List<ContentError> errors)
    {
        var positive = Positive(value, path, at, errors);
        AtMost(positive, BotPartLimits.MostKilograms, $"milli-kg; a {word} is at most", path, at, errors);
        return positive;
    }

    /// <summary>A power figure, either way: a core's is what it supplies and any other part's what it draws.</summary>
    private static long? Power(long? value, string path, string at, List<ContentError> errors)
    {
        if (value is null)
        {
            errors.Add(new ContentError(path, at, "is required."));
        }
        else if (value is < -BotPartLimits.MostPower or > BotPartLimits.MostPower)
        {
            errors.Add(new ContentError(path, at, $"is {value}; a power is at most {BotPartLimits.MostPower}, drawn or supplied."));
        }

        return value;
    }
}
