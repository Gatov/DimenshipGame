using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// What the vessel still needs made (<c>docs/superpowers/specs/2026-12-18-facility-programs-design.md</c>,
/// Decision 5): what is asked for of an item, less what storage has free, less what is already being made or
/// on its way to storage. Two things ask. Unfinished orders' factory jobs ask for what <b>reactors</b> make.
/// A facility whose own program chose a job it cannot load for (<see cref="FacilityInstance.Waiting"/>) asks
/// for all its materials, whoever makes them, and that is how one facility's program sets another to work
/// without either naming the other.
/// <para>
/// An order's <b>factory parts</b> are never asked for here: the order planned a job for them already, and a
/// program answering that need as well would make them twice. For the same reason parts being made for an
/// order do not count as coming for anyone else.
/// </para>
/// <para>
/// Worked out from the orders and the storage each time it is asked and <b>never saved</b>. A total kept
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

    public Needs(ContentCatalog catalog, WorldState state, StorageMath storage)
    {
        _catalog = catalog;
        _state = state;
        _storage = storage;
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
    /// What the factory jobs of unfinished orders take of a reactor good, for runs no kit has been called for,
    /// and nothing of any other item. A held order's are left out until it is released, and whatever its rank
    /// an order counts in full. A called kit is out of storage's free stock already, so counting its run here
    /// would need it twice.
    /// </summary>
    private long TakenByOrders(ItemId item, out int orders)
    {
        var taken = 0L;
        orders = 0;
        if (!ReactorGoods.Contains(item))
        {
            return taken;
        }

        foreach (var order in _state.Orders.Ranked)
        {
            if (order.Held)
            {
                continue;
            }

            var before = taken;
            foreach (var job in RoomList.UnfinishedJobs(_state, order))
            {
                var schematic = _catalog.Schematics.Get(job.Produce.Schematic);
                if (schematic.RequiredFacilityType != FacilityType.Factory)
                {
                    continue;
                }

                var notCalled = RoomList.RunsLeft(job) - (job.RunActive || job.RunAwaitingDeposit ? 1 : 0)
                    - RoomList.KitsCalledNotStarted(_state, job);
                foreach (var input in schematic.Inputs)
                {
                    if (input.Item == item && notCalled > 0)
                    {
                        taken += notCalled * input.Quantity;
                    }
                }
            }

            if (taken > before)
            {
                orders++;
            }
        }

        return taken;
    }

    /// <summary>
    /// What the jobs facilities chose for themselves and could not load take of an item, all their batches of
    /// it. <paramref name="asking"/>'s own is left out (Decision 5): a lone factory stocking bulkheads would
    /// else choose Components because its bulkheads lack them, lose the reason by choosing them, and swap
    /// between the two at every tick.
    /// </summary>
    private long TakenByFacilities(ItemId item, ExecutorId? asking, CallTally? tally, out int facilities)
    {
        var taken = 0L;
        facilities = 0;
        foreach (var room in _state.Vessel.Facilities)
        {
            var chosen = tally is not null && tally.Waiting.TryGetValue(room.Id, out var forecast) ? forecast : room.Waiting;
            if (chosen is not { } waiting || room.Id == asking)
            {
                continue;
            }

            var before = taken;
            foreach (var input in _catalog.Schematics.Get(waiting.Recipe).Inputs)
            {
                taken += input.Item == item ? (long)waiting.Batches * input.Quantity : 0;
            }

            facilities += taken > before ? 1 : 0;
        }

        return taken;
    }

    /// <summary>
    /// What is already being made of an item, or on its way to storage: every room's batch at its runs not
    /// yet put down; returns and unloadings into storage, less what has landed; and what
    /// a room will send home, from its stock at the end of this tick and from cargo aboard as it lands. Each
    /// unit is in one of those places and no other: a run put down leaves the batch and enters the room's
    /// stock, sending it home moves it to a return, and landing moves it to storage.
    /// <para>
    /// For a reactor good that is whoever it is for, since orders ask for those here too. For anything else
    /// what belongs to an order is left out, as the order has spoken for it: all a room on an order's batch has,
    /// and so, while a call is being decided, all a room that would take one has.
    /// </para>
    /// </summary>
    public long Coming(ItemId item, CallTally? tally = null)
    {
        var whoever = ReactorGoods.Contains(item);
        var coming = 0L;
        foreach (var room in _state.Vessel.Facilities)
        {
            if (!room.Built || !EngineOrderWorld.IsRoom(_catalog.Facility(room.Archetype)!))
            {
                continue;
            }

            if (!whoever && (tally?.OnOrders.Contains(room.Id) == true
                || (room.Batch is { } spokenFor && _state.Orders.Owning(spokenFor.Job) is not null)))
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

            coming += _storage.SendingHome(room, item) + _storage.GoingHomeOnLanding(room, item);
        }

        foreach (var task in _state.Tasks.All)
        {
            if (!task.IsFinished
                && task.Purpose is HaulPurpose.Return or HaulPurpose.Unload
                && (whoever || task.ForOrder is null)
                && task.Script.Action is Transfer { Quantity: { } quantity } transfer
                && transfer.Item == item && transfer.To == _state.Vessel.Hold)
            {
                coming += Math.Max(0, quantity - task.MovedQuantity);
            }
        }

        return coming;
    }

    /// <summary>
    /// How much of an item has still to be made: what <paramref name="asking"/>'s program reads as
    /// <c>need</c>, or, with nobody asking, what the vessel needs. <paramref name="tally"/> is what the
    /// facilities and deliveries decided before this one would change; with none, the sums below count the
    /// batches and hauls there are.
    /// </summary>
    public long StillToMake(ItemId item, ExecutorId? asking, CallTally? tally = null)
    {
        var need = TakenByOrders(item, out _) + TakenByFacilities(item, asking, tally, out _)
            - _storage.Free(_state.Vessel.Hold, item) - Coming(item, tally);
        if (tally is not null)
        {
            need += tally.Spoken.GetValueOrDefault(item) - tally.Answered.GetValueOrDefault(item) - tally.Promised.GetValueOrDefault(item);
        }

        return Math.Max(0, need);
    }

    /// <summary>
    /// Writes into the tally what calling <paramref name="decision"/> would change for the rooms asked after:
    /// the stock its kits take and the room they are bound for, what it makes as <see cref="Coming"/> will count it,
    /// the runs an order no longer asks material for (a factory's alone, as <see cref="TakenByOrders"/> has it),
    /// whether an order has spoken for the room, and the waiting job it is left with. The call is decided by this, so
    /// a sum that differs from what its batches and hauls come to would have a later room call by a world that never is.
    /// What the room sends home needs no entry: a kit adds as much to what it still needs as to what is on its way in.
    /// </summary>
    public void Forecast(CallTally tally, FacilityInstance room, RoomDecision decision)
    {
        tally.Waiting[room.Id] = decision.Waiting;
        if (decision is not { Batches: > 0 and var batches, Recipe: { } recipe })
        {
            return;
        }

        if (decision.Ordered is not null)
        {
            tally.OnOrders.Add(room.Id);
        }

        foreach (var input in recipe.Inputs)
        {
            CallTally.Add(tally.Spoken, input.Item, (long)batches * input.Quantity);
            tally.Bind(room.LocalStorage, input.Item, (long)batches * input.Quantity);
            if (decision.Ordered is not null && recipe.RequiredFacilityType == FacilityType.Factory && ReactorGoods.Contains(input.Item))
            {
                CallTally.Add(tally.Answered, input.Item, (long)batches * input.Quantity);
            }
        }

        if (decision.Ordered is null || ReactorGoods.Contains(recipe.Output.Item))
        {
            CallTally.Add(tally.Promised, recipe.Output.Item, (long)batches * recipe.Output.Quantity);
        }
    }

    /// <summary>
    /// Every need as the snapshot carries it: each reactor good with something needed or coming, in
    /// <see cref="ReactorGoods"/>' order, then in the catalog's order every other item some facility waits for.
    /// </summary>
    public IReadOnlyList<NeedReading> All()
    {
        var all = new List<NeedReading>();
        foreach (var item in ReactorGoods.Concat(_catalog.Items.Select(i => i.Id).Except(ReactorGoods)))
        {
            var asked = TakenByOrders(item, out var orders) + TakenByFacilities(item, null, null, out var facilities);
            if (asked == 0 && !ReactorGoods.Contains(item))
            {
                continue;
            }

            var needed = Math.Max(0, asked - _storage.Free(_state.Vessel.Hold, item));
            var coming = Coming(item);
            if (needed > 0 || coming > 0)
            {
                all.Add(new NeedReading(item, needed, coming, orders, facilities));
            }
        }

        return all;
    }
}
