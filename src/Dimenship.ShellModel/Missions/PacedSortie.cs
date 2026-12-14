using Dimenship.Core.Content;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// Moves a sortie site's miner in real seconds, whatever the trip's length in ticks (mission monitor
/// spec, Decision 7). The kernel's moment says which round is under way and how far through the work
/// the trip is; this says where in that round's five steps the drone is drawn, so a trip of twenty
/// minutes is not a drone crawling through one flight for ten of them.
/// <para>
/// A sortie is drawn as three real-time passes inside its own slot: the flight out for
/// <see cref="OutboundMs"/>, then a loop of the cut and the collection that repeats every
/// <see cref="WorkLoopMs"/> for as long as the kernel's sortie lasts, then the flight home and the
/// unloading in the last <see cref="ReturnMs"/>. The return is found from the kernel's own clock (the
/// real milliseconds left in the slot), so the drone is home as the sortie ends and is never behind
/// the kernel. The loop stands for work the kernel has not yet reported, which is the one honest
/// thing a scene with no simulation under it can show; the simulation's own events replace it later.
/// </para>
/// <para>
/// Beats are the three passes and nothing queued: the return and unload are the sortie's beat, the
/// departure and landing stay the kernel's <c>Preparing</c>, <c>Outbound</c> and <c>Inbound</c>
/// moments (the craft moves there and does not crawl, since only the craft moves), and the alarm is
/// the archive's, which is never paced. No beat is queued, so none can play stale at speed: a pass
/// the clock has already left is simply not the one drawn. Only a sortie slot long enough in real
/// time to hold an outbound and a return is paced at all, so at ×30 the kernel's moment is drawn.
/// </para>
/// <para>
/// <b>It paces the round, and so the whole crew.</b> A crew flies one sortie per bot in each round
/// (<see cref="SiteWork.Rounds"/>), and every lane of the timeline lays its sortie out at the same
/// shares of the round (<see cref="Demo.DemoTimelines.Rift"/>), so the first lane's five steps are
/// every lane's: the one drawn permille found from them puts every miner on the same step of its own
/// sortie. The first lane is read because it flies in every round; a further lane may sit the last
/// round out aboard. With one bot a round is a sortie, and this is the pacing it always was.
/// </para>
/// <para>
/// <b>The archive stays tick-locked everywhere.</b> Its walk is anchored to the patrol, and pacing it
/// would break the alarm's timing. A timed site has no sorties, so it is returned unchanged. Integers
/// only, as everything here.
/// </para>
/// <para>
/// <b>It is a pure function of the kernel's clock.</b> The real time spent in the sortie is the time
/// the kernel has spent in its slot (<see cref="TripClock.PhaseMilliTicks"/>) at the speed the clock
/// runs, so a sortie watched throughout plays out, loops and comes back, and a feed shown mid-sortie,
/// a clock resumed after a pause and a speed change all draw the drone where the kernel has it. A
/// caller that summed frame time of its own had to guess when that sum stopped being true (a feed
/// hidden, a pause with single steps in it, a speed change) and re-seed it from the kernel, which is
/// this, kept only because the permille it read was too coarse to move a drone smoothly.
/// </para>
/// </summary>
public static class PacedSortie
{
    /// <summary>Real milliseconds the drone spends flying out to its rock.</summary>
    public const int OutboundMs = 3000;

    /// <summary>Real milliseconds the drone spends flying home and unloading, at the end of the slot.</summary>
    public const int ReturnMs = 3000;

    /// <summary>Real milliseconds of one pass of the cutting and collecting loop.</summary>
    public const int WorkLoopMs = 4000;

    /// <summary>
    /// The moment to draw for <paramref name="kernel"/>, <paramref name="phaseMilliTicks"/> into its
    /// phase (<see cref="TripClock.PhaseMilliTicks"/>, the reading the kernel's permille was rounded
    /// from) with a tick lasting <paramref name="msPerTick"/> (0 while paused, which draws the
    /// kernel's exact moment). The result keeps the kernel's phase and trip share and moves only the
    /// permille within the work, and never into another round, so the header's count and the drawn
    /// slot stay one number.
    /// </summary>
    public static TripMoment Moment(TripMoment kernel, SiteWork work, MissionTimeline timeline, long phaseMilliTicks, int msPerTick)
    {
        if (kernel.Phase != MissionPhase.Working || work.Sorties == 0 || msPerTick <= 0)
        {
            return kernel;
        }

        var round = work.RoundAt(kernel.PhasePermille);
        var slotStart = work.RoundStart(round);
        var slotEnd = work.RoundStart(round + 1);

        var slotMs = MsIntoSortie(work, slotStart, slotEnd * work.WorkTicks, msPerTick);
        if (slotMs < OutboundMs + ReturnMs)
        {
            return kernel;
        }

        var msInSortie = MsIntoSortie(work, slotStart, phaseMilliTicks, msPerTick);
        var remainingMs = Math.Max(0, slotMs - msInSortie);

        TimelineEvent? outbound = null, cut = null, collect = null, back = null, unload = null;
        var flights = 0;
        // The first lane flies in every round, and every lane shares its steps' shares of the round.
        foreach (var e in timeline.Bot)
        {
            if (e.Start < slotStart || e.End > slotEnd)
            {
                continue;
            }

            switch (e.Kind)
            {
                case TimelineEventKind.Fly when flights++ == 0: outbound = e; break;
                case TimelineEventKind.Fly: back = e; break;
                case TimelineEventKind.Cut: cut = e; break;
                case TimelineEventKind.Collect: collect = e; break;
                case TimelineEventKind.Unload: unload = e; break;
            }
        }

        if (outbound is null || cut is null || collect is null || back is null || unload is null)
        {
            return kernel;
        }

        int start, end;
        long share;

        // The return is tested first: whatever pass of the loop has been reached, the last ReturnMs of
        // the slot are the way home, so a loop is cut short and the drone is home as the slot ends.
        if (remainingMs < ReturnMs)
        {
            (start, end) = (back.Start, unload.End);
            share = 1000 - (remainingMs * 1000 / ReturnMs);
        }
        else if (msInSortie < OutboundMs)
        {
            (start, end) = (outbound.Start, outbound.End);
            share = Math.Max(0, msInSortie) * 1000 / OutboundMs;
        }
        else
        {
            (start, end) = (cut.Start, collect.End);
            share = (msInSortie - OutboundMs) % WorkLoopMs * 1000 / WorkLoopMs;
        }

        // The last permille of a span is the next span's first, and for the round's own last span it
        // is the next round's: stop one short, so a drawn moment is always inside the kernel's slot.
        var drawn = Math.Clamp(start + ((end - start) * share / 1000), start, Math.Max(start, end - 1));
        return kernel with { PhasePermille = (int)drawn };
    }

    /// <summary>
    /// Real milliseconds from the start of the sortie whose slot begins at <paramref name="slotStart"/>
    /// (a permille of the work) to <paramref name="phaseMilliTicks"/> into the work, at
    /// <paramref name="msPerTick"/>: the one conversion from the kernel's clock to the drone's, for the
    /// slot's length, the time spent in it and the time left alike.
    /// </summary>
    private static long MsIntoSortie(SiteWork work, int slotStart, long phaseMilliTicks, int msPerTick) =>
        (phaseMilliTicks - (slotStart * work.WorkTicks)) * msPerTick / 1000;
}
