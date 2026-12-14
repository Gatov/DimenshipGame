using Dimenship.Core.Content;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Missions;

/// <summary>How far a worked rock has been mined away (rift mining animation spec, Decision 5).</summary>
public enum WearStage
{
    /// <summary>Untouched: until the first cut of its sortie ends.</summary>
    Whole,

    /// <summary>Cut in two, the pieces drifting apart.</summary>
    Split,

    /// <summary>Broken to shards, drifting into the collector.</summary>
    Shards,

    /// <summary>Collected: from the miner's turn for home to the end of the trip.</summary>
    Gone,
}

/// <summary>
/// The wear of the rocks a mined site's trip works, at one moment: the sortie under way, the stage
/// its rock has reached and how far through that stage, in permille. Every other rock's stage follows
/// from the sortie (<see cref="Of"/>): an earlier sortie's rock is gone and a later one's is whole, so
/// a card, which is redrawn only when its standing changes, shows the trip's progress as missing rocks.
/// <para>
/// <b>It is a pure function of the moment</b>, like the pose it is drawn beside, so a jump and a
/// recording show the wear of the moment they land on and a frame counter has no say. It is read from
/// the sortie's work span, from the start of the first cut to the turn for home: whole until the
/// first cut ends, split until halfway through what is left, shards until the turn, gone after. The
/// span is the drawn moment's when the sortie is drawn on the kernel's clock (<see cref="At"/>), and
/// the real milliseconds of the paced sortie when it is paced (<see cref="PacedSortie.Frame"/>),
/// where the loop of cut and collection repeats the miner's moves and a second pass of it finds the
/// rock already in pieces. Either way it never goes back within one way of drawing.
/// </para>
/// <para>
/// Rejected: a rock that simply vanishes when its collection ends, which reads as a glitch; cut
/// apart, it reads as mining. And wear read from the loop's own position, which would make a rock
/// whole again at the start of every pass.
/// </para>
/// </summary>
/// <param name="Sortie">
/// The sortie whose rock is being worked; <c>0</c> before the work begins and the trip's sortie count
/// after it, so every rock is whole before the craft lands and gone once it lifts.
/// </param>
public readonly record struct RockWear(int Sortie, WearStage Stage, int StagePermille)
{
    /// <summary>Every rock whole: a trip not yet working, a timed site, or a trip that never left.</summary>
    public static RockWear Untouched { get; } = new(0, WearStage.Whole, 0);

    /// <summary>The stage of sortie <paramref name="sortie"/>'s rock, and how far through it, in permille.</summary>
    public (WearStage Stage, int Permille) Of(int sortie) =>
        sortie < Sortie ? (WearStage.Gone, 1000)
        : sortie > Sortie ? (WearStage.Whole, 0)
        : (Stage, StagePermille);

    /// <summary>
    /// The wear at <paramref name="drawn"/>, a moment drawn on the kernel's clock: a card's, the demo's,
    /// a paused or too-fast feed's. A trip working a site with no sorties (the archive) is untouched.
    /// </summary>
    public static RockWear At(TripMoment drawn, SiteWork work, MissionTimeline timeline)
    {
        switch (drawn.Phase)
        {
            case MissionPhase.Inbound or MissionPhase.Unloading or MissionPhase.Delivered:
                return new RockWear(work.Sorties, WearStage.Whole, 0);
            case not MissionPhase.Working:
                return Untouched;
        }

        if (work.Sorties == 0)
        {
            return Untouched;
        }

        var sortie = work.SortieAt(drawn.PhasePermille);

        return SortieSteps.In(timeline, work, sortie) is { } steps
            ? Span(sortie, drawn.PhasePermille, steps.Cut.Start, steps.Cut.End - steps.Cut.Start, steps.Collect.End)
            : new RockWear(sortie, WearStage.Whole, 0);
    }

    /// <summary>
    /// Which sortie works the rock on each place: the place every <c>Cut</c> faces, numbered in the
    /// timeline's order, which is the sorties'. A place no sortie cuts is not in it, and its rock is
    /// scenery that is never worn.
    /// </summary>
    public static IReadOnlyDictionary<string, int> Worked(MissionTimeline timeline)
    {
        var worked = new Dictionary<string, int>();

        foreach (var e in timeline.Bot)
        {
            if (e.Kind == TimelineEventKind.Cut)
            {
                worked.TryAdd(e.Faces, worked.Count);
            }
        }

        return worked;
    }

    /// <summary>
    /// The wear of sortie <paramref name="sortie"/> at <paramref name="t"/> on a span that starts at
    /// <paramref name="workStart"/>, cuts first for <paramref name="cutLength"/> and ends at
    /// <paramref name="workEnd"/>, all in one unit (the work's permille, or a paced sortie's real
    /// milliseconds). The first cut is held to half the span, so a span shorter than one pass of the
    /// loop (a paced sortie at ×5) still splits, shards and goes in sight of the miner.
    /// </summary>
    internal static RockWear Span(int sortie, long t, long workStart, long cutLength, long workEnd)
    {
        var firstCutEnd = workStart + Math.Min(cutLength, (workEnd - workStart) / 2);
        var splitEnd = firstCutEnd + ((workEnd - firstCutEnd) / 2);

        if (t < firstCutEnd)
        {
            return new RockWear(sortie, WearStage.Whole, 0);
        }

        if (t < splitEnd)
        {
            return new RockWear(sortie, WearStage.Split, Through(t, firstCutEnd, splitEnd));
        }

        return t < workEnd
            ? new RockWear(sortie, WearStage.Shards, Through(t, splitEnd, workEnd))
            : new RockWear(sortie, WearStage.Gone, 1000);
    }

    private static int Through(long t, long from, long to) => (int)((t - from) * 1000 / (to - from));
}

/// <summary>
/// One sortie's five steps in a mined site's timeline: out, cut, collect, back and unload, found by the
/// kernel's slot (<see cref="SiteWork.SlotStart"/>). One finder for the pacing and the wear, so the two
/// cannot read a sortie's steps two ways.
/// </summary>
internal sealed record SortieSteps(TimelineEvent Out, TimelineEvent Cut, TimelineEvent Collect, TimelineEvent Back, TimelineEvent Unload)
{
    /// <summary>Sortie <paramref name="sortie"/>'s steps, or null for a timeline that does not lay out all five in its slot.</summary>
    public static SortieSteps? In(MissionTimeline timeline, SiteWork work, int sortie)
    {
        var slotStart = work.SlotStart(sortie);
        var slotEnd = work.SlotStart(sortie + 1);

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

        return outbound is null || cut is null || collect is null || back is null || unload is null
            ? null
            : new SortieSteps(outbound, cut, collect, back, unload);
    }
}
