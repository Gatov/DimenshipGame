using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.State;
using Dimenship.Core.Trips;

namespace Dimenship.Core.Simulation;

/// <summary>
/// A vessel-wide roll-up for one item: how much of it every storage aboard holds together. Storage locations are visible
/// separately on <see cref="WorldSnapshot.Storages"/>; this is the answer to "how much alloy does this vessel have".
/// </summary>
public sealed record ResourceStock(ItemId Id, long Amount);

/// <summary>
/// One item's position in one storage. <paramref name="Amount"/> is what is physically present;
/// <paramref name="Held"/> is the part of it that is not free: what a
/// room's call or an order's delivery has set aside and its line has not loaded yet (room programs
/// spec, Decision 4; <see cref="StorageMath.SetAside"/>), and in the main storage what the tasks have booked besides
/// (<see cref="WorldSnapshot.Booked"/>).
/// </summary>
public sealed record ItemStock(ItemId Id, long Amount, long Capacity, long Held)
{
    /// <summary>
    /// How much a new task could be given now. Every reader asks this: an order plans from free stock, and a reading that left
    /// the set-aside part in would offer the player material another task gets. An eject alone may take booked stock, which is
    /// then lacked.
    /// </summary>
    public long Free => Amount - Held;
}

/// <summary>
/// One storage location's contents. Items are listed in world item order, including items the
/// storage happens to hold none of, so a panel can render a stable set of rows.
/// <para>
/// <paramref name="FillPermille"/> is how full the storage is as a fraction of its one shared
/// volume, <c>1000</c> being full. It is carried rather than left to each surface because it is
/// the same number the engine enforces room against, and a storage node and an inspector panel
/// disagreeing about how full a storage is would be exactly the kind of small lie this UI cannot
/// afford.
/// </para>
/// <para>
/// It replaced a pair of sums over <paramref name="Items"/>. Those could not answer the question:
/// adding the amounts of unlike items totals nothing real, and adding the capacities counts room
/// for items that will never arrive — which is what made a facility buffer holding 29% of its
/// input read as 1% full on the base graph.
/// </para>
/// </summary>
public sealed record StorageState(
    StorageId Id,
    string Label,
    long FillPermille,
    IReadOnlyList<ItemStock> Items);

/// <summary>
/// The vessel's power position for one tick.
/// <para>
/// <paramref name="CapHits"/> and <paramref name="StarvedTicks"/> are deliberately separate and
/// neither implies the other. <paramref name="CapHits"/> counts ticks where the draw the engine
/// actually granted reached capacity — the vessel ran flat out and got away with it.
/// <paramref name="StarvedTicks"/> counts ticks where at least one executor was refused the
/// production energy it asked for. A refused charge is never granted, so its draw never lands in
/// <paramref name="Draw"/>: starvation leaves capacity looking unreached and
/// <paramref name="Reserve"/> looking healthy. Reading either one alone will mislead.
/// </para>
/// </summary>
public sealed record EnergyState(
    long Capacity, long Draw, long Reserve, int CapHits, int StarvedTicks);

/// <summary>
/// A facility's utilization window, summed over its buckets: ticks under each cause, and the
/// ticks measured, which they sum to exactly. Ticks rather than percentages — a ratio is taken at
/// the point of use, in permille, against <paramref name="Measured"/> and never against the window's
/// nominal width, which a young ring has not filled.
/// </summary>
public sealed record UtilizationReading(
    long Measured,
    long Working,
    long Idle,
    long WaitingForDelivery,
    long MissingMaterial,
    long StorageFull,
    long Throttled,
    long SwitchingOver,
    long Held);

/// <summary>
/// One bucket of a facility's window: the share of it the facility worked and the share it spent changing over, each in permille of
/// the ticks the bucket holds. Each is rounded down by itself, so the two never pass 1000 and a view may draw one on the other.
/// What is left of the 1000 is every other stop, and is not told apart here: the player chose the changeover, and it ends by itself,
/// while a wait has a cause, which the inspector's shares name.
/// <para>
/// The two are one value and not two lists, which could come to be of different lengths or moved on by different steps.
/// </para>
/// </summary>
public readonly record struct WorkBar(int Worked, int ChangingOver);

/// <summary>
/// A facility's window a bucket at a time (<see cref="UtilizationWindow.Bars"/>): oldest first, one entry for each bucket that holds
/// ticks.
/// <para>
/// A type of its own for the sake of its equality, which is by the bars and not by the list that holds them: two snapshots
/// of one world must be equal, and a record that held a bare list would make every facility differ from itself.
/// </para>
/// </summary>
public sealed record WorkHistory(IReadOnlyList<WorkBar> Bars)
{
    /// <summary>Of a facility that has recorded nothing.</summary>
    public static readonly WorkHistory None = new(Array.Empty<WorkBar>());

    public bool Equals(WorkHistory? other) => other is not null && Bars.SequenceEqual(other.Bars);

    public override int GetHashCode() => Bars.Count;
}

/// <summary>
/// What one executor is and what it is doing this tick. <paramref name="Archetype"/> is the instance's own,
/// so a view asks the catalog what stands here (its purpose, the unit that builds it) without going through
/// a scenario. Two views once did, through the default vessel's, and would have quoted the wrong build for
/// any scenario with other facilities (issue #102). The id and never the archetype: the catalog is the
/// rulebook, and a snapshot carrying a copy of it would be a second one.
/// <para>
/// <paramref name="RunTicksRemaining"/> is derived from the
/// work left on the run in progress, so it counts down honestly through a postponement rather
/// than pretending progress was made. <paramref name="RunTicksTotal"/> is what the whole run
/// costs; remaining ticks alone cannot express progress.
/// </para>
/// <para>
/// <paramref name="RunOutput"/> is what the run in progress will deposit, including a finished run
/// held for want of room, and null when no run is in progress (K5a). It is the one place an item
/// is aboard that no storage and no belt shows: its inputs are consumed and its output not yet
/// made.
/// </para>
/// <para>
/// <paramref name="SwitchingTo"/> is the setup a changeover in progress is loading, and null when
/// none is (U3). <paramref name="Configured"/> does not change until the changeover completes, so
/// without it a card could say what the facility is leaving but not what it is going to.
/// <paramref name="SwitchOverTicksTotal"/> is what a whole changeover costs this facility, read from
/// its archetype, so a countdown has something to count down from.
/// </para>
/// </summary>
public sealed record ExecutorState(
    ExecutorId Id,
    FacilityArchetypeId Archetype,
    string Label,
    FacilityType Type,
    StorageId LocalStorage,
    bool Built,
    ExecutorStatus Status,
    SchematicId? Configured,
    TaskId? CurrentTask,
    long PowerDraw,
    long RunTicksRemaining,
    long RunTicksTotal,
    long SwitchOverTicksRemaining,
    PostponeReason? BlockReason,
    UtilizationReading Utilization,
    ItemAmount? RunOutput,
    SchematicId? SwitchingTo,
    long SwitchOverTicksTotal)
{
    /// <summary>
    /// The storage a mission dock's craft are crewed from, and null for every other facility. A
    /// property beside the positional list rather than a member of it, so it is the dock's alone:
    /// a view reads it to find the hangar a pad draws its bots from and never to ask whether a
    /// facility is a dock.
    /// </summary>
    public StorageId? Hangar { get; init; }

    /// <summary>
    /// The machine's run as it is now, null for a mission dock, which makes nothing. A screen reads it here and never off the
    /// archetype, so what an upgrade does to it reaches every one of them.
    /// </summary>
    public MachineRun? Run { get; init; }

    /// <summary>
    /// The hull around this slot: ready, bare, or being prepared, with what preparing it costs. A
    /// property beside the positional list, as <see cref="Hangar"/> is, and defaulting to a ready
    /// space with nothing to pay, which is every slot of a vessel nobody called unfinished.
    /// </summary>
    public SpaceReading Space { get; init; } = SpaceReading.ReadySpace;

    /// <summary>
    /// The program this facility is on (reactor program spec, Decision 8), a pad's included, and null for one
    /// no program may touch. Beside <see cref="Room"/> and not only in it, because a pad has a program and
    /// is no room.
    /// </summary>
    public ProgramId? Program { get; init; }

    /// <summary>
    /// What a room is running and why it is waiting (room programs spec, Decisions 2, 6 and 10), and
    /// null for anything that is not a room: the extractor runs no program and a pad takes no order.
    /// A property beside the positional list, as <see cref="Space"/> is.
    /// </summary>
    public RoomState? Room { get; init; }

    /// <summary>
    /// What this facility uses of the vessel's computer, nothing for an unbuilt one, and null on a vessel with no computer: a
    /// row that read 0 there would speak of a limit the vessel does not have.
    /// </summary>
    public CoreShare? Cores { get; init; }

    /// <summary>
    /// How much of each ten seconds of the window this facility worked and spent changing over, oldest first: the bars of its chart.
    /// <see cref="Utilization"/> is the same window summed, which says how much and not when. Here and not in a view's own
    /// memory, because a view's starts empty after every load and sees one tick in thirty at speed, and would be a second
    /// count that the inspector's shares could contradict.
    /// </summary>
    public WorkHistory History { get; init; } = WorkHistory.None;
}

/// <summary>
/// Why a room is not working, read off the room and never worked out by a view (room programs spec,
/// Decisions 2, 5 and 6): everything the kernel does to a room must be readable, and a room standing
/// still always names one of these. Saved by name, so appended to and never inserted into.
/// </summary>
public enum RoomWait
{
    /// <summary>Working: a run in progress.</summary>
    None,

    /// <summary>No unfinished order lists a job for this room.</summary>
    NoOrders,

    /// <summary>Every order listing a job for this room is held.</summary>
    OrdersHeld,

    /// <summary>Its batch is called and the next kit is still on its line.</summary>
    WaitingForDelivery,

    /// <summary>Re-tooling for its first job's recipe, which the call started.</summary>
    ChangingOver,

    /// <summary>Storage cannot supply the first run of its first job; <see cref="RoomState.Missing"/> names the input.</summary>
    MissingMaterial,

    /// <summary>
    /// Goods in the room with no room at their home: they cannot go home now, and so stand in the way
    /// of the output or of a kit that is free in storage.
    /// </summary>
    StorageFull,

    /// <summary>A run in progress the vessel could not power this tick.</summary>
    NoPower,

    /// <summary>
    /// A kit is ready in storage but finished goods still in the room are on their way out, and it
    /// will fit once they are home. Appended last, because the save names a wait by its declared name
    /// and the utilization reads it as waiting for delivery; without it a room making room in the
    /// ordinary way read <see cref="StorageFull"/>, a fault the player would look for and not find.
    /// </summary>
    GoodsLeaving,

    /// <summary>
    /// A reactor with nothing to make: no order needs anything its program makes, and none of its stock
    /// orders is waiting (reactor program spec, Decision 6). Never <see cref="NoOrders"/>, because a reactor
    /// does not work for orders and a player told it had none would look for a way to give it one.
    /// </summary>
    NothingNeeded,

    /// <summary>
    /// A room whose program came to a recipe the campaign has not unlocked (<see cref="RoomState.Recipe"/>).
    /// The lines after it are not tried, so it stands until the recipe is opened or its program changed.
    /// </summary>
    RecipeLocked,

    /// <summary>
    /// A room whose program chose a job and reached no load line that loads for it (facility programs spec,
    /// Decision 10). Said apart from missing material, because no stock landing would ever end it.
    /// </summary>
    NoLoadRule,

    /// <summary>
    /// A room told to load what its job needs, for a product made from several things: a load line has to name one
    /// (Decision 4). The kernel picks none, or the source would be chosen by something the player cannot read.
    /// </summary>
    SourceNotNamed,

    /// <summary>
    /// Orders have work for this room and its program has no line that takes any, so it would stand beside that work
    /// for ever. Said apart from <see cref="NoOrders"/>, which told the player there was nothing for it to do.
    /// </summary>
    NoOrderedWorkRule,

    /// <summary>
    /// Its batch is ready to start, and the vessel's computer has not the micro-cores for it, or another room is before it in
    /// the line (<see cref="RoomState.ForCores"/>). It ends by itself, as others finish.
    /// </summary>
    NoCores,
}

/// <summary>
/// A room as the shell reads it (room programs spec, Decisions 2, 4, 6 and 10): its program,
/// why it waits, what it is short of and whether anything is making that, and the job it is on.
/// <paramref name="Job"/> is the batch's job while it has one, else the queued work its program has come to;
/// <paramref name="Missing"/> is null unless <paramref name="Wait"/> is
/// <see cref="RoomWait.MissingMaterial"/>.
/// </summary>
public sealed record RoomState(
    ProgramId Program,
    RoomWait Wait,
    ItemAmount? Missing,
    bool SomebodyIsMakingIt,
    TaskId? Job)
{
    /// <summary>
    /// Scrap a cancel left in the room, in milli-units, waiting to be put down before the room does
    /// anything else (Decision 9). A property beside the positional list, defaulting to none: without
    /// it a room clearing Scrap read only as goods leaving or storage full, and the player could not
    /// tell that the cancel they pressed was why.
    /// </summary>
    public long PendingScrap { get; init; }

    /// <summary>
    /// The lots the room's batch has called for <see cref="Job"/>, and 0 with no batch. Beside the
    /// positional list like <see cref="PendingScrap"/>. Without it a batch whose call had landed, in a
    /// room still changing over, could not be told from a job not yet called for, and a construction
    /// order read QUEUED again after PRODUCING (fix round 2, item 2).
    /// </summary>
    public int Lots { get; init; }

    /// <summary>
    /// The recipe of <see cref="Job"/>, or with none, the one a reactor's program has come to and cannot
    /// call now. A reactor's job for a need is no order's and is in no list a view has, so without it the
    /// screen could say a reactor works and not what it makes.
    /// </summary>
    public SchematicId? Recipe { get; init; }

    /// <summary>
    /// While a reactor waits for material because its program found none of the sources it looked for, each of
    /// them in the order it looked, <see cref="Missing"/>'s first: any one would do. Empty otherwise.
    /// </summary>
    public IReadOnlyList<ItemId> AnyOf { get; init; } = Array.Empty<ItemId>();

    /// <summary>What the room's job makes: its batch's, or the job its program has come to; null with neither.</summary>
    public ItemId? Product { get; init; }

    /// <summary>The lots of its batch finished, of <see cref="Lots"/>.</summary>
    public int Made { get; init; }

    /// <summary>The tasks its program has made and not begun, no order's (<see cref="ProgramTask"/>), in the order its lines made them.</summary>
    public IReadOnlyList<ProgramTask> Standing { get; init; } = Array.Empty<ProgramTask>();

    /// <summary>
    /// The help it can expect for what it lacks, and null unless <see cref="Wait"/> is
    /// <see cref="RoomWait.MissingMaterial"/> (<see cref="RoomHelp.OfRooms"/>).
    /// </summary>
    public HelpReading? Help { get; init; }

    /// <summary>What it waits for on the computer, and null unless <see cref="Wait"/> is <see cref="RoomWait.NoCores"/>.</summary>
    public CoreWait? ForCores { get; init; }
}

/// <summary>
/// One job of an order as the shell reads it: what its room is set up for to do it, its room, its lots and the lots made.
/// <paramref name="Work"/> is the job itself, which a reader of what it takes or makes needs (<see cref="JobRecipe.Of"/>):
/// <paramref name="Schematic"/> alone does not say, since two bots of one frame share a setup.
/// </summary>
public sealed record JobState(TaskId Id, SchematicId Schematic, ExecutorId Room, int Lots, int Made, TaskAction Work);

/// <summary>
/// One order as the shell reads it (room programs spec, Decisions 1, 2 and 7). <paramref name="Place"/>
/// is its place in the rank, 0 the top, and -1 once it is finished; <paramref name="Delivered"/> is what
/// has arrived where it was sent, for an order whose goods leave storage. A job the registry has
/// forgotten is left out of <paramref name="Jobs"/>, which only a finished order can have.
/// </summary>
public sealed record OrderReading(
    OrderId Id,
    ItemAmount Goal,
    StorageId? Destination,
    ExecutorId? AssemblyTarget,
    int Place,
    OrderState State,
    bool Held,
    long Delivered,
    IReadOnlyList<JobState> Jobs)
{
    /// <summary>
    /// For an order sending goods to a slot whose jobs are all made and whose goal has not all arrived:
    /// whether its goods are moving, a delivery of it unfinished or free stock in the hold for it by the
    /// call's own order (<c>SimulationEngine.DeliveryReadings</c>). False for every other order. Beside the
    /// positional list like <see cref="RoomState.PendingScrap"/>. Without it the order list read
    /// DELIVERING, and the slot IN TRANSIT, for ever when nothing was moving and nothing was coming
    /// (final fix wave, item 1).
    /// </summary>
    public bool Delivering { get; init; }

    /// <summary>
    /// For the same order when it is not <see cref="Delivering"/>: the help it can expect, only ever
    /// <see cref="HelpKind.Nobody"/>, <see cref="HelpKind.OnTheWay"/> or <see cref="HelpKind.BeingMade"/>
    /// (<see cref="RoomHelp.OfOrder"/>). Null for every other order.
    /// </summary>
    public HelpReading? Help { get; init; }

    /// <summary>
    /// The bot of an unfinished refit that has left the hangar for it, or null, as for every other order
    /// (<see cref="WorldState.BotAwayFor"/>). While it is set a hold and a cancel are refused, so a view that offered either
    /// would offer a press that does nothing.
    /// </summary>
    public BotId? BotAway { get; init; }
}

/// <summary>
/// One slot's space as the shell sees it, every amount in milli-units of the preparation material
/// (<see cref="WorldSnapshot.PreparationMaterial"/>).
/// <para>
/// For a <see cref="SpaceState.Bare"/> slot <paramref name="Price"/> is the price it would take if
/// started now, the next on the vessel's list, so the inspector quotes what PREPARE will fix and not
/// a number that changes after the press; it moves when another space is started first. For a space
/// being prepared it is the price fixed at its start. <paramref name="Owed"/> is what is still to be
/// sent (<see cref="SimulationEngine.Owed"/>), which is the quantity the order for the remainder asks
/// for; it is zero unless the space is being prepared.
/// </para>
/// </summary>
public sealed record SpaceReading(SpaceState State, long Price, long Fitted, long Owed)
{
    /// <summary>A ready space with nothing to pay: every slot of a whole vessel.</summary>
    public static readonly SpaceReading ReadySpace = new(SpaceState.Ready, 0, 0, 0);
}

/// <summary>One item on one line's belt, summed over every slot carrying it.</summary>
public sealed record BeltCargo(ItemId Id, long Amount);

/// <summary>
/// One occupied slot of a line's belt: where it is, what it carries, how much. <paramref
/// name="Position"/> counts ticks from the destination end, so <c>0</c> is the head that unloads
/// next tick and <c>LengthTicks - 1</c> is the slot loaded this tick.
/// <para>
/// Beside <see cref="BeltCargo"/>, not instead of it. The summed reading answers what a line is
/// carrying; this one answers where along it each parcel is, which is what a view drawing cargo
/// moving down the line needs and the summed one has already thrown away. Sparse and ordered by
/// position, as the save writes a belt, so an idle line costs nothing and two snapshots of one
/// world list their parcels identically.
/// </para>
/// </summary>
public sealed record BeltParcel(long Position, ItemId Id, long Amount);

/// <summary>
/// What one transport line is doing this tick.
/// <para>
/// Three readings, not one, because a belt makes them differ. <paramref name="LoadedLastTick"/>
/// against <paramref name="ThroughputPerTick"/> is how hard the line is working — intake is what
/// working means for a conveyor. <paramref name="DeliveredLastTick"/> is what actually landed,
/// which is what a line draining after its source ran dry still has to show.
/// <paramref name="CargoFillPermille"/> against <paramref name="Capacity"/> is how much is in
/// flight, and it is the reading that stays put when the line freezes.
/// </para>
/// </summary>
public sealed record TransportExecutorState(
    ExecutorId Id,
    string Label,
    StorageId From,
    StorageId To,
    bool Built,
    ExecutorStatus Status,
    TaskId? CurrentTask,
    IReadOnlyList<BeltCargo> Cargo,
    long ThroughputPerTick,
    long LengthTicks,
    long Capacity,
    long CargoFillPermille,
    long LoadedLastTick,
    long DeliveredLastTick,
    long PowerDraw,
    PostponeReason? BlockReason,
    IReadOnlyList<BeltParcel> Parcels);

/// <summary>Something that draws power and does nothing else.</summary>
public sealed record PowerSinkState(string Id, string Label, long PowerDraw);

/// <summary>
/// An immutable projection of one queued task — produce or transfer. Progress fields are a flat
/// union for the same reason the live <c>TaskInstance</c> is: one shape the shell and a save can
/// both read without a nested optional. When it was made, started and finished is the task's own (<see cref="TaskInstance"/>), and no
/// screen asks. A task's priority, whether it was held, and which task or plan its last
/// postponement waited behind (K8) were read here until the old plans went (room programs plan,
/// Task 12): an order is ranked and held, not its tasks, and a room's wait names its own cause.
/// </summary>
public sealed record TaskInstanceState(
    TaskId Id,
    ExecutorId Executor,
    TaskAction Action,
    TaskState State,
    PostponeReason? LastReason,
    int LotsDone,
    long MovedQuantity,
    long LoadedQuantity)
{
    /// <summary>
    /// Why the kernel made this haul (room programs spec, Decision 4), or <see cref="HaulPurpose.None"/>
    /// for a job or a standing order the scenario seeded. A property beside the positional list, so a
    /// view can tell a room's call or return, which the kernel makes and forgets by itself, from work the
    /// player is waiting on, such as an unload they pressed.
    /// </summary>
    public HaulPurpose Purpose { get; init; }

    /// <summary>
    /// The order a room's call or return, or a delivery, serves, or null. A property beside the positional
    /// list, as <see cref="Purpose"/> is, so a projection can tell this order's call into a room from
    /// another order's cut short and still on its way there (fix round 1, item 5).
    /// </summary>
    public OrderId? ForOrder { get; init; }
}

/// <summary>
/// One item's material tied up in unfinished work: inputs a run has consumed and not yet turned
/// into output (<paramref name="InRuns"/>, including a finished run held for want of room), and
/// cargo travelling on a belt (<paramref name="OnBelts"/>).
/// <para>
/// Projected, never stored. Both halves are already in the state — a run's inputs are its
/// schematic's, and a belt holds its own cargo — so a counter beside them would be a second answer
/// that could drift from the first. Neither half is counted in <see cref="ResourceStock"/>, which
/// sums storages: this is the material a vessel owns and cannot currently put a hand on.
/// </para>
/// </summary>
public sealed record ItemInProcess(ItemId Id, long InRuns, long OnBelts);

/// <summary>
/// Immutable view of the world. Replaced wholesale on every change, never mutated, so the
/// shell can use reference equality as an exact change test.
/// <para>
/// <paramref name="StoryLocks"/> and <paramref name="StoryFlags"/> are the world's, carried so the
/// launch holoscreen can ask <see cref="StoryLock.ClosedBy"/> exactly what the launch asks: a screen
/// that worked a lock out a second way would one day show a site open that the kernel refuses.
/// The flags are listed in ordinal order, the order the world keeps and the save writes.
/// </para>
/// </summary>
public sealed record WorldSnapshot(
    long Tick,
    IReadOnlyList<ResourceStock> Resources,
    IReadOnlyList<StorageState> Storages,
    EnergyState Energy,
    IReadOnlyList<ExecutorState> Executors,
    IReadOnlyList<TransportExecutorState> Transports,
    IReadOnlyList<PowerSinkState> Sinks,
    IReadOnlyList<TaskInstanceState> Tasks,
    IReadOnlyList<SimEvent> RecentEvents,
    long TotalEventsEmitted,
    IReadOnlyList<ItemInProcess> InProcess,
    IReadOnlyList<AlertState> Alerts,
    IReadOnlyList<MissionState> Missions,
    bool StoryLocks,
    IReadOnlyList<string> StoryFlags)
{
    /// <summary>
    /// The item a bare slot is prepared with, or null on a vessel with no bare hull. Carried so the
    /// inspector names the material and counts it in storage from the snapshot alone, as it reads
    /// everything else, rather than from a scenario a save may have moved past.
    /// </summary>
    public ItemId? PreparationMaterial { get; init; }

    /// <summary>
    /// The vessel's computer, what is in use of it and what that draws
    /// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 3), or null on a vessel that has none.
    /// </summary>
    public ComputerReading? Computer { get; init; }

    /// <summary>
    /// The last location a scan found and what it is still worth (<see cref="SiteLocation"/>), or null before the first. Carried so that a
    /// screen asks <see cref="SiteLocation.Refusal"/> exactly what the launch asks. It stays when it is used or obsolete, so a screen can say which.
    /// </summary>
    public LocationReading? Location { get; init; }

    /// <summary>
    /// The sites a scan can find as the vessel is (<see cref="SiteLocation.Findable"/>), in file order. A site that has to be found and is not here is one no screen
    /// names: the kernel refuses a launch there as it does one the story keeps back.
    /// </summary>
    public IReadOnlyList<StratumId> SitesToFind { get; init; } = Array.Empty<StratumId>();

    /// <summary>
    /// Every order the book keeps, in placing order: the unfinished ones and the latest finished
    /// (room programs spec, Decisions 1 and 2). A property beside the positional list, defaulting to
    /// none, as <see cref="PreparationMaterial"/> is.
    /// </summary>
    public IReadOnlyList<OrderReading> Orders { get; init; } = Array.Empty<OrderReading>();

    /// <summary>
    /// What a program of the player's may say of all that has to be found (<see cref="State.WorldState.MayUse"/>), in the catalog's order: what the vessel has found, and
    /// everything where the scenario has no story locks. A screen offers what is here and what needs no finding.
    /// </summary>
    public IReadOnlyList<FindId> Finds { get; init; } = Array.Empty<FindId>();

    /// <summary>
    /// Every program there is that the player may use, the shipped ones in file order and then the player's in the order written. One for work the story keeps back is
    /// left out, and one that says what the vessel has not found (<see cref="Finds"/>). Carried
    /// because the player's are state: a screen that asked the catalog would show a facility on one of them
    /// running nothing.
    /// </summary>
    public IReadOnlyList<FacilityProgram> Programs { get; init; } = Array.Empty<FacilityProgram>();

    /// <summary>
    /// The program a new bot of each purpose starts on (bot equipment spec, Decision 4): the one the player set, or the
    /// purpose's first shipped one, in the catalog's order. Only purposes some program is for are listed, so evidence is not.
    /// </summary>
    public IReadOnlyDictionary<PurposeId, ProgramId> NewBotPrograms { get; init; } = new Dictionary<PurposeId, ProgramId>();

    /// <summary>Every bot the vessel has, home and away, in the order they were enrolled, which is the order a screen lists them in.</summary>
    public IReadOnlyList<BotState> Bots { get; init; } = Array.Empty<BotState>();

    /// <summary>
    /// The recipes the campaign has opened, in the catalog's order. Carried because which those are is state, and a
    /// screen offering a program's products has to leave out the ones no facility can make yet.
    /// </summary>
    public IReadOnlyList<SchematicId> UnlockedRecipes { get; init; } = Array.Empty<SchematicId>();

    /// <summary>The order a job belongs to, or null for a job a facility's own program chose, which is in no order.</summary>
    public OrderReading? Owning(TaskId job) => Orders.FirstOrDefault(o => o.Jobs.Any(j => j.Id == job));

    /// <summary>
    /// The facility with this id, or null. Null and never a throw, here and in those below, because an id
    /// outlives what it names: a selection, an event or a saved view can name something this snapshot does not
    /// carry, and each reader once wrote its own search and its own answer to that. A reader for which a missing
    /// one is a bug says so beside the call.
    /// <para>
    /// A walk of the list and not an index: a vessel has tens of these, and an index held on a record would be
    /// copied, stale, by every <c>with</c>.
    /// </para>
    /// </summary>
    public ExecutorState? Executor(ExecutorId id) => Executors.FirstOrDefault(e => e.Id == id);

    /// <summary>The storage with this id, a facility's buffer included, or null.</summary>
    public StorageState? Storage(StorageId id) => Storages.FirstOrDefault(s => s.Id == id);

    /// <summary>The transport line with this id, or null. A line's id is an <see cref="ExecutorId"/> too, and <see cref="Executor"/> never answers for one.</summary>
    public TransportExecutorState? Transport(ExecutorId id) => Transports.FirstOrDefault(t => t.Id == id);

    /// <summary>The order with this id, or null for one the book has let go of.</summary>
    public OrderReading? Order(OrderId id) => Orders.FirstOrDefault(o => o.Id == id);

    /// <summary>The bot with this id, or null for one a trip lost, whose name <see cref="Presentation.BotNames"/> still has.</summary>
    public BotState? Bot(BotId id) => Bots.FirstOrDefault(b => b.Id == id);

    /// <summary>The trip with this id, away or over, or null.</summary>
    public MissionState? Mission(MissionId id) => Missions.FirstOrDefault(m => m.Id == id);

    /// <summary>A facility's label, or its id for one the snapshot does not carry, which only a hand-built one lacks.</summary>
    public string LabelOf(ExecutorId facility) => Executor(facility)?.Label ?? facility.Value;

    /// <summary>The program with this id, or null.</summary>
    public FacilityProgram? Program(ProgramId id) => Programs.FirstOrDefault(p => p.Id == id);

    /// <summary>
    /// The vessel's main storage, where every room calls from and sends home to (room programs spec,
    /// Decision 4). Carried so a reading of where goods are going (on their way home, storage full)
    /// names the storage the kernel means and not one a view guessed; null only on a snapshot built
    /// by hand.
    /// </summary>
    public StorageId? Hold { get; init; }

    /// <summary>
    /// The item a cancelled factory run becomes (<see cref="ContentCatalog.Scrap"/>), or null on content
    /// that marks none. Carried so a room's waiting Scrap (<see cref="RoomState.PendingScrap"/>), which is
    /// an amount and no item, can be listed among the places an item is.
    /// </summary>
    public ItemId? Scrap { get; init; }

    /// <summary>
    /// What tasks together lack, and what of it is already coming (tasks book their material spec, Decision 3): the
    /// kernel's own sum, so a screen that says why a facility is working cannot add it up another way. An item nothing lacks
    /// and nothing brings is left out.
    /// </summary>
    public IReadOnlyList<NeedReading> Needs { get; init; } = Array.Empty<NeedReading>();

    /// <summary>
    /// What each task was handed of storage's stock, in the order they get it (tasks book their material spec, Decision 2).
    /// A task that was handed nothing is left out.
    /// </summary>
    public IReadOnlyList<BookedReading> Booked { get; init; } = Array.Empty<BookedReading>();

    /// <summary>
    /// What each task asked for and was not handed, in the same order, an entry an input in its recipe's order. Beside
    /// <see cref="Booked"/> because it cannot be worked out from it: how many runs a task still asks for is the kernel's to say.
    /// </summary>
    public IReadOnlyList<LackedReading> Lacked { get; init; } = Array.Empty<LackedReading>();
}

/// <summary>What one task was handed of one item. <paramref name="Order"/> is null for a task a facility's program made.</summary>
public sealed record BookedReading(ItemId Item, long Amount, ExecutorId Room, SchematicId Recipe, OrderId? Order);

/// <summary>What one task lacks of one item. <paramref name="Order"/> is null for a task a facility's program made.</summary>
public sealed record LackedReading(ItemId Item, long Amount, ExecutorId Room, SchematicId Recipe, OrderId? Order);

/// <summary>
/// One item's need: <paramref name="Needed"/> is what tasks ask for and storage could not give them, <paramref name="Coming"/>
/// what is being made of it, will be by a task a program made, or is on its way to storage, <paramref name="Orders"/> how many
/// orders lack some, held ones left out, and <paramref name="Facilities"/> how many facilities do for a task their own program
/// made. A program's <c>need</c> is the first less the second, except that the facility's own tasks do not count as coming.
/// </summary>
public sealed record NeedReading(ItemId Item, long Needed, long Coming, int Orders, int Facilities);

/// <summary>
/// An expedition as the shell sees it, in ledger order. Delivered missions stay listed rather
/// than dropping off when they land: the demo's director ticks "the bot came home" by reading a
/// <see cref="MissionPhase.Delivered"/> entry, and a list of only those away could not tell a
/// mission that returned from one never sent. <paramref name="Manifest"/> is what went out; the
/// site's yields are the catalog's, read through <paramref name="Site"/>, not copied here.
/// <para>
/// <paramref name="PhaseEndsAtTick"/> is the tick the current timed phase ends, from
/// <see cref="MissionPhase.Preparing"/> through <see cref="MissionPhase.Inbound"/>, and null in
/// every other phase. Null rather than the stored tick, because an unloading craft ends on room and
/// a finished one has nothing left to end; a countdown read off a stale tick would show a craft
/// waiting for room as overdue, or a delivered one as about to arrive.
/// </para>
/// <para>
/// <paramref name="Work"/> is what the trip does at its site (<see cref="SiteWork"/>): the work's
/// length and what lands. <paramref name="Run"/> is the whole run at a rock field, each bot's legs and the report
/// (<see cref="FieldRun"/>), and null elsewhere. Both are on the snapshot, and not left for the shell to work out,
/// because the shell cannot see a pad's archetype and must not work the numbers a second way; neither is saved,
/// because the catalog, the mission's seed and its copied programs answer them.
/// </para>
/// <para>
/// <b>Both are null at a rock field until the craft arrives</b> (<see cref="MissionPhases.HasArrived"/>; seeded rock field
/// spec, Decision 9), and stay null for a trip cancelled before it left. The kernel knows the whole trip at the launch and
/// the player must not: a field shown while the craft prepares could be cancelled and drawn again until a rich one came.
/// So a null <paramref name="Work"/> means a trip whose length nobody has seen, never one with nothing to do. A timed
/// site is known from the launch, and its work is always here.
/// </para>
/// <para>
/// <paramref name="Bays"/> is the bay each bot flew from, going up, one per bot (<see cref="Mission.Bays"/>). The launch
/// chose them, so they are here from the launch on: read off the run, a bot sent alone from bay 2 stood in bay 1 until
/// the craft arrived.
/// </para>
/// <para>
/// <paramref name="Crew"/> is the program each bot flies, in bay order, as it was when the craft launched: the
/// mission's own copy, rules and all, and never the program as it reads now. The campaign's lesson asks what the copy did: an id alone let a trip flown before the
/// player added a locks filter pass for one flown after it, since both name the same program. Empty for a trip whose
/// bots run none.
/// </para>
/// <para>
/// <paramref name="FieldSeed"/> is what the trip's rock field was grown from (<see cref="Mission.FieldSeed"/>), null at a
/// site that is none. The rocks are the run's; the scene draws from this what the kernel has no word for, such as the shape
/// of each rock, so a trip replayed looks like the trip flown. <b>It is here from the launch, and until the craft arrives
/// nothing but the scene's background may read it</b>: the background says nothing about the rocks. A surface must never
/// grow a field from it, which would show the player what <paramref name="Run"/> is withheld to hide.
/// </para>
/// </summary>
public sealed record MissionState(
    MissionId Id,
    StratumId Site,
    ExecutorId Dock,
    MissionKind Kind,
    MissionPhase Phase,
    long DepartedAtTick,
    long? PhaseEndsAtTick,
    IReadOnlyList<ItemAmount> Manifest,
    IReadOnlyList<int> Bays,
    StorageId Destination,
    SiteWork? Work,
    FieldRun? Run = null,
    IReadOnlyList<FacilityProgram>? Crew = null,
    ulong? FieldSeed = null)
{
    /// <summary>
    /// Which bots fly, in bay order beside <see cref="Bays"/>, and who flew once the trip is over
    /// (<see cref="Mission.Bots"/>). Known from the launch, and empty at a site that takes no bot.
    /// </summary>
    public IReadOnlyList<BotId> Bots { get; init; } = Array.Empty<BotId>();

    /// <summary>
    /// What each of <see cref="Bots"/> carried as it left (<see cref="Mission.Builds"/>). Whoever shows what a bot of this
    /// trip was reads it here and never off <see cref="WorldSnapshot.Bots"/>, which says what the bot is now.
    /// </summary>
    public IReadOnlyList<BotBuild> Builds { get; init; } = Array.Empty<BotBuild>();

    /// <summary>
    /// What each of <see cref="Bots"/> was called on this trip (<see cref="Mission.Names"/>). For whoever words a bot that may be gone, and
    /// then through <see cref="Presentation.BotNames"/>: a bot that is still aboard goes by the name it has now.
    /// </summary>
    public IReadOnlyList<string> Names { get; init; } = Array.Empty<string>();

    /// <summary>
    /// The tick the craft docked, once it has (<see cref="MissionPhase.Unloading"/>, <see cref="MissionPhase.Delivered"/>,
    /// <see cref="MissionPhase.Lost"/>); null before, and for a trip called back. It is the tick the last timed phase ended
    /// (<see cref="Mission.ArrivesAtTick"/>), which a docked mission keeps, so nothing new is saved for it; a craft that
    /// waits for room in the hold docked when it came home, and not when its cargo landed.
    /// <para>
    /// It is the one thing a save holds of how long the trip took. <see cref="Run"/> and <see cref="Work"/> are worked
    /// out again with today's catalog, so after a retune they answer a trip that was never flown; whoever plays a trip
    /// again compares its length with this to say so (trip simulation spec, Decision 15).
    /// </para>
    /// </summary>
    public long? DockedAtTick { get; init; }

    /// <summary>What this trip found in the program of the drones it beat (<see cref="State.Find"/>), for its report. Empty for nearly every trip.</summary>
    public IReadOnlyList<FindId> Finds { get; init; } = Array.Empty<FindId>();
}

/// <summary>
/// One bot as the shell sees it (<see cref="Bot"/>). A screen shows its <paramref name="Name"/> as it is, capitals and all,
/// since the player may have typed it. <paramref name="Purpose"/> is what its tool is for, read off the build, or null with no
/// tool: whoever asks what the bot can be sent to or given asks this and never its <see cref="Kind"/>.
/// </summary>
public sealed record BotState(
    BotId Id, BotBuild Build, string Name, ProgramId? Program, StorageId? Hangar, MissionId? Mission, PurposeId? Purpose)
{
    /// <summary>What it is as stock (<see cref="Bot.Kind"/>).</summary>
    public ItemId Kind => Build.Frame;

    /// <summary>The factory it is being refitted at, the way there and back with it, or null (<see cref="Bot.Factory"/>).</summary>
    public ExecutorId? Factory { get; init; }

    /// <summary>
    /// The unfinished order for the refit it waits for in its hangar or is away for, or null (<see cref="WorldState.RefitOf"/>).
    /// While it is set and the bot is in a hangar, no launch takes the bot. Null does not say the bot is home: its order can
    /// finish a few ticks before it lands, so where it is, is <see cref="Factory"/>'s to say.
    /// </summary>
    public OrderId? RefitOrder { get; init; }
}

/// <summary>
/// A live alert as the shell sees it, in the order raised. <paramref name="RelatedSubjectId"/> is
/// the other party, when there is one. The one alert the kernel raised, a plan waiting behind
/// another, went with the old plans (room programs plan, Task 12), so the ledger is empty in play.
/// </summary>
public sealed record AlertState(
    AlertId Id,
    AlertSeverity Severity,
    AlertCode Code,
    string SubjectId,
    long RaisedAtTick,
    PostponeReason? RootCause,
    string? RelatedSubjectId,
    bool Acknowledged,
    bool Pinned);
