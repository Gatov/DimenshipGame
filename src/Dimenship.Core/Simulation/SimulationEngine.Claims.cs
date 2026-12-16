using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

public sealed partial class SimulationEngine
{
    /// <summary>
    /// What one task may withdraw from a storage: its plan's holding there plus free stock, or free
    /// stock alone for a task with no plan. Never another plan's holding (D3, Decision 5).
    /// </summary>
    private long Spendable(TaskInstance task, StorageId storage, ItemId item)
    {
        var own = State.Plans.Owning(task.Id) is { } plan ? State.Claims.Held(plan.Id, storage, item) : 0;
        return own + Free(storage, item);
    }

    /// <summary>
    /// A withdrawal by a plan's task draws its plan's holding first. What it draws beyond that is
    /// free stock the plan did not make, which covers part of its need there; the place is noted for
    /// <see cref="SettleCover"/>, which stops the plan making the copy it no longer needs.
    /// </summary>
    private void ConsumeHeld(TaskInstance task, StorageId storage, ItemId item, long quantity)
    {
        if (State.Plans.Owning(task.Id) is not { } plan)
        {
            return;
        }

        var held = State.Claims.Held(plan.Id, storage, item);
        if (held > 0)
        {
            State.Claims.Change(plan.Id, storage, item, -Math.Min(held, quantity));
        }

        if (quantity > held && plan.State == PlanState.Active && IsFacilityBuffer(storage))
        {
            _covered.Add((plan.Id.Value, storage.Value, item.Value));
        }
    }

    private bool IsFacilityBuffer(StorageId storage)
    {
        foreach (var facility in State.Vessel.Facilities)
        {
            if (facility.LocalStorage == storage)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Where a plan's task drew free stock this phase, in (plan, storage, item) order: the one
    /// piece of per-tick scratch the claims keep. <see cref="SettleCover"/> empties it at the end
    /// of the phase that filled it, so it is always empty between ticks and nothing of it can need
    /// saving.
    /// </summary>
    private readonly SortedSet<(long Plan, string Storage, string Item)> _covered = new(
        Comparer<(long Plan, string Storage, string Item)>.Create((a, b) =>
        {
            var byPlan = a.Plan.CompareTo(b.Plan);
            if (byPlan != 0)
            {
                return byPlan;
            }

            var byStorage = string.CompareOrdinal(a.Storage, b.Storage);
            return byStorage != 0 ? byStorage : string.CompareOrdinal(a.Item, b.Item);
        }));

    /// <summary>
    /// A plan covered by stock it did not make stops making the rest (co-input spec, Decision 2 as
    /// revised in fix round 1). Run at the end of the transport phase and of the production phase,
    /// over every facility buffer where a plan's task drew free stock in it, in (plan, storage,
    /// item) order.
    /// <para>
    /// Drawing free stock lowers a plan's need without lowering what its own work will bring, so
    /// its own later arrivals there come in beyond need and are freed. Freed while its run's output
    /// floor still counts them, they raised the one sum, and a cancel beside two orders left a frame
    /// waiting for good at a buffer 98% full (<c>CoInputRoomTests.ACancelledOrdersKit_...</c>). So
    /// the surplus is never made: the plan's unstarted runs making the item there are cut, by
    /// whole runs and last task first, through <see cref="ApplyCut"/>, as a cancel cuts them. Where
    /// the plan makes none of it there, its unloaded transfers bringing it are cut instead, and the
    /// buffer they come from is settled in turn, which carries the cut up a workpiece chain. Each
    /// cut run lowers the need for its inputs, so those are settled too: a holding beyond need goes
    /// back to allocation, as an amend's does, and an input's own feed is cut.
    /// </para>
    /// <para>
    /// The hold is never cut for cover. No room is kept there, and a plan's leg that loads free
    /// stock in the hold may be loading a finished order's goods, which the plan's own work then
    /// brings back, as it always did. Cut there, the plan would stop making its own and those goods
    /// would be gone for good.
    /// </para>
    /// <para>
    /// A cut only lowers floors and never takes back what a plan holds within its need, so it never
    /// raises the sum. What is left over is less than one run's output. Where free stock beside it
    /// makes up the rest of a run, one more run is cut and the plan claims the difference, which
    /// is exact; otherwise the left-over is the one surplus still made, and the spec's proof bounds
    /// it. Cutting the extra run without the free stock to cover it was rejected: a shortfall nothing
    /// free can fill is a wait for good of its own.
    /// </para>
    /// </summary>
    private void SettleCover()
    {
        if (_covered.Count == 0)
        {
            return;
        }

        var places = _covered.ToList();
        _covered.Clear();
        SettleAt(places);
    }

    /// <summary>
    /// Settles every facility buffer and item a plan's live work touches (fix round 2): what its runs
    /// take and make there, and what its legs bring there or carry away. Run after an accepted amend
    /// and an accepted move, the two commands that change a plan's need without new stock arriving.
    /// An amend replans against the hold and nets nothing the plan already holds in a buffer, so the
    /// holding plus its new work could pass the need by up to that holding; its runs drew their own
    /// holding, no free stock was drawn, and nothing cut the surplus, which waited for good behind the
    /// press that would have carried it away (<c>CoInputRoomTests.AnAmendDown_...</c>). A move keeps
    /// need and inbound together at every buffer, so for it this finds nothing, and runs as the net
    /// for a change that one day does not.
    /// </summary>
    private void SettlePlan(CommittedPlan plan)
    {
        if (plan.State != PlanState.Active)
        {
            return;
        }

        var places = new SortedSet<(long Plan, string Storage, string Item)>(_covered.Comparer);
        foreach (var id in plan.SpawnedTasks)
        {
            if (State.Tasks.Task(id) is not { IsFinished: false } task)
            {
                continue;
            }

            if (task.IsProduce && _facilitiesById.TryGetValue(task.ExecutorId, out var facility))
            {
                var schematic = Catalog.Schematics.Get(task.Produce.Schematic);
                foreach (var input in schematic.Inputs)
                {
                    places.Add((plan.Id.Value, facility.LocalStorage.Value, input.Item.Value));
                }

                places.Add((plan.Id.Value, facility.LocalStorage.Value, schematic.Output.Item.Value));
            }
            else if (task.IsTransfer)
            {
                foreach (var end in new[] { task.Transfer.From, task.Transfer.To })
                {
                    if (IsFacilityBuffer(end))
                    {
                        places.Add((plan.Id.Value, end.Value, task.Transfer.Item.Value));
                    }
                }
            }
        }

        SettleAt(places.ToList());
    }

    /// <summary>
    /// Free stock at a facility buffer that queued work there takes is cover for the earliest plan in
    /// the queue that takes it (fix round 2, the designer's ruling, widened from admitted work to
    /// queued work as below). Run once a tick, after expeditions and before admission. For each
    /// buffer, in facility order, and each item with free stock there, in catalog order, the
    /// unfinished <see cref="Produce"/> tasks working out of the buffer are walked in task-id order,
    /// as admission walks them; the first with a run still to start that takes the item as an input
    /// is its taker. A plan's task claims the free stock up to the plan's need there, and the plan's
    /// own making of it is then cut by <see cref="CutCover"/>, as any cover is; what is left goes to
    /// the next taker. A held plan is passed over, as allocation passes it over; a task queued by hand
    /// ends the walk, because it spends free stock as it is.
    /// <para>
    /// Without it one order alone waited for good beside free stock its own runs would spend: a
    /// cancelled order left Factory Alpha's buffer full of Component and technical materials, the
    /// new order's kit floor was counted on top of them, and its run and its feeds read
    /// <see cref="PostponeReason.DestinationFull"/> with every room rule holding
    /// (<c>CoInputRoomTests.AnOrderAlone_BesideFreeStockItsRunsTake_...</c>). The ruling named the
    /// earliest <i>admitted</i> plan; that plan was not admitted, because its floor did not fit
    /// beside the free stock, so queued work is what must be walked. Claiming free stock for a plan
    /// never raises the one sum, admitted or not: below its floor the stock now meets the floor it
    /// sat beside, and above it the stock is that plan's surplus, counted as it was. The cut that
    /// follows only lowers floors. Free stock no queued work there takes stays where it is: the
    /// spec's stranded case.
    /// </para>
    /// </summary>
    private void ClaimQueuedCover()
    {
        List<(long Plan, string Storage, string Item)>? places = null;
        var seen = new HashSet<StorageId>();
        foreach (var facility in State.Vessel.Facilities)
        {
            var storage = facility.LocalStorage;
            if (!seen.Add(storage) || _storage.Find(storage) is null)
            {
                continue;
            }

            var queued = new List<TaskInstance>();
            foreach (var worker in _storage.WorkingOutOf(storage))
            {
                foreach (var task in _resolve.Queued(worker))
                {
                    if (!task.IsFinished && task.IsProduce)
                    {
                        queued.Add(task);
                    }
                }
            }

            if (queued.Count == 0)
            {
                continue;
            }

            queued.Sort((a, b) => a.Id.Value.CompareTo(b.Id.Value));
            foreach (var item in Catalog.Items)
            {
                var free = Free(storage, item.Id);
                if (free <= 0)
                {
                    continue;
                }

                foreach (var task in queued)
                {
                    if (!TakesWithRunToStart(task, item.Id))
                    {
                        continue;
                    }

                    if (State.Plans.Owning(task.Id) is not { } plan)
                    {
                        break;
                    }

                    if (plan.State != PlanState.Active || plan.Held)
                    {
                        continue;
                    }

                    var take = Math.Min(free,
                        ClaimMath.Need(Catalog, State, plan, storage, item.Id) - State.Claims.Held(plan.Id, storage, item.Id));
                    if (take <= 0)
                    {
                        continue;
                    }

                    State.Claims.Change(plan.Id, storage, item.Id, take);
                    Emit(EventCategory.Planning, EventCode.ClaimAllocated, $"{storage}/{item.Id}",
                        new Dictionary<string, long> { ["plan"] = plan.Id.Value, ["quantity"] = take });
                    (places ??= new()).Add((plan.Id.Value, storage.Value, item.Id.Value));
                    free -= take;
                    if (free <= 0)
                    {
                        break;
                    }
                }
            }
        }

        if (places is not null)
        {
            SettleAt(places);
        }
    }

    private bool TakesWithRunToStart(TaskInstance task, ItemId item)
    {
        if (task.Produce.Runs is { } runs && task.CompletedRuns + (task.RunActive ? 1 : 0) >= runs)
        {
            return false;
        }

        foreach (var input in Catalog.Schematics.Get(task.Produce.Schematic).Inputs)
        {
            if (input.Item == item)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Settles each (plan, storage, item) in the order given (<see cref="CutCover"/>), then finishes
    /// what the cuts left with nothing to do and offers what the trims freed to allocation.
    /// </summary>
    private void SettleAt(List<(long Plan, string Storage, string Item)> places)
    {
        var cut = new List<TaskInstance>();
        var trimmed = new SortedSet<(string Storage, string Item)>(
            Comparer<(string Storage, string Item)>.Create((a, b) =>
            {
                var byStorage = string.CompareOrdinal(a.Storage, b.Storage);
                return byStorage != 0 ? byStorage : string.CompareOrdinal(a.Item, b.Item);
            }));

        foreach (var (planId, storage, item) in places)
        {
            if (State.Plans.Plans.FirstOrDefault(p => p.Id.Value == planId) is { State: PlanState.Active } plan)
            {
                CutCover(plan, new StorageId(storage), new ItemId(item), cut, trimmed);
            }
        }

        FinishCutShort(cut);
        foreach (var (storage, item) in trimmed)
        {
            AllocateFree(new StorageId(storage), new ItemId(item));
        }
    }

    /// <summary>
    /// Brings one plan's holding and inbound of one item at one storage back within its need there:
    /// the holding trimmed to the need, then the inbound cut by what the holding and the inbound
    /// together still exceed it by. See <see cref="SettleCover"/>.
    /// </summary>
    private void CutCover(
        CommittedPlan plan, StorageId storage, ItemId item, List<TaskInstance> cut,
        SortedSet<(string Storage, string Item)> trimmed)
    {
        var need = ClaimMath.Need(Catalog, State, plan, storage, item);
        var held = State.Claims.Held(plan.Id, storage, item);
        if (held > need)
        {
            State.Claims.Change(plan.Id, storage, item, need - held);
            trimmed.Add((storage.Value, item.Value));
            held = need;
        }

        // Room is kept at facility buffers alone, so cover is cut there alone. Stock a plan's leg
        // draws from the hold comes back with the plan's own work, as it always did, which keeps a
        // finished order's goods in the hold from being spent and never replaced.
        var excess = held + ClaimMath.Inbound(Catalog, State, plan, storage, item) - need;
        if (excess <= 0 || !IsFacilityBuffer(storage))
        {
            return;
        }

        var live = plan.SpawnedTasks
            .Select(id => State.Tasks.Task(id))
            .OfType<TaskInstance>()
            .Where(t => !t.IsFinished)
            .ToList();

        var makers = live
            .Where(t => t.IsProduce && t.Produce.Runs is not null
                && _facilitiesById.TryGetValue(t.ExecutorId, out var f) && f.LocalStorage == storage
                && Catalog.Schematics.Get(t.Produce.Schematic).Output.Item == item)
            .ToList();

        if (makers.Count > 0)
        {
            // Runs first: the plan's own transfers into a storage it makes the item at are its
            // round trip through the hold, and cutting them for whole runs would only shorten
            // the trip.
            for (var i = makers.Count - 1; i >= 0 && excess > 0; i--)
            {
                var maker = makers[i];
                var schematic = Catalog.Schematics.Get(maker.Produce.Schematic);
                var unstarted = maker.Produce.Runs!.Value - maker.CompletedRuns
                    - (maker.RunActive || maker.RunAwaitingDeposit ? 1 : 0);
                var output = schematic.Output.Quantity;
                var runs = Math.Min(unstarted, excess / output);
                var claim = 0L;
                if (runs < unstarted && excess > runs * output
                    && Free(storage, item) >= (runs + 1) * output - excess)
                {
                    // Less than a run's output is left over. Free stock beside it makes up the
                    // rest of one more run, so that run is cut too and the plan holds the
                    // difference: exact, and claiming free stock never raises the sum.
                    claim = (runs + 1) * output - excess;
                    runs++;
                }

                if (runs <= 0)
                {
                    continue;
                }

                ApplyCut(maker, maker.Produce with { Runs = maker.Produce.Runs!.Value - (int)runs });
                if (!cut.Contains(maker))
                {
                    cut.Add(maker);
                }

                if (claim > 0)
                {
                    State.Claims.Change(plan.Id, storage, item, claim);
                    Emit(EventCategory.Planning, EventCode.ClaimAllocated, $"{storage}/{item}",
                        new Dictionary<string, long> { ["plan"] = plan.Id.Value, ["quantity"] = claim });
                }

                excess = Math.Max(0, excess - runs * output);
                foreach (var input in schematic.Inputs)
                {
                    CutCover(plan, storage, input.Item, cut, trimmed);
                }
            }

            // Less than a run's output is left, and no free stock makes up the rest. It is taken
            // off the plan's round trip instead: the leg bringing the item back from a storage that
            // is not a facility buffer carries that much less, and the press's last run sends that
            // much more home, where it is free stock in the hold and takes no buffer's room.
            CutLegsIn(plan, storage, item, excess, fromBuffers: false, live, cut, trimmed);
            return;
        }

        CutLegsIn(plan, storage, item, excess, fromBuffers: true, live, cut, trimmed);
    }

    /// <summary>
    /// Cuts a plan's unloaded transfers of one item into one storage, last task first, by up to
    /// <paramref name="excess"/> in all, and settles each source in turn (<see cref="CutCover"/>).
    /// With <paramref name="fromBuffers"/> false, only transfers from storages that are no
    /// facility's buffer are cut.
    /// </summary>
    private void CutLegsIn(
        CommittedPlan plan, StorageId storage, ItemId item, long excess, bool fromBuffers,
        List<TaskInstance> live, List<TaskInstance> cut, SortedSet<(string Storage, string Item)> trimmed)
    {
        for (var i = live.Count - 1; i >= 0 && excess > 0; i--)
        {
            var leg = live[i];
            if (!leg.IsTransfer || leg.Transfer.To != storage || leg.Transfer.Item != item
                || leg.Transfer.Quantity is not { } requested
                || (!fromBuffers && IsFacilityBuffer(leg.Transfer.From)))
            {
                continue;
            }

            var by = Math.Min(excess, requested - leg.LoadedQuantity);
            if (by <= 0)
            {
                continue;
            }

            ApplyCut(leg, leg.Transfer with { Quantity = requested - by });
            if (!cut.Contains(leg))
            {
                cut.Add(leg);
            }

            excess -= by;
            CutCover(plan, leg.Transfer.From, item, cut, trimmed);
        }
    }

    /// <summary>
    /// D3, Decision 5's two steps for stock that just arrived. A delivery or deposit made by a plan's
    /// task is held for that plan, up to what its own withdrawals there still need: cargo keeps its
    /// owner. Whatever is left is free, and is offered to outstanding claims.
    /// </summary>
    private void AllocateArrival(TaskId by, StorageId storage, ItemId item, long quantity)
    {
        if (State.Plans.Owning(by) is { State: PlanState.Active } owner)
        {
            var room = ClaimMath.Need(Catalog, State, owner, storage, item) - State.Claims.Held(owner.Id, storage, item);
            var take = Math.Min(Math.Min(quantity, room), Free(storage, item));
            if (take > 0)
            {
                State.Claims.Change(owner.Id, storage, item, take);
            }
        }

        AllocateFree(storage, item);
    }

    /// <summary>
    /// Offers free stock at one storage to the outstanding claims there, by priority descending,
    /// then plan id ascending, skipping held plans; each takes as much as it is still short. Run on
    /// every change that can leave free stock beside an outstanding claim, which is what keeps the
    /// invariant (<see cref="ClaimInvariantViolations"/>).
    /// </summary>
    private void AllocateFree(StorageId storage, ItemId item)
    {
        var free = Free(storage, item);
        if (free <= 0)
        {
            return;
        }

        var eligible = State.Plans.Plans
            .Where(p => p.State == PlanState.Active && !p.Held)
            .OrderByDescending(p => p.Priority)
            .ThenBy(p => p.Id.Value)
            .ToList();

        foreach (var plan in eligible)
        {
            var outstanding = Outstanding(plan, storage, item);
            if (outstanding <= 0)
            {
                continue;
            }

            var take = Math.Min(outstanding, free);
            State.Claims.Change(plan.Id, storage, item, take);
            free -= take;
            Emit(EventCategory.Planning, EventCode.ClaimAllocated, $"{storage}/{item}",
                new Dictionary<string, long> { ["plan"] = plan.Id.Value, ["quantity"] = take });

            if (free <= 0)
            {
                return;
            }
        }
    }

    private long Outstanding(CommittedPlan plan, StorageId storage, ItemId item) =>
        Math.Max(0,
            ClaimMath.Need(Catalog, State, plan, storage, item)
            - State.Claims.Held(plan.Id, storage, item)
            - ClaimMath.Inbound(Catalog, State, plan, storage, item));

    /// <summary>
    /// D3, Decision 5's invariant: at every storage and item, either no stock is free, or no plan
    /// that is active and not held has an outstanding claim there. Also every holding is within
    /// its plan's need and the stock present. Empty when it holds. For tests and the harness; the
    /// engine maintains it and never reads this.
    /// </summary>
    public IReadOnlyList<string> ClaimInvariantViolations()
    {
        var violations = new List<string>();
        foreach (var storage in State.Vessel.Storages)
        {
            foreach (var item in Catalog.Items)
            {
                var free = Available(storage.Id, item.Id) - State.Claims.HeldAt(storage.Id, item.Id);
                if (free < 0)
                {
                    violations.Add($"{storage.Id}/{item.Id}: {-free} more held than present");
                    continue;
                }

                if (free == 0)
                {
                    continue;
                }

                foreach (var plan in State.Plans.Plans.Where(p => p.State == PlanState.Active && !p.Held))
                {
                    if (Outstanding(plan, storage.Id, item.Id) > 0)
                    {
                        violations.Add($"{storage.Id}/{item.Id}: {free} free beside plan {plan.Id}'s outstanding claim");
                    }
                }
            }
        }

        foreach (var (plan, storage, item, held) in State.Claims.Entries)
        {
            var owner = State.Plans.Plans.FirstOrDefault(p => p.Id == plan);
            var need = owner is null ? 0 : ClaimMath.Need(Catalog, State, owner, storage, item);
            if (held > need)
            {
                violations.Add($"plan {plan} holds {held} of {item} at {storage}, needing {need}");
            }
        }

        return violations;
    }

    /// <summary>
    /// Gives up some of a plan's holding, which goes back through the allocation order (D3,
    /// Decision 6) — possibly straight back to the same plan, if it still ranks first. That is the
    /// command meaning "let the current order decide again".
    /// </summary>
    public void Relinquish(PlanId plan, StorageId storage, ItemId item, long quantity)
    {
        var committed = ActivePlan(plan);
        var give = Math.Min(Math.Max(0, quantity), State.Claims.Held(committed.Id, storage, item));
        if (give > 0)
        {
            State.Claims.Change(committed.Id, storage, item, -give);
            AllocateFree(storage, item);
        }

        Snapshot = BuildSnapshot();
    }

    /// <summary>
    /// Moves held stock from one plan to another, bounded by what the receiver is still short
    /// there: moving stock to a plan that does not need it would be a hoard no withdrawal backs.
    /// Any rest stays with the giver.
    /// </summary>
    public void Reassign(PlanId from, PlanId to, StorageId storage, ItemId item, long quantity)
    {
        var giver = ActivePlan(from);
        var receiver = ActivePlan(to);
        var move = Math.Min(
            Math.Min(Math.Max(0, quantity), State.Claims.Held(giver.Id, storage, item)),
            Outstanding(receiver, storage, item));

        if (move > 0)
        {
            State.Claims.Change(giver.Id, storage, item, -move);
            State.Claims.Change(receiver.Id, storage, item, move);
            Emit(EventCategory.Planning, EventCode.ClaimAllocated, $"{storage}/{item}",
                new Dictionary<string, long> { ["plan"] = receiver.Id.Value, ["quantity"] = move });
        }

        Snapshot = BuildSnapshot();
    }
}
