using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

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
/// It reads a <b>working permille</b>, not a tick, so the header and the animation read one number. The moment is taken to
/// the last whole tick, where the run's answers are the kernel's own and in whole kilograms: inside a tick a cut is drawn
/// growing evenly, and the header would flicker through grams no bot ever holds.
/// </para>
/// </summary>
public static class MissionProgress
{
    /// <summary>
    /// The progress of <paramref name="mission"/> at <paramref name="workingPermille"/> of its work while Working:
    /// nothing before it and everything after. Null for a trip that is not a field's, which has nothing to weigh.
    /// </summary>
    public static RunProgress? Of(MissionState mission, int workingPermille)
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
                var milliTick = Math.Clamp(workingPermille, 0, 1000) * run.WorkTicks / 1000 * 1000;
                return new RunProgress(
                    run.LandedAt(milliTick), Enumerable.Range(0, run.Bots.Count).Sum(bot => run.Carried(bot, milliTick)), run.Hold);
            default:
                return new RunProgress(run.Landed, 0, run.Hold);
        }
    }
}
