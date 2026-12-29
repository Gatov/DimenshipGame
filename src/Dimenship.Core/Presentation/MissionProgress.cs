using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;

namespace Dimenship.Core.Presentation;

/// <summary>
/// How far a field trip has got, in milli-units: what is <see cref="Landed"/>, what its bots are
/// <see cref="Carried"/> home with or still filling up with, and the <see cref="Hold"/>, the most the trip could land
/// (<see cref="FieldRun.Hold"/>). Measured against the hold and not against what this crew lands, so a short trip reads
/// short and its cargo bar never fills on less. Rocks are not counted: a rock is no unit of work now that a bot leaves one
/// half cut and shares another, so <c>2/4 ROCKS</c> would say nothing of how much is done. The reading the Missions
/// feed's header shows (<c>LANDED 2,400 kg · ABOARD 800 kg</c>, seeded rock field spec, Decision 10).
/// </summary>
public sealed record RunProgress(long Landed, long Carried, long Hold);

/// <summary>
/// A projection, thrown away after use: a field trip's progress, from its run and a moment.
/// <para>
/// It reads a <b>working permille</b> and the thousandths past it, not a tick, and turns them into a milli-tick as the
/// animation does (<see cref="MilliTick"/>), so the header and the rocks read one number. The moment is then taken to
/// the last whole tick, where the run's answers are the kernel's own and in whole kilograms: inside a tick a cut is drawn
/// growing evenly, and the header would flicker through grams no bot ever holds.
/// </para>
/// </summary>
public static class MissionProgress
{
    /// <summary>
    /// The milli-tick of a work of <paramref name="workTicks"/> that a moment of it is: <paramref name="permille"/> and
    /// <paramref name="subPermille"/>, the thousandths past it. A moment is a milli-tick rounded down to a thousandth of a
    /// permille, which is finer than a milli-tick for a work of under a thousand ticks, so rounding up here gives back the
    /// very one it was made from. Rounded down, every whole tick would be read as the last instant of the one before it: a
    /// header would count a load a tick after its bot was drawn putting it down.
    /// </summary>
    public static long MilliTick(long workTicks, int permille, int subPermille) =>
        IntMath.CeilDiv((((long)permille * 1000) + Math.Clamp(subPermille, 0, 999)) * workTicks, 1000);

    /// <summary>
    /// The progress of <paramref name="mission"/> at <paramref name="workingPermille"/> of its work, and
    /// <paramref name="subPermille"/> thousandths of the next, while Working: nothing before it and everything after.
    /// Null for a trip that is not a field's, which has nothing to weigh, and for a field's trip the craft has not arrived
    /// on, whose run the snapshot withholds (<see cref="MissionState.Run"/>).
    /// </summary>
    public static RunProgress? Of(MissionState mission, int workingPermille, int subPermille = 0)
    {
        ArgumentNullException.ThrowIfNull(mission);
        if (mission.Run is not { } run)
        {
            return null;
        }

        switch (mission.Phase)
        {
            case MissionPhase.Preparing or MissionPhase.Outbound or MissionPhase.Cancelled:
                return new RunProgress(0, 0, run.Hold);
            case MissionPhase.Working:
                var wholeTick = MilliTick(run.WorkTicks, Math.Clamp(workingPermille, 0, 1000), subPermille) / 1000 * 1000;
                long carried = 0;
                for (var bot = 0; bot < run.Bots.Count; bot++)
                {
                    carried += run.Carried(bot, wholeTick);
                }

                return new RunProgress(run.LandedAt(wholeTick), carried, run.Hold);
            default:
                return new RunProgress(run.Landed, 0, run.Hold);
        }
    }
}
