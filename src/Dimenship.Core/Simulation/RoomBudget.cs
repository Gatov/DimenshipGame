using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// Who may take room in a storage: the co-input rules of
/// <c>docs/superpowers/specs/2026-12-16-co-input-room-design.md</c> (Decisions 1 to 4) written as
/// arithmetic over <see cref="StorageMath"/>. Admission says which queued work a facility buffer
/// keeps room for; the floors say how much (one run's kit of each admitted input and one run's
/// output of each admitted schematic, kept per owner); bookable room says how much a line may load
/// toward the buffer, and only the head owner (<see cref="ShareVolume"/>) may book past its own
/// floor, its co-inputs splitting the room above the floors; and the run rule says whether a run
/// may start.
/// <para>
/// Every rule measures one sum and nothing else, for one storage <c>S</c> with, for each owner
/// <c>o</c> (a plan, or none for free stock and work queued by hand),
/// <c>base_o(X) = Stock_o + Aboard_o + Pending_o</c>:
/// <c>L = Σ_X Vol_S(Σ_o max(base_o(X), Floor_o(X)))</c>, which fits when
/// <c>L ≤ FullVolume − Returning(S)</c>. A plan's floor is met by what it holds, carries and is
/// making there, and never by another plan's holding, which claims make unspendable to it: kept
/// per item, a floor read as full while its owner could not withdraw one unit of what filled it,
/// and two plans at one buffer each held what the other's run lacked
/// (<c>docs/reviews/2026-12-16-co-input-room-replays.md</c>, section 2). It is computed in one private method,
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
internal sealed class RoomBudget(ContentCatalog catalog, WorldState state, Resolver resolve, StorageMath storage)
{
    /// <summary>The volume the shares and the kit compare against, named once.</summary>
    private const long FullVolume = StorageArchetype.FullVolume;

    /// <summary>
    /// The admitted prefix of the queued work at a storage and its floors (spec Decision 2, rule 3).
    /// The queued work is the unfinished <see cref="Produce"/> tasks on the facilities working out of
    /// the storage, held or not, at any priority, merged across those facilities by task id. For
    /// the first <c>k</c> of them, each owner's <c>NeedIn</c> is the most of each item one run of
    /// any of its schematics takes, counting only tasks with a run still to start, and its
    /// <c>NeedOut</c> is the sum, over the facilities, of the most of each item one run of its
    /// tasks queued there makes. The prefix stops at the first <c>k</c> whose floors do not fit
    /// beside what is already in, aboard and pending.
    /// <para>
    /// A held task stays in the prefix: dropping it and re-inserting it on release is exactly what
    /// could shrink the prefix and strand a later plan's half-delivered kit. Priority does not
    /// reorder it either, for the same reason: the prefix may only lose a task by its finishing,
    /// which is what lets the spec prove it never loses one that is unfinished. A newer, more urgent
    /// order waits behind older kits for admission; the spec puts that price to the owner.
    /// </para>
    /// <para>
    /// A facility's configured schematic keeps no floor. Counted at every prefix, it held room for
    /// work nobody had ordered: Factory Alpha set up for a reactor unit kept half its buffer for
    /// one, and a factory unit queued behind it (500 + 500 + its metals, past the whole buffer)
    /// was never admitted, so the set-up never changed. An output in progress belongs to an
    /// unfinished task, which the prefix keeps, so nothing pending is left without its floor. The
    /// price is a buffer filled to the brim with an input while nothing there was queued: a run
    /// queued afterwards finds no room for its output, as stock stranded by a cancel does (spec,
    /// "The precondition the kernel cannot supply"). A storage no facility works out of (the main hold, a hangar) admits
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

        var parts = Parts(storageId, countAboard: true);
        var room = FullVolume - storage.ReturningVolume(storageId);
        var admitted = new List<TaskId>();
        var kits = new List<OwnerKit>();

        foreach (var (task, f) in queued)
        {
            var owner = OwnerOf(task.Id);
            var schematic = catalog.Schematics.Get(task.Produce.Schematic);
            var next = kits.Select(k => k.Copy()).ToList();
            var kit = next.Find(k => k.Owner == owner);
            if (kit is null)
            {
                kit = new OwnerKit(owner, facilities.Count);
                next.Add(kit);
            }

            if (HasRunToStart(task))
            {
                foreach (var input in schematic.Inputs)
                {
                    RaiseTo(kit.NeedIn, input);
                }
            }

            if (HasRunToCome(task))
            {
                RaiseTo(kit.Outputs[f], schematic.Output);
            }

            if (Sum(storageId, parts, Floors(next)) > room)
            {
                // The floors only grow with the prefix, so no later task can fit where this one
                // did not: the first that does not fit ends the prefix.
                break;
            }

            kits = next;
            admitted.Add(task.Id);
        }

        var floors = Floors(kits);
        var needIn = new List<ItemAmount>();
        var needOut = new List<ItemAmount>();
        foreach (var floor in floors)
        {
            foreach (var input in floor.NeedIn)
            {
                StorageMath.AddTo(needIn, input.Item, input.Quantity);
            }

            foreach (var output in floor.NeedOut)
            {
                StorageMath.AddTo(needOut, output.Item, output.Quantity);
            }
        }

        return new Admission(admitted, floors, needIn, needOut);
    }

    /// <summary>
    /// The kit invariant (spec Decision 2): everything in, aboard and pending, each item topped up
    /// to its floor, fits in the room the storage does not hold back for expeditions away. It is
    /// what every booking and every run's start preserves, and what makes an admitted kit's missing
    /// inputs always bookable (<see cref="Bookable"/>). False for a storage the vessel lacks.
    /// </summary>
    public bool KitHolds(StorageId storageId, Admission admitted) =>
        storage.Find(storageId) is not null
        && Sum(storageId, Parts(storageId, countAboard: true), admitted.Kits)
            <= FullVolume - storage.ReturningVolume(storageId);

    /// <summary>
    /// How much of an item a line may book into a storage now: load toward it, counting against its
    /// room from the tick it is loaded (spec Decision 2, rule 1, and Decision 4).
    /// <list type="bullet">
    /// <item>Nothing for an input that some unfinished queued work there takes and no admitted task
    /// of the booking owner does: arriving before its work is admitted, it would fill the room that
    /// work's own floor will need. Another plan's admitted kit is no licence, or a later plan
    /// stocks up ahead of its own admission and claims the stock where an earlier kit needed the
    /// room.</item>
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
    /// <item>By the head: the owner of the first admitted task that is not held (the first
    /// admitted owner, where every admitted task is held) books above its floor, each of its inputs
    /// that arrive by line capped at its share of the room every other term leaves (spec Decision 4,
    /// taken within the head). Every other owner books to its own floor and no further. Kits stay
    /// reserved for all, so this decides only who batches: with the room above the floors split
    /// between every admitted plan, the running plan got one run's inputs at a time and Factory
    /// Alpha changed over between its two schematics on every run (e1-c, 47 changeovers where the
    /// base had 16).</item>
    /// <item>Nothing where <see cref="StorageMath.Room"/> answers nothing for want of the storage,
    /// the item, its acceptance or any capacity for it.</item>
    /// </list>
    /// <para>
    /// <b>An admitted kit's missing inputs are always bookable by its owner.</b> When
    /// <see cref="KitHolds"/>, the owner's term is at least its floor, so
    /// <c>byKit ≥ Floor_o(X) − base_o(X) ≥ NeedIn_o(X) − Stock_o(X) − Aboard_o(X)</c>, because
    /// <c>Pending_o(X) ≤ NeedOut_o(X)</c> (a facility runs one run at a time, its output is its
    /// task's owner's, and that task is admitted). And the share side is never below the same
    /// shortfall, for the head and every other owner alike. So whatever else fills the buffer, at the admission edge included, the
    /// shortfall of an admitted kit can always load: the step of the spec's liveness argument the
    /// first version of Decision 3 broke, by refusing that shortfall for an idle facility's
    /// hold-back that admission had not counted.
    /// </para>
    /// <para>
    /// Work queued by hand is the one owner whose term is not <c>max(base, floor)</c>: its floor
    /// counts every plan's stock above that plan's own floor as already there (spec Decision 2's
    /// hand-queued floor), so a reallocation of free stock to a claim never raises the sum. Its
    /// bookable shortfall is then less by that surplus, which it cannot spend: it waits for the
    /// plans to draw the surplus down, a wait on another plan's claim and never on room.
    /// </para>
    /// </summary>
    public long Bookable(StorageId storageId, ItemId item, Admission admitted, PlanId? owner = null)
    {
        if (storage.Find(storageId) is null || !storage.CanHold(storageId, item))
        {
            return 0;
        }

        var kit = admitted.KitOf(owner);
        var ownKit = kit is not null && kit.Takes(item);
        if (!ownKit && QueuedWorkTakes(storageId, item))
        {
            return 0;
        }

        var parts = Parts(storageId, countAboard: true);
        var effective = Effective(parts, admitted.Kits);
        var own = Part(parts, owner);
        var ownBase = StorageMath.AmountIn(own, item);
        var ownTerm = owner is null
            ? NoneContribution(parts, admitted.Kits, item)
            : Math.Max(ownBase, kit?.Floor(item) ?? 0);
        var all = StorageMath.AmountIn(effective, item);
        var other = SumOf(storageId, effective) - storage.VolumeOf(storageId, item, all);
        var capacity = storage.CapacityOf(storageId, item);

        // As if this owner's term were its base alone: the room up to its floor is its own.
        var byKit = StorageMath.MostWithin(capacity, FullVolume - storage.ReturningVolume(storageId) - other)
            - (all - ownTerm + ownBase);
        if (!ownKit)
        {
            // Rule 1 let it through: nothing queued here takes the item, so no kit and no share.
            return Math.Max(0, byKit);
        }

        // The head owner books above its floor, within its own shares; every other owner books to
        // its floor only. Kits stay reserved for all, so this only decides who batches.
        var shortfall = StorageMath.AmountIn(kit!.NeedIn, item) - OwnStockAndCargo(storageId, item, owner);
        long byShare;
        if (HeadOwner(admitted) is var head && head.Found && head.Owner == owner)
        {
            byShare = HeadShare(storageId, item, kit, effective, parts, owner) is { } share
                ? StorageMath.MostWithin(capacity, Math.Min(share, FullVolume)) - OwnStockAndCargo(storageId, item, owner)
                : long.MaxValue;
        }
        else
        {
            byShare = long.MinValue;
        }

        byShare = Math.Max(byShare, shortfall);
        return Math.Max(0, Math.Min(byKit, byShare));
    }

    /// <summary>
    /// The volume one of the head owner's inputs may fill a storage to (spec Decision 4, taken within
    /// the head), or null where it has no share: no admitted work, an owner other than the head, or
    /// an item that is not one of two or more inputs the head's admitted work takes here and does not
    /// also make here. Every other owner books to its own floor and never reads a share.
    /// <para>
    /// The room shared is what every other term of the sum leaves: <c>FullVolume − Returning</c>
    /// less the sum, with the head's own terms for the split inputs given back down to their floors'
    /// output part. It is split in proportion to one run's volume of each split input,
    /// <c>w_X = Vol(NeedIn_head(X))</c>: <c>max(w_X, R × w_X ÷ Σw)</c>, integer division. Without a
    /// share the bulk input takes everything above the kits, its partner arrives one run at a time,
    /// and the facility switches over on every run (the prototype took 14,422 ticks for 6 bulkheads);
    /// the owner ruled out setup hysteresis, so the cure is allocation.
    /// </para>
    /// <para>
    /// Why the head alone. Split between every admitted plan, the room above the floors left the
    /// running plan one run's inputs at a time, and Factory Alpha changed over between its two
    /// schematics on every run (e1-c, 47 changeovers where the base had 16). Why only inputs that
    /// arrive by line: one the head also makes here arrives by deposit, and weighting it only shrank
    /// its partners' shares (with the robot module weighted beside the frames' components, Factory
    /// Alpha still changed over 31 times).
    /// </para>
    /// <para>
    /// A share is never below the kit, <c>w_X</c>, so a share can never refuse the head its own
    /// missing input; <see cref="Bookable"/> exempts that shortfall besides. An item above a shrunken
    /// share is not removed: it only takes no more until its runs consume it, and the kit floor keeps
    /// those runs fed. Overflow: on a derived prefix every weight is at most a floor's volume
    /// (≤ 10⁹), and so is the room, so <c>R × w_X ≤ 10¹⁸</c> fits a long; a weight past the whole
    /// volume, from an admission that does not fit at all, answers the weight before the product is
    /// taken, which is what the maximum would answer anyway.
    /// </para>
    /// </summary>
    public long? ShareVolume(StorageId storageId, ItemId item, Admission admitted)
    {
        if (storage.Find(storageId) is null || HeadOwner(admitted) is not { Found: true } head
            || admitted.KitOf(head.Owner) is not { } kit)
        {
            return null;
        }

        var parts = Parts(storageId, countAboard: true);
        return HeadShare(storageId, item, kit, Effective(parts, admitted.Kits), parts, head.Owner);
    }

    /// <summary>
    /// The owner of the first admitted task, in task-id order, that is not held: the plan the
    /// buffer is working for. A held plan is skipped, so a hold never keeps the room above the
    /// floors from work that will run. Where every admitted task is held there is no such work,
    /// and the first admitted owner is the head, so a feed into a held run's buffer is not refused
    /// for want of a head.
    /// </summary>
    private (bool Found, PlanId? Owner) HeadOwner(Admission admitted)
    {
        foreach (var id in admitted.Tasks)
        {
            if (state.Tasks.Task(id) is { } task && !resolve.IsHeld(task))
            {
                return (true, OwnerOf(id));
            }
        }

        return admitted.Tasks.Count > 0 ? (true, OwnerOf(admitted.Tasks[0])) : (false, null);
    }

    /// <summary><see cref="ShareVolume"/> over a base and its terms the caller has already derived.</summary>
    private long? HeadShare(
        StorageId storageId, ItemId item, KitFloor kit, List<ItemAmount> effective,
        List<(PlanId? Owner, List<ItemAmount> Base)> parts, PlanId? owner)
    {
        var arriving = kit.NeedIn.Where(i => StorageMath.AmountIn(kit.NeedOut, i.Item) == 0).ToList();
        if (arriving.Count < 2 || !arriving.Exists(i => i.Item == item))
        {
            return null;
        }

        var own = Part(parts, owner);
        var shared = FullVolume - storage.ReturningVolume(storageId) - SumOf(storageId, effective);
        var weight = 0L;
        var weights = 0L;
        foreach (var input in arriving)
        {
            // Give back what the head's own terms for the split inputs take, down to the floors'
            // output part, so the room shared is everything else's leftover.
            var term = Math.Max(StorageMath.AmountIn(own, input.Item), kit.Floor(input.Item));
            shared += storage.VolumeOf(storageId, input.Item, term)
                - storage.VolumeOf(storageId, input.Item, kit.Floor(input.Item) - input.Quantity);

            var volume = storage.VolumeOf(storageId, input.Item, input.Quantity);
            weights += volume;
            if (input.Item == item)
            {
                weight = volume;
            }
        }

        if (weights <= 0)
        {
            // No split input's kit takes a whole unit of volume here, so there is nothing to divide
            // in proportion to: each may fill the room shared, as a lone input would.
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
    /// Its inputs come out of its plan's holding first and free stock after, as the withdrawal
    /// takes them, and its output is its plan's.
    /// </para>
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

        var owner = OwnerOf(task.Id);
        var parts = Parts(storageId, countAboard: true);
        var own = Part(parts, owner);
        var free = Part(parts, null);
        foreach (var input in schematic.Inputs)
        {
            var left = Math.Min(input.Quantity, storage.Available(storageId, input.Item));
            if (owner is { } plan)
            {
                var fromOwn = Math.Min(left, state.Claims.Held(plan, storageId, input.Item));
                StorageMath.AddTo(own, input.Item, -fromOwn);
                left -= fromOwn;
            }

            StorageMath.AddTo(free, input.Item, -left);
        }

        StorageMath.AddTo(own, schematic.Output.Item, schematic.Output.Quantity);
        return Sum(storageId, parts, admitted.Kits) <= FullVolume - storage.ReturningVolume(storageId);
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
        var parts = Parts(storageId, countAboard);
        var free = Part(parts, null);
        foreach (var amount in amounts)
        {
            StorageMath.AddTo(free, amount.Item, amount.Quantity);
        }

        return Sum(storageId, parts, admitted.Kits) <= FullVolume - storage.ReturningVolume(storageId);
    }

    /// <summary>
    /// The one sum, <c>L = Σ_X Vol_S(Σ_owner max(base_owner(X), Floor_owner(X)))</c>, over every item
    /// a base or a floor names. Each item's volume is floored once, exactly as the occupancy floors
    /// a holding, and no separately rounded volume is ever subtracted, so a check that passes never
    /// leaves the storage over full, and one that is passed never refuses something that fits.
    /// </summary>
    private long Sum(StorageId storageId, List<(PlanId? Owner, List<ItemAmount> Base)> parts, IReadOnlyList<KitFloor> kits) =>
        SumOf(storageId, Effective(parts, kits));

    private long SumOf(StorageId storageId, List<ItemAmount> effective)
    {
        var sum = 0L;
        foreach (var amount in effective)
        {
            sum += storage.VolumeOf(storageId, amount.Item, amount.Quantity);
        }

        return sum;
    }

    /// <summary>
    /// Per item, each owner's base topped up to that owner's floor, summed over the owners: what
    /// the storage must have room for. An owner's floor is met by its own stock, cargo and pending
    /// output only, never by another plan's holding it may not spend.
    /// </summary>
    private static List<ItemAmount> Effective(List<(PlanId? Owner, List<ItemAmount> Base)> parts, IReadOnlyList<KitFloor> kits)
    {
        var effective = new List<ItemAmount>();
        foreach (var (owner, bases) in parts)
        {
            var kit = FindKit(kits, owner);
            foreach (var amount in bases)
            {
                StorageMath.AddTo(effective, amount.Item, Math.Max(amount.Quantity, kit?.Floor(amount.Item) ?? 0));
            }

            if (kit is not null)
            {
                AddFloorsNotIn(effective, bases, kit.NeedIn, kit);
                AddFloorsNotIn(effective, bases, kit.NeedOut, kit);
            }
        }

        foreach (var kit in kits)
        {
            if (parts.Exists(p => p.Owner == kit.Owner))
            {
                continue;
            }

            var none = new List<ItemAmount>();
            AddFloorsNotIn(effective, none, kit.NeedIn, kit);
            AddFloorsNotIn(effective, none, kit.NeedOut, kit);
        }

        // Work queued by hand is the residual owner: its floor is met by free stock and by every
        // plan's stock above that plan's own floor. Free stock offered to a plan's claim then moves
        // between two things the sum already counts alike, so a reallocation never raises it.
        if (FindKit(kits, null) is { } handKit)
        {
            foreach (var item in handKit.NeedIn.Select(i => i.Item).Concat(handKit.NeedOut.Select(o => o.Item)).Distinct().ToList())
            {
                var naive = Math.Max(StorageMath.AmountIn(Part(parts, null), item), handKit.Floor(item));
                StorageMath.AddTo(effective, item, NoneContribution(parts, kits, item) - naive);
            }
        }

        return effective;
    }

    /// <summary>
    /// What the owner "none" adds to one item's term: its base topped up to its floor, where the
    /// floor counts every plan's stock above that plan's own floor as already there,
    /// <c>max(base_none + S, Floor_none) − S</c>. Hand-queued work cannot withdraw that surplus, so
    /// its kit may wait for the plans to draw it down: a wait on another plan's claim, which the
    /// spec allows, and never one on room.
    /// </summary>
    private static long NoneContribution(List<(PlanId? Owner, List<ItemAmount> Base)> parts, IReadOnlyList<KitFloor> kits, ItemId item)
    {
        var surplus = 0L;
        foreach (var (owner, bases) in parts)
        {
            if (owner is null)
            {
                continue;
            }

            surplus += Math.Max(0, StorageMath.AmountIn(bases, item) - (FindKit(kits, owner)?.Floor(item) ?? 0));
        }

        var own = StorageMath.AmountIn(Part(parts, null), item);
        var floor = FindKit(kits, null)?.Floor(item) ?? 0;
        return Math.Max(own + surplus, floor) - surplus;
    }

    /// <summary>Adds an owner's floor of each item its base does not name, once per item.</summary>
    private static void AddFloorsNotIn(List<ItemAmount> effective, List<ItemAmount> bases, IReadOnlyList<ItemAmount> needs, KitFloor kit)
    {
        foreach (var need in needs)
        {
            if (bases.Exists(b => b.Item == need.Item))
            {
                continue;
            }

            // An item in both NeedIn and NeedOut is added once, when NeedIn names it.
            if (!ReferenceEquals(needs, kit.NeedIn) && StorageMath.AmountIn(kit.NeedIn, need.Item) > 0)
            {
                continue;
            }

            StorageMath.AddTo(effective, need.Item, kit.Floor(need.Item));
        }
    }

    private static KitFloor? FindKit(IReadOnlyList<KitFloor> kits, PlanId? owner)
    {
        foreach (var kit in kits)
        {
            if (kit.Owner == owner)
            {
                return kit;
            }
        }

        return null;
    }

    /// <summary>
    /// The base of a storage split by owner (spec Decision 2's terms, kept per plan): each plan's
    /// holding, the cargo its transfers loaded and the output of its run in progress; and, under
    /// no owner, the free stock and the cargo and runs of work queued by hand. Without
    /// <paramref name="countAboard"/> the cargo is left out, for the one asker that has already
    /// counted it another way. The free part is always first, so it exists to be added to.
    /// </summary>
    private List<(PlanId? Owner, List<ItemAmount> Base)> Parts(StorageId storageId, bool countAboard)
    {
        var parts = new List<(PlanId? Owner, List<ItemAmount> Base)> { (null, new List<ItemAmount>()) };
        if (storage.Find(storageId) is { } instance)
        {
            foreach (var stored in instance.Stock)
            {
                StorageMath.AddTo(parts[0].Base, stored.Item, stored.Amount);
            }

            foreach (var (plan, at, item, held) in state.Claims.Entries)
            {
                if (at != storageId || held <= 0)
                {
                    continue;
                }

                var moved = Math.Min(held, StorageMath.AmountIn(parts[0].Base, item));
                StorageMath.AddTo(parts[0].Base, item, -moved);
                StorageMath.AddTo(Part(parts, plan), item, moved);
            }
        }

        if (countAboard)
        {
            foreach (var slot in storage.SlotsBoundFor(storageId))
            {
                StorageMath.AddTo(Part(parts, OwnerOf(slot.Task)), slot.Item, slot.Quantity);
            }
        }

        foreach (var facility in storage.WorkingOutOf(storageId))
        {
            if (!facility.Built
                || resolve.CurrentOf(facility) is not { IsProduce: true } task
                || !(task.RunActive || task.RunAwaitingDeposit))
            {
                continue;
            }

            var output = catalog.Schematics.Get(task.Produce.Schematic).Output;
            StorageMath.AddTo(Part(parts, OwnerOf(task.Id)), output.Item, output.Quantity);
        }

        return parts;
    }

    /// <summary>One owner's base, added to the parts if it is not there yet.</summary>
    private static List<ItemAmount> Part(List<(PlanId? Owner, List<ItemAmount> Base)> parts, PlanId? owner)
    {
        foreach (var part in parts)
        {
            if (part.Owner == owner)
            {
                return part.Base;
            }
        }

        var added = new List<ItemAmount>();
        parts.Add((owner, added));
        return added;
    }

    /// <summary>An owner's stock and cargo aboard of one item: its holding, or the free stock for no owner.</summary>
    private long OwnStockAndCargo(StorageId storageId, ItemId item, PlanId? owner)
    {
        var stock = owner is { } plan
            ? state.Claims.Held(plan, storageId, item)
            : storage.Free(storageId, item);
        foreach (var slot in storage.SlotsBoundFor(storageId))
        {
            if (slot.Item == item && OwnerOf(slot.Task) == owner)
            {
                stock += slot.Quantity;
            }
        }

        return stock;
    }

    private PlanId? OwnerOf(TaskId task) => state.Plans.Owning(task)?.Id;

    /// <summary>
    /// Whether a task has a run it has not started. One that has not is owed no kit: its last run
    /// took its inputs at its start. Counting a kit for it anyway would hold room for inputs nothing
    /// will withdraw, and when a cancel cuts a plan to its run in progress and lets its holdings go
    /// free, that kit would stop being met by the plan's own stock and the sum would rise.
    /// </summary>
    private static bool HasRunToStart(TaskInstance task) =>
        task.Produce.Runs is not { } runs || task.CompletedRuns + (task.RunActive ? 1 : 0) < runs;

    /// <summary>
    /// Whether a task will still deposit anything: a run to start, or one in progress or awaiting
    /// its deposit. One that will not is a cut task a switch-over is still loading toward, which a
    /// cut leaves unfinished until the countdown ends (D1, Decision 4). Its output floor would hold
    /// room for a deposit that never comes, and when the cut plan's holding of that output went free
    /// the floor stopped being met by it and the sum rose for the switch-over's length (fix round 1).
    /// </summary>
    private static bool HasRunToCome(TaskInstance task) =>
        HasRunToStart(task) || task.RunActive || task.RunAwaitingDeposit;

    /// <summary>The floors of each owner, its outputs summed over the facilities.</summary>
    private static List<KitFloor> Floors(List<OwnerKit> kits) =>
        kits.Select(k => new KitFloor(k.Owner, k.NeedIn, SumOver(k.Outputs))).ToList();

    /// <summary>One owner's floors while a prefix is built: inputs a per-item maximum, outputs one per facility.</summary>
    private sealed class OwnerKit(PlanId? owner, int facilities)
    {
        public PlanId? Owner { get; } = owner;

        public List<ItemAmount> NeedIn { get; private init; } = new();

        public List<ItemAmount>[] Outputs { get; private init; } =
            Enumerable.Range(0, facilities).Select(_ => new List<ItemAmount>()).ToArray();

        public OwnerKit Copy() => new(Owner, 0)
        {
            NeedIn = new List<ItemAmount>(NeedIn),
            Outputs = Outputs.Select(o => new List<ItemAmount>(o)).ToArray(),
        };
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
