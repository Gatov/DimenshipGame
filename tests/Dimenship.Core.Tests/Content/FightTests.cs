using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>Two crews that shoot (drone swarm spec, Decisions 3 to 5): when a gun fires, what lands, and what a flier that is down is.</summary>
public class FightTests
{
    private static IReadOnlyList<Flier> Path(FieldRun run, bool drone, int number) => drone ? run.DronePath(number - 1) : run.BotPath(number - 1);

    [TestCase(4)]
    [TestCase(7)]
    public void AWeapon_FiresEverySoManyTicks_WhileItsTargetIsInRange(int ticks)
    {
        var fight = new Fights { Guard = Fights.Idle, DroneStrength = SwarmVessel.Tough, BotGun = Fights.Gun(100, ticks: ticks) };
        var run = fight.Fly((Fights.Bare, Fights.Attack));

        var first = Enumerable.Range(0, (int)run.WorkTicks).First(t => run.BotPath(0)[t].At.DistanceTo(SwarmVessel.Swarm.Ship) <= fight.BotGun.FarRange);
        var expected = Enumerable.Range(0, (int)run.WorkTicks).Where(t => t >= first && t < fight.WorkLimit && (t - first) % ticks == 0).Select(t => (long)t);
        Assert.That(run.Shots.Select(s => s.At), Is.EqualTo(expected), "from the first tick it reaches, to the recall");
        Assert.That(run.Shots.Select(s => (s.ByDrone, s.Shooter, s.Target)), Is.All.EqualTo((false, 1, 1)));
    }

    /// <summary>
    /// Worked out again from the paths. A shot reckoned after somebody had moved, or against whoever a flier turned to later,
    /// comes to another number.
    /// </summary>
    [Test]
    public void EveryShot_IsWhatTheWeaponSays_FromTheStartOfItsTick()
    {
        var fight = new Fights { BotGun = SwarmVessel.Weapon(60_000, 1_000), DroneGun = SwarmVessel.Weapon(40_000, 1_000), BotStrength = 20_000, DroneStrength = 9_000 };
        var partly = 0;
        for (var seed = 1UL; seed <= 4; seed++)
        {
            var run = new Fights
            {
                BotGun = fight.BotGun, DroneGun = fight.DroneGun, BotStrength = fight.BotStrength, DroneStrength = fight.DroneStrength,
                Drones = SwarmVessel.Swarm.Grow(seed).ToArray(),
            }.Fly((Fights.Plated, Fights.Attack), (Fights.Bare, Fights.Attack));

            Assert.That(run.Shots, Is.Not.Empty);
            foreach (var shot in run.Shots)
            {
                var gun = shot.ByDrone ? fight.DroneGun : fight.BotGun;
                var hit = gun.Hit(Path(run, shot.ByDrone, shot.Shooter)[(int)shot.At], Path(run, !shot.ByDrone, shot.Target)[(int)shot.At]);
                Assert.That(shot.Damage, Is.EqualTo(hit), $"seed {seed}, {shot}");
                partly += hit > 0 && hit < gun.Damage ? 1 : 0;
                var legs = shot.ByDrone ? run.Drones[shot.Shooter - 1] : run.Bots[shot.Shooter - 1];
                Assert.That(legs.Any(l => l.Kind == LegKind.Engage && l.Rock == shot.Target && l.Start <= shot.At && shot.At < l.End), Is.True);
            }
        }

        Assert.That(partly, Is.GreaterThan(10), "fixture: every shot was whole");
    }

    /// <summary>
    /// The drone turns to the bot at the ring, well before either reaches, so both open fire on one tick with one gun and hit
    /// each other alike. Were either's shots landed first, one of the two would be left standing.
    /// </summary>
    [Test]
    public void NeitherCrew_GainsFromTheOrder()
    {
        var run = Fights.Even.Fly((Fights.Plated, Fights.Attack));

        Assert.That(run.Shots.Where(s => s.ByDrone).Select(s => (s.At, s.Damage)), Is.EqualTo(run.Shots.Where(s => !s.ByDrone).Select(s => (s.At, s.Damage))));
        Assert.That(run.Outcomes[0].DownAt, Is.Not.Null.And.EqualTo(run.DroneDownAt(0)));
        Assert.That(run.Shots[^1].At, Is.EqualTo(run.DroneDownAt(0) - 1), "each fired its last on the tick it was shot down");
    }

    [Test]
    public void AFlierThatIsDown_StaysWhereItFell_AndIsNobodysTarget()
    {
        var run = new Fights { BotStrength = 300, Drones = new[] { SwarmVessel.Swarm.Ship, new FieldPoint(250_000, 30_000) }, DroneStrength = 600 }
            .Fly((Fights.Bare, Fights.Attack), (Fights.Plated, Fights.Attack));

        var fallen = run.Outcomes.Select((o, i) => (run.BotPath(i), run.Bots[i], DownAt: o.DownAt, Drone: false, Number: i + 1))
            .Concat(run.Drones.Select((legs, i) => (run.DronePath(i), legs, DownAt: run.DroneDownAt(i), Drone: true, Number: i + 1)))
            .Where(f => f.DownAt is not null).ToList();
        Assert.That(fallen.Count(f => !f.Drone && f.DownAt < run.WorkTicks), Is.GreaterThan(0), "fixture: no bot fell in time");
        Assert.That(fallen.Count(f => f.Drone && f.DownAt < run.WorkTicks), Is.GreaterThan(0), "fixture: no drone fell in time");
        foreach (var (path, legs, downAt, drone, number) in fallen)
        {
            var fell = (int)downAt!.Value;
            Assert.That(path.Skip(fell), Is.All.EqualTo(Flier.AtRest(path[fell].At)));
            Assert.That(path[fell].At, Is.Not.EqualTo(path[fell - 1].At), "it flew out the tick it was hit on");
            if (fell < run.WorkTicks)
            {
                Assert.That((legs[^1].Kind, legs[^1].Start, legs[^1].End, legs[^1].Rock), Is.EqualTo((LegKind.Down, (long)fell, run.WorkTicks, BotLeg.OpenSpace)));
            }

            Assert.That(run.Shots.Where(s => s.ByDrone == drone && s.Shooter == number).Select(s => s.At), Is.All.LessThan(fell), "it fires no more");
            Assert.That(run.Shots.Where(s => s.ByDrone != drone && s.Target == number).Select(s => s.At), Is.All.LessThan(fell), "nor is it fired at");
            Assert.That(
                (drone ? run.Bots : run.Drones).SelectMany(l => l).Where(l => l.Kind == LegKind.Engage && l.Rock == number).Select(l => l.End),
                Is.All.LessThanOrEqualTo(fell));
        }
    }

    [Test]
    public void ABrokenWeapon_FiresNothing()
    {
        var run = new Fights { DroneStrength = SwarmVessel.Tough, BotStrength = SwarmVessel.Tough }
            .Fly((Fights.Bare.With("tool", Fights.FragileGun), Fights.Attack));

        var hit = run.Shots.First(s => s.ByDrone && s.Damage > 0).At;
        Assert.That(run.Outcomes[0].Broken, Is.EqualTo(new[] { new BrokenPart("tool", SocketKind.Tool) }));
        Assert.That(run.Shots.Where(s => !s.ByDrone).Select(s => s.At), Is.Not.Empty.And.All.LessThanOrEqualTo(hit));
        Assert.That(run.Bots[0][0].End, Is.EqualTo(SwarmVessel.Field.WorkLimit), "a program that does not ask fights on with nothing");
    }

    /// <summary>The fighter's program, tick by tick from the shots: it turns for home on the first tick its armour reads under 30 %.</summary>
    [Test]
    public void ABotRetreats_WhenItsArmourIsLow()
    {
        var run = new Fights { DroneStrength = SwarmVessel.Tough, Armour = 1_000 }.Fly((Fights.Plated, Fights.Fighter));

        var turn = run.Bots[0].First(l => l.Kind == LegKind.Fly).Start;
        Assert.That(1_000 - Fights.Hurt(run, 0, turn), Is.LessThan(300));
        Assert.That(1_000 - Fights.Hurt(run, 0, turn - 1), Is.GreaterThanOrEqualTo(300));
        Assert.That(run.Outcomes[0].DownAt, Is.Null);
        Assert.That(run.WorkTicks, Is.LessThan(SwarmVessel.Field.WorkLimit), "at the craft its armour is as low, so it goes out no more");
    }

    [Test]
    public void ABotWhoseGunBreaks_GoesHome_IfItsProgramAsks()
    {
        var asks = SwarmVessel.Program(SwarmVessel.FighterRules[0] with { Body = SwarmVessel.FighterRules[0].Body.Skip(1).ToArray() }, SwarmVessel.Attack);
        var run = new Fights { DroneStrength = SwarmVessel.Tough, BotStrength = SwarmVessel.Tough }.Fly((Fights.Bare.With("tool", Fights.FragileGun), asks));

        var hit = run.Shots.First(s => s.ByDrone && s.Damage > 0).At;
        Assert.That(run.Bots[0].First(l => l.Kind == LegKind.Fly).Start, Is.EqualTo(hit + 1));
    }

    /// <summary>
    /// Asked every tick, so that the pick is made among both and not held from when one was alone in the ring. The bot that takes
    /// less is in the farther bay, and by distance alone the drone would take the other.
    /// </summary>
    [Test]
    public void TheGuard_PicksOnTheWeakest()
    {
        var pick = ((Branch)SwarmVessel.GuardRules[0].Body[0]).Then[0];
        var run = new Fights
        {
            DroneStrength = SwarmVessel.Tough, BotStrength = SwarmVessel.Tough, Guard = new[] { SwarmVessel.Rule("Guard", new ReturnToCraft(), pick) },
        }.Fly((Fights.Plated, Fights.Attack), (Fights.Bare, Fights.Attack));

        var both = Enumerable.Range(0, (int)run.WorkTicks).Where(t => run.Bots.Select((_, b) => run.BotPath(b)[t].At).All(SwarmVessel.Swarm.Guards)).ToList();
        Assert.That(both.Count(t => run.BotPath(0)[t].At.DistanceTo(run.DronePath(0)[t].At) < run.BotPath(1)[t].At.DistanceTo(run.DronePath(0)[t].At)), Is.GreaterThan(5));
        Assert.That(both.Select(t => run.Drones[0].Single(l => l.Start <= t && t < l.End)).Select(l => (l.Kind, l.Rock)), Is.All.EqualTo((LegKind.Engage, 2)));
    }

    [Test]
    public void AFightingBotWithAFittingOfNoStrength_IsRefused()
    {
        var plain = new FittingId("plain");
        var catalog = new Fights().Builder().Fitting(WorldBuilder.Core(plain, power: 1)).Catalog();
        var crew = new[] { new CrewMember(Fights.Bare.With("power", plain), Fights.Attack) };

        var refused = Assert.Throws<ArgumentException>(() =>
        {
            FieldRun.Of(SwarmVessel.Field, Array.Empty<FieldRock>(), FieldVessel.MatterMix, 0, crew, catalog, Fights.OneDrone);
        });
        Assert.That(refused!.Message, Does.StartWith("The 'plain' in bay 1 has no strength"));
    }

    [Test]
    public void AFight_IsTheSameFight_FlownAgain_AndTraced()
    {
        var fight = new Fights { BotStrength = 300, Drones = SwarmVessel.Swarm.Grow(2).ToArray() };
        var crew = new[] { (Fights.Bare, Fights.Attack), (Fights.Plated, Fights.Fighter) };
        var run = fight.Fly(crew);
        var trace = fight.Trace(crew);

        Assert.That(run.Outcomes[0].DownAt, Is.Not.Null, "fixture: nobody fell");
        Assert.That(fight.Fly(crew), Is.EqualTo(run));
        Assert.That(trace.Run, Is.EqualTo(run));
        Assert.That(new Fights { BotStrength = 300, BotGun = Fights.Gun(101), Drones = fight.Drones }.Fly(crew), Is.Not.EqualTo(run));
    }

    [Test]
    public void ABotThatIsDown_SaysSoInItsTrace_Once()
    {
        var trace = new Fights { BotStrength = 100 }.Trace((Fights.Bare, Fights.Attack), (Fights.Plated, Fights.Attack));

        var down = trace.Run.Outcomes[0].DownAt!.Value;
        Assert.That(down, Is.LessThan(trace.Run.WorkTicks), "fixture: it fell as the trip ended");
        Assert.That((trace.Bots[0][^1].At, trace.Bots[0][^1].Cause), Is.EqualTo((down, TraceCause.Down)));
        Assert.That(trace.Bots[0].Count(e => e.Cause == TraceCause.Down), Is.EqualTo(1));
    }
}
