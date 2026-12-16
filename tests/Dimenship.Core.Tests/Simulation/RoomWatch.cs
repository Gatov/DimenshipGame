using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The co-input room rules (<c>docs/superpowers/specs/2026-12-16-co-input-room-design.md</c>,
/// "How we know it works") checked after every tick of a running engine. Everything is re-derived
/// here from <see cref="SimulationEngine.State"/> and <see cref="SimulationEngine.Catalog"/>: the
/// admitted prefix, its floors, the cargo aboard and the runs pending. It calls neither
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

            var (prefix, needIn, needOut, sum) = Admit(storage);

            // The kit invariant, over this derivation's own prefix (an empty prefix included).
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

            // An admitted kit's missing input is bookable while its source holds it.
            foreach (var need in needIn)
            {
                var have = Held(storage, need.Item) + Aboard(storage.Id, need.Item);
                if (have >= need.Quantity)
                {
                    continue;
                }

                foreach (var transfer in State.Tasks.All)
                {
                    if (transfer.IsFinished || transfer.Script.Action is not Transfer move
                        || move.To != storage.Id || move.Item != need.Item)
                    {
                        continue;
                    }

                    var atSource = _engine.Available(move.From, move.Item);
                    if (atSource <= 0)
                    {
                        continue;
                    }

                    var owed = Math.Min(need.Quantity - have, atSource);
                    var bookable = _engine.RoomForDelivery(storage.Id, need.Item);
                    if (bookable < owed)
                    {
                        broken.Add(
                            $"tick {tick}: {storage.Id}'s admitted kit is short {need.Quantity - have} of {need.Item}, "
                            + $"{atSource} wait at {move.From}, and only {bookable} is bookable");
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
    /// The admitted prefix of one facility buffer, derived from the spec's words: the unfinished
    /// Produce tasks on the facilities working out of it, held or not, at any priority, in task-id
    /// order; the longest prefix whose floors fit beside stock, cargo aboard and runs pending, each
    /// facility's configured schematic counted in the output floors at every prefix. Also the sum
    /// over the prefix it stopped at.
    /// </summary>
    private (List<TaskId> Prefix, List<ItemAmount> NeedIn, List<ItemAmount> NeedOut, long Sum) Admit(StorageInstance storage)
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

        var outputs = facilities
            .Select(f => f.Configured is { } configured
                ? new List<ItemAmount> { Catalog.Schematics.Get(configured).Output }
                : new List<ItemAmount>())
            .ToList();

        var bases = Base(storage, pending: true);
        var prefix = new List<TaskId>();
        var needIn = new List<ItemAmount>();
        var sum = Sum(storage, bases, needIn, Summed(outputs));

        foreach (var (task, f) in queued)
        {
            var schematic = Catalog.Schematics.Get(task.Produce.Schematic);
            var nextIn = needIn.ToList();
            foreach (var input in schematic.Inputs)
            {
                Raise(nextIn, input);
            }

            var nextOut = outputs.Select(o => o.ToList()).ToList();
            Raise(nextOut[f], schematic.Output);

            var nextSum = Sum(storage, bases, nextIn, Summed(nextOut));
            if (nextSum > FullVolume)
            {
                break;
            }

            prefix.Add(task.Id);
            needIn = nextIn;
            outputs = nextOut;
            sum = nextSum;
        }

        return (prefix, needIn, Summed(outputs), sum);
    }

    /// <summary><c>Σ_X Vol(max(base X, NeedIn X + NeedOut X))</c>, each term floored once.</summary>
    private long Sum(StorageInstance storage, List<ItemAmount> bases, List<ItemAmount> needIn, List<ItemAmount> needOut)
    {
        var items = bases.Select(a => a.Item).Concat(needIn.Select(a => a.Item)).Concat(needOut.Select(a => a.Item))
            .Distinct().ToList();
        return items.Sum(item => Vol(
            storage, item, Math.Max(AmountIn(bases, item), AmountIn(needIn, item) + AmountIn(needOut, item))));
    }

    /// <summary>Stock plus cargo aboard, and with <paramref name="pending"/> the outputs of runs in progress.</summary>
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

        if (pending)
        {
            foreach (var facility in State.Vessel.Facilities.Where(f => f.LocalStorage == storage.Id && f.Built))
            {
                if (facility.Current is { } current && State.Tasks.Task(current) is { IsProduce: true } task
                    && (task.RunActive || task.RunAwaitingDeposit))
                {
                    var output = Catalog.Schematics.Get(task.Produce.Schematic).Output;
                    Add(bases, output.Item, output.Quantity);
                }
            }
        }

        return bases;
    }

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
