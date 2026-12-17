using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// The presenter's fast-forward: run the factory through a wait and stop where the wait ends. A
/// presenter standing in front of an audience cannot sit through a bot being assembled or a craft
/// flying a round trip, and cannot be trusted to release a held key on the exact tick it is
/// delivered. This is the rule for where time stops, kept apart from the shell so it is tested
/// without an engine to boot and cannot disagree with the director about what counts as an end.
/// <para>
/// It is built from three callbacks and changes nothing itself. The shell binds them to the
/// driver, which is how a faulted driver (one that will not advance) is noticed and stops the loop
/// rather than spinning it to the cap.
/// </para>
/// </summary>
public static class FastForward
{
    /// <summary>
    /// The most one press may advance: an hour of simulated time. A wait the rule failed to
    /// recognise as ended, or a plan that never completes, must still hand control back.
    /// </summary>
    public const long Cap = Units.TicksPerHour;

    /// <summary>
    /// Whether anything is in progress that fast-forward could wait out: a mission anywhere from
    /// Preparing through Unloading, a plan still Active, an order still Active and not held, or work
    /// queued by hand that has an end.
    /// <para>
    /// A held order is left out: it makes nothing until the player releases it, so a press waiting for
    /// it to finish would run the whole <see cref="Cap"/> for nothing.
    /// </para>
    /// </summary>
    public static bool SomethingUnderWay(WorldSnapshot snapshot) =>
        snapshot.Missions.Any(m => MissionPhases.IsUnderWay(m.Phase))
        || snapshot.Plans.Any(p => p.State == PlanState.Active)
        || Running(snapshot).Any()
        || QueuedByHand(snapshot).Any();

    /// <summary>The orders under way: active and not held (room programs spec, Decision 2).</summary>
    private static IEnumerable<OrderReading> Running(WorldSnapshot snapshot) =>
        snapshot.Orders.Where(o => o.State == OrderState.Active && !o.Held);

    /// <summary>
    /// The unfinished tasks no plan spawned and no order owns, and whose script ends: a transfer of a
    /// stated quantity or a production of a stated number of runs, queued by hand, or a pad's unloading
    /// (<see cref="HaulPurpose.Unload"/>), which the player pressed for. A room's calls, returns and
    /// deliveries are the kernel's own and are left out with the order's jobs: they come and go many
    /// times a minute, and each one finishing would end a press after a tick or two. UNLOAD TO HOLD queues its transfers this way, with no
    /// plan, and before these counted F8 saw nothing under way after it and advanced nothing; the
    /// presenter then watched a pad's Matter Mix crawl down its line for half a minute.
    /// <para>
    /// Open-ended work is left out on purpose. The shipped vessel opens with standing orders that
    /// never finish (the Hydrogen extractor's run and the line out of its buffer), and counting them
    /// would make every press between beats run the full hour of <see cref="Cap"/>.
    /// </para>
    /// </summary>
    private static IEnumerable<TaskInstanceState> QueuedByHand(WorldSnapshot snapshot)
    {
        var planned = snapshot.Plans.SelectMany(p => p.SpawnedTasks)
            .Concat(snapshot.Orders.SelectMany(o => o.Jobs.Select(j => j.Id)))
            .ToHashSet();
        return snapshot.Tasks.Where(t =>
            t.State != TaskState.Complete
            && !planned.Contains(t.Id)
            && t.Purpose is HaulPurpose.None or HaulPurpose.Unload
            && t.Action is Transfer { Quantity: not null } or Produce { Runs: not null });
    }

    /// <summary>
    /// Whether a wait that was on in <paramref name="before"/> has finished in <paramref name="now"/>:
    /// a mission that was under way is Delivered or Cancelled, or a plan or an order that was under
    /// way is not, or work queued by hand or an unloading that had an end has finished, and no craft is
    /// away.
    /// <para>
    /// A plan finishing is ignored while any mission is under way in <paramref name="now"/>. A
    /// fast-forward goes through a wait (publisher demo spec, D4), and a trip is the wait the
    /// presenter pressed it for. The presenter's scripted path has no plan running when a craft
    /// leaves, but a presenter who orders something just before launching does (the suite's case
    /// orders Matter Mix to the other pad as the craft leaves): that plan finishes part way through
    /// the flight and no beat waits on it, so ending there would stop the press mid-trip and take
    /// a second to finish it.
    /// </para>
    /// A mission or plan that appeared since, or was already finished, is not an end: only a wait
    /// that was seen running can be seen to stop.
    /// </summary>
    public static bool WaitEnded(WorldSnapshot before, WorldSnapshot now)
    {
        foreach (var mission in before.Missions)
        {
            if (!MissionPhases.IsUnderWay(mission.Phase))
                continue;

            var after = now.Missions.FirstOrDefault(m => m.Id == mission.Id);
            if (after is { Phase: MissionPhase.Delivered or MissionPhase.Cancelled })
                return true;
        }

        if (now.Missions.Any(m => MissionPhases.IsUnderWay(m.Phase)))
            return false;

        foreach (var plan in before.Plans)
        {
            if (plan.State != PlanState.Active)
                continue;

            var after = now.Plans.FirstOrDefault(p => p.Id == plan.Id);
            if (after is null || after.State != PlanState.Active)
                return true;
        }

        foreach (var order in Running(before))
        {
            var after = now.Orders.FirstOrDefault(o => o.Id == order.Id);
            if (after is null || after.State != OrderState.Active)
                return true;
        }

        // A task the registry has retired out of the snapshot's window is finished too. The earlier
        // snapshot is read first: this runs once a tick of a press, and an assembly or plan wait
        // has no work queued by hand, so the later one is then never read.
        var waiting = QueuedByHand(before).Select(t => t.Id).ToList();
        if (waiting.Count == 0)
            return false;

        var unfinished = QueuedByHand(now).Select(t => t.Id).ToHashSet();
        return waiting.Any(id => !unfinished.Contains(id));
    }

    /// <summary>
    /// Advance one tick at a time until the wait ends, the director would tick an objective, time
    /// stops moving or <paramref name="cap"/> is reached, and return the ticks advanced. It stops
    /// after the tick that satisfied the condition, never before it, so the press that ends a wait
    /// is the press that shows its result.
    /// <para>
    /// It returns 0 without advancing when nothing is under way. Between beats there is nothing to
    /// wait for, and without this rule a press there would run a full hour of factory time on
    /// stage, past whatever the presenter was about to talk through.
    /// </para>
    /// <para>
    /// A tick that leaves the snapshot the same object stops the loop. The driver replaces the
    /// snapshot on every tick it advances, so an unchanged reference means it did not advance
    /// (a fault), and carrying on would spin to the cap without moving.
    /// </para>
    /// </summary>
    /// <param name="snapshot">The latest snapshot, read before the first tick and after each one.</param>
    /// <param name="advanceOneTick">Advances time by one tick.</param>
    /// <param name="objectiveReady">Whether the director would tick an objective on the given snapshot (<see cref="DemoDirector.WouldTick"/>).</param>
    /// <param name="storyPending">
    /// Whether the story itself is under way (<see cref="DemoDirector.ReplyPending"/>): Mara's reply,
    /// which comes on her own clock while nothing aboard need be moving. Without it F8 in the wait
    /// for her would see nothing under way and advance nothing, and the presenter would stand
    /// talking over a still screen until the reply came at the clock's own speed.
    /// </param>
    public static long Run(
        Func<WorldSnapshot> snapshot,
        Action advanceOneTick,
        Func<WorldSnapshot, bool> objectiveReady,
        long cap = Cap,
        bool storyPending = false)
    {
        var before = snapshot();
        if (!storyPending && !SomethingUnderWay(before))
            return 0;

        long advanced = 0;
        while (advanced < cap)
        {
            advanceOneTick();
            advanced++;

            var now = snapshot();
            if (ReferenceEquals(now, before))
                break;

            if (WaitEnded(before, now) || objectiveReady(now))
                break;

            before = now;
        }

        return advanced;
    }
}
