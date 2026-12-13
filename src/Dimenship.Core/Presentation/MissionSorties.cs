using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// Which sortie a craft's bot is on, of how many, and how much it has mined of how much: the
/// reading the mission panel's header and a pad's card both show (the space mining bot spec).
/// <see cref="Current"/> is 1-based, and 0 before the work begins.
/// </summary>
public sealed record SortieReading(int Current, int Count, long Mined, long Amount);

/// <summary>
/// A projection, thrown away after use: the sortie reading of a trip, from its work and a moment.
/// <para>
/// It reads a <b>working permille</b>, not a tick, so the header and the animation read one number:
/// the animation's slot is <see cref="SiteWork.SortieAt"/> of the same permille, and a reading
/// worked out from whole ticks would change its count a sub-tick away from the bot's loop. A
/// sortie's load counts once its slot has ended, which is when the bot has unloaded it into the
/// craft, and the last load is whatever is left of the amount, so the count never passes it.
/// </para>
/// </summary>
public static class MissionSorties
{
    /// <summary>
    /// The reading of a trip doing <paramref name="work"/> in <paramref name="phase"/>, at
    /// <paramref name="workingPermille"/> of the work while Working. Null for a timed site, which
    /// has no sorties, and for a trip that never left or is lost, which has nothing to count.
    /// </summary>
    public static SortieReading? Of(SiteWork work, MissionPhase phase, int workingPermille)
    {
        if (work.Sorties == 0)
        {
            return null;
        }

        switch (phase)
        {
            case MissionPhase.Preparing:
            case MissionPhase.Outbound:
                return new SortieReading(0, work.Sorties, 0, work.Amount);
            case MissionPhase.Working:
                var sortie = work.SortieAt(workingPermille);
                return new SortieReading(sortie + 1, work.Sorties, Math.Min(work.Amount, sortie * work.Load), work.Amount);
            case MissionPhase.Inbound:
            case MissionPhase.Unloading:
            case MissionPhase.Delivered:
                return new SortieReading(work.Sorties, work.Sorties, work.Amount, work.Amount);
            default:
                return null;
        }
    }
}
