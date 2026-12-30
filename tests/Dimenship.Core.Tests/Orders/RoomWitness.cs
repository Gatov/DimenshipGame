using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// What random play holds the rooms to in a tick, by its own sums of the world (<see cref="RoomSums"/>).
/// <para>
/// Every room on its program that is not working names a cause that is true. A wait is read at the call and kept through the tick, so a cause
/// is false only when it has stayed false for <see cref="FalseCauseTicks"/> ticks running. A batch called is no larger than what asked for it
/// (<see cref="NoBatchPassesItsSize"/>). The third is an outcome rather than a derivation: an item a room said nobody was making must not then
/// reach storage from what was already aboard or in hand when it said so (<see cref="NothingSaidMissingArrives"/>).
/// </para>
/// <para>
/// It outlives the engine it judges, as <see cref="BotWitness"/> does: what a room said before a save has to hold after the load.
/// </para>
/// </summary>
internal sealed class RoomWitness
{
    public const int FalseCauseTicks = 3;

    private readonly Dictionary<ExecutorId, int> _falseFor = new();

    /// <summary>
    /// Every production before the tick, with its lots made by then. The tasks themselves and not their
    /// ids: a reactor's job for a need is forgotten in the tick its last run is made.
    /// </summary>
    private List<(TaskInstance Task, int Made)> _jobsBefore = new();

    /// <summary>The rooms with no batch before the tick and the tasks each had standing, in the order the call asks them.</summary>
    private List<(ExecutorId Room, IReadOnlyList<ProgramTask> Standing)> _askedBefore = new();

    /// <summary>The unfinished hauls before the tick, or null when no room has said anything the check follows.</summary>
    private Dictionary<TaskId, HaulBefore>? _haulsBefore;

    /// <summary>What each empty room's <c>min(need, n)</c> lines would have read before the tick, by room and product.</summary>
    private Dictionary<(ExecutorId Room, ItemId Item), long> _needsBefore = new();

    /// <summary>
    /// What a room said nobody was making, and when: an item a room read as missing with no help
    /// coming (<c>NOBODY IS MAKING IT</c>, or <c>MINING ONLY</c>), and, from that tick, how much of it has
    /// landed in storage and how much could have landed there without having been aboard or in hand
    /// then: made by a run that was not in hand then. <c>InHand</c> is the lots of the run each task had in hand when
    /// it was said, which may finish once without counting.
    /// </summary>
    private sealed class Said
    {
        public required ExecutorId Room { get; init; }

        public required long Tick { get; init; }

        public required Dictionary<TaskId, int> InHand { get; init; }

        public long Arrived { get; set; }

        public long Supplied { get; set; }
    }

    /// <summary>One haul as it stood before a tick: what it carries, from where to where, and how much of it had landed.</summary>
    private readonly record struct HaulBefore(Transfer Transfer, long Moved);

    private readonly Dictionary<ItemId, Said> _said = new();

    /// <summary>Looks at the world before a tick.</summary>
    public void Look(RoomSums now)
    {
        _jobsBefore = now.State.Tasks.All.Where(t => t.IsJob).Select(t => (t, t.LotsDone)).ToList();
        _askedBefore = RoomsAsked(now);
        _haulsBefore = _said.Count == 0
            ? null
            : now.State.Tasks.All.Where(t => t.IsTransfer && !t.IsFinished)
                .ToDictionary(t => t.Id, t => new HaulBefore(t.Transfer, t.MovedQuantity));
        _needsBefore = new Dictionary<(ExecutorId Room, ItemId Item), long>();
        foreach (var room in now.Rooms.Where(f => f.Batch is null))
        {
            foreach (var set in now.StepsOf(room).OfType<SetJob>())
            {
                _needsBefore[(room.Id, set.Product)] = now.StillToMake(set.Product, room.Id);
            }
        }
    }

    /// <summary>What the rooms did or say after the tick since <see cref="Look"/> that is not true, or null.</summary>
    public string? Judge(RoomSums now) => EveryIdleRoomNamesATrueCause(now) ?? NothingSaidMissingArrives(now) ?? NoBatchPassesItsSize(now);

    /// <summary>Forgets what the rooms said nobody was making, at a move that sends goods to storage that were aboard when they said it.</summary>
    public void ForgetWhatWasSaid() => _said.Clear();

    /// <summary>
    /// The room check random play runs every tick, run on a world as a test left it, for
    /// <see cref="FalseCauseTicks"/> ticks without advancing it: what it would fail a session with, or
    /// null. It is how a test shows the check can fail (ruling R17).
    /// </summary>
    internal static string? CheckRooms(SimulationEngine engine)
    {
        var (now, rooms) = Over(engine);
        rooms.Look(now);
        string? fault = null;
        for (var i = 0; i < FalseCauseTicks && fault is null; i++)
        {
            fault = rooms.EveryIdleRoomNamesATrueCause(now);
        }

        return fault;
    }

    /// <summary>The batch check run on a world as a test left it, every batch in it taken as called this tick.</summary>
    internal static string? CheckBatches(SimulationEngine engine)
    {
        var (now, rooms) = Over(engine);
        return rooms.NoBatchPassesItsSize(now);
    }

    /// <summary>The batch check run on the next tick of a world a test built, with <paramref name="meddle"/> done between the two.</summary>
    internal static string? CheckBatchesOfATick(SimulationEngine engine, Action? meddle = null)
    {
        var (now, rooms) = Over(engine);
        rooms.Look(now);
        engine.Advance(1);
        meddle?.Invoke();
        return rooms.NoBatchPassesItsSize(now);
    }

    /// <summary>
    /// The outcome check run on a world as a test left it, for <paramref name="ticks"/> ticks with no
    /// move between: what it would fail a session with, or null. It is how a test shows the check can
    /// fail (ruling R17).
    /// </summary>
    internal static string? WatchArrivals(SimulationEngine engine, long ticks)
    {
        var (now, rooms) = Over(engine);
        var ledger = new MaterialLedger(engine);
        var fault = rooms.NothingSaidMissingArrives(now);
        for (var i = 0L; i < ticks && fault is null; i++)
        {
            rooms.Look(now);
            fault = ledger.StepAndCheck() ?? rooms.NothingSaidMissingArrives(now);
        }

        return fault;
    }

    /// <summary>A witness that has seen no tick, over a world a test built.</summary>
    private static (RoomSums Now, RoomWitness Rooms) Over(SimulationEngine engine) => (new RoomSums(engine, new BotWitness(engine)), new RoomWitness());

    /// <summary>The jobs that finished runs since before the tick, and the lots they made, those forgotten within it included.</summary>
    public IEnumerable<(TaskInstance Task, int Made)> MadeThisTick(RoomSums now)
    {
        var before = _jobsBefore.Select(j => j.Task.Id).ToHashSet();
        return _jobsBefore.Select(j => (j.Task, Made: j.Task.LotsDone - j.Made))
            .Concat(now.State.Tasks.All.Where(t => t.IsJob && !before.Contains(t.Id)).Select(t => (Task: t, Made: t.LotsDone)))
            .Where(j => j.Made > 0);
    }

    /// <summary>
    /// Every built room on its program reads <see cref="RoomWait.None"/> only when it worked this tick,
    /// and otherwise a cause that is true of the world, checked here from the world and not from the
    /// kernel's own reasons. A false cause is a fault once it has lasted <see cref="FalseCauseTicks"/>.
    /// </summary>
    private string? EveryIdleRoomNamesATrueCause(RoomSums now)
    {
        if (now.State.Orders.All.Count == 0)
        {
            return null;
        }

        foreach (var room in now.Rooms)
        {
            var why = FalseCause(now, room);
            if (why is null)
            {
                _falseFor.Remove(room.Id);
                continue;
            }

            var ticks = _falseFor.CountUp(room.Id);
            if (room.Wait == RoomWait.None || ticks >= FalseCauseTicks)
            {
                return $"{room.Id} reads {room.Wait}{(room.Missing is { } m ? $" ({m.Item} {m.Quantity}, somebody making it: {room.SomebodyIsMakingIt})" : "")} but {why}"
                    + (room.Wait == RoomWait.None ? "" : $", for {ticks} ticks running");
            }
        }

        return null;
    }

    /// <summary>Why a room's wait is not true of the world, or null when it is.</summary>
    public string? FalseCause(RoomSums now, FacilityInstance room)
    {
        var buffer = room.LocalStorage;
        var current = room.Current is { } id ? now.State.Tasks.Task(id) : null;
        switch (room.Wait)
        {
            case RoomWait.None:
                var worked = current is { RunActive: true }
                    || MadeThisTick(now).Any(j => j.Task.ExecutorId == room.Id);
                return worked ? null : "it neither works a run nor finished one this tick";

            case RoomWait.NoOrders or RoomWait.NothingNeeded or RoomWait.OrdersHeld:
                if (room.Batch is not null || room.PendingScrap > 0)
                {
                    return "it has a batch or scrap in hand";
                }

                if (now.GoodsCannotGoHome(room))
                {
                    return "goods leaving it cannot go home for want of room, which rooms say as STORAGE FULL (spec)";
                }

                if (room.Wait != RoomWait.OrdersHeld && room.Wait == RoomWait.NothingNeeded != now.IsReactor(room))
                {
                    return "a reactor works from what is needed and says NOTHING NEEDED, and only a reactor does";
                }

                if (now.JobOf(room) is { } toDo)
                {
                    return $"its program comes to a job: {now.StillToMake(toDo.Item, room.Id)} of {toDo.Item} is still to be made";
                }

                var ordered = now.WorkOrderedOf(room);
                if (ordered.Job is not null && !now.TakesOrders(room))
                {
                    return "orders have work for it and its program takes none";
                }

                return ordered.OnlyHeld == (room.Wait == RoomWait.OrdersHeld) ? null : "its orders are held, or are not";

            case RoomWait.NoOrderedWorkRule:
                return now.JobOf(room) is null && now.WorkOrderedOf(room).Job is not null && !now.TakesOrders(room)
                    ? null : "it has no queued work, or a line for it, or another job";

            case RoomWait.NoLoadRule:
                return now.CycleOf(room) is { Job: not null, Load: null, Unmet.Count: 0 } ? null : "it has no job, or a rule loads it";

            case RoomWait.SourceNotNamed:
                return now.JobOf(room) is { Ordered: null } several && now.Recipes(room, several.Item).Count() > 1 ? null : "it has no job, or one made one way";

            case RoomWait.RecipeLocked:
                return now.ReadingOf(room).Recipe is { } recipe && !now.State.Progress.UnlockedSchematics.Contains(recipe)
                    ? null
                    : "the recipe it names is unlocked, or it names none";

            case RoomWait.MissingMaterial:
                if (room.Missing is not { } missing)
                {
                    return "it names nothing missing";
                }

                if (room.Batch is not null)
                {
                    return "it has a batch in hand";
                }

                return FalseMissing(now, room, missing);

            case RoomWait.WaitingForDelivery:
                if (room.Batch is not { } batch)
                {
                    return "it has no batch";
                }

                return now.Hauls(HaulPurpose.Call).Any(h => h.ForJob == batch.Job && h.Transfer.To == buffer && h.MovedQuantity < h.Transfer.Quantity)
                    ? null
                    : "nothing its batch called is on its way";

            case RoomWait.ChangingOver:
                return room is { SwitchOverRemaining: > 0, Batch: not null } ? null : "no batch waits for a changeover";

            case RoomWait.StorageFull:
                return current is { RunAwaitingDeposit: true } || now.GoodsCannotGoHome(room) ? null : "every good leaving it has room at home";

            case RoomWait.GoodsLeaving:
                return room.PendingScrap > 0 || now.Hauls(HaulPurpose.Return).Any(h => h.Transfer.From == buffer)
                    ? null
                    : "nothing is leaving it";

            case RoomWait.NoPower:
                return null;

            case RoomWait.NoCores:
                return CoreWitness.FalseWait(now.Engine, room);

            default:
                return $"{room.Wait} is not a wait random play knows";
        }
    }

    /// <summary>
    /// Why a room's missing material is not true, or null. Any of the sources it looked for would do, so it is
    /// false when storage has enough of any of them that this room could be given: what the load line that looked for it asks
    /// about, or the first run of the job; and it lacks something only for the job its program comes to.
    /// </summary>
    private static string? FalseMissing(RoomSums now, FacilityInstance room, ItemAmount missing)
    {
        var cycle = now.CycleOf(room);
        if (cycle.Job is not { } job)
        {
            return "its program comes to no job";
        }

        var reading = now.ReadingOf(room);
        var looked = reading.AnyOf.Count > 0 ? reading.AnyOf : new[] { missing.Item };
        foreach (var item in looked)
        {
            var kit = now.TakenBy(room, job, item, cycle.Unmet.Where(u => u.Item == item).Select(u => u.Runs).DefaultIfEmpty(1).Min());
            if (kit == 0)
            {
                return $"{job.Item} takes no {item}";
            }

            if (now.IsReachedFromHold(room) && cycle.Eyes.Stock(item) >= kit)
            {
                return $"storage has {cycle.Eyes.Stock(item)} of {item} free for it, a kit's {kit}";
            }
        }

        var makes = looked.Any(i => now.SomebodyMakes(room.Id, i) || now.OnItsWayToStorage(i));
        return makes == room.SomebodyIsMakingIt ? null : $"help coming is {makes}";
    }

    /// <summary>
    /// The outcome check (Task 12, E), which watches what happens rather than working out what should:
    /// when a room says nobody is making an item, and more of it then lands in storage than was made
    /// since, with no move between that changes where cargo already aboard ends up, the rest came from
    /// what was already aboard or in hand when the room said so, and the room's words were false. The
    /// help-coming derivation in <see cref="FalseCause"/> is held to the kernel's own list of what is on
    /// its way; this is held to what arrives, so a way home neither list knows (a call cut short, before
    /// Task 12's C) still fails a session.
    /// <para>
    /// What leaves storage after the room spoke is not counted (fix round 1, item 4): it was not aboard
    /// then, but with no move between nothing loaded after can come home, since a call loads only kits
    /// its batch will use and a delivery goes to a slot, and counted it hid a return of what was aboard
    /// (a second call of the same job loading beside the first's cargo coming home, item 2). What was
    /// said is forgotten only at a hold, a cancel or an unloading, which send cargo already aboard home,
    /// and at a supply, which puts goods in storage by hand (ruling R30); a save and load keeps it, task
    /// ids and all, and so does any other move.
    /// </para>
    /// </summary>
    private string? NothingSaidMissingArrives(RoomSums now)
    {
        if (_haulsBefore is { } before)
        {
            // A pad's program unloads with no move by the player, and its cargo was in no hand when a room spoke.
            foreach (var unload in now.Hauls(HaulPurpose.Unload).Where(h => !before.ContainsKey(h.Id)).ToList())
            {
                _said.Remove(unload.Transfer.Item);
            }

            foreach (var (item, said) in _said)
            {
                foreach (var (id, was) in before)
                {
                    if (was.Transfer.Item == item && was.Transfer.To == now.Hold)
                    {
                        var moved = now.State.Tasks.Task(id)?.MovedQuantity ?? was.Transfer.Quantity ?? was.Moved;
                        said.Arrived += moved - was.Moved;
                    }
                }

                foreach (var (task, lots) in MadeThisTick(now))
                {
                    if (now.MadeByARun(task, item) is > 0 and var each)
                    {
                        said.Supplied += (lots - (said.InHand.Remove(task.Id, out var held) ? held : 0)) * each;
                    }
                }

                if (said.Arrived > said.Supplied)
                {
                    return $"{said.Room} said at tick {said.Tick} that nobody was making {item}, and {said.Arrived - said.Supplied} of it "
                        + "has since reached storage from what was already aboard or in hand then, with no move by the player between";
                }
            }
        }

        foreach (var room in now.Rooms)
        {
            if (room is { Wait: RoomWait.MissingMaterial, SomebodyIsMakingIt: false, Missing: { } missing }
                && !_said.ContainsKey(missing.Item))
            {
                _said[missing.Item] = new Said
                {
                    Room = room.Id,
                    Tick = now.State.Clock.Tick,
                    InHand = now.State.Tasks.All
                        .Where(t => t.IsJob && (t.RunActive || t.RunAwaitingDeposit) && now.MadeByARun(t, missing.Item) > 0)
                        .ToDictionary(t => t.Id, t => t.RunLots),
                };
            }
        }

        return null;
    }

    /// <summary>
    /// Reactors and then factories; of each, those with queued work by their orders' rank and then the rest, equals in
    /// declaration order.
    /// </summary>
    private static List<(ExecutorId Room, IReadOnlyList<ProgramTask> Standing)> RoomsAsked(RoomSums now)
    {
        var jobs = now.OpenJobs().Where(open => !open.Order.Held).ToList();
        return now.Rooms.Where(f => f.Batch is null)
            .OrderBy(f => now.KindOf(f).Type == FacilityType.Factory)
            .ThenBy(f => jobs.FindIndex(open => open.Job.ExecutorId == f.Id) is >= 0 and var rank ? rank : int.MaxValue)
            .Select(f => (f.Id, (IReadOnlyList<ProgramTask>)f.Standing.ToList()))
            .ToList();
    }

    /// <summary>
    /// What the rooms asked after this one did to the need of an item in the tick, which it could not know: the tasks
    /// their programs no longer make, less the ones they make now and what those they loaded took, and what is coming
    /// that was not. A load for an order leaves the need as it was, taking from storage what the order no longer asks for.
    /// </summary>
    private long EndedByRoomsAskedAfter(RoomSums now, ExecutorId room, ItemId item)
    {
        long Makes(SchematicDefinition recipe, int batches) => recipe.Output.Item == item ? batches * recipe.Output.Quantity : 0;

        long Net(ProgramTask task) => now.Catalog.Schematics.Get(task.Recipe) is var recipe ? task.Lots * RoomSums.Takes(recipe, item) - Makes(recipe, task.Lots) : 0;

        var ended = 0L;
        foreach (var (id, waited) in _askedBefore.SkipWhile(a => a.Room != room).Skip(1))
        {
            var later = now.State.Vessel.Facilities.Single(f => f.Id == id);
            ended += waited.Sum(Net);
            ended -= later.Standing.Sum(Net);
            if (later.Batch is { } batch)
            {
                var recipe = now.RecipeOf(now.State.Tasks.Task(batch.Job)!);
                var order = now.State.Orders.Owning(batch.Job);
                ended -= order is null ? batch.Lots * RoomSums.Takes(recipe, item) : 0;
                ended += now.SentElsewhere(order, item) ? 0 : Makes(recipe, batch.Lots);
            }
        }

        return ended;
    }

    /// <summary>
    /// A batch called this tick is no more than its line says, and for <c>min(need, n)</c> never
    /// more than the need takes, rounded up to a lot. The need is the largest of three: what it was before the tick;
    /// what it would be after it without this batch, since rooms asked earlier in the tick may ask for more; and that
    /// again as it was when this room was asked, since one asked later may load for part of what it waited for and wait
    /// no more (issue #119). And the task a program's batch was loaded for is gone whole, however little the load brought.
    /// </summary>
    private string? NoBatchPassesItsSize(RoomSums now)
    {
        foreach (var room in now.State.Vessel.Facilities)
        {
            if (room.Batch is not { } batch)
            {
                continue;
            }

            if (now.State.Orders.Owning(batch.Job) is not null || _jobsBefore.Any(j => j.Task.Id == batch.Job))
            {
                continue;
            }

            var recipe = ((Produce)now.State.Tasks.Task(batch.Job)!.Job).Schematic;
            if (room.Standing.Any(t => t.Recipe == recipe))
            {
                return $"{room.Id} has a batch and the task it was loaded for still standing";
            }

            var made = now.Catalog.Schematics.Get(recipe);
            var output = made.Output;
            var lines = now.StepsOf(room).OfType<SetJob>().Where(j => j.Product == output.Item).ToList();
            if (lines.Count == 0 || batch.Lots > lines.Max(l => now.Most(room, l.Size, made)))
            {
                return $"{room.Id} called {batch.Lots} lots of {output.Item}, which no line of its program asks for";
            }

            var need = Math.Max(
                _needsBefore.GetValueOrDefault((room.Id, output.Item)),
                now.AskedLessWhatThereIs(output.Item, room.Id) + batch.Lots * output.Quantity + Math.Max(0, EndedByRoomsAskedAfter(now, room.Id, output.Item)));
            if (lines.All(l => l.Size.Kind == SizeKind.UpToNeed) && (batch.Lots - 1) * output.Quantity >= need)
            {
                return $"{room.Id} called {batch.Lots} lots of {output.Item} for a need of {need}";
            }
        }

        return null;
    }
}
