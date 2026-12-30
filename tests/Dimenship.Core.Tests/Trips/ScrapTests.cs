using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Trips;

/// <summary>What a fallen drone leaves, who loads it, and what lands of it (drone swarm spec, Decision 14).</summary>
public class ScrapTests
{
    private const long Milli = 1000;

    private static readonly SetTarget Nearest = new(SwarmVessel.Scrap, new[] { SwarmVessel.Nearest });

    private static readonly ProgramRule Gather = SwarmVessel.Gather;
    private static readonly ProgramRule Full = SwarmVessel.Full;

    /// <summary>Two drones that stand and are shot, and bots that may carry what one leaves and half as much again.</summary>
    private static readonly Fights Spoils = new()
    {
        Guard = Fights.Idle, Carries = 450_000, Scrap = 300_000, Drones = new[] { new FieldPoint(230_000, 0), new FieldPoint(270_000, 0) },
    };

    [Test]
    public void AFallenDrone_LeavesItsScrapWhereItFell()
    {
        // Two against two with a bot that loads nothing, so that what lies there stays; the drones fly, and fall in flight.
        var run = new Fights { Carries = 450_000, Scrap = 300_000, Armour = SwarmVessel.Tough, Drones = Spoils.Drones, WorkLimit = 200 }
            .Fly((Fights.Plated, Fights.Attack));

        for (var drone = 0; drone < 2; drone++)
        {
            var fell = run.DroneDownAt(drone)!.Value;
            Assert.That(run.DronePlace(drone, fell * Milli), Is.Not.EqualTo(Spoils.Drones[drone]), "fixture: it fell at home");
            Assert.That((run.ScrapLeft(drone, fell * Milli - 1), run.ScrapLeft(drone, fell * Milli)), Is.EqualTo((0L, 300_000L)));
            Assert.That(run.ScrapLeft(drone, run.WorkTicks * Milli), Is.EqualTo(300_000));
        }

        Assert.That((run.Landed, run.Hold), Is.EqualTo((0L, 600_000L)), "the most it could have landed");
    }

    /// <summary>The gun cuts nothing, and the bot loads at the site's rate and stands a bot's width off.</summary>
    [Test]
    public void ABot_LoadsScrapWithNoTool_AndLandsIt()
    {
        var run = Spoils.Fly((Fights.Plated, Fights.Fighter));

        var loads = run.Bots[0].Where(l => l.Kind == LegKind.Load).ToList();
        Assert.That(loads.Select(l => (l.IsScrap, l.End - l.Start, l.CargoAfter - l.CargoBefore)), Is.EqualTo(new[] { (true, 3L, 300_000L), (true, 2L, 150_000L), (true, 2L, 150_000L) }));
        Assert.That(loads.Select(l => l.From.DistanceTo(run.DronePlace(l.Rock - 1, l.Start * Milli))), Is.All.InRange(FieldRules.BotWidth - 1, FieldRules.BotWidth));
        Assert.That((run.Landed, run.LandedBy(0), run.LandedAt(run.WorkTicks * Milli)), Is.EqualTo((600_000L, 600_000L, 600_000L)));
        Assert.That(Fights.Kinds(run.Bots[0]).Count(k => k == LegKind.Unload), Is.EqualTo(2));
        Assert.That(run.WorkTicks, Is.LessThan(SwarmVessel.Field.WorkLimit));
        Assert.That(run.Carried(0, loads[0].Start * Milli + 1_500), Is.EqualTo(150_000), "evenly inside a tick, as a cut is");
        Assert.That(run.ScrapLeft(loads[0].Rock - 1, loads[0].Start * Milli + 1_500), Is.EqualTo(150_000));
    }

    [Test]
    public void TwoBots_ShareOneHeap()
    {
        var run = new Fights { Guard = Fights.Idle, Carries = 450_000, Scrap = 500_000, LoadsPerTick = 10_000 }.Fly((Fights.Plated, Fights.Fighter), (Fights.Plated, Fights.Fighter));

        var loads = run.Bots.Select(legs => legs.First(l => l.Kind == LegKind.Load)).ToList();
        Assert.That(loads.Select(l => l.Rock), Is.All.EqualTo(1));
        Assert.That(Math.Max(loads[0].Start, loads[1].Start), Is.LessThan(Math.Min(loads[0].End, loads[1].End)), "both at once");
        Assert.That(loads[0].From.DistanceTo(loads[1].From), Is.GreaterThanOrEqualTo(FieldRules.BotWidth));
        Assert.That(run.Landed, Is.EqualTo(500_000));
    }

    [Test]
    public void AFullHold_EndsAFight()
    {
        var trace = (Spoils with { Hold = 350_000 }).Trace((Fights.Plated, Fights.Fighter));

        Assert.That((trace.Run.Landed, trace.Run.Hold), Is.EqualTo((350_000L, 350_000L)), "though no whole number of loads fills it");
        Assert.That(trace.Bots[0][^1].Recall, Is.EqualTo(RecallCause.HoldFull));
        Assert.That(Enumerable.Range(0, 2).Sum(d => trace.Run.ScrapLeft(d, trace.Run.WorkTicks * Milli)), Is.EqualTo(250_000));
    }

    /// <summary>
    /// The room a launch keeps is the scrap of the most drones the site may have, so a crew that brings home the whole of a largest
    /// swarm fills exactly that. The craft may be nearly empty, and a report that called it full would send the player to look for a bigger one.
    /// </summary>
    [Test]
    public void AHoldThatTakesAllTheScrapThereIs_IsNotCalledFull()
    {
        var trace = (Spoils with { Hold = 600_000 }).Trace((Fights.Plated, Fights.Fighter));

        Assert.That((trace.Run.Landed, trace.Run.Hold), Is.EqualTo((600_000L, 600_000L)), "fixture: two drones of 300 kg");
        Assert.That(trace.Bots[0][^1].Recall, Is.EqualTo(RecallCause.Cleared));
        Assert.That(trace.Run.Report.Select(n => n.Kind), Has.None.EqualTo(RunNoteKind.HoldFull));
    }

    [Test]
    public void AClearedField_IsOneWithNoScrapLeftEither()
    {
        var trace = Spoils.Trace((Fights.Plated, SwarmVessel.Program(SwarmVessel.Attack, Gather, Full)));

        var last = trace.Run.Bots[0].Last(l => l.Kind == LegKind.Load);
        Assert.That(trace.Bots[0][^1].Recall, Is.EqualTo(RecallCause.Cleared));
        Assert.That(trace.Bots[0].First(e => e.Cause == TraceCause.Recalled).At, Is.EqualTo(last.End));
    }

    /// <summary>
    /// Fighters with no hold clear the swarm and go home; one with a hold and no line for scrap stands over it to the limit, as a
    /// miner would whose program goes for no rock.
    /// </summary>
    [Test]
    public void ScrapNobodyCanCarry_IsNotWaitedFor()
    {
        var bare = new Fights { Guard = Fights.Idle }.Fly((Fights.Plated, Fights.Attack));
        Assert.That(bare.Bots[0].First(l => l.Kind == LegKind.Fly).Start, Is.EqualTo(bare.DroneDownAt(0)));
        Assert.That((bare.Landed, bare.ScrapLeft(0, bare.WorkTicks * Milli)), Is.EqualTo((0L, 200_000L)));

        var able = Spoils.Fly((Fights.Plated, Fights.Attack));
        Assert.That(able.Bots[0].First(l => l.Kind == LegKind.Fly).Start, Is.EqualTo(SwarmVessel.Field.WorkLimit));

        var rock = new Fights { Cuts = 100_000, Rocks = new[] { FieldVessel.RockAt(100, 3_200) }, Guard = Fights.Idle }.Fly((Fights.Plated, Fights.Attack));
        Assert.That(rock.WorkTicks, Is.LessThan(SwarmVessel.Field.WorkLimit), "and a rock nobody can carry is not waited for either");
    }

    [Test]
    public void ABotWithNoHold_IsOfferedNoScrap()
    {
        var trace = new Fights { Guard = Fights.Idle }.Trace((Fights.Plated, SwarmVessel.Program(SwarmVessel.Attack, Gather)));

        Assert.That(trace.Bots[0].Select(e => e.Cause), Has.None.EqualTo(TraceCause.FoundNothing), "the field is cleared before it asks");
        Assert.That(trace.Run.Bots[0].Any(l => l.IsScrap), Is.False);
    }

    /// <summary>A full bot stays at the heap it came from. Told apart from a heap only by where it stands, it would fly there again each tick.</summary>
    [Test]
    public void AFullBot_StandsAtItsHeap_UnlessItsProgramSendsItHome()
    {
        var run = new Fights { Guard = Fights.Idle, Carries = 450_000, Scrap = 500_000, WorkLimit = 200 }.Fly((Fights.Plated, SwarmVessel.Program(SwarmVessel.Attack, Gather)));

        Assert.That(Fights.Kinds(run.Bots[0]), Is.EqualTo(new[] { LegKind.Engage, LegKind.Fly, LegKind.Load, LegKind.Hover, LegKind.Fly, LegKind.Unload }));
        Assert.That((run.Bots[0][3].IsScrap, run.Bots[0][3].Rock, run.Bots[0][3].End), Is.EqualTo((true, 1, 200L)));
        Assert.That(run.Landed, Is.EqualTo(450_000));
    }

    /// <summary>Rock 1, drone 1, its scrap and bot 1 in one field. The scrap is loaded and the rock left, then the other way about.</summary>
    [Test]
    public void ScrapAndARock_OfOneNumber_AreNotTakenForEachOther()
    {
        var field = new Fights
        {
            Guard = Fights.Idle, Carries = 1_600_000, Cuts = 200_000, Scrap = 300_000, Rocks = new[] { FieldVessel.RockAt(100, 3_200) }, WorkLimit = 200,
        };

        var scrap = field.Fly((Fights.Plated, SwarmVessel.Program(SwarmVessel.Attack, Gather)));
        Assert.That((scrap.Left(1, scrap.WorkTicks * Milli), scrap.ScrapLeft(0, scrap.WorkTicks * Milli)), Is.EqualTo((3_200_000L, 0L)));
        Assert.That(scrap.GoneAt(1), Is.Null);
        Assert.That(scrap.Landed, Is.EqualTo(300_000));
        Assert.That(scrap.Report.Single(n => n.Kind == RunNoteKind.Short).Amount, Is.EqualTo(3_200_000), "short of its rock alone");
        Assert.That(scrap.Report.Select(n => n.Kind), Has.None.EqualTo(RunNoteKind.FoundGone));

        var mines = SwarmVessel.Program(SwarmVessel.Attack, SwarmVessel.Rule("Mine", SwarmVessel.IfNoTarget(new SetTarget(field.Rules.Kind, new[] { SwarmVessel.Nearest }))));
        var rock = field.Fly((Fights.Plated, mines));
        Assert.That((rock.Left(1, rock.WorkTicks * Milli), rock.ScrapLeft(0, rock.WorkTicks * Milli)), Is.EqualTo((1_600_000L, 300_000L)));
    }

    /// <summary>One drone is shot and robbed while the other shoots the thief, who has only its armour to last on.</summary>
    private static readonly Fights Robbery = new()
    {
        Scrap = 300_000, BotStrength = 1, Drones = Fights.TwoNear,
        DroneGun = Fights.Gun(20, best: 40_000, far: 100_000), BotGun = Fights.Gun(100, best: 40_000, far: 60_000),
    };

    /// <summary>The first run, as a bot is made to last longer, in which it falls just where the test needs it to.</summary>
    private static FieldRun FirstRun(long from, long to, long step, Func<long, FieldRun> fly, Func<FieldRun, bool> isIt)
    {
        for (var lasts = from; lasts <= to; lasts += step)
        {
            if (fly(lasts) is var run && isIt(run))
            {
                return run;
            }
        }

        throw new AssertionException($"fixture: it falls too soon or gets away, whatever it lasts from {from} to {to}");
    }

    /// <summary>
    /// It is shot on its way home, full, once with the craft's hold spoken for by what it had. That room is free again, nothing of
    /// its load lands, and nobody calls the hold full.
    /// </summary>
    [Test]
    public void ABotThatFallsLoaded_LosesItsLoad()
    {
        var loaded = FirstRun(100, 2_000, 10,
            armour => (Robbery with { Carries = 450_000, Hold = 300_000, Armour = armour, LoadsPerTick = 30_000 })
                .Fly((Fights.Plated, SwarmVessel.Program(Thief)), (Fights.Bare, Fights.Stay)),
            run => run.Lost && run.Bots[0][^1] is { Kind: LegKind.Fly, Rock: 0, CargoAfter: 300_000 });

        Assert.That((loaded.Landed, loaded.LandedAt(loaded.WorkTicks * Milli), loaded.ComesHome(1)), Is.EqualTo((0L, 0L, true)));
        Assert.That(loaded.Report.Select(n => n.Kind), Has.None.EqualTo(RunNoteKind.HoldFull));
    }

    /// <summary>
    /// The thief had spoken for 300 kg of a hold of 450. Were that room lost with it, the 300 kg the other brings home later would be cut
    /// to 150 by a hold that is empty.
    /// </summary>
    [Test]
    public void TheRoomOfABotThatFellLoaded_IsAnothersToFill()
    {
        var fight = new Fights
        {
            Carries = 300_000, Scrap = 300_000, Hold = 450_000, Armour = SwarmVessel.Tough, LoadsPerTick = 30_000,
            Drones = Fights.TwoNear.Append(new FieldPoint(260_000, 60_000)).ToArray(), DroneGun = Robbery.DroneGun,
        };
        var run = FirstRun(100, 3_000, 20,
            strength => (fight with { BotStrength = strength })
                .Fly((Fights.Bare, SwarmVessel.Program(Thief)), (Fights.Plated, SwarmVessel.Program(SwarmVessel.Attack, Gather, Full))),
            tried => tried.Outcomes[0].DownAt is { } at && tried.Bots[0].Last(l => l.End == at).CargoAfter == 300_000);

        Assert.That((run.Lost, run.LandedBy(0), run.LandedBy(1), run.Landed), Is.EqualTo((false, 0L, 450_000L, 450_000L)));
    }

    /// <summary>Its first load is in the craft and it is shot on its second trip. The craft had it, and goes home without it.</summary>
    [Test]
    public void ALostTrip_LandsNothing_OfWhatWasAlreadyAboard()
    {
        var run = FirstRun(100, 3_000, 20,
            armour => (Robbery with { Carries = 100_000, Armour = armour }).Fly((Fights.Plated, SwarmVessel.Program(Thief, Full))),
            tried => tried.Lost && tried.LandedAt(tried.WorkTicks * Milli) > 0);

        Assert.That((run.Landed, run.LandedBy(0)), Is.EqualTo((0L, 0L)));
    }

    /// <summary>The one with the hold falls and the ones that win have none, so what is left is nobody's to fetch.</summary>
    [Test]
    public void ScrapWhoseOnlyHaulerFell_IsNotWaitedFor()
    {
        var bulk = new FittingId("bulk");
        var fight = new Fights { Carries = 450_000, BotStrength = 100, Armour = SwarmVessel.Tough };
        var catalog = fight.Builder().Fitting(WorldBuilder.Armour(bulk, SwarmVessel.Tough) with { Volume = 450_000 }).Catalog();
        var run = fight.Fly(catalog, (Fights.Bare, Fights.Attack), (Fights.Bare.With("defense", bulk), Fights.Attack));

        Assert.That(run.Outcomes.Select(o => o.DownAt is null), Is.EqualTo(new[] { false, true }), "fixture");
        Assert.That(run.Bots[1].First(l => l.Kind == LegKind.Fly).Start, Is.EqualTo(run.DroneDownAt(0)).And.LessThan(SwarmVessel.Field.WorkLimit));
    }

    [Test]
    public void TheWorkLimit_EndsALoadWhereItIs()
    {
        var run = new Fights { Guard = Fights.Idle, Carries = 450_000, Scrap = 400_000, LoadsPerTick = 1_000, WorkLimit = 200 }.Fly((Fights.Plated, Fights.Fighter));

        var load = run.Bots[0].Single(l => l.Kind == LegKind.Load);
        Assert.That(load.End, Is.EqualTo(200));
        Assert.That(run.Landed, Is.EqualTo((200 - load.Start) * 1_000).And.LessThan(400_000));
    }

    /// <summary>Heaps of one load, a hold of a third of one, and a program that goes for the fullest: each trip is to the other than the last.</summary>
    [Test]
    public void AProgram_ReadsWhatIsLeftOfAHeap_AndWhoIsAtIt()
    {
        var fullest = SwarmVessel.Rule("Fullest", SwarmVessel.IfNoTarget(new SetTarget(SwarmVessel.Scrap, new TargetStage[] { new SortBy("load", SortOrder.High) })));
        var one = (Spoils with { Carries = 100_000 }).Fly((Fights.Plated, SwarmVessel.Program(SwarmVessel.Attack, fullest, Full)));
        Assert.That(one.Bots[0].Where(l => l.Kind == LegKind.Load).Select(l => l.Rock), Is.EqualTo(new[] { 1, 2, 1, 2, 1, 2 }));

        // The rule for scrap stands first, so that nobody is after a drone once there is some.
        var free = SwarmVessel.Rule("Free", SwarmVessel.IfNoTarget(new SetTarget(SwarmVessel.Scrap, new TargetStage[] { new SortBy("locks", SortOrder.Low) })));
        var two = (Spoils with { Carries = 100_000, LoadsPerTick = 10_000 })
            .Fly((Fights.Plated, SwarmVessel.Program(SwarmVessel.Attack, free, Full)), (Fights.Plated, SwarmVessel.Program(SwarmVessel.Attack, free, Full)));
        Assert.That(two.Bots.Select(legs => legs.First(l => l.Kind == LegKind.Load).Rock), Is.EquivalentTo(new[] { 1, 2 }), "one each, though the first is as near to both");
    }

    /// <summary>Goes for a drone only while there is no scrap to be had.</summary>
    private static readonly ProgramRule Thief = SwarmVessel.Rule(
        "Thief", SwarmVessel.IfNoTarget(Nearest), SwarmVessel.IfNoTarget(new SetTarget(SwarmVessel.Enemy, new[] { SwarmVessel.Nearest })), SwarmVessel.Circling);

    /// <summary>
    /// Whatever the programs. Sixty crews of drawn programs, each on a swarm of its own: the trip ends, its legs tile it, what the heaps and
    /// rocks lose is what lands or falls with a bot, and what the run says of an end is so.
    /// </summary>
    [Test]
    public void RandomFights_EndAndAddUp()
    {
        var (lost, landed, robbed) = (0, 0, 0);
        for (var seed = 1UL; seed <= 60; seed++)
        {
            var fight = new Fights
            {
                Guard = seed % 4 == 0 ? RandomBotPrograms.OfFighter(seed + 1000).Rules.ToArray() : null,
                Carries = seed % 5 == 0 ? 0 : 450_000, Cuts = 100_000, Scrap = 300_000, BotStrength = 200 + (long)(seed % 7) * 150, Armour = 1_500,
                Drones = SwarmVessel.Swarm.Grow(seed).ToArray(), WorkLimit = 300, Hold = 900_000,
                Rocks = seed % 3 == 0 ? new[] { FieldVessel.RockAt(100, 530), FieldVessel.RockAt(200, 700) } : Array.Empty<FieldRock>(),
            };
            var crew = new[] { (Fights.Plated, RandomBotPrograms.OfFighter(seed)), (seed % 6 == 1 ? Fights.Bare.WithBroken("tool") : Fights.Bare, seed % 2 == 0 ? Fights.Fighter : RandomBotPrograms.OfFighter(seed + 500)) };
            var run = fight.Fly(crew);
            var end = run.WorkTicks * Milli;
            var words = $"seed {seed}";

            Assert.That(fight.Trace(crew).Run, Is.EqualTo(run), words);
            foreach (var legs in run.Bots.Concat(run.Drones).Where(l => l.Count > 0))
            {
                Assert.That((legs[0].Start, legs[^1].End), Is.EqualTo((0L, run.WorkTicks)), words);
                Assert.That(legs.Zip(legs.Skip(1)).All(p => p.First.End == p.Second.Start && p.Second.Kind != LegKind.Down | p.First.Kind != LegKind.Down), Is.True, words);
            }

            var taken = run.Rocks.Select((r, i) => r.Load - run.Left(i + 1, end)).Sum()
                + run.Drones.Select((_, d) => run.DroneDownAt(d) is null ? 0 : fight.Scrap - run.ScrapLeft(d, end)).Sum();
            var fellWith = run.Bots.Select((legs, b) => run.Outcomes[b].DownAt is { } at ? legs.Last(l => l.End == at).CargoAfter : 0).Sum();
            Assert.That(run.LandedAt(end), Is.EqualTo(taken - fellWith), words);
            Assert.That(run.Landed, Is.EqualTo(run.Lost ? 0 : run.LandedAt(end)), words);
            Assert.That(run.Bots.Select((_, b) => run.LandedBy(b)).Sum(), Is.EqualTo(run.Landed), words);
            Assert.That(run.Landed, Is.LessThanOrEqualTo(run.Hold), words);
            Assert.That(run.Lost, Is.EqualTo(run.Outcomes.Any(o => o.Left) && run.Outcomes.All(o => !o.Left || o.DownAt is not null)), words);
            foreach (var (outcome, b) in run.Outcomes.Select((o, b) => (o, b)))
            {
                Assert.That(outcome.DownAt is null && outcome.Left, Is.EqualTo(outcome.Left && run.BotPath(b)[^1].IsAtRestAt(FieldRun.Dock(b + 1))), words);
                Assert.That(outcome.Left, Is.EqualTo(run.Bots[b].Any(l => l.Kind is not (LegKind.Docked or LegKind.Down))), words);
            }

            lost += run.Lost ? 1 : 0;
            landed += run.Landed > 0 ? 1 : 0;
            robbed += fellWith > 0 ? 1 : 0;
        }

        Assert.That(new[] { lost, landed, robbed }, Is.All.GreaterThan(0), "fixture: each of these comes up");
    }
}
