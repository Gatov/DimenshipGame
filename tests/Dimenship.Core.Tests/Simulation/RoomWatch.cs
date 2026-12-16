using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The co-input room rules (<c>docs/superpowers/specs/2026-12-16-co-input-room-design.md</c>,
/// "How we know it works") checked after every tick of a running engine. Everything is re-derived
/// here from <see cref="SimulationEngine.State"/> and <see cref="SimulationEngine.Catalog"/>: the
/// admitted prefix, its floors per owner, the cargo aboard and the runs pending, each split by the
/// plan that holds, carries or makes it. It calls neither
/// <c>RoomBudget</c> nor the <c>StorageMath</c> members the rules are written over, so a bug there
/// cannot hide itself by being asked to check its own answer. The one question it puts to the
/// engine is <see cref="SimulationEngine.RoomForDelivery"/>, because whether an admitted kit's
/// missing input is bookable is exactly the engine's answer under test.
/// <para>
/// <see cref="AfterTick"/> answers an empty list when every rule held, and otherwise one line per
/// broken rule, naming the tick, the storage and the numbers, so a failing test says which rule
/// went and where.
/// </para>
/// </summary>
internal sealed class RoomWatch
{
    private const long FullVolume = StorageArchetype.FullVolume;

    private readonly SimulationEngine _engine;

    /// <summary>Last tick's admitted prefix per facility buffer, to catch one that loses a task.</summary>
    private readonly Dictionary<StorageId, List<TaskId>> _lastPrefix = new();

    public RoomWatch(SimulationEngine engine)
    {
        _engine = engine;
    }

    private ContentCatalog Catalog => _engine.Catalog;

    private WorldState State => _engine.State;

    /// <summary>Every rule broken at the tick just run; empty when all held.</summary>
    public IReadOnlyList<string> AfterTick()
    {
        var broken = new List<string>();
        var tick = State.Clock.Tick;

        foreach (var storage in State.Vessel.Storages)
        {
            // Booking: the storage, as it will read once everything aboard has landed, fits.
            var landed = Base(storage, pending: false);
            var occupancy = landed.Sum(a => Vol(storage, a.Item, a.Quantity));
            if (occupancy > FullVolume)
            {
                broken.Add($"tick {tick}: {storage.Id} holds {occupancy} with its cargo aboard, past {FullVolume}");
            }

            if (!IsFacilityBuffer(storage.Id))
            {
                continue;
            }

            var (prefix, kits, sum) = Admit(storage);

            // The kit invariant, over this derivation's own prefix (an empty prefix included). It is
            // measured against the whole volume, without the engine's ReturningVolume, because that is
            // 0 at every facility buffer: expeditions return to a pad's hold and a hangar, and neither
            // is a buffer any facility works out of.
            if (sum > FullVolume)
            {
                broken.Add($"tick {tick}: {storage.Id}'s kit invariant is broken: L = {sum}");
            }

            // The prefix never loses a task that is still unfinished.
            if (_lastPrefix.TryGetValue(storage.Id, out var last))
            {
                foreach (var id in last)
                {
                    if (State.Tasks.Task(id) is { IsFinished: false } && !prefix.Contains(id))
                    {
                        broken.Add($"tick {tick}: {storage.Id}'s admitted prefix lost unfinished task {id}");
                    }
                }
            }

            _lastPrefix[storage.Id] = prefix;

            // An admitted kit's missing input is bookable by its owner while its source holds it.
            foreach (var (owner, needIn, _) in kits)
            {
                foreach (var need in needIn)
                {
                    var have = OwnStock(storage, need.Item, owner) + OwnAboard(storage.Id, need.Item, owner);
                    if (have >= need.Quantity)
                    {
                        continue;
                    }

                    foreach (var transfer in State.Tasks.All)
                    {
                        if (transfer.IsFinished || transfer.Script.Action is not Transfer move
                            || move.To != storage.Id || move.Item != need.Item || OwnerOf(transfer.Id) != owner)
                        {
                            continue;
                        }

                        var atSource = _engine.Available(move.From, move.Item);
                        if (atSource <= 0)
                        {
                            continue;
                        }

                        var owed = Math.Min(need.Quantity - have, atSource);
                        var bookable = _engine.RoomForDelivery(storage.Id, need.Item, owner);
                        if (bookable < owed)
                        {
                            broken.Add(
                                $"tick {tick}: {storage.Id}'s admitted kit of {owner?.ToString() ?? "no plan"} is short "
                                + $"{need.Quantity - have} of {need.Item}, {atSource} wait at {move.From}, "
                                + $"and only {bookable} is bookable");
                        }
                    }
                }
            }
        }

        foreach (var line in State.Vessel.Transports)
        {
            if (line.BlockReason is { } reason || line.Status == ExecutorStatus.AllQueuedTasksBlocked)
            {
                broken.Add($"tick {tick}: {line.Id} is frozen ({line.BlockReason?.ToString() ?? line.Status.ToString()})");
            }
        }

        foreach (var task in State.Tasks.All)
        {
            if (task.RunAwaitingDeposit)
            {
                broken.Add($"tick {tick}: task {task.Id} on {task.ExecutorId} is awaiting its deposit");
            }
        }

        foreach (var violation in _engine.ClaimInvariantViolations())
        {
            broken.Add($"tick {tick}: claims: {violation}");
        }

        return broken;
    }

    /// <summary>
    /// The admitted prefix of one facility buffer, derived from the spec's words as revised: the
    /// unfinished Produce tasks on the facilities working out of it, held or not, at any priority,
    /// in task-id order; the longest prefix whose floors fit, each owner's floors (its admitted
    /// tasks' kits, and their outputs per facility) topped up from that owner's own stock, cargo
    /// aboard and runs pending only. Also the sum over the prefix it stopped at.
    /// </summary>
    private (List<TaskId> Prefix, List<(PlanId? Owner, List<ItemAmount> NeedIn, List<ItemAmount> NeedOut)> Kits, long Sum)
        Admit(StorageInstance storage)
    {
        var facilities = State.Vessel.Facilities.Where(f => f.LocalStorage == storage.Id).ToList();
        var queued = new List<(TaskInstance Task, int Facility)>();
        for (var f = 0; f < facilities.Count; f++)
        {
            foreach (var id in facilities[f].Queue)
            {
                if (State.Tasks.Task(id) is { IsFinished: false, IsProduce: true } task)
                {
                    queued.Add((task, f));
                }
            }
        }

        queued = queued.OrderBy(q => q.Task.Id.Value).ToList();

        var parts = Parts(storage);
        var prefix = new List<TaskId>();
        var kits = new Dictionary<long, (List<ItemAmount> In, List<List<ItemAmount>> Out)>();
        var sum = Sum(storage, parts, Floors(kits));

        foreach (var (task, f) in queued)
        {
            var owner = Key(OwnerOf(task.Id));
            var schematic = Catalog.Schematics.Get(task.Produce.Schematic);
            var next = kits.ToDictionary(k => k.Key, k => (k.Value.In.ToList(), k.Value.Out.Select(o => o.ToList()).ToList()));
            if (!next.TryGetValue(owner, out var kit))
            {
                kit = (new List<ItemAmount>(), facilities.Select(_ => new List<ItemAmount>()).ToList());
                next[owner] = kit;
            }

            // A task whose every run has started is owed no kit: its last run took its inputs.
            var toStart = task.Produce.Runs is not { } runs || task.CompletedRuns + (task.RunActive ? 1 : 0) < runs;
            if (toStart)
            {
                foreach (var input in schematic.Inputs)
                {
                    Raise(kit.Item1, input);
                }
            }

            // And one with no run to start and none in progress, a cut switch-over target, is owed
            // no output room either: nothing it will ever deposit.
            if (toStart || task.RunActive || task.RunAwaitingDeposit)
            {
                Raise(kit.Item2[f], schematic.Output);
            }

            var nextSum = Sum(storage, parts, Floors(next));
            if (nextSum > FullVolume)
            {
                break;
            }

            prefix.Add(task.Id);
            kits = next;
            sum = nextSum;
        }

        return (prefix, Floors(kits).OrderBy(k => k.Key).Select(k => (k.Key < 0 ? (PlanId?)null : new PlanId(k.Key), k.Value.In, k.Value.Out)).ToList(), sum);
    }

    private static Dictionary<long, (List<ItemAmount> In, List<ItemAmount> Out)> Floors(
        Dictionary<long, (List<ItemAmount> In, List<List<ItemAmount>> Out)> kits) =>
        kits.ToDictionary(k => k.Key, k => (k.Value.In, Summed(k.Value.Out)));

    /// <summary><c>Σ_X Vol(Σ_owner max(base_owner X, NeedIn_owner X + NeedOut_owner X))</c>, each item floored once.</summary>
    private long Sum(
        StorageInstance storage, Dictionary<long, List<ItemAmount>> parts,
        Dictionary<long, (List<ItemAmount> In, List<ItemAmount> Out)> kits)
    {
        var owners = parts.Keys.Concat(kits.Keys).Distinct().ToList();
        var effective = new List<ItemAmount>();
        foreach (var owner in owners)
        {
            var bases = parts.GetValueOrDefault(owner) ?? new List<ItemAmount>();
            var (needIn, needOut) = kits.TryGetValue(owner, out var k) ? k : (new List<ItemAmount>(), new List<ItemAmount>());
            foreach (var item in bases.Select(a => a.Item).Concat(needIn.Select(a => a.Item)).Concat(needOut.Select(a => a.Item)).Distinct())
            {
                var floor = AmountIn(needIn, item) + AmountIn(needOut, item);
                if (owner < 0)
                {
                    // Work queued by hand: its floor is met by free stock and every plan's surplus.
                    var surplus = owners.Where(o => o >= 0).Sum(o =>
                    {
                        var b = AmountIn(parts.GetValueOrDefault(o) ?? new List<ItemAmount>(), item);
                        var f = kits.TryGetValue(o, out var ok) ? AmountIn(ok.In, item) + AmountIn(ok.Out, item) : 0;
                        return Math.Max(0, b - f);
                    });
                    Add(effective, item, Math.Max(AmountIn(bases, item) + surplus, floor) - surplus);
                }
                else
                {
                    Add(effective, item, Math.Max(AmountIn(bases, item), floor));
                }
            }
        }

        return effective.Sum(a => Vol(storage, a.Item, a.Quantity));
    }

    /// <summary>The base split by owner: each plan's holding, cargo and pending output; free stock and the rest under null.</summary>
    private Dictionary<long, List<ItemAmount>> Parts(StorageInstance storage)
    {
        var parts = new Dictionary<long, List<ItemAmount>>();
        List<ItemAmount> PartOf(PlanId? owner) =>
            parts.TryGetValue(Key(owner), out var part) ? part : parts[Key(owner)] = new List<ItemAmount>();

        foreach (var stored in storage.Stock)
        {
            var heldByPlans = 0L;
            foreach (var plan in State.Plans.Plans)
            {
                var held = State.Claims.Held(plan.Id, storage.Id, stored.Item);
                if (held > 0)
                {
                    Add(PartOf(plan.Id), stored.Item, held);
                    heldByPlans += held;
                }
            }

            Add(PartOf(null), stored.Item, stored.Amount - heldByPlans);
        }

        foreach (var line in State.Vessel.Transports.Where(l => l.To == storage.Id))
        {
            foreach (var slot in line.Belt)
            {
                if (slot is not null)
                {
                    Add(PartOf(OwnerOf(slot.Task)), slot.Item, slot.Quantity);
                }
            }
        }

        foreach (var facility in State.Vessel.Facilities.Where(f => f.LocalStorage == storage.Id && f.Built))
        {
            if (facility.Current is { } current && State.Tasks.Task(current) is { IsProduce: true } task
                && (task.RunActive || task.RunAwaitingDeposit))
            {
                var output = Catalog.Schematics.Get(task.Produce.Schematic).Output;
                Add(PartOf(OwnerOf(task.Id)), output.Item, output.Quantity);
            }
        }

        return parts;
    }

    /// <summary>Stock plus cargo aboard: what the storage holds once everything aboard has landed.</summary>
    private List<ItemAmount> Base(StorageInstance storage, bool pending)
    {
        var bases = new List<ItemAmount>();
        foreach (var stored in storage.Stock)
        {
            Add(bases, stored.Item, stored.Amount);
        }

        foreach (var line in State.Vessel.Transports.Where(l => l.To == storage.Id))
        {
            foreach (var slot in line.Belt)
            {
                if (slot is not null)
                {
                    Add(bases, slot.Item, slot.Quantity);
                }
            }
        }

        return bases;
    }

    private PlanId? OwnerOf(TaskId task) => State.Plans.Owning(task)?.Id;

    /// <summary>A dictionary key for an owner: the plan's id, or -1 for work queued by hand.</summary>
    private static long Key(PlanId? owner) => owner?.Value ?? -1;

    private long OwnStock(StorageInstance storage, ItemId item, PlanId? owner) =>
        owner is { } plan
            ? State.Claims.Held(plan, storage.Id, item)
            : Held(storage, item) - State.Plans.Plans.Sum(p => State.Claims.Held(p.Id, storage.Id, item));

    private long OwnAboard(StorageId storage, ItemId item, PlanId? owner) =>
        State.Vessel.Transports.Where(l => l.To == storage)
            .SelectMany(l => l.Belt)
            .Where(s => s is not null && s.Item == item && OwnerOf(s.Task) == owner)
            .Sum(s => s!.Quantity);

    private long Held(StorageInstance storage, ItemId item) =>
        storage.Stock.Where(s => s.Item == item).Sum(s => s.Amount);

    private long Aboard(StorageId storage, ItemId item) =>
        State.Vessel.Transports.Where(l => l.To == storage)
            .SelectMany(l => l.Belt)
            .Where(s => s is not null && s.Item == item)
            .Sum(s => s!.Quantity);

    /// <summary>A storage some facility other than a Launch Pad works out of.</summary>
    private bool IsFacilityBuffer(StorageId storage) =>
        State.Vessel.Facilities.Any(f =>
            f.LocalStorage == storage && Catalog.Facility(f.Archetype)!.Type != FacilityType.MissionDock);

    /// <summary>The volume an amount takes in a storage, floored, as a holding is read.</summary>
    private long Vol(StorageInstance storage, ItemId item, long amount)
    {
        if (amount <= 0 || Catalog.Item(item) is not { } known)
        {
            return 0;
        }

        var capacity = known.HoldCapacity * Catalog.Storage(storage.Archetype)!.CapacityPermille / StorageArchetype.FullHold;
        return capacity <= 0 ? 0 : amount * FullVolume / capacity;
    }

    private static List<ItemAmount> Summed(List<List<ItemAmount>> perFacility)
    {
        var sum = new List<ItemAmount>();
        foreach (var outputs in perFacility)
        {
            foreach (var output in outputs)
            {
                Add(sum, output.Item, output.Quantity);
            }
        }

        return sum;
    }

    private static long AmountIn(List<ItemAmount> tally, ItemId item) =>
        tally.Where(a => a.Item == item).Sum(a => a.Quantity);

    private static void Add(List<ItemAmount> tally, ItemId item, long quantity)
    {
        var at = tally.FindIndex(a => a.Item == item);
        if (at < 0)
        {
            tally.Add(new ItemAmount(item, quantity));
        }
        else
        {
            tally[at] = tally[at] with { Quantity = tally[at].Quantity + quantity };
        }
    }

    private static void Raise(List<ItemAmount> most, ItemAmount amount)
    {
        var at = most.FindIndex(a => a.Item == amount.Item);
        if (at < 0)
        {
            most.Add(amount);
        }
        else if (amount.Quantity > most[at].Quantity)
        {
            most[at] = amount;
        }
    }
}
