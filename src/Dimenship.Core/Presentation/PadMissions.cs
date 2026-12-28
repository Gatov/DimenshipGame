using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// A Launch Pad's missions as its panel shows them (D13): the one under way, and the last one that
/// finished. <see cref="UnderWay"/> is null on a pad with no craft out or preparing;
/// <see cref="LastFinished"/> is null on a pad that has never finished one.
/// <para>
/// A projection over the snapshot, thrown away, like <see cref="ConstructionProgress"/>. The ledger
/// keeps every mission ever launched and is never trimmed, so what a view shows of it is a filter,
/// and a filter written in each view is written differently in each: the pad card, the pad's
/// controls and the demo director would disagree about whether a called-back launch is still
/// "the mission". It lives here once. A cancelled mission counts as finished beside a delivered
/// one, and a lost one, whose craft came home empty, because to the pad each means the craft is home and the pad is free to launch again.
/// </para>
/// </summary>
public sealed record PadMissions(MissionState? UnderWay, MissionState? LastFinished)
{
    /// <summary>
    /// The missions of <paramref name="dock"/>, in the snapshot's ledger order, so the latest
    /// finished is the last one listed. Another pad's missions are never read.
    /// </summary>
    public static PadMissions For(WorldSnapshot snapshot, ExecutorId dock)
    {
        MissionState? underWay = null;
        MissionState? lastFinished = null;

        foreach (var mission in snapshot.Missions)
        {
            if (mission.Dock != dock)
            {
                continue;
            }

            if (MissionPhases.IsUnderWay(mission.Phase))
            {
                underWay = mission;
            }
            else if (mission.Phase is MissionPhase.Delivered or MissionPhase.Cancelled or MissionPhase.Lost)
            {
                lastFinished = mission;
            }
        }

        return new PadMissions(underWay, lastFinished);
    }
}
