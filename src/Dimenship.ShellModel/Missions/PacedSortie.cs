using Dimenship.Core.Content;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// Moves a sortie site's miner in real seconds, whatever the trip's length in ticks (mission monitor
/// spec, Decision 7). The kernel's moment says which sortie is under way and how far through the work
/// the trip is; this says where in that sortie's five steps the drone is drawn, so a trip of twenty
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
/// <b>The archive stays tick-locked everywhere.</b> Its walk is anchored to the patrol, and pacing it
/// would break the alarm's timing. A timed site has no sorties, so it is returned unchanged. Integers
/// only, as everything here, and a pure function: the caller owns the milliseconds, resets them when
/// the sortie changes and adds a frame's <c>FrameClock.StepMs</c> only while the clock runs.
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
    /// The moment to draw for <paramref name="kernel"/>, with <paramref name="msInSortie"/> real
    /// milliseconds spent in the sortie under way and a tick lasting <paramref name="msPerTick"/> (0
    /// while paused, which draws the kernel's exact moment). The result keeps the kernel's phase and
    /// trip share and moves only the permille within the work, and never into another sortie, so the
    /// header's count and the drawn slot stay one number.
    /// </summary>
    public static TripMoment Moment(TripMoment kernel, SiteWork work, MissionTimeline timeline, long msInSortie, int msPerTick)
    {
        if (kernel.Phase != MissionPhase.Working || work.Sorties == 0 || msPerTick <= 0)
        {
            return kernel;
        }

        var sortie = work.SortieAt(kernel.PhasePermille);
        var slotStart = work.SlotStart(sortie);
        var slotEnd = work.SlotStart(sortie + 1);

        var slotMs = (slotEnd - slotStart) * work.WorkTicks * msPerTick / 1000;
        if (slotMs < OutboundMs + ReturnMs)
        {
            return kernel;
        }

        var remainingMs = Math.Max(0, (slotEnd - kernel.PhasePermille) * work.WorkTicks * msPerTick / 1000);

        TimelineEvent? outbound = null, cut = null, collect = null, back = null, unload = null;
        var flights = 0;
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

        // The return is tested first: the kernel's clock is the truth about how long is left, and a
        // caller whose milliseconds are behind it (a feed first shown late in the slot, a speed
        // change, a hitch) must still bring the drone home as the slot ends and never fly it out
        // from the dock for seconds that belong to the way back.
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

        // The last permille of a span is the next span's first, and for the sortie's own last span it
        // is the next sortie's: stop one short, so a drawn moment is always inside the kernel's slot.
        var drawn = Math.Clamp(start + ((end - start) * share / 1000), start, Math.Max(start, end - 1));
        return kernel with { PhasePermille = (int)drawn };
    }
}
