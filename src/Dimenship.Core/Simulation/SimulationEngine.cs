using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The deterministic core, over a catalog and a world state. Holds no wall-clock reference and
/// constructs no random source: all time enters through <see cref="Advance"/>, and anything
/// non-deterministic enters through <see cref="State"/>'s streams or not at all. Pause, speed and
/// offline catch-up belong to the caller, which is what keeps them out of the reproducible path.
/// <para>
/// Orders are the demand, ranked; each room runs its program over its first job and says why when it
/// waits (room programs spec). A facility that takes no command runs its standing order from its own
/// queue. Plans, claims, priorities and room budgets were the rules before (room programs plan,
/// Task 12) and are gone, not dormant.
/// </para>
/// <para>
/// The catalog is the rulebook and the state is this world: the engine reads a machine's run, capacities
/// and throughputs <b>through the archetype at the point of use</b>, so an upgrade moves a number
/// of the instance and no schematic, task or run in flight is touched.
/// </para>
/// </summary>
public sealed partial class SimulationEngine
{
    private readonly Dictionary<ItemId, long> _lastDelta = new();
    private readonly Dictionary<ExecutorId, FacilityInstance> _facilitiesById = new();
    private readonly Dictionary<ExecutorId, TransportInstance> _linesById = new();

    // The stateless collaborators (R2.2). Each is handed the catalog, the state and the ones before
    // it, never the engine, so none of them can read the per-tick scratch below.
    private readonly Resolver _resolve;
    private readonly StorageMath _storage;
    private readonly EngineOrderWorld _orders;
    private readonly Needs _needs;
    private readonly RoomCall _calls;
    private readonly RoomHelp _help;
    private readonly RoomWaits _waits;
    private readonly CoreUse _cores;
    private readonly SnapshotBuilder _snapshots;

    private bool _starvedThisTick;

    /// <summary>
    /// This tick's power decisions for runs already in progress, keyed by task. Scratch for one
    /// tick, cleared before the next, never saved: it is derived entirely from the state at the
    /// start of the production phase.
    /// </summary>
    private readonly Dictionary<TaskId, (bool Granted, long Reserve)> _powerGrants = new();

    /// <summary>Power granted to runs in progress that have not yet stepped this tick.</summary>
    private long _reservedPower;

    /// <summary>
    /// Takes a world as it stands. Every dictionary built here is an index rather than data —
    /// rebuilt from the state on construction, never saved, because an index in a save file is a
    /// second copy of something already there.
    /// </summary>
    public SimulationEngine(ContentCatalog catalog, WorldState state)
    {
        Catalog = catalog;
        State = state;

        foreach (var item in catalog.Items)
        {
            _lastDelta[item.Id] = 0;
        }

        foreach (var facility in state.Vessel.Facilities)
        {
            _facilitiesById[facility.Id] = facility;
        }

        foreach (var line in state.Vessel.Transports)
        {
            _linesById[line.Id] = line;
        }

        _resolve = new Resolver(catalog, state);
        Acceptance = ItemAcceptance.For(
            catalog, state.Vessel.Facilities.Select(f => (f.LocalStorage, Archetype(f).Type, f.Hangar)));
        _storage = new StorageMath(catalog, state, _resolve, Acceptance);
        var bookings = new Bookings(catalog, state, _storage);
        _orders = new EngineOrderWorld(catalog, state, _resolve, _storage, Acceptance, bookings, (item, lacked, room) => _help!.WouldBeMade(item, lacked, room));
        _needs = new Needs(catalog, state, _storage, bookings);
        _calls = new RoomCall(catalog, state, _resolve, _storage, _orders, _needs, bookings);
        _help = new RoomHelp(catalog, state, _resolve, _storage, _orders, _calls);
        _waits = new RoomWaits(state, _resolve, _storage, _orders, _help);
        _cores = new CoreUse(catalog, state, _resolve);
        _snapshots = new SnapshotBuilder(catalog, state, _resolve, _storage, _needs, bookings, _cores);

        Snapshot = BuildSnapshot(DecideCall());
    }

    /// <summary>
    /// Which storages accept which bots, and that a hangar takes nothing else (launch holoscreen
    /// Decision 2), derived from the catalog and the vessel's facilities and never saved. With no
    /// bot in the catalog and no hangar aboard it accepts everything everywhere, which is what keeps
    /// such a vessel byte-identical to one from before bots existed.
    /// </summary>
    public ItemAcceptance Acceptance { get; }

    /// <summary>Starts a campaign from content: seed the scenario, then run the world it made.</summary>
    public static SimulationEngine NewGame(
        ContentCatalog catalog, Scenario scenario, ulong seed = ScenarioSeeder.DefaultSeed) =>
        new(catalog, ScenarioSeeder.Seed(catalog, scenario, seed));

    /// <summary>The rulebook. Immutable, shared by every world open in this process.</summary>
    public ContentCatalog Catalog { get; }

    /// <summary>This world, authoritative. Callers read it; the engine writes it.</summary>
    public WorldState State { get; }

    public WorldSnapshot Snapshot { get; private set; }

    public void Advance(long ticks)
    {
        if (ticks < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ticks), ticks, "Time does not run backwards.");
        }

        if (ticks == 0)
        {
            return;
        }

        for (var i = 0L; i < ticks; i++)
        {
            Tick();
        }

        Snapshot = BuildSnapshot(DecideCall());
    }

    private void Tick()
    {
        State.Clock.Tick++;
        State.Vessel.Energy.DrawLastTick = 0;
        _starvedThisTick = false;

        // Read before anything moves: the computer draws for what is in use as the tick begins, so its draw does not depend on
        // which room this tick starts first.
        var computer = _cores.Read();

        var before = new Dictionary<ItemId, long>(Catalog.Items.Count);
        foreach (var item in Catalog.Items)
        {
            before[item.Id] = _storage.TotalOf(item.Id);
        }

        // Standing draw first and unconditionally: sinks, the computer, then every executor whatever it is
        // doing. Only the production charge that follows can be refused.
        foreach (var sink in _resolve.Sinks())
        {
            State.Vessel.Energy.DrawLastTick += sink.PowerDraw;
        }

        if (computer is not null)
        {
            State.Vessel.Energy.DrawLastTick += computer.PowerDraw;
            State.Vessel.Computer!.PowerDrawLastTick = computer.PowerDraw;
        }

        foreach (var executor in State.Vessel.Facilities)
        {
            if (!executor.Built)
            {
                executor.PowerDrawLastTick = 0;
                continue;
            }

            State.Vessel.Energy.DrawLastTick += Archetype(executor).StandingPowerDraw;
            executor.PowerDrawLastTick = Archetype(executor).StandingPowerDraw;
        }

        foreach (var hauler in State.Vessel.Transports)
        {
            if (!hauler.Built)
            {
                hauler.PowerDrawLastTick = 0;
                hauler.LoadedLastTick = 0;
                hauler.DeliveredLastTick = 0;
                continue;
            }

            State.Vessel.Energy.DrawLastTick += Archetype(hauler).StandingPowerDraw;
            hauler.PowerDrawLastTick = Archetype(hauler).StandingPowerDraw;

            // Reset beside the draw, and for the same reason: all three describe this tick alone,
            // and a line that moved nothing must report nothing rather than last tick's figure.
            hauler.LoadedLastTick = 0;
            hauler.DeliveredLastTick = 0;
        }

        AdvanceScan(computer);

        // Expeditions advance, and land, before transport: a return is an unload, and unloading
        // comes first for the reason a belt unloads before it advances. Cargo landing this tick
        // can be picked up by a line leaving the pad this same tick.
        AdvanceExpeditions();

        // Empty rooms call their batches, by the orders' rank, before any line loads: what a room
        // calls is set aside at once and its line takes the first kit this same tick.
        CallBatches();

        // Transport runs before production, so material delivered this tick is available to the
        // facility that needs it this tick rather than next.
        foreach (var hauler in State.Vessel.Transports)
        {
            if (!hauler.Built)
            {
                continue;
            }

            StepHauler(hauler);
        }

        // A bot's second half may have come off its line just now. It is named before anything else reads the hangar, so no
        // snapshot shows a whole bot nobody is.
        EnrolBots();

        // Facilities Built before commissioning this tick. Newly commissioned ones produce from
        // the next tick — the determinism contract with delivery: unit arrives → Built same tick,
        // work starts after.
        var producers = new List<FacilityInstance>();
        foreach (var executor in State.Vessel.Facilities)
        {
            if (executor.Built)
            {
                producers.Add(executor);
            }
        }

        CommissionFacilities();
        GrantPowerToRunsInProgress(producers);

        foreach (var executor in producers)
        {
            // Counted after the step, from what the step decided, so the window and the snapshot
            // read the same cause and cannot name two for one tick: a room from the wait read
            // after its step, anything else from its status.
            if (IsRoom(executor))
            {
                Read(executor, StepRoom(executor) is { } did ? new RoomSays(did) : _waits.Stood(executor));
                executor.Utilization.Record(UtilizationWindow.CategoryOf(executor.Wait));
                continue;
            }

            StepProducer(executor);
            executor.Utilization.Record(UtilizationWindow.CategoryOf(executor.Status, executor.BlockReason));
        }

        // Every room has worked: what none of them still needs goes home, and an order whose work is
        // all done and home is complete.
        SendHome();
        CompleteOrders();

        if (_starvedThisTick)
        {
            State.Vessel.Energy.StarvedTicks++;
        }

        if (State.Vessel.Energy.DrawLastTick >= State.Vessel.Energy.Capacity)
        {
            State.Vessel.Energy.CapHits++;
            Emit(EventCategory.Power, EventCode.PowerCapReached, "vessel", new Dictionary<string, long>
            {
                ["draw"] = State.Vessel.Energy.DrawLastTick,
                ["capacity"] = State.Vessel.Energy.Capacity,
            });
        }

        foreach (var item in Catalog.Items)
        {
            _lastDelta[item.Id] = _storage.TotalOf(item.Id) - before[item.Id];
        }
    }

    private void Emit(
        EventCategory category,
        EventCode code,
        string subject,
        IReadOnlyDictionary<string, long> data)
    {
        State.Journal.Events.Enqueue(new SimEvent(State.Clock.Tick, category, code, subject, data));
        State.Journal.TotalEmitted++;

        while (State.Journal.Events.Count > JournalLedger.Capacity)
        {
            State.Journal.Events.Dequeue();
        }
    }

    // The engine's own spellings of the collaborators' answers, so a phase reads Throughput(line)
    // and Available(storage, item) as it always did. The rules themselves live in Resolver and
    // StorageMath; nothing here adds to them.

    private FacilityArchetype Archetype(FacilityInstance facility) => _resolve.Archetype(facility);

    private TransportArchetype Archetype(TransportInstance line) => _resolve.Archetype(line);

    private long SwitchOverTicks(FacilityInstance facility) => _resolve.SwitchOverTicks(facility);

    private long Throughput(TransportInstance line) => _resolve.Throughput(line);

    private IEnumerable<TaskInstance> Queued(IExecutorInstance executor) => _resolve.Queued(executor);

    private TaskInstance? CurrentOf(IExecutorInstance executor) => _resolve.CurrentOf(executor);

    /// <inheritdoc cref="StorageMath.Available"/>
    public long Available(StorageId storage, ItemId item) => _storage.Available(storage, item);

    /// <inheritdoc cref="StorageMath.Free"/>
    public long Free(StorageId storage, ItemId item) => _storage.Free(storage, item);

    /// <inheritdoc cref="StorageMath.Room"/>
    public long Room(StorageId storage, ItemId item) => _storage.Room(storage, item);

    /// <inheritdoc cref="StorageMath.FillPermille"/>
    public long FillPermille(StorageId storage) => _storage.FillPermille(storage);

    /// <summary>The world as it stands, with <paramref name="call"/> the next call as decided over it.</summary>
    private WorldSnapshot BuildSnapshot(IReadOnlyList<CallStep> call)
    {
        var rooms = RoomReadings(call);
        return _snapshots.Build(_lastDelta, DeliveryReadings(call), rooms, _help.OfRooms(rooms));
    }

    /// <summary>
    /// Whether the player may plan with a schematic: the world's unlock set, which changes during play
    /// and differs between two players of one build, so it is state and not catalog.
    /// </summary>
    public bool IsUnlocked(SchematicId schematic) => _orders.IsUnlocked(schematic);

    /// <summary>
    /// Free stock in the main storage (<see cref="StorageMath.Free"/>): present, less what a call or a
    /// delivery has set aside and not loaded. What planning counts on and an eject may take.
    /// </summary>
    public long InHold(ItemId item) => _storage.Free(State.Vessel.Hold, item);

    /// <summary>
    /// Takes a finished standing task out of its executor's queue and into the registry's window of
    /// finished tasks. A registry that only ever grew would make a snapshot rebuild grow without bound,
    /// and a save that grows forever. A job or a haul never comes here: a job is forgotten with its
    /// order and a haul as it lands, so neither pushes the other out of the window.
    /// </summary>
    private void Retire(List<TaskId> queue, TaskId task)
    {
        queue.Remove(task);
        State.Tasks.Retire(task);
    }
}
