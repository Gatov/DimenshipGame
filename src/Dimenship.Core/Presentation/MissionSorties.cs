using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// Which sortie a craft's bot is on, of how many, and how much it has mined of how much: the
/// reading the Missions feed's header and a pad's card both show (the space mining bot spec).
/// <see cref="Current"/> is 1-based, and 0 before the work begins. With a crew it is the highest
/// sortie under way, since a round flies <see cref="Bots"/> of them at once, and never past
/// <see cref="Count"/>. <see cref="Bots"/> is the crew (<see cref="SiteWork.Bots"/>), carried so the
/// header can say how many fly; it defaults to one, so a one-bot reading is the one it always was.
/// </summary>
public sealed record SortieReading(int Current, int Count, long Mined, long Amount, int Bots = 1);

/// <summary>
/// A projection, thrown away after use: the sortie reading of a trip, from its work and a moment.
/// <para>
/// It reads a <b>working permille</b>, not a tick, so the header and the animation read one number:
/// the animation's slot is <see cref="SiteWork.RoundAt"/> of the same permille, and a reading
/// worked out from whole ticks would change its count a sub-tick away from the bot's loop. A
/// round's loads count once its slot has ended, which is when its bots have unloaded them into the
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
                return new SortieReading(0, work.Sorties, 0, work.Amount, work.Bots);
            case MissionPhase.Working:
                var round = work.RoundAt(workingPermille);
                var current = Math.Min(work.Sorties, (round + 1) * work.Bots);
                var mined = Math.Min(work.Amount, round * work.Bots * work.Load);
                return new SortieReading(current, work.Sorties, mined, work.Amount, work.Bots);
            case MissionPhase.Inbound:
            case MissionPhase.Unloading:
            case MissionPhase.Delivered:
                return new SortieReading(work.Sorties, work.Sorties, work.Amount, work.Amount, work.Bots);
            default:
                return null;
        }
    }
}
