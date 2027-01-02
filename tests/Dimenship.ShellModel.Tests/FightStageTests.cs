using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// A fight as the stage draws it (drone swarm spec, Decision 16), held to the run at every half tick: a drawing that worked anything out for
/// itself would one day show a hit that did not happen.
/// </summary>
[TestFixture]
public sealed class FightStageTests
{
    private static readonly (int X, int Y) Dock = SceneArtTests.Scene("ship_wreck").Places["dock"];

    private static readonly (int Width, int Height) Scene = SceneArtTests.Scene("ship_wreck").Canvas;

    private static StagePoint On(FieldPoint at) => new((Dock.X * 1000L) + at.X, (Dock.Y * 1000L) + at.Y);

    private static FightStage Stage(FieldRun run) => SiteTimelines.For(Fights.ShipWreck, run, hidden: false)!.Fight!;

    /// <summary>Every run with something of <paramref name="kind"/> in its report, which there must be, or the test asks nothing.</summary>
    private static IEnumerable<(FieldRun Run, RunNote Note)> Lines(params RunNoteKind[] kinds)
    {
        var found = Fights.Trips.SelectMany(t => t.Run.Report.Where(n => kinds.Contains(n.Kind)).Select(n => (t.Run, n))).ToList();
        Assert.That(found, Is.Not.Empty, $"fixture: no fight has a line of {string.Join(" or ", kinds)}");
        return found;
    }

    [Test]
    public void EveryPlace_IsTheRunsOwn()
    {
        foreach (var (run, _, seed) in Fights.Trips)
        {
            var stage = Stage(run);
            for (long at = 0; at < run.WorkTicks * 1000; at += 500)
            {
                var pose = stage.At(at);
                Assert.That(pose.Bots.Select(b => b.At), Is.EqualTo(run.Bots.Select((_, bot) => On(run.Place(bot, at)))), $"seed {seed}, {at}");
                Assert.That(pose.Drones.Select(d => d.At), Is.EqualTo(run.Drones.Select((_, drone) => On(run.DronePlace(drone, at)))), $"seed {seed}, {at}");
            }
        }
    }

    [Test]
    public void TheShipAndItsRing_AreTheSites_AndTheDrawingHasTheShipThere()
    {
        var stage = Stage(Fights.Trips[0].Run);
        var ship = SceneArtTests.Scene("ship_wreck").Places["ship"];

        Assert.That(stage.Ship, Is.EqualTo(new StagePoint(ship.X * 1000L, ship.Y * 1000L)));
        Assert.That(stage.Ring, Is.EqualTo(Fights.Site.Field!.Swarm!.Ring));
    }

    /// <summary>The second site's drawing is its own and the plan is the first's, so a retuned distance has to move its ship too.</summary>
    [Test]
    public void TheLostFreighter_IsDrawnAsAFight_WithItsShipWhereTheSiteHasIt()
    {
        var site = Vessel.Catalog.Stratum(new StratumId("lost_freighter"))!;
        var stage = SiteTimelines.For(site.Id, FieldRun.Of(site, Runs.Dock, Fights.Crew(Fights.Fighter), Vessel.Catalog, 1), hidden: false)!.Fight!;
        var ship = SceneArtTests.Scene("lost_freighter").Places["ship"];

        Assert.That(stage.Ship, Is.EqualTo(new StagePoint(ship.X * 1000L, ship.Y * 1000L)));
        Assert.That(stage.Ring, Is.EqualTo(site.Field!.Swarm!.Ring));
    }

    /// <summary>
    /// A viewer may only look where there is a drawing. Drones that give ground lead a bot past the strip that holds a fight whose drones stay, and the lane then says
    /// FIGHTING over a picture with nobody in it.
    /// </summary>
    [Test]
    public void WhoeverFightsAtTheFreighter_IsOnItsDrawing_OnEveryShippedProgram()
    {
        var site = Vessel.Catalog.Stratum(new StratumId("lost_freighter"))!;
        var canvas = SceneArtTests.Scene("lost_freighter").Canvas;
        foreach (var program in Vessel.Catalog.Programs.Where(p => p.For == ProgramFor.OfPurpose(Fights.Fighting)))
        {
            for (ulong seed = 1; seed <= 12; seed++)
            {
                var run = FieldRun.Of(site, Runs.Dock, Fights.Crew(program, program), Vessel.Catalog, seed);
                var stage = SiteTimelines.For(site.Id, run, hidden: false)!.Fight!;
                for (var tick = 0; tick < run.WorkTicks; tick++)
                {
                    foreach (var at in stage.At(tick * 1000L).Bots.Where(b => b.Doing == FlierDoing.Fighting).Select(b => b.At))
                    {
                        Assert.That(
                            at.X >= 0 && at.X <= canvas.Width * 1000L && at.Y >= 0 && at.Y <= canvas.Height * 1000L, Is.True, $"{program.Label}, seed {seed}, tick {tick}: {at}");
                    }
                }
            }
        }
    }

    [Test]
    public void AShot_IsSeenInItsTick_AndInNoOther()
    {
        foreach (var (run, _, _) in Fights.Trips)
        {
            var stage = Stage(run);
            for (long tick = 0; tick < run.WorkTicks; tick++)
            {
                var at = (tick * 1000) + 250;
                Assert.That(stage.At(at).Shots, Is.EqualTo(run.Shots.Where(s => s.At == tick).Select(s => new ShotPose(
                    On(s.ByDrone ? run.DronePlace(s.Shooter - 1, at) : run.Place(s.Shooter - 1, at)),
                    On(s.ByDrone ? run.Place(s.Target - 1, at) : run.DronePlace(s.Target - 1, at)),
                    s.ByDrone, s.Damage > 0, 250))));
            }
        }

        Assert.That(Fights.Trips.Sum(t => t.Run.Shots.Count), Is.GreaterThan(0), "fixture: nobody shot");
    }

    [Test]
    public void ABreak_IsDrawnAtTheTickOfItsLine_WhereItsBotIs()
    {
        foreach (var (run, note) in Lines(RunNoteKind.ArmourLost, RunNoteKind.PartBroken))
        {
            var bot = run.Bays.ToList().IndexOf(note.Bay);
            var flash = new FlashPose(On(run.Place(bot, note.At!.Value * 1000)), FlashKind.Broken, 0);

            Assert.That(Stage(run).At(note.At.Value * 1000).Flashes, Does.Contain(flash));
            Assert.That(Stage(run).At((note.At.Value * 1000) - 1).Flashes, Does.Not.Contain(flash with { AgePermille = 0 }));
        }
    }

    [Test]
    public void AFall_IsDrawnAtTheTickOfItsLine_AndTheFlierIsDownFromThen()
    {
        foreach (var (run, note) in Lines(RunNoteKind.BotDown))
        {
            var bot = run.Bays.ToList().IndexOf(note.Bay);
            var pose = Stage(run).At(note.At!.Value * 1000);
            Assert.That(pose.Flashes, Does.Contain(new FlashPose(On(run.Place(bot, note.At.Value * 1000)), FlashKind.BotDown, 0)));
            Assert.That(pose.Bots[bot].Doing, Is.EqualTo(FlierDoing.Down));
            Assert.That(Stage(run).At((note.At.Value * 1000) - 1).Bots[bot].Doing, Is.Not.EqualTo(FlierDoing.Down));
        }

        foreach (var (run, note) in Lines(RunNoteKind.DroneDown))
        {
            var pose = Stage(run).At(note.At!.Value * 1000);
            Assert.That(pose.Flashes, Does.Contain(new FlashPose(On(run.DronePlace(note.Drone - 1, note.At.Value * 1000)), FlashKind.DroneDown, 0)));
            Assert.That(pose.Drones[note.Drone - 1].Doing, Is.EqualTo(FlierDoing.Down));
        }
    }

    /// <summary>The last fall of a trip ends its work, so its ring is seen only if the stage goes on past it.</summary>
    [Test]
    public void AFlash_LastsItsTicks_PastTheEndOfTheWork()
    {
        var (run, note) = Lines(RunNoteKind.BotDown).First(line => line.Note.At == line.Run.WorkTicks);
        var last = (note.At!.Value + FightStage.FlashTicks) * 1000;

        Assert.That(Stage(run).At(last - 1).Flashes, Is.Not.Empty);
        Assert.That(Stage(run).At(last - 1500).Flashes.Single(f => f.Kind == FlashKind.BotDown).AgePermille, Is.EqualTo(500), "half way through its ticks");
        Assert.That(Stage(run).At(last).Flashes, Is.Empty);
    }

    [Test]
    public void AfterTheWork_ACrewIsAboard_AndALostOneLiesWhereItFell()
    {
        Assert.That(Fights.Trips.Any(t => t.Run.Lost), Is.True, "fixture: no crew was lost");
        Assert.That(Fights.Trips.Any(t => !t.Run.Lost), Is.True, "fixture: every crew was lost");

        foreach (var (run, _, _) in Fights.Trips)
        {
            var pose = Stage(run).At((run.WorkTicks * 1000) + 700);
            for (var bot = 0; bot < run.Bots.Count; bot++)
            {
                Assert.That(pose.Bots[bot].Doing, Is.EqualTo(run.ComesHome(bot) ? FlierDoing.Aboard : FlierDoing.Down));
                Assert.That(pose.Bots[bot].At, Is.EqualTo(On(run.Place(bot, run.WorkTicks * 1000))));
            }

            Assert.That(pose.Shots, Is.Empty);
            Assert.That(pose.Drones.Select(d => d.Doing), Is.EqualTo(
                run.Drones.Select((_, drone) => run.DroneDownAt(drone) is null ? FlierDoing.Out : FlierDoing.Down)), "the craft left them there");
        }
    }

    /// <summary>
    /// A flier is turned the way its thruster pushes, and its gun the way of its enemy. Turned to the enemy whole, as it once was, a flier circles
    /// side first, which no thruster could make it do.
    /// </summary>
    [Test]
    public void AFlierIsTurnedByItsThrust_AndItsGunByItsEnemy()
    {
        var (aimed, sideways, retreating) = (0, 0, 0);
        foreach (var (run, _, _) in Fights.Trips)
        {
            var stage = Stage(run);
            for (var tick = 0; tick < run.WorkTicks; tick++)
            {
                var at = (tick * 1000L) + 250;
                var pose = stage.At(at);
                for (var bot = 0; bot < run.Bots.Count; bot++)
                {
                    var (flier, leg, thrust) = (pose.Bots[bot], run.LegAt(bot, at), run.BotThrust(bot, tick));
                    var last = leg.Kind == LegKind.Down ? LastBefore(run, bot) : leg;
                    Assert.That(flier.Aim is not null, Is.EqualTo(last.Kind is LegKind.Engage or LegKind.Retreat && last.Rock > 0));
                    retreating += leg.Kind == LegKind.Retreat && leg.Rock > 0 ? 1 : 0;
                    if (leg.Kind is not (LegKind.Engage or LegKind.Retreat) || leg.Rock == 0)
                    {
                        continue;
                    }

                    var enemy = pose.Drones[leg.Rock - 1].At;
                    aimed++;
                    Assert.That(flier.Aim, Is.EqualTo(new StagePoint(enemy.X - flier.At.X, enemy.Y - flier.At.Y)));
                    if (thrust.Speed * 10 < run.Accelerates(bot))
                    {
                        continue;
                    }

                    Assert.That((flier.Nose.From, flier.Nose.Permille), Is.EqualTo((new StagePoint(thrust.X, thrust.Y), 250)));
                    var (x, y) = (enemy.X - flier.At.X, enemy.Y - flier.At.Y);
                    sideways += Math.Abs((thrust.X * y) - (thrust.Y * x)) > Math.Abs((thrust.X * x) + (thrust.Y * y)) ? 1 : 0;
                }

                for (var drone = 0; drone < run.Drones.Count; drone++)
                {
                    if (run.DroneLegAt(drone, at).Kind is LegKind.Engage or LegKind.Patrol)
                    {
                        var thrust = run.DroneThrust(drone, tick);
                        Assert.That(pose.Drones[drone].Nose.From, Is.EqualTo(new StagePoint(thrust.X, thrust.Y)));
                    }
                }
            }
        }

        Assert.That(aimed, Is.GreaterThan(0));
        Assert.That(retreating, Is.GreaterThan(0), "fixture: nobody retreated from an enemy");
        Assert.That(sideways, Is.GreaterThan(0), "fixture: nobody ever pushed more across the line to its enemy than along it");

        static BotLeg LastBefore(FieldRun run, int bot) => run.LegAt(bot, (run.Outcomes[bot].DownAt!.Value * 1000) - 1);
    }

    /// <summary>A flame is the run's own thrust, so what a tactic does is seen; the least push that turns a hull is the least that burns.</summary>
    [Test]
    public void AFlame_IsTheShareOfItsFullThrust_AndNoneUnderATenth()
    {
        var (burning, coasting) = (0, 0);
        foreach (var (run, _, seed) in Fights.Trips)
        {
            var stage = Stage(run);
            for (var tick = 0; tick < run.WorkTicks; tick++)
            {
                var pose = stage.At(tick * 1000L);
                for (var bot = 0; bot < run.Bots.Count; bot++)
                {
                    var (push, full) = (run.BotThrust(bot, tick).Speed, run.Accelerates(bot));
                    var share = push * 10 < full ? 0 : (int)Math.Min(1000, push * 1000 / full);
                    Assert.That(pose.Bots[bot].PushPermille, Is.EqualTo(share), $"seed {seed}, bot {bot}, tick {tick}");
                    (burning, coasting) = (burning + (share > 0 ? 1 : 0), coasting + (share == 0 ? 1 : 0));
                }
            }
        }

        Assert.That((burning > 0, coasting > 0), Is.EqualTo((true, true)), "fixture: nobody burned, or nobody coasted");
    }

    [Test]
    public void NobodyBurns_WhoIsDownOrAboardOrAtWork()
    {
        var still = 0;
        foreach (var (run, _, seed) in Fights.Trips)
        {
            var stage = Stage(run);
            for (long at = 0; at < (run.WorkTicks + 5) * 1000; at += 500)
            {
                foreach (var bot in stage.At(at).Bots.Where(b => b.Doing is FlierDoing.Down or FlierDoing.Aboard or FlierDoing.Loading or FlierDoing.Unloading))
                {
                    still++;
                    Assert.That(bot.PushPermille, Is.Zero, $"seed {seed}, {at}, {bot.Doing}");
                }
            }
        }

        Assert.That(still, Is.GreaterThan(0), "fixture: everybody flew all the time");
    }

    /// <summary>A replay is paused and scrubbed both ways, and a flame that kept anything from the frame before would differ.</summary>
    [Test]
    public void TheSameMoment_BurnsTheSame_AfterAScrub()
    {
        var run = Fights.Trips[0].Run;
        var (forward, back) = (Stage(run), Stage(run));
        var moments = Enumerable.Range(0, (int)run.WorkTicks * 4).Select(i => i * 250L).ToList();
        var seen = moments.ToDictionary(at => at, at => forward.At(at).Bots.Select(b => b.PushPermille).ToArray());

        foreach (var at in Enumerable.Reverse(moments))
        {
            Assert.That(back.At(at).Bots.Select(b => b.PushPermille), Is.EqualTo(seen[at]), $"{at}");
        }
    }

    [Test]
    public void EachBot_HasTheWeaponOfItsOwnBuild()
    {
        var run = Fights.Fly(1, new CrewMember(Fights.Far, Fights.Fighter), new CrewMember(Fights.Build, Fights.Fighter));
        var mission = new MissionState(
            new MissionId(1), Fights.ShipWreck, new ExecutorId("dock_a"), Fights.Site.Kind, MissionPhase.Working, 0, run.WorkTicks, Array.Empty<ItemAmount>(),
            new[] { 1, 2 }, new StorageId("main_hold"), SiteWork.Of(Fights.Site, run), Run: run) { Builds = new[] { Fights.Far, Fights.Build } };
        var stage = SiteTimelines.For(mission, Vessel.Catalog)!.Fight!;

        Assert.That(new[] { stage.WeaponOf(0), stage.WeaponOf(1) }, Is.EqualTo(new FittingId?[] { new("rail_gun_mk1"), new("pulse_gun_mk1") }));
        Assert.That(Stage(Fights.Trips[0].Run).WeaponOf(0), Is.Null, "a stage that was told of no build names no weapon");
    }

    [Test]
    public void NoFlierIsEverTurnedNowhere_AndOneThatIsDownKeepsTheWayItHad()
    {
        foreach (var (run, _, _) in Fights.Trips)
        {
            var stage = Stage(run);
            for (long at = 0; at < (run.WorkTicks + 5) * 1000; at += 500)
            {
                var pose = stage.At(at);
                var noses = pose.Bots.Concat(pose.Drones).Select(f => f.Nose).ToList();
                Assert.That(noses.SelectMany(n => new[] { n.From, n.To }), Has.None.EqualTo(default(StagePoint)));
                Assert.That(noses.Select(n => n.Permille), Is.All.InRange(0, 999));
            }

            for (var drone = 0; drone < run.Drones.Count; drone++)
            {
                if (run.DroneDownAt(drone) is { } fell)
                {
                    Assert.That(stage.At((run.WorkTicks + 3) * 1000).Drones[drone].Nose, Is.EqualTo(stage.At(fell * 1000).Drones[drone].Nose));
                }
            }
        }
    }

    [Test]
    public void AHeap_ShowsTheScrapStillInIt()
    {
        foreach (var (run, note) in Lines(RunNoteKind.DroneDown))
        {
            var stage = Stage(run);
            Assert.That(stage.At(note.At!.Value * 1000).Drones[note.Drone - 1].FullPermille, Is.EqualTo(1000));
            Assert.That(stage.At((run.WorkTicks + 1) * 1000).Drones[note.Drone - 1].FullPermille,
                Is.EqualTo((int)(run.ScrapLeft(note.Drone - 1, run.WorkTicks * 1000) * 1000 / run.Swarm!.Drone.Scrap)));
        }
    }

    [Test]
    public void AViewer_FollowsThePickedLane_ADronesToo_ElseTheFirstBotStillFlying()
    {
        var (run, _, _) = Fights.Trips.First(t => t.Run.Bots.Count == 2 && t.Run.Outcomes[0].DownAt is { } first && t.Run.Outcomes[1].DownAt is var second && (second is null || second > first + 1));
        var stage = Stage(run);
        var after = run.Outcomes[0].DownAt!.Value * 1000;

        Assert.That(stage.LaneOn(null, after - 1, Scene), Is.EqualTo(0));
        Assert.That(stage.LaneOn(null, after, Scene), Is.EqualTo(1), "one that is down has nothing more to show");
        Assert.That(stage.LaneOn(0, after, Scene), Is.EqualTo(0), "but a pick stands");
        Assert.That(stage.LaneOn(2, after, Scene), Is.EqualTo(2));
        Assert.That(stage.LaneOn(2 + run.Drones.Count, after, Scene), Is.EqualTo(1), "a lane the trip has not is no pick");
    }

    /// <summary>
    /// Nothing stops a bot that breaks distance, and the drawing ends. A sentence that stayed with it would be about a bot out of the picture while the
    /// other fights on in it.
    /// </summary>
    [Test]
    public void ABotThatHasLeftThePicture_IsFollowedNoFurther()
    {
        var gone = Fights.Leaving;
        var (pair, alone) = (Stage(gone.Pair), Stage(gone.Alone));
        bool Seen(FieldRun run, int bot, long tick) => On(run.Place(bot, tick * 1000)) is var at && at.X >= 0 && at.Y >= 0 && at.X <= Scene.Width * 1000L && at.Y <= Scene.Height * 1000L;

        var left = Enumerable.Range(0, (int)gone.Pair.WorkTicks).First(t => !Seen(gone.Pair, 0, t) && Seen(gone.Pair, 1, t) && gone.Pair.LegAt(1, t * 1000L).Kind == LegKind.Engage);
        Assert.That(pair.LaneOn(null, left * 1000L, Scene), Is.EqualTo(1), "the one still in the picture");
        Assert.That(pair.LaneOn(0, left * 1000L, Scene), Is.EqualTo(0), "but a pick stands");

        var last = Enumerable.Range(0, (int)gone.Alone.WorkTicks).First(t => !Seen(gone.Alone, 0, t));
        Assert.That(alone.LaneOn(null, last * 1000L, Scene), Is.EqualTo(0), "nobody else to be about");
    }

    [Test]
    public void ARunWithNoSwarm_HasNoFightToStage()
    {
        Assert.That(() => new FightStage(Runs.Of(1), Dock), Throws.ArgumentException);
        Assert.That(SiteTimelines.Rift(Runs.Of(1)).Fight, Is.Null);
    }

    /// <summary>Until the craft arrives nothing is said of a swarm, as nothing is of a field's rocks.</summary>
    [Test]
    public void ATripWhoseRunIsWithheld_IsTheCraftsFlight()
    {
        var unseen = SiteTimelines.For(Fights.ShipWreck, null, hidden: false)!;

        Assert.That(unseen.Fight, Is.Null);
        Assert.That(unseen.Lanes.SelectMany(lane => lane), Is.Empty);
    }
}
