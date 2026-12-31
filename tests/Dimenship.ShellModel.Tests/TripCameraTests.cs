using Dimenship.Core.Content;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The frame a trip to a field is seen in (trip camera spec): the station before the craft arrives, all that is there as it does, and wider for
/// whoever nears an edge after that, by what has been seen so far and nothing else.
/// </summary>
public class TripCameraTests
{
    private const int Seeds = 100;

    private static readonly FrameShape Demo = new(1395, 380, 100, 100), Console = new(957, 185, 100, 100), Card = new(180, 180, 110, 170);
    private static readonly FrameShape[] Shapes = { Demo, Console, Card };
    private static readonly FrameBox Craft = new(86, 86, 214, 214);

    /// <summary>A kind of trip to look at over many seeds: its scene, its first dock there and who flies it.</summary>
    public sealed record Kind(string Site, int Bots)
    {
        public FieldRun Fly(ulong seed) => Site == "shallow_rift"
            ? Runs.Of(Bots, seed: seed)
            : FieldRun.Of(
                Vessel.Catalog.Stratum(new StratumId(Site))!, Runs.Dock, Fights.Crew(Enumerable.Repeat(Fights.Fighter, Bots).ToArray()), Vessel.Catalog, seed);

        public override string ToString() => $"{Site}, {Bots}";
    }

    private static readonly Kind[] Kinds =
        { new("shallow_rift", 1), new("shallow_rift", 2), new("ship_wreck", 2), new("lost_freighter", 1), new("lost_freighter", 2) };

    /// <summary>A trip with its timeline, its places and its camera, as a scene has them.</summary>
    private sealed record Trip(FieldRun Run, MissionTimeline Timeline, IReadOnlyDictionary<string, (int X, int Y)> Places, TripCamera Camera)
    {
        public static Trip Of(string site, FieldRun run)
        {
            var scene = SceneArtTests.Scene(site);
            var timeline = SiteTimelines.For(new StratumId(site), run, false)!;
            var places = timeline.PlacesOver(scene.Places);
            return new Trip(run, timeline, places, TripCamera.Of(timeline, run, places, scene.Canvas));
        }

        /// <summary>
        /// The centre of whoever is out at the start of <paramref name="tick"/>, read here from the poses the stage draws, and not from the
        /// camera's own list, which could leave somebody out and be believed.
        /// </summary>
        public IReadOnlyList<(int X, int Y)> Out(long tick)
        {
            if (Timeline.Fight is { } fight)
            {
                var pose = fight.At(tick * 1000);
                return pose.Bots.Concat(pose.Drones).Where(f => f.Doing is not FlierDoing.Aboard and not FlierDoing.Down)
                    .Select(f => ((int)(f.At.X / 1000), (int)(f.At.Y / 1000))).ToList();
            }

            var (permille, sub) = Runs.MomentAt(Run, tick * 1000);
            var pose2 = StagePose.At(new TripMoment(MissionPhase.Working, permille, 500, 1000), Timeline, new CraftShift(CraftPresence.Present, 0), sub);
            return Enumerable.Range(0, Run.Bots.Count).Select(i => pose2.Lane(i).Where).OfType<Leg>()
                .Select(leg => ScenePoint.Lerp(Places[leg.From], Places[leg.To], leg.Permille)).ToList();
        }
    }

    private static Trip Fly(Kind kind, ulong seed) => Trip.Of(kind.Site, kind.Fly(seed));

    private static TripCamera Alone(long workTicks, Func<long, IReadOnlyList<(int X, int Y)>> fliers) => new((1600, 300), Craft, Craft, workTicks, fliers);

    [Test]
    public void NoTickAfterTheOneAsked_IsEverRead()
    {
        long latest = -1;
        var camera = Alone(500, tick =>
        {
            latest = Math.Max(latest, tick);
            return Array.Empty<(int X, int Y)>();
        });

        camera.At(null, Demo);
        Assert.That(latest, Is.EqualTo(-1), "before arrival nothing is known");
        camera.At(40, Demo);
        Assert.That(latest, Is.EqualTo(40));
        camera.At(7, Console);
        Assert.That(latest, Is.EqualTo(40));
    }

    [Test]
    public void BeforeArrival_TheFrameIsTheStation_WhateverTheFieldIs([ValueSource(nameof(Kinds))] Kind kind)
    {
        var scene = SceneArtTests.Scene(kind.Site);
        var unseen = SiteTimelines.For(new StratumId(kind.Site), null, false)!;

        foreach (var shape in Shapes)
        {
            var station = TripCamera.Of(unseen, null, unseen.PlacesOver(scene.Places), scene.Canvas).At(null, shape);
            var (x, y) = scene.Places["landing"];

            Assert.That(TripFrame.Clear(station, shape).Holds(new FrameBox(x - 88, y - 88, x + 88, y + 88)));
            Assert.That(station.Height, Is.LessThanOrEqualTo(260), "and no more than the station");

            for (var seed = 1UL; seed <= 20; seed++)
            {
                Assert.That(Fly(kind, seed).Camera.At(null, shape), Is.EqualTo(station), $"seed {seed}, a replay, which has its run from the launch");
            }
        }
    }

    [Test]
    public void OnArrival_EverythingThatIsThere_IsHeld([ValueSource(nameof(Kinds))] Kind kind)
    {
        for (var seed = 1UL; seed <= Seeds; seed++)
        {
            var trip = Fly(kind, seed);
            var (x, y) = trip.Places["landing"];
            var there = new List<FrameBox> { FrameBox.About((x, y), 64) };
            there.AddRange(trip.Out(0).Select(at => FrameBox.About(at, 10)));
            there.AddRange(trip.Run.Rocks.Select((rock, i) => FrameBox.About(trip.Places[SiteTimelines.RockPlace(i + 1)], (int)RockLook.Radius(rock.Load))));

            if (trip.Timeline.Fight is { } fight)
            {
                Assert.That(there, Has.Count.GreaterThan(trip.Run.Drones.Count), "the drones are out from the first");
                var ship = (X: (int)(fight.Ship.X / 1000), Y: (int)(fight.Ship.Y / 1000));
                there.Add(new FrameBox(ship.X - 28, ship.Y - 30, ship.X + 39, ship.Y + 25));
            }

            foreach (var shape in Shapes)
            {
                var clear = TripFrame.Clear(trip.Camera.At(0, shape), shape);
                Assert.That(there.Where(box => !clear.Holds(box.Grown(TripFrame.Margin - 1))), Is.Empty, $"seed {seed}, {shape}");
            }
        }
    }

    [Test]
    public void TheFrame_NeverNarrows_AndNobodyWhoIsOut_IsPastIt_BelowTheLimit([ValueSource(nameof(Kinds))] Kind kind)
    {
        var letGo = 0L;
        var seen = 0L;

        for (var seed = 1UL; seed <= Seeds; seed++)
        {
            var trip = Fly(kind, seed);
            var canvas = SceneArtTests.Scene(kind.Site).Canvas;
            var fliers = Enumerable.Range(0, (int)trip.Run.WorkTicks).Select(tick => trip.Out(tick)).ToList();

            foreach (var shape in Shapes)
            {
                var most = TripFrame.MostTimes * trip.Camera.At(0, shape).Height;
                var before = TripFrame.Clear(trip.Camera.At(0, shape), shape);

                for (var tick = 0; tick < fliers.Count; tick++)
                {
                    var window = trip.Camera.At(tick, shape);
                    var clear = TripFrame.Clear(window, shape);
                    if (!clear.Holds(before) || window.Height > most)
                    {
                        Assert.Fail($"seed {seed}, tick {tick}, {shape}: {window} after {before}");
                    }

                    before = clear;
                    seen += fliers[tick].Count;

                    foreach (var flier in fliers[tick].Where(at => !clear.Holds(FrameBox.About(at, TripFrame.EdgeMargin - 1))))
                    {
                        letGo++;
                        var needed = TripFrame.Holding(clear.With(FrameBox.About(flier, TripFrame.EdgeMargin + TripFrame.Step + 1)), shape, canvas);
                        Assert.That(needed.Height, Is.GreaterThan(most), $"seed {seed}, tick {tick}, {shape}: {flier} is out of {clear}");
                    }
                }
            }
        }

        Assert.That(seen, Is.Positive);
        Assert.That(letGo, Is.LessThan(seen / 50), "letting go is for a bot that flies off, and not how the frame gets by");
    }

    [Test]
    public void AFrame_IsTheSame_ReachedOrJumpedTo_AndAfterAScrubBack([ValueSource(nameof(Kinds))] Kind kind)
    {
        var walked = Fly(kind, 7);
        var end = walked.Run.WorkTicks - 1;
        var frames = Enumerable.Range(0, (int)end + 1).Select(tick => walked.Camera.At(tick, Demo)).ToList();

        foreach (var tick in new[] { 0, 1, end / 2, end })
        {
            var jumped = Fly(kind, 7).Camera;
            Assert.That(jumped.At(tick, Demo), Is.EqualTo(frames[(int)tick]), $"asked at once for tick {tick}");
            jumped.At(end, Demo);
            Assert.That(jumped.At(tick, Demo), Is.EqualTo(frames[(int)tick]), $"back at tick {tick}");
        }
    }

    [Test]
    public void AnotherShape_IsWorkedOutAfresh_AndTheFirstComesBackAsItWas()
    {
        var trip = Fly(new Kind("lost_freighter", 2), 3);
        var tick = trip.Run.WorkTicks / 2;
        var first = trip.Camera.At(tick, Demo);
        var other = trip.Camera.At(tick, Console);

        Assert.That((double)other.Width / other.Height, Is.EqualTo(957d / 185).Within(0.02));
        Assert.That(other, Is.EqualTo(Fly(new Kind("lost_freighter", 2), 3).Camera.At(tick, Console)));
        Assert.That(trip.Camera.At(tick, Demo), Is.EqualTo(first));
    }

    [Test]
    public void ABotThatFliesOffForGood_StopsTheFrameAtTwiceItsHeight()
    {
        var trip = Trip.Of("ship_wreck", Fights.Leaving.Pair);
        var arrival = trip.Camera.At(0, Demo).Height;
        var last = trip.Camera.At(trip.Run.WorkTicks - 1, Demo).Height;

        Assert.That(last, Is.GreaterThan(arrival).And.LessThanOrEqualTo(2 * arrival));
        Assert.That(trip.Out(trip.Run.WorkTicks - 1).Concat(trip.Out(trip.Run.WorkTicks / 2)).Any(at => at.X > 2 * 1600 || at.Y < -300 || at.Y > 600 || at.X < -300),
            "the bot really is gone");
    }

    [Test]
    public void AfterTheWork_TheLastFrameStands()
    {
        var trip = Fly(new Kind("lost_freighter", 2), 5);
        var last = trip.Camera.At(trip.Run.WorkTicks - 1, Demo);

        Assert.That(trip.Camera.At(trip.Run.WorkTicks, Demo), Is.EqualTo(last));
        Assert.That(trip.Camera.At(trip.Run.WorkTicks + 1000, Demo), Is.EqualTo(last));
    }

    /// <summary>A crew whose program sends nobody out has a work of no ticks, or of some that nobody is out in.</summary>
    [TestCase(0)]
    [TestCase(300)]
    public void ATripNobodyLeavesTheCraftOn_KeepsItsArrivalFrame(int workTicks)
    {
        var camera = Alone(workTicks, tick => tick < workTicks ? Array.Empty<(int X, int Y)>() : throw new InvalidOperationException("past the work"));

        Assert.That(camera.At(0, Demo), Is.EqualTo(TripFrame.Holding(Craft.Grown(TripFrame.Margin), Demo, (1600, 300))));
        Assert.That(camera.At(10_000, Demo), Is.EqualTo(camera.At(0, Demo)));
    }
}
