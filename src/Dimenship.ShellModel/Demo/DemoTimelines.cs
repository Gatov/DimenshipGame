using Dimenship.Core.Content;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// The demo's mission scenes as timelines: the Rift's space miners flying the run the kernel worked out from their
/// programs, and the corridor's covert trip.
/// </summary>
/// <remarks>
/// The corridor's trip is authored whole and is the same every time (<c>2026-12-17-evidence-drone-design.md</c>): the mission
/// is uploaded and always succeeds, so there is no outcome for a drawing to contradict. It was once laid out from the walk of
/// a mission program under an authored patrol, which was a second small simulation nobody played. What happens here is
/// confined to the far side of the launch (D6); none of it is read by the kernel.
/// </remarks>
public static class DemoTimelines
{
    private const string Landing = SceneArtSerializer.Landing;

    /// <summary>
    /// Where the first miner leaves the craft and comes back to unload, beside the landing; a further
    /// miner's dock is this with its lane's number after it (<c>dock_2</c>), beside it on the same
    /// starboard side, which the scene's sidecar places.
    /// </summary>
    private const string Dock = "dock";

    /// <summary>
    /// How many rocks the Rift's scene places, as <c>rock_1</c>..<c>rock_8</c> with a <c>stand_k</c> before each: one per
    /// rock of the most a field may have, so the field's rock <c>k</c> is drawn as <c>rock_k</c> and a rock cut is
    /// collected away (rift mining animation spec, Decision 3; mining bot programs spec, Decision 9).
    /// </summary>
    public const int RiftRocks = SiteWork.MaxRocks;

    private const int WorkSpan = 1000;

    private static readonly StratumId RiftSite = new("shallow_rift");
    private static readonly StratumId DayBehindSite = new("native_day_behind");

    /// <summary>The sites that have a scene. A trip to any other has nothing to animate.</summary>
    public static IReadOnlyCollection<StratumId> Sites { get; } = new[] { RiftSite, DayBehindSite };

    /// <summary>
    /// The timeline of <paramref name="site"/>, or null for a site with no scene. The corridor's is
    /// <see cref="DayBehind"/>, the only one a trip there flies.
    /// </summary>
    /// <paramref name="run"/> is the trip's run as the snapshot carries it on the mission (<c>MissionState.Run</c>), which
    /// is what the Rift's miners fly; a Rift trip with none has nothing to draw.
    public static MissionTimeline? For(StratumId site, SiteRun? run)
    {
        if (site == RiftSite)
            return run is null ? null : Rift(run);
        if (site == DayBehindSite)
            return DayBehind;
        return null;
    }

    /// <summary>
    /// The Shallow Rift: a crew of space miners flying <paramref name="run"/>, one lane per bot, every leg the kernel worked
    /// out laid at its own ticks (mining bot programs spec, Decision 9).
    /// </summary>
    /// <remarks>
    /// <para>
    /// A leg from tick <c>s</c> to <c>e</c> spans <c>s × 1000 / WorkTicks</c> to <c>e × 1000 / WorkTicks</c> of the work,
    /// floored, so the work's last tick ends at 1000 exactly and two lanes' legs that start on one tick start on one
    /// permille: two bots that meet at a rock are drawn meeting. A leg the floor leaves no length is not drawn, so no event
    /// is empty. Place 0 is the craft: a lane leaves from and unloads at its bot's bay (<see cref="SiteRun.Bays"/>),
    /// bay 1 at <c>dock</c>, the craft's open starboard cradle, and bay <c>n</c> at <c>dock_n</c>, so two miners never
    /// stand on one place and a bot sent from bay 2 alone leaves from the second dock; place <c>k</c> is <c>stand_k</c>,
    /// before <c>rock_k</c>.
    /// </para>
    /// <para>
    /// A flight out faces the rock it is going to, a flight home the landing. A wait is a <c>Hold</c> at the stand,
    /// facing the rock, so a bot waiting its turn is seen waiting. A cut is a <c>Cut</c> for its first half and a
    /// <c>Collect</c> for its second, the two steps the miner's glyph acts. An unload is at the lane's dock. A bot docked
    /// has no event: it is aboard (<see cref="MissionTimeline.LaneAt"/>), which is where a bot with nothing to do is.
    /// </para>
    /// <para>
    /// Rejected: the even shares of a round this replaced, which drew every bot on the same step whatever its program
    /// did, so two bots crowding one rock looked like two bots spreading out. The run is the trip; any second layout of
    /// it is a trip the craft did not fly.
    /// </para>
    /// </remarks>
    public static MissionTimeline Rift(SiteRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        var lanes = new List<TimelineEvent>[Math.Max(1, run.Bots.Count)];
        for (var b = 0; b < lanes.Length; b++)
        {
            lanes[b] = new List<TimelineEvent>();
            if (b < run.Bots.Count && run.WorkTicks > 0)
            {
                var bay = b < run.Bays.Count ? run.Bays[b] : b + 1;
                Legs(lanes[b], bay == 1 ? Dock : $"{Dock}_{bay}", run.Bots[b], run.WorkTicks);
            }
        }

        var further = lanes.Length > 1 ? lanes.Skip(1).ToArray() : null;
        // The work's length rides along so a flight knows its own in milli-ticks and turns in its own time (FlightProfile.Windows).
        return new MissionTimeline(lanes[0], FurtherLanes: further, WorkTicks: run.WorkTicks);
    }

    /// <summary>Appends one bot's <paramref name="legs"/> to <paramref name="lane"/>, flown from <paramref name="dock"/>.</summary>
    private static void Legs(List<TimelineEvent> lane, string dock, IReadOnlyList<BotLeg> legs, long workTicks)
    {
        int At(long tick) => (int)(tick * WorkSpan / workTicks);
        string Stand(int place) => place == 0 ? dock : $"stand_{place}";
        string Rock(int place) => $"rock_{place}";

        void Add(TimelineEventKind kind, string from, string to, int start, int end, string face)
        {
            if (end > start)
            {
                lane.Add(new TimelineEvent(kind, from, to, start, end, face));
            }
        }

        foreach (var leg in legs)
        {
            var (start, end) = (At(leg.Start), At(leg.End));
            switch (leg.Kind)
            {
                case LegKind.Fly when leg.To == 0:
                    Add(TimelineEventKind.Fly, Stand(leg.From), dock, start, end, Landing);
                    break;
                case LegKind.Fly:
                    Add(TimelineEventKind.Fly, Stand(leg.From), Stand(leg.To), start, end, Rock(leg.To));
                    break;
                case LegKind.Wait when leg.To != 0:
                    Add(TimelineEventKind.Hold, Stand(leg.To), Stand(leg.To), start, end, Rock(leg.To));
                    break;
                case LegKind.Cut:
                    // The cut's middle, (Start + End) / 2 ticks, floored once as a permille and never as a tick, so a cut of
                    // an odd length still halves where the wear turns from split to shards (RockWear).
                    var middle = (int)((leg.Start + leg.End) * WorkSpan / (2 * workTicks));
                    Add(TimelineEventKind.Cut, Stand(leg.To), Stand(leg.To), start, middle, Rock(leg.To));
                    Add(TimelineEventKind.Collect, Stand(leg.To), Stand(leg.To), middle, end, Rock(leg.To));
                    break;
                case LegKind.Unload:
                    Add(TimelineEventKind.Unload, dock, dock, start, end, Landing);
                    break;
            }
        }
    }

    /// <summary>
    /// The corridor a day behind: the bot flies out of the ripple, clamps to the ceiling between two lights, passes for a
    /// third, films the cleaner's walk and flies home.
    /// </summary>
    /// <remarks>
    /// Times are permille of the work, tuned for its 40 seconds at the demo's ×5, so a permille is 40 ms. Their order is the
    /// design and their values are to be tuned by eye: the disguise is whole before she comes out at 290 and until
    /// after she has left at 750, and the timecode runs at one second a second from 285 to 754, which holds all she does. She
    /// walks past the office door without a pause, because a stop beside it read as trying it.
    /// </remarks>
    public static MissionTimeline DayBehind { get; } = new(
        new[]
        {
            new TimelineEvent(TimelineEventKind.Hover, "behind", "hover", 0, 65),
            new TimelineEvent(TimelineEventKind.Look, "hover", "hover", 65, 80),
            new TimelineEvent(TimelineEventKind.Hover, "hover", "under", 80, 145),
            new TimelineEvent(TimelineEventKind.Rise, "under", "perch", 145, 170),
            new TimelineEvent(TimelineEventKind.Grip, "perch", "perch", 170, 185),
            new TimelineEvent(TimelineEventKind.Cling, "perch", "perch", 185, 825),
            new TimelineEvent(TimelineEventKind.Drop, "perch", "under", 825, 850),
            new TimelineEvent(TimelineEventKind.Hover, "under", "behind", 850, WorkSpan),
        },
        Covert: new CovertTrip(
            DisguiseOn: new Span(185, 220),
            DisguiseOff: new Span(790, 825),
            Recording: new Span(220, 790),
            Ripples: new[] { new Span(0, 50), new Span(920, WorkSpan) },
            Timecode: new[] { new TimecodeKey(220, At(1, 59)), new TimecodeKey(285, At(2, 14)), new TimecodeKey(754, At(2, 14) + 19), new TimecodeKey(790, At(2, 29)) },
            Gazes: new[]
            {
                new Gaze(GazeAt.East, 0), new Gaze(GazeAt.Below, 65), new Gaze(GazeAt.West, 72), new Gaze(GazeAt.East, 80),
                new Gaze(GazeAt.Door, 220), new Gaze(GazeAt.Cleaner, 290), new Gaze(GazeAt.West, 790),
            },
            Walk: new[]
            {
                new TimelineEvent(TimelineEventKind.Move, "cleaner_in", "cleaner_cart", 290, 535),
                new TimelineEvent(TimelineEventKind.Move, "cleaner_cart", "cleaner_handle", 535, 557),
                new TimelineEvent(TimelineEventKind.Hold, "cleaner_handle", "cleaner_handle", 557, 590),
                new TimelineEvent(TimelineEventKind.Move, "cleaner_handle", "cleaner_wedge", 590, 600),
                new TimelineEvent(TimelineEventKind.Hold, "cleaner_wedge", "cleaner_wedge", 600, 654),
                new TimelineEvent(TimelineEventKind.Move, "cleaner_wedge", "cleaner_cart", 654, 682),
                new TimelineEvent(TimelineEventKind.Hold, "cleaner_cart", "cleaner_cart", 682, 700),
                new TimelineEvent(TimelineEventKind.Move, "cleaner_cart", "cleaner_out", 700, 750),
            },
            LabOpens: new Span(273, 288),
            LabShuts: new Span(330, 345),
            Errand: new DoorErrand(
                Hinge: 442, LetsGo: 535, Lifts: 547, Lifted: 559, Opens: 566, Opened: 588, Plants: 598, Planted: 624, TakesHold: 700)));

    /// <summary>A time of night in seconds.</summary>
    private static int At(int hour, int minute) => ((hour * 60) + minute) * 60;
}
