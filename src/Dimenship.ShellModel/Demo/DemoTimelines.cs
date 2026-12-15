using Dimenship.Core.Content;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// The demo's mission scenes as timelines: the Rift's space miners flying their sorties, and the corridor's
/// bot laid out from the walk the debrief judges under one authored patrol.
/// </summary>
/// <remarks>
/// The corridor's bot is built from <see cref="CorridorWatch.Walk"/> and from nothing else, so
/// what is drawn is what the bot did and never contradicts the debrief: an alarm exists exactly
/// when the walk was spotted, a recording exactly when the walk recorded, and the bot ends every trip
/// at the landing. The trip reads as a homecoming with the recording only when the night was recorded: a
/// bot that recorded and stalled stands idle where it stopped and is recalled at the end of
/// the work, rather than walked home straight after the recording as a recorded one is. A walk whose
/// own move records to the landing keeps that move, because it is what the bot did, and
/// the debrief's trace says why that is still no recording. The patrol is the same list for every
/// program (publisher demo spec D2), which is what makes the second run replay the first with only
/// the program different. What happens here is authored and confined to the far side of the
/// launch (D6); none of it is read by the kernel.
/// </remarks>
public static class DemoTimelines
{
    /// <summary>The permille of the work span at which the patrol reaches the corner and leaves it.</summary>
    public const int PatrolArrives = 350, PatrolLeaves = 650;

    /// <summary>The permille of the work span at which the patrol is back at its post.</summary>
    public const int PatrolHome = 850;

    /// <summary>
    /// The permille of the work span at which the cleaner comes out of Varn's lab and leaves by the
    /// stairwell. Her walk spans the fixed program's recording (from 714, when the drone is 25 m off
    /// and the hold lets go, to 809) with 40 to spare either side, and she passes the corner at about
    /// 765, so the corner sees her pass while it records. Like the patrol, she is
    /// the same for every program (publisher demo D2: the second run is the same world), so on the
    /// spotted trip she comes out after the bot has fled, and the recording that names her is the
    /// fixed one.
    /// </summary>
    public const int CleanerEnters = 670, CleanerLeaves = 850;

    private const string CleanerIn = "cleaner_in", CleanerOut = "cleaner_out";

    private const string Landing = CorridorWatch.Landing;

    /// <summary>
    /// Where the first miner leaves the craft and comes back to unload, beside the landing; a further
    /// miner's dock is this with its lane's number after it (<c>dock_2</c>), beside it on the same
    /// starboard side, which the scene's sidecar places.
    /// </summary>
    private const string Dock = "dock";

    /// <summary>
    /// How many worked rocks the Rift's scene places, as <c>rock_1</c>..<c>rock_8</c> with a
    /// <c>stand_k</c> before each: one per sortie up to the most a site may have, so sortie <c>k</c>
    /// works rock <c>k</c> and no rock is worked twice in a trip, which is what lets a rock be
    /// collected away (rift mining animation spec, Decision 3).
    /// </summary>
    public const int RiftRocks = SiteWork.MaxSorties;

    /// <summary>
    /// A sortie's steps, as cumulative shares of its round in permille: fly out, cut, collect, fly
    /// home, unload. Every lane uses the same shares, so a crew is always on one step. The flights are the longest because a flip-and-burn is the thing to watch.
    /// </summary>
    private static readonly (TimelineEventKind Kind, int Until)[] SortieShares =
    {
        (TimelineEventKind.Fly, 300), (TimelineEventKind.Cut, 500), (TimelineEventKind.Collect, 700),
        (TimelineEventKind.Fly, 950), (TimelineEventKind.Unload, 1000),
    };
    private const string PatrolPost = "patrol_post", PatrolWatch = "patrol_watch";

    /// <summary>
    /// A walk's natural length per metre the step says it covered, in permille of the span. Eleven
    /// puts the preset's one walk from the landing into reach at the corner (36 m) at 396, where its
    /// two walks via the alcove ended at 400 before the Evidence Collector walked the bot in by
    /// itself, so the trip keeps its timing.
    /// </summary>
    private const int MovePerMetre = 11;

    private const int WaitedLength = 50, RecordingLength = 100, AlarmLength = 150, ReturnLength = 200;
    private const int WorkSpan = 1000;

    /// <summary>The least a compressed step is given, so it is still seen to happen.</summary>
    private const int MinimumLength = 20;

    /// <summary>The least a stalled bot stands idle before the craft recalls it, so the stall is seen.</summary>
    private const int StandLength = 50;

    private static readonly StratumId RiftSite = new("shallow_rift");
    private static readonly StratumId DayBehindSite = new("native_day_behind");

    /// <summary>The sites that have a scene. A trip to any other has nothing to animate.</summary>
    public static IReadOnlyCollection<StratumId> Sites { get; } = new[] { RiftSite, DayBehindSite };

    /// <summary>
    /// The timeline of <paramref name="site"/>, or null for a site with no scene. The corridor with
    /// no program is the preset's trip, so a scene shown before any launch has something to show.
    /// </summary>
    /// <paramref name="work"/> is the trip's work as the snapshot carries it on the mission, which
    /// is how many sorties the Rift's miner flies.
    public static MissionTimeline? For(StratumId site, MissionProgram? program, SiteWork work)
    {
        if (site == RiftSite)
            return Rift(work);
        if (site == DayBehindSite)
            return DayBehind(CorridorWatch.Walk(program ?? CorridorWatch.Preset));
        return null;
    }

    /// <summary>
    /// The Shallow Rift: a crew of space miners flies the kernel's sorties in rounds, one lane per
    /// bot, sortie <c>k</c> (from zero) to <c>rock_{k + 1}</c>, nearest the dock first, and every
    /// lane ends its last round at its own dock. There is no patrol.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Round <c>r</c> occupies <c>[RoundStart(r), RoundStart(r + 1))</c>, the kernel's own boundaries
    /// (<see cref="SiteWork.RoundStart"/>), and not <c>r × 1000 / n</c>: the pad's card and the
    /// panel's header read the round under way through <see cref="SiteWork.RoundAt"/>, and a round
    /// laid out by a second rounding would have the header count the next sorties while the miners
    /// still unload the last. In it, lane <c>b</c> flies sortie <c>k = r × Bots + b</c> while
    /// <c>k</c> is below the sortie count, so the round's sorties go to neighbouring rocks at once
    /// and the next round takes the rocks after them; a lane with no sortie left (the last round of
    /// three sorties for two bots) has no events there, and its bot is aboard
    /// (<see cref="MissionTimeline.LaneAt"/>).
    /// </para>
    /// <para>
    /// Every lane's sortie is the same five steps at the same cumulative shares of the round, each
    /// ending at its share rounded down and the last at the round's end exactly, so each lane tiles
    /// its rounds with no gap and no overlap and every lane is on the same step at any permille,
    /// which is what lets <see cref="PacedSortie"/> pace the round once for the whole crew. Lane 0
    /// leaves from and unloads at <c>dock</c>, the craft's open starboard cradle, and lane <c>b</c>
    /// past it at <c>dock_{b + 1}</c>, so two miners never stand on one place. With one bot a round
    /// is a sortie and there is one lane, which is the timeline every trip had before crews, event
    /// for event.
    /// </para>
    /// </remarks>
    public static MissionTimeline Rift(SiteWork work)
    {
        var lanes = new List<TimelineEvent>[Math.Max(1, Math.Min(work.Bots, work.Sorties))];
        for (var b = 0; b < lanes.Length; b++)
            lanes[b] = new List<TimelineEvent>(SortieShares.Length * work.Rounds);

        for (var r = 0; r < work.Rounds; r++)
        {
            var start = work.RoundStart(r);
            var length = work.RoundStart(r + 1) - start;
            for (var b = 0; b < lanes.Length; b++)
            {
                var k = (r * work.Bots) + b;
                if (k >= work.Sorties)
                    break;

                Sortie(lanes[b], b == 0 ? Dock : $"{Dock}_{b + 1}", k, start, length);
            }
        }

        var further = lanes.Length > 1 ? lanes.Skip(1).ToArray() : null;
        return new MissionTimeline(lanes[0], Array.Empty<TimelineEvent>(), BotGlyph: "miner", FurtherLanes: further);
    }

    /// <summary>
    /// Appends sortie <paramref name="k"/>'s five steps, flown from and back to
    /// <paramref name="dock"/> in the round that begins at <paramref name="start"/> and lasts
    /// <paramref name="length"/> permille.
    /// </summary>
    private static void Sortie(List<TimelineEvent> lane, string dock, int k, int start, int length)
    {
        var rock = $"rock_{k + 1}";
        var stand = $"stand_{k + 1}";
        var at = start;
        foreach (var (kind, until) in SortieShares)
        {
            var end = start + (length * until / 1000);
            var (from, to, face) = kind switch
            {
                TimelineEventKind.Fly when at == start => (dock, stand, rock),
                TimelineEventKind.Fly => (stand, dock, Landing),
                TimelineEventKind.Unload => (dock, dock, Landing),
                _ => (stand, stand, rock),
            };
            lane.Add(new TimelineEvent(kind, from, to, at, end, face));
            at = end;
        }
    }

    /// <summary>
    /// The corridor a day behind for <paramref name="walk"/>. The patrol and the cleaner do not read the walk.
    /// </summary>
    public static MissionTimeline DayBehind(MissionWalk walk) => new(BotEvents(walk), Patrol(), Cleaner: CleanersWalk, Cover: CorridorCover);

    /// <summary>The corridor's places a still bot hides at, the resolver's own COVER places.</summary>
    private static readonly IReadOnlyCollection<string> CorridorCover =
        CorridorWatch.Places.Where(p => p.Class == ContactClass.Cover).Select(p => p.Id).ToArray();

    private static readonly IReadOnlyList<TimelineEvent> CleanersWalk = new[]
    {
        new TimelineEvent(TimelineEventKind.Move, CleanerIn, CleanerOut, CleanerEnters, CleanerLeaves),
    };

    private static IReadOnlyList<TimelineEvent> Patrol() => new[]
    {
        new TimelineEvent(TimelineEventKind.Move, PatrolPost, PatrolWatch, 150, PatrolArrives),
        new TimelineEvent(TimelineEventKind.Hold, PatrolWatch, PatrolWatch, PatrolArrives, PatrolLeaves),
        new TimelineEvent(TimelineEventKind.Move, PatrolWatch, PatrolPost, PatrolLeaves, PatrolHome),
    };

    /// <summary>
    /// Lays the walk's steps out in order, each beginning where the last ended, around the one step
    /// that meets the patrol: the <see cref="TimelineEventKind.Alarm"/> when the walk was spotted,
    /// else its first <see cref="TimelineEventKind.Wait"/> (a hold). A walk can hold and still be
    /// spotted, by a hold that let go while the drone could still see it, and then the alarm is the
    /// anchor, because it has to sound while the patrol is at its watch, and the hold is drawn before it.
    /// <list type="bullet">
    /// <item>A hold ends where it let go on the patrol's way home (<see cref="Released"/>), so a
    /// recording after it is taken with the drone as far off as the program waited for, and never
    /// before the patrol leaves (<see cref="PatrolLeaves"/>). The steps before it fit before
    /// <c>PatrolLeaves - WaitedLength</c>, so the wait is never shorter than a beat.</item>
    /// <item>An alarm sounds no earlier than the patrol arrives (<see cref="PatrolArrives"/>) and ends
    /// by the time it leaves. A bot at the corner early stands there, with no event, until the patrol
    /// is at its watch; the steps before it fit before <c>PatrolLeaves - AlarmLength</c>.</item>
    /// <item>The steps after the anchor, and a walk with no anchor at all, fit what is left of the
    /// span.</item>
    /// </list>
    /// Steps that do not fit are compressed, never cut, and each keeps at least
    /// <see cref="MinimumLength"/>. The whole layout was once scaled to the span instead, which
    /// dragged the wait, the recording and the alarm off the patrol, which is not scaled: a long
    /// recorded trip recorded in front of the patrol, and a short spotted one alarmed before it
    /// had arrived. Only the steps before and after the anchor move, so it stays where the debrief
    /// says it was.
    /// <para>
    /// A bot that is not at the landing when its program ends is recalled, because the kernel
    /// brings it home either way and the craft must not leave without it. The recall is the last
    /// <see cref="ReturnLength"/> of the span, and the walk is laid out to end at least
    /// <see cref="StandLength"/> before it, so the bot stands idle where it stopped and the stall is
    /// seen. Laid straight after the walk, a bot that stalled holding the recording walked it home
    /// exactly as a recorded one does, and the animation told the debrief's "Nothing recorded" the other
    /// way. A walk whose own move reaches the landing is not recalled and keeps that move: moving to
    /// the landing is not returning to the craft, and the debrief's trace says so.
    /// </para>
    /// <para>
    /// A span that cannot give every step a permille (several hundred steps, which no canvas
    /// program reaches) gives the surplus steps no length; they are never drawn, and the layout
    /// still ends at the landing.
    /// </para>
    /// </summary>
    private static IReadOnlyList<TimelineEvent> BotEvents(MissionWalk walk)
    {
        var steps = Steps(walk, out var stoppedAt);
        var recalled = stoppedAt != Landing;
        var end = recalled ? WorkSpan - ReturnLength - StandLength : WorkSpan;

        var events = new List<TimelineEvent>();
        var anchor = steps.FindIndex(s => s.Kind == TimelineEventKind.Alarm);
        if (anchor < 0) anchor = steps.FindIndex(s => s.Kind == TimelineEventKind.Wait);

        if (anchor < 0)
        {
            Fit(events, steps, 0, end);
        }
        else
        {
            var meets = steps[anchor];
            var waits = meets.Kind == TimelineEventKind.Wait;
            var before = Fit(events, steps.GetRange(0, anchor), 0, PatrolLeaves - (waits ? WaitedLength : AlarmLength));
            var start = waits ? before : Math.Max(before, PatrolArrives);
            var stop = waits ? Math.Max(start + WaitedLength, Released(meets.DroneReleasedAt)) : start + AlarmLength;

            events.Add(new TimelineEvent(meets.Kind, meets.From, meets.To, start, stop));
            Fit(events, steps.GetRange(anchor + 1, steps.Count - anchor - 1), stop, end);
        }

        if (recalled)
            events.Add(new TimelineEvent(TimelineEventKind.Return, stoppedAt, Landing, WorkSpan - ReturnLength, WorkSpan));

        return events;
    }

    /// <summary>
    /// The walk's steps as events not yet placed in time, each with its natural length, and where
    /// the bot stood when the walk ended.
    /// </summary>
    private static List<Unplaced> Steps(MissionWalk walk, out string stoppedAt)
    {
        var steps = new List<Unplaced>();
        var at = Landing;
        var metres = 0;

        void Add(TimelineEventKind kind, string to, int length)
        {
            steps.Add(new Unplaced(kind, at, to, length));
            at = to;
        }

        foreach (var step in walk.Steps)
        {
            switch (step.Kind)
            {
                case WalkStepKind.MoveTo:
                    Add(TimelineEventKind.Move, step.Waypoint, Math.Max(MinimumLength, Math.Abs(step.Metres - metres) * MovePerMetre));
                    metres = step.Metres;
                    break;
                case WalkStepKind.HoldPosition:
                    // The first hold is stretched to its release on the patrol's way home when it is
                    // the anchor; any other is a short beat.
                    steps.Add(new Unplaced(TimelineEventKind.Wait, at, at, WaitedLength, step.DroneReleasedAt));
                    break;
                case WalkStepKind.Record:
                    Add(TimelineEventKind.Record, at, RecordingLength);
                    break;
                case WalkStepKind.Spotted:
                    Add(TimelineEventKind.Alarm, at, AlarmLength);
                    Add(TimelineEventKind.Return, Landing, ReturnLength);
                    break;
                case WalkStepKind.ReturnToCraft:
                    Add(TimelineEventKind.Return, Landing, ReturnLength);
                    break;
            }
        }

        stoppedAt = at;
        return steps;
    }

    /// <summary>
    /// Places <paramref name="steps"/> end to end from <paramref name="from"/>, at their natural
    /// lengths when they fit before <paramref name="to"/> and compressed to end on it when they do
    /// not, and answers where the last one ends. Compression gives each step
    /// <see cref="MinimumLength"/> (or an equal share of the span, if that is less) and shares the
    /// rest in proportion to what each step had above it, with the boundaries worked out
    /// cumulatively, so the lengths sum to the span exactly and never go backwards.
    /// </summary>
    private static int Fit(List<TimelineEvent> events, IReadOnlyList<Unplaced> steps, int from, int to)
    {
        var natural = steps.Sum(s => s.Length);
        var t = from;

        if (from + natural <= to)
        {
            foreach (var s in steps)
            {
                events.Add(new TimelineEvent(s.Kind, s.From, s.To, t, t + s.Length));
                t += s.Length;
            }

            return t;
        }

        var span = to - from;
        var floor = Math.Min(MinimumLength, span / steps.Count);
        var spare = span - (floor * steps.Count);
        var above = natural - (floor * steps.Count);
        var shared = 0;

        for (var i = 0; i < steps.Count; i++)
        {
            var s = steps[i];
            shared += s.Length - floor;
            var stop = from + (floor * (i + 1)) + (shared * spare / above);
            events.Add(new TimelineEvent(s.Kind, s.From, s.To, t, stop));
            t = stop;
        }

        return t;
    }

    /// <summary>
    /// The permille at which a hold let go with the drone <paramref name="drone"/> metres from the
    /// craft: on the patrol's way home from its watch (<see cref="PatrolLeaves"/>) to its post
    /// (<see cref="PatrolHome"/>), where the drone is that far along, because the patrol is drawn at an
    /// even pace and the resolver's sweep reads it a metre at a time. A hold with no release on the
    /// sweep ends as the patrol leaves, as every hold did before the release was recorded.
    /// </summary>
    private static int Released(int? drone)
    {
        if (drone is not { } metres)
            return PatrolLeaves;

        var along = Math.Clamp(metres - CorridorWatch.DroneWatch, 0, CorridorWatch.DroneDock - CorridorWatch.DroneWatch);
        return PatrolLeaves + (along * (PatrolHome - PatrolLeaves) / (CorridorWatch.DroneDock - CorridorWatch.DroneWatch));
    }

    /// <summary>A step of the walk as an event with its natural length and no place in time yet, and a hold's release.</summary>
    private sealed record Unplaced(TimelineEventKind Kind, string From, string To, int Length, int? DroneReleasedAt = null);
}
