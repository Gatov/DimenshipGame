using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Trips;

/// <summary>
/// One bot of a crew, the program it flies (mining bot programs spec, Decision 7) and the bay it flies from, counted from
/// 1. A bay of 0 is the next in order, so a crew named with no bays fills bays 1, 2 and so on. The bot is given by its
/// build and not by who it is: a trip is worked out again whenever it is read, and a bot looked up by then may have been
/// refitted since (bot equipment spec, Decision 7).
/// </summary>
public sealed record CrewMember(BotBuild Build, FacilityProgram Program, int Bay = 0);

/// <summary>What a bot is doing over one leg of a field trip.</summary>
public enum LegKind
{
    /// <summary>At the craft, with nothing in hand.</summary>
    Docked,

    /// <summary>Flying from one place to another.</summary>
    Fly,

    /// <summary>Away from the craft, with nothing in hand.</summary>
    Hover,

    /// <summary>Cutting a rock.</summary>
    Cut,

    /// <summary>At the craft, putting its load into the hold.</summary>
    Unload,

    /// <summary>
    /// Fighting a flier of the other crew, in a field with a swarm (drone swarm spec, Decision 11), flown as <see cref="BotLeg.Flown"/> says.
    /// </summary>
    Engage,

    /// <summary>Lying where it fell, to the end of the work (drone swarm spec, Decision 5).</summary>
    Down,

    /// <summary>Taking a fallen drone's scrap aboard (drone swarm spec, Decision 14).</summary>
    Load,

    /// <summary>Flying round the ship it guards, with nobody to fight: a drone's, and never a bot's (drone swarm spec, Decision 10).</summary>
    Patrol,

    /// <summary>
    /// Flying to the craft because its tactic is retreat: a bot's, and never a drone's (fighter programs spec, Decision 18). Not a
    /// <see cref="Fly"/>, which is flown to its end: a bot in retreat runs its program on every tick, and may call it off.
    /// </summary>
    Retreat,
}

/// <summary>
/// One leg of one bot's trip: <see cref="Kind"/> from tick <see cref="Start"/> to <see cref="End"/> (exclusive), from one
/// place to another, the two equal for a leg that goes nowhere. <see cref="Rock"/> is the rock flown to or stood at, from
/// 1, and 0 at the craft or on the way to it. <see cref="CargoBefore"/> and <see cref="CargoAfter"/> are what the bot
/// carries as the leg starts and as it ends. A bot's legs tile the work from tick 0 with no gap, so the animation can
/// play any moment of it.
/// <para>
/// Where a swarm flies there are legs of its drones too. <see cref="Rock"/> of an
/// <see cref="LegKind.Engage"/> is the number of the enemy: a drone's in the swarm for a bot, and for a drone the bot's place
/// in the crew. A <see cref="LegKind.Hover"/> begun in the middle of a fight is at no rock (<see cref="OpenSpace"/>), and nor is a <see cref="LegKind.Patrol"/>. None of them
/// goes straight from <see cref="From"/> to <see cref="To"/>, and nor does any flight there: where a flier was between the two
/// is its path's to say (<see cref="FieldRun.BotPath"/>). A flier's last leg may be <see cref="LegKind.Down"/>, in open space too.
/// One that goes down as the work ends has none, having been down for no tick of it: <see cref="FieldRun.Outcomes"/> says so.
/// </para>
/// <para>
/// <see cref="IsScrap"/> says that <see cref="Rock"/> is a heap of scrap, by the number of the drone that left it, on a flight to
/// it, at it and loading it. Rocks and heaps are both counted from 1, and a reader that did not ask would take one for the other.
/// </para>
/// <para>
/// <see cref="Flown"/> is how an <see cref="LegKind.Engage"/> was flown, and null on any other: a fight with one enemy is a leg for each
/// tactic it was fought by, in turn. The <see cref="Rock"/> of a <see cref="LegKind.Retreat"/> is the enemy the bot still had as its target, whom it
/// shoots at on the way, or 0 with none; where it ends, at its dock or where the retreat was called off, is <see cref="To"/>.
/// <see cref="RangePercent"/> is the share of its weapon's best range it was flown at, where its program said one.
/// </para>
/// </summary>
public sealed record BotLeg(
    LegKind Kind, long Start, long End, int Rock, FieldPoint From, FieldPoint To, long CargoBefore, long CargoAfter, bool IsScrap = false,
    Maneuver? Flown = null, int? RangePercent = null)
{
    /// <summary>The <see cref="Rock"/> of a flier that stands at none. Below any rock's number, and not 0, which is home.</summary>
    public const int OpenSpace = -1;
}

/// <summary>
/// A rock field trip worked out whole, before the craft leaves (seeded rock field spec, Decisions 3 to 8): every bot's
/// legs, what lands, and the report. It is a function of the site's rules, the field, the hold, the crew and the catalog
/// and of nothing else: no clock, no random number, nothing cached. So the kernel, the launch screen and the animation
/// read one answer, a save need store only the seed and the crew's programs, and the same launch is the same trip.
/// <see cref="FieldTrip"/> has the rules by which it is flown.
/// <para>
/// A bot whose build cannot work a field is of the crew all the same (bot equipment spec, Decision 6): it is docked in its
/// bay from the first tick to the last, its program is never asked, and the report says why. Refused here, it would stop the
/// vessel on the tick its craft arrived, and a save of that trip could never be loaded.
/// </para>
/// <para>
/// Beside the legs it answers for any moment in milli-ticks: where a bot is, what it carries, what is left of a rock and
/// what has landed. The answers are worked out from the legs and not recorded a tick at a time, which they can be because
/// a cut takes the bot's full rate on every tick but its last. They move evenly inside a tick and meet the kernel's own
/// numbers at every whole one, and a moment before or after the work is its start or its end. The screen asks these and
/// keeps no sums of its own, so it cannot show a load the kernel does not have.
/// </para>
/// <para>
/// <see cref="Hold"/> is the most the trip could land, the field's total or the craft's hold, whichever is less: a
/// reading of its progress measures against that, so a short trip reads short of the hold and not full of what it
/// happened to land. Where a swarm flies the total is with the scrap of all of it. <see cref="Bays"/> is the bay each of <see cref="Bots"/> flew from, going up: a craft whose bay 1
/// was left empty sends its one bot from bay 2, and the report and the scene say bay 2. <see cref="Item"/> is what the
/// rocks give, and Scrap wherever drones leave any.
/// </para>
/// <para>
/// In a field with a swarm it holds the drones' legs beside the bots', and for each flier where it was and how it went at
/// every tick, 0 to <see cref="WorkTicks"/>. A steered flight cannot be worked out from its two ends, so there the path is
/// kept, and any moment inside a tick is <see cref="Steering.Between"/> of its two. A mining run keeps none.
/// </para>
/// <para>
/// Two runs are equal when everything they say is: the lists are compared by what they hold, so a test, a snapshot or a
/// cache can compare whole runs, as a record of lists would not.
/// </para>
/// </summary>
public sealed class FieldRun : IEquatable<FieldRun>
{
    /// <summary>What each bot can do, which its legs are read with.</summary>
    private readonly IReadOnlyList<BotReading> _readings;

    private readonly IReadOnlyList<IReadOnlyList<Flier>> _botPaths;
    private readonly IReadOnlyList<IReadOnlyList<Flier>> _dronePaths;
    private readonly IReadOnlyList<long?> _droneDowns;

    internal FieldRun(
        long workTicks, ItemId item, long landed, long hold, IReadOnlyList<FieldRock> rocks, IReadOnlyList<BotReading> readings,
        IReadOnlyList<IReadOnlyList<BotLeg>> bots, IReadOnlyList<int> bays, IReadOnlyList<RunNote> report,
        IReadOnlyList<IReadOnlyList<Flier>> botPaths, IReadOnlyList<IReadOnlyList<BotLeg>> drones, IReadOnlyList<IReadOnlyList<Flier>> dronePaths,
        bool lost, IReadOnlyList<BotOutcome> outcomes, IReadOnlyList<long?> droneDowns, IReadOnlyList<Shot> shots, SwarmRules? swarm)
    {
        WorkTicks = workTicks;
        Item = item;
        Landed = landed;
        Hold = hold;
        Rocks = rocks;
        _readings = readings;
        Bots = bots;
        Bays = bays;
        Report = report;
        _botPaths = botPaths;
        Drones = drones;
        _dronePaths = dronePaths;
        Lost = lost;
        Outcomes = outcomes;
        _droneDowns = droneDowns;
        Shots = shots;
        Swarm = swarm;
    }

    public long WorkTicks { get; }

    public ItemId Item { get; }

    public long Landed { get; }

    public long Hold { get; }

    public IReadOnlyList<FieldRock> Rocks { get; }

    /// <summary>Each bot's legs, in bay order. A bot of a trip that ended as it began has none.</summary>
    public IReadOnlyList<IReadOnlyList<BotLeg>> Bots { get; }

    public IReadOnlyList<int> Bays { get; }

    /// <summary>Each drone's legs, by its number less 1. None where the field has no swarm.</summary>
    public IReadOnlyList<IReadOnlyList<BotLeg>> Drones { get; }

    /// <summary>
    /// The rules of the swarm the drones are of, null where there is none: whose scrap theirs is, and for the drawing where the ship lies and
    /// how far round it they see.
    /// </summary>
    public SwarmRules? Swarm { get; }

    public IReadOnlyList<RunNote> Report { get; }

    /// <summary>
    /// Whether every bot that left the craft is down (drone swarm spec, Decision 6), so that it made its emergency return: it
    /// lands nothing, not even what had been put into it, and none of those bots comes home.
    /// </summary>
    public bool Lost { get; }

    /// <summary>What became of each bot, in the order of <see cref="Bots"/>.</summary>
    public IReadOnlyList<BotOutcome> Outcomes { get; }

    /// <summary>Every shot of both crews, by tick, the bots' of a tick before the drones'. None where there is no swarm.</summary>
    public IReadOnlyList<Shot> Shots { get; }

    /// <summary>
    /// Whether a bot is aboard as the craft docks: every one of a trip that is not lost, those that are down too, and of a
    /// lost trip those that never left. <paramref name="bot"/> is its place in <see cref="Bots"/>.
    /// </summary>
    public bool ComesHome(int bot) => !Lost || !Outcomes[bot].Left;

    /// <summary>The first tick a drone was down, by its place in <see cref="Drones"/>, or null for one that never was.</summary>
    public long? DroneDownAt(int drone) => _droneDowns[drone];

    /// <summary>
    /// The most a trip to a field site can land: what every field of the site holds at the least, and the scrap of the largest
    /// swarm it grows, or the craft's hold if that is less. What a launch keeps room for in the pad's hold, whatever the crew's programs will do. The least total
    /// and not the field's own, because the launch screen says it before there is a field, and room kept by the field
    /// flown would tell the player how rich it is. The largest swarm, where the rocks go by the least field, because rocks are always
    /// there and scrap is there only for who shoots it down: the hold could never take more than was kept, and a crew that beat a
    /// large swarm would leave its scrap behind for no reason it was told.
    /// </summary>
    public static long MostLanded(StratumDefinition site, FacilityArchetype? dock)
    {
        ArgumentNullException.ThrowIfNull(site);
        var field = site.Field ?? throw new ArgumentException($"'{site.Id}' is not a rock field.", nameof(site));
        var most = field.LeastTotal + (field.Swarm?.MostScrap ?? 0);
        return dock?.CraftHold is { } hold ? Math.Min(most, hold) : most;
    }

    /// <summary>
    /// The trip <paramref name="crew"/>, in bay order, flies at <paramref name="site"/> on the field of
    /// <paramref name="seed"/>. It lands at most <see cref="MostLanded"/>, which is the room the launch kept, so a craft
    /// with no hold authored never brings back more than was made room for.
    /// </summary>
    public static FieldRun Of(
        StratumDefinition site, FacilityArchetype? dock, IReadOnlyList<CrewMember> crew, ContentCatalog catalog, ulong seed) =>
        Of(site, dock, crew, catalog, seed, null);

    /// <summary>
    /// The same trip, with each bot's causes written into <paramref name="trace"/> as it is flown. <see cref="FieldTrace"/>'s
    /// door and nobody else's: a trace is asked for one trip somebody is looking at, never for every read of a mission.
    /// </summary>
    internal static FieldRun Of(
        StratumDefinition site, FacilityArchetype? dock, IReadOnlyList<CrewMember> crew, ContentCatalog catalog, ulong seed,
        TraceRecorder? trace)
    {
        ArgumentNullException.ThrowIfNull(site);
        var most = MostLanded(site, dock);
        var item = site.Yields.Count == 1
            ? site.Yields[0].Item
            : throw new ArgumentException($"'{site.Id}' yields {site.Yields.Count} items; a field yields one.", nameof(site));
        return Of(site.Field!, site.Field!.Grow(seed), item, most, crew, catalog, site.Field!.Swarm?.Grow(seed), trace);
    }

    /// <summary>
    /// The trip <paramref name="crew"/>, in bay order, flies on <paramref name="rocks"/> for a craft that holds
    /// <paramref name="hold"/>. A crew of nobody works no time and has nothing to report: a line about a hold left short
    /// would blame programs nobody flew. <paramref name="drones"/> are where the swarm's stand, which a field with one has to
    /// be given and any other may not be.
    /// </summary>
    public static FieldRun Of(
        FieldRules rules, IReadOnlyList<FieldRock> rocks, ItemId item, long hold, IReadOnlyList<CrewMember> crew, ContentCatalog catalog,
        IReadOnlyList<FieldPoint>? drones = null) =>
        Of(rules, rocks, item, hold, crew, catalog, drones, null);

    /// <summary>The same trip, traced: <see cref="FieldTrace"/>'s door, as the one above.</summary>
    internal static FieldRun Of(
        FieldRules rules, IReadOnlyList<FieldRock> rocks, ItemId item, long hold, IReadOnlyList<CrewMember> crew, ContentCatalog catalog,
        IReadOnlyList<FieldPoint>? drones, TraceRecorder? trace)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(rocks);
        ArgumentNullException.ThrowIfNull(crew);
        ArgumentNullException.ThrowIfNull(catalog);
        if (crew.Count > FieldRules.PlacesAtARock)
        {
            throw new ArgumentException($"{crew.Count} bots cannot all stand at a rock; it has {FieldRules.PlacesAtARock} places.", nameof(crew));
        }

        var bays = crew.Select((member, i) => member.Bay > 0 ? member.Bay : i + 1).ToList();
        if (bays.Zip(bays.Skip(1)).Any(pair => pair.Second <= pair.First))
        {
            throw new ArgumentException($"A crew's bays go up in bay order; these are {string.Join(", ", bays)}.", nameof(crew));
        }

        if (rules.Swarm is null != drones is null)
        {
            throw new ArgumentException("A field with a swarm is flown with its drones, and any other with none.", nameof(drones));
        }

        drones ??= Array.Empty<FieldPoint>();
        var swarmProgram = rules.Swarm is { } swarm
            ? catalog.SwarmProgram(swarm.Program)
                ?? throw new ArgumentException($"There is no swarm program '{swarm.Program}'.", nameof(catalog))
            : null;
        var readings = crew.Select(member => BotReading.Of(catalog, member.Build)).ToList();
        for (var i = 0; i < readings.Count; i++)
        {
            // It would stand at a rock taking nothing to the work limit, or have no range to circle a drone at. The loader lets
            // no such tool be for the site's work, so this is no lack of the player's making and has no line in a report. A
            // broken one is, and its bot is offered no rock.
            if (readings[i].Lack(rules) != BotLack.None)
            {
                continue;
            }

            if (rules.HasRocks && readings[i] is { CutsPerTick: < 1, ToolIsBroken: false })
            {
                throw new ArgumentException($"The tool of the '{crew[i].Build.Frame}' in bay {bays[i]} cuts nothing.", nameof(crew));
            }

            if (rules.Swarm is not null && readings[i].Weapon is null)
            {
                throw new ArgumentException($"The tool of the '{crew[i].Build.Frame}' in bay {bays[i]} is no weapon.", nameof(crew));
            }

            if (rules.Swarm is not null && BotBuilds.Fitted(catalog, crew[i].Build).FirstOrDefault(p => p.Fitting.Strength is null).Fitting is { } unbreakable)
            {
                throw new ArgumentException($"The '{unbreakable.Id}' in bay {bays[i]} has no strength, and a swarm shoots at it.", nameof(crew));
            }
        }

        var damage = crew.Select(member => BotDamage.Of(catalog, member.Build)).ToList();
        return new FieldTrip(rules, rocks, hold, crew, bays, readings, damage, drones, swarmProgram, catalog.Tactics, trace).Fly(item);
    }

    /// <summary>The leg a bot is on. <paramref name="bot"/> is its place in <see cref="Bots"/>, from 0, and not its bay.</summary>
    public BotLeg LegAt(int bot, long milliTick) => LegOf(Bots[bot], milliTick) ?? Standing(Dock(Bays[bot]));

    /// <summary>The leg a drone is on, by its place in <see cref="Drones"/>.</summary>
    public BotLeg DroneLegAt(int drone, long milliTick) => LegOf(Drones[drone], milliTick) ?? Standing(_dronePaths[drone][0].At);

    /// <summary>What a flier of a trip that ended as it began is on, whose work had no tick for a leg.</summary>
    private static BotLeg Standing(FieldPoint home) => new(LegKind.Docked, 0, 0, 0, home, home, 0, 0);

    private static BotLeg? LegOf(IReadOnlyList<BotLeg> legs, long milliTick)
    {
        if (legs.Count == 0)
        {
            return null;
        }

        // By index, here and in the answers below: the scene asks them for every bot and rock on every frame, and an
        // enumerator over an interface's list is an allocation each time.
        for (var i = 0; i < legs.Count; i++)
        {
            if (milliTick < legs[i].End * Units.MilliPerTick)
            {
                return legs[i];
            }
        }

        return legs[^1];
    }

    /// <summary>
    /// Where a bot was and how it went as each tick of the work began, the last entry as it ended; nothing in a field with no
    /// swarm, whose flights are <see cref="Flight"/>'s. <paramref name="bot"/> is its place in <see cref="Bots"/>.
    /// </summary>
    public IReadOnlyList<Flier> BotPath(int bot) => _botPaths[bot];

    /// <summary>The same for a drone, by its place in <see cref="Drones"/>.</summary>
    public IReadOnlyList<Flier> DronePath(int drone) => _dronePaths[drone];

    /// <summary>
    /// The push of a bot's thruster over a tick of the work, which is the way it is turned (drone swarm spec, Decision 11): nothing
    /// for one that has none to give, and in a field with no swarm, whose flights are <see cref="Flight"/>'s.
    /// </summary>
    public FieldVelocity BotThrust(int bot, int tick) => ThrustOf(BotPath(bot), LegAt(bot, tick * Units.MilliPerTick), _readings[bot].Acceleration, tick);

    /// <summary>The same for a drone, by its place in <see cref="Drones"/>.</summary>
    public FieldVelocity DroneThrust(int drone, int tick) => ThrustOf(DronePath(drone), DroneLegAt(drone, tick * Units.MilliPerTick), Swarm!.Drone.Acceleration, tick);

    private FieldVelocity ThrustOf(IReadOnlyList<Flier> path, BotLeg leg, long acceleration, int tick) =>
        tick < 0 || tick + 1 >= path.Count || leg.Kind is not (LegKind.Engage or LegKind.Patrol or LegKind.Fly or LegKind.Hover or LegKind.Retreat)
            ? default
            : Steering.Thrust(
                path[tick], path[tick + 1].At, acceleration, Steering.TopSpeed(acceleration, Swarm!.SprintTicks),
                circles: leg.Kind is LegKind.Engage or LegKind.Patrol);

    /// <summary>Where a drone is, by its place in <see cref="Drones"/>.</summary>
    public FieldPoint DronePlace(int drone, long milliTick) => Along(_dronePaths[drone], milliTick);

    private static FieldPoint Along(IReadOnlyList<Flier> path, long milliTick)
    {
        var moment = Math.Clamp(milliTick, 0, (path.Count - 1) * Units.MilliPerTick);
        var tick = (int)(moment / Units.MilliPerTick);
        return tick == path.Count - 1 ? path[tick].At : Steering.Between(path[tick], path[tick + 1], moment % Units.MilliPerTick);
    }

    /// <summary>Where a bot is: on its path where it was steered, or along its flight as <see cref="Flight"/> has it, or where it stands.</summary>
    public FieldPoint Place(int bot, long milliTick)
    {
        if (BotPath(bot) is { Count: > 0 } path)
        {
            return Along(path, milliTick);
        }

        var leg = LegAt(bot, milliTick);
        return leg.Kind == LegKind.Fly
            ? Flight.Place(leg.From, leg.To, leg.End - leg.Start, _readings[bot].TurnTicks, milliTick - leg.Start * Units.MilliPerTick)
            : leg.To;
    }

    /// <summary>
    /// The ticks a bot spends turning on each of its flights. For the drawing, which asks <see cref="Flight"/> for the
    /// stages of the flights in <see cref="Bots"/> and could not without the number this run was flown with.
    /// </summary>
    public long TurnTicks(int bot) => _readings[bot].TurnTicks;

    /// <summary>What a bot's thruster gives it at its fullest, which a push is measured against.</summary>
    public long Accelerates(int bot) => _readings[bot].Acceleration;

    /// <summary>The most a bot carries, in milli-units, which its cargo is measured against.</summary>
    public long Carries(int bot) => _readings[bot].Hold;

    /// <summary>What a bot carries, in milli-units.</summary>
    public long Carried(int bot, long milliTick)
    {
        var leg = LegAt(bot, milliTick);
        return leg.CargoBefore + Taken(bot, leg, milliTick) - Unloaded(leg, milliTick);
    }

    /// <summary>What is left of a rock, in milli-units. <paramref name="rock"/> is its number, from 1.</summary>
    public long Left(int rock, long milliTick) => Rocks[rock - 1].Load - TakenOf(LegKind.Cut, rock, milliTick);

    /// <summary>
    /// What lies of a drone's scrap, in milli-units: nothing while it flies, all of it from the tick it is down, less what has been
    /// loaded. <paramref name="drone"/> is its place in <see cref="Drones"/>, from 0, and its scrap lies where it does.
    /// </summary>
    public long ScrapLeft(int drone, long milliTick) =>
        DroneDownAt(drone) is { } fell && milliTick >= fell * Units.MilliPerTick
            ? Swarm!.Drone.Scrap - TakenOf(LegKind.Load, drone + 1, milliTick)
            : 0;

    /// <summary>What the crew has taken of one rock by its cuts, or of one heap by its loads.</summary>
    private long TakenOf(LegKind kind, int number, long milliTick)
    {
        long taken = 0;
        for (var bot = 0; bot < Bots.Count; bot++)
        {
            var legs = Bots[bot];
            for (var i = 0; i < legs.Count; i++)
            {
                taken += legs[i].Kind == kind && legs[i].Rock == number ? Taken(bot, legs[i], milliTick) : 0;
            }
        }

        return taken;
    }

    /// <summary>
    /// The tick the last of a rock is cut at, or null for one the trip leaves something of. Every cut of
    /// a rock under way ends with the tick that empties it and none begins after, so it is the last cut's end and needs no
    /// searching for. For the puff a rock leaves as it goes, which is drawn by the time since.
    /// </summary>
    public long? GoneAt(int rock)
    {
        long last = 0;
        for (var bot = 0; bot < Bots.Count; bot++)
        {
            var legs = Bots[bot];
            for (var i = 0; i < legs.Count; i++)
            {
                last = legs[i].Kind == LegKind.Cut && legs[i].Rock == rock ? Math.Max(last, legs[i].End) : last;
            }
        }

        return Left(rock, last * Units.MilliPerTick) == 0 ? last : null;
    }

    /// <summary>What has been put into the craft's hold, in milli-units. On a lost trip none of it comes to the vessel (<see cref="Landed"/>).</summary>
    public long LandedAt(long milliTick)
    {
        long landed = 0;
        for (var bot = 0; bot < Bots.Count; bot++)
        {
            var legs = Bots[bot];
            for (var i = 0; i < legs.Count; i++)
            {
                landed += Unloaded(legs[i], milliTick);
            }
        }

        return landed;
    }

    /// <summary>
    /// What one bot put into the hold over the whole trip, in milli-units: its own share of <see cref="Landed"/>, which the
    /// shares of all <see cref="Bots"/> add up to, and so nothing of a lost trip. <paramref name="bot"/> is its place in
    /// <see cref="Bots"/>, from 0.
    /// </summary>
    public long LandedBy(int bot) => Lost ? 0 : Bots[bot].Sum(leg => Unloaded(leg, leg.End * Units.MilliPerTick));

    /// <summary>
    /// Whether any bot brought scrap of a drone home (fighter programs spec, Decision 20): it loaded some, and unloaded after. Asked of the legs
    /// and not of <see cref="Landed"/>, which at a field with rocks beside its swarm may be all rock.
    /// </summary>
    public bool LandedScrap => !Lost && Bots.Any(legs =>
    {
        var loaded = false;
        foreach (var leg in legs)
        {
            loaded |= leg is { Kind: LegKind.Load, IsScrap: true } && leg.CargoAfter > leg.CargoBefore;
            if (loaded && leg.Kind == LegKind.Unload)
            {
                return true;
            }
        }

        return false;
    });

    public bool Equals(FieldRun? other) =>
        other is not null
        && WorkTicks == other.WorkTicks
        && Item == other.Item
        && Landed == other.Landed
        && Hold == other.Hold
        && Rocks.SequenceEqual(other.Rocks)
        && _readings.SequenceEqual(other._readings)
        && Same(Bots, other.Bots)
        && Bays.SequenceEqual(other.Bays)
        && Report.SequenceEqual(other.Report)
        && Same(_botPaths, other._botPaths)
        && Same(Drones, other.Drones)
        && Same(_dronePaths, other._dronePaths)
        && Lost == other.Lost
        && Outcomes.SequenceEqual(other.Outcomes)
        && _droneDowns.SequenceEqual(other._droneDowns)
        && Shots.SequenceEqual(other.Shots)
        && Swarm == other.Swarm;

    private static bool Same<T>(IReadOnlyList<IReadOnlyList<T>> a, IReadOnlyList<IReadOnlyList<T>> b) =>
        a.Count == b.Count && a.Zip(b).All(pair => pair.First.SequenceEqual(pair.Second));

    public override bool Equals(object? obj) => Equals(obj as FieldRun);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(WorkTicks);
        hash.Add(Item);
        hash.Add(Landed);
        hash.Add(Hold);
        foreach (var rock in Rocks)
        {
            hash.Add(rock);
        }

        foreach (var bay in Bays)
        {
            hash.Add(bay);
        }

        return hash.ToHashCode();
    }

    /// <summary>Where the bot of a bay docks: its own place, so that two bots home at once do not stand in one another.</summary>
    internal static FieldPoint Dock(int bay) => new(0, FieldRules.BotWidth * (bay - 1));

    /// <summary>
    /// What a cut or a load has taken by a moment: the full rate for each tick gone by, and of the tick under way its share so far.
    /// The last tick's take is whatever the others leave of the whole. 0 for a leg of another kind.
    /// </summary>
    private long Taken(int bot, BotLeg leg, long milliTick)
    {
        if (leg.Kind is not (LegKind.Cut or LegKind.Load))
        {
            return 0;
        }

        var into = Math.Clamp(milliTick - leg.Start * Units.MilliPerTick, 0, (leg.End - leg.Start) * Units.MilliPerTick);
        var rate = leg.Kind == LegKind.Cut ? _readings[bot].CutsPerTick : Swarm!.LoadsPerTick;
        var all = leg.CargoAfter - leg.CargoBefore;
        var whole = Math.Min(all, rate * (into / Units.MilliPerTick));
        return whole + Math.Min(rate, all - whole) * (into % Units.MilliPerTick) / Units.MilliPerTick;
    }

    /// <summary>
    /// What an unload has put down by a moment. The kernel lands a load whole on the unload's last tick, so that is the
    /// tick over which it leaves the bot. 0 for a leg of another kind.
    /// </summary>
    private static long Unloaded(BotLeg leg, long milliTick) => leg.Kind != LegKind.Unload
        ? 0
        : leg.CargoBefore * Math.Clamp(milliTick - (leg.End - 1) * Units.MilliPerTick, 0, Units.MilliPerTick) / Units.MilliPerTick;
}
