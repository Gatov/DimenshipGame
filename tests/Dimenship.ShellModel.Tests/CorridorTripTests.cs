using Dimenship.Core.Content;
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

    private static readonly SceneArt Scene = SceneArtTests.Scene("native_day_behind");

    private static readonly string Drawing = File.ReadAllText(
        Path.Combine(AppContext.BaseDirectory, "assets", "missions", "scenes", "native_day_behind.svg"));

    private static readonly IReadOnlyList<HoverLeg> Flight = CovertTrip.FlightOf(Trip.Bot, Scene.Places);
    private static readonly IReadOnlyList<WalkLeg> Walk = Covert.WalkOn(Scene.Places);

    private static readonly DoorErrand Errand = Covert.Errand;

    private static CovertReading At(double permille) => CovertActors.At(Flight, Walk, Covert.Gazes, permille);

    private static StagePose Pose(MissionPhase phase, int permille) => StagePose.At(new TripMoment(phase, permille, 0, 1000), Trip);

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

    /// <summary>The lean, the turns and her pace are all worked out for this length, so a retuned site would skew them in silence.</summary>
    [Test]
    public void TheShippedWork_LastsAsLongAsTheFlightTakesItTo() =>
        Assert.That(Vessel.Catalog.Stratum(new StratumId("native_day_behind"))!.WorkTicks * 1000 / MissionPace.DemoSpeed, Is.EqualTo(HoverFlight.NominalWorkMs));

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

            // Her cart, her mop and the door, which she leaves and takes up again.
            var (then, here) = (CleanerErrand.At(Walk, Errand, p - 0.25), CleanerErrand.At(Walk, Errand, p));
            Assert.That(Math.Abs(here.Cart.X - then.Cart.X), Is.LessThan(1.5), $"the cart at {p}");
            Assert.That(Math.Abs(here.Mop.X - then.Mop.X) + Math.Abs(here.Mop.Y - then.Mop.Y), Is.LessThan(2.5), $"the mop at {p}");
            Assert.That(double.RadiansToDegrees(Math.Abs(here.Mop.Turn - then.Mop.Turn)), Is.LessThan(4), $"the mop's turn at {p}");
            foreach (var (now1, was1) in new[] { (here.Near.Upper, then.Near.Upper), (here.Near.Lower, then.Near.Lower), (here.Far.Upper, then.Far.Upper), (here.Far.Lower, then.Far.Lower) })
            {
                Assert.That(double.RadiansToDegrees(Math.Abs(now1 - was1)), Is.LessThan(8), $"her arms at {p}");
            }

            Assert.That(Math.Max(Math.Abs(here.Widths.Side), here.Widths.Front), Is.GreaterThan(0.7), $"she never narrows away at {p}");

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
                Assert.That(Trip.LaneAt(0, p)!.Value.Doing, Is.EqualTo(TimelineEventKind.Cling), $"at {p}: a disguised bot cannot move");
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

        Assert.That(Covert.At(Covert.Disguise!.On.Start).DisguisePermille, Is.Zero);
        Assert.That(Covert.At(Covert.Disguise!.Off.End).DisguisePermille, Is.Zero);
        Assert.That(Covert.At(Covert.Disguise!.On.Start + 10, 500).DisguisePermille, Is.InRange(250, 350), "and it comes on by degrees");
    }

    /// <summary>Camouflage spec, Decision 5: what is drawn is what was fitted, and the rest of the trip is the same trip.</summary>
    [Test]
    public void ABotWithNoWholeCamouflage_IsNeverALight_AndFliesTheSameTrip()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheDayBehind();
        var flown = vessel.Engine.Snapshot.Missions.Single();
        var set = flown.Builds.Single();
        MissionTimeline Of(params BotBuild[] builds) => DemoTimelines.For(flown with { Builds = builds }, Vessel.Catalog)!;

        Assert.That(DemoTimelines.For(flown, Vessel.Catalog), Is.SameAs(Trip));
        foreach (var open in new[] { Of(set.With("defense", null)), Of(set.WithBroken("defense")), Of(set.With("defense", new FittingId("armour_plate_mk1"))), Of() })
        {
            Assert.That(open.Bot, Is.EqualTo(Trip.Bot));
            for (var p = 0; p <= 1000; p++)
            {
                Assert.That(open.Covert!.At(p), Is.EqualTo(Covert.At(p) with { DisguisePermille = 0 }), $"at {p}");
            }
        }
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
        var bot = At(500).Bot;
        Assert.That(bot.Y - (DomeShape.Depth / 2d), Is.EqualTo(lights.Y).Within(0.01), "its back is on the ceiling");
        Assert.That(bot.Tilt, Is.Zero);
        foreach (var x in lights.At)
        {
            Assert.That(Math.Abs(bot.X - x), Is.GreaterThan(DomeShape.Width + 20), $"a gap to the light at {x}");
        }
    }

    [Test]
    public void SheWalksBeneathIt_AndStopsAtNoDoorButTheOneSheOpens()
    {
        Assert.That(Walk[0].From.X > At(500).Bot.X && Walk[0].To.X < At(500).Bot.X, Is.True, "one stretch, past the bot and the office door");
        foreach (var stop in Walk.Where(l => l.From == l.To))
        {
            Assert.That(stop.From.X, Is.InRange(Errand.Hinge, Errand.Hinge + 140), "a stop beside another door reads as trying it");
        }
    }

    /// <summary>
    /// The lead's words, done on screen: nobody holds the stairwell door, she opens it herself, wedges it with her mop and
    /// goes through it, and it stands so when she has gone.
    /// </summary>
    [Test]
    public void SheOpensTheStairwellDoor_WedgesItWithHerMop_AndGoesThrough()
    {
        ErrandPose Now(double p) => CleanerErrand.At(Walk, Errand, p);
        Assert.That(Now(Errand.Opens).Open, Is.Zero);
        Assert.That(Now(Errand.Opened).Open, Is.EqualTo(1));
        Assert.That(Now(1000).Open, Is.EqualTo(1), "and nothing shuts it");

        var handle = DoorLeaf.At(Errand.Hinge, 1, 0, DoorLeaf.Toward, DoorLeaf.HandleAcross, DoorLeaf.HandleUp);
        var opening = CleanerErrand.Hand(At(Errand.Opens).Cleaner!.Value, Now(Errand.Opens), Now(Errand.Opens).Far);
        Assert.That(Apart(opening, handle), Is.LessThan(2), "her hand is on the handle as it opens");

        var edge = DoorLeaf.At(Errand.Hinge, 1, 1, DoorLeaf.Toward, DoorLeaf.Width, 0);
        var mop = Now(Errand.Planted).Mop;
        Assert.That(CleanerErrand.Along(mop, 1).X, Is.EqualTo(edge.X).Within(0.1), "its handle is against the leaf's edge");
        Assert.That(mop.Y, Is.InRange(238, 248), "and its head on the floor");
        Assert.That(Now(1000).Mop, Is.EqualTo(mop), "where it stays");

        for (var p = (double)Errand.Lifts; p <= Errand.Planted + 10; p += 0.5)
        {
            var (her, now) = (At(p).Cleaner!.Value, Now(p));
            Assert.That(OffTheMop(her, now, now.Near), Is.LessThan(3), $"the mop is in her hand at {p}");
            Assert.That(double.RadiansToDegrees(Math.Abs(now.Mop.Turn)), Is.LessThan(25), $"it is never swung about at {p}");
            if (p > Errand.Plants)
            {
                Assert.That(now.Mop.X, Is.LessThan(her.X), $"and she never stands between it and the door at {p}");
            }
        }

        var bent = Now(Errand.Planted + 5);
        Assert.That(OffTheMop(At(Errand.Planted + 5).Cleaner!.Value, bent, bent.Far), Is.LessThan(4), "both hands plant it");

        var last = At(Her.Leaves - 0.01).Cleaner!.Value;
        Assert.That(last.X + 16, Is.LessThan(Errand.Hinge), "she is wholly past the jamb that hides her");
        Assert.That(Now(Her.Leaves).Cart.X, Is.EqualTo(last.X).Within(0.1), "and so is her cart");

        static double OffTheMop(WalkPose her, ErrandPose now, LimbPose arm)
        {
            var hand = CleanerErrand.Hand(her, now, arm);
            return Enumerable.Range(0, 41).Min(i => Apart(hand, CleanerErrand.Along(now.Mop, i / 40d)));
        }

        static double Apart((double X, double Y) a, (double X, double Y) b) => Math.Sqrt(Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2));
    }

    /// <summary>
    /// The viewfinder stops at the door she wedged and never follows her behind the wall, where it filmed blank wall for a
    /// second and a half and swung back.
    /// </summary>
    [Test]
    public void TheViewfinder_StopsAtTheStairwellDoor_AsSheGoesThrough()
    {
        var onTheDoor = Errand.Middle - CovertActors.DoorReach;
        for (var p = (double)Her.Enters; p <= Her.Leaves; p += 0.25)
        {
            Assert.That(CovertActors.Middle(Walk, Errand, p) - CovertActors.AheadOfHer, Is.GreaterThanOrEqualTo(onTheDoor), $"its west edge at {p}");
        }

        var last = CovertActors.Middle(Walk, Errand, Her.Leaves);
        Assert.That(last - CovertActors.AheadOfHer, Is.EqualTo(onTheDoor), "so there is nothing to swing back from");
        Assert.That(last + CovertActors.BehindHer, Is.GreaterThan(Errand.Hinge + DoorLeaf.Width), "and the whole doorway is in it");
    }

    /// <summary>She turns standing: a turn begun as she walked slid her about on a drawing with its feet together.</summary>
    [Test]
    public void SheTurnsRound_StandingStill()
    {
        for (var p = (double)Her.Enters; p < Her.Leaves; p += 0.25)
        {
            var turned = CleanerErrand.At(Walk, Errand, p).Turned;
            if (turned is > 0.001 and < Math.PI - 0.001)
            {
                Assert.That(Walk.Single(l => l.Start <= p && p < l.End) is var leg && leg.From == leg.To, Is.True, $"at {p}");
            }
        }
    }

    /// <summary>The half hour is a few seconds of an empty corridor, so neither end of it may be long.</summary>
    [Test]
    public void TheCorridorIsNeverEmpty_ForLong()
    {
        Assert.That((Covert.LabOpens.Start - Covert.Recording.Start) * HoverFlight.NominalWorkMs / 1000, Is.LessThan(2200));
        Assert.That((Covert.Recording.End - Her.Leaves) * HoverFlight.NominalWorkMs / 1000, Is.LessThan(1700));
    }

    [Test]
    public void TheWallsClock_IsPlacedWhereItIsDrawn()
    {
        Assert.That(Drawing, Does.Contain($"<circle cx=\"{Scene.Places["clock"].X}\" cy=\"{Scene.Places["clock"].Y}\" r=\"18\"/>"));
    }

    [Test]
    public void TheLabsDoor_IsOpenAsSheComesOut_AndShutBehindHer()
    {
        Assert.That(Covert.LabOpens.End, Is.LessThanOrEqualTo(Her.Enters));
        Assert.That(At(Covert.LabShuts.Start).Cleaner!.Value.X + 15, Is.LessThan(1230));
        Assert.That(Covert.LabOpens.Start, Is.GreaterThan(Covert.Recording.Start));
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
        Assert.That(Covert.At(Her.Enters).Timecode, Is.EqualTo("02:14:00"));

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
            window = CovertActors.InView(now.Bot.X, Walk, Errand, Covert.Recording.Start, p) is { } span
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
                var cart = CleanerErrand.At(Walk, Errand, p).Cart.X;
                // Past the jamb the wall hides them, and there is nothing there to hold in view.
                Assert.That((left <= Math.Max(Errand.Hinge, Math.Min(her.X - 15, cart - 66)), right >= Math.Max(her.X, cart) + 15), Is.EqualTo((true, true)), $"her and her cart at {p}");
            }

            if (p >= Errand.Opens && p < Covert.Recording.End)
            {
                Assert.That(left, Is.LessThan(Errand.Hinge - 10), $"the stairwell door at {p}");
            }
        }
    }

    [Test]
    public void TheLights_AreWhereTheDrawingDrawsThem()
    {
        foreach (var x in Scene.Lights!.At)
        {
            Assert.That(Drawing, Does.Contain($"d=\"{DomeShape.Path(x, Scene.Lights.Y)}\""), $"the light at {x}");
        }

        Assert.That(Drawing.Split("C").Length, Is.GreaterThan(Scene.Lights.At.Count), "guards the read");
    }

    /// <summary>
    /// One leaf in every doorway, so the corridor reads as one building: the lab alone has two, the second mirrored. A door
    /// redrawn alone would bring back three designs in one wall.
    /// </summary>
    [Test]
    public void EveryDoor_IsMadeOfTheSameLeaf()
    {
        foreach (var c in new[] { 472, 650, 1500 })
        {
            Assert.That(Drawing, Does.Contain($"<path d=\"M{c - 30} 224 L{c - 30} 120 L{c + 30} 120 L{c + 30} 224\"/>"), $"the frame at {c}");
        }

        Assert.That(Drawing, Does.Contain("<path d=\"M1230 224 L1230 120 L1350 120 L1350 224 M1290 120 L1290 224\"/>"), "the lab's, two leaves wide");
        foreach (var (c, handle) in new[] { (472, 22), (650, 22), (1260, 22), (1320, -22), (1500, 22) })
        {
            Assert.That(Drawing, Does.Contain($"<rect x=\"{c - 18}\" y=\"134\" width=\"36\" height=\"28\" rx=\"1\" stroke-width=\"1\"/>"), $"the pane at {c}");
            Assert.That(Drawing, Does.Contain($"<circle cx=\"{c + handle}\" cy=\"176\" r=\"2\" stroke-width=\"1\"/>"), $"the handle at {c}");
        }

        var frames = System.Text.RegularExpressions.Regex.Matches(Drawing, @"M\d+ 224 L\d+ \d+ L\d+ \d+ L\d+ 224");
        Assert.That(frames, Has.Count.EqualTo(4), "and there is no fifth of another kind");
    }

    [Test]
    public void SheComesAndGoes_ByADoorsMiddle()
    {
        Assert.That((Scene.Places["cleaner_in"].X, Errand.Middle), Is.EqualTo((1290, 472d)));
    }

    /// <summary>The ceiling and the floor both clear the feed's header and its bar, about 24 units of a 240 window.</summary>
    [Test]
    public void TheWindow_HoldsTheCeilingAndTheFloor()
    {
        var top = Scene.FocusY!.Value - (Scene.ViewHeight!.Value / 2);
        Assert.That(Scene.Lights!.Y - top, Is.GreaterThan(24));
        Assert.That(top + Scene.ViewHeight.Value - Scene.Places["cleaner_cart"].Y, Is.GreaterThan(24));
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

    /// <summary>
    /// A corridor the bot has left is not one it has yet to reach: with nothing to tell them apart the stage drew the
    /// artwork's shut doors again, and the one she had wedged closed by itself as the bot went into the ripple.
    /// </summary>
    [Test]
    public void TheTripHome_KnowsTheWorkIsDone_AndTheTripOutDoesNot()
    {
        foreach (var phase in new[] { MissionPhase.Inbound, MissionPhase.Unloading, MissionPhase.Delivered })
        {
            Assert.That(Pose(phase, 0).CovertDone, Is.True, phase.ToString());
        }

        foreach (var phase in new[] { MissionPhase.Preparing, MissionPhase.Outbound, MissionPhase.Working })
        {
            Assert.That(Pose(phase, 0).CovertDone, Is.False, phase.ToString());
        }

        var home = Pose(MissionPhase.Inbound, 0);
        Assert.That(home with { CovertDone = false }, Is.Not.EqualTo(home), "or a view that redraws on a changed pose would miss it");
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
