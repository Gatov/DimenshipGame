using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// Two bots at one rock, seen by the feed's camera. The feed asks its follow rule for the first bot, then the rock, then
/// each bot that cuts beside it (<c>MissionFeedView.Window</c>), which holds them all only because the farthest two apart
/// are nearer than the band the rule leaves between its margins: any farther, and each would push the last one out again.
/// </summary>
public class SharedRockCameraTests
{
    /// <summary>The feed's own margin and the most its strips cover (<c>MissionFeedView</c>), in permille; the strips are two of a height.</summary>
    private const int Margin = 250, Overlay = 200;

    private static readonly CrewPose?[] Further =
    {
        new(new Leg("b", "b", 0), TimelineEventKind.Cut, new Facing("rock_1", null, 0, false)),
        new(new Leg("c", "c", 0), TimelineEventKind.Cut, new Facing("rock_2", null, 0, false)),
        new(new Leg("d", "d", 0), TimelineEventKind.Fly, new Facing("rock_1", null, 0, false)),
        null,
    };

    [TestCase(1000, 216)]
    [TestCase(180, 180)]
    public void BothBotsAtOneRock_AreClearOfTheStrips_AndTheWindowStandsStill(int width, int height)
    {
        var scene = SceneArtTests.Scene("shallow_rift");
        var shared = 0;

        for (ulong seed = 1; seed <= 200; seed++)
        {
            var run = Runs.Of(2, seed: seed);
            var timeline = DemoTimelines.Rift(run);
            var places = timeline.PlacesOver(scene.Places);

            for (long tick = 0; tick < run.WorkTicks; tick++)
            {
                var (permille, sub) = Runs.MomentAt(run, (tick * 1000) + 500);
                var pose = StagePose.At(
                    new TripMoment(MissionPhase.Working, permille, 500, 1000), timeline, new CraftShift(CraftPresence.Present, 0), sub);

                // The rock, and the other bot at it.
                var kept = Kept(pose);
                if (kept.Count < 2)
                {
                    continue;
                }

                shared++;
                (int X, int Y) At(Leg leg) => ScenePoint.Lerp(places[leg.From], places[leg.To], leg.Permille);
                var bot = At(pose.Followed!);
                var beside = kept.Select(At).ToList();

                foreach (var corner in new[] { (0, 0), (0, 175), (900, 0), (900, 175), (300, 90) })
                {
                    var (_, _, w, h) = PointOfInterest.Frame(scene.Canvas, bot, (width, height), scene.ViewHeight);
                    var window = Follow((corner.Item1, corner.Item2, w, h));

                    Assert.That(Follow(window), Is.EqualTo(window), $"seed {seed} tick {tick}: it stands still");

                    var strip = h * Overlay / 2000;
                    var half = MissionGlyphs.MinerSide / 2;
                    foreach (var at in new[] { bot, beside[1] })
                    {
                        Assert.That(at.Y - half, Is.GreaterThanOrEqualTo(window.Y + strip), $"seed {seed} tick {tick}: under the header");
                        Assert.That(at.Y + half, Is.LessThanOrEqualTo(window.Y + h - strip), $"seed {seed} tick {tick}: under the footer");
                        Assert.That(at.X, Is.InRange(window.X + half, window.X + w - half), $"seed {seed} tick {tick}: at a side");
                    }

                    (int X, int Y, int Width, int Height) Follow((int X, int Y, int Width, int Height) from) =>
                        PointOfInterest.Follow(scene.Canvas, PointOfInterest.Follow(scene.Canvas, from, bot, Margin), beside, Margin);
                }
            }
        }

        Assert.That(shared, Is.GreaterThan(100), "the fields have shared rocks to look at");
    }

    [Test]
    public void ABotIsKeptInViewBesideTheFirst_OnlyWhileBothCutOneRock()
    {
        var first = new StagePose(
            new CraftShift(CraftPresence.Present, 0), new Leg("a", "a", 0), TimelineEventKind.Cut, null,
            new Facing("rock_1", null, 0, false), Further);

        Assert.That(Kept(first), Is.EqualTo(new[] { new Leg("rock_1", "rock_1", 0), new Leg("b", "b", 0) }));
        Assert.That(Kept(first with { Doing = TimelineEventKind.Fly }), Is.Empty, "the first flies");
        Assert.That(Kept(first with { FurtherCrew = null }), Is.EqualTo(new[] { new Leg("rock_1", "rock_1", 0) }), "a bot alone");
    }

    private static List<Leg> Kept(StagePose pose)
    {
        var kept = new List<Leg>();
        pose.KeptInView(kept);
        return kept;
    }
}
