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
    /// window and anything that later explains it cannot file one stall under two causes.
    /// <para>
    /// A blocked status is filed by its reason. A blocked status with no reason is a bug in the
    /// engine rather than a disposition, and it throws, as <c>CodeFor</c> does for a reason it
    /// cannot map: counting it anywhere would put a cause on the inspector that nothing reported.
    /// </para>
    /// </summary>
    public static UtilizationCategory CategoryOf(ExecutorStatus status, PostponeReason? reason) =>
        status switch
        {
            ExecutorStatus.RunningTask => UtilizationCategory.Working,
            ExecutorStatus.SwitchingOver => UtilizationCategory.SwitchingOver,
            ExecutorStatus.NoTasksQueued => UtilizationCategory.Idle,

            // Transport only, and a line with nothing to carry is doing nothing.
            ExecutorStatus.NothingToCarry => UtilizationCategory.Idle,
            ExecutorStatus.AllQueuedTasksBlocked => reason switch
            {
                PostponeReason.InsufficientInputMaterial or PostponeReason.InsufficientSourceMaterial

                    // Input that is aboard and held for another plan is, to this facility, input
                    // it does not have. The cause is named on the task (MaterialClaimed).
                    or PostponeReason.MaterialClaimed
                    => UtilizationCategory.MissingMaterial,
                PostponeReason.DestinationFull or PostponeReason.OutputRouteUnavailable
                    or PostponeReason.RouteUnsafe
                    => UtilizationCategory.StorageFull,
                PostponeReason.InsufficientEnergy or PostponeReason.InsufficientFuel
                    or PostponeReason.ComputeDeferred
                    => UtilizationCategory.Throttled,
                PostponeReason.SafetyLock or PostponeReason.ConditionNotMet
                    or PostponeReason.PrerequisiteMissing

                    // A task-level reason: an executor running the winner is not blocked, so no
                    // facility carries it. Held if one ever did — passed over by a decision, not
                    // stopped by the physical world.
                    or PostponeReason.Outranked
                    => UtilizationCategory.Held,
                _ => throw new InvalidOperationException(
                    $"A blocked executor with reason '{reason?.ToString() ?? "none"}' has no category."),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unmapped executor status."),
        };

    /// <summary>
    /// The category one tick of a room on its program falls under: the wait its step named, counted
    /// as itself (room programs spec, Decision 11). A room is filled from its wait and never from its
    /// status, so the cause it names and the share of time it shows are one answer. Goods leaving is
    /// waiting for delivery: its kit is in storage and comes once the room has made room, which is a
    /// delivery on its way and not a storage at fault.
    /// </summary>
    public static UtilizationCategory CategoryOf(RoomWait wait) => wait switch
    {
        RoomWait.None => UtilizationCategory.Working,
        RoomWait.NoOrders => UtilizationCategory.Idle,
        RoomWait.OrdersHeld => UtilizationCategory.Held,
        RoomWait.WaitingForDelivery => UtilizationCategory.WaitingForDelivery,
        RoomWait.ChangingOver => UtilizationCategory.SwitchingOver,
        RoomWait.MissingMaterial => UtilizationCategory.MissingMaterial,
        RoomWait.StorageFull => UtilizationCategory.StorageFull,
        RoomWait.NoPower => UtilizationCategory.Throttled,
        RoomWait.GoodsLeaving => UtilizationCategory.WaitingForDelivery,
        _ => throw new ArgumentOutOfRangeException(nameof(wait), wait, "A room wait with no category."),
    };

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
            foreach (var series in AllSeries())
            {
                series[Head] = 0;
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

    private IEnumerable<long[]> AllSeries()
    {
        foreach (var category in Enum.GetValues<UtilizationCategory>())
        {
            yield return Series(category);
        }
    }

    private long BucketTotal(int bucket)
    {
        var total = 0L;
        foreach (var series in AllSeries())
        {
            total += series[bucket];
        }

        return total;
    }
}

/// <summary>
/// What a production facility and a transport line have in common as executors: an id, whether it
/// is built, a queue of task ids, the task in hand, a status with its reason, and last tick's draw.
/// The engine selects, explains and retires work on either through this, where it once wrote each
/// of those helpers twice, once per class, and had to keep the priority rule in step by hand.
/// <para>
/// The classes stay sealed and separate, and so do the vessel's lists of them: declaration order is
/// the determinism contract, and facilities and lines are stepped in different phases of a tick.
/// What differs between them (a facility's runs and switch-over, a line's belt) is not here, and a
/// reactor, which has no queue, does not implement it.
/// </para>
/// </summary>
internal interface IExecutorInstance
{
    ExecutorId Id { get; }

    bool Built { get; }

    List<TaskId> Queue { get; }

    TaskId? Current { get; set; }

    ExecutorStatus Status { get; set; }

    PostponeReason? BlockReason { get; set; }

    long PowerDrawLastTick { get; set; }
}

/// <summary>
/// A production facility this vessel has, or has a slot for.
/// <para>
/// Work rate, standing draw, switch-over ticks and buffer size are the archetype's and are read
/// through it at the point of use. The permille fields are how an upgrade moves them: effective
/// work rate is <c>archetype.WorkRatePerTick * WorkRatePermille / 1000</c>, so an upgrade moves one
/// number and no schematic is touched.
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

    /// <summary>1000 = the archetype's rate. Upgrades move this; nothing does yet.</summary>
    public long WorkRatePermille { get; set; } = 1000;

    /// <summary>1000 = the schematic's energy. Upgrades move this; nothing does yet.</summary>
    public long EnergyEfficiencyPermille { get; set; } = 1000;

    /// <summary>1000 = undamaged. Degraded, damaged and in-maintenance are this field read at
    /// different values, rather than three flags that can disagree.</summary>
    public long IntegrityPermille { get; set; } = 1000;

    /// <summary>The schematic the facility is set up for. Retained while idle.</summary>
    public SchematicId? Configured { get; set; }

    public long SwitchOverRemaining { get; set; }

    public TaskId? SwitchTarget { get; set; }

    /// <summary>Insertion order. Task priority reorders selection, not this list.</summary>
    public List<TaskId> Queue { get; } = new();

    public TaskId? Current { get; set; }

    /// <summary>Installed controllers, in evaluation order. Nothing installs one yet.</summary>
    public List<ProgramInstanceId> Programs { get; } = new();

    public ExecutorStatus Status { get; set; } = ExecutorStatus.NoTasksQueued;

    public PostponeReason? BlockReason { get; set; }

    /// <summary>
    /// Energy granted to this facility during the tick just finished. Saved for the same reason
    /// <see cref="TransportInstance.MovedLastTick"/> is: a snapshot rebuilt immediately after a
    /// load must show the vessel as it was, not as a cold start.
    /// </summary>
    public long PowerDrawLastTick { get; set; }

    public required UtilizationWindow Utilization { get; init; }

    /// <summary>
    /// The room program this facility runs (room programs spec, Decision 10), by id: the player's
    /// choice, so state, and an id, so an edit to the program's text reaches a campaign under way.
    /// Every facility starts on the catalog's first program. Only a room (a factory or a reactor) runs
    /// one; a pad or the extractor carries the first program unread, so every facility saves one shape.
    /// </summary>
    public required ProgramId Program { get; set; }

    /// <summary>
    /// The number in <c>batch(n)</c>, 1 to 99, the room's own and not the program's (Decision 10). A
    /// change takes effect at the room's next call: the batch in hand finishes as it was called.
    /// </summary>
    public int BatchRuns { get; set; } = 1;

    /// <summary>What the room has called and is making, or null when it has called nothing (Decision 4).</summary>
    public Batch? Batch { get; set; }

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
    /// <see cref="Wait"/> is <see cref="RoomWait.MissingMaterial"/>; null otherwise.
    /// </summary>
    public ItemAmount? Missing { get; set; }

    /// <summary>
    /// Whether help is coming for <see cref="Missing"/> (Decision 6's <c>NOBODY IS MAKING THEM</c> when
    /// false): some of it will reach storage without the player, because a built passive source makes it,
    /// an unfinished order not held has a job left that does, or some is already made and on its way to
    /// storage (Scrap waiting in a room, a return or unloading not yet landed, a run in hand). The one
    /// definition is the engine's <c>SomebodyMakes</c>; a reading only.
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
    /// hold-star legs share one archetype and are not the same length. It is also why the line has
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
/// The vessel's compute budget, which has the same shape as energy: a capacity, a draw, and a
/// refusal that lands on a task as a postponement.
/// <para>
/// Two ledgers rather than one dictionary keyed by resource kind. There are two, the engine charges
/// them at different points in a tick, and a dictionary would buy generality nothing has asked for
/// while making the charging order — which is what determinism rests on — implicit.
/// </para>
/// <para>Declared and seeded at zero; charging it is separate work.</para>
/// </summary>
public sealed class ComputeLedger
{
    public long Capacity { get; set; }

    public long DrawLastTick { get; set; }

    public int CapHits { get; set; }

    public int StarvedTicks { get; set; }
}

/// <summary>
/// Material withheld from consumers by an installed program. State, because it changes what the
/// next tick produces rather than what the next frame shows.
/// <para>
/// Owned by a <see cref="ProgramInstanceId"/> and not a <see cref="ProgramId"/>: two installations
/// of one program each hold their own, and keying by the definition would make them
/// indistinguishable at exactly the moment the engine needs to tell them apart.
/// </para>
/// </summary>
public sealed record Reservation(
    StorageId Storage, ItemId Item, long Quantity, ProgramInstanceId Owner);

/// <summary>Reservations, in declaration order. Nothing holds one yet.</summary>
public sealed class ReservationLedger
{
    public List<Reservation> Held { get; } = new();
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

    public required ComputeLedger Compute { get; init; }

    public required ReservationLedger Reservations { get; init; }

    /// <summary>
    /// The preparation of bare slots, or null on a vessel that has none. Null rather than an empty
    /// object so that "this vessel is finished" is one answer a reader cannot get wrong.
    /// </summary>
    public VesselPreparation? Preparation { get; init; }
}
