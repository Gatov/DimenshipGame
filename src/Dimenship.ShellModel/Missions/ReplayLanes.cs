using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// What a bot is doing over one stretch of a lane (trip simulation spec, Decision 13). The first six are a mining trip's and
/// the rest a fight's; a mode with other work appends its own, each with a word (<see cref="ReplayWords.Of"/>) and a tone
/// (<see cref="LaneLook.ToneOf"/>), and the view that draws a lane changes for none of them. The order is the legend's.
/// </summary>
public enum LaneKind
{
    Flying,
    Cutting,
    Unloading,

    /// <summary>Standing because no rock answered the bot's target, loaded or not: the report's <c>WAITED n S</c>.</summary>
    Waiting,

    /// <summary>Standing with cargo aboard and nothing in hand, outside a wait.</summary>
    Holding,

    /// <summary>Standing empty, outside a wait.</summary>
    Idle,

    /// <summary>After a flier of the other crew, on the way to it and round it (drone swarm spec, Decision 11).</summary>
    Fighting,

    /// <summary>Taking a fallen drone's scrap aboard.</summary>
    Loading,

    /// <summary>Lying where it fell, to the end of the work.</summary>
    Down,

    /// <summary>A drone circling the ship it guards, with nobody to fight.</summary>
    Patrolling,

    /// <summary>A bot on its way in because its tactic is retreat (fighter programs spec, Decision 18). Apart from flying, since it may yet turn back.</summary>
    Retreating,
}

/// <summary>
/// How a span is drawn: its role in a trip and not its activity, so the lanes are not mining's alone (the owner,
/// 2026-12-27: a combat mode is to use them). A view maps each tone to a colour of the palette and knows no
/// <see cref="LaneKind"/>. Two kinds may share a tone, and are then told apart by the legend and the tooltip.
/// </summary>
public enum LaneTone
{
    /// <summary>Getting somewhere.</summary>
    Travel,

    /// <summary>Doing what the trip is for.</summary>
    Work,

    /// <summary>What the work made passing from one hold to another.</summary>
    Handover,

    /// <summary>Time lost standing, which the player may want to mend.</summary>
    Lost,

    /// <summary>Time lost standing while carrying what could have been delivered.</summary>
    Burdened,

    /// <summary>Nothing to do and nothing wrong.</summary>
    Quiet,

    /// <summary>Out of the trip for good.</summary>
    Fallen,
}

/// <summary>
/// The one table from a kind of span to its tone. It lives with the model and has a test, because a view that chose
/// colours by kind would have to be opened for every kind a new mode adds, and a kind it forgot would be drawn as
/// nothing at all.
/// </summary>
public static class LaneLook
{
    public static LaneTone ToneOf(LaneKind kind) => kind switch
    {
        LaneKind.Flying => LaneTone.Travel,
        LaneKind.Cutting => LaneTone.Work,
        LaneKind.Unloading => LaneTone.Handover,
        LaneKind.Waiting => LaneTone.Lost,
        LaneKind.Holding => LaneTone.Burdened,
        LaneKind.Idle => LaneTone.Quiet,
        LaneKind.Fighting => LaneTone.Work,
        LaneKind.Loading => LaneTone.Handover,
        LaneKind.Down => LaneTone.Fallen,
        LaneKind.Patrolling => LaneTone.Quiet,
        LaneKind.Retreating => LaneTone.Travel,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A kind of span with no tone."),
    };
}

/// <summary>
/// One stretch of one bot's work, in ticks from the launch, <paramref name="End"/> exclusive. <paramref name="Whom"/> is who a
/// <see cref="LaneKind.Fighting"/> span is a fight with, by the name on that one's own lane, or whom a <see cref="LaneKind.Retreating"/> one still
/// shoots at, and null on any other: a flier that turns to another target starts another span, or a lane would show one long fight and never say
/// that it had turned. A change of tactic starts none, since it is the same fight, and the sentence under the lanes says how it is flown.
/// </summary>
public sealed record LaneSpan(LaneKind Kind, long Start, long End, string? Whom = null);

/// <summary>
/// A line of the report about a moment, on the lane of a bot it speaks of. <paramref name="At"/> is in ticks from the
/// launch, <paramref name="Line"/> the index of its line in <see cref="ReplayLanes.Report"/>, and
/// <paramref name="Text"/> that line's words, which are the mark's tooltip: after a seek to mid-trip the report is not
/// on screen, and the mark is then the only place the line can be read. It carries nothing of the kernel's note: the
/// lanes are not mining's alone, and a mark that named a kind of mining note could stand on no other trip's lane.
/// </summary>
public sealed record LaneMark(long At, int Line, string Text);

/// <summary>
/// One flier's lane: the bay it flew from, 0 for a drone, its name as the report says it, its spans end to end, and its marks in order.
/// </summary>
public sealed record BotLane(int Bay, string Name, IReadOnlyList<LaneSpan> Spans, IReadOnlyList<LaneMark> Marks);

/// <summary>
/// A line of the report as a replay shows it: its words, and the tick from the launch it leads to, or null for a line
/// about the whole trip, which leads nowhere. <paramref name="Outcome"/> is how a fight came out, in
/// <see cref="SimulationWords.Outcome"/>'s words, on the one line that says it (<see cref="FightBill.Verdict"/>), and null on every other.
/// </summary>
public sealed record ReportLine(string Text, long? At, string? Outcome = null)
{
    /// <summary>Lines that lead nowhere: a pad's live feed, which has no moment of a trip to go to, and a line about the whole trip.</summary>
    public static IReadOnlyList<ReportLine> Plain(IEnumerable<string> lines) => lines.Select(line => new ReportLine(line, null)).ToList();

    /// <summary>
    /// How many of a report's <paramref name="lines"/> a strip with room for <paramref name="cells"/> leaves out, straight after the first, where
    /// <see cref="ReplayWords.MoreLines"/> stands in their place. 0 when all fit, and null when not even the first, that count and the last do.
    /// <para>
    /// The middle goes, and never the end: how the trip came out and what it cost are the last lines, and what happened on the way is on the lanes too. A strip
    /// that is hidden whole when it is too long hides the very fights that went on longest.
    /// </para>
    /// </summary>
    public static int? LeftOut(int lines, int cells) => lines <= cells ? 0 : cells < 3 ? null : lines - cells + 1;
}

/// <summary>
/// A trip that is home, read as a lane for each bot under the replay's scrub bar (trip simulation spec, Decisions 13
/// and 14): what each bot was doing at every tick of the work, and where on its lane each line of the report belongs.
/// <para>
/// <b>It is a reading of the run and the report, and keeps no trace.</b> The run's legs say where a bot flew, cut and
/// unloaded, and the report's notes say which standing was a wait, so a lane can never show a wait the report does not
/// count or miss one it does. A lane worked out from a trace of the program's steps was rejected: it would be a second
/// account of the trip, and the first time the two disagreed the player would be shown both.
/// </para>
/// <para>
/// <b>A standing tick is read by one rule</b>, in this order: inside the span of a <see cref="RunNoteKind.NoRockMatched"/>
/// note (<see cref="RunNoteKind.NothingMatched"/> where a swarm flies) it is <see cref="LaneKind.Waiting"/>, loaded or not; else with cargo aboard it is <see cref="LaneKind.Holding"/>;
/// else <see cref="LaneKind.Idle"/>. A bot with a <see cref="RunNoteKind.NeverMatched"/> or
/// <see cref="RunNoteKind.NeverMatchedAnything"/> note waits for the whole work.
/// Each note is one waiting span of exactly its <see cref="RunNote.Ticks"/>, never merged with the next, so every
/// <c>WAITED n S</c> of the report can be found and measured on a lane. The report's <c>HELD CARGO n S</c> is a sum
/// over several stands and may count ticks that are waits here: the two lines answer different questions, and the
/// lane sides with the wait.
/// </para>
/// <para>
/// <b>A lane covers the work only.</b> The preparation and the two transits are the craft's, the same for every bot,
/// and a view draws them once across the lanes from <see cref="WorkStart"/>, <see cref="WorkEnd"/> and
/// <see cref="Length"/>, which are the lengths <see cref="MissionReplay"/> plays, so a place on a lane and the scrub
/// bar's handle over it are one moment.
/// </para>
/// <para>
/// <b>Where a swarm flew each drone has a lane too</b>, under the bots' (<see cref="All"/>; drone swarm spec, Decision 16), read by the same
/// rule from its own legs. <see cref="Bots"/> stays the crew's alone, because a lane's number there is a bot's place in the trip's crew, by
/// which its reasons are found, and a drone has none to tell.
/// </para>
/// </summary>
public sealed class ReplayLanes
{
    private ReplayLanes(
        long length, long workStart, long workEnd, IReadOnlyList<BotLane> bots, IReadOnlyList<BotLane> drones, IReadOnlyList<ReportLine> report)
    {
        Length = length;
        WorkStart = workStart;
        WorkEnd = workEnd;
        Bots = bots;
        All = bots.Concat(drones).ToList();
        Report = report;
        Kinds = All.SelectMany(lane => lane.Spans).Select(span => span.Kind).Distinct().OrderBy(kind => kind).ToList();
    }

    /// <summary>Launch to landing, in ticks.</summary>
    public long Length { get; }

    /// <summary>The tick from the launch the work begins at: the preparation and the way out.</summary>
    public long WorkStart { get; }

    /// <summary>The tick the work ends at. Equal to <see cref="WorkStart"/> when nobody left the craft.</summary>
    public long WorkEnd { get; }

    /// <summary>A lane a bot, in bay order.</summary>
    public IReadOnlyList<BotLane> Bots { get; }

    /// <summary>
    /// Every lane drawn, from the top: <see cref="Bots"/>, then a lane a drone by its number. A lane's number anywhere outside this class is
    /// its place here, so a bot's is the same in both.
    /// </summary>
    public IReadOnlyList<BotLane> All { get; }

    /// <summary>A fight's verdict, the leading lines, then one line a note of the run's report, in the report's order, then the trailing lines.</summary>
    public IReadOnlyList<ReportLine> Report { get; }

    /// <summary>
    /// The kinds of span these lanes hold, in <see cref="LaneKind"/>'s order: what a legend lists. A fixed list would
    /// explain colours that are not on screen, and would be mining's list under a trip of another sort.
    /// </summary>
    public IReadOnlyList<LaneKind> Kinds { get; }

    /// <summary>
    /// The lanes of a trip that is home and has a run, or null: for a trip with no run (a timed site's, one called
    /// back) and for one still away, whose run already holds what its bots have yet to do. A replay's
    /// <see cref="MissionReplay.Mission"/> is the trip at the moment on screen and so is refused mid-flight; the lanes
    /// are made once, from the trip the replay was opened on.
    /// </summary>
    /// <param name="names">A bay's bot as the report names it (<c>CrewNames</c>, or a simulation's copies).</param>
    /// <param name="leading">Lines the caller puts before the run's, such as a simulation's comparison. They are about no moment.</param>
    /// <param name="trailing">Lines the caller puts after the run's, a fight's bill. They are about no moment either.</param>
    /// <param name="verdict">How a fight came out, which stands before everything else.</param>
    public static ReplayLanes? Of(
        MissionState mission, StratumDefinition site, IReadOnlyDictionary<int, string> names, IReadOnlyList<string>? leading = null,
        IReadOnlyList<string>? trailing = null, ReportLine? verdict = null)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(names);
        if (!MissionPhases.IsHome(mission.Phase) || mission.Run is not { } run)
        {
            return null;
        }

        var work = mission.Work ?? SiteWork.Of(site, run);
        var workStart = TripClock.LengthOf(MissionPhase.Preparing, site, work) + TripClock.LengthOf(MissionPhase.Outbound, site, work);
        var workTicks = work.WorkTicks;
        var head = ReportLine.Plain(leading ?? Array.Empty<string>()).ToList();
        if (verdict is not null)
        {
            head.Insert(0, verdict);
        }

        var first = head.Count;

        var report = head
            .Concat(run.Report.Select(note => new ReportLine(RunNoteText.Of(note, names), workStart + note.At)))
            .Concat(ReportLine.Plain(trailing ?? Array.Empty<string>()))
            .ToList();

        IReadOnlyList<LaneMark> MarksOf(Func<RunNote, bool> isAbout)
        {
            var marks = new List<LaneMark>();
            for (var i = 0; i < run.Report.Count; i++)
            {
                if (run.Report[i] is { At: { } at } note && isAbout(note))
                {
                    marks.Add(new LaneMark(workStart + at, first + i, report[first + i].Text));
                }
            }

            return marks;
        }

        var bots = run.Bots
            .Zip(run.Bays, (legs, bay) => new BotLane(
                bay, names[bay], SpansOf(legs, WaitsOf(run, bay, workTicks), ReplayWords.Drone, workStart, workTicks),
                MarksOf(note => IsAbout(note, bay))))
            .ToList();
        var drones = run.Drones
            .Select((legs, drone) => new BotLane(
                0, ReplayWords.Drone(drone + 1), SpansOf(legs, Array.Empty<(long, long)>(), bot => names[run.Bays[bot - 1]], workStart, workTicks),
                MarksOf(note => note.Kind == RunNoteKind.DroneDown && note.Drone == drone + 1)))
            .ToList();
        return new ReplayLanes(TripClock.TripLength(site, work), workStart, workStart + workTicks, bots, drones, report);
    }

    /// <summary>
    /// What a pointer reads at <paramref name="tick"/> from the launch on lane <paramref name="lane"/> (any other number
    /// between two lanes): a transit's word outside the work, whatever the lane, since the transits are the craft's
    /// and cross them all; inside it the span the tick is in, by its kind and its whole length; and nothing between
    /// two lanes or off the trip. Said here because a view's reading of it has no test.
    /// </summary>
    public string Tip(int lane, long tick)
    {
        if (tick < 0 || tick > Length)
        {
            return "";
        }

        if (tick < WorkStart || tick >= WorkEnd)
        {
            return ReplayWords.Transit;
        }

        return SpanAt(lane, tick) is { } under ? ReplayWords.Span(under.Kind, under.End - under.Start, under.Whom) : "";
    }

    /// <summary>
    /// The span of lane <paramref name="lane"/> that <paramref name="tick"/> from the launch is in, or null outside the
    /// work and for a lane the trip has not. One reading for a pointer's tip and a replay's sentence, which would
    /// otherwise each say where a span ends and could name two spans at the tick between them.
    /// </summary>
    public LaneSpan? SpanAt(int lane, long tick)
    {
        if (lane < 0 || lane >= All.Count)
        {
            return null;
        }

        foreach (var span in All[lane].Spans)
        {
            if (span.Start <= tick && tick < span.End)
            {
                return span;
            }
        }

        return null;
    }

    /// <summary>
    /// What a mark at <paramref name="at"/> on lane <paramref name="lane"/> says: every line of the report that stands
    /// there, one under the other, since two lines about one tick share one pip.
    /// </summary>
    public string MarkTip(int lane, long at) =>
        string.Join("\n", All[lane].Marks.Where(mark => mark.At == at).Select(mark => mark.Text));

    /// <summary>A split stands on the lane of every bot that shared the rock; any other line on its own bot's.</summary>
    private static bool IsAbout(RunNote note, int bay) =>
        note.Kind == RunNoteKind.Split ? note.Shares?.Any(share => share.Bay == bay) == true : note.Bay == bay;

    /// <summary>
    /// The stretches of the work a bay's bot waited, in the work's own ticks and in order, each ending with the work at
    /// the latest. A bot that never matched has one, the whole work: the kernel takes its waits out of the report and
    /// says why it never left once, so the note is all there is to read it from.
    /// </summary>
    private static IReadOnlyList<(long Start, long End)> WaitsOf(FieldRun run, int bay, long workTicks) =>
        run.Report.Any(note => note.IsWaitThroughout && note.Bay == bay)
            ? new[] { (0L, workTicks) }
            : run.Report
                .Where(note => note.IsWait && note.Bay == bay && note.At is not null)
                .Select(note => (Start: note.At!.Value, End: Math.Min(note.At.Value + note.Ticks, workTicks)))
                .OrderBy(wait => wait.Start)
                .ToList();

    /// <param name="enemy">The name of one of the other crew, by the number an engaged leg has for it.</param>
    private static IReadOnlyList<LaneSpan> SpansOf(
        IReadOnlyList<BotLeg> legs, IReadOnlyList<(long Start, long End)> waits, Func<int, string> enemy, long workStart, long workTicks)
    {
        // Each piece keeps the wait it belongs to, or -1, so that two waits that touch stay two spans, and whom it is a fight with.
        var pieces = new List<(LaneKind Kind, long Start, long End, int Wait, string? Whom)>();

        void Add(LaneKind kind, long start, long end, int wait = -1, string? whom = null)
        {
            if (end <= start)
            {
                return;
            }

            if (pieces.Count > 0 && pieces[^1] is var last && last.Kind == kind && last.Wait == wait && last.Whom == whom && last.End == start)
            {
                pieces[^1] = (kind, last.Start, end, wait, whom);
            }
            else
            {
                pieces.Add((kind, start, end, wait, whom));
            }
        }

        foreach (var leg in legs)
        {
            var end = Math.Min(leg.End, workTicks);
            LaneKind? doing = leg.Kind switch
            {
                LegKind.Fly => LaneKind.Flying,
                LegKind.Cut => LaneKind.Cutting,
                LegKind.Unload => LaneKind.Unloading,
                LegKind.Engage => LaneKind.Fighting,
                LegKind.Load => LaneKind.Loading,
                LegKind.Down => LaneKind.Down,
                LegKind.Patrol => LaneKind.Patrolling,
                LegKind.Retreat => LaneKind.Retreating,
                _ => null,
            };
            if (doing is { } kind)
            {
                Add(kind, leg.Start, end, whom: kind is LaneKind.Fighting or LaneKind.Retreating && leg.Rock > 0 ? enemy(leg.Rock) : null);
                continue;
            }

            var standing = leg.CargoBefore > 0 ? LaneKind.Holding : LaneKind.Idle;
            var from = leg.Start;
            for (var wait = 0; wait < waits.Count; wait++)
            {
                var (start, stop) = (Math.Max(waits[wait].Start, from), Math.Min(waits[wait].End, end));
                if (stop > start)
                {
                    Add(standing, from, start);
                    Add(LaneKind.Waiting, start, stop, wait);
                    from = stop;
                }
            }

            Add(standing, from, end);
        }

        // Nobody left the craft, so the work has no tick and the run no legs. The bot still has a lane, of no length.
        return pieces.Count == 0
            ? new[] { new LaneSpan(waits.Count > 0 ? LaneKind.Waiting : LaneKind.Idle, workStart, workStart + workTicks) }
            : pieces.Select(piece => new LaneSpan(piece.Kind, workStart + piece.Start, workStart + piece.End, piece.Whom)).ToList();
    }
}
