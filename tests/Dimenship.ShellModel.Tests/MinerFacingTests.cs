using Dimenship.Core.Content;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The miner's heading on a trip to the shipped Rift, worked out by the call the mission scene makes
/// (<see cref="StageMarks.FacingAngle"/> over <see cref="Leg.Viewpoint"/>). The final review found the panel measuring both from the bot's
/// rounded position, which put the flip's two headings a hair either side of a half turn, so the
/// drone swung one way on one frame and the other way on the next. These sample every hundredth of a tick of
/// every event, on several fields.
/// </summary>
public class MinerFacingTests
{
    /// <summary>Thousandths of a tick between two samples.</summary>
    private const int Step = 10;

    /// <summary>Wider than any step a smooth turn takes in one <see cref="Step"/>, narrower than any snap.</summary>
    private const double MaxStep = 0.05;

    private static readonly IReadOnlyDictionary<string, (int X, int Y)> Sidecar = SceneArtSerializer.Load(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scenes", "shallow_rift.json"))).Art!.Places;

    /// <summary>One bot's trips and two bots' over a few fields.</summary>
    private static IEnumerable<(string Name, MissionTimeline Trip)> Trips() =>
        from seed in Enumerable.Range(1, 10)
        from bots in new[] { 1, 2 }
        select ($"seed {seed}, {bots} bots", DemoTimelines.Rift(Runs.Of(bots, seed: (ulong)seed)));

    private static double Angle(IReadOnlyDictionary<string, (int X, int Y)> places, Leg leg, Facing facing) =>
        StageMarks.FacingAngle(places, leg.Viewpoint, facing.Toward, facing.TurningFrom, facing.TurnPermille);

    private static double Apart(double a, double b) => Math.Abs(Math.IEEERemainder(a - b, 2d * Math.PI));

    /// <summary>Every event of <paramref name="lane"/>, its angle at every <see cref="Step"/> through it, in order.</summary>
    private static IEnumerable<(TimelineEvent Event, long Into, double Angle)> Samples(
        IReadOnlyDictionary<string, (int X, int Y)> places, IReadOnlyList<TimelineEvent> lane)
    {
        TimelineEvent? before = null;
        foreach (var e in lane)
        {
            for (var into = 0L; into < (e.End - e.Start) * 1000L; into += Step)
            {
                var facing = MissionTimeline.FacingIn(e, into, before);
                Assert.That(facing, Is.Not.Null, $"{e.Kind} {e.From}->{e.To} faces nothing at {into}");
                yield return (e, into, Angle(places, MissionTimeline.LegIn(e, into), facing!));
            }

            before = e;
        }
    }

    [Test]
    public void EveryLanesHeading_NeverJumps_ThroughATripToTheRift()
    {
        foreach (var (name, trip) in Trips())
        {
            var places = trip.PlacesOver(Sidecar);
            foreach (var lane in trip.Lanes)
            {
                (TimelineEvent Event, long Into, double Angle)? last = null;
                foreach (var sample in Samples(places, lane))
                {
                    if (last is { } l)
                    {
                        Assert.That(Apart(sample.Angle, l.Angle), Is.LessThanOrEqualTo(MaxStep),
                            $"{name}: {l.Event.Kind} {l.Event.From}->{l.Event.To} at {l.Into}, then " +
                            $"{sample.Event.Kind} {sample.Event.From}->{sample.Event.To} at {sample.Into}");
                    }

                    last = sample;
                }
            }
        }
    }

    [Test]
    public void EveryFlip_SwingsCounterClockwise_AllTheWayRound()
    {
        foreach (var (name, trip) in Trips())
        {
            var places = trip.PlacesOver(Sidecar);
            foreach (var fly in trip.Lanes.SelectMany(lane => lane).Where(e => e.Kind == TimelineEventKind.Fly))
            {
                var flip = Enumerable.Range(0, (fly.End - fly.Start) * 1000)
                    .Where(into => Flight.StageAt(fly.End - fly.Start, fly.TurnTicks, into).Stage == FlightStage.Flip)
                    .Select(into => Angle(places, MissionTimeline.LegIn(fly, into), MissionTimeline.FacingIn(fly, into, null)!))
                    .ToList();

                Assert.That(flip.Zip(flip.Skip(1), (a, b) => b - a), Is.All.LessThanOrEqualTo(1e-9), $"{name}: {fly.From}->{fly.To} turns back");
                Assert.That(flip[0] - flip[^1], Is.EqualTo(Math.PI).Within(0.01), $"{name}: {fly.From}->{fly.To} does not turn end over end");
            }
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
