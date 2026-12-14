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
/// the corridor's, which is never paced. No beat is queued, so none can play stale at speed: a pass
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
/// <b>The corridor stays tick-locked everywhere.</b> Its walk is anchored to the patrol, and pacing it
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
    /// from) with a tick lasting <paramref name="msPerTick"/> (0, a demo shell, draws the kernel's
    /// exact moment). The result keeps the kernel's phase and trip share and moves only the permille
    /// within the work, and never into another round, so the header's count and the drawn slot stay
    /// one number. <see cref="Frame"/> is this and the rocks' wear together.
    /// </summary>
    public static TripMoment Moment(TripMoment kernel, SiteWork work, MissionTimeline timeline, long phaseMilliTicks, int msPerTick) =>
        Frame(kernel, work, timeline, phaseMilliTicks, msPerTick).Moment;

    /// <summary>
    /// The moment to draw (<see cref="Moment"/>) and the rocks' wear at it (<see cref="RockWear"/>),
    /// from one reading of the sortie's real time, so the drone and the rock it mines cannot be drawn
    /// at two moments. A sortie drawn on the kernel's clock wears by the drawn moment; a paced one by
    /// its real milliseconds through the work, which is what lets the loop repeat the miner's moves
    /// while the rock goes on breaking up.
    /// </summary>
    public static (TripMoment Moment, RockWear Wear) Frame(TripMoment kernel, SiteWork work, MissionTimeline timeline, long phaseMilliTicks, int msPerTick)
    {
        var unpaced = (kernel, RockWear.At(kernel, work, timeline));

        if (kernel.Phase != MissionPhase.Working || work.Sorties == 0 || msPerTick <= 0)
        {
            return unpaced;
        }

        var round = work.RoundAt(kernel.PhasePermille);
        var slotStart = work.RoundStart(round);
        var slotEnd = work.RoundStart(round + 1);

        var slotMs = MsIntoSortie(work, slotStart, slotEnd * work.WorkTicks, msPerTick);
        if (slotMs < OutboundMs + ReturnMs || SortieSteps.In(timeline, work, round) is not { } steps)
        {
            return unpaced;
        }

        var msInSortie = MsIntoSortie(work, slotStart, phaseMilliTicks, msPerTick);
        var remainingMs = Math.Max(0, slotMs - msInSortie);

        int start, end;
        long share;

        // The return is tested first: whatever pass of the loop has been reached, the last ReturnMs of
        // the slot are the way home, so a loop is cut short and the drone is home as the slot ends.
        if (remainingMs < ReturnMs)
        {
            (start, end) = (steps.Back.Start, steps.Unload.End);
            share = 1000 - (remainingMs * 1000 / ReturnMs);
        }
        else if (msInSortie < OutboundMs)
        {
            (start, end) = (steps.Out.Start, steps.Out.End);
            share = Math.Max(0, msInSortie) * 1000 / OutboundMs;
        }
        else
        {
            (start, end) = (steps.Cut.Start, steps.Collect.End);
            share = (msInSortie - OutboundMs) % WorkLoopMs * 1000 / WorkLoopMs;
        }

        // The last permille of a span is the next span's first, and for the round's own last span it
        // is the next round's: stop one short, so a drawn moment is always inside the kernel's slot.
        var drawn = Math.Clamp(start + ((end - start) * share / 1000), start, Math.Max(start, end - 1));

        // The work span in real time: from the end of the flight out to the turn for home, which is
        // the first millisecond with less than ReturnMs left (hence the one added), and the first cut
        // as long as the loop's cut is of one pass.
        var cutMs = WorkLoopMs * (long)(steps.Cut.End - steps.Cut.Start) / Math.Max(1, steps.Collect.End - steps.Cut.Start);
        var wear = RockWear.Span(round, work.Bots, msInSortie, OutboundMs, cutMs, slotMs - ReturnMs + 1);

        return (kernel with { PhasePermille = (int)drawn }, wear);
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
