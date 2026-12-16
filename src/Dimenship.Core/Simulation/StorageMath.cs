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
    /// Stock at a storage that no plan holds. <see cref="Available"/> keeps meaning physically
    /// present, which is what fill, room and the snapshot read; this is what a task with no plan,
    /// commissioning and the planner may take.
    /// </summary>
    public long Free(StorageId storage, ItemId item) =>
        Math.Max(0, Available(storage, item) - _state.Claims.HeldAt(storage, item));

    /// <summary>
    /// How much of the preparation material a space being prepared still needs sent, in milli-units:
    /// its price, less what is fitted, the free stock in its buffer, and what every unfinished
    /// transfer of the material into the buffer has still to deliver. Zero for any space that is not
    /// <see cref="SpaceState.Preparing"/>, and never below zero.
    /// <para>
    /// The buffer's <see cref="Free"/> stock and not what is present, because free stock is what the
    /// commissioning phase fits (<c>SimulationEngine.FitSpaces</c>): a bulkhead some plan held there
    /// would be counted toward the space and never fitted, so the remainder ordered around it would
    /// leave the space short for good. One reading, so the two cannot disagree.
    /// </para>
    /// <para>
    /// Read off the task registry and not off the plans, as a hangar's room is: a transfer's
    /// undelivered remainder is both what is ordered and not yet loaded and what is aboard its line,
    /// and a cancel cuts a transfer to what it loaded, so cargo a cancel left on the line still
    /// counts and the remainder ordered after it never sends it twice. A standing transfer has no
    /// quantity and owes nothing here; an order for a space has one. Here, beside the stock it reads,
    /// so the engine's answer and the snapshot's are one sum.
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
        var owed = facility.Space.Price - facility.Space.Fitted - Free(buffer, material);
        foreach (var task in _state.Tasks.All)
        {
            if (task.IsFinished
                || task.Script.Action is not Transfer { Quantity: { } quantity } transfer
                || transfer.To != buffer
                || transfer.Item != material)
            {
                continue;
            }

            owed -= Math.Max(0, quantity - task.MovedQuantity);
        }

        return Math.Max(0, owed);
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
    /// in that item's units. Two items asked in turn are each told about the same free volume;
    /// only one of them can take it.
    /// <para>
    /// The item's own ceiling is not a second check, because it cannot be passed: an amount above
    /// <see cref="CapacityOf"/> would occupy more than the entire storage. One rule, so there is
    /// no pair of rules to disagree.
    /// </para>
    /// </summary>
    public long Room(StorageId storage, ItemId item)
    {
        // A workpiece has no room where it is not accepted (K3). Enqueue already refuses a transfer
        // there; answering 0 keeps the one-answer rule true for a caller that forgets to ask.
        if (!_storages.TryGetValue(storage, out var instance) || !_items.TryGetValue(item, out var known)
            || !_acceptance.Accepts(storage, item))
        {
            return 0;
        }

        return RoomIn(instance, known, OccupiedVolume(instance));
    }

    /// <summary>
    /// How much of an item may be <i>delivered</i> into a storage, which is its free volume less
    /// the room its own facilities need for the output of the run they are set up for.
    /// <para>
    /// Transport asks this and production does not, because production is what the reservation is
    /// being held for. Without it a standing feed fills a buffer to the brim and the facility it
    /// feeds can never place its output: the shipped vessel deadlocked four operational hours in,
    /// permanently, because Matter Mix is less bulky than the Basic Metals it separates into, so
    /// consuming a run's inputs freed less volume than the run's output needed.
    /// </para>
    /// </summary>
    public long RoomForDelivery(StorageId storage, ItemId item)
    {
        if (!_storages.TryGetValue(storage, out var instance) || !_items.TryGetValue(item, out var known)
            || !_acceptance.Accepts(storage, item))
        {
            return 0;
        }

        return RoomIn(instance, known, OccupiedVolume(instance) + ReservedVolume(instance));
    }

    /// <summary>
    /// The volume a storage is holding back for the facilities that work out of it: one run's
    /// output each, at the schematic each is set up for.
    /// <para>
    /// A facility that has never been configured falls back to the schematic of the first task in
    /// its queue, so a fresh campaign reserves from the first tick rather than from whenever the
    /// first run happens to start. A facility with neither reserves nothing, which is right: it
    /// has no output to place.
    /// </para>
    /// <para>
    /// A whole run's output rather than the amount by which it exceeds the run's inputs. The
    /// stronger number is what makes the deadlock impossible instead of merely unlikely: a buffer
    /// filled to the reservation still has room for the output <i>before</i> its inputs are
    /// consumed, so no ordering of deliveries and runs can trap it.
    /// </para>
    /// </summary>
    private long ReservedVolume(StorageInstance storage)
    {
        var reserved = ReturningVolume(storage);
        if (!_facilitiesByStorage.TryGetValue(storage.Id, out var facilities))
        {
            return reserved;
        }

        foreach (var facility in facilities)
        {
            if (!facility.Built)
            {
                continue;
            }

            if (OutputOf(facility) is not { } output || !_items.TryGetValue(output.Item, out var known))
            {
                continue;
            }

            reserved += VolumeOf(storage, known, output.Quantity);
        }

        return reserved;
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
    /// its belt head instead, frozen and visible, and the return lands on its tick.
    /// <para>
    /// The room is held for the whole of <see cref="Mission.IsUnderWay"/>, from the launch to the
    /// landing. A return that is already waiting (<see cref="MissionPhase.Unloading"/>) keeps its
    /// room held, so whatever frees space goes to it before a delivery can take it again.
    /// </para>
    /// </summary>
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
                reserved += VolumeOf(storage, ReturnedYield(mission));
            }

            if (hangar && HangarOf(mission) == storage.Id)
            {
                reserved += VolumeOf(storage, ReturnedBots(mission));
            }
        }

        return reserved;
    }

    /// <summary>
    /// The bots an expedition brings home to its pad's hangar: what went out
    /// (<see cref="Mission.Manifest"/>), whole. The one definition, read both by the room held back
    /// for the return and by the return that lands, so the two can never disagree about it.
    /// </summary>
    public IReadOnlyList<ItemAmount> ReturnedBots(Mission mission) => mission.Manifest;

    /// <summary>
    /// What an expedition brings home to its pad's hold: what its site yields, as
    /// <see cref="SiteWork.YieldsOf"/> caps it by the craft's hold on the pad it launched from. The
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

    /// <summary>What one run of a facility's loaded schematic would produce, if it has one.</summary>
    private ItemAmount? OutputOf(FacilityInstance facility)
    {
        if (facility.Configured is { } configured)
        {
            return _catalog.Schematics.Get(configured).Output;
        }

        foreach (var task in _resolve.Queued(facility))
        {
            if (!task.IsFinished)
            {
                return _catalog.Schematics.Get(task.Produce.Schematic).Output;
            }
        }

        return null;
    }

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
    /// <see cref="RoomIn"/> floors in the same direction, so rounding costs the vessel room rather
    /// than inventing it — which is what keeps a storage from ever coming out over full.
    /// </summary>
    private long VolumeOf(StorageInstance storage, ItemDefinition item, long amount)
    {
        var capacity = CapacityOf(storage, item);
        return capacity <= 0 ? 0 : amount * StorageArchetype.FullVolume / capacity;
    }

    /// <summary>
    /// A free volume, in units of one item. An item the storage has no capacity for gets no room
    /// at all rather than a division: a storage that cannot hold a thing has nowhere to put it.
    /// </summary>
    private long RoomIn(StorageInstance storage, ItemDefinition item, long occupied)
    {
        var capacity = CapacityOf(storage, item);
        if (capacity <= 0)
        {
            return 0;
        }

        var free = StorageArchetype.FullVolume - occupied;
        return free <= 0 ? 0 : free * capacity / StorageArchetype.FullVolume;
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
    /// <paramref name="besideReservations"/> also counts the room the storage already holds back
    /// (<see cref="ReservedVolume"/>), which a launch asks for, so it cannot promise a pad's room
    /// to a return that is already promised elsewhere. A landing return does not: the room held
    /// back is its own.
    /// </para>
    /// <para>
    /// False for a storage the vessel does not have, an item the catalog does not know, and an
    /// item the storage does not accept (a workpiece, K3, or a bot outside a hangar), as
    /// <see cref="Room"/> answers 0 for each. A return depositing past <c>Enqueue</c> relies on
    /// that: it is the one check between a bot and a pad's hold.
    /// </para>
    /// </summary>
    public bool Fits(StorageId storage, IReadOnlyList<ItemAmount> amounts, bool besideReservations = false)
    {
        if (!_storages.TryGetValue(storage, out var instance)
            || amounts.Any(a => !_items.ContainsKey(a.Item) || !_acceptance.Accepts(storage, a.Item)))
        {
            return false;
        }

        var occupied = OccupiedVolume(instance) + VolumeOf(instance, amounts)
            + (besideReservations ? ReservedVolume(instance) : 0);
        return occupied <= StorageArchetype.FullVolume;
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
    /// Whether a run can start in a buffer: the buffer, as the run would leave it, is not over full.
    /// The run is measured the way it happens, inputs withdrawn and output deposited, and the
    /// result is one occupancy (<see cref="OccupancyAfter"/>) compared once with
    /// <see cref="StorageArchetype.FullVolume"/>. The inputs come off the holdings rather than out
    /// of the storage, so a run that turns out not to fit has changed nothing.
    /// <para>
    /// It replaced a room check that subtracted each input's floored volume from the occupancy and
    /// then asked how many units of the output the remainder held. A run whose output takes
    /// exactly its inputs' volume, 25 frames for 50 modules in a buffer full of modules, was
    /// answered 24, because the inputs were floored one at a time and the output once, in the other
    /// direction: it could never start in a completely full buffer, and the feed that filled the
    /// buffer then waited behind it for ever. A holding is floored once, after the run's change,
    /// exactly as <see cref="OccupiedVolume"/> floors it, so what the run leaves is what the next
    /// <see cref="FillPermille"/> will read and a buffer can still never come out over full.
    /// </para>
    /// <para>
    /// False when the catalog does not know the output, or the storage has no capacity for it: a
    /// buffer that cannot hold the thing has nowhere to put it, and a volume of nothing would
    /// otherwise say it fits.
    /// </para>
    /// </summary>
    public bool RunFits(StorageInstance storage, SchematicDefinition schematic)
    {
        if (!_items.TryGetValue(schematic.Output.Item, out var output) || CapacityOf(storage, output) <= 0)
        {
            return false;
        }

        var change = new List<(ItemId Item, long Delta)>(schematic.Inputs.Count + 1);
        foreach (var input in schematic.Inputs)
        {
            change.Add((input.Item, -input.Quantity));
        }

        change.Add((schematic.Output.Item, schematic.Output.Quantity));
        return OccupancyAfter(storage, change) <= StorageArchetype.FullVolume;
    }

    /// <summary>
    /// Whether a finished run's output can be put down: the start check's twin, asked of the same
    /// occupancy. <see cref="RunFits"/> lets a run start when the buffer, as the run leaves it, is
    /// not over full; the deposit has to give the same answer once the inputs are gone, or a run
    /// that was allowed to spend them sits awaiting its deposit for ever. The plain
    /// <see cref="Room"/> it replaced here asks for the output's volume rounded up against the free
    /// volume rounded down, which refuses by one unit exactly where <see cref="RunFits"/>, flooring
    /// the whole holding once, says yes: a buffer full of a bulky input, a third of it consumed, and
    /// one unit of an output that is a third of the buffer, rounded.
    /// <para>
    /// False for an item the catalog does not know and for a storage with no capacity for it, as
    /// <see cref="RunFits"/> answers, and it counts the output's own room only, nothing aboard a
    /// line: the room a transport line is kept out of is held for exactly this deposit.
    /// </para>
    /// </summary>
    public bool DepositFits(StorageInstance storage, ItemId item, long quantity)
    {
        if (!_items.TryGetValue(item, out var known) || CapacityOf(storage, known) <= 0)
        {
            return false;
        }

        return OccupancyAfter(storage, new[] { (item, quantity) }) <= StorageArchetype.FullVolume;
    }

    /// <summary>
    /// The occupancy a storage would read after a signed change to its holdings, in
    /// <see cref="StorageArchetype.FullVolume"/>ths. Each item's resulting holding (what it holds
    /// plus every delta that names it, never below nothing) is floored once through
    /// <see cref="VolumeOf(StorageInstance, ItemDefinition, long)"/>, which is how
    /// <see cref="OccupiedVolume"/> reads a holding, so the answer is what the occupancy would be
    /// had the change been written. Summing floored volumes of the change on its own would round
    /// the same holding twice, which is the defect <see cref="RunFits"/> was written to remove.
    /// An item the catalog does not know takes none, as in <see cref="OccupiedVolume"/>.
    /// </summary>
    private long OccupancyAfter(StorageInstance storage, IReadOnlyList<(ItemId Item, long Delta)> change)
    {
        var occupied = 0L;

        foreach (var stored in storage.Stock)
        {
            occupied += VolumeAfter(storage, stored.Item, stored.Amount, change);
        }

        // An item the storage has never held has no stock entry to find, so it is read from the
        // change; one named twice is counted at its first mention, with every delta summed.
        for (var i = 0; i < change.Count; i++)
        {
            var item = change[i].Item;
            if (storage.Stock.Any(s => s.Item == item) || change.Take(i).Any(c => c.Item == item))
            {
                continue;
            }

            occupied += VolumeAfter(storage, item, 0, change);
        }

        return occupied;
    }

    /// <summary>One item's volume once every delta in the change that names it has been applied.</summary>
    private long VolumeAfter(
        StorageInstance storage, ItemId item, long amount, IReadOnlyList<(ItemId Item, long Delta)> change)
    {
        foreach (var (changed, delta) in change)
        {
            if (changed == item)
            {
                amount += delta;
            }
        }

        return amount > 0 && _items.TryGetValue(item, out var known) ? VolumeOf(storage, known, amount) : 0;
    }
}
