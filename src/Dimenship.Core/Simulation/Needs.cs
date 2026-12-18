using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// What every order together still needs a reactor to make
/// (<c>docs/superpowers/specs/2026-12-18-reactor-program-design.md</c>, Decision 2): what unfinished orders'
/// factory jobs still take of an item, less what storage has free, less what is already being made or on its
/// way to storage.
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
        catalog.Schematics.All.Any(s =>
            s.Output.Item == item && !s.ByRequestOnly && s.RequiredFacilityType == FacilityType.MatterReactor);

    /// <summary>
    /// What the factory jobs of unfinished orders take of an item, for runs no kit has been called for. A
    /// held order's are left out until it is released, and whatever its rank an order counts in full. A
    /// called kit is out of storage's free stock already, so counting its run here would need it twice.
    /// </summary>
    public long Taken(ItemId item) => TakenBy(item, out _);

    private long TakenBy(ItemId item, out int orders)
    {
        var taken = 0L;
        orders = 0;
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
    /// What is already being made of an item, or on its way to storage: every reactor's batch, whoever it is
    /// for, at its runs not yet put down; returns and unloadings into storage, less what has landed; and what
    /// a room will send home, from its stock at the end of this tick and from cargo aboard as it lands. Each
    /// unit is in one of those places and no other: a run put down leaves the batch and enters the room's
    /// stock, sending it home moves it to a return, and landing moves it to storage.
    /// </summary>
    public long Coming(ItemId item)
    {
        var coming = 0L;
        foreach (var room in _state.Vessel.Facilities)
        {
            if (!room.Built || !EngineOrderWorld.IsRoom(_catalog.Facility(room.Archetype)!))
            {
                continue;
            }

            if (room.Batch is { } batch && _state.Tasks.Task(batch.Job) is { } job
                && _catalog.Schematics.Get(job.Produce.Schematic) is { RequiredFacilityType: FacilityType.MatterReactor } making
                && making.Output.Item == item)
            {
                var inHand = room.Current == job.Id && (job.RunActive || job.RunAwaitingDeposit) ? 1 : 0;
                coming += (long)(batch.Kits - batch.Started + inHand) * making.Output.Quantity;
            }

            foreach (var sending in _storage.SendingHome(room))
            {
                coming += sending.Item == item ? sending.Quantity : 0;
            }

            coming += _storage.GoingHomeOnLanding(room, item);
        }

        foreach (var task in _state.Tasks.All)
        {
            if (!task.IsFinished
                && task.Purpose is HaulPurpose.Return or HaulPurpose.Unload
                && task.Script.Action is Transfer { Quantity: { } quantity } transfer
                && transfer.Item == item && transfer.To == _state.Vessel.Hold)
            {
                coming += Math.Max(0, quantity - task.MovedQuantity);
            }
        }

        return coming;
    }

    /// <summary>
    /// How much of an item has still to be made: what <c>need</c> is true above nothing of.
    /// <paramref name="promised"/> is what reactors asked before this one would make, when a call is only
    /// being forecast; in the call itself each has its batch already, which <see cref="Coming"/> counts.
    /// </summary>
    public long StillToMake(ItemId item, long promised = 0) =>
        Math.Max(0, Taken(item) - _storage.Free(_state.Vessel.Hold, item) - Coming(item) - promised);

    /// <summary>Every reactor good with something needed or coming, in <see cref="ReactorGoods"/>' order, as the snapshot carries it.</summary>
    public IReadOnlyList<NeedReading> All()
    {
        var all = new List<NeedReading>();
        foreach (var item in ReactorGoods)
        {
            var needed = Math.Max(0, TakenBy(item, out var orders) - _storage.Free(_state.Vessel.Hold, item));
            var coming = Coming(item);
            if (needed > 0 || coming > 0)
            {
                all.Add(new NeedReading(item, needed, coming, orders));
            }
        }

        return all;
    }
}
