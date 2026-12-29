using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// How many lots of a recipe fit in a room (room programs spec, Decision 5, rule 1): the kernel's own
/// ceiling on a call, applied whatever the program asked for, since a room filled past its first run's output
/// could never put that run down.
/// </summary>
internal static class RoomFit
{
    /// <summary>
    /// All of <paramref name="most"/> lots when they fit, and otherwise the most whole runs of them that do,
    /// since a load that is not all of a job is whole runs (<see cref="RunShape.Load"/>): a search over a sum that only grows
    /// with the lots, so the answer is exact without trying every count. Fitting walks every haul aboard, and a waiting room
    /// asks each tick, so the search is over runs and never over single lots.
    /// <para>
    /// Lots fit when their inputs and the output of the first run made of them do, beside what is in the room, what is aboard
    /// its lines and what hauls into it have still to load, measured as the occupancy will read once all of it is there
    /// (<see cref="StorageMath.Fits"/> with cargo aboard). <paramref name="bound"/> is what a call being decided would send
    /// there too (<see cref="CallTally.BoundFor"/>). <paramref name="bot"/> is the frame a refit brings in with its material, one
    /// a lot (<see cref="JobRecipe.Bot"/>), or null: it is no input, and left out it would find the room full.
    /// </para>
    /// </summary>
    public static int MostThatFit(
        StorageMath storages, FacilityInstance room, SchematicDefinition schematic, RunShape shape, int most, IReadOnlyList<ItemAmount> bound,
        ItemId? bot)
    {
        if (most <= 0 || Fits(most))
        {
            return Math.Max(0, most);
        }

        int low = 0, high = (most - 1) / shape.FullRun;
        while (low < high)
        {
            var middle = low + (high - low + 1) / 2;
            if (Fits(middle * shape.FullRun))
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low * shape.FullRun;

        bool Fits(int lots)
        {
            var amounts = new List<ItemAmount>(schematic.Inputs.Count + 3);
            foreach (var input in schematic.Inputs)
            {
                // A number whose inputs alone pass an item's capacity is refused before the sum, because queued work can be any
                // number of lots, and the sum would overflow long before it reached a room's real size.
                if ((long)lots * input.Quantity > storages.CapacityOf(room.LocalStorage, input.Item))
                {
                    return false;
                }

                amounts.Add(new ItemAmount(input.Item, lots * input.Quantity));
            }

            if (bot is { } frame)
            {
                amounts.Add(new ItemAmount(frame, lots * Units.MilliPerUnit));
            }

            amounts.Add(schematic.Output with { Quantity = shape.NextRun(lots) * schematic.Output.Quantity });
            amounts.AddRange(storages.StillToLoadInto(room.LocalStorage, bound));
            return storages.Fits(room.LocalStorage, amounts, countAboard: true);
        }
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

    /// <summary>Lots a room has called for of this job and not started yet: their material is in the room or on its way.</summary>
    public static long LotsCalledNotStarted(WorldState state, TaskInstance job)
    {
        foreach (var facility in state.Vessel.Facilities)
        {
            if (facility.Batch is { } batch && batch.Job == job.Id)
            {
                return Math.Max(0, batch.Unstarted);
            }
        }

        return 0;
    }

    /// <summary>A job's lots not yet made, those of the run in progress included.</summary>
    public static int LotsLeft(TaskInstance job) => Math.Max(0, (job.Lots ?? 0) - job.LotsDone);
}
