using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// How far a field trip has got: <see cref="RocksCut"/> of the <see cref="Rocks"/> its run cuts, and
/// <see cref="Landed"/> of the <see cref="Hold"/>, the most the trip could land (<see cref="SiteRun.Hold"/>), in
/// milli-units. Measured against the hold and not against what this crew lands, so a short trip reads short and its
/// cargo bar never fills on less. The reading the Missions feed's header shows
/// (<c>ON SITE · 2/4 ROCKS · 4,000/8,000</c>, mining bot programs spec, Decision 9).
/// </summary>
public sealed record RunProgress(int RocksCut, int Rocks, long Landed, long Hold);

/// <summary>
/// A projection, thrown away after use: a field trip's progress, from its run and a moment.
/// <para>
/// It reads a <b>working permille</b>, not a tick, so the header and the animation read one number: tick <c>t</c> of
/// the work has been reached at the least permille <c>p</c> with <c>t × 1000 ≤ p × WorkTicks</c>, which is the
/// comparison both make. A rock counts once its cut has ended, and its load once the unload that put it in the craft
/// has, so the count never runs ahead of the bot drawn cutting it.
/// </para>
/// </summary>
public static class MissionProgress
{
    /// <summary>
    /// The progress of <paramref name="mission"/> at <paramref name="workingPermille"/> of its work while Working:
    /// nothing before it and everything after. Null for a trip that is not a field's, which has no rocks to count.
    /// </summary>
    public static RunProgress? Of(MissionState mission, int workingPermille)
    {
        ArgumentNullException.ThrowIfNull(mission);
        if (mission.Run is not { } run)
        {
            return null;
        }

        var cuts = run.Bots.SelectMany(legs => legs).Where(l => l.Kind == LegKind.Cut).ToList();
        var unloads = run.Bots.SelectMany(legs => legs).Where(l => l.Kind == LegKind.Unload).ToList();
        switch (mission.Phase)
        {
            case MissionPhase.Preparing or MissionPhase.Outbound or MissionPhase.Cancelled:
                return new RunProgress(0, cuts.Count, 0, run.Hold);
            case MissionPhase.Working:
                var permille = Math.Clamp(workingPermille, 0, 1000);
                bool Reached(long tick) => tick * 1000 <= permille * run.WorkTicks;
                return new RunProgress(
                    cuts.Count(l => Reached(l.End)), cuts.Count, unloads.Where(l => Reached(l.End)).Sum(l => l.Cargo), run.Hold);
            default:
                return new RunProgress(cuts.Count, cuts.Count, run.Landed, run.Hold);
        }
    }
}
