using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// One task as the hand-out met it (tasks book their material spec, Decision 2): the runs nothing has been called for
/// yet, and what was set aside for them, an entry an input of the recipe in the recipe's order.
/// <paramref name="Order"/> and <paramref name="Job"/> are null for a task a facility's program made.
/// </summary>
internal sealed record TaskBooking(
    ExecutorId Room, SchematicDefinition Recipe, long Runs, Order? Order, TaskInstance? Job, IReadOnlyList<ItemAmount> Inputs)
{
    public bool ByProgram => Order is null;

    /// <summary>What was set aside of an item; 0 for one it does not take.</summary>
    public long Handed(ItemId item)
    {
        var handed = 0L;
        foreach (var input in Inputs)
        {
            handed += input.Item == item ? input.Quantity : 0;
        }

        return handed;
    }

    /// <summary>What it asks for of an item and was not handed; 0 for an item it does not take.</summary>
    public long Lacks(ItemId item)
    {
        var lacks = 0L;
        for (var i = 0; i < Recipe.Inputs.Count; i++)
        {
            if (Recipe.Inputs[i].Item == item)
            {
                lacks = Bookings.Sum(lacks, Bookings.Times(Runs, Recipe.Inputs[i].Quantity) - Inputs[i].Quantity);
            }
        }

        return lacks;
    }

    /// <summary>The whole runs that what it was handed pays for: what a load may bring now.</summary>
    public long RunsCovered
    {
        get
        {
            var covered = Runs;
            for (var i = 0; i < Recipe.Inputs.Count; i++)
            {
                covered = Math.Min(covered, Inputs[i].Quantity / Recipe.Inputs[i].Quantity);
            }

            return covered;
        }
    }
}

/// <summary>
/// One hand-out of storage's stock: every task that asks for something, in the order they get material, and what is left.
/// Made for one question and thrown away, since the next call or landing makes it wrong.
/// </summary>
internal sealed class Handout(IReadOnlyList<TaskBooking> tasks, Func<ItemId, long> left)
{
    public IReadOnlyList<TaskBooking> Tasks => tasks;

    /// <summary>What every task together lacks of an item.</summary>
    public long Lacked(ItemId item)
    {
        var lacked = 0L;
        foreach (var task in tasks)
        {
            lacked = Bookings.Sum(lacked, task.Lacks(item));
        }

        return lacked;
    }

    /// <summary>Stock no task was handed: what a new order at the bottom of the ranking would be.</summary>
    public long Unbooked(ItemId item) => left(item);

    /// <summary>What was set aside for an order's job, or null when it asks for nothing.</summary>
    public TaskBooking? Of(TaskInstance job)
    {
        foreach (var task in tasks)
        {
            if (task.Job == job)
            {
                return task;
            }
        }

        return null;
    }

    /// <summary>What was set aside for a task a facility's program made, or null when it has none of that recipe.</summary>
    public TaskBooking? Of(ExecutorId room, SchematicId recipe)
    {
        foreach (var task in tasks)
        {
            if (task.ByProgram && task.Room == room && task.Recipe.Id == recipe)
            {
                return task;
            }
        }

        return null;
    }
}

/// <summary>
/// Who gets which stock (tasks book their material spec, Decision 2): what is in the main storage and taken by no call or
/// delivery is handed to the tasks from the top of the one ranking down, each getting what it asks for while there is any.
/// <para>
/// <b>Nothing of it is saved.</b> It is worked out from the tasks, the ranking and the stock each time it is asked, so
/// stock that lands goes to the topmost task lacking it, and a cancel, a hold, an eject or an UP needs no code to put a
/// booking right. A ledger of booked amounts was rejected for that reason: every load, cancel and landing would have to
/// settle it, and the first one missed would hold stock for a task that is gone.
/// </para>
/// <para>
/// <b>A program's task comes just before the first task that lacks what it makes</b>, and its own makers before it. After
/// the orders, it would find the metal its order waits to use already booked by that order. One whose product nobody lacks
/// comes after every order.
/// </para>
/// <para>
/// Built over the catalog, the state and the storage math and never handed the engine, as <see cref="Needs"/> is. The
/// main storage is the only one it hands out: nothing else is supply (every input comes through it).
/// </para>
/// </summary>
internal sealed class Bookings(ContentCatalog catalog, WorldState state, StorageMath storages)
{
    /// <summary>A task that asks for material, before anything is handed to it.</summary>
    private sealed record Asking(ExecutorId Room, SchematicDefinition Recipe, long Runs, Order? Order, TaskInstance? Job);

    /// <summary>
    /// Hands the stock out. <paramref name="tally"/> is what the rooms and deliveries decided before this question would
    /// take and make. <paramref name="standing"/> is the tasks one room's program has made so far this cycle, in place of
    /// the ones it had: its lines above are what it is asking beside, and those below may not keep theirs.
    /// </summary>
    public Handout Walk(CallTally? tally = null, (ExecutorId Room, IReadOnlyList<ProgramTask> Tasks)? standing = null)
    {
        var stock = new Dictionary<ItemId, long>();
        var made = StandingTasks(tally, standing);
        var placed = new bool[made.Count];
        var tasks = new List<TaskBooking>();

        foreach (var order in state.Orders.Ranked)
        {
            if (order.Held)
            {
                continue;
            }

            foreach (var job in RoomList.UnfinishedJobs(state, order))
            {
                var runs = NotCalled(job, tally);
                if (runs > 0)
                {
                    Visit(new Asking(job.ExecutorId, catalog.Schematics.Get(job.Produce.Schematic), runs, order, job));
                }
            }
        }

        for (var i = 0; i < made.Count; i++)
        {
            if (!placed[i])
            {
                placed[i] = true;
                Visit(made[i]);
            }
        }

        return new Handout(tasks, Left);

        long Left(ItemId item)
        {
            if (!stock.TryGetValue(item, out var left))
            {
                stock[item] = left = Math.Max(0, storages.Free(state.Vessel.Hold, item) - (tally?.Taken(item) ?? 0));
            }

            return left;
        }

        // The makers of what it lacks, then the task itself. Looked for again after each maker: one may take stock the task
        // would have had, and what it then lacks has a maker too. Each maker is placed once, so recipes that go round end.
        void Visit(Asking task)
        {
            while (MakerOfWhatItLacks(task) is { } maker)
            {
                placed[maker] = true;
                Visit(made[maker]);
            }

            var handed = new ItemAmount[task.Recipe.Inputs.Count];
            for (var i = 0; i < handed.Length; i++)
            {
                var input = task.Recipe.Inputs[i];
                var left = Left(input.Item);
                var gets = Math.Min(Times(task.Runs, input.Quantity), left);
                handed[i] = new ItemAmount(input.Item, gets);
                stock[input.Item] = left - gets;
            }

            tasks.Add(new TaskBooking(task.Room, task.Recipe, task.Runs, task.Order, task.Job, handed));
        }

        int? MakerOfWhatItLacks(Asking task)
        {
            foreach (var input in task.Recipe.Inputs)
            {
                if (Times(task.Runs, input.Quantity) <= Left(input.Item))
                {
                    continue;
                }

                for (var i = 0; i < made.Count; i++)
                {
                    if (!placed[i] && made[i].Recipe.Output.Item == input.Item)
                    {
                        return i;
                    }
                }
            }

            return null;
        }
    }

    /// <summary>Every facility's standing tasks, in declaration order and then the order its lines made them.</summary>
    private List<Asking> StandingTasks(CallTally? tally, (ExecutorId Room, IReadOnlyList<ProgramTask> Tasks)? standing)
    {
        var made = new List<Asking>();
        foreach (var room in state.Vessel.Facilities)
        {
            if (!room.Built)
            {
                continue;
            }

            foreach (var task in StandingOf(room, tally, standing))
            {
                made.Add(new Asking(room.Id, catalog.Schematics.Get(task.Recipe), task.Batches, null, null));
            }
        }

        return made;
    }

    /// <summary>The tasks a facility's program has standing, as a question asked in the middle of a call must see them.</summary>
    public static IReadOnlyList<ProgramTask> StandingOf(
        FacilityInstance room, CallTally? tally, (ExecutorId Room, IReadOnlyList<ProgramTask> Tasks)? standing) =>
        standing is { } kept && kept.Room == room.Id ? kept.Tasks : tally?.StandingOf(room.Id) ?? room.Standing;

    /// <summary>
    /// An order's runs no kit has been called for. A called kit is out of storage's free stock already, so asking for its
    /// run here would need it twice, and so is one <paramref name="tally"/> says is about to be called.
    /// </summary>
    private long NotCalled(TaskInstance job, CallTally? tally) =>
        RoomList.RunsLeft(job) - (job.RunActive || job.RunAwaitingDeposit ? 1 : 0)
        - RoomList.KitsCalledNotStarted(state, job)
        - (tally?.Of(job.ExecutorId) is { } decided && decided.Ordered == job ? decided.Batches : 0);

    /// <summary>
    /// Runs times a quantity, capped at the largest amount there is. An order may be for any number of runs, and a product
    /// that wrapped would ask for less than nothing and hand the task stock it never gives back.
    /// </summary>
    public static long Times(long runs, long quantity)
    {
        var asked = (Int128)runs * quantity;
        return asked > long.MaxValue ? long.MaxValue : (long)asked;
    }

    /// <summary>Two amounts of nothing or more together, capped as <see cref="Times"/> is.</summary>
    public static long Sum(long one, long other) => one > long.MaxValue - other ? long.MaxValue : one + other;
}
