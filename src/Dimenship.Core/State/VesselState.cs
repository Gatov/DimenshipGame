using Dimenship.Core.Content;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.State;

/// <summary>
/// How much of an item a storage holds. No capacity: that is the archetype's, and a copy here
/// would be a second answer to a question content already answers.
/// </summary>
public sealed record StoredItem(ItemId Item, long Amount);

/// <summary>
/// A storage this vessel has. Every instance is (id, archetype, overrides, dynamic fields) and
/// nothing else.
/// </summary>
public sealed class StorageInstance
{
    public required StorageId Id { get; init; }

    public required StorageArchetypeId Archetype { get; init; }

    /// <summary>Null leaves the archetype's label. Resolved through one helper, never inline.</summary>
    public string? NameOverride { get; set; }

    /// <summary>Declaration order, which is the order every projection is built in.</summary>
    public List<StoredItem> Stock { get; } = new();

    /// <summary>Where an item's entry stands in <see cref="Stock"/>, or -1 for an item this has never held.</summary>
    internal int EntryOf(ItemId item)
    {
        for (var i = 0; i < Stock.Count; i++)
        {
            if (Stock[i].Item == item)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>How much of an item stands here, nothing for one this has never held.</summary>
    internal long AmountOf(ItemId item) => EntryOf(item) is >= 0 and var entry ? Stock[entry].Amount : 0;

    /// <summary>How many whole units of an item stand here. A part of one, a bot half off its line, is not counted.</summary>
    public long WholeUnitsOf(ItemId item) => AmountOf(item) / Units.MilliPerUnit;

    /// <summary>
    /// Writes how much of an item stands here. Appended in first-deposit order and updated in place afterwards, so
    /// <see cref="Stock"/> has a stable order and no entry for an item this has never held.
    /// </summary>
    internal void Put(ItemId item, long amount)
    {
        var entry = EntryOf(item);
        if (entry < 0)
        {
            Stock.Add(new StoredItem(item, amount));
        }
        else
        {
            Stock[entry] = new StoredItem(item, amount);
        }
    }
}

/// <summary>
/// The one disposition a facility is counted under for one tick. Declaration order is the order of
/// the window's arrays and of the snapshot's reading, and nothing else: no save names a category by
/// its number, each array being saved under its own name, so the room programs could rename the two
/// waits and put <see cref="WaitingForDelivery"/> between them (room programs spec, Decision 11).
/// </summary>
public enum UtilizationCategory
{
    Working,
    Idle,

    /// <summary>
    /// A room whose batch is called and on its way: the time a kit spends on its line. Its own
    /// category because it is the cost a larger batch buys down, and filed under missing material it
    /// would tell the player storage is short when storage has already given everything asked.
    /// </summary>
    WaitingForDelivery,

    /// <summary>Short of input: what the old rules called waiting for input.</summary>
    MissingMaterial,

    /// <summary>Output, or goods leaving, with nowhere to go: what the old rules called waiting on output.</summary>
    StorageFull,
    Throttled,
    SwitchingOver,

    /// <summary>
    /// Stopped by a gate rather than by the physical world: a condition that is false, a safety
    /// lock, a prerequisite not yet met. Its own category because folding it into
    /// <see cref="Idle"/> would hide queued work, and folding it into <see cref="MissingMaterial"/>
    /// would tell the player to fetch ore that would not start the run.
    /// </summary>
    Held,
}

/// <summary>
/// Ticks spent in each disposition over a trailing window, as bucketed counters.
/// <para>
/// The GDD asks the node inspector for "utilization 70%, input wait 31% of recent operational
/// window, power throttling 0%, output blocked 4%", and makes it a rule that a percentage without
/// a cause category is not enough. That is not derivable from a snapshot — it is an accumulation
/// over a trailing window, required to be reproducible after a save — so the accumulator is state.
/// </para>
/// <para>
/// Bucketed rather than a per-tick list: the window has to survive a save without the save growing
/// with it, and "31% input wait over ten minutes" needs no finer grain than a bucket. Every tick
/// lands in exactly one category (<see cref="Record"/>), so the categories sum to
/// <see cref="Measured"/> exactly and no cause is silently unattributed.
/// </para>
/// <para>
/// The ring advances on the ticks it records, not on the clock. A facility is recorded every tick
/// from the one after it is built, so the two are the same thing; reading the clock instead would
/// have to clear every bucket a gap skipped over, for a gap nothing can produce.
/// </para>
/// <para>
/// Facilities fill it. A reactor's window stays empty, because nothing steps a reactor yet — energy
/// is still a constant, and the fuel-burning power core is separate work.
/// </para>
/// </summary>
public sealed class UtilizationWindow
{
    /// <summary>Ten operational minutes.</summary>
    public const long DefaultWindowTicks = 600;

    public const long DefaultBucketTicks = 10;

    /// <summary>Asked of the enum once and kept, because every facility is counted over them on every tick and each asking makes a new array.</summary>
    private static readonly UtilizationCategory[] Categories = Enum.GetValues<UtilizationCategory>();

    public required long WindowTicks { get; init; }

    public required long BucketTicks { get; init; }

    /// <summary>The bucket the next tick is recorded into, unless it is already full.</summary>
    public int Head { get; set; }

    /// <summary>
    /// Ticks the ring holds, which is the sum of every category over every bucket. It is the
    /// divisor, and it is not <see cref="WindowTicks"/>: a ring that has not filled has counted
    /// fewer ticks than the window is wide, and dividing by the full window makes every category
    /// read low — a facility that has worked every tick since the world began would read 8%
    /// utilized two minutes into a new game, with the categories summing to 8 rather than 100.
    /// Once the ring has wrapped it sits within one bucket of the window, because the oldest bucket
    /// is cleared whole when the newest one opens.
    /// </summary>
    public long Measured { get; set; }

    public required long[] Working { get; init; }

    public required long[] Idle { get; init; }

    /// <inheritdoc cref="UtilizationCategory.WaitingForDelivery"/>
    public required long[] WaitingForDelivery { get; init; }

    /// <inheritdoc cref="UtilizationCategory.MissingMaterial"/>
    public required long[] MissingMaterial { get; init; }

    /// <inheritdoc cref="UtilizationCategory.StorageFull"/>
    public required long[] StorageFull { get; init; }

    public required long[] Throttled { get; init; }

    public required long[] SwitchingOver { get; init; }

    /// <inheritdoc cref="UtilizationCategory.Held"/>
    public required long[] Held { get; init; }

    public static UtilizationWindow Empty(
        long windowTicks = DefaultWindowTicks, long bucketTicks = DefaultBucketTicks)
    {
        var buckets = (int)IntMath.CeilDiv(windowTicks, bucketTicks);
        return new UtilizationWindow
        {
            WindowTicks = windowTicks,
            BucketTicks = bucketTicks,
            Working = new long[buckets],
            Idle = new long[buckets],
            WaitingForDelivery = new long[buckets],
            MissingMaterial = new long[buckets],
            StorageFull = new long[buckets],
            Throttled = new long[buckets],
            SwitchingOver = new long[buckets],
            Held = new long[buckets],
        };
    }

    /// <summary>
    /// The category one tick of an executor's status falls under. One mapping, here, so the
    /// window and anything that later explains it cannot file one stall under two causes. A blocked
    /// status is filed by its reason.
    /// </summary>
    public static UtilizationCategory CategoryOf(ExecutorStatus status, PostponeReason? reason) =>
        status switch
        {
            ExecutorStatus.RunningTask => UtilizationCategory.Working,
            ExecutorStatus.SwitchingOver => UtilizationCategory.SwitchingOver,
            ExecutorStatus.NoTasksQueued => UtilizationCategory.Idle,

            // Transport only, and a line with nothing to carry is doing nothing.
            ExecutorStatus.NothingToCarry => UtilizationCategory.Idle,
            ExecutorStatus.AllQueuedTasksBlocked => CategoryOf(reason),
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unmapped executor status."),
        };

    /// <summary>
    /// The category of a stop by its reason alone, for whatever has the reason and no facility: a task's row, a slot's line, a log entry.
    /// No reason is a bug in the engine rather than a disposition, and it throws, as <see cref="PostponeReasons.EventCodeOf"/> does
    /// for a reason it cannot map: counting it anywhere would put a cause on the inspector that nothing reported.
    /// </summary>
    public static UtilizationCategory CategoryOf(PostponeReason? reason) =>
        reason switch
        {
            PostponeReason.InsufficientInputMaterial or PostponeReason.InsufficientSourceMaterial
                => UtilizationCategory.MissingMaterial,
            PostponeReason.DestinationFull or PostponeReason.OutputRouteUnavailable
                or PostponeReason.RouteUnsafe
                => UtilizationCategory.StorageFull,
            PostponeReason.InsufficientEnergy or PostponeReason.InsufficientFuel
                or PostponeReason.ComputeDeferred
                => UtilizationCategory.Throttled,
            PostponeReason.SafetyLock or PostponeReason.PrerequisiteMissing
                => UtilizationCategory.Held,
            _ => throw new InvalidOperationException(
                $"A blocked executor with reason '{reason?.ToString() ?? "none"}' has no category."),
        };

    /// <summary>
    /// The category one tick of a room on its program falls under: the wait its step named, counted
    /// as itself (room programs spec, Decision 11). A room is filled from its wait and never from its
    /// status, so the cause it names and the share of time it shows are one answer (<see cref="RoomWaitTable"/>).
    /// </summary>
    public static UtilizationCategory CategoryOf(RoomWait wait) => RoomWaitTable.Of(wait).Category;

    /// <summary>
    /// Counts one tick. When the head bucket is already full the ring moves on first, and the
    /// bucket it moves onto — the oldest — is cleared and taken off <see cref="Measured"/> whole.
    /// </summary>
    public void Record(UtilizationCategory category)
    {
        if (BucketTotal(Head) >= BucketTicks)
        {
            Head = (Head + 1) % Working.Length;
            Measured -= BucketTotal(Head);
            foreach (var each in Categories)
            {
                Series(each)[Head] = 0;
            }
        }

        Series(category)[Head]++;
        Measured++;
    }

    /// <summary>Ticks counted under one category across the whole ring.</summary>
    public long Total(UtilizationCategory category)
    {
        var total = 0L;
        foreach (var ticks in Series(category))
        {
            total += ticks;
        }

        return total;
    }

    /// <summary>
    /// How much of each bucket was worked and how much went on a changeover, in permille, oldest first: the bars of a
    /// facility's chart (<c>2027-01-02-busyness-chart-on-buildings-design.md</c>, Decision 5, and
    /// <c>2027-01-02-changeovers-on-the-busyness-chart-design.md</c>, Decision 1). Only a bucket that holds ticks has one, so a
    /// young ring answers fewer than it has buckets and an empty one none.
    /// <para>
    /// A bucket's share is of the ticks it holds and not of its width. Every bucket but the newest is full, so the two are
    /// one number there; the newest is still filling, and against its width a facility that never stops would show a short
    /// last bar nine ticks in ten.
    /// </para>
    /// <para>
    /// Time's order is not the ring's: the oldest bucket is the one after <see cref="Head"/>, which is the next to be
    /// cleared. Read from bucket 0, a chart would jump by the head's place every time the ring moved on.
    /// </para>
    /// </summary>
    public WorkBar[] Bars()
    {
        var buckets = Working.Length;
        var bars = new List<WorkBar>(buckets);
        for (var step = 1; step <= buckets; step++)
        {
            var bucket = (Head + step) % buckets;
            var ticks = BucketTotal(bucket);
            if (ticks > 0)
            {
                bars.Add(new WorkBar((int)(Working[bucket] * 1000 / ticks), (int)(SwitchingOver[bucket] * 1000 / ticks)));
            }
        }

        return bars.ToArray();
    }

    private long[] Series(UtilizationCategory category) => category switch
    {
        UtilizationCategory.Working => Working,
        UtilizationCategory.Idle => Idle,
        UtilizationCategory.WaitingForDelivery => WaitingForDelivery,
        UtilizationCategory.MissingMaterial => MissingMaterial,
        UtilizationCategory.StorageFull => StorageFull,
        UtilizationCategory.Throttled => Throttled,
        UtilizationCategory.SwitchingOver => SwitchingOver,
        UtilizationCategory.Held => Held,
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null),
    };

    private long BucketTotal(int bucket)
    {
        var total = 0L;
        foreach (var category in Categories)
        {
            total += Series(category)[bucket];
        }

        return total;
    }
}

/// <summary>
/// The tasks a production facility and a transport line each hold by id, their queue and the one in hand, so that whoever
/// asks the registry for them asks once for both (<c>Resolver.Queued</c>, <c>Resolver.CurrentOf</c>).
/// <para>
/// Nothing else they share is here. The classes stay sealed and separate, and so do the vessel's lists of them: declaration
/// order is the determinism contract, and facilities and lines are stepped in different phases of a tick. A reactor, which
/// has no queue, does not implement it.
/// </para>
/// </summary>
internal interface IExecutorInstance
{
    List<TaskId> Queue { get; }

    TaskId? Current { get; }
}

/// <summary>
/// A production facility this vessel has, or has a slot for.
/// <para>
/// How long a run takes, what it delivers, standing draw, switch-over ticks and buffer size are the archetype's and are read
/// through it at the point of use (<c>Resolver</c>). Nothing here moves one of them yet: an upgrade will move the run's two
/// numbers, one of them or both, and no schematic is touched by it.
/// </para>
/// </summary>
public sealed class FacilityInstance : IExecutorInstance
{
    public required ExecutorId Id { get; init; }

    public required FacilityArchetypeId Archetype { get; init; }

    public string? NameOverride { get; set; }

    /// <summary>Topology, and buildable, therefore state rather than content.</summary>
    public required StorageId LocalStorage { get; set; }

    /// <summary>
    /// The storage a mission dock crews its craft from, and null for every other facility. It is
    /// the dock's own and structural, as <see cref="LocalStorage"/> is: the scenario authors it,
    /// the seeder copies it, and the save carries it, so a pad's hangar is a fact of the vessel and
    /// not something the engine rediscovers by name. Reading it from the scenario at launch time
    /// instead would make a save from one layout launch from another's hangar without a word.
    /// </summary>
    public StorageId? Hangar { get; init; }

    /// <summary>
    /// False for a slot the campaign has authored and not yet filled. The layout is fixed and
    /// reveals facilities as they are built, which is only expressible if the slot exists first.
    /// </summary>
    public required bool Built { get; set; }

    /// <summary>
    /// Whether the hull here can take a facility. Beside <see cref="Built"/> and not a value of it,
    /// so every check that reads <c>Built</c> stays right; commissioning asks for a
    /// <see cref="SpaceState.Ready"/> space as well as a whole unit, so a unit that reaches bare
    /// hull by any route waits in the buffer and is never lost. Ready by default, which is every
    /// facility of every scenario that is not the unfinished one.
    /// </summary>
    public FacilitySpace Space { get; init; } = new();

    /// <summary>The schematic the facility is set up for. Retained while idle.</summary>
    public SchematicId? Configured { get; set; }

    public long SwitchOverRemaining { get; set; }

    public TaskId? SwitchTarget { get; set; }

    /// <summary>The one standing order of a passive source, and empty for any other facility: a room's jobs stand in no queue.</summary>
    public List<TaskId> Queue { get; } = new();

    public TaskId? Current { get; set; }

    public ExecutorStatus Status { get; set; } = ExecutorStatus.NoTasksQueued;

    public PostponeReason? BlockReason { get; set; }

    /// <summary>
    /// Energy granted to this facility during the tick just finished. Saved for the same reason
    /// <see cref="TransportInstance.DeliveredLastTick"/> is: a snapshot rebuilt immediately after a
    /// load must show the vessel as it was, not as a cold start.
    /// </summary>
    public long PowerDrawLastTick { get; set; }

    public required UtilizationWindow Utilization { get; init; }

    /// <summary>
    /// The room program this facility runs (room programs spec, Decision 10), by id: the player's
    /// choice, so state, and an id, so an edit to the program's text reaches a campaign under way.
    /// Every commandable facility starts on the first program of its kind (reactor program spec, Decision 8)
    /// and is only ever given one of its kind. Null is a facility no program
    /// may touch, the extractor, which carried a factory's program unread until programs had kinds.
    /// </summary>
    public required ProgramId? Program { get; set; }

    /// <summary>What the room has called and is making, or null when it has called nothing (Decision 4).</summary>
    public Batch? Batch { get; set; }

    /// <summary>
    /// The tasks this facility's program has made and not begun (<see cref="ProgramTask"/>), in the order its lines made
    /// them, at most one a recipe. Replaced whole each time the program runs: one kept from an earlier run beside the
    /// new ones would be a task no line asks for, holding material for nothing.
    /// </summary>
    public List<ProgramTask> Standing { get; } = new();

    /// <summary>
    /// Scrap a cancelled run left in the room that storage has not taken yet, in milli-units (Decision
    /// 9). It is put down before the room calls again, so a room with scrap waiting is not empty.
    /// </summary>
    public long PendingScrap { get; set; }

    /// <summary>
    /// Why the room is not working, or <see cref="RoomWait.None"/> while it is (Decision 2, and the
    /// rule that everything the kernel does to a room is readable). Written by the tick and saved, and
    /// never derived when the snapshot is built: the cause is what the call and the room's step
    /// decided, and deriving it again later would be a second decision that could name another cause.
    /// </summary>
    public RoomWait Wait { get; set; } = RoomWait.NoOrders;

    /// <summary>
    /// The first input the room's first job is short of, at what one kit still lacks, while
    /// <see cref="Wait"/> is <see cref="RoomWait.MissingMaterial"/>; null otherwise. For a job its own
    /// program chose, at what all of it still lacks.
    /// </summary>
    public ItemAmount? Missing { get; set; }

    /// <summary>
    /// Whether help is coming for <see cref="Missing"/> (Decision 6's <c>NOBODY IS MAKING THEM</c> when
    /// false): some of it will reach storage without the player, because a built passive source makes it,
    /// an unfinished order not held has a job left that does, or some is already made and on its way to
    /// storage (Scrap waiting in a room, a return or unloading not yet landed, a run in hand). The one
    /// definition is <see cref="RoomHelp.SomebodyMakes"/>; a reading only.
    /// </summary>
    public bool SomebodyIsMakingIt { get; set; }
}

/// <summary>
/// One tick's intake sitting on a transport line's belt. A slot holds one item for one task
/// because a line services at most one task per tick, so a tick's intake is never more than that,
/// and one slot is exactly one tick of belt.
/// <para>
/// Mutable, and the quantity is what moves: a head that only partly fits keeps the remainder
/// rather than dropping it, which is the whole of the GDD's promise (§5.10) that a part in transit
/// is never lost.
/// </para>
/// </summary>
public sealed class BeltSlot
{
    /// <summary>
    /// The transfer this cargo was loaded for. Carried on the slot rather than inferred from the
    /// line's current task, because a line takes the next transfer on as soon as this one is
    /// entirely aboard — several transfers are in flight at once, and a delivery has to be
    /// credited to the one that picked it up.
    /// </summary>
    public required TaskId Task { get; init; }

    public required ItemId Item { get; init; }

    public required long Quantity { get; set; }
}

/// <summary>
/// A transport line this vessel has. The route is the line's, not the transfer's.
/// <para>
/// A line is a conveyor of authored length, one direction only. A two-way link is two of these,
/// which is what makes "blocked one way" free: the opposing line is a different object with its
/// own belt, queue and <see cref="BlockReason"/>, and nothing here can reach it.
/// </para>
/// </summary>
public sealed class TransportInstance : IExecutorInstance
{
    public required ExecutorId Id { get; init; }

    public required TransportArchetypeId Archetype { get; init; }

    public string? NameOverride { get; set; }

    public required StorageId From { get; set; }

    public required StorageId To { get; set; }

    public required bool Built { get; set; }

    /// <summary>1000 = the archetype's throughput.</summary>
    public long ThroughputPermille { get; set; } = 1000;

    /// <summary>
    /// How many ticks cargo spends on this line, and so how many slots <see cref="Belt"/> has.
    /// <para>
    /// Authored on the route rather than on the archetype because it is physical distance: the
    /// hold-star legs share two archetypes and are not the same length. It is also why the line has
    /// no authored capacity — the belt holds one tick's throughput per slot, so capacity is
    /// throughput times length and can never drift from either.
    /// </para>
    /// </summary>
    public required long LengthTicks { get; set; }

    /// <summary>
    /// The belt, index 0 at the destination end and index <c>LengthTicks - 1</c> at the source.
    /// A null slot is empty belt.
    /// <para>
    /// Positional rather than a queue of arrival ticks, because a blocked line freezes rather than
    /// accumulating: with nothing advancing, an arrival tick computed when the cargo was loaded
    /// would keep coming due while the cargo it belongs to has not moved an inch.
    /// </para>
    /// </summary>
    public List<BeltSlot?> Belt { get; } = new();

    public List<TaskId> Queue { get; } = new();

    public TaskId? Current { get; set; }

    /// <summary>
    /// How much this line took on during the tick just finished. The graph's edge colour is
    /// computed from it — intake is what "working at this fraction of throughput" means — and a
    /// snapshot rebuilt after a load must not read zero.
    /// </summary>
    public long LoadedLastTick { get; set; }

    /// <summary>
    /// How much this line put down at its destination during the tick just finished. Separate from
    /// <see cref="LoadedLastTick"/> because with a belt the two differ: a line whose source ran dry
    /// is still delivering, and a line that has just started carries without having arrived.
    /// </summary>
    public long DeliveredLastTick { get; set; }

    public long PowerDrawLastTick { get; set; }

    public ExecutorStatus Status { get; set; } = ExecutorStatus.NoTasksQueued;

    public PostponeReason? BlockReason { get; set; }

    /// <summary>What is on the belt, in milli-units, over every slot.</summary>
    public long CargoQuantity
    {
        get
        {
            var total = 0L;
            foreach (var slot in Belt)
            {
                if (slot is not null)
                {
                    total += slot.Quantity;
                }
            }

            return total;
        }
    }

    /// <summary>
    /// Sizes the belt to <see cref="LengthTicks"/>, discarding whatever was on it. Called once per
    /// line, by the seeder or by a load — the belt is never resized while a world is running,
    /// because a slot's index is how far its cargo still has to travel.
    /// </summary>
    public void SizeBelt()
    {
        Belt.Clear();
        for (var i = 0L; i < LengthTicks; i++)
        {
            Belt.Add(null);
        }
    }
}

/// <summary>
/// A power source. Declared and seeded empty: energy is still a constant, and the fuel-burning
/// power core that fills this is separate work.
/// </summary>
public sealed class ReactorInstance
{
    public required ExecutorId Id { get; init; }

    public required ReactorArchetypeId Archetype { get; init; }

    public string? NameOverride { get; set; }

    public required bool Built { get; set; }

    public long IntegrityPermille { get; set; } = 1000;

    public required StorageId FuelStore { get; set; }

    /// <summary>Throttled by a program or by the player.</summary>
    public long OutputPermille { get; set; } = 1000;

    public List<ProgramInstanceId> Programs { get; } = new();

    public ExecutorStatus Status { get; set; } = ExecutorStatus.NoTasksQueued;

    public PostponeReason? BlockReason { get; set; }

    public required UtilizationWindow Utilization { get; init; }
}

/// <summary>
/// The vessel's energy budget. Capacity is state rather than content on purpose: it is the kind of
/// thing upgrades and damage move, and there is no vessel archetype to hold a base for it to
/// diverge from.
/// </summary>
public sealed class EnergyLedger
{
    public required long Capacity { get; set; }

    /// <summary>Last tick's granted total, saved so a rebuilt snapshot is not a cold start.</summary>
    public long DrawLastTick { get; set; }

    public int CapHits { get; set; }

    public int StarvedTicks { get; set; }
}

/// <summary>
/// The vessel: what it is made of, what is in it, and what it is spending. Declaration order is
/// significant throughout — it is the order executors claim power and are stepped in, and the order
/// every projection is built in, and it is what makes the simulation deterministic.
/// </summary>
public sealed class VesselState
{
    /// <summary>
    /// The one global storage every plan routes material through, by id.
    /// <para>
    /// It sits here rather than being read from the scenario for the same reason a facility's
    /// local storage and a line's endpoints do: it is topology, and topology is buildable. It is
    /// seeded from the scenario, which is where a content author names it.
    /// </para>
    /// </summary>
    public required StorageId Hold { get; set; }

    public List<StorageInstance> Storages { get; } = new();

    public List<FacilityInstance> Facilities { get; } = new();

    public List<TransportInstance> Transports { get; } = new();

    public List<ReactorInstance> Reactors { get; } = new();

    /// <summary>
    /// Which sinks this vessel has. A sink has no queue, no configuration and nothing that changes,
    /// so it gets no instance type and its draw is read from the catalog. An archetype/instance
    /// pair for a record with no dynamic half is ceremony.
    /// </summary>
    public List<PowerSinkId> Sinks { get; } = new();

    public required EnergyLedger Energy { get; init; }

    /// <summary>
    /// The vessel's computer, or null on one that has none, where nothing is counted and nothing waits for it
    /// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 2).
    /// </summary>
    public ComputerInstance? Computer { get; init; }

    /// <summary>
    /// The preparation of bare slots, or null on a vessel that has none. Null rather than an empty
    /// object so that "this vessel is finished" is one answer a reader cannot get wrong.
    /// </summary>
    public VesselPreparation? Preparation { get; init; }
}

/// <summary>
/// Which computer the vessel has, and what about it changes. How much of it is in use is worked out
/// (<c>CoreUse</c>) and never held here, or a save could load with a sum its own facilities do not make.
/// </summary>
public sealed class ComputerInstance
{
    /// <summary>By id, as every instance names its kind, so that an upgrade changes this and nothing else.</summary>
    public required ComputerId Model { get; set; }

    /// <summary>
    /// Whether the player has a simulation open, which uses micro-cores until it is closed. Which trip and which crew is
    /// the shell's to know: the kernel needs only that the computer is busy with it.
    /// </summary>
    public bool SimulationOpen { get; set; }

    /// <summary>What the last tick charged for it, kept as every other consumer's is, so that a loaded vessel's draw adds up before it has moved.</summary>
    public long PowerDrawLastTick { get; set; }

    /// <summary>
    /// The ticks of work the scan under way has done, and null while none is
    /// (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>, Decision 12). Whether it works or stands still now is
    /// <c>CoreUse</c>'s to say and never held. It may be more than a scan takes, since that length is content.
    /// </summary>
    public long? ScanDone { get; set; }

    /// <summary>
    /// The last location a scan found, or null before the first. One and not a list, so the next find takes its place. It is kept after it
    /// is used or out of date, or a screen could not say which it was.
    /// </summary>
    public FoundSite? Found { get; set; }
}

/// <summary>
/// A location a scan found: where, and the tick it was found. How long it stays good is the site's own
/// (<see cref="SiteScan.GoodForTicks"/>) and is not copied here, or a retune would not reach a campaign already holding one.
/// </summary>
public sealed record FoundSite(StratumId Site, long FoundAtTick);
