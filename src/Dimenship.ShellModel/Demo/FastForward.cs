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
    /// Preparing through Unloading, or a plan still Active.
    /// </summary>
    public static bool SomethingUnderWay(WorldSnapshot snapshot) =>
        snapshot.Missions.Any(m => MissionPhases.IsUnderWay(m.Phase))
        || snapshot.Plans.Any(p => p.State == PlanState.Active);

    /// <summary>
    /// Whether a wait that was on in <paramref name="before"/> has finished in <paramref name="now"/>:
    /// a mission that was under way is Delivered or Cancelled, or a plan that was Active is not
    /// and no craft is away.
    /// <para>
    /// A plan finishing is ignored while any mission is under way in <paramref name="now"/>. A
    /// fast-forward goes through a wait (publisher demo spec, D4), and a trip is the wait the
    /// presenter pressed it for. On the shipped path the pad's load plan is still Active when the
    /// craft leaves and finishes part way through the flight, and no beat waits on it, so ending
    /// there would stop the press mid-trip and take a second to finish it.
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

        return false;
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
    public static long Run(
        Func<WorldSnapshot> snapshot,
        Action advanceOneTick,
        Func<WorldSnapshot, bool> objectiveReady,
        long cap = Cap)
    {
        var start = snapshot();
        if (!SomethingUnderWay(start))
            return 0;

        var before = start;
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
