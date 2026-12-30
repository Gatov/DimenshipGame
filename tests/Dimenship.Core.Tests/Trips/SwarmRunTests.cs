using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Trips;

/// <summary>
/// Two crews over one field (drone swarm spec, Decisions 1, 11 and 12): who sees whom, who decides when, and how every flier
/// is moved. The guns here hardly scratch, so a fight ends by its bots going home or by the work limit (<see cref="FightTests"/>
/// has those in which somebody falls).
/// </summary>
public class SwarmRunTests
{
    private static readonly FieldPoint Ship = SwarmVessel.Swarm.Ship;

    /// <summary>
    /// Chooses again every tick among the drones no nearer than 100 m, and goes home when there is none: the one way a program
    /// has, with today's words, to break a fight off by how near it has come.
    /// </summary>
    private static readonly FacilityProgram KeepOff = SwarmVessel.Program(SwarmVessel.Rule(
        "Keep off", new ReturnToCraft(), SwarmVessel.Circling,
        new SetTarget(SwarmVessel.Enemy, new TargetStage[] { new WhereNumber("distance", Comparison.GreaterOrEqual, 100_000), SwarmVessel.Nearest })));

    private static readonly FieldRules Mixed = SwarmVessel.Mixed;

    private static readonly FieldRock[] OneRock = { FieldVessel.RockAt(100, 3_200) };

    private static FieldRun Fly(ContentCatalog catalog, FieldPoint[] drones, params FacilityProgram[] programs) =>
        Fly(SwarmVessel.Field, Array.Empty<FieldRock>(), catalog, drones, programs);

    private static FieldRun Fly(
        FieldRules rules, IReadOnlyList<FieldRock> rocks, ContentCatalog catalog, FieldPoint[] drones, params FacilityProgram[] programs) =>
        FieldRun.Of(rules, rocks, FieldVessel.MatterMix, 8_000_000, Crew(programs), catalog, drones);

    private static CrewMember[] Crew(params FacilityProgram[] programs) =>
        programs.Select(p => new CrewMember(SwarmVessel.FighterBuild, p)).ToArray();

    private static ContentCatalog Catalog(IReadOnlyList<ProgramRule>? guard = null) => SwarmVessel.Builder(guard).Catalog();

    /// <summary>Trips unlike one another, for what has to be so of any: grown swarms, one bot and two, and programs that come and go.</summary>
    private static IEnumerable<FieldRun> Trips()
    {
        var catalog = Catalog();
        for (var seed = 1UL; seed <= 5; seed++)
        {
            var drones = SwarmVessel.Swarm.Grow(seed).ToArray();
            yield return Fly(catalog, drones, Fights.Attack);
            yield return Fly(catalog, drones, KeepOff, Fights.Attack);
            yield return Fly(catalog, drones, KeepOff, KeepOff);
        }
    }

    [Test]
    public void AFighter_FliesOutAndCirclesItsDrone_AtItsWeaponsRange()
    {
        var run = Fly(Catalog(Fights.Idle), Fights.OneDrone, Fights.Attack);

        var fight = run.Bots[0][0];
        Assert.That((fight.Kind, fight.Start, fight.Rock), Is.EqualTo((LegKind.Engage, 0L, 1)), "it flies out as it will fight, on one leg");
        var settled = run.BotPath(0).Skip(100).Take((int)fight.End - 100).ToList();
        Assert.That(settled.Select(f => f.At.DistanceTo(Ship)), Is.All.InRange(SwarmVessel.BestRange * 99 / 100, SwarmVessel.BestRange * 101 / 100));
        Assert.That(settled.Select(f => f.Velocity.Speed), Is.All.GreaterThan(0));
    }

    [Test]
    public void ADrone_Patrols_UntilABotIsInsideTheRing()
    {
        var run = Fly(Catalog(), Fights.OneDrone, Fights.Attack);

        var path = run.BotPath(0);
        var seen = Enumerable.Range(0, path.Count).First(t => SwarmVessel.Swarm.Guards(path[t].At));
        Assert.That(seen, Is.GreaterThan(0));
        Assert.That(Fights.Kinds(run.Drones[0]).Take(2), Is.EqualTo(new[] { LegKind.Patrol, LegKind.Engage }));
        Assert.That(run.Drones[0][1].Start, Is.EqualTo(seen));
        Assert.That(run.Drones[0][1].Rock, Is.EqualTo(1), "the bot, by its place in the crew");
    }

    /// <summary>
    /// A drone with nobody to fight circles the ship as far out as it was grown, and is never at rest from its first tick on: one that stood
    /// there would be a thing to shoot at and no guard.
    /// </summary>
    [Test]
    public void ADroneWithNobodyToFight_CirclesTheShip_AsFarOutAsItWasGrown()
    {
        var drones = new FieldPoint[] { new(250_000, 40_000), new(222_000, -10_000) };
        var run = Fly(Catalog(new[] { SwarmVessel.Rule("Home", new ReturnToCraft()) }), drones, Fights.Attack);

        for (var drone = 0; drone < drones.Length; drone++)
        {
            var far = SwarmVessel.Swarm.PatrolOf(drones[drone]);
            var path = run.DronePath(drone);
            Assert.That(far, Is.EqualTo(Ship.DistanceTo(drones[drone])));
            Assert.That(Fights.Kinds(run.Drones[drone]), Is.EqualTo(new[] { LegKind.Patrol }));
            Assert.That(path.Skip(1).Select(f => f.Velocity.Speed), Is.All.GreaterThan(0));
            Assert.That(path.Skip(50).Select(f => f.At.DistanceTo(Ship)), Is.All.InRange(far * 95 / 100, far * 105 / 100));
            Assert.That(path.Skip(50).Any(f => f.At.X > Ship.X) && path.Skip(50).Any(f => f.At.X < Ship.X), Is.True, "all the way round");
        }
    }

    /// <summary>The thrust a drawing is given is the push that was flown: with what the drag left, it is the velocity the flier went on with.</summary>
    [Test]
    public void AFliersThrust_IsNoMoreThanItsThrusterGives_AndIsAllOfItOnACircle()
    {
        foreach (var run in Trips())
        {
            for (var tick = 0; tick < run.WorkTicks; tick++)
            {
                for (var bot = 0; bot < run.Bots.Count; bot++)
                {
                    Check(run.BotThrust(bot, tick), Fights.LegAt(run.Bots[bot], tick), SwarmVessel.Acceleration, SwarmVessel.BestRange);
                }

                for (var drone = 0; drone < run.Drones.Count; drone++)
                {
                    Check(run.DroneThrust(drone, tick), Fights.LegAt(run.Drones[drone], tick), SwarmVessel.Swarm.Drone.Acceleration, SwarmVessel.Swarm.Near);
                }
            }

            Assert.That(run.BotThrust(0, (int)run.WorkTicks), Is.EqualTo(default(FieldVelocity)), "nothing is flown after the last tick");
        }

        static void Check(FieldVelocity thrust, BotLeg leg, long acceleration, long range)
        {
            Assert.That(thrust.Speed, Is.LessThanOrEqualTo(acceleration + 3));
            if (leg.Kind is LegKind.Engage or LegKind.Patrol && range > acceleration)
            {
                Assert.That(thrust.Speed, Is.GreaterThanOrEqualTo(acceleration * 98 / 100), "the thrusters of a circling flier are at full");
            }
        }
    }

    [Test]
    public void ADrone_LosesATargetThatLeavesTheRing_AndPatrolsAgain()
    {
        // The bot comes to a hundred metres of the drone and turns back, so the drone has it for a while and loses it.
        var run = Fly(Catalog(), Fights.OneDrone, KeepOff);

        Assert.That(Fights.Kinds(run.Drones[0]).Take(3), Is.EqualTo(new[] { LegKind.Patrol, LegKind.Engage, LegKind.Patrol }));
        var chase = run.Drones[0][1];
        Assert.That(SwarmVessel.Swarm.Guards(run.BotPath(0)[(int)chase.End].At), Is.False);
        Assert.That(SwarmVessel.Swarm.Guards(run.BotPath(0)[(int)chase.End - 1].At), Is.True);
    }

    [Test]
    public void NoDrone_IsEngagedWithABotOutsideTheRing_ThatHasNoDroneInItsReach()
    {
        foreach (var run in Trips())
        {
            foreach (var fight in run.Drones.SelectMany(l => l).Where(l => l.Kind == LegKind.Engage))
            {
                for (var tick = fight.Start; tick < fight.End; tick++)
                {
                    var bot = run.BotPath(fight.Rock - 1)[(int)tick];
                    var shootsAt = Fights.LegAt(run.Bots[fight.Rock - 1], (int)tick) is { Kind: LegKind.Engage } leg ? leg.Rock : 0;
                    Assert.That(
                        SwarmVessel.Swarm.Guards(bot.At) || (shootsAt > 0 && bot.At.DistanceTo(run.DronePath(shootsAt - 1)[(int)tick].At) <= 2 * SwarmVessel.BestRange),
                        Is.True);
                }
            }
        }
    }

    /// <summary>
    /// Each drops its target and chooses again every tick, a free bot before a taken one. With both bots seen they always
    /// have one each; were the bots' own locks counted, or no lock at all, both would be on the nearer.
    /// </summary>
    [Test]
    public void EveryDrone_RunsTheOneProgram_AndLocksAreItsOwnCrews()
    {
        var spread = SwarmVessel.Rule("Spread", new ReturnToCraft(),
            new SetTarget(SwarmVessel.Enemy, new[] { new SortBy("locks", SortOrder.Low), SwarmVessel.Nearest }));
        var run = Fly(Catalog(new[] { spread }), new[] { new FieldPoint(250_000, -20_000), new FieldPoint(250_000, 20_000) }, Fights.Attack, Fights.Attack);

        var both = Fights.TicksAllAreSeen(run);
        Assert.That(both, Is.Not.Empty);
        foreach (var tick in both)
        {
            Assert.That(run.Drones.Select(d => Fights.LegAt(d, tick).Rock), Is.EquivalentTo(new[] { 1, 2 }), $"tick {tick}");
        }
    }

    /// <summary>
    /// Every tick of every flier worked out again, from the paths and the legs alone, and exactly. A flier stepped from where
    /// another had already gone differs by that other's tick.
    /// </summary>
    [Test]
    public void BothCrews_AreSteppedFromTheStartOfTheTick()
    {
        foreach (var run in Trips())
        {
            for (var tick = 0; tick < run.WorkTicks; tick++)
            {
                for (var bot = 0; bot < run.Bots.Count; bot++)
                {
                    Assert.That(run.BotPath(bot)[tick + 1], Is.EqualTo(Step(
                        run.BotPath(bot)[tick], run.BotPath(bot)[0].At, Fights.LegAt(run.Bots[bot], tick), n => run.DronePath(n)[tick], SwarmVessel.Acceleration, SwarmVessel.BestRange)));
                }

                for (var drone = 0; drone < run.Drones.Count; drone++)
                {
                    Assert.That(run.DronePath(drone)[tick + 1], Is.EqualTo(Step(
                        run.DronePath(drone)[tick], run.DronePath(drone)[0].At, Fights.LegAt(run.Drones[drone], tick), n => run.BotPath(n)[tick],
                        SwarmVessel.Swarm.Drone.Acceleration, SwarmVessel.Swarm.Drone.Weapon.BestRange)));
                }
            }
        }

        static Flier Step(Flier flier, FieldPoint home, BotLeg leg, Func<int, Flier> enemy, long acceleration, long range)
        {
            var top = Steering.TopSpeed(acceleration, SwarmVessel.Swarm.SprintTicks);
            return leg.Kind switch
            {
                LegKind.Engage => Steering.Circle(flier, enemy(leg.Rock - 1).At, enemy(leg.Rock - 1).Velocity, range, acceleration, top),
                LegKind.Patrol => Steering.Circle(flier, Ship, default, SwarmVessel.Swarm.PatrolOf(home), acceleration, top),
                // With no rocks every flight is one home. A leg cut short by the end of the trip ends where the flier had got to.
                LegKind.Fly => Steering.Reach(flier, home, acceleration, top),
                LegKind.Hover => Steering.Reach(flier, flier.At, acceleration, top),
                _ => flier,
            };
        }
    }

    /// <summary>The legs say where each began and ended, and the path says it too: one tick apart, they would draw a jump.</summary>
    [Test]
    public void EveryLeg_BeginsAndEndsOnThePath_AndLegsLeaveNoGap()
    {
        foreach (var run in Trips())
        {
            var fliers = run.Bots.Select((legs, i) => (legs, run.BotPath(i))).Concat(run.Drones.Select((legs, i) => (legs, run.DronePath(i))));
            foreach (var (legs, path) in fliers)
            {
                Assert.That(path, Has.Count.EqualTo(run.WorkTicks + 1));
                Assert.That(legs[0].Start, Is.Zero);
                Assert.That(legs[^1].End, Is.EqualTo(run.WorkTicks));
                Assert.That(legs.Zip(legs.Skip(1)).All(p => p.First.End == p.Second.Start), Is.True);
                Assert.That(legs.Select(l => (l.From, l.To)), Is.EqualTo(legs.Select(l => (path[(int)l.Start].At, path[(int)l.End].At))));
            }
        }
    }

    [Test]
    public void AnEngagedBot_RunsItsProgramEveryTick()
    {
        var run = Fly(Catalog(Fights.Idle), Fights.OneDrone, KeepOff);

        var fight = run.Bots[0][0];
        var gaps = run.BotPath(0).Select(f => f.At.DistanceTo(Ship)).ToList();
        Assert.That(fight.Kind, Is.EqualTo(LegKind.Engage), "one leg, though its target was dropped and picked again on every tick of it");
        Assert.That(gaps.Take((int)fight.End), Is.All.GreaterThanOrEqualTo(100_000));
        Assert.That(gaps[(int)fight.End], Is.LessThan(100_000), "the first tick it could know");
        Assert.That(run.Bots[0][1].Kind, Is.EqualTo(LegKind.Fly));
    }

    /// <summary>
    /// A flight home is flown to its end, as every flight is. On the way there is again a drone far enough off for the program,
    /// so a bot that was asked would turn round.
    /// </summary>
    [Test]
    public void ABotGoingHome_IsNotAskedAgain_UntilItDocks()
    {
        var run = Fly(Catalog(Fights.Idle), Fights.OneDrone, KeepOff);

        var home = run.Bots[0][1];
        Assert.That((home.Rock, home.To), Is.EqualTo((0, new FieldPoint(0, 0))));
        Assert.That(run.BotPath(0)[(int)home.End].IsAtRestAt(home.To), Is.True);
        Assert.That(run.BotPath(0).Skip((int)home.Start + 1).Take((int)(home.End - home.Start) - 1).Count(f => f.At.DistanceTo(Ship) >= 100_000), Is.GreaterThan(5));
        Assert.That(run.Bots[0][2].Kind, Is.EqualTo(LegKind.Engage), "and it goes out again");
    }

    [Test]
    public void ABotThatTurnsForHome_KeepsItsVelocity()
    {
        var run = Fly(Catalog(Fights.Idle), Fights.OneDrone, KeepOff);

        var turn = (int)run.Bots[0][1].Start;
        var (before, after) = (run.BotPath(0)[turn].Velocity, run.BotPath(0)[turn + 1].Velocity);
        Assert.That(before.Speed, Is.GreaterThan(SwarmVessel.Acceleration));
        Assert.That(new FieldVelocity(after.X - before.X, after.Y - before.Y).Speed, Is.LessThanOrEqualTo(SwarmVessel.Acceleration));
    }

    [Test]
    public void ACrewThatNeverReturns_IsRecalledAtTheLimit_AndDocks()
    {
        var run = Fly(Catalog(), Fights.OneDrone, Fights.Attack, Fights.Attack);

        Assert.That(run.WorkTicks, Is.GreaterThan(SwarmVessel.Field.WorkLimit));
        Assert.That(run.Report, Is.EqualTo(new[] { new RunNote(RunNoteKind.WorkLimit) }), "a drone nobody shot down left nothing to be short of");
        Assert.That((run.Landed, run.Hold), Is.EqualTo((0L, 200_000L)));
        for (var bot = 0; bot < 2; bot++)
        {
            Assert.That(run.Bots[bot].First(l => l.Kind == LegKind.Fly).Start, Is.EqualTo(SwarmVessel.Field.WorkLimit));
            Assert.That(run.BotPath(bot)[^1].IsAtRestAt(FieldRun.Dock(bot + 1)), Is.True);
        }
    }

    [Test]
    public void ACrewWhoseProgramsNeverSendItOut_IsATripOfNoTime()
    {
        var run = Fly(Catalog(), Fights.OneDrone, SwarmVessel.Program(SwarmVessel.Rule("Home", new ReturnToCraft())));

        Assert.That(run.WorkTicks, Is.Zero);
        Assert.That(run.Report.Select(n => n.Kind), Is.EqualTo(new[] { RunNoteKind.KeptAtCraft }));
        Assert.That(run.DronePlace(0, 0), Is.EqualTo(Ship));
    }

    /// <summary>
    /// Nothing tells it to go home, so it stands where it lost its target. It had a velocity, and a flier with nothing to do
    /// that kept it would leave the field.
    /// </summary>
    [Test]
    public void ADroneWhoseProgramNeverReturns_ComesToAStand()
    {
        var run = Fly(Catalog(new[] { SwarmVessel.Attack }), Fights.OneDrone, KeepOff);

        var stand = run.Drones[0][2];
        Assert.That((stand.Kind, stand.Rock), Is.EqualTo((LegKind.Hover, BotLeg.OpenSpace)));
        Assert.That(run.DronePath(0)[(int)stand.Start].Velocity.Speed, Is.GreaterThan(0));
        Assert.That(run.DronePath(0)[(int)stand.Start + 10].Velocity, Is.EqualTo(default(FieldVelocity)));
        Assert.That(run.DronePath(0)[(int)stand.Start + 10], Is.EqualTo(run.DronePath(0)[(int)stand.Start + 11]));
    }

    [Test]
    public void ABotTooWeakToBeSteered_StaysAboard()
    {
        var weak = SwarmVessel.Builder(acceleration: FieldRules.LeastAcceleration - 1).Catalog();
        var run = Fly(weak, Fights.OneDrone, Fights.Attack);

        Assert.That(run.WorkTicks, Is.Zero);
        Assert.That(run.Report.Select(n => (n.Kind, n.Lack)), Is.EqualTo(new[] { (RunNoteKind.StayedAboard, BotLack.CannotFly) }));

        var least = SwarmVessel.Builder(acceleration: FieldRules.LeastAcceleration).Catalog();
        Assert.That(Fly(least, Fights.OneDrone, Fights.Attack).Bots[0][0].Kind, Is.EqualTo(LegKind.Engage));
    }

    /// <summary>A hold is what a miner cannot do without, and a fighter's whole volume may be weapon and thruster.</summary>
    [Test]
    public void AFighterWithNoHold_FliesAllTheSame()
    {
        var catalog = Catalog();
        var reading = BotReading.Of(catalog, SwarmVessel.FighterBuild);

        Assert.That(reading.Hold, Is.Zero);
        Assert.That((reading.Lack(atField: true), reading.Lack(SwarmVessel.Field), reading.Lack(FieldVessel.Field)),
            Is.EqualTo((BotLack.NoHold, BotLack.None, BotLack.NoHold)));

        // And its program may ask how full it is, which is not at all, and no sum over a hold of nothing.
        var asks = SwarmVessel.Program(SwarmVessel.Rule("Full", Tests.Programs.SpecPrograms.If(
            new CargoFillIs(Comparison.LessOrEqual, 0), new RuleStep[] { SwarmVessel.Attack.Body[0] })));
        Assert.That(Fly(catalog, Fights.OneDrone, asks).Bots[0][0].Kind, Is.EqualTo(LegKind.Engage));
    }

    [Test]
    public void ABotsPlace_IsItsPathsAtEveryTick_AndBetweenThemAtEveryMilliTick()
    {
        var run = Fly(Catalog(), Fights.OneDrone, Fights.Attack);

        for (var tick = 0; tick < run.WorkTicks; tick++)
        {
            Assert.That(run.Place(0, tick * 1000), Is.EqualTo(run.BotPath(0)[tick].At));
            Assert.That(run.DronePlace(0, tick * 1000), Is.EqualTo(run.DronePath(0)[tick].At));
        }

        for (var milliTick = 60_000; milliTick < 61_000; milliTick += 7)
        {
            Assert.That(run.Place(0, milliTick), Is.EqualTo(Steering.Between(run.BotPath(0)[60], run.BotPath(0)[61], milliTick - 60_000)));
            Assert.That(run.DronePlace(0, milliTick), Is.EqualTo(Steering.Between(run.DronePath(0)[60], run.DronePath(0)[61], milliTick - 60_000)));
        }

        Assert.That((run.Place(0, -5), run.DronePlace(0, -5)), Is.EqualTo((run.BotPath(0)[0].At, run.DronePath(0)[0].At)));
        Assert.That(
            (run.Place(0, long.MaxValue), run.DronePlace(0, run.WorkTicks * 1000 + 1)), Is.EqualTo((run.BotPath(0)[^1].At, run.DronePath(0)[^1].At)));
    }

    /// <summary>One field with both, one bot for each. The rocks fill the hold, and that recalls the crew.</summary>
    [Test]
    public void ABot_CutsRocksInAFieldWithASwarm()
    {
        var catalog = SwarmVessel.Builder(carries: 1_600_000, cutsPerTick: 200_000).Catalog();
        var mines = SwarmVessel.Program(
            FieldVessel.SpreadOut[0], FieldRunTests.Find(new SortBy("locks", SortOrder.Low), SwarmVessel.Nearest));

        var run = Fly(Mixed, OneRock, catalog, Fights.OneDrone, mines, Fights.Attack);

        Assert.That(Fights.Kinds(run.Bots[0]).Take(4), Is.EqualTo(new[] { LegKind.Fly, LegKind.Cut, LegKind.Fly, LegKind.Unload }));
        Assert.That(run.LandedBy(0), Is.EqualTo(3_200_000));
        Assert.That(run.Left(1, run.WorkTicks * 1000), Is.Zero);
        Assert.That(run.Bots[1][0].Kind, Is.EqualTo(LegKind.Engage));
        Assert.That(run.WorkTicks, Is.GreaterThan(Mixed.WorkLimit), "the rocks are gone and the drone is not, so nothing is cleared");

        var small = FieldRun.Of(Mixed, OneRock, FieldVessel.MatterMix, 1_600_000, Crew(mines, Fights.Attack), catalog, Fights.OneDrone);
        Assert.That(small.Report[^1].Kind, Is.EqualTo(RunNoteKind.HoldFull));
        Assert.That(small.WorkTicks, Is.LessThan(Mixed.WorkLimit));
    }

    private static ContentCatalog Miners(long carries = 1_600_000) => SwarmVessel.Builder(Fights.Idle, carries: carries, cutsPerTick: 200_000).Catalog();

    /// <summary>
    /// To a rock, off to a drone, and back to the same rock. In between it is at no rock, and one that still believed itself at
    /// the first would begin to cut it from wherever it was.
    /// </summary>
    [Test]
    public void ABotThatLeavesARockToFight_FliesBackToIt()
    {
        var program = SwarmVessel.Program(SwarmVessel.Rule("Both", new Branch(
            new FactHolds(Fact.AtCraft),
            new RuleStep[] { new SetTarget(Mixed.Kind, new[] { SwarmVessel.Nearest }) },
            new RuleStep[]
            {
                new ReturnToCraft(),
                new SetTarget(SwarmVessel.Enemy, new TargetStage[] { new WhereNumber("distance", Comparison.GreaterOrEqual, 140_000), SwarmVessel.Nearest }),
                new SetTarget(Mixed.Kind, new[] { SwarmVessel.Nearest }),
            })));

        var run = Fly(Mixed, OneRock, Miners(), Fights.OneDrone, program);

        Assert.That(Fights.Kinds(run.Bots[0]).Take(4), Is.EqualTo(new[] { LegKind.Fly, LegKind.Engage, LegKind.Fly, LegKind.Cut }));
        Assert.That(run.Bots[0][3].From.DistanceTo(OneRock[0].At), Is.InRange(Mixed.Stand - 1, Mixed.Stand));
    }

    /// <summary>The rock and the drone are both number 1, and it is the rock nobody went for.</summary>
    [Test]
    public void ADroneFought_IsNoRockTargeted()
    {
        var run = Fly(Mixed, OneRock, Miners(), Fights.OneDrone, Fights.Attack);

        Assert.That(run.Report.Single(n => n.Kind == RunNoteKind.Short).Untargeted, Is.EqualTo(new[] { 1 }));
    }

    /// <summary>
    /// It took the farther drone, number 1, and beside it the other is the farther: let go of, it would turn round. Rock 1 is
    /// cut out by the other bot in the middle of the fight, and is no reason to.
    /// </summary>
    [Test]
    public void ADroneIsHeld_WhenTheRockOfItsNumberIsGone()
    {
        var far = SwarmVessel.Program(SwarmVessel.Rule(
            "Far", SwarmVessel.IfNoTarget(new SetTarget(SwarmVessel.Enemy, new[] { new SortBy("distance", SortOrder.High) }))));
        var mines = SwarmVessel.Program(FieldVessel.SpreadOut.ToArray());

        var run = Fly(Mixed, OneRock, Miners(), new[] { new FieldPoint(300_000, 0), new FieldPoint(220_000, 0) }, mines, far);

        Assert.That(run.GoneAt(1), Is.LessThan(Mixed.WorkLimit), "fixture: the rock was never cut out");
        Assert.That(run.Bots[1].Where(l => l.Kind == LegKind.Engage).Select(l => (l.Rock, l.End)), Is.EqualTo(new[] { (1, Mixed.WorkLimit) }));
    }

    /// <summary>Flown to, it would be a rock the bot stands at to the work limit, taking nothing and keeping others off by its lock.</summary>
    [Test]
    public void ABotWithNoHold_IsOfferedNoRock()
    {
        var run = Fly(Mixed, OneRock, Miners(carries: 0), Fights.OneDrone, SwarmVessel.Program(FieldVessel.SpreadOut.ToArray()));

        Assert.That(run.WorkTicks, Is.Zero);
        Assert.That(run.Report[0].Kind, Is.EqualTo(RunNoteKind.NeverMatchedAnything));
    }

    /// <summary>A bot is known to a drone by its place in the crew. Known by its bay, one alone in bay 2 would be a second bot that is not there.</summary>
    [Test]
    public void ABotAloneInBayTwo_IsFoughtAndDocksThere()
    {
        var crew = new[] { new CrewMember(SwarmVessel.FighterBuild, Fights.Attack, Bay: 2) };
        var run = FieldRun.Of(SwarmVessel.Field, Array.Empty<FieldRock>(), FieldVessel.MatterMix, 8_000_000, crew, Catalog(), Fights.OneDrone);

        Assert.That((run.Drones[0][1].Kind, run.Drones[0][1].Rock), Is.EqualTo((LegKind.Engage, 1)));
        Assert.That(run.BotPath(0)[^1].IsAtRestAt(FieldRun.Dock(2)), Is.True);
    }

    [Test]
    public void ASwarmTrip_IsTheSameTrip_FlownAgain_AndTraced()
    {
        var drones = SwarmVessel.Swarm.Grow(3).ToArray();
        var run = Fly(Catalog(), drones, KeepOff, Fights.Attack);
        var trace = FieldTrace.Of(
            SwarmVessel.Field, Array.Empty<FieldRock>(), FieldVessel.MatterMix, 8_000_000, Crew(KeepOff, Fights.Attack), Catalog(), drones);

        Assert.That(Fly(Catalog(), drones, KeepOff, Fights.Attack), Is.EqualTo(run));
        Assert.That(trace.Run, Is.EqualTo(run));
        Assert.That(trace.Bots, Has.Count.EqualTo(2), "the crew's, and no drone's");
        Assert.That(trace.Bots[1].Select(e => e.Cause), Is.EqualTo(new[] { TraceCause.Picked, TraceCause.Kept, TraceCause.Recalled }));
        Assert.That(trace.Bots[1][0].Rock, Is.EqualTo(run.Bots[1][0].Rock));
    }

    [Test]
    public void TwoRuns_AreUnequal_WhereOnlyADroneDiffers()
    {
        var home = SwarmVessel.Program(SwarmVessel.Rule("Home", new ReturnToCraft()));

        Assert.That(Fly(Catalog(), Fights.OneDrone, home), Is.EqualTo(Fly(Catalog(), Fights.OneDrone, home)));
        Assert.That(Fly(Catalog(), new[] { new FieldPoint(250_001, 0) }, home), Is.Not.EqualTo(Fly(Catalog(), Fights.OneDrone, home)));
    }

    [Test]
    public void ACrewOfNobody_LeavesTheDronesAtHome()
    {
        var run = Fly(Catalog(), Fights.OneDrone);

        Assert.That((run.WorkTicks, run.Bots.Count, run.Drones.Count), Is.EqualTo((0L, 0, 1)));
        Assert.That(run.DronePlace(0, 500), Is.EqualTo(Ship));
    }

    [Test]
    public void AMiningRun_KeepsNoPaths_AndNoDrones()
    {
        var run = FieldRun.Of(
            FieldVessel.Field, new[] { FieldVessel.RockAt(100, 1_600) }, FieldVessel.MatterMix, 8_000_000,
            new[] { new CrewMember(FieldVessel.MinerBuild, Tests.Programs.SpecPrograms.NearestRock) }, FieldRunTests.Catalog);

        Assert.That(run.Drones, Is.Empty);
        Assert.That(run.BotPath(0), Is.Empty);
        Assert.That(run.Landed, Is.Positive);
    }

    [Test]
    public void AFieldAndItsDrones_ComeTogetherOrNotAtAll()
    {
        Assert.Throws<ArgumentException>(() => { Fly(SwarmVessel.Field, Array.Empty<FieldRock>(), Catalog(), null!, Fights.Attack); });
        Assert.Throws<ArgumentException>(() => { Fly(FieldVessel.Field, new[] { FieldVessel.RockAt(100, 1_600) }, Catalog(), Fights.OneDrone, Fights.Attack); });
    }

    /// <summary>
    /// The widest field, the largest swarm, the longest work, and fliers of the least and the most thrust, at the shortest and
    /// the longest range. Every sum of <see cref="Steering"/>'s is checked, and one that threw would stop the game at a launch
    /// the loader had let through.
    /// </summary>
    [Test]
    public void TheLargestSwarm_AndTheLongestWork_ThrowNothing(
        [Values(FieldRules.LeastAcceleration, FieldRules.LongestDistance)] long acceleration,
        [Values(FieldRules.LeastAcceleration, FieldRules.LongestDistance)] long droneAcceleration,
        [Values(1, FieldRules.LongestDistance)] long range,
        [Values(1, FieldRules.LongestTicks)] long sprint)
    {
        var widest = new SwarmRules(
            SwarmVessel.Enemy, SwarmVessel.Guard, FieldRules.LongestDistance, FieldRules.LongestDistance - 1, SwarmRules.MostDrones,
            SwarmRules.MostDrones, Near: 1, Far: FieldRules.LongestDistance - 1, sprint,
            SwarmVessel.Scrap, FieldRules.LargestLoad, new DroneDefinition(droneAcceleration, SwarmVessel.Weapon(range), SwarmVessel.Tough, Scrap: 1_000));
        var rules = FieldRules.WithoutRocks(FieldRules.LongestTicks, FieldRules.LongestWork, widest);
        var catalog = SwarmVessel.Builder(acceleration: acceleration, bestRange: range).Catalog();

        var run = Fly(rules, Array.Empty<FieldRock>(), catalog, widest.Grow(1).ToArray(), Fights.Attack, KeepOff);

        Assert.That(run.WorkTicks, Is.GreaterThanOrEqualTo(FieldRules.LongestWork));
        Assert.That(run.BotPath(0)[^1].IsAtRestAt(FieldRun.Dock(1)), Is.True);
    }
}
