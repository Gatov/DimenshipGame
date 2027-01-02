using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.Trips;
using Dimenship.Shell;
using Dimenship.ShellModel.Robotics;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// The mission scenes as timelines: the Rift's space miners flying the run the kernel worked out from their
/// programs, the corridor's covert trip, and the fights, which the demo never shows, since a campaign has it closed.
/// </summary>
/// <remarks>
/// The corridor's trip is authored whole and is the same every time (<c>2026-12-17-evidence-drone-design.md</c>): the mission
/// is uploaded and always succeeds, so there is no outcome for a drawing to contradict. It was once laid out from the walk of
/// a mission program under an authored patrol, which was a second small simulation nobody played. What happens here is
/// confined to the far side of the launch (D6); none of it is read by the kernel.
/// </remarks>
public static class SiteTimelines
{
    private const string Landing = SceneArtSerializer.Landing;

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

    private const int WorkSpan = 1000;

    private static readonly StratumId RiftSite = new("shallow_rift");
    private static readonly StratumId DayBehindSite = new("native_day_behind");

    /// <summary>
    /// The sites whose trip is a fight, and where each one's scene has the first dock, which its field is counted from as the Rift's is from
    /// <see cref="RiftDock"/>. One plan, in the middle of the drawing: the freighter's is three windows high, since its drones give ground and a bot goes after them.
    /// </summary>
    private static readonly IReadOnlyDictionary<StratumId, (int X, int Y)> FightDocks = new Dictionary<StratumId, (int X, int Y)>
    {
        [new("ship_wreck")] = (230, 150),
        [new("lost_freighter")] = (230, 450),
    };

    /// <summary>The sites that have a scene. A trip to any other has nothing to animate.</summary>
    public static IReadOnlyCollection<StratumId> Sites { get; } = new[] { RiftSite, DayBehindSite }.Concat(FightDocks.Keys).ToArray();

    /// <summary>
    /// The timeline of <paramref name="mission"/>, or null for a site with no scene. Whether its bot is hidden is read off what
    /// it carried as it left (<see cref="MissionState.Builds"/>), and never off the roster, where a refit since would change a past trip.
    /// </summary>
    public static MissionTimeline? For(MissionState mission, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(catalog);
        return For(
            mission.Site, mission.Run, mission.Builds.Any(build => BotReading.Of(catalog, build).HasCamouflage),
            mission.Builds.Select(build => BotArt.ToolOf(catalog, build)).ToArray());
    }

    /// <summary>
    /// The timeline of <paramref name="site"/>, or null for a site with no scene. The corridor's is
    /// <see cref="DayBehind"/> for a bot that <paramref name="hidden"/> says is camouflaged, and <see cref="DayBehindInTheOpen"/> for any other;
    /// no other site asks it.
    /// <paramref name="run"/> is the trip's run as the snapshot carries it on the mission (<c>MissionState.Run</c>), which
    /// is what the Rift's miners fly. A Rift trip with none is one whose field is unseen, and its timeline the craft's flight
    /// alone (<see cref="Unseen"/>), and so is a fight's: null there would have the feed say the site has no scene.
    /// <paramref name="tools"/> is each bot's tool in the run's order, which only a fight draws (<see cref="FightStage.WeaponOf"/>).
    /// </summary>
    public static MissionTimeline? For(StratumId site, FieldRun? run, bool hidden, IReadOnlyList<FittingId?>? tools = null)
    {
        if (site == RiftSite)
            return run is null ? Unseen : Rift(run);
        if (site == DayBehindSite)
            return hidden ? DayBehind : DayBehindInTheOpen;
        if (FightDocks.TryGetValue(site, out var dock))
            return run is null ? Unseen : Fight(run, dock, tools);
        return null;
    }

    /// <summary>
    /// A field before the craft arrives, and all a trip called back ever has (seeded rock field spec, Decision 9):
    /// the station and the craft, with no bot flying, no rock placed and nothing said of a swarm. How many bots are aboard is not said here either,
    /// since nobody is drawn; the lanes come with the run (<c>MissionScene.Reveal</c>).
    /// </summary>
    private static readonly MissionTimeline Unseen =
        new(Array.Empty<TimelineEvent>());

    /// <summary>A fight with a swarm, flown as <paramref name="run"/> has it (<see cref="FightStage"/>), on a scene whose first dock is <paramref name="dock"/>, with <paramref name="tools"/>.</summary>
    private static MissionTimeline Fight(FieldRun run, (int X, int Y) dock, IReadOnlyList<FittingId?>? tools) =>
        new(Array.Empty<TimelineEvent>(), WorkTicks: run.WorkTicks, Fight: new FightStage(run, dock, tools));

    /// <summary>
    /// The Shallow Rift: a crew of space miners flying <paramref name="run"/>, one lane per bot, on the trip's own field
    /// (seeded rock field spec, Decisions 4 and 10).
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
    /// A cut is one <c>Cut</c>, since the bot draws the dust in as it cuts. An unload is at the bot's own dock. A bot docked has no event: it is aboard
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

        var lanes = run.Bots.Select((_, bot) => Legs(run, bot, placed)).ToArray();
        return new MissionTimeline(
            lanes.FirstOrDefault() ?? new List<TimelineEvent>(), FurtherLanes: lanes.Length > 1 ? lanes[1..] : null, WorkTicks: run.WorkTicks, Placed: placed);
    }

    /// <summary>The place in <see cref="MissionTimeline.Placed"/> of a field's rock <paramref name="rock"/>, numbered from 1.</summary>
    public static string RockPlace(int rock) => $"rock_{rock}";

    /// <summary>A place of the kernel's in scene units, to the nearest whole one.</summary>
    internal static (int X, int Y) OnTheScene(FieldPoint at)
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

        // A leg names the rock it ends at and not the one it leaves, so where the bot stands is carried from leg to leg.
        var at = dock;
        foreach (var leg in run.Bots[bot])
        {
            var to = leg.Rock == 0 ? dock : Stand(leg.Rock, leg.To);
            var face = leg.Rock == 0 ? Landing : RockPlace(leg.Rock);
            TimelineEventKind? kind = leg.Kind switch
            {
                LegKind.Fly => TimelineEventKind.Fly,
                LegKind.Hover => TimelineEventKind.Hold,
                LegKind.Cut => TimelineEventKind.Cut,
                LegKind.Unload => TimelineEventKind.Unload,
                _ => null,
            };

            // Docked, it is aboard, which a lane says by having no event. Every leg but a flight ends where it began.
            if (kind is { } doing)
                lane.Add(new TimelineEvent(doing, at, to, (int)leg.Start, (int)leg.End, face, doing == TimelineEventKind.Fly ? turnTicks : 0));

            at = to;
        }

        return lane;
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
            Disguise: new Disguise(On: new Span(185, 220), Off: new Span(790, 825)),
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

    /// <summary>
    /// The same trip by a bot with no whole camouflage (camouflage spec, Decision 5): it clamps on and films as the machine it is. No launch
    /// leads here, since the site refuses that bot. It is here so that the picture is of what was fitted, and a site that once forgets
    /// to ask shows a machine on the ceiling and not a lamp nobody paid for.
    /// </summary>
    public static MissionTimeline DayBehindInTheOpen { get; } = DayBehind with { Covert = DayBehind.Covert! with { Disguise = null } };

    /// <summary>A time of night in seconds.</summary>
    private static int At(int hour, int minute) => ((hour * 60) + minute) * 60;
}
