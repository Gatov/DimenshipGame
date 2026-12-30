using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// One bay of a simulated crew: a copy of the roster bot <paramref name="Bot"/> as it was fitted when the copy was taken,
/// flying <paramref name="Program"/> whole. The build and the program are held here and not looked up again, so a
/// simulation already run stays the trip it showed when its bot is refitted or its program edited afterwards.
/// </summary>
public sealed record CopyCrew(int Bay, BotId Bot, BotBuild Build, FacilityProgram Program);

/// <summary>
/// The trip copies of a crew fly over a field a real trip found (trip simulation spec, Decisions 1 to 3).
/// <para>
/// <b>It is worked out outside the world.</b> The kernel's <see cref="FieldRun.Of(StratumDefinition, FacilityArchetype?, IReadOnlyList{CrewMember}, ContentCatalog, ulong)"/>
/// is a pure function of a site, a craft, a crew and a seed, and it is the very function a real trip's run comes from,
/// so a simulation is that trip's rules and not a second set that could drift from them. No command is sent, no stock
/// moves and nothing is saved: a simulation that went through the engine would need a mission, a pad and room in a
/// hold, and would leave all three changed.
/// </para>
/// <para>
/// <see cref="Mission"/> is the trip as a mission record, home and delivered, so <see cref="MissionReplay"/> and the feed
/// play it with the code that plays a real one. It is in no snapshot.
/// </para>
/// <para>
/// Where the field has a swarm the trip is one of twenty (<see cref="Fights"/>), and is flown on a seed of its own.
/// </para>
/// </summary>
public sealed class SimulatedTrip
{
    /// <summary>
    /// The id every simulated trip has. Real missions are numbered from 1 up, so none has it, and a screen handed this
    /// id can never open a trip of the world's by mistake.
    /// </summary>
    public static readonly MissionId Id = new(-1);

    /// <summary>A trip already flown, for <see cref="Fly"/> and <see cref="SimulatedFights"/> alone: the run is the crew's on that seed.</summary>
    internal SimulatedTrip(PastField field, IReadOnlyList<CopyCrew> crew, FieldRun run, ulong seed, SimulatedFights? fights = null, int swarm = 0)
    {
        Seed = seed;
        Fights = fights;
        Swarm = swarm;
        Field = field;
        Crew = crew;
        Run = run;

        // Lost as a real trip would be, or a replay would show a crew all down over the word DELIVERED.
        var past = field.Trip;
        Mission = new MissionState(
            Id, past.Site, past.Dock, past.Kind, run.Lost ? MissionPhase.Lost : MissionPhase.Delivered,
            DepartedAtTick: 0,
            PhaseEndsAtTick: null,
            Manifest: crew.GroupBy(c => c.Build.Frame).Select(g => new ItemAmount(g.Key, g.Count() * Units.MilliPerUnit)).ToList(),
            Bays: crew.Select(c => c.Bay).ToList(),
            Destination: past.Destination,
            Work: SiteWork.Of(field.Site, run),
            Run: run,
            Crew: crew.Select(c => c.Program).ToList(),
            FieldSeed: seed)
        {
            Bots = crew.Select(c => c.Bot).ToList(),
            Builds = crew.Select(c => c.Build).ToList(),
        };
        Ticks = TripClock.TripLength(field.Site, Mission.Work!);
    }

    /// <summary>The field flown, and the trip it is compared with.</summary>
    public PastField Field { get; }

    /// <summary>What the field flown grew from: the past trip's own seed, but for nineteen of a fight's twenty.</summary>
    public ulong Seed { get; }

    /// <summary>The twenty fights this is one of, or null where nobody was to be fought.</summary>
    public SimulatedFights? Fights { get; }

    /// <summary>Its place among <see cref="Fights"/>, from 0, the swarm the past trip met.</summary>
    public int Swarm { get; }

    /// <summary>The copies that flew, in bay order.</summary>
    public IReadOnlyList<CopyCrew> Crew { get; }

    /// <summary>What the copies did, leg by leg, as the kernel works a real crew's out.</summary>
    public FieldRun Run { get; }

    /// <summary>
    /// The trip as a delivered mission that left at tick 0, so a replay's clock reads the simulation's own time and not a
    /// moment of the vessel's day on which nothing left.
    /// </summary>
    public MissionState Mission { get; }

    /// <summary>Launch to landing, in ticks.</summary>
    public long Ticks { get; }

    /// <summary>
    /// The simulation beside the trip as flown, in one line (<see cref="SimulationWords.Compared"/>), and a fight beside the crew as flown against the same
    /// swarm (<see cref="SimulationWords.OneOf"/>).
    /// </summary>
    public string Compared => Fights is { } fights
        ? SimulationWords.OneOf(
            Swarm, Run.Drones.Count, SimulationWords.Outcome(Run), SimulationWords.Outcome(fights.AsFlown[Swarm]),
            FightTotals.Of(new[] { Run }), FightTotals.Of(new[] { fights.AsFlown[Swarm] }))
        : SimulationWords.Compared(Ticks, Field.FlownTicks, Run.Landed, Field.Flown.Landed);

    /// <summary>
    /// The trip <paramref name="crew"/> flies on <paramref name="field"/>. The crew may come in any order and is flown in
    /// bay order, as the kernel requires. A crew of nobody is refused: it would be a craft that went and came back, and
    /// a report that compared it with the trip as flown would compare nothing. Over a field with a swarm it is the first of
    /// the crew's twenty, so nobody is handed a fight flown once.
    /// </summary>
    public static SimulatedTrip Fly(PastField field, IReadOnlyList<CopyCrew> crew, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(crew);
        ArgumentNullException.ThrowIfNull(catalog);
        if (crew.Count == 0)
        {
            throw new ArgumentException("A simulation flies at least one copy.", nameof(crew));
        }

        if (field.IsFight)
        {
            return SimulatedFights.Fly(field, crew, catalog).Trips[0];
        }

        var inBayOrder = crew.OrderBy(c => c.Bay).ToList();
        var run = FieldRun.Of(field.Site, field.Dock, Members(inBayOrder), catalog, field.Seed);
        return new SimulatedTrip(field, inBayOrder, run, field.Seed);
    }

    /// <summary>
    /// A crew in bay order as the kernel flies one. The one place a copy becomes a crew member, so the trip flown and the
    /// trace of it are handed the same crew and their runs can agree.
    /// </summary>
    internal static IReadOnlyList<CrewMember> Members(IEnumerable<CopyCrew> inBayOrder) =>
        inBayOrder.Select(c => new CrewMember(c.Build, c.Program, c.Bay)).ToList();

    /// <summary>
    /// Why each copy does what it does (<see cref="ReplayReasons"/>), over <paramref name="lanes"/>, which are this
    /// trip's own (<see cref="Lanes"/>) and name the copies. Traced from the copies that flew, so a sentence reads the
    /// program a copy flew and never the one its bot keeps. Null for lanes of another number of bots, which is the one
    /// thing of another trip's lanes this can tell; handed another trip's lanes of the same crew size it would count
    /// its ticks from that trip's start.
    /// </summary>
    public ReplayReasons? Reasons(ReplayLanes lanes, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(lanes);
        ArgumentNullException.ThrowIfNull(catalog);
        return ReplayReasons.Of(lanes, Run, Field.Site, Field.Dock, Members(Crew), catalog, Seed);
    }

    /// <summary>
    /// The crew the field's own trip flew: its bots, their builds and their programs as they left, which is what the
    /// mission kept, and never what those bots are fitted with or keep now.
    /// </summary>
    public static IReadOnlyList<CopyCrew> AsFlown(PastField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var trip = field.Trip;
        var programs = trip.Crew ?? Array.Empty<FacilityProgram>();
        return trip.Bays.Select((bay, i) => new CopyCrew(bay, trip.Bots[i], trip.Builds[i], programs[i])).ToList();
    }

    /// <summary>
    /// The simulation as a lane for each copy under its replay (<see cref="ReplayLanes"/>). What it says about itself is their
    /// report: the comparison, a line about no moment, and then the run's own notes, so a mark's line number counts the comparison.
    /// Every bot is named as a copy. The names are <paramref name="snapshot"/>'s, the vessel as it is now, as a replay's are; a
    /// bot the vessel no longer has is named by its bay, since the simulation it flew in is still on screen. A fight's report ends
    /// with its bill, as a real one's does.
    /// </summary>
    public ReplayLanes Lanes(WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        var names = Crew.ToDictionary(c => c.Bay, c => SimulationWords.Copy(BotNames.Of(snapshot, c.Bot) ?? $"BAY {c.Bay}"));
        return ReplayLanes.Of(Mission, Field.Site, names, new[] { Compared }, FightBill.Of(Mission, catalog)?.Lines(catalog))
            ?? throw new InvalidOperationException("A simulation is a trip that is home and has a run.");
    }
}
