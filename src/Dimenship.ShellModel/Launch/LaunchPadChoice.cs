using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Launch;

/// <summary>
/// The Launch Pad a "go to the launch pad" command takes the player to (launch holoscreen spec,
/// Decision 3): the first pad that is built and has no craft under way, else the first built pad,
/// else the first pad, and none only when the vessel has no pad whose space is ready.
/// <para>
/// The ladder has no rung that answers nothing while a ready pad exists, on purpose. A briefing's button
/// that did nothing on a new campaign (no pad built yet) or with every craft away would read as
/// broken, and the player would have nothing to press but that button; the unbuilt slot, or the pad
/// whose craft is out, is still where the next thing is done, and selecting it shows why. The order
/// is the pads' declaration order, the order their Missions feeds keep, so the command and the
/// monitor never name two different "first" pads.
/// </para>
/// <para>
/// Only a pad whose space is ready stands on the ladder at all
/// (<see cref="MissionMonitorModel.ReadyPads"/>; unfinished vessel spec, Decision 8). An unbuilt pad
/// is still where its unit is ordered, but a pad that is bare hull is a plate with nothing to select
/// for, and the command pointing at it would show the player the one slot they can do least with.
/// So the answer is null when every pad is bare, as when there is none.
/// </para>
/// </summary>
public static class LaunchPadChoice
{
    public static ExecutorId? For(WorldSnapshot snapshot, IReadOnlyList<ExecutorId> pads)
    {
        var ready = MissionMonitorModel.ReadyPads(pads, snapshot);
        var built = ready.Where(pad => snapshot.Executor(pad) is { Built: true }).ToList();
        return built.Where(pad => PadMissions.For(snapshot, pad).UnderWay is null)
            .Concat(built)
            .Concat(ready)
            .Select(pad => (ExecutorId?)pad)
            .FirstOrDefault();
    }
}
