using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// One room's readings as its program asks for them (<see cref="IRoomReadings"/>; room programs spec,
/// Decision 4), answered for one call: whether the room is empty, the kits its job still needs, and
/// whether a number of kits fits.
/// <para>
/// <see cref="Fits"/> is also the kernel's own ceiling on a call (Decision 5, rule 1), which the engine
/// applies whatever the program asked for, so the program's reading and the rule that no call is ever
/// larger than fits are one sum and cannot disagree about what the room holds.
/// </para>
/// </summary>
internal sealed class RoomReadings(
    StorageMath storages,
    FacilityInstance room,
    SchematicDefinition schematic,
    int runsLeft)
    : IRoomReadings
{
    /// <inheritdoc />
    /// <remarks>No batch and no scrap waiting to be put down. Finished goods still leaving do not count (Decision 4).</remarks>
    public bool RoomIsEmpty => room.Batch is null && room.PendingScrap == 0;

    /// <inheritdoc />
    public int TotalNeeded => runsLeft;

    /// <inheritdoc />
    /// <remarks>
    /// <paramref name="kits"/> kits of the job's inputs and one run's output, beside what is in the
    /// room, what is aboard its lines and what hauls into it have still to load, measured as the
    /// occupancy will read once all of it is there (<see cref="StorageMath.Fits"/> with cargo aboard).
    /// A kit count whose inputs alone pass an item's capacity is refused before it is multiplied out,
    /// because <c>total_needed</c> can be any job's runs, and the product would overflow the sum long
    /// before it reached a room's real size.
    /// </remarks>
    public bool Fits(int kits)
    {
        if (kits <= 0)
        {
            return true;
        }

        var buffer = room.LocalStorage;
        var amounts = new List<ItemAmount>(schematic.Inputs.Count + 2);
        foreach (var input in schematic.Inputs)
        {
            if ((long)kits * input.Quantity > storages.CapacityOf(buffer, input.Item))
            {
                return false;
            }

            amounts.Add(new ItemAmount(input.Item, kits * input.Quantity));
        }

        amounts.Add(schematic.Output);
        amounts.AddRange(storages.StillToLoadInto(buffer));
        return storages.Fits(buffer, amounts, countAboard: true);
    }

    /// <inheritdoc />
    /// <remarks>
    /// These three are a reactor's words, which a factory's program may not use: the loader refuses them
    /// there, so reaching one is a fault in the kernel and is thrown rather than answered with a guess.
    /// </remarks>
    public long Needed(ItemId item) => throw NotAFactorysWord("need");

    /// <inheritdoc />
    public long Stock(ItemId item) => throw NotAFactorysWord("a reading of stock");

    /// <inheritdoc />
    public bool StockIsOrdered => throw NotAFactorysWord("stock is ordered");

    private static InvalidOperationException NotAFactorysWord(string word) =>
        new($"A room working its jobs was asked for {word}, which only a reactor answers.");

    /// <summary>
    /// The most kits, up to <paramref name="most"/>, that fit (<see cref="Fits"/>): a search over a
    /// sum that only grows with the kits, so the answer is exact without trying every count.
    /// </summary>
    public int MostThatFit(int most)
    {
        int low = 0, high = Math.Max(0, most);
        while (low < high)
        {
            var middle = low + (high - low + 1) / 2;
            if (Fits(middle))
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }
}

/// <summary>
/// Which job each room is on, read from the rank (room programs spec, Decision 2): the first unfinished
/// job in its list, ordered by its order's rank and then by its place in the order, held orders passed
/// over. The call and the snapshot both ask, so the job a room calls for and the job it shows are one
/// answer.
/// </summary>
internal static class RoomList
{
    /// <summary>A room's first job and its order, or whether every job it has is held.</summary>
    internal readonly record struct First(TaskInstance? Job, Order? Order, bool OnlyHeld);

    /// <summary>
    /// The first job of every room that has one, and every room whose jobs are all held, keyed by room.
    /// A dictionary used for lookup only: every walk over rooms is the facilities' declaration order.
    /// </summary>
    public static Dictionary<ExecutorId, First> Of(WorldState state)
    {
        var first = new Dictionary<ExecutorId, First>();
        foreach (var order in state.Orders.Ranked)
        {
            foreach (var id in order.Jobs)
            {
                if (state.Tasks.Task(id) is not { IsFinished: false } job)
                {
                    continue;
                }

                if (first.TryGetValue(job.ExecutorId, out var found) && found.Job is not null)
                {
                    continue;
                }

                first[job.ExecutorId] = order.Held ? new First(null, null, true) : new First(job, order, false);
            }
        }

        return first;
    }

    /// <summary>An order's jobs with work left, in their place in the order.</summary>
    public static IEnumerable<TaskInstance> UnfinishedJobs(WorldState state, Order order)
    {
        foreach (var id in order.Jobs)
        {
            if (state.Tasks.Task(id) is { IsFinished: false } job)
            {
                yield return job;
            }
        }
    }

    /// <summary>Kits a room has called for this job and not started a run from yet: in the room or on their way.</summary>
    public static long KitsCalledNotStarted(WorldState state, TaskInstance job)
    {
        foreach (var facility in state.Vessel.Facilities)
        {
            if (facility.Batch is { } batch && batch.Job == job.Id)
            {
                return Math.Max(0, batch.Kits - batch.Started);
            }
        }

        return 0;
    }

    /// <summary>A job's runs not yet finished, the one in progress included.</summary>
    public static int RunsLeft(TaskInstance job) => Math.Max(0, (job.Produce.Runs ?? 0) - job.CompletedRuns);
}
