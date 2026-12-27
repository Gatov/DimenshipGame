using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// One job of an order as the order list shows it: its recipe, its room by label, how much of <paramref name="Product"/> is
/// made of what was asked, in milli-units, and whether its room is working on it now. Runs are not counted: three of four
/// says nothing of an order for 50 whose last run makes 2.
/// </summary>
public sealed record OrderJobRow(
    SchematicId Schematic, ItemId Product, ExecutorId Room, string RoomLabel, long Made, long Asked, bool Now)
{
    /// <summary>Whether its room still has some of it to make: a job made has left that room's queue.</summary>
    public bool Unfinished => Made < Asked;
}

/// <summary>
/// One unfinished order as the order list shows it (room programs spec, "What the player sees"): its
/// place in the rank (0 the top), the goal, how much of it is done, what it is doing in words, whether it is held, and its jobs makers first.
/// <para>
/// <paramref name="Done"/> is what has arrived where the order sends it, for an order whose goods leave
/// storage (a slot, or a bot's hangar), and otherwise what its last job has made, never more than the
/// goal. An order fully covered by storage when placed has no jobs and is complete at once, so it is
/// never listed here.
/// </para>
/// </summary>
public sealed record OrderRow(
    OrderId Id,
    int Place,
    ItemAmount Goal,
    long Done,
    string Status,
    bool Held,
    IReadOnlyList<OrderJobRow> Jobs)
{
    /// <summary>
    /// The label of the unbuilt slot the goods go to, whether they build it or prepare its space, or null for
    /// any other order. Two Launch Pads' orders carry one name, and bulkheads for a space read as bulkheads
    /// for stock, so without it a list of them cannot say which is which.
    /// </summary>
    public string? Slot { get; init; }

    /// <summary>
    /// What <see cref="Status"/> asks of the player, for a view that colours it. A view that looked for the word
    /// in the sentence would turn a waiting order green the day the sentence is reworded.
    /// </summary>
    public Tone Tone { get; init; }

    /// <summary>
    /// Why the order can be neither held nor cancelled now, or null when it can: the bot of a refit has left the hangar
    /// (<see cref="OrderReading.BotAway"/>). A card shows it beside HOLD and CANCEL ORDER, which it turns off.
    /// </summary>
    public string? Locked { get; init; }
}

/// <summary>
/// The unfinished orders in rank order, each with its jobs and what it is doing, projected from the
/// snapshot and thrown away (room programs spec, Decisions 1, 2 and 7). The inspector shows it, whole
/// with nothing selected and a facility's part of it (<see cref="At"/>) as its queue, and
/// <see cref="WaitText.Warnings"/> names orders by it (<see cref="NameOf"/>), so a warning's <c>BULKHEADS #1</c> is
/// the card the list shows as <c>#1 BULKHEADS</c>.
/// <para>
/// An order is named by its item and its place in the rank, not its id: the id is the kernel's and
/// grows with every order ever placed, while the place is the number on the list beside it. The cost
/// is that a re-rank renames an order, which is what the list then shows too.
/// </para>
/// </summary>
public static class OrderList
{
    /// <summary>Every unfinished order, top first.</summary>
    public static IReadOnlyList<OrderRow> For(WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);

        return Unfinished(snapshot).Select(o => Row(snapshot, catalog, o)).ToList();
    }

    /// <summary>The orders still to finish, top first.</summary>
    internal static IEnumerable<OrderReading> Unfinished(WorldSnapshot snapshot) =>
        snapshot.Orders.Where(o => o.State == OrderState.Active && o.Place >= 0).OrderBy(o => o.Place);

    /// <summary>
    /// The orders of <paramref name="rows"/> with a job still to finish in <paramref name="room"/>, in the
    /// order given: a facility's queue. An order whose work there is made has left it, though the order itself
    /// may go on elsewhere or still be on its way.
    /// </summary>
    public static IReadOnlyList<OrderRow> At(IReadOnlyList<OrderRow> rows, ExecutorId room)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return rows.Where(row => row.Jobs.Any(job => job.Room == room && job.Unfinished)).ToList();
    }

    /// <summary>
    /// Whether cancelling <paramref name="order"/> now would turn a run into Scrap, by the kernel's own rule
    /// (<c>SimulationEngine.ScrapRun</c>, Decision 9): a factory's run of one of the order's jobs being made
    /// in a room on its batch, on content that names a Scrap item. A reactor's run finishes, and so does a
    /// run already made and waiting to be put down, which the snapshot shows as a run with no work left. So does the run
    /// of a refit, whose order cannot be cancelled while its bot is in it.
    /// <para>
    /// The armed cancel once warned of Scrap for every order, including one no room had started, which
    /// taught the player to read past the one warning that matters (fix round 1, item 6). Each case is
    /// tested by cancelling through the kernel and comparing, so this cannot drift from the rule it reads.
    /// </para>
    /// </summary>
    public static bool CancelScrapsARun(WorldSnapshot snapshot, ContentCatalog catalog, OrderId order)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);

        if (catalog.Scrap is null || snapshot.Order(order) is not { BotAway: null } reading)
        {
            return false;
        }

        return snapshot.Executors.Any(e =>
            e.Type == FacilityType.Factory
            && e.Room is { Job: { } job }
            && e.CurrentTask == job
            && reading.Jobs.Any(j => j.Id == job)
            && e.RunOutput is not null
            && e.RunTicksRemaining > 0);
    }

    /// <summary>
    /// What cancelling <paramref name="order"/> now would cost, in words, or null when it costs nothing, which is
    /// most of the time: work not started is dropped and every material goes home. Null rather than a
    /// reassuring sentence, so a line under CONFIRM CANCEL always means something is lost.
    /// </summary>
    public static string? CancelCost(WorldSnapshot snapshot, ContentCatalog catalog, OrderId order) =>
        CancelScrapsARun(snapshot, catalog, order) ? "THE RUN BEING MADE BECOMES SCRAP" : null;

    /// <summary>
    /// An order's name in a sentence: <c>BULKHEADS #1</c>, its item's label for more than one and its place
    /// counted from 1, which are the two things its card leads with. A finished order, which has no place, reads <c>ORDER 12</c> by its id.
    /// </summary>
    public static string NameOf(WorldSnapshot snapshot, ContentCatalog catalog, OrderId id)
    {
        var order = snapshot.Order(id);
        if (order is null || order.Place < 0)
        {
            return $"ORDER {id}";
        }

        var label = catalog.Item(order.Goal.Item) is { } item ? WaitText.Plural(item) : order.Goal.Item.Value.ToUpperInvariant();
        return $"{label} #{order.Place + 1}";
    }

    private static OrderRow Row(WorldSnapshot snapshot, ContentCatalog catalog, OrderReading order)
    {
        var jobs = order.Jobs
            .Select(job =>
            {
                var lot = JobRecipe.Of(catalog, job.Work).Output;
                return new OrderJobRow(
                    job.Schematic,
                    lot.Item,
                    job.Room,
                    snapshot.LabelOf(job.Room),
                    job.Made * lot.Quantity,
                    job.Lots * lot.Quantity,
                    IsNow(snapshot, job));
            })
            .ToList();
        var (status, tone) = Status(snapshot, catalog, order, jobs);

        return new OrderRow(
            order.Id,
            order.Place,
            order.Goal,
            Done(snapshot, catalog, order),
            status,
            order.Held,
            jobs)
        {
            Slot = SlotOf(snapshot, order)?.Label,
            Tone = tone,
            Locked = order.BotAway is { } away && snapshot.Bots.FirstOrDefault(b => b.Id == away) is { } bot
                ? $"{bot.Name} HAS LEFT FOR ITS REFIT"
                : null,
        };
    }

    /// <summary>Whether the job's room is on it: its batch is for it, or it is its first job.</summary>
    private static bool IsNow(WorldSnapshot snapshot, JobState job) =>
        job.Made < job.Lots && snapshot.Executor(job.Room)?.Room?.Job == job.Id;

    private static long Done(WorldSnapshot snapshot, ContentCatalog catalog, OrderReading order)
    {
        if (LeavesStorage(snapshot, catalog, order))
        {
            return order.Delivered;
        }

        if (order.Jobs.Count == 0)
        {
            return 0;
        }

        var last = order.Jobs[^1];
        var output = JobRecipe.Of(catalog, last.Work).Output;
        var made = output.Item == order.Goal.Item ? last.Made * output.Quantity : 0;
        return Math.Min(made, order.Goal.Quantity);
    }

    /// <summary>Goods bound for a slot, or a bot, whose order counts arrivals where they were sent.</summary>
    private static bool LeavesStorage(WorldSnapshot snapshot, ContentCatalog catalog, OrderReading order) =>
        order.AssemblyTarget is not null
        || (order.Destination is { } to && to != snapshot.Hold)
        || catalog.Item(order.Goal.Item) is { Bot: true };

    /// <summary>
    /// What the order is doing: <c>HELD</c>; <c>WAITING: PREPARE THIS SPACE FIRST</c> when it goes to a
    /// slot whose space is bare, which nobody is preparing and no line reaches until someone does
    /// (random play's finding 6: the order sat ranked with nothing saying why); <c>MAKING</c> while a
    /// room works on one of its jobs; once its jobs are made and not all its goods have arrived where it
    /// sends them, <c>DELIVERING</c> while they are moving (the kernel's <see cref="OrderReading.Delivering"/>:
    /// a delivery of it under way, or free stock in the hold for it by the call's own order; a bot always,
    /// which goes to its hangar as its room's return), and otherwise <see cref="WaitText.Undelivered"/>,
    /// <c>WAITING: NONE IN STORAGE</c> and whether help is coming; <c>WAITING: ORDERS NEED THE REACTOR
    /// FIRST</c> for a stock order whose reactor is making what orders need; and <c>WAITING</c> otherwise,
    /// whose cause each room's own line names.
    /// <para>
    /// It read DELIVERING for every order whose jobs were made, so two slot orders planned on one stock, a
    /// higher delivery taking it, or the goods ejected left an order reading DELIVERING for ever with
    /// nothing moving and nothing coming (final fix wave, item 1).
    /// </para>
    /// <para>
    /// The tone is chosen by the branch that chose the words. A wait whose cause a room's own line names has the tone
    /// that room gives it (<see cref="WaitTone"/>); every other one lasts until the player or another order does something.
    /// </para>
    /// </summary>
    private static (string Words, Tone Tone) Status(WorldSnapshot snapshot, ContentCatalog catalog, OrderReading order, IReadOnlyList<OrderJobRow> jobs)
    {
        if (order.Held)
        {
            return ("HELD", Tone.Routine);
        }

        if (SlotOf(snapshot, order) is { Space.State: SpaceState.Bare })
        {
            return ("WAITING: PREPARE THIS SPACE FIRST", Tone.Attention);
        }

        if (jobs.Any(j => j.Now && snapshot.Executor(j.Room)?.Room?.Wait == RoomWait.None))
        {
            return ("MAKING", Tone.Good);
        }

        if (jobs.All(j => !j.Unfinished) && order.Delivered < order.Goal.Quantity
            && (order.AssemblyTarget is not null || (order.Destination is { } to && to != snapshot.Hold)))
        {
            return order.Delivering || catalog.Item(order.Goal.Item) is { Bot: true }
                ? ("DELIVERING", Tone.Good)
                : (WaitText.Undelivered(order, catalog), Tone.Attention);
        }

        // Before the reactor's, because this one never ends by itself. A job already under way is finished, line or not.
        if (jobs.Where(j => j.Unfinished && !j.Now).Select(j => WaitText.TakesNoOrderedWork(snapshot, j.Room)).FirstOrDefault(why => why is not null) is { } never)
        {
            return ($"WAITING: {never}", Tone.Attention);
        }

        var words = jobs.Any(j => j.Unfinished && NeedsComeFirst(snapshot, j)) ? "WAITING: ORDERS NEED THE REACTOR FIRST" : "WAITING";
        return (words, WaitTone(snapshot, jobs));
    }

    /// <summary>
    /// The tone of an order waiting on its rooms: routine while one of them is working or on a step that ends by itself,
    /// since the order then moves on with no one doing anything, whether the room is on this order's job or on the
    /// one ahead of it. Only the rooms on its jobs now are asked while there are any: a room it has not come to may be busy
    /// with another order for ever, and that moves nothing here. Never a fault: the storage or room that is full says so itself.
    /// </summary>
    private static Tone WaitTone(WorldSnapshot snapshot, IReadOnlyList<OrderJobRow> jobs)
    {
        var asked = jobs.Any(j => j.Now) ? jobs.Where(j => j.Now) : jobs.Where(j => j.Unfinished);
        return asked.Any(j => snapshot.Executor(j.Room) is not null
                && ExecutorCondition.For(snapshot, j.Room).Tone is Tone.Good or Tone.Routine)
            ? Tone.Routine
            : Tone.Attention;
    }

    /// <summary>
    /// Whether a stock order's reactor is busy with what orders need (reactor program spec, Decisions 3 and
    /// 5): its batch is no order's, or its program has come to something other than ordered stock. Without it
    /// the order at the top of the list read WAITING while its reactor worked on something no list names.
    /// </summary>
    private static bool NeedsComeFirst(WorldSnapshot snapshot, OrderJobRow job) =>
        snapshot.Executor(job.Room) is { Type: FacilityType.MatterReactor, Room: { } room }
        && (room.Job is { } on
            ? snapshot.Owning(on) is null
            : room.Recipe is not null || room.AnyOf.Count > 0);

    /// <summary>The unbuilt slot an order sends its goods to, or null.</summary>
    private static ExecutorState? SlotOf(WorldSnapshot snapshot, OrderReading order)
    {
        if (order.AssemblyTarget is { } target)
        {
            return snapshot.Executor(target) is { Built: false } slot ? slot : null;
        }

        return order.Destination is { } to
            ? snapshot.Executors.FirstOrDefault(e => !e.Built && e.LocalStorage == to)
            : null;
    }
}
