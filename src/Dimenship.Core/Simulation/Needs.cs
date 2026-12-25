using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// What the vessel still needs made (tasks book their material spec, Decision 3): what every task lacks of an item once
/// storage has been handed out (<see cref="Bookings"/>), less what is already being made or on its way to storage. Orders
/// and the tasks facilities' programs made ask alike, and for everything they take, whoever makes it. That is how one
/// facility's program sets another to work without either naming the other.
/// <para>
/// Worked out from the tasks and the storage each time it is asked and <b>never saved</b>. A total kept
/// beside the orders would have to be corrected by every cancel, hold, eject and load, and the first one
/// missed would leave a reactor making metal nobody wants, or none while a factory waits for it.
/// </para>
/// <para>
/// Built over the catalog, the state and the storage math and never handed the engine, as its other
/// collaborators are, so the call, the reading after a command and the snapshot all ask one sum.
/// </para>
/// </summary>
internal sealed class Needs
{
    private readonly ContentCatalog _catalog;
    private readonly WorldState _state;
    private readonly StorageMath _storage;
    private readonly Bookings _bookings;

    public Needs(ContentCatalog catalog, WorldState state, StorageMath storage, Bookings bookings)
    {
        _catalog = catalog;
        _state = state;
        _storage = storage;
        _bookings = bookings;
        ReactorGoods = catalog.Items.Select(i => i.Id).Where(i => IsReactorGood(catalog, i)).ToList();
    }

    /// <summary>
    /// The items a reactor makes without being asked by name, in the catalog's item order. A recipe only
    /// the player may ask for (recycling Scrap) does not make its output one by itself.
    /// </summary>
    public IReadOnlyList<ItemId> ReactorGoods { get; }

    private static bool IsReactorGood(ContentCatalog catalog, ItemId item) =>
        catalog.Schematics.ForOutput(item).Any(s => !s.ByRequestOnly && s.RequiredFacilityType == FacilityType.MatterReactor);

    /// <summary>
    /// What is already being made of an item, or on its way to storage: every room's batch at its runs not
    /// yet put down; returns and unloadings into storage, less what has landed; and what
    /// a room will send home, from its stock at the end of this tick and from cargo aboard as it lands. Each
    /// unit is in one of those places and no other: a run put down leaves the batch and enters the room's
    /// stock, sending it home moves it to a return, and landing moves it to storage.
    /// <para>
    /// It counts whoever it is made for, except <b>the goods of an order that leave storage</b> for a slot or the hangar
    /// (<see cref="SpokenFor"/>): a unit bound for a slot answers nobody else's lack. An order's runs count only once they
    /// are loaded. Components queued under the Bulkheads that wait for them are never reached, since a facility does not
    /// skip its first task, and counted here they would stop every program from making any.
    /// </para>
    /// <para>
    /// A task a program made counts before it starts, or two facilities with a line for one need would both make it.
    /// <paramref name="asking"/>'s own does not: the line that made it would read no need at the next cycle, the task would
    /// go, and the two would swap for ever.
    /// </para>
    /// <para>
    /// A batch <paramref name="tally"/> says is about to be called counts as one that is there.
    /// </para>
    /// </summary>
    public long Coming(ItemId item, ExecutorId? asking = null, CallTally? tally = null)
    {
        var coming = 0L;
        foreach (var room in _state.Vessel.Facilities)
        {
            if (!room.Built || !EngineOrderWorld.IsRoom(_catalog.Facility(room.Archetype)!))
            {
                continue;
            }

            if (room.Id != asking)
            {
                foreach (var task in Bookings.StandingOf(room, tally, null))
                {
                    var output = _catalog.Schematics.Get(task.Recipe).Output;
                    coming += output.Item == item ? (long)task.Batches * output.Quantity : 0;
                }
            }

            var decided = tally?.Of(room.Id);
            if ((decided is { Batches: > 0, Ordered: { } ordered } && SpokenFor(_state.Orders.Owning(ordered.Id), item))
                || (room.Batch is { } called && SpokenFor(_state.Orders.Owning(called.Job), item)))
            {
                continue;
            }

            if (room.Batch is { } batch && _state.Tasks.Task(batch.Job) is { } job
                && _catalog.Schematics.Get(job.Produce.Schematic) is { } making
                && making.Output.Item == item)
            {
                var inHand = room.Current == job.Id && (job.RunActive || job.RunAwaitingDeposit) ? 1 : 0;
                coming += (long)(batch.Kits - batch.Started + inHand) * making.Output.Quantity;
            }

            if (decided is { Batches: > 0, Recipe.Output: var made } && made.Item == item)
            {
                coming += (long)decided.Batches * made.Quantity;
            }

            coming += _storage.SendingHome(room, item) + _storage.GoingHomeOnLanding(room, item);
        }

        foreach (var task in _state.Tasks.All)
        {
            if (!task.IsFinished
                && task.Purpose is HaulPurpose.Return or HaulPurpose.Unload
                && !(task.ForOrder is { } order && SpokenFor(_state.Orders.Find(order), item))
                && task.Script.Action is Transfer { Quantity: { } quantity } transfer
                && transfer.Item == item && transfer.To == _state.Vessel.Hold)
            {
                coming += Math.Max(0, quantity - task.MovedQuantity);
            }
        }

        return coming;
    }

    /// <summary>
    /// Whether an item is what an unfinished order sends on from storage. What else its room sends home, such as a kit a
    /// hold cut, is anybody's.
    /// </summary>
    private bool SpokenFor(Order? order, ItemId item) =>
        order is { IsFinished: false } && order.Goal.Item == item && _storage.LeavesStorage(order);

    /// <summary>
    /// How much of an item has still to be made: what <paramref name="asking"/>'s program reads as <c>need</c>, or, with nobody asking, what the
    /// vessel needs. <paramref name="tally"/> is what the facilities and deliveries decided before this one would change;
    /// with none, the sums count the batches and hauls there are. <paramref name="handout"/> is the walk already made for
    /// the one deciding, whose tasks this cycle are not in the state yet.
    /// </summary>
    public long StillToMake(ItemId item, ExecutorId? asking, CallTally? tally = null, Handout? handout = null)
    {
        var lacked = (handout ?? _bookings.Walk(tally)).Lacked(item);
        return lacked == 0 ? 0 : Math.Max(0, lacked - Coming(item, asking, tally));
    }

    /// <summary>
    /// Every need as the snapshot carries it: each item some task lacks or that is coming, the reactor goods first in
    /// <see cref="ReactorGoods"/>' order and then the rest in the catalog's. The hand-out is the snapshot's own, so what it
    /// says is needed and what it says each task lacks are one walk.
    /// </summary>
    public IReadOnlyList<NeedReading> All(Handout? asked = null)
    {
        var handout = asked ?? _bookings.Walk();
        var all = new List<NeedReading>();
        foreach (var item in ReactorGoods.Concat(_catalog.Items.Select(i => i.Id).Except(ReactorGoods)))
        {
            var lacking = handout.Tasks.Where(t => t.Lacks(item) > 0).ToList();
            var coming = Coming(item);
            if (lacking.Count > 0 || coming > 0)
            {
                all.Add(new NeedReading(item, handout.Lacked(item), coming,
                    lacking.Count(t => !t.ByProgram), lacking.Where(t => t.ByProgram).Select(t => t.Room).Distinct().Count()));
            }
        }

        return all;
    }
}
