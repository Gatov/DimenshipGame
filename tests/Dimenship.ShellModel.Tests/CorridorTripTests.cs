using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The evidence trip as it ships, on the shipped corridor: the promises of the covert mission's spec
/// (<c>2026-12-17-evidence-drone-design.md</c>) that a retimed event or a moved place would break without a word.
/// </summary>
public class CorridorTripTests
{
    private static readonly MissionTimeline Trip = DemoTimelines.DayBehind;
    private static readonly CovertTrip Covert = DemoTimelines.DayBehind.Covert!;

    private static readonly SceneArt Scene = SceneArtSerializer.Load(
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scenes", "native_day_behind.json"))).Art!;

    private static readonly IReadOnlyList<HoverLeg> Flight = CovertTrip.FlightOf(Trip.Bot, Scene.Places);
    private static readonly IReadOnlyList<WalkLeg> Walk = Covert.WalkOn(Scene.Places);

    private static CovertReading At(double permille) => CovertActors.At(Flight, Walk, Covert.Gazes, permille);

    private static StagePose Pose(MissionPhase phase, int permille) => StagePose.At(new TripMoment(phase, permille, 0), Trip);

    private static (int Enters, int Leaves) Her => (Walk[0].Start, Walk[^1].End);

    [Test]
    public void TheTrip_TilesTheWork()
    {
        Assert.That((Trip.Bot[0].Start, Trip.Bot[^1].End), Is.EqualTo((0, 1000)));
        for (var i = 1; i < Trip.Bot.Count; i++)
        {
            Assert.That(Trip.Bot[i].Start, Is.EqualTo(Trip.Bot[i - 1].End), $"event {i} follows on");
            Assert.That(Trip.Bot[i].From, Is.EqualTo(Trip.Bot[i - 1].To), $"event {i} starts where the last ended");
        }

        for (var i = 1; i < Covert.Walk.Count; i++)
        {
            Assert.That((Covert.Walk[i].Start, Covert.Walk[i].From), Is.EqualTo((Covert.Walk[i - 1].End, Covert.Walk[i - 1].To)));
        }
    }

    [Test]
    public void NothingJumps_OnTheShippedCorridor()
    {
        var was = At(0);
        for (var p = 0.25; p <= 1000; p += 0.25)
        {
            var now = At(p);
            Assert.Multiple(() =>
            {
                Assert.That(Math.Abs(now.Bot.X - was.Bot.X), Is.LessThan(3), $"x at {p}");
                Assert.That(Math.Abs(now.Bot.Y - was.Bot.Y), Is.LessThan(3), $"y at {p}");
                Assert.That(double.RadiansToDegrees(Math.Abs(now.Bot.Tilt - was.Bot.Tilt)), Is.LessThan(1.5), $"tilt at {p}");
                Assert.That(double.RadiansToDegrees(Math.Abs(now.Eye - was.Eye)), Is.LessThan(4), $"eye at {p}");
            });

            if (was.Cleaner is { } before && now.Cleaner is { } after)
            {
                Assert.That(Math.Abs(after.X - before.X), Is.LessThan(1.5), $"her at {p}");
            }

            was = now;
        }
    }

    [Test]
    public void ItIsNeverDisguised_WhileItFlies()
    {
        for (var p = 0; p <= 1000; p++)
        {
            if (Covert.At(p).DisguisePermille > 0)
            {
                Assert.That(Trip.BotAt(p).Doing, Is.EqualTo(TimelineEventKind.Cling), $"at {p}: a disguised bot cannot move");
            }
        }
    }

    [Test]
    public void TheDisguiseIsWhole_BeforeSheAppears_AndUntilSheHasGone()
    {
        for (var p = Her.Enters - 10; p <= Her.Leaves + 10; p++)
        {
            Assert.That(Covert.At(p).Disguised, Is.True, $"at {p}");
        }

        Assert.That(Covert.At(Covert.DisguiseOn.Start).DisguisePermille, Is.Zero);
        Assert.That(Covert.At(Covert.DisguiseOff.End).DisguisePermille, Is.Zero);
        Assert.That(Covert.At(Covert.DisguiseOn.Start + 10, 500).DisguisePermille, Is.InRange(250, 350), "and it comes on by degrees");
    }

    [Test]
    public void TheRecording_CoversHerWholeWalk()
    {
        Assert.That(Covert.Recording.Start, Is.LessThan(Her.Enters));
        Assert.That(Covert.Recording.End, Is.GreaterThan(Her.Leaves));
        Assert.That(Covert.At(Covert.Recording.Start - 1).Recording, Is.False);
        Assert.That(Covert.At(Covert.Recording.Start).Recording, Is.True);
    }

    /// <summary>A light's size, a light's height, and a stretch of plain ceiling either side: the disguise is only as good as this.</summary>
    [Test]
    public void TheBot_HangsAsALightDoes_AndMeetsNone()
    {
        var lights = Scene.Lights!;
        Assert.That((lights.Width, lights.Depth), Is.EqualTo((DomeShape.Width, DomeShape.Depth)));

        var bot = At(500).Bot;
        Assert.That(bot.Y - (DomeShape.Depth / 2d), Is.EqualTo(lights.Y).Within(0.01), "its back is on the ceiling");
        Assert.That(bot.Tilt, Is.Zero);
        foreach (var x in lights.At)
        {
            Assert.That(Math.Abs(bot.X - x), Is.GreaterThan(lights.Width + 20), $"a gap to the light at {x}");
        }
    }

    [Test]
    public void SheStopsJustBeneathIt()
    {
        Assert.That(At(575).Cleaner!.Value.X, Is.EqualTo(At(575).Bot.X).Within(1));
        Assert.That((Covert.Walk[1].End - Covert.Walk[1].Start) * HoverFlight.NominalWorkMs / 1000, Is.EqualTo(2000).Within(200), "about two seconds");
    }

    /// <summary>Unhurried is a pace: 84 units of her are about 1.65 m, so an ordinary walk is 50 to 80 units a second.</summary>
    [Test]
    public void SheWalksUnhurried()
    {
        foreach (var leg in Walk.Where(l => l.From != l.To))
        {
            var seconds = (leg.End - leg.Start) * HoverFlight.NominalWorkMs / 1_000_000d;
            Assert.That(Math.Abs(leg.To.X - leg.From.X) / seconds, Is.InRange(50, 80));
        }
    }

    [Test]
    public void TheTimecode_RunsFrom0159To0229_AndNeverBack()
    {
        Assert.That(Covert.At(Covert.Recording.Start).Timecode, Is.EqualTo("01:59:00"));
        Assert.That(Covert.At(Covert.Recording.End).Timecode, Is.EqualTo("02:29:00"));
        Assert.That(Covert.At(300).Timecode, Is.EqualTo("02:14:00"));

        var was = 0;
        for (var p = 0; p <= 1000; p++)
        {
            foreach (var sub in new[] { 0, 500 })
            {
                var now = Covert.At(p, sub).TimecodeSeconds;
                Assert.That(now, Is.GreaterThanOrEqualTo(was), $"at {p}.{sub}");
                was = now;
            }
        }
    }

    [Test]
    public void WhileSheIsThere_ASecondIsASecond()
    {
        var (from, to) = (Her.Enters, Her.Leaves);
        var played = (to - from) * HoverFlight.NominalWorkMs / 1_000_000d;
        Assert.That(Covert.At(to).TimecodeSeconds - Covert.At(from).TimecodeSeconds, Is.EqualTo(played).Within(1));
    }

    /// <summary>What is past the ripple's line is drawn and the rest is not, so a bot half out at either end would pop.</summary>
    [Test]
    public void AtBothEnds_ItIsWhollyBehindTheRipple()
    {
        const double reach = (DomeShape.Width / 2d) + 12;
        foreach (var p in new[] { 0d, 1000d })
        {
            Assert.That(At(p).Bot.X + reach, Is.LessThan(Scene.Places[CovertTrip.Ripple].X), $"at {p}");
        }

        foreach (var p in Enumerable.Range(0, 1001).Where(p => !Covert.Ripples.Any(r => r.Start <= p && p <= r.End)))
        {
            Assert.That(At(p).Bot.X - reach, Is.GreaterThan(Scene.Places[CovertTrip.Ripple].X), $"at {p} the ripple is shut");
        }
    }

    /// <summary>
    /// In the demo's own layout, whose feed is 848 units wide: the lab's door is on screen before she opens it and while she
    /// comes out, she is on screen for the whole of her walk, and the bot never leaves it. A camera that followed the bot
    /// alone left the door outside, and she walked in from the edge. It pans and never jumps.
    /// </summary>
    [Test]
    public void InTheDemosFeed_TheLabsDoorIsInView_AsSheComesOut()
    {
        var window = (X: 64, Y: 40, Width: 848, Height: 240);
        for (var p = 185d; p < 1000; p += 0.5)
        {
            var now = At(p);
            var was = window.X;
            var focus = ((int)now.Bot.X, Scene.FocusY!.Value);
            window = CovertActors.InView(Flight, Walk, Covert.Recording.Start, p) is { } span
                ? PointOfInterest.Hold(Scene.Canvas, window, focus, span, 250)
                : PointOfInterest.Follow(Scene.Canvas, window, focus, 250);
            var (left, right) = (window.X, window.X + window.Width);

            Assert.That(Math.Abs(window.X - was), Is.LessThan(10), $"the pan at {p}");
            Assert.That(now.Bot.X, Is.InRange(left + 24, right - 24), $"the bot at {p}");
            if (p >= Her.Enters - 10 && p < Her.Enters + 60)
            {
                Assert.That((left < 1230, right > 1350), Is.EqualTo((true, true)), $"the lab's door at {p}: {left} to {right}");
            }

            if (now.Cleaner is { } her)
            {
                Assert.That((left <= her.X - 72, right >= her.X + 15), Is.EqualTo((true, true)), $"her and her cart at {p}");
            }
        }
    }

    [Test]
    public void TheLights_AreWhereTheDrawingDrawsThem()
    {
        var drawing = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "missions", "scenes", "native_day_behind.svg"));
        foreach (var x in Scene.Lights!.At)
        {
            Assert.That(drawing, Does.Contain($"d=\"{DomeShape.Path(x, Scene.Lights.Y)}\""), $"the light at {x}");
        }

        Assert.That(drawing.Split("C").Length, Is.GreaterThan(Scene.Lights.At.Count), "guards the read");
    }

    /// <summary>
    /// One leaf in every doorway, so the corridor reads as one building: the lab alone has two, the second mirrored. A door
    /// redrawn alone would bring back three designs in one wall.
    /// </summary>
    [Test]
    public void EveryDoor_IsMadeOfTheSameLeaf()
    {
        var drawing = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "missions", "scenes", "native_day_behind.svg"));
        foreach (var c in new[] { 472, 650, 1500 })
        {
            Assert.That(drawing, Does.Contain($"<path d=\"M{c - 30} 224 L{c - 30} 120 L{c + 30} 120 L{c + 30} 224\"/>"), $"the frame at {c}");
        }

        Assert.That(drawing, Does.Contain("<path d=\"M1230 224 L1230 120 L1350 120 L1350 224 M1290 120 L1290 224\"/>"), "the lab's, two leaves wide");
        foreach (var (c, handle) in new[] { (472, 22), (650, 22), (1260, 22), (1320, -22), (1500, 22) })
        {
            Assert.That(drawing, Does.Contain($"<rect x=\"{c - 18}\" y=\"134\" width=\"36\" height=\"28\" rx=\"1\" stroke-width=\"1\"/>"), $"the pane at {c}");
            Assert.That(drawing, Does.Contain($"<circle cx=\"{c + handle}\" cy=\"176\" r=\"2\" stroke-width=\"1\"/>"), $"the handle at {c}");
        }

        var frames = System.Text.RegularExpressions.Regex.Matches(drawing, @"M\d+ 224 L\d+ \d+ L\d+ \d+ L\d+ 224");
        Assert.That(frames, Has.Count.EqualTo(4), "and there is no fifth of another kind");
    }

    [Test]
    public void SheComesAndGoes_ByADoorsMiddle()
    {
        Assert.That((Scene.Places["cleaner_in"].X, Scene.Places["cleaner_out"].X), Is.EqualTo((1290, 472)));
    }

    /// <summary>The ceiling and the floor both clear the feed's header and its bar, about 24 units of a 240 window.</summary>
    [Test]
    public void TheWindow_HoldsTheCeilingAndTheFloor()
    {
        var top = Scene.FocusY!.Value - (Scene.ViewHeight!.Value / 2);
        Assert.That(Scene.Lights!.Y - top, Is.GreaterThan(24));
        Assert.That(top + Scene.ViewHeight.Value - Scene.Places["cleaner_stop"].Y, Is.GreaterThan(24));
    }

    [Test]
    public void TheBotIsAboard_UntilTheWorkStarts_AndAfterItEnds()
    {
        foreach (var phase in new[] { MissionPhase.Preparing, MissionPhase.Outbound, MissionPhase.Inbound, MissionPhase.Unloading, MissionPhase.Delivered })
        {
            var pose = Pose(phase, 500);
            Assert.That((pose.Bot, pose.Doing, pose.Covert), Is.EqualTo(((Leg?)null, (TimelineEventKind?)null, (CovertPose?)null)), phase.ToString());
        }

        var working = Pose(MissionPhase.Working, 500);
        Assert.That((working.Bot, working.Covert), Is.EqualTo((new Leg("perch", "perch", 492), Covert.At(500))));
        Assert.That(working.BotFacing, Is.Null);
        Assert.That(Trip.Lanes, Has.Count.EqualTo(1));
    }

    /// <summary>The stage and the feed's header redraw on a changed pose, so numerals that changed alone must change it.</summary>
    [Test]
    public void TwoPosesDifferingOnlyInTheTimecode_AreNotEqual()
    {
        var pose = Pose(MissionPhase.Working, 500);
        Assert.That(pose with { Covert = pose.Covert! with { TimecodeSeconds = 1 } }, Is.Not.EqualTo(pose));
        Assert.That(pose with { }, Is.EqualTo(pose));
    }
}
