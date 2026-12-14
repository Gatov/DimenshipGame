using Dimenship.Core.Content;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The miner's heading on the shipped Rift, worked out by the call the mission scene makes
/// (<see cref="StageMarks.FacingAngle"/> over <see cref="Leg.Viewpoint"/>). The final review found the panel measuring both from the bot's
/// rounded position, which put the flip's two headings a hair either side of a half turn, so the
/// drone swung one way on one frame and the other way on the next. These sample every permille of
/// every event, which the trip's own permille is far too coarse to do.
/// </summary>
public class MinerFacingTests
{
    /// <summary>Wider than any step a smooth turn takes in one permille, narrower than any snap.</summary>
    private const double MaxStep = 0.2;

    private static readonly IReadOnlyDictionary<string, (int X, int Y)> Places = SceneArtSerializer.Load(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scenes", "shallow_rift.json"))).Art!.Places;

    private static MissionTimeline Rift(int bots = 1) => DemoTimelines.Rift(SiteWork.Of(
        Vessel.Catalog.Stratum(new StratumId("shallow_rift"))!,
        Vessel.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!.CraftHold,
        bots));

    private static double Angle(Leg leg, Facing facing) =>
        StageMarks.FacingAngle(Places, leg.Viewpoint, facing.Toward, facing.TurningFrom, facing.TurnPermille);

    private static double Apart(double a, double b) => Math.Abs(Math.IEEERemainder(a - b, 2d * Math.PI));

    /// <summary>Every event's angle at every permille through it, in order.</summary>
    private static IEnumerable<(TimelineEvent Event, int Progress, double Angle)> Samples() => Samples(Rift().Bot);

    /// <summary>Every event of <paramref name="lane"/>, its angle at every permille through it, in order.</summary>
    private static IEnumerable<(TimelineEvent Event, int Progress, double Angle)> Samples(IReadOnlyList<TimelineEvent> lane)
    {
        TimelineEvent? before = null;
        foreach (var e in lane)
        {
            for (var p = 0; p < 1000; p++)
            {
                var facing = MissionTimeline.FacingIn(e, p, before);
                Assert.That(facing, Is.Not.Null, $"{e.Kind} {e.From}->{e.To} faces nothing at {p}");
                yield return (e, p, Angle(MissionTimeline.LegIn(e, p), facing!));
            }

            before = e;
        }
    }

    [Test]
    public void TheMinersHeading_NeverJumps_ThroughTheShippedRiftTrip()
    {
        (TimelineEvent Event, int Progress, double Angle)? last = null;
        foreach (var sample in Samples())
        {
            if (last is { } l)
            {
                Assert.That(Apart(sample.Angle, l.Angle), Is.LessThanOrEqualTo(MaxStep),
                    $"{l.Event.Kind} {l.Event.From}->{l.Event.To} at {l.Progress}, then " +
                    $"{sample.Event.Kind} {sample.Event.From}->{sample.Event.To} at {sample.Progress}");
            }

            last = sample;
        }
    }

    /// <summary>
    /// A crew of two on the shipped Rift: the second lane leaves from and unloads at the second dock,
    /// below the first on the craft's starboard side, and turns about it as the first does about the first.
    /// </summary>
    [Test]
    public void EveryLanesHeading_NeverJumps_ThroughATwoBotRiftTrip()
    {
        var rift = Rift(bots: 2);
        Assert.That(rift.Lanes, Has.Count.EqualTo(2));

        for (var b = 0; b < rift.Lanes.Count; b++)
        {
            (TimelineEvent Event, int Progress, double Angle)? last = null;
            foreach (var sample in Samples(rift.Lanes[b]))
            {
                if (last is { } l)
                {
                    Assert.That(Apart(sample.Angle, l.Angle), Is.LessThanOrEqualTo(MaxStep),
                        $"lane {b}: {l.Event.Kind} {l.Event.From}->{l.Event.To} at {l.Progress}, then " +
                        $"{sample.Event.Kind} {sample.Event.From}->{sample.Event.To} at {sample.Progress}");
                }

                last = sample;
            }
        }
    }

    [Test]
    public void EveryFlip_SwingsCounterClockwise_AllTheWayRound()
    {
        foreach (var fly in Rift(bots: 2).Lanes.SelectMany(lane => lane).Concat(Rift().Bot).Where(e => e.Kind == TimelineEventKind.Fly))
        {
            var start = Angle(MissionTimeline.LegIn(fly, FlightProfile.FlipStart), MissionTimeline.FacingIn(fly, FlightProfile.FlipStart, null)!);
            var previous = start;
            for (var p = FlightProfile.FlipStart; p < FlightProfile.FlipEnd; p++)
            {
                var angle = Angle(MissionTimeline.LegIn(fly, p), MissionTimeline.FacingIn(fly, p, null)!);
                Assert.That(angle, Is.LessThanOrEqualTo(previous + 1e-9), $"{fly.From}->{fly.To} turns back at {p}");
                previous = angle;
            }

            var end = Angle(MissionTimeline.LegIn(fly, FlightProfile.FlipEnd), MissionTimeline.FacingIn(fly, FlightProfile.FlipEnd, null)!);
            Assert.That(Apart(end, start), Is.EqualTo(Math.PI).Within(1e-6), $"{fly.From}->{fly.To} does not turn end over end");
        }
    }

    [Test]
    public void ATimelinesPlaces_IncludeThePlacesItsBotFaces()
    {
        var timeline = new MissionTimeline(
            new[] { new TimelineEvent(TimelineEventKind.Fly, "dock", "stand_1", 0, 1000, Face: "rock_1") },
            Array.Empty<TimelineEvent>());

        Assert.That(timeline.Places, Does.Contain("rock_1"));
    }
}
