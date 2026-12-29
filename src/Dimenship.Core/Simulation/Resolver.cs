using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;
using Dimenship.Core.Trips;

namespace Dimenship.Core.Simulation;

/// <summary>
/// What an instance's numbers are under the catalog, and which tasks it holds: archetypes, rates
/// after upgrades and queues. Every one of these reads the archetype or the
/// registry at the point of use rather than copying a number onto an instance, which is what lets
/// an upgrade move a permille without touching a schematic or a run in flight.
/// <para>
/// A type of its own because the engine, <see cref="StorageMath"/>, <see cref="SnapshotBuilder"/>
/// and <see cref="EngineOrderWorld"/> all read these, and the last three must not reach the engine
/// to do it: a collaborator handed the engine can read its per-tick scratch, which is the accident
/// splitting them out exists to rule out. It holds the catalog and the state, and an index of the
/// state's facilities by id rebuilt from it, and nothing else, so it cannot answer from anything a
/// save does not carry.
/// </para>
/// </summary>
internal sealed class Resolver(ContentCatalog catalog, WorldState state)
{
    private readonly Dictionary<ExecutorId, FacilityInstance> _facilitiesById =
        state.Vessel.Facilities.ToDictionary(f => f.Id);

    private readonly Dictionary<MissionId, FieldRun> _runs = new();

    /// <summary>Whether a facility runs a program over orders and needs (<see cref="FacilityArchetype.IsRoom"/>), built or not.</summary>
    public bool IsRoom(FacilityInstance facility) => Archetype(facility).IsRoom();

    /// <summary>A matter reactor the player commands.</summary>
    public bool IsReactor(FacilityInstance facility) => Archetype(facility).IsRoomFor(FacilityType.MatterReactor);

    /// <summary>
    /// What <paramref name="mission"/> does at its site, from the craft's hold on the pad it
    /// launched from (<see cref="SiteWork"/>). The one place a mission's pad is found for it, so the
    /// phase that starts the work, the return's cargo and the snapshot cannot find it three ways.
    /// A site the catalog has lost is no work; a pad it has lost is an uncapped hold. A load reports
    /// either as drift before this is read.
    /// </summary>
    public SiteWork WorkOf(Mission mission) =>
        catalog.Stratum(mission.Target) is { } site ? SiteWork.Of(site, RunOf(mission)) : SiteWork.None;

    /// <summary>
    /// The run of <paramref name="mission"/>'s crew at its rock field (<see cref="FieldRun"/>): each bay's bot, as it
    /// was fitted when it left, flying the program the mission copied at its launch on the field its seed grows. Null at a site that is
    /// no field, or that the catalog has lost. Kept once worked out, keyed by mission, because the snapshot reads it every
    /// tick and nothing it is made of can change once the craft has left: the site and the pad are the catalog's, and the
    /// seed, the programs and the builds the mission's own. <b>It never asks the roster</b>, which says what a bot is now (bot
    /// equipment spec, Decision 7): a past trip read after a refit would otherwise fly again and land something else. The cache is an index rebuilt from state, never saved.
    /// </summary>
    public FieldRun? RunOf(Mission mission)
    {
        if (_runs.TryGetValue(mission.Id, out var known))
        {
            return known;
        }

        if (catalog.Stratum(mission.Target) is not { Field: not null } site)
        {
            return null;
        }

        var crew = mission.Builds.Zip(mission.Crew, mission.Bays)
            .Select(m => new CrewMember(m.First, m.Second, m.Third))
            .ToList();
        var seed = mission.FieldSeed
            ?? throw new InvalidOperationException($"Mission {mission.Id} went to a rock field with no seed to grow it from.");
        var run = FieldRun.Of(site, PadArchetypeOf(mission), crew, catalog, seed);
        _runs[mission.Id] = run;
        return run;
    }

    /// <summary>
    /// What lands from <paramref name="mission"/>'s site: a field's run's cargo, a timed site's yields whole. Nothing
    /// for a site the catalog has lost, and no entry at all for one that brings nothing: an amount of 0 would still be written
    /// into the hold as an item it has held. So it is for a lost trip, and for a fight nobody brought scrap home from. It never
    /// passes <see cref="MostYieldsOf"/>, which the hold keeps room for until the landing.
    /// </summary>
    public IReadOnlyList<ItemAmount> YieldsOf(Mission mission) =>
        catalog.Stratum(mission.Target) is not { } site ? Array.Empty<ItemAmount>()
        : RunOf(mission) is not { } run ? site.Brings.Any() ? site.Yields : Array.Empty<ItemAmount>()
        : run.Lost || run.Landed == 0 && !site.Brings.Any() ? Array.Empty<ItemAmount>()
        : new[] { new ItemAmount(run.Item, run.Landed) };

    /// <summary>
    /// What the pad's hold keeps room for while <paramref name="mission"/> is away: the most its site can land
    /// (<see cref="SiteWork.MostYields"/>), whatever the crew's programs do, which is what the launch checked room for.
    /// Asked of the catalog alone, so the room held back never waits on a run being worked out.
    /// </summary>
    public IReadOnlyList<ItemAmount> MostYieldsOf(Mission mission) =>
        catalog.Stratum(mission.Target) is { } site ? SiteWork.MostYields(site, PadArchetypeOf(mission)) : Array.Empty<ItemAmount>();

    private FacilityArchetype? PadArchetypeOf(Mission mission) =>
        Facility(mission.Dock) is { } pad ? catalog.Facility(pad.Archetype) : null;

    /// <summary>The facility with this id, or null when the vessel has none.</summary>
    public FacilityInstance? Facility(ExecutorId id) => _facilitiesById.GetValueOrDefault(id);

    public FacilityArchetype Archetype(FacilityInstance facility) =>
        catalog.Facility(facility.Archetype)
        ?? throw new KeyNotFoundException($"No facility archetype '{facility.Archetype}'.");

    public TransportArchetype Archetype(TransportInstance line) =>
        catalog.Transport(line.Archetype)
        ?? throw new KeyNotFoundException($"No transport archetype '{line.Archetype}'.");

    public StorageArchetype Archetype(StorageInstance storage) =>
        catalog.Storage(storage.Archetype)
        ?? throw new KeyNotFoundException($"No storage archetype '{storage.Archetype}'.");

    /// <summary>A machine's run, which upgrades will move here and nowhere else, or null for a mission dock.</summary>
    public MachineRun? RunOrNone(FacilityInstance facility) => Archetype(facility).Run;

    /// <summary>
    /// The run of a machine that makes things. Asking for a mission dock's is a fault in the caller: nothing it could be given
    /// would make a dock's job finish.
    /// </summary>
    public MachineRun Run(FacilityInstance facility) =>
        RunOrNone(facility) ?? throw new InvalidOperationException($"{facility.Id} makes nothing, so it has no run.");

    /// <summary>What a job is on the machine that does it: how much a run of it makes, how long one takes and what it draws.</summary>
    public RunShape Shape(FacilityInstance facility, TaskAction job) => Run(facility).Of(JobRecipe.Of(catalog, job));

    public long SwitchOverTicks(FacilityInstance facility) => Archetype(facility).SwitchOverTicks;

    /// <summary>What a line takes on in a tick after upgrades, floored at one: a line that takes nothing on would never finish a haul.</summary>
    public long Throughput(TransportInstance line) =>
        Math.Max(1, Archetype(line).ThroughputPerTick * line.ThroughputPermille / 1000);

    /// <summary>
    /// How much a line can hold: one tick of intake per slot, and one slot per tick of length.
    /// Derived rather than authored, so a capacity can never drift from the throughput and the
    /// distance it is made of.
    /// </summary>
    public long Capacity(TransportInstance line) => Throughput(line) * line.LengthTicks;

    /// <summary>
    /// The tasks queued on a facility or line, in queue order. Instances hold ids and the registry
    /// holds bodies, because a task is referenced from an executor queue, a plan and the journal,
    /// and only one of those can own it.
    /// </summary>
    public IEnumerable<TaskInstance> Queued(IExecutorInstance executor)
    {
        foreach (var id in executor.Queue)
        {
            if (state.Tasks.Task(id) is { } task)
            {
                yield return task;
            }
        }
    }

    /// <summary>The task a facility or line has in hand: a facility's run, a line's transfer.</summary>
    public TaskInstance? CurrentOf(IExecutorInstance executor) =>
        executor.Current is { } id ? state.Tasks.Task(id) : null;

    /// <summary>The vessel's power sinks, in the vessel's order, resolved against the catalog.</summary>
    public IEnumerable<PowerSinkDefinition> Sinks()
    {
        foreach (var id in state.Vessel.Sinks)
        {
            if (catalog.Sink(id) is { } sink)
            {
                yield return sink;
            }
        }
    }
}
