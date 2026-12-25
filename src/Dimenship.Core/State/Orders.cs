using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.State;

/// <summary>
/// Where an order stands (room programs spec, Decisions 2 and 9). Saved by name and appended to,
/// never inserted into, like every enum a save names.
/// </summary>
public enum OrderState
{
    /// <summary>Placed and not yet finished: ranked, its rooms work on its jobs, held or not.</summary>
    Active,

    /// <summary>Its jobs are done and its goods are where it sent them.</summary>
    Complete,

    /// <summary>Cancelled by the player (Decision 9). It is never edited, so cancelling is how one is changed.</summary>
    Cancelled,
}

/// <summary>
/// An order the player approved: a goal, where it goes, and the jobs that make it, each a
/// <see cref="Production.TaskInstance"/> whose room never changes (room programs spec, Decisions 1 to
/// 3 and 7). It replaced the old committed plan, which went with the old rules (room programs plan,
/// Task 12).
/// <para>
/// <b>An order is never edited</b> (Decision 9, the owner): its goal, its jobs and their rooms are
/// fixed when it is placed, so everything here but its state, its hold and what it has delivered is
/// init-only. A player who planned badly cancels and orders again, and an order that could be amended
/// in place would be the convenience the owner chose against.
/// </para>
/// <para>
/// Its rank is not here: it is its place in <see cref="OrderBook.Ranked"/>, the one strict list every
/// room reads (Decision 2). A rank number stored on each order would be a second answer that a re-rank
/// could leave disagreeing with the list.
/// </para>
/// </summary>
public sealed class Order
{
    public required OrderId Id { get; init; }

    /// <summary>What the player asked for, and how much. The plan's request, kept whole.</summary>
    public required ItemAmount Goal { get; init; }

    /// <summary>Where the goods go when it is not storage (a slot's buffer, Decision 7); null for storage.</summary>
    public StorageId? Destination { get; init; }

    /// <summary>The slot a construction unit is for, or null.</summary>
    public ExecutorId? AssemblyTarget { get; init; }

    public required long PlacedAtTick { get; init; }

    /// <summary>
    /// Its jobs, makers first, as planned: whatever a job needs is made by a job above it. Each is a
    /// <c>Produce</c> task with a run count, in the task registry and in no executor's queue, so the old
    /// rules, which work only on queues, never run one.
    /// </summary>
    public required IReadOnlyList<TaskId> Jobs { get; init; }

    public OrderState State { get; internal set; }

    /// <summary>
    /// A held order is passed over (Decision 2): a run in progress finishes, and the rest of its batch
    /// goes back. It still counts on stock (<c>IOrderWorld.CountedOn</c>) and still holds its rank, or
    /// every pause would read as stock nobody needs and as a place the order has given up.
    /// </summary>
    public bool Held { get; internal set; }

    /// <summary>
    /// How much of the goal has arrived where it was sent, for an order whose goods leave storage
    /// (a slot, Decision 7; the hangar, for a bot). A storage order's goods are already home when they
    /// are made, and this stays as it was placed.
    /// </summary>
    public long Delivered { get; internal set; }

    public bool IsFinished => State != OrderState.Active;
}

/// <summary>
/// Every order, and the one ranked list of the unfinished ones (room programs spec, Decision 2):
/// <c>WorldState.Orders</c>.
/// <para>
/// <b>One strict list replaces priority levels.</b> A room works on the first unfinished job in its
/// list, ordered by the order's rank and then the job's place in its order, so every room reads the
/// rank from here and two rooms can never disagree about which order comes first. A new order joins
/// at the bottom; only <see cref="Rank"/> moves one.
/// </para>
/// <para>
/// <b>A job is forgotten only with its order.</b> Finished orders are kept, in placing order, up to
/// <see cref="FinishedCapacity"/>, and an order dropped past that is handed back to the engine, which
/// forgets its jobs from the task registry then and never before. Retiring jobs into the registry's
/// window as they finished would let six hundred hauls and jobs of other orders push the first job of
/// a long order out of memory while the order still needs it read. Hauls never enter that window at
/// all: they are forgotten as soon as they finish.
/// </para>
/// </summary>
public sealed class OrderBook
{
    /// <summary>How many finished orders are kept, beside every unfinished one.</summary>
    public const int FinishedCapacity = 128;

    private readonly List<Order> _all = new();
    private readonly List<Order> _ranked = new();
    private readonly Dictionary<OrderId, Order> _byId = new();

    /// <summary>Job to order, rebuilt whenever an order is placed or restored and never saved.</summary>
    private readonly Dictionary<TaskId, Order> _owners = new();

    public long NextOrderId { get; set; }

    /// <summary>The unfinished orders, top first: the rank every room reads.</summary>
    public IReadOnlyList<Order> Ranked => _ranked;

    /// <summary>Every order kept, in placing order: the unfinished ones and the last finished.</summary>
    public IReadOnlyList<Order> All => _all;

    public OrderId Mint() => new(++NextOrderId);

    public Order? Find(OrderId id) => _byId.GetValueOrDefault(id);

    /// <summary>The order a job belongs to, or null for any other task (a haul, a plan's task, one queued by hand).</summary>
    public Order? Owning(TaskId job) => _owners.GetValueOrDefault(job);

    /// <summary>Adds a new order at the bottom of the rank.</summary>
    internal void Place(Order order)
    {
        Index(order);
        _all.Add(order);
        if (!order.IsFinished)
        {
            _ranked.Add(order);
        }
    }

    /// <summary>
    /// Moves one unfinished order to <paramref name="place"/> (0 is the top) and keeps every other
    /// order in its order. The caller has checked the order is ranked and the place is inside the list.
    /// </summary>
    internal void Rank(Order order, int place)
    {
        _ranked.Remove(order);
        _ranked.Insert(place, order);
    }

    /// <summary>
    /// Finishes an order: it leaves the rank, and if more than <see cref="FinishedCapacity"/> finished
    /// orders are now kept, the earliest placed of them that <paramref name="mayDrop"/> lets go are
    /// dropped. The dropped orders are returned so the engine can forget their jobs.
    /// <para>
    /// The engine lets go of no order a haul still names: a cancelled order's goods may still be on
    /// their way home, and a save naming an order the book has dropped is refused at load. Such an
    /// order is kept past the capacity, and the next order to finish drops it once nothing names it.
    /// </para>
    /// </summary>
    internal IReadOnlyList<Order> Finish(Order order, OrderState state, Func<Order, bool> mayDrop)
    {
        order.State = state;
        _ranked.Remove(order);

        var finished = _all.Count(o => o.IsFinished);
        var dropped = new List<Order>();
        for (var i = 0; i < _all.Count && finished > FinishedCapacity;)
        {
            if (!_all[i].IsFinished || !mayDrop(_all[i]))
            {
                i++;
                continue;
            }

            var gone = _all[i];
            _all.RemoveAt(i);
            _byId.Remove(gone.Id);
            foreach (var job in gone.Jobs)
            {
                _owners.Remove(job);
            }

            dropped.Add(gone);
            finished--;
        }

        return dropped;
    }

    /// <summary>
    /// Rebuilds the book from a save: every order in placing order, then the rank. The caller has
    /// checked that the rank lists each unfinished order exactly once and nothing else.
    /// </summary>
    internal void Restore(IEnumerable<Order> all, IEnumerable<OrderId> ranked)
    {
        foreach (var order in all)
        {
            Index(order);
            _all.Add(order);
        }

        foreach (var id in ranked)
        {
            _ranked.Add(_byId[id]);
        }
    }

    private void Index(Order order)
    {
        _byId[order.Id] = order;
        foreach (var job in order.Jobs)
        {
            _owners[job] = order;
        }
    }
}

/// <summary>
/// A task a line of a facility's program made (tasks book their material spec, Decisions 1 and 5): so many batches of a
/// recipe that nothing has been loaded for yet, and never an order's. A line whose source is not known makes none, since
/// what it would take is not known.
/// <para>
/// State and saved, because what it lacks is a need another facility works to: one asked earlier in the next
/// tick reads it before this one's program has run again, and a load that dropped it would let the other start
/// something else. It is <b>not</b> a batch: no call has been made for it, and the program's next run keeps it or lets it
/// go, so it never outlives its reason by more than the batch in hand.
/// </para>
/// </summary>
public sealed record ProgramTask(SchematicId Recipe, int Batches);

/// <summary>
/// What a room has called and is making (room programs spec, Decision 4): the job, the kits called,
/// and the runs started from them. A room has at most one; no batch, and no scrap waiting to be put
/// down, is what <c>room is empty</c> reads.
/// <para>
/// State and saved, because the kits called decide what the room still needs and sends home, and a
/// batch rebuilt from the stock in the room after a load would not know which kits were this job's.
/// </para>
/// </summary>
public sealed class Batch
{
    /// <summary>The job the kits were called for. A batch is never for two jobs.</summary>
    public required TaskId Job { get; init; }

    /// <summary>Whole kits called, one run's inputs each. A hold or cancel drops it to <see cref="Started"/>.</summary>
    public required int Kits { get; set; }

    /// <summary>Runs started from these kits, the one in progress included.</summary>
    public int Started { get; set; }
}
