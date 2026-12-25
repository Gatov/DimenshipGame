using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// How many batches of a recipe fit in a room (room programs spec, Decision 5, rule 1): the kernel's own
/// ceiling on a call, applied whatever the program asked for, since a room filled past one batch's output
/// could never put its first run down.
/// </summary>
internal static class RoomFit
{
    /// <summary>
    /// Whether <paramref name="kits"/> kits of the recipe's inputs and one run's output fit beside what is in
    /// the room, what is aboard its lines and what hauls into it have still to load, measured as the
    /// occupancy will read once all of it is there (<see cref="StorageMath.Fits"/> with cargo aboard).
    /// A kit count whose inputs alone pass an item's capacity is refused before it is multiplied out,
    /// because queued work can be any number of runs, and the product would overflow the sum long
    /// before it reached a room's real size. <paramref name="bound"/> is what a call being decided would send
    /// there too (<see cref="CallTally.BoundFor"/>). <paramref name="bot"/> is the frame a refit brings in with its material, one
    /// a kit (<see cref="JobRecipe.Bot"/>), or null: it is no input, and left out it would find the room full.
    /// </summary>
    public static bool Fits(
        StorageMath storages, FacilityInstance room, SchematicDefinition schematic, int kits, IReadOnlyList<ItemAmount> bound,
        ItemId? bot)
    {
        if (kits <= 0)
        {
            return true;
        }

        var buffer = room.LocalStorage;
        var amounts = new List<ItemAmount>(schematic.Inputs.Count + 3);
        foreach (var input in schematic.Inputs)
        {
            if ((long)kits * input.Quantity > storages.CapacityOf(buffer, input.Item))
            {
                return false;
            }

            amounts.Add(new ItemAmount(input.Item, kits * input.Quantity));
        }

        if (bot is { } frame)
        {
            amounts.Add(new ItemAmount(frame, kits * Units.MilliPerUnit));
        }

        amounts.Add(schematic.Output);
        amounts.AddRange(storages.StillToLoadInto(buffer, bound));
        return storages.Fits(buffer, amounts, countAboard: true);
    }

    /// <summary>
    /// The most kits, up to <paramref name="most"/>, that fit (<see cref="Fits"/>): a search over a
    /// sum that only grows with the kits, so the answer is exact without trying every count.
    /// </summary>
    public static int MostThatFit(
        StorageMath storages, FacilityInstance room, SchematicDefinition schematic, int most, IReadOnlyList<ItemAmount> bound,
        ItemId? bot)
    {
        int low = 0, high = Math.Max(0, most);
        while (low < high)
        {
            var middle = low + (high - low + 1) / 2;
            if (Fits(storages, room, schematic, middle, bound, bot))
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
    public static int RunsLeft(TaskInstance job) => Math.Max(0, (job.Runs ?? 0) - job.CompletedRuns);
}
