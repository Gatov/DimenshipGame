using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// Who may take room in a storage: the co-input rules of
/// <c>docs/superpowers/specs/2026-12-16-co-input-room-design.md</c> (Decisions 1 to 4) written as
/// arithmetic over <see cref="StorageMath"/>. Admission says which queued work a facility buffer
/// keeps room for; the floors say how much (one run's kit of each admitted input and one run's
/// output of each admitted or configured schematic); bookable room says how much a line may load
/// toward the buffer; the run rule says whether a run may start; and the shares say how the room
/// above the floors is split between a run's co-inputs.
/// <para>
/// Every rule measures one sum and nothing else, for one storage <c>S</c> with
/// <c>base(X) = Stock + Aboard + Pending</c>:
/// <c>L = Σ_X Vol_S(max(base(X), Floor(X)))</c>, which fits when
/// <c>L ≤ FullVolume − Returning(S)</c>. It is computed in one private method,
/// <see cref="Sum"/>, that admission, booking, the run rule and the launch all call. The first
/// version of spec Decision 3 held back an idle facility's bulkiest output in booking and not in
/// admission, and a buffer filled to the admission edge then refused even a kit's own missing input,
/// for good; one sum in one method is what keeps a reserve from being counted by one rule and not
/// by another again.
/// </para>
/// <para>
/// A collaborator of its own rather than more of <see cref="StorageMath"/>, which keeps what a
/// storage physically holds and what is aboard or pending: the floors need the queues, and
/// deciding who may take room is a different question from how much room there is. Stateless like
/// the other collaborators and never handed the engine, so an answer cannot depend on how far
/// through a tick the asker is. It reads the state only through <see cref="Resolver"/> (the queues)
/// and <see cref="StorageMath"/> (stock, cargo, runs pending), so it takes no state of its own to
/// read around them. Nothing it derives is saved (spec Decision 5).
/// </para>
/// </summary>
internal sealed class RoomBudget(ContentCatalog catalog, Resolver resolve, StorageMath storage)
{
    /// <summary>The volume the shares and the kit compare against, named once.</summary>
    private const long FullVolume = StorageArchetype.FullVolume;

    /// <summary>
    /// The admitted prefix of the queued work at a storage and its floors (spec Decision 2, rule 3).
    /// The queued work is the unfinished <see cref="Produce"/> tasks on the facilities working out of
    /// the storage, held or not, at any priority, merged across those facilities by task id. For
    /// the first <c>k</c> of them, <c>NeedIn</c> is the most of each item one run of any of their
    /// schematics takes, and <c>NeedOut</c> is the sum, over every facility working out of the
    /// storage (built or not), of the most of each item one run makes of that facility's configured
    /// schematic or of one of those <c>k</c> tasks queued on it. The prefix stops at the first
    /// <c>k</c> whose floors do not fit beside what is already in, aboard and pending.
    /// <para>
    /// A held task stays in the prefix: dropping it and re-inserting it on release is exactly what
    /// could shrink the prefix and strand a later plan's half-delivered kit. Priority does not
    /// reorder it either, for the same reason: the prefix may only lose a task by its finishing,
    /// which is what lets the spec prove it never loses one that is unfinished. A newer, more urgent
    /// order waits behind older kits for admission; the spec puts that price to the owner.
    /// </para>
    /// <para>
    /// The configured schematics are counted at every prefix, the empty one included, built
    /// facility or not, because the seeder configures an unbuilt one and commissioning must add no
    /// reserve. A storage no facility works out of (the main hold, a hangar) admits
    /// <see cref="Admission.None"/>, whose floors are empty; a pad's hold has its dock, which neither
    /// queues runs nor is configured, and admits the same.
    /// </para>
    /// </summary>
    public Admission Admit(StorageId storageId)
    {
        var facilities = storage.WorkingOutOf(storageId);
        if (facilities.Count == 0 || storage.Find(storageId) is null)
        {
            return Admission.None;
        }

        var queued = new List<(TaskInstance Task, int Facility)>();
        for (var f = 0; f < facilities.Count; f++)
        {
            foreach (var task in resolve.Queued(facilities[f]))
            {
                if (!task.IsFinished && task.IsProduce)
                {
                    queued.Add((task, f));
                }
            }
        }

        // Task ids are unique, so this order is total and the unstable sort cannot reorder a tie.
        queued.Sort((a, b) => a.Task.Id.Value.CompareTo(b.Task.Id.Value));

        // One per-item maximum per facility, seeded with its configured schematic's output.
        var outputs = new List<ItemAmount>[facilities.Count];
        for (var f = 0; f < facilities.Count; f++)
        {
            outputs[f] = new List<ItemAmount>();
            if (facilities[f].Configured is { } configured)
            {
                RaiseTo(outputs[f], catalog.Schematics.Get(configured).Output);
            }
        }

        var bases = Base(storageId, countAboard: true);
        var room = FullVolume - storage.ReturningVolume(storageId);
        var admitted = new List<TaskId>();
        var needIn = new List<ItemAmount>();

        foreach (var (task, f) in queued)
        {
            var schematic = catalog.Schematics.Get(task.Produce.Schematic);
            var nextIn = new List<ItemAmount>(needIn);
            foreach (var input in schematic.Inputs)
            {
                RaiseTo(nextIn, input);
            }

            var facilityOut = outputs[f];
            outputs[f] = new List<ItemAmount>(facilityOut);
            RaiseTo(outputs[f], schematic.Output);

            if (Sum(storageId, bases, nextIn, SumOver(outputs)) > room)
            {
                // The floors only grow with the prefix, so no later task can fit where this one
                // did not: the first that does not fit ends the prefix.
                outputs[f] = facilityOut;
                break;
            }

            needIn = nextIn;
            admitted.Add(task.Id);
        }

        return new Admission(admitted, needIn, SumOver(outputs));
    }

    /// <summary>
    /// The kit invariant (spec Decision 2): everything in, aboard and pending, each item topped up
    /// to its floor, fits in the room the storage does not hold back for expeditions away. It is
    /// what every booking and every run's start preserves, and what makes an admitted kit's missing
    /// inputs always bookable (<see cref="Bookable"/>). False for a storage the vessel lacks.
    /// </summary>
    public bool KitHolds(StorageId storageId, Admission admitted) =>
        storage.Find(storageId) is not null
        && Sum(storageId, Base(storageId, countAboard: true), admitted.NeedIn, admitted.NeedOut)
            <= FullVolume - storage.ReturningVolume(storageId);

    /// <summary>
    /// How much of an item a line may book into a storage now: load toward it, counting against its
    /// room from the tick it is loaded (spec Decision 2, rule 1, and Decision 4).
    /// <list type="bullet">
    /// <item>Nothing for an input that some unfinished queued work there takes and no admitted task
    /// does: arriving before its work is admitted, it would fill the room that work's own floor will
    /// need.</item>
    /// <item>By the kit, the most that keeps the one sum within the room:
    /// <c>MostWithin(cap, FullVolume − Returning − other) − base(X)</c>, where <c>other</c> is the
    /// sum over every other item. A booking that tops X up to no more than its floor leaves the sum
    /// unchanged. That reads as "keeps the sum within the room" only while <see cref="KitHolds"/>.
    /// When the sum is already past the room (stock stranded by a cancel, which the kernel never
    /// evicts), it still allows a top-up of X within its floor: as much of X as fits beside every
    /// other item's term, which is less than the floor there. Such a booking raises the sum by
    /// nothing, since X's term stays its floor, and it is physically safe, since every other
    /// item's term is at least the volume it will occupy, so X's new holding fits in what they
    /// leave.</item>
    /// <item>By the share, where the item has one (<see cref="ShareVolume"/>): no booking brings
    /// <c>Stock + Aboard</c> of it past its share. A share is never below a kit.</item>
    /// <item>Nothing where <see cref="StorageMath.Room"/> answers nothing for want of the storage,
    /// the item, its acceptance or any capacity for it.</item>
    /// </list>
    /// <para>
    /// <b>An admitted kit's missing inputs are always bookable.</b> When <see cref="KitHolds"/>,
    /// <c>FullVolume − Returning − other ≥ Vol(Floor(X))</c>, so <c>byKit ≥ Floor(X) − base(X)
    /// ≥ NeedIn(X) − Stock(X) − Aboard(X)</c>, because <c>Pending(X) ≤ NeedOut(X)</c> (a facility
    /// runs one run at a time, and its output is counted in its <c>NeedOut</c>). And
    /// <c>byShare ≥ NeedIn(X) − Stock(X) − Aboard(X)</c>, because a share is at least
    /// <c>Vol(NeedIn(X))</c>. So whatever else fills the buffer, at the admission edge included, the
    /// shortfall of an admitted kit can always load: the step of the spec's liveness argument the
    /// first version of Decision 3 broke, by refusing that shortfall for an idle facility's
    /// hold-back that admission had not counted.
    /// </para>
    /// </summary>
    public long Bookable(StorageId storageId, ItemId item, Admission admitted)
    {
        if (storage.Find(storageId) is null || !storage.CanHold(storageId, item))
        {
            return 0;
        }

        if (!admitted.Takes(item) && QueuedWorkTakes(storageId, item))
        {
            return 0;
        }

        var bases = Base(storageId, countAboard: true);
        var held = StorageMath.AmountIn(bases, item);
        var other = Sum(storageId, bases, admitted.NeedIn, admitted.NeedOut)
            - Term(storageId, item, held, admitted.Floor(item));
        var capacity = storage.CapacityOf(storageId, item);

        var byKit = StorageMath.MostWithin(capacity, FullVolume - storage.ReturningVolume(storageId) - other) - held;
        // A share past the whole volume (a stale admission's kit) is capped there before it is
        // turned into an amount: no booking can pass the whole volume anyway, and MostWithin's
        // product is bounded only for a volume within it.
        var byShare = ShareVolume(storageId, item, admitted) is { } share
            ? StorageMath.MostWithin(capacity, Math.Min(share, FullVolume))
                - (storage.Available(storageId, item) + storage.Aboard(storageId, item))
            : long.MaxValue;

        return Math.Max(0, Math.Min(byKit, byShare));
    }

    /// <summary>
    /// The volume one input of a run's co-inputs may fill a storage to (spec Decision 4), or null
    /// where there is no share: an item no admitted task takes, and any item of a buffer whose
    /// admitted work takes fewer than two distinct inputs, which has no partner to starve.
    /// <para>
    /// The room shared is <c>R = FullVolume − Returning − Σ_Y Vol(NeedOut(Y))</c>, the room left
    /// after the output floors, and it is split in proportion to one run's volume of each input,
    /// <c>w_X = Vol(NeedIn(X))</c>: <c>max(w_X, R × w_X ÷ Σw)</c>, integer division. Without shares
    /// the bulk input takes everything above the kits, the partner arrives one run at a time, and
    /// the facility switches over on every run (the prototype took 14,422 ticks for 6 bulkheads);
    /// the owner ruled out setup hysteresis, so the cure is allocation.
    /// </para>
    /// <para>
    /// A share is never below the kit, <c>w_X</c>, so a share can never refuse an admitted kit its
    /// missing input. On a prefix <see cref="Admit"/> derived, the floors fit, so <c>Σw ≤ R</c> and
    /// the proportion alone is at least the kit; the floor of <c>w_X</c> is reached only by an
    /// admission that has gone stale against the state (the engine holds one for a tick) or one a
    /// caller built. An item above a shrunken share is not removed: it only takes no more until its
    /// runs consume it, and the kit floor keeps those runs fed.
    /// </para>
    /// <para>
    /// Overflow: on a derived prefix every weight is at most the floor's volume, which fits in
    /// <see cref="StorageArchetype.FullVolume"/> (10⁹), and <c>R ≤ 10⁹</c>, so <c>R × w_X ≤ 10¹⁸</c>
    /// fits a long. A weight above the whole volume, from an admission that does not fit at all,
    /// answers the weight before the product is taken: the proportion could never exceed
    /// <c>R ≤ 10⁹</c>, so the maximum is the weight anyway.
    /// </para>
    /// </summary>
    public long? ShareVolume(StorageId storageId, ItemId item, Admission admitted)
    {
        if (admitted.NeedIn.Count < 2 || !admitted.Takes(item))
        {
            return null;
        }

        var shared = FullVolume - storage.ReturningVolume(storageId);
        foreach (var output in admitted.NeedOut)
        {
            shared -= storage.VolumeOf(storageId, output.Item, output.Quantity);
        }

        var weight = 0L;
        var weights = 0L;
        foreach (var input in admitted.NeedIn)
        {
            var volume = storage.VolumeOf(storageId, input.Item, input.Quantity);
            weights += volume;
            if (input.Item == item)
            {
                weight = volume;
            }
        }

        if (weights <= 0)
        {
            // No input's kit takes a whole unit of volume here, so there is nothing to divide in
            // proportion to: each may fill the room shared, as a lone input would.
            return Math.Max(0, shared);
        }

        if (weight > FullVolume)
        {
            return weight;
        }

        // A room shared below nothing (a stale admission's floors past the room) shares nothing,
        // and the kit is the share; clamping first keeps the product from running off the bottom.
        return Math.Max(weight, Math.Max(0, shared) * weight / weights);
    }

    /// <summary>
    /// Whether a fed run may start (spec Decision 2, rule 2): its task is admitted, and the one sum
    /// still fits with its inputs withdrawn from stock and its output added to what is pending. A
    /// run whose output stays within its floor raises the sum by nothing, so a fed admitted run
    /// needs no reserve but its own floor; one whose output item is already in the buffer beyond
    /// its floor waits for that earlier output to leave. Inputs inside their kit free no room for
    /// the output, because their floor holds the room where they were.
    /// <para>
    /// False for a task not in <paramref name="admitted"/>, which is what keeps an unadmitted task
    /// from starting a run or being chosen as a switch-over's target, and for an output the catalog
    /// does not know or the storage has no capacity for: a buffer that cannot hold the thing has
    /// nowhere to put it, and a volume of nothing would otherwise say it fits. It asks nothing about the inputs being present; that is the start check's own
    /// question, asked first, and a withdrawal is taken no further than the stock.
    /// </para>
    /// </summary>
    public bool RunFits(StorageInstance storageInstance, TaskInstance task, Admission admitted)
    {
        if (!task.IsProduce || !admitted.Admits(task.Id))
        {
            return false;
        }

        var storageId = storageInstance.Id;
        var schematic = catalog.Schematics.Get(task.Produce.Schematic);
        if (storage.CapacityOf(storageId, schematic.Output.Item) <= 0)
        {
            return false;
        }

        var bases = Base(storageId, countAboard: true);
        foreach (var input in schematic.Inputs)
        {
            StorageMath.AddTo(bases, input.Item, -Math.Min(input.Quantity, storage.Available(storageId, input.Item)));
        }

        StorageMath.AddTo(bases, schematic.Output.Item, schematic.Output.Quantity);
        return Sum(storageId, bases, admitted.NeedIn, admitted.NeedOut)
            <= FullVolume - storage.ReturningVolume(storageId);
    }

    /// <summary>
    /// Whether several amounts fit in a storage together, beside every room it already owes (spec
    /// Decision 1's launch check): the kit invariant over the storage's live admission with the
    /// amounts added to the base. At a pad's hold or a hangar there are no floors, so it is the
    /// room expeditions away hold back (<see cref="StorageMath.ReturningVolume(StorageId)"/>) and
    /// nothing else, as a launch has always asked; at a facility buffer the reserve it reads is the
    /// floors, the same sum every other rule reads, never a hold-back of its own.
    /// <para>
    /// <paramref name="countAboard"/> counts the cargo aboard lines bound here, which a launch must
    /// (it has booked its room), and a hangar's room at the order must not, because it already adds
    /// every unfinished transfer's undelivered remainder, cargo aboard included.
    /// </para>
    /// <para>
    /// Each item's holding is floored once with its amount added, as the occupancy will read it,
    /// where <see cref="StorageMath.Fits"/> floors each amount apart from the holding; the two agree
    /// wherever neither rounds, and where they differ this one is the occupancy the storage would
    /// show. False for a storage the vessel lacks, an item the catalog does not know and an item the
    /// storage does not accept, as <see cref="StorageMath.Fits"/> answers, and for an item it has no
    /// capacity for, which <see cref="StorageMath.Fits"/> would read as a volume of nothing that
    /// fits.
    /// </para>
    /// </summary>
    public bool FitsBesideReservations(StorageId storageId, IReadOnlyList<ItemAmount> amounts, bool countAboard)
    {
        if (storage.Find(storageId) is null
            || amounts.Any(a => !storage.Knows(a.Item) || !storage.CanHold(storageId, a.Item)))
        {
            return false;
        }

        var admitted = Admit(storageId);
        var bases = Base(storageId, countAboard);
        foreach (var amount in amounts)
        {
            StorageMath.AddTo(bases, amount.Item, amount.Quantity);
        }

        return Sum(storageId, bases, admitted.NeedIn, admitted.NeedOut)
            <= FullVolume - storage.ReturningVolume(storageId);
    }

    /// <summary>
    /// The one sum, <c>L = Σ_X Vol_S(max(base(X), Floor(X)))</c>, over every item the base or a
    /// floor names, in first-seen order: the base's items, then the inputs', then the outputs'.
    /// Each item's volume is floored once, exactly as the occupancy floors a holding, and no
    /// separately rounded volume is ever subtracted, so a check that passes never leaves the
    /// storage over full, and one that is passed never refuses something that fits.
    /// </summary>
    private long Sum(
        StorageId storageId, IReadOnlyList<ItemAmount> bases, IReadOnlyList<ItemAmount> needIn,
        IReadOnlyList<ItemAmount> needOut)
    {
        var items = new List<ItemId>();
        foreach (var tally in new[] { bases, needIn, needOut })
        {
            foreach (var amount in tally)
            {
                if (!items.Contains(amount.Item))
                {
                    items.Add(amount.Item);
                }
            }
        }

        var sum = 0L;
        foreach (var item in items)
        {
            var floor = StorageMath.AmountIn(needIn, item) + StorageMath.AmountIn(needOut, item);
            sum += Term(storageId, item, StorageMath.AmountIn(bases, item), floor);
        }

        return sum;
    }

    /// <summary>One item's part of <see cref="Sum"/>: its base topped up to its floor, floored once.</summary>
    private long Term(StorageId storageId, ItemId item, long held, long floor) =>
        storage.VolumeOf(storageId, item, Math.Max(held, floor));

    /// <summary>
    /// The per-item base of a storage, <c>Stock + Aboard + Pending</c> (spec Decision 2's terms),
    /// in first-seen order: the stock list, then the cargo bound here, then the runs in progress.
    /// Without <paramref name="countAboard"/> the cargo is left out, for the one asker that has
    /// already counted it another way.
    /// </summary>
    private List<ItemAmount> Base(StorageId storageId, bool countAboard)
    {
        var bases = new List<ItemAmount>();
        if (storage.Find(storageId) is { } instance)
        {
            foreach (var stored in instance.Stock)
            {
                StorageMath.AddTo(bases, stored.Item, stored.Amount);
            }
        }

        if (countAboard)
        {
            foreach (var cargo in storage.CargoBoundFor(storageId))
            {
                StorageMath.AddTo(bases, cargo.Item, cargo.Quantity);
            }
        }

        foreach (var pending in storage.RunsPendingAt(storageId))
        {
            StorageMath.AddTo(bases, pending.Item, pending.Quantity);
        }

        return bases;
    }

    /// <summary>
    /// Whether some unfinished queued work at a storage takes the item as an input, admitted or not:
    /// the half of booking rule 1 that keeps an unadmitted kit's input at its source.
    /// </summary>
    private bool QueuedWorkTakes(StorageId storageId, ItemId item)
    {
        foreach (var facility in storage.WorkingOutOf(storageId))
        {
            foreach (var task in resolve.Queued(facility))
            {
                if (task.IsFinished || !task.IsProduce)
                {
                    continue;
                }

                foreach (var input in catalog.Schematics.Get(task.Produce.Schematic).Inputs)
                {
                    if (input.Item == item)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    /// <summary>Raises one item's entry in a per-item maximum to an amount, appending it if unseen.</summary>
    private static void RaiseTo(List<ItemAmount> most, ItemAmount amount)
    {
        for (var i = 0; i < most.Count; i++)
        {
            if (most[i].Item == amount.Item)
            {
                if (amount.Quantity > most[i].Quantity)
                {
                    most[i] = amount;
                }

                return;
            }
        }

        most.Add(amount);
    }

    /// <summary>
    /// The facilities' per-item output maxima summed into one tally, in facility order: two
    /// facilities sharing a buffer each need room for their own run's output.
    /// </summary>
    private static List<ItemAmount> SumOver(IEnumerable<List<ItemAmount>> perFacility)
    {
        var sum = new List<ItemAmount>();
        foreach (var outputs in perFacility)
        {
            foreach (var output in outputs)
            {
                StorageMath.AddTo(sum, output.Item, output.Quantity);
            }
        }

        return sum;
    }
}
