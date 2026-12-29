using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// What a storage holds, how much more it can take, and the writes that change it. One shared
/// volume per storage, measured in <see cref="StorageArchetype.FullVolume"/>ths, with each item's
/// capacity read through the storage's archetype at the point of use.
/// <para>
/// Split out of the engine (R2.2) because it decides nothing about a tick: it answers from the
/// state, the catalog and indexes rebuilt from them, and every phase asks it the same questions.
/// It cannot reach the engine's per-tick scratch, so an answer here cannot depend on how far
/// through a tick the asker is, only on what the state says.
/// </para>
/// <para>
/// The indexes are rebuilt from state on construction and never saved, like every other index in
/// the engine: an index in a save file is a second copy of something already there.
/// </para>
/// </summary>
internal sealed class StorageMath
{
    private readonly ContentCatalog _catalog;
    private readonly WorldState _state;
    private readonly Resolver _resolve;
    private readonly ItemAcceptance _acceptance;
    private readonly Dictionary<StorageId, StorageInstance> _storages = new();
    private readonly Dictionary<ItemId, ItemDefinition> _items = new();

    /// <summary>
    /// Which facilities work out of each storage, in declaration order. A list rather than a single
    /// facility because nothing in content forbids two facilities sharing one buffer, and a
    /// silently dropped second claimant would under-reserve the room they both need.
    /// </summary>
    private readonly Dictionary<StorageId, List<FacilityInstance>> _facilitiesByStorage = new();

    /// <summary>
    /// Launch Pads' own holds: where an expedition's yield lands, since a launch records its pad's
    /// local storage as the destination. With <see cref="_hangars"/>, lets
    /// <see cref="ReturningVolume"/> answer every other storage without reading the mission
    /// ledger, on the per-line, per-tick delivery path.
    /// </summary>
    private readonly HashSet<StorageId> _padHolds = new();

    /// <summary>
    /// The storages some Launch Pad names as its hangar: where an expedition's bots land. Rebuilt
    /// from state like <see cref="_padHolds"/>, and never saved.
    /// </summary>
    private readonly HashSet<StorageId> _hangars = new();

    /// <summary>The Launch Pads by id, so a mission's hangar is found from its dock.</summary>
    private readonly Dictionary<ExecutorId, FacilityInstance> _docks = new();

    /// <summary>
    /// The lines ending at each storage, in declaration order: what <see cref="Aboard"/> walks, so
    /// asking what is bound for one buffer does not visit every belt on the vessel. The index holds
    /// the lines and never their cargo, which is read off the belts at each question; a cached
    /// tally would be a second answer a load or an unload could leave behind.
    /// </summary>
    private readonly Dictionary<StorageId, List<TransportInstance>> _linesInto = new();

    /// <summary>The facilities no storage has, answered for a storage no facility works out of.</summary>
    private static readonly IReadOnlyList<FacilityInstance> NoFacilities = Array.Empty<FacilityInstance>();

    public StorageMath(ContentCatalog catalog, WorldState state, Resolver resolve, ItemAcceptance acceptance)
    {
        _catalog = catalog;
        _state = state;
        _resolve = resolve;
        _acceptance = acceptance;

        foreach (var item in catalog.Items)
        {
            _items[item.Id] = item;
        }

        foreach (var storage in state.Vessel.Storages)
        {
            _storages[storage.Id] = storage;
        }

        foreach (var facility in state.Vessel.Facilities)
        {
            if (!_facilitiesByStorage.TryGetValue(facility.LocalStorage, out var working))
            {
                working = new List<FacilityInstance>();
                _facilitiesByStorage[facility.LocalStorage] = working;
            }

            working.Add(facility);

            if (_resolve.Archetype(facility).Type == FacilityType.MissionDock)
            {
                _padHolds.Add(facility.LocalStorage);
                _docks[facility.Id] = facility;
                if (facility.Hangar is { } hangar)
                {
                    _hangars.Add(hangar);
                }
            }
        }

        foreach (var line in state.Vessel.Transports)
        {
            if (!_linesInto.TryGetValue(line.To, out var into))
            {
                into = new List<TransportInstance>();
                _linesInto[line.To] = into;
            }

            into.Add(line);
        }
    }

    /// <summary>
    /// The facilities working out of a storage, built or not, in declaration order: the ones whose
    /// runs draw on it and deposit into it. Empty for the main hold, a hangar, and any storage only
    /// a line reaches.
    /// </summary>
    public IReadOnlyList<FacilityInstance> WorkingOutOf(StorageId storage) =>
        _facilitiesByStorage.TryGetValue(storage, out var facilities) ? facilities : NoFacilities;

    /// <summary>
    /// How much of an item is aboard the lines bound for a storage: every belt slot of that item on
    /// every line whose destination it is, built or not (an unbuilt line carries nothing, so it
    /// adds nothing). Cargo aboard has left its source and has nowhere to go but here, which is why
    /// the co-input rules (<c>docs/superpowers/specs/2026-12-16-co-input-room-design.md</c>,
    /// Decision 1) count it against the destination from the tick it is loaded: a room question
    /// that forgot it would let production or a second line take the room this cargo lands in,
    /// and the belt would freeze in front of whatever is queued behind it.
    /// <para>
    /// Read off the belts at each question, and never tallied beside them, so it cannot disagree
    /// with what an unload is about to put down.
    /// </para>
    /// </summary>
    public long Aboard(StorageId storage, ItemId item) => AmountIn(CargoBoundFor(storage), item);

    /// <summary>
    /// Everything aboard the lines bound for a storage (<see cref="Aboard"/>), one entry per item
    /// summed over every line, in the order the belts first show it: lines in declaration order,
    /// each belt from its destination end. A list and not a dictionary, so a sum over it visits
    /// the items in an order a save reproduces.
    /// </summary>
    public IReadOnlyList<ItemAmount> CargoBoundFor(StorageId storage)
    {
        var cargo = new List<ItemAmount>();
        if (_linesInto.TryGetValue(storage, out var lines))
        {
            foreach (var line in lines)
            {
                foreach (var slot in line.Belt)
                {
                    if (slot is not null)
                    {
                        AddTo(cargo, slot.Item, slot.Quantity);
                    }
                }
            }
        }

        return cargo;
    }

    /// <summary>
    /// Every occupied belt slot bound for a storage, lines in declaration order, each belt from its
    /// destination end: <see cref="CargoBoundFor"/> before it is summed, so a reader that needs to
    /// know whose transfer loaded the cargo can tell.
    /// </summary>
    public IEnumerable<BeltSlot> SlotsBoundFor(StorageId storage)
    {
        if (_linesInto.TryGetValue(storage, out var lines))
        {
            foreach (var line in lines)
            {
                foreach (var slot in line.Belt)
                {
                    if (slot is not null)
                    {
                        yield return slot;
                    }
                }
            }
        }
    }

    /// <summary>
    /// How much of an item the runs in progress at a storage will put down there: one run's output,
    /// for each built facility working out of it whose current task has consumed its inputs and not
    /// yet deposited (<see cref="TaskInstance.RunActive"/>). A run's inputs leave the buffer at its start
    /// and its output arrives only at its end, so between the two the room the output needs is
    /// owed to nothing the stock shows; counting it as pending is what lets the co-input rules
    /// keep that room from a line (spec Decision 2) and makes a run's completion ask for no room
    /// it did not already hold.
    /// <para>
    /// A facility runs one run at a time, so this is at most one output per facility.
    /// </para>
    /// </summary>
    public long Pending(StorageId storage, ItemId item) => AmountIn(RunsPendingAt(storage), item);

    /// <summary>
    /// Every output pending at a storage (<see cref="Pending"/>), one entry per item summed over the
    /// facilities, in their declaration order.
    /// </summary>
    public IReadOnlyList<ItemAmount> RunsPendingAt(StorageId storage)
    {
        var pending = new List<ItemAmount>();
        foreach (var facility in WorkingOutOf(storage))
        {
            if (!facility.Built
                || _resolve.CurrentOf(facility) is not { IsJob: true, RunActive: true } task)
            {
                continue;
            }

            var output = JobRecipe.Made(_catalog, task);
            AddTo(pending, output.Item, output.Quantity);
        }

        return pending;
    }

    /// <summary>One item's amount in a per-item tally, nothing where the tally does not name it.</summary>
    internal static long AmountIn(IReadOnlyList<ItemAmount> tally, ItemId item)
    {
        foreach (var amount in tally)
        {
            if (amount.Item == item)
            {
                return amount.Quantity;
            }
        }

        return 0;
    }

    /// <summary>
    /// Adds to one item's entry in a per-item tally, appending the item where the tally has not
    /// seen it, so the tally keeps first-seen order: the order every sum over it is taken in.
    /// </summary>
    internal static void AddTo(List<ItemAmount> tally, ItemId item, long quantity)
    {
        for (var i = 0; i < tally.Count; i++)
        {
            if (tally[i].Item == item)
            {
                tally[i] = tally[i] with { Quantity = tally[i].Quantity + quantity };
                return;
            }
        }

        tally.Add(new ItemAmount(item, quantity));
    }

    /// <summary>The storage with this id, or null when the vessel has none.</summary>
    public StorageInstance? Find(StorageId storage) => _storages.GetValueOrDefault(storage);

    /// <summary>Whether the catalog names this item.</summary>
    public bool Knows(ItemId item) => _items.ContainsKey(item);

    /// <summary>
    /// How much of an item a storage currently holds. Read from the instance's own stock list
    /// rather than from an index beside it: the state is authoritative, and a cache of it would be
    /// a second answer that a load could disagree with.
    /// </summary>
    public long Available(StorageId storage, ItemId item)
    {
        if (!_storages.TryGetValue(storage, out var instance))
        {
            return 0;
        }

        foreach (var stored in instance.Stock)
        {
            if (stored.Item == item)
            {
                return stored.Amount;
            }
        }

        return 0;
    }

    /// <summary>
    /// Stock at a storage that no call or delivery has set aside (<see cref="SetAside"/>): free stock,
    /// in the constraints' one definition. <see cref="Available"/> keeps meaning physically present,
    /// which is what fill, room and the snapshot read; this is what a room may call, an eject may
    /// throw out, commissioning and fitting may take, and planning counts on. It once took off what
    /// the old plans' claims held instead; no order owns stock (room programs spec, Decision 6).
    /// </summary>
    public long Free(StorageId storage, ItemId item) =>
        Math.Max(0, Available(storage, item) - SetAside(storage, item));

    /// <summary>
    /// Everything free at a storage, an item a line, in the order it stands there. For a pad's hold it is the cargo an
    /// unload sends, and so what <c>this carries cargo</c> asks of a pad: one list, so the question cannot say yes to a pad
    /// the UNLOAD button finds empty.
    /// </summary>
    public IReadOnlyList<ItemAmount> FreeStock(StorageId storage) =>
        _storages[storage].Stock
            .Select(s => new ItemAmount(s.Item, Free(storage, s.Item)))
            .Where(a => a.Quantity > 0)
            .ToList();

    /// <summary>
    /// How much of the preparation material a space being prepared still needs sent, in milli-units:
    /// its price, less what is fitted, the free stock in its buffer, what every unfinished transfer of
    /// the material into the buffer has still to deliver (an order's deliveries among them), and what
    /// every unfinished order sending the material there has still to send. Zero for any space that is not
    /// <see cref="SpaceState.Preparing"/>, and never below zero.
    /// <para>
    /// The buffer's <see cref="Free"/> stock and not what is present, because free stock is what the
    /// commissioning phase fits (<c>SimulationEngine.FitSpaces</c>). One reading, so the two cannot
    /// disagree.
    /// </para>
    /// <para>
    /// What is on its way is <see cref="OnItsWay"/>, which <see cref="UnitsOwed"/> reads too. Here,
    /// beside the stock it reads, so the engine's answer and the snapshot's are one sum.
    /// </para>
    /// </summary>
    public long Owed(FacilityInstance facility)
    {
        if (facility.Space.State != SpaceState.Preparing || _state.Vessel.Preparation is not { } preparation)
        {
            return 0;
        }

        var material = preparation.Material;
        var buffer = facility.LocalStorage;
        return Math.Max(0, facility.Space.Price - facility.Space.Fitted - Free(buffer, material) - OnItsWay(buffer, material));
    }

    /// <summary>
    /// How much of its own construction unit an unbuilt slot still needs sent, in milli-units: one
    /// whole unit, less the free units in its buffer and what is on its way there (<see cref="OnItsWay"/>),
    /// never below zero. Zero for a built facility, whose buffer is ordinary storage, and for one whose
    /// archetype names no unit. Every space state counts, bare, preparing and ready, because a unit
    /// sent early waits in the buffer and commissions once the space is ready.
    /// <para>
    /// The same sum as <see cref="Owed"/>, and for the same reason (the owner, 2026-12-17; random
    /// play's finding 4): nothing in an unbuilt slot's buffer takes a unit but commissioning, which
    /// takes one, so a unit past the first stays there for good. A buffer holds three, and three
    /// filled it so no bulkhead could arrive and the slot could never be finished.
    /// </para>
    /// </summary>
    public long UnitsOwed(FacilityInstance facility)
    {
        if (facility.Built || _resolve.Archetype(facility).ConstructionUnit is not { } unit)
        {
            return 0;
        }

        var buffer = facility.LocalStorage;
        return Math.Max(0,
            SimulationEngine.WholeConstructionUnit - Free(buffer, unit) - OnItsWay(buffer, unit));
    }

    /// <summary>
    /// What is still on its way into <paramref name="buffer"/> of <paramref name="item"/>: every
    /// unfinished transfer's undelivered remainder (an order's deliveries, and any other transfer
    /// there), and what every unfinished order sending the item there has still to send beyond
    /// what its deliveries carry. Each piece is counted once.
    /// <para>
    /// Read off the task registry, as a hangar's room is: a transfer's
    /// undelivered remainder is both what is ordered and not yet loaded and what is aboard its line,
    /// and a cancel cuts a delivery to what it loaded, so cargo a cancel left on the line still
    /// counts and the remainder ordered after it never sends it twice. A standing transfer has no
    /// quantity and is not counted.
    /// </para>
    /// </summary>
    private long OnItsWay(StorageId buffer, ItemId item)
    {
        var coming = 0L;
        foreach (var task in _state.Tasks.All)
        {
            if (task.IsFinished
                || task.Script.Action is not Transfer { Quantity: { } quantity } transfer
                || transfer.To != buffer
                || transfer.Item != item)
            {
                continue;
            }

            coming += Math.Max(0, quantity - task.MovedQuantity);
        }

        // And what unfinished orders sending the item here have still to send: each one's goal
        // less what has arrived and less what its deliveries carry, which the loop above has counted
        // already, so no order can be placed over another's.
        foreach (var order in _state.Orders.Ranked)
        {
            if (order.Goal.Item != item || DestinationOf(order) != buffer)
            {
                continue;
            }

            var carried = 0L;
            foreach (var task in _state.Tasks.All)
            {
                if (!task.IsFinished
                    && task.Purpose == HaulPurpose.Delivery
                    && task.ForOrder == order.Id
                    && task.Script.Action is Transfer { Quantity: { } quantity })
                {
                    carried += Math.Max(0, quantity - task.MovedQuantity);
                }
            }

            coming += Math.Max(0, order.Goal.Quantity - order.Delivered - carried);
        }

        return coming;
    }

    /// <summary>
    /// Whether an order's goods go on from storage, or never reach it: to a slot's buffer, or for a bot to its hangar. They
    /// are no supply for anybody else.
    /// </summary>
    public bool LeavesStorage(Order order) =>
        _acceptance.IsBot(order.Goal.Item) || (DestinationOf(order) is { } destination && destination != _state.Vessel.Hold);

    /// <summary>
    /// Where an order sends its goods other than storage, by what the order names: its destination,
    /// or the buffer of the slot it is for when it names only that (room programs spec, Decision 7).
    /// Null for an order that names neither. A bot's hangar is the engine's to add, since it comes
    /// from the item and not the order.
    /// </summary>
    public StorageId? DestinationOf(Order order)
    {
        if (order.Destination is { } destination)
        {
            return destination;
        }

        if (order.AssemblyTarget is { } target)
        {
            foreach (var facility in _state.Vessel.Facilities)
            {
                if (facility.Id == target)
                {
                    return facility.LocalStorage;
                }
            }
        }

        return null;
    }

    /// <summary>
    /// How much of an item a delivery may still be sent toward a storage (Decision 7: goods go "as
    /// they fit"): its room with every cargo aboard counted, every call and delivery still to load
    /// into it counted too, and the room held back for expeditions away taken off. A delivery is
    /// made once a tick and loads over the ticks after, so counting only what is aboard would let a
    /// second delivery be made for room the first has still to load into, and one of them would wait
    /// at its source for good. <paramref name="bound"/> is what the call being decided would send there before it,
    /// for the same reason (<see cref="CallTally.BoundFor"/>).
    /// </summary>
    public long RoomToSend(StorageId storage, ItemId item, IReadOnlyList<ItemAmount> bound)
    {
        if (!_storages.TryGetValue(storage, out var instance) || !_items.ContainsKey(item) || !CanHold(storage, item))
        {
            return 0;
        }

        var coming = StillToLoadInto(storage, bound);
        var change = new List<(ItemId Item, long Delta)>(coming.Count);
        foreach (var amount in coming)
        {
            change.Add((amount.Item, amount.Quantity));
        }

        var holding = Available(storage, item) + Aboard(storage, item) + AmountIn(coming, item);
        var others = OccupancyAfter(instance, change, countAboard: true) - VolumeOf(storage, item, holding);
        var free = StorageArchetype.FullVolume - ReturningVolume(storage) - others;
        return Math.Max(0, MostWithin(CapacityOf(storage, item), free) - holding);
    }

    /// <summary>
    /// Whether several amounts fit in a storage together beside every cargo aboard a line bound for it
    /// and the room it holds back for expeditions away (<see cref="ReturningVolume(StorageId)"/>): a
    /// launch's question of its pad's hold, whether the yield can come home to it (launch holoscreen
    /// spec Decision 7). Each item's stock, cargo and amount are floored once, as the occupancy will
    /// read them. It answers from the storage alone, as the room programs' rules do, where the old
    /// rules asked a room budget, whose floors a pad's hold never had (room programs spec, "What
    /// goes away"). False for a storage the vessel lacks, an item the catalog does not know, and an
    /// item the storage does not accept or has no capacity for.
    /// </summary>
    public bool FitsBesideReturns(StorageId storage, IReadOnlyList<ItemAmount> amounts)
    {
        if (!_storages.TryGetValue(storage, out var instance)
            || amounts.Any(a => !_items.ContainsKey(a.Item) || !CanHold(storage, a.Item)))
        {
            return false;
        }

        var change = new List<(ItemId Item, long Delta)>(amounts.Count);
        foreach (var amount in amounts)
        {
            change.Add((amount.Item, amount.Quantity));
        }

        return OccupancyAfter(instance, change, countAboard: true) <= StorageArchetype.FullVolume - ReturningVolume(storage);
    }

    /// <summary>
    /// What a call or a delivery has set aside at a storage and not yet loaded (room programs spec,
    /// Decision 4): every unfinished haul of that purpose out of it, at its quantity less what it has
    /// loaded. Free stock is what is present less this, so the first room to call gets the kit and a
    /// second room asking the same tick, or planning, reads it as gone; without it two rooms could
    /// call one kit and each receive half.
    /// </summary>
    public long SetAside(StorageId storage, ItemId item) => SetAside(_state.Tasks, storage, item);

    /// <summary>
    /// The same over a task registry, for the roster, which asks how many whole bots of a hangar are free with no engine
    /// built (<see cref="WorldState.FreeWholeUnitsOf"/>).
    /// </summary>
    internal static long SetAside(TaskRegistry tasks, StorageId storage, ItemId item)
    {
        var aside = 0L;
        foreach (var task in tasks.All)
        {
            if (!task.IsFinished
                && task.Purpose is HaulPurpose.Call or HaulPurpose.Delivery
                && task.Script.Action is Transfer { Quantity: { } quantity } transfer
                && transfer.From == storage
                && transfer.Item == item)
            {
                aside += Math.Max(0, quantity - task.LoadedQuantity);
            }
        }

        return aside;
    }

    /// <summary>
    /// How much of an item a room's batch still needs: its lots not yet started times the item's
    /// quantity in the batch's recipe, and the bot a refit is for, 0 with no batch. What a room sends home is what it holds beyond
    /// this (<see cref="SimulationEngine"/>'s <c>SendHome</c>), and what it will send home as cargo lands
    /// (<see cref="GoingHomeOnLanding"/>) is read by the same measure, so the two cannot disagree.
    /// </summary>
    public long StillNeeded(FacilityInstance room, ItemId item)
    {
        if (room.Batch is not { } batch || _state.Tasks.Task(batch.Job) is not { } job)
        {
            return 0;
        }

        var needed = 0L;
        foreach (var input in JobRecipe.Of(_catalog, job.Job).Inputs)
        {
            if (input.Item == item)
            {
                needed += (long)batch.Unstarted * input.Quantity;
            }
        }

        if (JobRecipe.Bot(job.Job) == item)
        {
            needed += batch.Unstarted * Units.MilliPerUnit;
        }

        return needed;
    }

    /// <summary>
    /// How much of an item in a room, present and not already leaving, the room will send home at the
    /// end of this tick (<see cref="SimulationEngine"/>'s <c>SendHome</c>, which sends this and nothing
    /// else): what is here, plus what is still to land, less what its batch still needs, never more
    /// than what is here. Written once, so that the room's reading of goods about to go home
    /// (<see cref="SendingHome"/>) and the sending cannot disagree.
    /// </summary>
    public long ToSendHome(FacilityInstance room, ItemId item)
    {
        var buffer = room.LocalStorage;
        var present = Available(buffer, item);

        // A room keeps an entry for everything it ever held, so most of what this is asked of is not there, and
        // what is leaving is a walk over every task.
        if (present <= 0)
        {
            return 0;
        }

        var here = present - Leaving(buffer, item);
        return here <= 0 ? 0 : Math.Max(0, Math.Min(here, here + OnItsWayIn(buffer, item) - StillNeeded(room, item)));
    }

    /// <summary>
    /// How much of an item a room holds that it will send home at the end of this tick (<see cref="ToSendHome"/>), when a
    /// built line goes there; a bot goes to its hangar instead and counts as none. It is on its way to storage before any
    /// return carries it: the rooms are read at the call, before <c>SendHome</c> makes the return, and after a command,
    /// before the tick, and reading only returns told a room waiting for the item, for that one tick, that nobody was
    /// making it (seven seeds of the 2,000-seed run, each a hold or cancel that let a batch go with its kit in the room).
    /// </summary>
    public long SendingHome(FacilityInstance room, ItemId item) =>
        room.Built && !_acceptance.IsBot(item)
        && _state.Vessel.Transports.Any(l => l.Built && l.From == room.LocalStorage && l.To == _state.Vessel.Hold)
            ? ToSendHome(room, item)
            : 0;

    /// <summary>
    /// How much of an item already aboard a line into a room the room will send home as it lands:
    /// <c>SendHome</c>'s own formula looking ahead. It sends now what it holds beyond what is still to
    /// land and what its batch still needs, so what lands later goes home as far as it is more than the
    /// batch needs (what is on its way in, less <see cref="StillNeeded"/>), no further than what is
    /// aboard. <see cref="RoomHelp"/> counts it as help coming
    /// (<see cref="CallGoingHome"/>).
    /// <para>
    /// It reads what the room will do and not why a call was cut (fix round 1, item 2): a hold, a
    /// release and the same job called again left the first call's cargo aboard beside a batch again for
    /// its job with a kit to start, which the old test, a batch with no kit left for the call's job, did
    /// not count, so a third room was told nobody was making what was on its way home.
    /// </para>
    /// </summary>
    public long GoingHomeOnLanding(FacilityInstance room, ItemId item)
    {
        var aboard = 0L;
        foreach (var task in _state.Tasks.All)
        {
            if (!task.IsFinished
                && task.Purpose is HaulPurpose.Call or HaulPurpose.Delivery
                && task.Script.Action is Transfer transfer
                && transfer.To == room.LocalStorage
                && transfer.Item == item)
            {
                aboard += Math.Max(0, task.LoadedQuantity - task.MovedQuantity);
            }
        }

        return aboard == 0 ? 0 : Math.Min(aboard, Math.Max(0, OnItsWayIn(room.LocalStorage, item) - StillNeeded(room, item)));
    }

    /// <summary>
    /// Whether a room's call has cargo aboard that its room will send home as it lands
    /// (<see cref="GoingHomeOnLanding"/>; room programs plan, Task 12, C, and fix round 1, item 2).
    /// </summary>
    public bool CallGoingHome(TaskInstance call) =>
        !call.IsFinished && call.Purpose == HaulPurpose.Call && call.LoadedQuantity > call.MovedQuantity
        && _state.Vessel.Facilities.FirstOrDefault(f => f.LocalStorage == call.Transfer.To) is { } room
        && GoingHomeOnLanding(room, call.Transfer.Item) > 0;

    /// <summary>
    /// What a room has sent home and its lines have not loaded yet: every unfinished return out of the
    /// storage, at its quantity less what it has loaded. Still in the room and already spoken for, so
    /// it is neither sent home again nor read as a kit.
    /// </summary>
    public long Leaving(StorageId storage, ItemId item)
    {
        var leaving = 0L;
        foreach (var task in _state.Tasks.All)
        {
            if (!task.IsFinished
                && task.Purpose == HaulPurpose.Return
                && task.Script.Action is Transfer { Quantity: { } quantity } transfer
                && transfer.From == storage
                && transfer.Item == item)
            {
                leaving += Math.Max(0, quantity - task.LoadedQuantity);
            }
        }

        return leaving;
    }

    /// <summary>
    /// What calls and deliveries into a storage have still to land: each unfinished one at its quantity
    /// less what has arrived, so both what is still to be loaded and what is aboard. What a room sends
    /// home counts this as already its own, or a kit loading would be read as surplus and sent back.
    /// </summary>
    public long OnItsWayIn(StorageId storage, ItemId item)
    {
        var coming = 0L;
        foreach (var task in _state.Tasks.All)
        {
            if (!task.IsFinished
                && task.Purpose is HaulPurpose.Call or HaulPurpose.Delivery
                && task.Script.Action is Transfer { Quantity: { } quantity } transfer
                && transfer.To == storage
                && transfer.Item == item)
            {
                coming += Math.Max(0, quantity - task.MovedQuantity);
            }
        }

        return coming;
    }

    /// <summary>
    /// What calls and deliveries into a storage have still to load, per item in the order the registry
    /// first names them. Aboard is counted by the belts (<see cref="Aboard"/>), so a fit check adding
    /// this to the cargo aboard counts every unit on its way exactly once. <paramref name="bound"/> is what
    /// a call being decided would send there too (<see cref="CallTally.BoundFor"/>).
    /// </summary>
    public IReadOnlyList<ItemAmount> StillToLoadInto(StorageId storage, IReadOnlyList<ItemAmount> bound)
    {
        var tally = new List<ItemAmount>();
        foreach (var task in _state.Tasks.All)
        {
            if (!task.IsFinished
                && task.Purpose is HaulPurpose.Call or HaulPurpose.Delivery
                && task.Script.Action is Transfer { Quantity: { } quantity } transfer
                && transfer.To == storage
                && quantity > task.LoadedQuantity)
            {
                AddTo(tally, transfer.Item, quantity - task.LoadedQuantity);
            }
        }

        foreach (var amount in bound)
        {
            AddTo(tally, amount.Item, amount.Quantity);
        }

        return tally;
    }

    /// <summary>
    /// How much of an item a haul may load toward a storage now: its room with every cargo aboard
    /// counted (<see cref="Room"/>), less the room held back for expeditions away
    /// (<see cref="ReturningVolume"/>), so a bot sent home never takes the place of one coming back
    /// from a trip. A haul loads only what will land, as every line has since the co-input rules, and
    /// what will not waits at its source.
    /// </summary>
    public long RoomForHaul(StorageId storage, ItemId item)
    {
        if (!_storages.TryGetValue(storage, out var instance) || !_items.ContainsKey(item) || !CanHold(storage, item))
        {
            return 0;
        }

        var holding = Available(storage, item) + Aboard(storage, item);
        var others = OccupancyAfter(instance, Array.Empty<(ItemId, long)>(), countAboard: true)
            - VolumeOf(storage, item, holding);
        var free = StorageArchetype.FullVolume - ReturningVolume(storage) - others;
        return Math.Max(0, MostWithin(CapacityOf(storage, item), free) - holding);
    }

    /// <summary>
    /// How much of an item the whole vessel holds, summed over its storages in declaration order.
    /// </summary>
    public long TotalOf(ItemId item)
    {
        var total = 0L;
        foreach (var storage in _state.Vessel.Storages)
        {
            total += Available(storage.Id, item);
        }

        return total;
    }

    /// <summary>
    /// How much more of an item a storage could accept, which is its whole free volume expressed
    /// in that item's units, once every cargo aboard a line bound for it has landed. Two items
    /// asked in turn are each told about the same free volume; only one of them can take it.
    /// <para>
    /// Exact, and counting the cargo aboard (co-input plan, Calls 8): the largest amount after
    /// which the occupancy, each holding floored once with its cargo and the amount added, is
    /// still within <see cref="StorageArchetype.FullVolume"/> (<see cref="MostWithin"/>). Cargo
    /// aboard booked its room when it loaded (co-input spec Decision 1), so a room that left it out
    /// would offer that room twice. It once floored the free volume and the item apart, which
    /// answered one unit short wherever the free volume was a floor already.
    /// </para>
    /// <para>
    /// The item's own ceiling is not a second check, because it cannot be passed: an amount above
    /// <see cref="CapacityOf"/> would occupy more than the entire storage. One rule, so there is
    /// no pair of rules to disagree.
    /// </para>
    /// </summary>
    public long Room(StorageId storage, ItemId item)
    {
        // An item has no room where it is not accepted (a bot outside a hangar or a buffer that works
        // it, anything else in a hangar). Placing an order already refuses a delivery
        // there; answering 0 keeps the one-answer rule true for a caller that forgets to ask.
        if (!_storages.TryGetValue(storage, out var instance) || !_items.ContainsKey(item) || !CanHold(storage, item))
        {
            return 0;
        }

        var holding = Available(storage, item) + Aboard(storage, item);
        var others = OccupancyAfter(instance, Array.Empty<(ItemId, long)>(), countAboard: true)
            - VolumeOf(storage, item, holding);
        return Math.Max(0, MostWithin(CapacityOf(storage, item), StorageArchetype.FullVolume - others) - holding);
    }

    /// <summary>
    /// The volume a storage is holding back for expeditions away that will land in it, each part
    /// at its own destination (launch holoscreen spec Decision 7): at a pad's hold, the yield of
    /// every mission bound for it; at a hangar, the bots of every mission whose pad names it. A
    /// launch is refused unless the yield fits the pad's hold as it stood
    /// (<c>SimulationEngine.Launch</c>), and the bots leave the hangar at the launch and free the
    /// room they come back to; this is what keeps both fitting while the expedition is away.
    /// Without it a feed into the pad fills the hold during the trip, or a bot assembled while its
    /// brother is away takes the hangar's last room, and the return waits for room nobody will
    /// make, with nothing on any card to say so. With it, the feed's cargo or the new bot waits at
    /// its source instead, its transfer reading <see cref="PostponeReason.DestinationFull"/>, because
    /// a line books its room at loading beside this one and never takes it (co-input spec
    /// Decision 1), and the return lands on its tick.
    /// <para>
    /// The room is held for the whole of <see cref="Mission.IsUnderWay"/>, from the launch to the
    /// landing. A return that is already waiting (<see cref="MissionPhase.Unloading"/>) keeps its
    /// room held, so whatever frees space goes to it before a delivery can take it again.
    /// </para>
    /// </summary>
    public long ReturningVolume(StorageId storage) =>
        _storages.TryGetValue(storage, out var instance) ? ReturningVolume(instance) : 0;

    /// <inheritdoc cref="ReturningVolume(StorageId)"/>
    private long ReturningVolume(StorageInstance storage)
    {
        var padHold = _padHolds.Contains(storage.Id);
        var hangar = _hangars.Contains(storage.Id);
        if (!padHold && !hangar)
        {
            return 0;
        }

        var reserved = 0L;
        foreach (var mission in _state.Missions.Missions)
        {
            if (!mission.IsUnderWay)
            {
                continue;
            }

            if (padHold && mission.Destination == storage.Id)
            {
                reserved += VolumeOf(storage, _resolve.MostYieldsOf(mission));
            }

            if (hangar && HangarOf(mission) == storage.Id)
            {
                // All that went out, for a trip that will be lost too: room let go early would say who is not coming back.
                reserved += VolumeOf(storage, mission.Manifest);
            }
        }

        return reserved;
    }

    /// <summary>
    /// The bots an expedition brings home to its pad's hangar: what went out (<see cref="Mission.Manifest"/>), less the fallen of a
    /// trip that is lost, whose material is gone. For the docking alone, since it knows how the trip ends from the launch on; the hangar keeps
    /// room for all of them until then (<see cref="ReturningVolume(StorageId)"/>).
    /// </summary>
    public IReadOnlyList<ItemAmount> ReturnedBots(Mission mission) =>
        _resolve.RunOf(mission) is { Lost: true } run
            ? UnitsOf(mission.Builds.Where((_, i) => run.ComesHome(i)).Select(b => b.Frame))
            : mission.Manifest;

    /// <summary>
    /// Bots by their frames as stock, a whole unit each. A launch takes these out of the hangar and a docking puts them back, by one sum.
    /// GroupBy keeps first-seen order, so the frames stand in the order their first bots do.
    /// </summary>
    internal static List<ItemAmount> UnitsOf(IEnumerable<ItemId> frames) =>
        frames.GroupBy(f => f, (frame, bots) => new ItemAmount(frame, bots.Count() * Units.MilliPerUnit)).ToList();

    /// <summary>
    /// What an expedition brings home to its pad's hold: what its crew's run lands at a rock field, or a timed site's
    /// yields (<c>Resolver.YieldsOf</c>). The hold keeps room for the most the site can land until then
    /// (<see cref="ReturningVolume"/>), which this never passes. The
    /// bots are not in it: they land in the hangar (<see cref="ReturnedBots"/>), because a pad's
    /// hold accepts no bot, and a return that tried to land one there would wait in
    /// <see cref="MissionPhase.Unloading"/> for ever. A site the catalog has lost yields nothing
    /// here; a load reports it as drift before it gets this far.
    /// </summary>
    public IReadOnlyList<ItemAmount> ReturnedYield(Mission mission) => _resolve.YieldsOf(mission);

    /// <summary>
    /// The hangar of the pad an expedition launched from, where its bots land: read from the pad
    /// and not stored on the mission, because the dock's hangar is already saved on the dock and a
    /// second copy could disagree with it. Null for a pad with no hangar, which only test content
    /// can author, and for a dock the vessel does not have, which a load reports as drift.
    /// </summary>
    public StorageId? HangarOf(Mission mission) =>
        _docks.TryGetValue(mission.Dock, out var dock) ? dock.Hangar : null;

    /// <summary>
    /// How full a storage is, <c>1000</c> being full. The one reading the shell shows and the one
    /// the engine enforces room against, so a bar on a card cannot claim a hold has room the
    /// transport line feeding it disagrees about.
    /// </summary>
    public long FillPermille(StorageId storage) =>
        _storages.TryGetValue(storage, out var instance)
            ? OccupiedVolume(instance) * StorageArchetype.FullHold / StorageArchetype.FullVolume
            : 0;

    /// <summary>
    /// How much of its one shared volume a storage is using, in
    /// <see cref="StorageArchetype.FullVolume"/>ths. Summed over what the storage actually holds
    /// rather than over the catalog: an item it has never held contributes nothing, and the stock
    /// list is in first-deposit order, which is stable.
    /// </summary>
    private long OccupiedVolume(StorageInstance storage)
    {
        var occupied = 0L;

        foreach (var stored in storage.Stock)
        {
            if (stored.Amount > 0 && _items.TryGetValue(stored.Item, out var known))
            {
                occupied += VolumeOf(storage, known, stored.Amount);
            }
        }

        return occupied;
    }

    /// <summary>
    /// The volume an amount of one item occupies in one storage. Floored, and
    /// <see cref="MostWithin"/> inverts the floor rather than an unfloored volume, so rounding
    /// costs the vessel room rather than inventing it — which is what keeps a storage from ever
    /// coming out over full.
    /// </summary>
    private long VolumeOf(StorageInstance storage, ItemDefinition item, long amount)
    {
        // amount × 10⁹ stays inside a long for any holding under 9.2 × 10⁹ milli-units, nine
        // million units: thousands of times the largest shipped holdCapacity, and a holding cannot
        // pass its capacity without passing FullVolume first.
        var capacity = CapacityOf(storage, item);
        return capacity <= 0 ? 0 : amount * StorageArchetype.FullVolume / capacity;
    }

    /// <summary>
    /// The volume an amount of one item would occupy in one storage, floored exactly as a holding
    /// is (<see cref="OccupiedVolume"/>); nothing for a storage the vessel lacks, an item the catalog does not know, or an
    /// amount of nothing, so a tally can name any item without asking first.
    /// </summary>
    public long VolumeOf(StorageId storage, ItemId item, long amount) =>
        amount > 0 && _storages.TryGetValue(storage, out var instance) && _items.TryGetValue(item, out var known)
            ? VolumeOf(instance, known, amount)
            : 0;

    /// <summary>
    /// How much of an item one storage would hold if it held nothing else, or 0 for a storage the
    /// vessel lacks and an item the catalog does not know: the divisor every volume of the item
    /// there is measured by.
    /// </summary>
    public long CapacityOf(StorageId storage, ItemId item) =>
        _storages.TryGetValue(storage, out var instance) && _items.TryGetValue(item, out var known)
            ? CapacityOf(instance, known)
            : 0;

    /// <summary>
    /// Whether a room question about this item here has any answer but nothing: the storage exists,
    /// the catalog knows the item, the storage accepts it (not a bot outside a hangar or a buffer
    /// that works it, nor anything else in a hangar) and has some capacity for it. The guard <see cref="Room"/> answers 0
    /// behind, written once so every room question asks the same one.
    /// </summary>
    public bool CanHold(StorageId storage, ItemId item) =>
        _acceptance.Accepts(storage, item) && CapacityOf(storage, item) > 0;

    /// <summary>
    /// The largest amount of an item whose floored volume fits in <paramref name="volume"/>: the
    /// largest <c>T</c> with <c>⌊T × FullVolume ÷ capacity⌋ ≤ volume</c>, which is
    /// <c>⌊((volume + 1) × capacity − 1) ÷ FullVolume⌋</c>. It is the inverse of
    /// <see cref="VolumeOf(StorageId, ItemId, long)"/> and not of an unfloored volume, so an amount
    /// it allows is one the occupancy will read as fitting. The plain <c>volume × capacity ÷
    /// FullVolume</c> answers one short wherever the volume is a floor already, which is the
    /// rounding defect of the co-input spec's Decision 6 met from the other side.
    /// <para>
    /// 0 for a negative volume or a capacity of nothing. The product <c>(volume + 1) × capacity</c>
    /// relies on its operands' bounds: every caller passes a volume at most
    /// <see cref="StorageArchetype.FullVolume"/> (10⁹), and a capacity is an item's holdCapacity
    /// scaled down by a permille at most a whole hold, far under 9.2 × 10⁹ (the largest shipped is
    /// 5 × 10⁶), so the product stays under 9.2 × 10¹⁸.
    /// </para>
    /// </summary>
    internal static long MostWithin(long capacity, long volume) =>
        volume < 0 || capacity <= 0 ? 0 : ((volume + 1) * capacity - 1) / StorageArchetype.FullVolume;

    /// <summary>
    /// The most of an item a storage can physically take now: the largest deposit after which its
    /// occupancy, stock alone, each holding floored once, is still within
    /// <see cref="StorageArchetype.FullVolume"/>. Nothing aboard a line and no room held back is
    /// counted, because the cargo this is asked for is the booking those rules counted: a head
    /// landing is what a line booked at loading (co-input spec Decision 1), and measuring it against
    /// its own booking, or a reservation made after it loaded, would refuse it the room it holds.
    /// 0 wherever <see cref="Room"/> answers 0 for want of the storage, the item or its acceptance.
    /// </summary>
    public long MostThatLands(StorageId storage, ItemId item)
    {
        if (!_storages.TryGetValue(storage, out var instance) || !CanHold(storage, item))
        {
            return 0;
        }

        var holding = Available(storage, item);
        var others = OccupiedVolume(instance) - VolumeOf(storage, item, holding);
        return Math.Max(0, MostWithin(CapacityOf(storage, item), StorageArchetype.FullVolume - others) - holding);
    }

    /// <summary>
    /// Whether one run of so many lots of <paramref name="schematic"/> may start in <paramref name="storage"/>: its
    /// output can be held there at all, and the storage, with every cargo bound for it landed, the
    /// run's inputs withdrawn and its output put down, is not over full. Room is checked before
    /// anything is consumed, so a producer that cannot place its output never shreds its input for
    /// nothing; and the inputs count as gone, because checking the output beside inputs still in the
    /// storage would deadlock a full buffer whose run frees more than it makes. It is the run rule of a
    /// facility that is not a room (a passive source and its standing order); a room calls only what
    /// fits beside its first output (<c>RoomFit.Fits</c>), so it never asks.
    /// </summary>
    public bool RunFits(StorageId storage, SchematicDefinition schematic, int lots)
    {
        if (!_storages.TryGetValue(storage, out var instance) || !CanHold(storage, schematic.Output.Item))
        {
            return false;
        }

        var change = new List<(ItemId Item, long Delta)>(schematic.Inputs.Count + 1);
        foreach (var input in schematic.Inputs)
        {
            change.Add((input.Item, -lots * input.Quantity));
        }

        change.Add((schematic.Output.Item, lots * schematic.Output.Quantity));
        return OccupancyAfter(instance, change, countAboard: true) <= StorageArchetype.FullVolume;
    }

    /// <summary>
    /// Whether several amounts fit in a storage <b>together</b>, as one arrival. An expedition's
    /// return is the caller, once for its bots at the hangar and once for its yield at the pad's
    /// hold: it deposits its whole cargo or none of it, because depositing the part that fits and
    /// losing the rest destroys material (GDD §5.10), and holding the rest somewhere else would
    /// invent a place the kernel does not have.
    /// <para>
    /// <see cref="Room"/> asked once per item cannot answer this: each item is told about the same
    /// free volume, so two amounts can each have room alone and come out over full together.
    /// The amounts are measured exactly as <see cref="ReturningVolume"/> holds room for them,
    /// through one <see cref="VolumeOf(StorageInstance, IEnumerable{ItemAmount})"/>, so a return
    /// that deliveries left its reserved room for always fits it, to the last rounding unit.
    /// </para>
    /// <para>
    /// It counts no room held back: a landing return's room is its own, and the launch that asks
    /// beside the room already held back asks <see cref="FitsBesideReturns"/>.
    /// </para>
    /// <para>
    /// <paramref name="countAboard"/> also counts the cargo aboard every line bound for the storage
    /// (<see cref="Aboard"/>), and it is exact: each item's holding is taken with its cargo and its
    /// amount and floored once, as the occupancy will read once everything lands. A production
    /// deposit asks it (co-input plan, Calls 8) and must never leave its buffer over full, and
    /// cargo aboard has booked its room (spec Decision 1), so an arrival promised the same room
    /// would find it taken. Without it the answer is the stock and the amounts floored apart, as
    /// it always was.
    /// </para>
    /// <para>
    /// False for a storage the vessel does not have, an item the catalog does not know, and an
    /// item the storage does not accept (a bot outside a hangar, or anything else in one), as
    /// <see cref="Room"/> answers 0 for each. A return depositing past every line relies on
    /// that: it is the one check between a bot and a pad's hold.
    /// </para>
    /// </summary>
    public bool Fits(StorageId storage, IReadOnlyList<ItemAmount> amounts, bool countAboard = false)
    {
        if (!_storages.TryGetValue(storage, out var instance)
            || amounts.Any(a => !_items.ContainsKey(a.Item) || !_acceptance.Accepts(storage, a.Item)))
        {
            return false;
        }

        if (countAboard)
        {
            // Exact: the amounts arrive as a change to the holdings, so stock, cargo and arrival
            // are floored once per item, as the occupancy will read them. Flooring the amounts
            // apart from the holding can accept an arrival one volume unit over full, and a
            // production deposit asking this must never leave its buffer over full.
            var change = new List<(ItemId Item, long Delta)>(amounts.Count);
            foreach (var amount in amounts)
            {
                change.Add((amount.Item, amount.Quantity));
            }

            return OccupancyAfter(instance, change, countAboard: true) <= StorageArchetype.FullVolume;
        }

        return OccupiedVolume(instance) + VolumeOf(instance, amounts) <= StorageArchetype.FullVolume;
    }

    /// <summary>
    /// The volume several amounts take in one storage, each floored on its own as
    /// <see cref="OccupiedVolume"/> floors each holding. An item the catalog does not know takes
    /// none.
    /// </summary>
    private long VolumeOf(StorageInstance storage, IEnumerable<ItemAmount> amounts)
    {
        var volume = 0L;
        foreach (var amount in amounts)
        {
            if (_items.TryGetValue(amount.Item, out var known))
            {
                volume += VolumeOf(storage, known, amount.Quantity);
            }
        }

        return volume;
    }

    public void Deposit(StorageId storage, ItemId item, long quantity) =>
        Set(storage, item, Available(storage, item) + quantity);

    public void Withdraw(StorageId storage, ItemId item, long quantity) =>
        Set(storage, item, Available(storage, item) - quantity);

    /// <summary>
    /// Writes a storage's holding of one item. Appended in first-deposit order and updated in
    /// place afterwards, so a storage's stock list has a stable order and no entry for an item it
    /// has never held.
    /// <para>
    /// A storage the vessel does not have throws. Every caller asks first (room, stock or a
    /// validated transfer), and each of those answers nothing for an unknown storage, so the case
    /// is unreachable today. It once returned quietly instead, which would turn a future caller
    /// that skipped the question into material deposited nowhere: a vessel losing stock across one
    /// tick with no error, which is the outcome the save's drift checks exist to report.
    /// </para>
    /// </summary>
    private void Set(StorageId storage, ItemId item, long amount)
    {
        if (!_storages.TryGetValue(storage, out var instance))
        {
            throw new InvalidOperationException(
                $"No storage '{storage}' to write {amount} of '{item}' into; the material would be lost.");
        }

        for (var i = 0; i < instance.Stock.Count; i++)
        {
            if (instance.Stock[i].Item == item)
            {
                instance.Stock[i] = instance.Stock[i] with { Amount = amount };
                return;
            }
        }

        instance.Stock.Add(new StoredItem(item, amount));
    }

    /// <summary>How much of one item a storage would hold if it held nothing else.</summary>
    public long CapacityOf(StorageInstance storage, ItemDefinition item) =>
        item.HoldCapacity * _resolve.Archetype(storage).CapacityPermille / StorageArchetype.FullHold;

    /// <summary>
    /// The occupancy a storage would read after a signed change to its holdings, in
    /// <see cref="StorageArchetype.FullVolume"/>ths. Each item's resulting holding (what it holds
    /// plus every delta that names it, never below nothing) is floored once through
    /// <see cref="VolumeOf(StorageInstance, ItemDefinition, long)"/>, which is how
    /// <see cref="OccupiedVolume"/> reads a holding, so the answer is what the occupancy would be
    /// had the change been written. Summing floored volumes of the change on its own would round
    /// the same holding twice, which is the rounding defect of the co-input spec's Decision 6: a
    /// run whose output took exactly its inputs' volume could not start in a full buffer.
    /// An item the catalog does not know takes none, as in <see cref="OccupiedVolume"/>.
    /// <para>
    /// <paramref name="countAboard"/> adds each item's <see cref="Aboard"/> to its holding before
    /// the floor, so the answer is the occupancy once every cargo bound here has landed as well:
    /// one floor per item over stock, change and cargo together, for the reason above.
    /// </para>
    /// </summary>
    private long OccupancyAfter(
        StorageInstance storage, IReadOnlyList<(ItemId Item, long Delta)> change, bool countAboard = false)
    {
        var occupied = 0L;
        var counted = new List<ItemId>();

        foreach (var stored in storage.Stock)
        {
            occupied += VolumeAfter(storage, stored.Item, stored.Amount, change, countAboard);
            counted.Add(stored.Item);
        }

        // An item the storage has never held has no stock entry to find, so it is read from the
        // change; one named twice is counted at its first mention, with every delta summed.
        foreach (var (item, _) in change)
        {
            if (!counted.Contains(item))
            {
                occupied += VolumeAfter(storage, item, 0, change, countAboard);
                counted.Add(item);
            }
        }

        // And one that is only aboard, from the belts in declaration order.
        if (countAboard && _linesInto.TryGetValue(storage.Id, out var lines))
        {
            foreach (var line in lines)
            {
                foreach (var slot in line.Belt)
                {
                    if (slot is not null && !counted.Contains(slot.Item))
                    {
                        occupied += VolumeAfter(storage, slot.Item, 0, change, countAboard);
                        counted.Add(slot.Item);
                    }
                }
            }
        }

        return occupied;
    }

    /// <summary>
    /// One item's volume once every delta in the change that names it has been applied, and with
    /// <paramref name="countAboard"/> its cargo bound here added too.
    /// </summary>
    private long VolumeAfter(
        StorageInstance storage, ItemId item, long amount, IReadOnlyList<(ItemId Item, long Delta)> change,
        bool countAboard)
    {
        foreach (var (changed, delta) in change)
        {
            if (changed == item)
            {
                amount += delta;
            }
        }

        if (countAboard)
        {
            amount += Aboard(storage.Id, item);
        }

        return amount > 0 && _items.TryGetValue(item, out var known) ? VolumeOf(storage, known, amount) : 0;
    }
}
