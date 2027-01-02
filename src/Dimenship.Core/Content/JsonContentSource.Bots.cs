using Dimenship.Core.Content.Json;
using Dimenship.Core.Programs;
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

    private static readonly IReadOnlyDictionary<string, FrameSize> FrameSizes =
        new Dictionary<string, FrameSize>
        {
            ["small"] = FrameSize.Small,
            ["large"] = FrameSize.Large,
        };

    /// <summary>
    /// The items with each bot's frame on it. After the items and not with them, because a frame costs items that may be
    /// declared below it. Required on a bot, since one with no volume, sockets or cost could be neither built nor fitted, and
    /// refused on anything else.
    /// </summary>
    private static IReadOnlyList<ItemDefinition> LinkFrames(
        ItemsFile file, IReadOnlyList<ItemDefinition> items, ContentFields read)
    {
        var frames = new Dictionary<ItemId, FrameDefinition>();
        var letters = new Dictionary<char, string?>();
        foreach (var (dto, row) in read.Each(file.Items, "items"))
        {
            var at = $"{row}.frame";
            if (dto.Frame is not { } authored)
            {
                if (dto.Bot == true)
                {
                    read.Refuse(at, "is required on a bot: its space, its sockets and what it takes to build.");
                }

                continue;
            }

            if (dto.Bot == false)
            {
                read.Refuse(at, "is for a bot; nothing else has sockets.");
                continue;
            }

            if (Frame(authored, dto.Id, letters, items, at, read) is { } frame && dto.Id is { } id)
            {
                frames[new ItemId(id)] = frame;
            }
        }

        return items.Select(item => frames.TryGetValue(item.Id, out var frame) ? item with { Frame = frame } : item).ToList();
    }

    private static FrameDefinition? Frame(
        FrameDto dto, string? item, Dictionary<char, string?> letters, IReadOnlyList<ItemDefinition> items, string at, ContentFields read)
    {
        var before = read.Faults;
        var letter = Letter(dto.Letter, item, letters, "frames", $"{at}.letter", read);
        var size = read.Named(FrameSizes, "frame size", dto.Size, $"{at}.size");
        var volume = Kilograms(dto.Volume, "volume", $"{at}.volume", read);
        var mass = Kilograms(dto.Mass, "mass", $"{at}.mass", read);
        var power = Power(dto.Power, $"{at}.power", read);
        var cost = Cost(dto.Cost, items, $"{at}.cost", read);
        var energy = read.Positive(dto.Energy, $"{at}.energy");
        var sockets = Sockets(dto.Sockets, $"{at}.sockets", read);

        return read.Faults > before
            ? null
            : new FrameDefinition(
                letter!.Value, size!.Value, volume!.Value, mass!.Value, power!.Value, cost,
                new EnergyAmount(energy!.Value), sockets);
    }

    /// <summary>
    /// A frame's sockets in file order. A name is an id, since a save writes it, and is the frame's only one. A frame has at
    /// most one socket for a tool and one for a thruster: what a bot is for and how it flies are read off one of each
    /// (<see cref="BotReading"/>), so a second would be paid for, carried, and do nothing.
    /// </summary>
    private static IReadOnlyList<SocketDefinition> Sockets(
        IReadOnlyList<SocketDto>? authored, string list, ContentFields read)
    {
        var result = new List<SocketDefinition>();
        if (authored is null)
        {
            read.Refuse(list, "is required.");
            return result;
        }

        var names = new HashSet<string>();
        var single = new HashSet<SocketKind>();
        foreach (var (dto, at) in read.Each(authored, list))
        {
            var name = read.Required(dto.Name, $"{at}.name");
            if (name is not null && !ContentFields.IsId(name))
            {
                read.Refuse($"{at}.name", $"'{name}' does not match {ContentCatalog.IdPattern}.");
            }
            else if (name is not null && !names.Add(name))
            {
                read.Refuse($"{at}.name", $"'{name}' is on this frame twice; a socket is known by its name.");
            }

            var kind = read.Named(SocketKinds, "socket kind", dto.Kind, $"{at}.kind");
            if (kind is SocketKind.Tool or SocketKind.Thruster && !single.Add(kind.Value))
            {
                read.Refuse($"{at}.kind", $"is a second {dto.Kind} socket; a bot works with one tool and flies on one thruster.");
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
        FittingsFile file, IReadOnlyList<ItemDefinition> items, IReadOnlyList<PurposeDto> purposes, ItemId? scrap,
        ContentFields read)
    {
        var result = new List<FittingDefinition>();
        var seen = new HashSet<string>();
        if (file.Fittings is { Count: > 0 } && scrap is null)
        {
            read.Refuse("fittings", "need an item marked scrap in items.json: a fitting taken out of a bot leaves as Scrap.");
        }

        foreach (var (dto, at) in read.Each(file.Fittings, "fittings"))
        {
            var before = read.Faults;
            var id = read.Id(dto.Id, at, seen);
            var label = read.Required(dto.Label, $"{at}.label");
            var kind = read.Named(SocketKinds, "socket kind", dto.Kind, $"{at}.kind");
            var volume = Kilograms(dto.Volume, "volume", $"{at}.volume", read);
            var mass = Kilograms(dto.Mass, "mass", $"{at}.mass", read);
            var power = Power(dto.Power, $"{at}.power", read);
            var cost = Cost(dto.Cost, items, $"{at}.cost", read);
            var energy = read.Positive(dto.Energy, $"{at}.energy");
            var tool = Tool(dto.Tool, kind, purposes, $"{at}.tool", read);
            var thruster = Thruster(dto.Thruster, kind, $"{at}.thruster", read);

            // Optional, and never every size in so many words: a part for any frame says nothing.
            var size = dto.Size is null ? null : read.Named(FrameSizes, "frame size", dto.Size, $"{at}.size");
            CheckAcceleration(thruster, mass, size, items, $"{at}.thruster.force", read);
            var strength = dto.Strength is null ? null : Strength(dto.Strength, $"{at}.strength", read);
            read.StoryFlag(dto.Unlock, $"{at}.unlock");
            if (dto.Unlock is not null && kind == SocketKind.Tool)
            {
                read.Refuse($"{at}.unlock", "is on a tool, which waits with the purpose it is for.");
            }

            if (dto.Camouflage == true && kind is { } hides && hides != SocketKind.Defense)
            {
                read.Refuse($"{at}.camouflage", "is only for a defense fitting.");
            }

            if (read.Faults > before)
            {
                continue;
            }

            result.Add(new FittingDefinition(
                new FittingId(id!), label!, kind!.Value, volume!.Value, mass!.Value, power!.Value, cost,
                new EnergyAmount(energy!.Value), tool, thruster, strength, dto.Unlock, dto.Camouflage == true, size));
        }

        return result;
    }

    /// <summary>What camouflage can pass for, in file order (camouflage spec, Decision 3). None at all is a vessel whose sites ask for no disguise.</summary>
    private static IReadOnlyList<PatternDefinition> LinkPatterns(PatternsFile file, ContentFields read)
    {
        var result = new List<PatternDefinition>();
        var seen = new HashSet<string>();
        foreach (var (dto, at) in read.Each(file.Patterns, "patterns"))
        {
            var id = read.Id(dto.Id, at, seen);
            var label = read.Required(dto.Label, $"{at}.label");
            if (id is not null && label is not null)
            {
                result.Add(new PatternDefinition(new PatternId(id), label));
            }
        }

        return result;
    }

    private static readonly (string Name, Maneuver Value)[] Maneuvers =
    {
        ("head_on", Maneuver.HeadOn), ("circle", Maneuver.Circle), ("break_distance", Maneuver.BreakDistance), ("retreat", Maneuver.Retreat),
    };

    /// <summary>
    /// The tactics in file order, each one of the kernel's maneuvers and no two the same: a report has the maneuver a bot flew and says
    /// it by the tactic's name, so a second name for one would leave it a choice.
    /// </summary>
    private static IReadOnlyList<TacticDefinition> LinkTactics(TacticsFile file, ContentFields read)
    {
        var result = new List<TacticDefinition>();
        var seen = new HashSet<string>();
        var flown = new HashSet<string>();
        foreach (var (dto, at) in read.Each(file.Tactics, "tactics"))
        {
            var before = read.Faults;
            var id = read.Id(dto.Id, at, seen);
            var label = read.Required(dto.Label, $"{at}.label");
            var known = Array.FindIndex(Maneuvers, m => m.Name == dto.Maneuver);
            if (known < 0)
            {
                read.Refuse($"{at}.maneuver", dto.Maneuver is null
                    ? "is required."
                    : $"'{dto.Maneuver}' is not one of {string.Join(", ", Maneuvers.Select(m => m.Name))}.");
            }
            else if (!flown.Add(dto.Maneuver!))
            {
                read.Refuse($"{at}.maneuver", $"'{dto.Maneuver}' is another tactic's already.");
            }

            var range = Range(dto.Range, known < 0 ? null : Maneuvers[known].Value, $"{at}.range", read);
            if (read.Faults == before)
            {
                result.Add(new TacticDefinition(new TacticId(id!), label!, Maneuvers[known].Value, dto.Find == true, range));
            }
        }

        return result;
    }

    /// <summary>What a program may say of a tactic's range, or null where content lets it say nothing.</summary>
    private static RangeLimits? Range(RangeLimitsDto? dto, Maneuver? maneuver, string at, ContentFields read)
    {
        if (dto is null || maneuver is null)
        {
            return null;
        }

        if (!TacticDefinition.HoldsARange(maneuver.Value))
        {
            read.Refuse(at, "is for a tactic that holds a distance from its target.");
            return null;
        }

        if (dto.Least is not (>= 1 and <= RangeLimits.Highest) || dto.Most is not { } most)
        {
            read.Refuse(dto.Least is >= 1 and <= RangeLimits.Highest ? $"{at}.most" : $"{at}.least", $"has to be 1 to {RangeLimits.Highest}, in percent of the best range.");
            return null;
        }

        if (most < dto.Least || most > RangeLimits.Highest)
        {
            read.Refuse($"{at}.most", $"has to be {dto.Least} to {RangeLimits.Highest}, not {most}.");
            return null;
        }

        return new RangeLimits((int)dto.Least, (int)most);
    }

    private static ToolPart? Tool(
        ToolDto? dto, SocketKind? kind, IReadOnlyList<PurposeDto> purposes, string at, ContentFields read)
    {
        if (!Belongs(dto is not null, kind, SocketKind.Tool, "tool", at, read))
        {
            return null;
        }

        var purpose = read.Required(dto!.Purpose, $"{at}.purpose");
        var named = purposes.FirstOrDefault(p => p.Id is not null && p.Id == purpose);
        if (purpose is not null && named is null)
        {
            read.Refuse($"{at}.purpose", $"no purpose '{purpose}' in purposes.json.");
        }

        // Zero for a tool that cuts nothing, a camera, and still written, so that a laser is never one by an omission.
        var cuts = read.NonNegative(dto.CutsPerTick, $"{at}.cutsPerTick");
        var weapon = dto.Weapon is { } written ? Weapon(written, $"{at}.weapon", read) : null;
        if (cuts == 0 && dto.Weapon is null && named?.Targets is { Count: > 0 })
        {
            read.Refuse($"{at}.cutsPerTick", $"is 0, and '{purpose}' has targets; its bot would stand at one to the work limit and take nothing.");
        }

        return purpose is null || cuts is null ? null : new ToolPart(new PurposeId(purpose), cuts.Value, weapon);
    }

    private static ThrusterPart? Thruster(ThrusterDto? dto, SocketKind? kind, string at, ContentFields read)
    {
        if (!Belongs(dto is not null, kind, SocketKind.Thruster, "thruster", at, read))
        {
            return null;
        }

        var force = read.Positive(dto!.Force, BotPartLimits.MostForce, "kg·mm per tick²; a force is at most", $"{at}.force");
        var turn = read.Positive(dto.TurnTicks, FieldRules.LongestTicks, "ticks; a flight turns for at most", $"{at}.turnTicks");
        return force is null || turn is null ? null : new ThrusterPart(force.Value, turn.Value, dto.Hovers ?? false);
    }

    /// <summary>
    /// No thruster may fly any frame it fits past <see cref="FieldRules.LongestDistance"/> a tick, every tick, with nothing
    /// else fitted, which is as light as a bot that flies can be. A stronger one has nothing left to save on a field that
    /// wide, and <see cref="Trips.Flight"/>'s sums, which multiply the acceleration by a time squared, hold only up to there.
    /// </summary>
    private static void CheckAcceleration(
        ThrusterPart? thruster, long? mass, FrameSize? size, IReadOnlyList<ItemDefinition> items, string at, ContentFields read)
    {
        if (thruster is not { Force: > 0 and <= BotPartLimits.MostForce } || mass is not (> 0 and <= BotPartLimits.MostKilograms))
        {
            return;
        }

        foreach (var item in items)
        {
            if (item.Frame is { } frame && frame.Takes(size) && frame.Sockets.Any(s => s.Kind == SocketKind.Thruster)
                && BotReading.Accelerates(thruster.Force, frame.Mass + mass.Value) is var acceleration and > FieldRules.LongestDistance)
            {
                read.Refuse(
                    at,
                    $"is {thruster.Force}, which flies {item.WithArticle()} at {acceleration} mm per tick²; a bot flies at most at {FieldRules.LongestDistance}.");
                return;
            }
        }
    }

    /// <summary>
    /// Whether a tool's or a thruster's own numbers are there to read. A fitting of that kind has them and no other does, and
    /// one whose kind could not be read has had its error.
    /// </summary>
    private static bool Belongs(
        bool given, SocketKind? kind, SocketKind owner, string word, string at, ContentFields read)
    {
        if (kind is null)
        {
            return false;
        }

        if (given != (kind == owner))
        {
            read.Refuse(at, given ? $"is for a {word}; this fitting is none." : $"is required on a {word}.");
            return false;
        }

        return given;
    }

    /// <summary>The purposes in file order, each with the basic set of every frame it can be built on.</summary>
    private static IReadOnlyList<PurposeDefinition> LinkPurposes(
        PurposesFile file, IReadOnlyList<ItemDefinition> items, IReadOnlyList<FittingDefinition> fittings,
        IReadOnlyList<TargetKind> kinds, IReadOnlyList<TacticDefinition> tactics, ContentFields read)
    {
        var result = new List<PurposeDefinition>();
        var seen = new HashSet<string>();
        var letters = new Dictionary<char, string?>();
        foreach (var (dto, at) in read.Each(file.Purposes, "purposes"))
        {
            var before = read.Faults;
            var id = read.Id(dto.Id, at, seen);
            var label = read.Required(dto.Label, $"{at}.label");
            var letter = Letter(dto.Letter, dto.Id, letters, "purposes", $"{at}.letter", read);

            // Required, though it may be empty: a purpose whose author forgot its targets would be one no program could serve.
            var targets = new List<TargetKindId>();
            if (dto.Targets is null)
            {
                read.Refuse($"{at}.targets", "is required: the kinds of target its programs may name, or none.");
            }

            foreach (var (target, where) in read.Each(dto.Targets, $"{at}.targets"))
            {
                if (kinds.FirstOrDefault(k => k.Id.Value == target) is { } kind)
                {
                    targets.Add(kind.Id);
                }
                else
                {
                    read.Refuse(where, $"'{target}' is no kind of target in targets.json.");
                }
            }

            var flown = Tactics(dto, tactics, fittings, $"{at}.tactics", read);
            var sets = BasicSets(dto.BasicSets, items, fittings, $"{at}.basicSets", read);
            read.StoryFlag(dto.Unlock, $"{at}.unlock");
            if (read.Faults == before)
            {
                result.Add(new PurposeDefinition(new PurposeId(id!), label!, letter!.Value, targets, sets, dto.Unlock) { Tactics = flown });
            }
        }

        return result;
    }

    /// <summary>
    /// The tactics a purpose lists, or none where it says nothing: most work has none. They are for work whose every tool is a weapon,
    /// since a tactic is how a bot flies at an enemy it shoots at. And one of them all flies head on, or a report of a bot whose program set
    /// nothing would have no word for what it did.
    /// </summary>
    private static IReadOnlyList<TacticId> Tactics(
        PurposeDto dto, IReadOnlyList<TacticDefinition> tactics, IReadOnlyList<FittingDefinition> fittings, string at, ContentFields read)
    {
        var result = new List<TacticId>();
        if (dto.Tactics is not { Count: > 0 })
        {
            return result;
        }

        foreach (var (written, where) in read.Each(dto.Tactics, at))
        {
            if (tactics.FirstOrDefault(t => t.Id.Value == written) is not { } tactic)
            {
                read.Refuse(where, $"'{written}' is no tactic in tactics.json.");
            }
            else if (result.Contains(tactic.Id))
            {
                read.Refuse(where, $"'{written}' is listed already.");
            }
            else
            {
                result.Add(tactic.Id);
            }
        }

        if (fittings.FirstOrDefault(f => f.Tool is { Weapon: null } tool && tool.Purpose.Value == dto.Id) is { } harmless)
        {
            read.Refuse(at, $"are for a fight, and '{dto.Id}' has a tool that is no weapon, {harmless.Label}.");
        }

        if (tactics.All(t => t.Maneuver != Maneuver.HeadOn))
        {
            read.Refuse(at, "need a tactic in tactics.json that flies head_on: it is what a bot flies while its program sets none.");
        }

        return result;
    }

    /// <summary>
    /// Where a list of a file has the row something linked was read from. Looked up by what names it, since the linked lists
    /// leave out the rows that were refused.
    /// </summary>
    private static string Place<T>(string list, IReadOnlyList<T>? file, Func<T, bool> named) =>
        $"{list}[{(file ?? Array.Empty<T>()).TakeWhile(dto => !named(dto)).Count()}]";

    /// <summary>
    /// What the story keeps back has to come open together (drone swarm spec, Decision 20). A flag no site waits for is one no world
    /// may record, so what named it would stay closed for good. A site whose work waits must wait for the same flag, or the story would open
    /// a place nobody can be sent to. And a basic set of work that is open may hold no part that waits, since a screen would offer a bot the
    /// kernel refuses.
    /// </summary>
    private static void CheckUnlocks(
        IReadOnlyList<StratumDefinition> strata, StrataFile strataFile, IReadOnlyList<PurposeDefinition> purposes, PurposesFile purposesFile,
        IReadOnlyList<FittingDefinition> fittings, FittingsFile fittingsFile, IReadOnlyDictionary<string, ContentFields> read)
    {
        // Read off what the files say, so a site refused for a fault of its own is not also said to be missing here.
        var recorded = (strataFile.Strata ?? Array.Empty<StratumDto>()).Select(s => s.Unlock).OfType<string>().ToHashSet();
        foreach (var purpose in purposes)
        {
            var at = Place("purposes", purposesFile.Purposes, dto => dto.Id == purpose.Id.Value);
            if (purpose.Unlock is { } flag && !recorded.Contains(flag))
            {
                read["purposes.json"].Refuse($"{at}.unlock", $"no site waits for '{flag}', so nothing could record it.");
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
                        read["purposes.json"].Refuse(
                            $"{at}.basicSets[{i}]", $"holds {part.Label}, which waits for '{waits}', and the purpose does not.");
                    }
                }
            }
        }

        foreach (var fitting in fittings.Where(f => f.Unlock is { } flag && !recorded.Contains(flag)))
        {
            var at = Place("fittings", fittingsFile.Fittings, dto => dto.Id == fitting.Id.Value);
            read["fittings.json"].Refuse($"{at}.unlock", $"no site waits for '{fitting.Unlock}', so nothing could record it.");
        }

        foreach (var site in strata)
        {
            if (site.Purpose is { } work && purposes.First(p => p.Id == work).Unlock is { } flag && site.Unlock != flag)
            {
                var at = Place("strata", strataFile.Strata, dto => dto.Id == site.Id.Value);
                read["strata.json"].Refuse(
                    $"{at}.unlock", $"has to be '{flag}', which '{work}' waits for: nobody could be sent there before.");
            }
        }
    }

    /// <summary>
    /// What has to be found (fighter programs spec, Decision 20): each tactic and property marked so is in the program of some site's swarm, or nothing could ever open
    /// it; a site that is found only after another's drones were learned from names one whose drones teach something; and the first program for a purpose says none of it, or a new bot would start on a program its vessel may not write. Asked of the whole catalog, and only
    /// where the rest of it is sound: a swarm left out for a fault of its own would have every find of its program told of too.
    /// </summary>
    private static void CheckFinds(
        ContentCatalog catalog, TacticsFile tactics, TargetKindsFile targets, ProgramsFile programs, StrataFile strata, IReadOnlyDictionary<string, ContentFields> read)
    {
        if (read.Values.Any(r => r.Faults > 0))
        {
            return;
        }

        const string Nowhere = "has to be found, and no site's swarm has a program that uses it.";
        var all = ProgramFinds.All(catalog);
        foreach (var (id, tactic, kind, property) in ProgramFinds.Marked(catalog).Where(m => !all.Contains(m.Id)))
        {
            if (tactic is { } flown)
            {
                read["tactics.json"].Refuse($"{Place("tactics", tactics.Tactics, t => t.Id == flown.Value)}.find", Nowhere);
            }
            else
            {
                var at = Place("targetKinds", targets.TargetKinds, k => k.Id == kind!.Value.Value);
                var declared = targets.TargetKinds!.First(k => k.Id == kind!.Value.Value).Properties;
                read["targets.json"].Refuse($"{at}.{Place("properties", declared, p => p.Id == property)}.find", Nowhere);
            }
        }

        foreach (var site in catalog.SitesToFind)
        {
            if (site.Scan!.After is { } after && ProgramFinds.TaughtBy(catalog.Stratum(after), catalog).Count == 0)
            {
                read["strata.json"].Refuse(
                    $"{Place("strata", strata.Strata, s => s.Id == site.Id.Value)}.scan.after", $"'{after}' has no drones that use anything to be found, so it would wait for good.");
            }
        }

        foreach (var purpose in catalog.Purposes)
        {
            if (catalog.FirstProgramFor(ProgramFor.OfPurpose(purpose.Id)) is { } first && ProgramFinds.UsedBy(first.Rules, catalog) is [var used, ..])
            {
                read["programs.json"].Refuse(
                    $"{Place("programs", programs.Programs, p => p.Id == first.Id.Value)}.rules",
                    $"says '{ProgramFinds.Label(used, catalog)}', which has to be found, and is the program a new bot for {purpose.Label} starts on.");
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
        string at, ContentFields read)
    {
        var result = new List<BotBuild>();
        if (authored is not { Count: > 0 })
        {
            read.Refuse(at, "is required: the basic set of at least one frame.");
            return result;
        }

        var frames = new HashSet<string>();
        foreach (var (dto, set) in read.Each(authored, at))
        {
            var name = read.Required(dto.Frame, $"{set}.frame");
            if (name is null)
            {
                continue;
            }

            if (!frames.Add(name))
            {
                read.Refuse($"{set}.frame", $"'{name}' already has a basic set for this purpose.");
                continue;
            }

            var item = items.FirstOrDefault(k => k.Id.Value == name);
            if (item is not { Bot: true })
            {
                read.Refuse($"{set}.frame", $"'{name}' is no frame; a frame is a bot in items.json.");
                continue;
            }

            // A bot whose frame did not link has had its error, and its sockets are not known.
            if (item.Frame is { } frame)
            {
                result.Add(BasicSet(dto, BotBuilds.Empty(item.Id, frame), items, fittings, set, read));
            }
        }

        return result;
    }

    private static BotBuild BasicSet(
        BasicSetDto dto, BotBuild build, IReadOnlyList<ItemDefinition> items, IReadOnlyList<FittingDefinition> fittings,
        string at, ContentFields read)
    {
        var before = read.Faults;
        if (dto.Fittings is null)
        {
            read.Refuse($"{at}.fittings", "is required.");
        }

        var filled = new HashSet<string>();
        foreach (var (written, one) in read.Each(dto.Fittings, $"{at}.fittings"))
        {
            var socket = read.Required(written.Socket, $"{one}.socket");
            var fitting = read.Required(written.Fitting, $"{one}.fitting");
            if (socket is not null && fitting is not null)
            {
                build = Fit(build, socket, fitting, filled, fittings, $"{one}.socket", $"{one}.fitting", read);
            }
        }

        CheckBuild(build, before, items, fittings, at, read);
        return build;
    }

    /// <summary>The build with one authored fitting in its socket, or as it was where the fitting may not go there by name.</summary>
    private static BotBuild Fit(
        BotBuild build, string socket, string fitting, HashSet<string> filled, IReadOnlyList<FittingDefinition> fittings,
        string socketAt, string fittingAt, ContentFields read)
    {
        if (build.Sockets.All(s => s.Socket != socket))
        {
            read.Refuse(socketAt, $"no socket '{socket}' on '{build.Frame}'.");
        }
        else if (!filled.Add(socket))
        {
            read.Refuse(socketAt, $"'{socket}' is filled twice.");
        }
        else if (fittings.All(f => f.Id.Value != fitting))
        {
            read.Refuse(fittingAt, $"no fitting '{fitting}'.");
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
        string at, ContentFields read)
    {
        if (read.Faults == before && BotBuilds.Fault(items, fittings, build) is { } fault)
        {
            read.Refuse(at, fault);
        }
    }

    /// <summary>
    /// What a part is built from. Required, though it may be empty. A bot is refused, being no material, and so is a counted
    /// item with no piece weight, because a part taken out leaves as Scrap as heavy as what it was built from.
    /// </summary>
    private static IReadOnlyList<ItemAmount> Cost(
        IReadOnlyList<ItemAmountDto>? authored, IReadOnlyList<ItemDefinition> items, string list, ContentFields read)
    {
        var result = new List<ItemAmount>();
        if (authored is null)
        {
            read.Refuse(list, "is required.");
            return result;
        }

        var known = items.Select(i => i.Id).ToHashSet();
        foreach (var (dto, at) in read.Each(authored, list))
        {
            if (read.Amount(dto, at, known) is not { } amount)
            {
                continue;
            }

            var item = items.First(i => i.Id == amount.Item);
            if (item.Bot)
            {
                read.Refuse($"{at}.item", $"'{item.Id}' is a bot, and no part is built from one.");
            }
            else if (item.Unit == ItemUnit.Count && item.PieceWeight is null)
            {
                read.Refuse($"{at}.item", $"'{item.Id}' has no weight; a part taken out becomes Scrap by the weight of what it cost.");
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
        string? word, string? owner, Dictionary<char, string?> taken, string kind, string at, ContentFields read)
    {
        if (read.Required(word, at) is not { } letter)
        {
            return null;
        }

        if (letter.Length != 1 || letter[0] is < 'A' or > 'Z')
        {
            read.Refuse(at, $"is '{letter}'; it has to be one capital letter, A to Z.");
            return null;
        }

        if (!taken.TryAdd(letter[0], owner))
        {
            read.Refuse(at, $"'{taken[letter[0]]}' already has {letter}; no two {kind} share a letter.");
            return null;
        }

        return letter[0];
    }

    private static long? Kilograms(long? value, string word, string at, ContentFields read) =>
        read.Positive(value, BotPartLimits.MostKilograms, $"milli-kg; a {word} is at most", at);

    /// <summary>A power figure, either way: a core's is what it supplies and any other part's what it draws.</summary>
    private static long? Power(long? value, string at, ContentFields read)
    {
        var power = read.Required(value, at);
        if (power is < -BotPartLimits.MostPower or > BotPartLimits.MostPower)
        {
            read.Refuse(at, $"is {power}; a power is at most {BotPartLimits.MostPower}, drawn or supplied.");
        }

        return power;
    }
}
