namespace Dimenship.Core.Simulation;

/// <summary>
/// The rooms that wait on each other so that none of them will ever move: which loop a room is stuck on, for the
/// player, who must break it. A reading of a graph and nothing else; what makes one room wait on another is
/// <see cref="RoomHelp"/>'s to say.
/// </summary>
internal static class WaitingLoop
{
    /// <summary>
    /// The loop the waiting room is stuck on, its rooms in the order the sentence names them, or none.
    /// <paramref name="makersOf"/> holds each room that waits only on other rooms, and those rooms in declaration order.
    /// The stuck ones are those whose every maker is itself stuck: the largest such set, found by striking out, until
    /// none is left to strike, any room one of whose makers is not in it. A stuck room waits only on stuck rooms, so
    /// following its makers always comes to a loop.
    /// <para>
    /// A room on a loop (it can reach itself back through its makers) names its loop, the rooms that reach it and that
    /// it reaches, in the order it reaches them and itself last. A room behind a loop is not in it and nothing it does
    /// could free it, so it names the first loop it reaches and not itself. Only one loop is ever named: a loop that
    /// reaches another, which never reaches back, is a second loop, and merging them would send the player to break a
    /// loop that is not theirs to break.
    /// </para>
    /// </summary>
    public static IReadOnlyList<ExecutorId> Of(
        ExecutorId waiting, IReadOnlyDictionary<ExecutorId, IReadOnlyList<ExecutorId>> makersOf)
    {
        var stuck = makersOf.Where(m => m.Value.Count > 0).Select(m => m.Key).ToHashSet();
        while (stuck.RemoveWhere(id => makersOf[id].Any(maker => !stuck.Contains(maker))) > 0)
        {
        }

        if (!stuck.Contains(waiting))
        {
            return Array.Empty<ExecutorId>();
        }

        var reach = Reach(makersOf, waiting);
        var onLoop = reach.Contains(waiting);
        var loopOf = onLoop ? waiting : reach.First(id => Reach(makersOf, id).Contains(id));
        var members = Reach(makersOf, loopOf).Where(id => Reach(makersOf, id).Contains(loopOf)).ToHashSet();

        var named = reach.Where(id => id != waiting && members.Contains(id)).ToList();
        if (onLoop)
        {
            named.Add(waiting);
        }

        return named;
    }

    /// <summary>
    /// The rooms <paramref name="from"/> reaches through its makers, breadth first in declaration order, not counting
    /// itself unless a path leads back to it.
    /// </summary>
    private static List<ExecutorId> Reach(
        IReadOnlyDictionary<ExecutorId, IReadOnlyList<ExecutorId>> makersOf, ExecutorId from)
    {
        var order = new List<ExecutorId>();
        var seen = new HashSet<ExecutorId>();
        var queue = new Queue<ExecutorId>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            foreach (var maker in makersOf[queue.Dequeue()])
            {
                if (seen.Add(maker))
                {
                    order.Add(maker);
                    queue.Enqueue(maker);
                }
            }
        }

        return order;
    }
}
