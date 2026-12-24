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

    [TestCase(1000, 216)]
    [TestCase(180, 180)]
    public void BothBotsAtOneRock_AreClearOfTheStrips_AndTheWindowStandsStill(int width, int height)
    {
        var scene = SceneArtSerializer.Load(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scenes", "shallow_rift.json"))).Art!;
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

                if (pose.CutsBeside(1) is not { } other)
                {
                    continue;
                }

                shared++;
                (int X, int Y) At(Leg leg) => ScenePoint.Lerp(places[leg.From], places[leg.To], leg.Permille);
                var (bot, rock, beside) = (At(pose.Bot!), places[pose.BotFacing!.Toward], At(other.Where));

                foreach (var corner in new[] { (0, 0), (0, 175), (900, 0), (900, 175), (300, 90) })
                {
                    var (_, _, w, h) = PointOfInterest.Frame(scene.Canvas, bot, (width, height), scene.ViewHeight);
                    var window = Follow((corner.Item1, corner.Item2, w, h));

                    Assert.That(Follow(window), Is.EqualTo(window), $"seed {seed} tick {tick}: it stands still");

                    var strip = h * Overlay / 2000;
                    var half = MissionGlyphs.MinerSide / 2;
                    foreach (var at in new[] { bot, beside })
                    {
                        Assert.That(at.Y - half, Is.GreaterThanOrEqualTo(window.Y + strip), $"seed {seed} tick {tick}: under the header");
                        Assert.That(at.Y + half, Is.LessThanOrEqualTo(window.Y + h - strip), $"seed {seed} tick {tick}: under the footer");
                        Assert.That(at.X, Is.InRange(window.X + half, window.X + w - half), $"seed {seed} tick {tick}: at a side");
                    }

                    (int X, int Y, int Width, int Height) Follow((int X, int Y, int Width, int Height) from) =>
                        new[] { bot, rock, beside }.Aggregate(from, (at, point) => PointOfInterest.Follow(scene.Canvas, at, point, Margin));
                }
            }
        }

        Assert.That(shared, Is.GreaterThan(100), "the fields have shared rocks to look at");
    }

    [Test]
    public void ABot_CutsBesideTheFirst_OnlyWhileBothCutOneRock()
    {
        var where = new Leg("a", "a", 0);
        var first = new StagePose(
            new CraftShift(CraftPresence.Present, 0), where, TimelineEventKind.Cut, null, new Facing("rock_1", null, 0, false),
            new CrewPose?[]
            {
                new(where, TimelineEventKind.Cut, new Facing("rock_1", null, 0, false)),
                new(where, TimelineEventKind.Cut, new Facing("rock_2", null, 0, false)),
                new(where, TimelineEventKind.Fly, new Facing("rock_1", null, 0, false)),
                null,
            });

        Assert.That(first.CutsBeside(1), Is.SameAs(first.FurtherCrew![0]));
        Assert.That(new[] { 2, 3, 4, 5 }.Select(first.CutsBeside), Is.All.Null);
        Assert.That((first with { Doing = TimelineEventKind.Fly }).CutsBeside(1), Is.Null, "the first flies");
        Assert.That((first with { FurtherCrew = null }).CutsBeside(1), Is.Null, "a bot alone");
    }
}
