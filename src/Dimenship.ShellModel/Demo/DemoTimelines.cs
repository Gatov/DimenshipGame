using Dimenship.Core.Content;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// The demo's mission scenes as timelines: the Rift's space miners flying the run the kernel worked out from their
/// programs, and the corridor's bot laid out from the walk of its mission under one authored patrol.
/// </summary>
/// <remarks>
/// The corridor's bot is built from <see cref="CorridorWatch.Walk"/> and from nothing else, so
/// what is drawn is what the bot did and never contradicts the outcome: an alarm exists exactly
/// when the walk was spotted, a recording exactly when the walk recorded, and the bot ends every trip
/// at the landing. The trip reads as a homecoming with the recording only when the night was recorded: a
/// bot that recorded and stalled stands idle where it stopped and is recalled at the end of
/// the work, rather than walked home straight after the recording as a recorded one is. A walk whose
/// own move records to the landing keeps that move, because it is what the bot did, and
/// the outcome's trace says why that is still no recording. The patrol is the same list for every
/// program, so a test of two programs compares what the bots did and nothing else. What happens here is authored and confined to the far side of the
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
    /// stairwell. Her walk spans the uploaded mission's recording (from 714, when the drone is 25 m off
    /// and the hold lets go, to 809) with 40 to spare either side, and she passes the corner at about
    /// 765, so the corner sees her pass while it records. Like the patrol, she is
    /// the same for every program and never waits on a bot.
    /// </summary>
    public const int CleanerEnters = 670, CleanerLeaves = 850;

    private const string CleanerIn = "cleaner_in", CleanerOut = "cleaner_out";

    private const string Landing = CorridorWatch.Landing;

    /// <summary>
    /// Where the first miner leaves the craft and comes back to unload, beside the landing; a further
    /// miner's dock is this with its bay's number after it (<c>dock_2</c>), beside it on the same
    /// starboard side.
    /// </summary>
    private const string Dock = "dock";

    /// <summary>
    /// Where the Rift's scene has the first dock, which the kernel counts a field from. A field is laid from here and not
    /// from the sidecar, which this has no hand on; the sidecar's docks are for the launch screen's still, and a test
    /// holds them to these.
    /// </summary>
    private static readonly (int X, int Y) RiftDock = (230, 150);

    /// <summary>Three scene units to two metres (seeded rock field spec, Decision 10): one scale for the whole field.</summary>
    private const long UnitsPerSpan = 3, MillimetresPerSpan = 2_000;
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
    /// The timeline of <paramref name="site"/>, or null for a site with no scene. The corridor's is the
    /// uploaded mission's (<see cref="CorridorWatch.Uploaded"/>), the only one a trip there flies.
    /// <paramref name="run"/> is the trip's run as the snapshot carries it on the mission (<c>MissionState.Run</c>), which
    /// is what the Rift's miners fly. A Rift trip with none is one whose field is unseen, and its timeline the craft's flight
    /// alone (<see cref="RiftUnseen"/>): null there would have the feed say the site has no scene.
    /// </summary>
    public static MissionTimeline? For(StratumId site, FieldRun? run)
    {
        if (site == RiftSite)
            return run is null ? RiftUnseen : Rift(run);
        if (site == DayBehindSite)
            return DayBehind(CorridorWatch.Walk(CorridorWatch.Uploaded));
        return null;
    }

    /// <summary>
    /// The Shallow Rift before the craft arrives, and all a trip called back ever has (seeded rock field spec, Decision 9):
    /// the station and the craft, with no miner flying and no rock placed. How many bots are aboard is not said here either,
    /// since nobody is drawn; the lanes come with the run (<c>MissionScene.Reveal</c>).
    /// </summary>
    private static readonly MissionTimeline RiftUnseen =
        new(Array.Empty<TimelineEvent>(), Array.Empty<TimelineEvent>(), BotGlyph: "miner");

    /// <summary>
    /// The Shallow Rift: a crew of space miners flying <paramref name="run"/>, one lane per bot, on the trip's own field
    /// (seeded rock field spec, Decisions 4 and 10). There is no patrol.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The events are in the run's own ticks (<see cref="MissionTimeline.WorkTicks"/>) and the places are the kernel's, one
    /// scale for the whole field, so a miner is drawn where the kernel has it and two that meet at a rock are drawn
    /// meeting. As shares of the work, which they were, a leg began up to a permille early, a quarter of a tick on a long
    /// trip, in which a bot at full speed covers its own width.
    /// </para>
    /// <para>
    /// <see cref="MissionTimeline.Placed"/> names every rock of the field, <c>rock_k</c>, whether or not a bot goes there,
    /// because the stage draws them all; the docks of the crew's bays; and every place a leg ends at, <c>stand_k_i</c>
    /// being the <c>i</c>th place taken at rock <c>k</c>. A rock has no one place to work it from: a bot comes to the side
    /// it is on, and two at a rock stand a bot's width apart.
    /// </para>
    /// <para>
    /// A flight out faces the rock it is going to, a flight home the landing. A hover is a <c>Hold</c>, facing the rock.
    /// A cut is a <c>Cut</c> for its first half and a <c>Collect</c> for its second, the two steps the miner's glyph acts;
    /// a cut of one tick is all <c>Cut</c>. An unload is at the bot's own dock. A bot docked has no event: it is aboard
    /// (<see cref="MissionTimeline.LaneAt"/>), which is where a bot with nothing to do is.
    /// </para>
    /// <para>
    /// The run is the trip; any second layout of it is a trip the craft did not fly.
    /// </para>
    /// </remarks>
    public static MissionTimeline Rift(FieldRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        var placed = new Dictionary<string, (int X, int Y)>();
        for (var k = 1; k <= run.Rocks.Count; k++)
            placed[RockPlace(k)] = OnTheScene(run.Rocks[k - 1].At);

        var lanes = Enumerable.Range(0, Math.Max(1, run.Bots.Count))
            .Select(b => b < run.Bots.Count ? Legs(run, b, placed) : new List<TimelineEvent>())
            .ToArray();
        var further = lanes.Length > 1 ? lanes.Skip(1).ToArray() : null;
        return new MissionTimeline(
            lanes[0], Array.Empty<TimelineEvent>(), BotGlyph: "miner", FurtherLanes: further, WorkTicks: run.WorkTicks, Placed: placed);
    }

    /// <summary>The place in <see cref="MissionTimeline.Placed"/> of a field's rock <paramref name="rock"/>, numbered from 1.</summary>
    public static string RockPlace(int rock) => $"rock_{rock}";

    /// <summary>A place of the kernel's in scene units, to the nearest whole one.</summary>
    private static (int X, int Y) OnTheScene(FieldPoint at)
    {
        // Halves up, port and starboard alike: a division that rounds toward zero would set the two sides of the field
        // half a unit nearer each other than the kernel has them.
        static int Units(long millimetres)
        {
            var twice = (2 * millimetres * UnitsPerSpan) + MillimetresPerSpan;
            var (units, left) = Math.DivRem(twice, 2 * MillimetresPerSpan);
            return (int)(left < 0 ? units - 1 : units);
        }

        return (RiftDock.X + Units(at.X), RiftDock.Y + Units(at.Y));
    }

    /// <summary>One bot's lane, laid from its legs; the places its legs end at are put in <paramref name="placed"/>.</summary>
    private static List<TimelineEvent> Legs(FieldRun run, int bot, Dictionary<string, (int X, int Y)> placed)
    {
        var lane = new List<TimelineEvent>();
        var turnTicks = run.TurnTicks(bot);
        var bay = run.Bays[bot];
        var dock = bay == 1 ? Dock : $"{Dock}_{bay}";
        placed[dock] = OnTheScene(run.Place(bot, 0));

        string Stand(int rock, FieldPoint at)
        {
            var where = OnTheScene(at);
            for (var i = 1; ; i++)
            {
                var name = $"stand_{rock}_{i}";
                if (placed.TryAdd(name, where) || placed[name] == where)
                    return name;
            }
        }

        void Add(TimelineEventKind kind, string from, string to, long start, long end, string face)
        {
            if (end > start)
                lane.Add(new TimelineEvent(kind, from, to, (int)start, (int)end, face, kind == TimelineEventKind.Fly ? turnTicks : 0));
        }

        // A leg names the rock it ends at and not the one it leaves, so where the bot stands is carried from leg to leg.
        var at = dock;
        foreach (var leg in run.Bots[bot])
        {
            var to = leg.Rock == 0 ? dock : Stand(leg.Rock, leg.To);
            var face = leg.Rock == 0 ? Landing : RockPlace(leg.Rock);
            switch (leg.Kind)
            {
                case LegKind.Fly:
                    Add(TimelineEventKind.Fly, at, to, leg.Start, leg.End, face);
                    break;
                case LegKind.Hover:
                    Add(TimelineEventKind.Hold, to, to, leg.Start, leg.End, face);
                    break;
                case LegKind.Cut:
                    var middle = (leg.Start + leg.End + 1) / 2;
                    Add(TimelineEventKind.Cut, to, to, leg.Start, middle, face);
                    Add(TimelineEventKind.Collect, to, to, middle, leg.End, face);
                    break;
                case LegKind.Unload:
                    Add(TimelineEventKind.Unload, to, to, leg.Start, leg.End, face);
                    break;
            }

            at = to;
        }

        return lane;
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
    /// had arrived. Only the steps before and after the anchor move, so it stays where the outcome
    /// says it was.
    /// <para>
    /// A bot that is not at the landing when its program ends is recalled, because the kernel
    /// brings it home either way and the craft must not leave without it. The recall is the last
    /// <see cref="ReturnLength"/> of the span, and the walk is laid out to end at least
    /// <see cref="StandLength"/> before it, so the bot stands idle where it stopped and the stall is
    /// seen. Laid straight after the walk, a bot that stalled holding the recording walked it home
    /// exactly as a recorded one does, and the animation told the outcome's "Nothing recorded" the other
    /// way. A walk whose own move reaches the landing is not recalled and keeps that move: moving to
    /// the landing is not returning to the craft, and the outcome's trace says so.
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
