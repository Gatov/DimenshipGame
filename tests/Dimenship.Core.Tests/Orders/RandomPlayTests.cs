using System.Collections.Concurrent;
using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Programs;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Tests.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// Random play, the gate before any screen is built on the room programs (spec, "How we know it works",
/// item 1; plan Task 8). Each session is one seed of <see cref="RandomPlayer"/> on one vessel: random
/// orders, cancels, holds, re-ranks, ejects, program changes, launches, unloads and recycling for
/// <see cref="RandomPlayer.PlayTicks"/> ticks, every tick checked for material that appeared or vanished,
/// a storage over full and a room standing still without a true cause; then the design's remedies only,
/// until every order has finished. One seed in ten (the fifth, in the medium suite) is saved and loaded at a tick of its own and must end
/// its random part byte for byte where its twin, never saved, does.
/// <para>
/// Sessions run in parallel, each on its own engine. A failure lists every failing session with its
/// seed, tick, the rooms and orders as they stood, and the actions that led there; the count of sessions
/// and failures is written either way, with the remedies the finishing part needed.
/// </para>
/// </summary>
public class RandomPlayTests
{
    /// <summary>
    /// Five seeds a vessel, the fifth saved and loaded, in a middle category of their own: run before a
    /// commit and by CI, and not after every edit. They were in the quick suite, where these two cases were
    /// nine tenths of its time (issue #101), and even one seed a vessel is 2 to 30 seconds in Release and
    /// about twice that in Debug, so the quick suite plays none. The slow suite plays all two thousand of
    /// each, one in ten saved.
    /// </summary>
    [TestCase(PlayedVessel.Stocked)]
    [TestCase(PlayedVessel.Unfinished)]
    [Category("Medium")]
    public void RandomPlay_LosesNothing_AndEveryOrderFinishes(PlayedVessel vessel) =>
        Play(vessel, Enumerable.Range(1, 5), saveEvery: 5);

    /// <summary>
    /// The bots by <c>Roster.Fault</c>, after every tick of the random part (bots are individuals spec, Decision 1): the
    /// roster and a hangar's whole bots agree, and every miner keeps a program for a miner. The sessions must also have
    /// tried what would break it, or a pass says nothing: bots away, given a program and refused, given one at home, and
    /// a kept program not deleted.
    /// </summary>
    [TestCase(PlayedVessel.Stocked)]
    [TestCase(PlayedVessel.Unfinished)]
    [Category("Medium")]
    public void RandomPlay_NeverFindsTheRosterAndAHangarApart_NorAMinerWithoutAProgram(PlayedVessel vessel)
    {
        var played = WithBots(vessel);

        Assert.That(played.Select(p => p.Fault).OfType<string>(), Is.Empty);
        var moves = played.SelectMany(p => p.BotMoves).GroupBy(m => m.Key).ToDictionary(g => g.Key, g => g.Sum(m => m.Value));
        TestContext.Out.WriteLine("trips by seed: " + string.Join(", ", played.Select(p => p.BotMoves.GetValueOrDefault("sent out"))));
        TestContext.Out.WriteLine(string.Join(", ", moves.OrderBy(m => m.Key).Select(m => $"{m.Key} {m.Value}")));
        Assert.That(moves.Keys, Is.SupersetOf(new[] { "sent out", "given at home", "refused while away", "kept, not deleted" }));
    }

    /// <summary>The vessels whose bots nobody shoots at, so that none is ever lost.</summary>
    private static readonly PlayedVessel[] Peaceful = { PlayedVessel.Stocked, PlayedVessel.Unfinished, PlayedVessel.TwoBotFactories };

    /// <summary>
    /// Five sessions that send the bots out on each vessel, the fifth saved and loaded at each stage of a refit, and a twin of the
    /// last that never is. Played once, side by side, for all the tests that ask about them: a set for each would cost four times this.
    /// </summary>
    private static readonly Lazy<RandomPlayResult[]> Sessions = new(() => PlayWithBots(Peaceful));

    /// <summary>
    /// The same on the vessel that fights, the one saved and loaded in each phase of a trip to a swarm too. That one is seed 2's, which goes on
    /// sending bots out: a session that sends none after <see cref="SavedFrom"/> is saved in no phase of a trip under way.
    /// </summary>
    private static readonly Lazy<RandomPlayResult[]> Fights = new(() => PlayWithBots(new[] { PlayedVessel.Fighting }, saved: 2));

    /// <summary>
    /// The same over the content that ships (the spec's Constraints: no fight strands a vessel): a retune can make its fights easy or hopeless, so
    /// what is asked of it is only that the sums agree and every session goes on, and not how many were lost. Some trips must have gone to the
    /// wreck, though: it has to be found first, and sessions that never found it would pass on their mining alone.
    /// </summary>
    [Test, Category("Medium")]
    public void RandomPlay_AtTheShipWreck_AgreesWithTheShots_AndGoesOn()
    {
        var played = PlayWithBots(new[] { PlayedVessel.ShipWreck });

        Assert.That(played.Select(p => p.Fault).OfType<string>(), Is.Empty);
        TestContext.Out.WriteLine(string.Join("\n", played.Select(p =>
            $"{p.Bots}, parts {p.Parts}, sent out {p.BotMoves.GetValueOrDefault("sent out")}, "
            + $"to fight {p.BotMoves.GetValueOrDefault("sent to fight")}")));
        Assert.That(played.Take(Seeds).Select(p => p.Bots.Home + p.Bots.Lost), Is.EqualTo(played.Take(Seeds).Select(p => p.Bots.Ever)));
        Assert.That(played.Select(p => p.BotMoves.GetValueOrDefault("sent out")), Has.All.Positive);
        Assert.That(played.Sum(p => p.BotMoves.GetValueOrDefault("sent to fight")), Is.Positive);
        Assert.That(played[^2].PlayedSave, Is.EqualTo(played[^1].PlayedSave).And.Not.Null, $"saved and loaded from tick {SavedFrom} on");
    }

    /// <summary>Seeds 1 to <see cref="Seeds"/> on each vessel, in turn from the one after <paramref name="saved"/>, so that the saved one is a vessel's last.</summary>
    private static RandomPlayResult[] PlayWithBots(PlayedVessel[] vessels, int saved = Seeds)
    {
        var played = new RandomPlayResult[vessels.Length * Seeds + 1];
        Parallel.For(0, played.Length, i => played[i] = i == played.Length - 1
            ? RandomPlayer.Play(vessels[^1], saved, finish: false, sendsBots: true)
            : RandomPlayer.Play(vessels[i / Seeds], ((i + saved) % Seeds) + 1, saveAt: i % Seeds == Seeds - 1 ? SavedFrom : null, finish: false, sendsBots: true));
        return played;
    }

    private const int Seeds = 5;
    private const long SavedFrom = RandomPlayer.PlayTicks / 2;

    private static RandomPlayResult[] WithBots(PlayedVessel vessel) => Sessions.Value.Skip((int)vessel * Seeds).Take(Seeds).ToArray();

    private static Dictionary<string, int> Moves(PlayedVessel vessel) =>
        WithBots(vessel).SelectMany(p => p.BotMoves).GroupBy(m => m.Key).ToDictionary(g => g.Key, g => g.Sum(m => m.Value));

    /// <summary>
    /// New bots and refits on every vessel (bot equipment spec, Decisions 8 and 9), and after every tick the roster, the
    /// hangar's stock and the units on the lines agreed, with each other (<see cref="Roster.Fault"/>) and with what the
    /// factories were seen to load and finish (<see cref="BotWitness"/>).
    /// </summary>
    [Test, Category("Medium")]
    public void RandomPlay_OrdersDesignsAndRefits_AndTheRosterStockAndLinesAgreeEveryTick() => Assert.Multiple(() =>
    {
        foreach (var vessel in Peaceful)
        {
            Assert.That(WithBots(vessel).Select(p => p.Fault).OfType<string>(), Is.Empty, $"{vessel}");
            var moves = Moves(vessel);
            TestContext.Out.WriteLine($"{vessel}: " + string.Join(", ", moves.OrderBy(m => m.Key).Select(m => $"{m.Key} {m.Value}")));
            Assert.That(moves.Keys, Is.SupersetOf(new[] { "new bot ordered", "refit ordered", "home from a refit" }), $"{vessel}");
        }
    });

    /// <summary>
    /// Every tick's material is accounted for by the ledger's own sums, and when a session is over every bot there ever was
    /// stands in the hangar. A session saved and loaded with a bot on its way to a refit, in the factory and on its way home ends
    /// its random part as one never saved does.
    /// </summary>
    [Test, Category("Medium")]
    public void RandomPlay_NeverMakesMaterial_OrLosesABot() => Assert.Multiple(() =>
    {
        foreach (var vessel in Peaceful)
        {
            var played = WithBots(vessel);
            Assert.That(played.Select(p => p.Fault).OfType<string>(), Is.Empty, $"{vessel}");
            Assert.That(played.Select(p => p.Bots.Home), Is.EqualTo(played.Select(p => p.Bots.Ever)), $"{vessel}");
            Assert.That(played.Select(p => p.Bots.Ever), Has.All.GreaterThan(0), $"{vessel}: a session with no bot loses none");
        }

        var (saved, twin) = (Sessions.Value[^2], Sessions.Value[^1]);
        var stages = saved.BotMoves.Keys.Where(k => k.StartsWith("saved ")).ToList();
        TestContext.Out.WriteLine(string.Join(", ", stages));
        Assert.That(stages, Is.SupersetOf(new[]
        {
            RefitStage.Leaving, RefitStage.OnTheWayThere, RefitStage.AtTheFactory, RefitStage.BeingRefitted, RefitStage.OnTheWayHome,
        }.Select(s => RandomPlayer.SavedAt(s))));
        Assert.That(twin.BotMoves.Keys.Where(k => k.StartsWith("saved ")), Is.Empty);
        Assert.That(saved.PlayedSave, Is.EqualTo(twin.PlayedSave).And.Not.Null, $"saved and loaded from tick {SavedFrom} on");
    });

    /// <summary>
    /// Fights break fittings, take crews and are flown again by bots still broken, and the player repairs and replaces (drone swarm spec,
    /// Decisions 6, 7 and 18). After every tick the roster, the hangar's stock and the material agreed with what the shots come to by the
    /// witnesses' own sum (<see cref="FightSums"/>), a loss, a break and a repair alike, and every session goes on after its losses. The
    /// session saved and loaded in each phase of a trip, one that was lost among them, ends as its twin does.
    /// </summary>
    [Test, Category("Medium")]
    public void RandomPlay_OnAVesselThatFights_LosesBreaksAndMendsWhatTheShotsSay()
    {
        var all = Fights.Value;
        Assert.That(all.Select(p => p.Fault).OfType<string>(), Is.Empty);
        var played = all.Take(Seeds).ToList();
        TestContext.Out.WriteLine(string.Join("\n", played.Select(p => $"{p.Bots}, parts {p.Parts}, sent out {p.BotMoves.GetValueOrDefault("sent out")}")));

        Assert.That(played.Select(p => p.Bots.Home + p.Bots.Lost), Is.EqualTo(played.Select(p => p.Bots.Ever)));
        Assert.That(played.Select(p => p.Bots.Lost), Has.All.Positive);
        Assert.That(played.Sum(p => p.Bots.Home), Is.Positive, "somebody was made or got away");
        Assert.That(played.Sum(p => p.Parts.Broken), Is.GreaterThan(10));
        Assert.That(played.Sum(p => p.Parts.Mended), Is.GreaterThan(5));
        Assert.That(played.Sum(p => p.BotMoves.GetValueOrDefault("repair asked for")), Is.Positive);

        var (saved, twin) = (all[^2], all[^1]);
        Assert.That(saved.BotMoves.Keys, Is.SupersetOf(new[]
        {
            MissionPhase.Preparing, MissionPhase.Outbound, MissionPhase.Working, MissionPhase.Inbound, MissionPhase.Delivered, MissionPhase.Lost,
        }.Select(s => RandomPlayer.SavedAt(s))));
        Assert.That(saved.PlayedSave, Is.EqualTo(twin.PlayedSave).And.Not.Null, $"saved and loaded from tick {SavedFrom} on");
    }

    /// <summary>
    /// The computer's limit in play (micro-cores spec, Decisions 4 and 6): after every tick <see cref="CoreWitness"/> found no batch started over it
    /// beside another at work, nobody passed in the line and no wait while nobody works, and every simulation was opened or refused as
    /// its own sum said. The sessions must have come to all of that between them, or a pass says nothing.
    /// </summary>
    [Test, Category("Medium")]
    public void RandomPlay_HoldsTheComputerToItsLimit()
    {
        Assert.That(Sessions.Value.Select(p => p.Fault).OfType<string>(), Is.Empty);

        var came = Sessions.Value.SelectMany(p => p.Computer).GroupBy(c => c.Key).ToDictionary(g => g.Key, g => g.Sum(c => c.Value));
        TestContext.Out.WriteLine(string.Join(", ", came.OrderBy(c => c.Key).Select(c => $"{c.Key} {c.Value}")));
        foreach (var what in new[] { "opened", "closed", "refused", "waited", "several" })
        {
            Assert.That(came.GetValueOrDefault(what), Is.Positive, what);
        }
    }

    /// <summary>
    /// A hold and a cancel of a refit, tried wherever its order can stand (Decision 9). Each answer was judged as it came by
    /// what the player had watched happen (<c>RandomPlayer.MustBeRefused</c>), so a wrong one is a fault of its session; what
    /// is asked here is that there was one of each. On the vessel made for it: only there is a bot sure to come home on
    /// another's unit.
    /// </summary>
    [Test, Category("Medium")]
    public void RandomPlay_TriesToHoldAndCancelRefits_AtEveryStage()
    {
        Assert.That(WithBots(PlayedVessel.TwoBotFactories).Select(p => p.Fault).OfType<string>(), Is.Empty);

        var moves = Moves(PlayedVessel.TwoBotFactories);
        var every = from stage in Enum.GetValues<RefitStage>()
                    from what in new[] { "hold", "cancel" }
                    let left = stage is not (RefitStage.InTheHangar or RefitStage.HomeBeforeItsUnit or RefitStage.AwayForANewerOne)
                    select RandomPlayResult.Tried(what, stage, accepted: !left);

        Assert.That(moves.Keys.Where(k => k.StartsWith("hold ") || k.StartsWith("cancel ")), Is.EquivalentTo(every));
    }

    [TestCase(PlayedVessel.Stocked)]
    [TestCase(PlayedVessel.Unfinished)]
    [Category("Slow")]
    public void RandomPlay_LosesNothing_AndEveryOrderFinishes_TwoThousandSeeds(PlayedVessel vessel) =>
        Play(vessel, Enumerable.Range(1, 2_000), saveEvery: 10);

    /// <summary>
    /// Every seed above 500 that failed in any run of Task 8, on either vessel, before the fixes and the
    /// owner's decisions of 2026-12-17 that each failure led to, and 605 (Stocked), which failed after Task
    /// 11: a room with no job read NO ORDERS while its goods could not go home (Task 12, B). And six of the
    /// seven that failed the 2,000-seed run on 198231e (Task 12, fix round 3): 836, 1352 and 1667 (Stocked),
    /// 872, 1197 and 1582 (Unfinished), each a room told for one tick that nobody was making what a hold or
    /// cancel had left in a room to go home. The seventh, 151 (Stocked), is below 500, in every set that
    /// plays the first five hundred, and in <see cref="FailedBelow500"/>. And 693 (Stocked), a reactor told that
    /// only mining brings what its pad's program began to unload that same tick (issue #117), and 1966 (Stocked), a
    /// batch the check called one too many when a room asked later had stopped waiting for it (issue #119). And 1105
    /// (Unfinished), a reactor whose cancelled job's changeover covered that it lacked rock (issue #118). And
    /// the twenty-six that never finished their orders because the player did not use the answers there are (issue #116). And 879
    /// (Stocked), a batch first in the line for micro-cores on material a cancel had left, which then went home (issue #141).
    /// </summary>
    public const string FailedAbove500 =
        "502,526,543,565,584,605,606,678,693,722,730,741,816,822,835,836,872,879,911,924,966,984,1054,1060,1090,1105,1158,1174,1197,1273,1283,1306,1312,1330,1346,1352,1382,1466,1488,1517,1582,1589,1598,1661,1667,1680,1731,1741,1749,1773,1786,1793,1804,1849,1860,1884,1914,1944,1956,1966,1972";

    /// <summary>
    /// The seeds of 500 and below that failed after Task 8's gate was set, so a run of the first thirty
    /// and <see cref="FailedAbove500"/> can play them too: 151 (Stocked), from the 2,000-seed run on 198231e.
    /// </summary>
    public const string FailedBelow500 = "151";

    /// <summary>
    /// The set the room programs' gate ran on its final code (the coordinator, 2026-12-17): seeds 1 to 500
    /// of each vessel and every seed above 500 that ever failed, on both. The full two thousand run once
    /// more after Task 12 removes the old rules.
    /// </summary>
    [TestCase(PlayedVessel.Stocked)]
    [TestCase(PlayedVessel.Unfinished)]
    [Explicit("about an hour; the gate's set on its final code")]
    public void RandomPlay_FirstFiveHundred_AndEverySeedThatEverFailed(PlayedVessel vessel) =>
        Play(vessel, Enumerable.Range(1, 500).Concat(FailedAbove500.Split(',').Select(int.Parse)), saveEvery: 10);

    private static void Play(PlayedVessel vessel, IEnumerable<int> seedList, int saveEvery)
    {
        var all = seedList.ToList();
        var seeds = all.Count;
        var failures = new ConcurrentBag<(int Seed, string Fault)>();
        var finished = new ConcurrentBag<long>();
        var remedies = new ConcurrentDictionary<string, int>();
        var remedyOrders = new ConcurrentDictionary<string, int>();
        var seedsUsing = new ConcurrentDictionary<string, ConcurrentBag<int>>();
        Parallel.ForEach(all, new ParallelOptions { MaxDegreeOfParallelism = Environment.ProcessorCount }, seed =>
        {
            var saveAt = seed % saveEvery == 0 ? new Random(~seed).Next(1, (int)RandomPlayer.PlayTicks) : (long?)null;
            var result = RandomPlayer.Play(vessel, seed, saveAt: saveAt);
            if (result.Fault is not null)
            {
                failures.Add((seed, result.Fault));
                return;
            }

            finished.Add(result.FinishedAtTick);
            foreach (var (remedy, count) in result.Remedies)
            {
                remedies.AddOrUpdate(remedy, count, (_, sum) => sum + count);
                seedsUsing.GetOrAdd(remedy, _ => new ConcurrentBag<int>()).Add(seed);
            }

            foreach (var (remedy, count) in result.RemedyOrders)
            {
                remedyOrders.AddOrUpdate(remedy, count, (_, sum) => sum + count);
            }

            if (saveAt is { } at)
            {
                var twin = RandomPlayer.Play(vessel, seed, finish: false);
                if (twin.Fault is not null)
                {
                    failures.Add((seed, "the twin, never saved, failed: " + twin.Fault));
                }
                else if (twin.PlayedSave != result.PlayedSave)
                {
                    failures.Add((seed, $"saved and loaded at tick {at}, it ended its random part unlike its twin"));
                }
            }
        });

        TestContext.Out.WriteLine(
            $"{vessel}: {seeds} sessions, {failures.Count} failed; last order finished by tick {(finished.IsEmpty ? 0 : finished.Max())} at the latest"
            + $" (median {(finished.IsEmpty ? 0 : finished.OrderBy(t => t).ElementAt(finished.Count / 2))}); remedies: "
            + string.Join(", ", remedies.OrderBy(r => r.Key).Select(r => $"{r.Key} {r.Value}"
                + (remedyOrders.TryGetValue(r.Key, out var orders) ? $" (on {orders} orders)" : ""))));
        foreach (var (remedy, used) in seedsUsing.OrderBy(r => r.Key))
        {
            TestContext.Out.WriteLine($"  {remedy}: {used.Count} sessions, first seeds {string.Join(", ", used.OrderBy(s => s).Take(12))}");
        }

        Assert.That(failures, Is.Empty,
            $"{failures.Count} of {seeds} sessions failed, seeds {string.Join(", ", failures.Select(f => f.Seed).OrderBy(s => s))}:\n"
            + string.Join("\n", failures.OrderBy(f => f.Seed).Select(f => "  " + f.Fault.Split('\n')[0]))
            + "\n\nThe first five in full:\n\n"
            + string.Join("\n\n", failures.OrderBy(f => f.Seed).Take(5).Select(f => f.Fault)));
    }
}

/// <summary>One session by hand, for a seed a failure names: its result and how long it took.</summary>
[Explicit("a single session, run by hand")]
public class RandomPlaySession
{
    /// <summary>Seeds 1 to 100, which finding 8's fix compares finishing ticks on before and after.</summary>
    public const string FirstHundred = "1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,17,18,19,20,21,22,23,24,25,26,27,28,29,30,31,32,33,34,35,36,37,38,39,40,41,42,43,44,45,46,47,48,49,50,51,52,53,54,55,56,57,58,59,60,61,62,63,64,65,66,67,68,69,70,71,72,73,74,75,76,77,78,79,80,81,82,83,84,85,86,87,88,89,90,91,92,93,94,95,96,97,98,99,100";

    [TestCase(PlayedVessel.Stocked, 1)]
    [TestCase(PlayedVessel.Unfinished, 1)]
    [TestCase(PlayedVessel.Unfinished, 2)]
    [TestCase(PlayedVessel.Stocked, 2)]
    [TestCase(PlayedVessel.Stocked, 4)]
    [TestCase(PlayedVessel.Stocked, 6)]
    [TestCase(PlayedVessel.Stocked, 24)]
    [TestCase(PlayedVessel.Stocked, 59)]
    [TestCase(PlayedVessel.Stocked, 72)]
    [TestCase(PlayedVessel.Unfinished, 35)]
    [TestCase(PlayedVessel.Unfinished, 52)]
    [TestCase(PlayedVessel.Stocked, 730)]
    [TestCase(PlayedVessel.Unfinished, 911)]
    [TestCase(PlayedVessel.Unfinished, 10)]
    [TestCase(PlayedVessel.Stocked, 10)]
    [TestCase(PlayedVessel.Stocked, 605)]
    public void Play(PlayedVessel vessel, int seed)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var result = RandomPlayer.Play(vessel, seed);
        TestContext.Out.WriteLine($"{clock.ElapsedMilliseconds} ms, finished at {result.FinishedAtTick}, remedies "
            + string.Join(", ", result.Remedies.Select(r => $"{r.Key} {r.Value}"
                + (result.RemedyOrders.TryGetValue(r.Key, out var orders) ? $" (on {orders} orders)" : ""))));
        foreach (var action in result.Actions.SkipWhile(a => !a.Contains("--- finishing")))
        {
            TestContext.Out.WriteLine(action);
        }

        Assert.That(result.Fault, Is.Null, result.Fault);
    }

    [TestCase(PlayedVessel.Stocked, RandomPlayTests.FailedAbove500)]
    [TestCase(PlayedVessel.Unfinished, RandomPlayTests.FailedAbove500)]
    [TestCase(PlayedVessel.Stocked, RandomPlayTests.FailedBelow500)]
    [TestCase(PlayedVessel.Stocked, RandomPlaySession.FirstHundred)]
    [TestCase(PlayedVessel.Unfinished, RandomPlaySession.FirstHundred)]
    [TestCase(PlayedVessel.Stocked, "45,48,53,71,105,115,128,132,134,135,136,154,161,166,179,206,207,219,285,294,307,313,330,355,356,373,375,380,381,402,443,460,477,478,493,497,584,1273,1741")]
    [TestCase(PlayedVessel.Unfinished, "102,146,185,228,256,271,400,411,448,450,485,496,502,526,543,584,722,816,911,924,984,1054,1060,1273,1330,1382,1488,1598,1661,1680,1731,1741,1793,1914,1944")]
    [TestCase(PlayedVessel.Stocked, "45,117,348,381,389,395,615,647,791,888,1240,1257,1265,1466,1515,1551,1665,1740,1813")]
    [TestCase(PlayedVessel.Unfinished, "386,540,823,855,882,1185,1393,1428,1821,1855")]
    [TestCase(PlayedVessel.Unfinished, "1641,1855")]
    public void PlayThese(PlayedVessel vessel, string seeds)
    {
        var results = new System.Collections.Concurrent.ConcurrentDictionary<int, RandomPlayResult>();
        Parallel.ForEach(seeds.Split(',').Select(int.Parse), seed => results[seed] = RandomPlayer.Play(vessel, seed));
        foreach (var (seed, result) in results.OrderBy(r => r.Key))
        {
            TestContext.Out.WriteLine($"seed {seed}: {(result.Fault is null ? "finished" : "FAILED: " + result.Fault.Split('\n')[0])} at {result.FinishedAtTick}, "
                + string.Join(", ", result.Remedies.Select(r => $"{r.Key} {r.Value}")));
        }

        Assert.That(results.Where(r => r.Value.Fault is not null).Select(r => r.Value.Fault), Is.Empty);
    }
}

/// <summary>
/// The gate's two checks can fail (ruling R17): a gate whose checks never fire says nothing, so each is
/// shown failing on a world a test broke by hand.
/// </summary>
public class RandomPlayChecksTests
{
    [Test]
    public void TheLedger_SaysSo_WhenStockVanishesByHand()
    {
        var engine = Shipped.StockedEngine();
        var ledger = new MaterialLedger(engine);
        Assert.That(ledger.StepAndCheck(), Is.Null, "fixture: an untouched tick changes nothing");

        var hold = engine.State.Vessel.Storages.Single(s => s.Id == engine.State.Vessel.Hold);
        var at = hold.Stock.FindIndex(s => s.Amount >= 1_000);
        hold.Stock[at] = hold.Stock[at] with { Amount = hold.Stock[at].Amount - 1_000 };

        Assert.That(ledger.StepAndCheck(), Does.Contain(hold.Stock[at].Item.Value));
    }

    /// <summary>The two faults of a run that lose no material, so only the ledger's look at the run in hand can see them.</summary>
    [Test]
    public void TheLedger_SaysSo_WhenARunIsLargerThanItsEnergy_OrShortBeforeTheLast()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.BasicMetals, 1_000_000));
        OrderEngine.OrderedBatch(engine, DefaultVessel.FactoryA, 2);
        var order = OrderEngine.Order(engine, DefaultVessel.Component, 32_000, DefaultVessel.PressComponents, DefaultVessel.FactoryA);
        var job = OrderEngine.Job(engine, order);
        new MaterialLedger(engine).AdvanceUntil(() => job.RunActive, 200, "the first of two runs starts");

        job.RunLots = 17;
        Assert.That(new MaterialLedger(engine).StepAndCheck(), Does.Contain("factory_a makes 17 lots in a run that has energy for 16"));

        job.RunLots = 15;
        Assert.That(new MaterialLedger(engine).StepAndCheck(), Does.Contain("factory_a makes 15 lots of 16 with 16 more of its load to make"));
    }

    /// <summary>The roster's check fires on a bot whose stock is gone, on one with no program, and on one in two places.</summary>
    [Test]
    public void TheRosterCheck_SaysSo_WhenABotAndItsStockPart_OrItKeepsNothing()
    {
        var engine = Shipped.StockedEngine();
        var hangar = engine.State.Vessel.Facilities.Select(f => f.Hangar).OfType<StorageId>().First();
        Roster.Put(engine.State, engine.Catalog, hangar, DefaultVessel.Hauler, 1);
        Assert.That(Roster.Fault(engine), Is.Null, "fixture: a bot that came as a delivery does");
        var bot = engine.State.Bots.Bots[^1];

        var kept = bot.Program;
        bot.Program = null;
        Assert.That(Roster.Fault(engine), Does.Contain("no program for it"));
        bot.Program = kept;

        bot.Hangar = null;
        Assert.That(Roster.Fault(engine), Does.Contain("the roster names"));
        bot.Hangar = hangar;

        bot.Mission = new MissionId(99);
        Assert.That(Roster.Fault(engine), Does.Contain("and on mission"));
    }

    [Test]
    public void TheRoomCheck_SaysSo_WhenARoomReadsACauseThatIsFalse()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.MatterMix, 1_000_000));
        OrderEngine.Order(engine, DefaultVessel.BasicMetals, 50_000, DefaultVessel.SeparateBasic, DefaultVessel.ReactorA);
        engine.Advance(1);
        var reactor = OrderEngine.Room(engine, DefaultVessel.ReactorA);
        Assert.That((reactor.Batch is not null, RandomPlayer.CheckRooms(engine)), Is.EqualTo((true, (string?)null)),
            "fixture: the reactor has called its kit and reads a true cause");

        reactor.Wait = RoomWait.NoOrders;

        Assert.That(RandomPlayer.CheckRooms(engine), Does.Contain("reactor_a reads NoOrders"));
    }

    /// <summary>The same for a reactor, whose cause is worked out from every order and not from a job of its own.</summary>
    [Test]
    public void TheRoomCheck_SaysSo_WhenAReactorReadsNothingNeeded_AndAnOrderNeedsMetal()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.MatterMix, 1_000_000));
        OrderEngine.Order(engine, DefaultVessel.Component, 16_000, DefaultVessel.PressComponents, DefaultVessel.FactoryA);
        Assert.That(RandomPlayer.CheckRooms(engine), Does.Not.Contain("NothingNeeded"), "fixture: the kernel does not say so");

        OrderEngine.Room(engine, DefaultVessel.ReactorA).Wait = RoomWait.NothingNeeded;

        Assert.That(RandomPlayer.CheckRooms(engine), Does.Contain("reactor_a reads NothingNeeded").And.Contain("80000 of basic_metals"));
    }

    /// <summary>And one that says it lacks its sources while storage has one of them.</summary>
    [Test]
    public void TheRoomCheck_SaysSo_WhenAReactorReadsMissing_AndOneOfItsSourcesIsFree()
    {
        var engine = OrderEngine.WithHold();
        OrderEngine.Order(engine, DefaultVessel.Component, 16_000, DefaultVessel.PressComponents, DefaultVessel.FactoryA);
        Assert.That(RandomPlayer.CheckRooms(engine), Is.Null, "fixture: neither Matter Mix nor void dust, and it says so");

        engine.State.Vessel.Storages.Single(s => s.Id == DefaultVessel.ResourceStorage).Stock.Add(new StoredItem(DefaultVessel.Hydrogen, 100_000));

        Assert.That(RandomPlayer.CheckRooms(engine), Does.Contain("reactor_a reads MissingMaterial").And.Contain("hydrogen free"));
    }

    /// <summary>The batch check can fail: a batch for a need made larger by hand than the need takes, and then than its line allows.</summary>
    [Test]
    public void TheBatchCheck_SaysSo_WhenABatchForANeedIsLargerThanTheNeed_OrThanItsLine()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.MatterMix, 1_000_000));
        OrderEngine.Order(engine, DefaultVessel.Component, 16_000, DefaultVessel.PressComponents, DefaultVessel.FactoryA);
        engine.Advance(1);
        var reactor = OrderEngine.Room(engine, DefaultVessel.ReactorA);
        Assert.That(reactor.Batch, Is.Not.Null, "fixture: the reactor answers the factory's need");
        Assert.That(RandomPlayer.CheckBatches(engine), Is.Null, "fixture: with the batch the kernel called");

        reactor.Batch!.Lots += 1;
        Assert.That(RandomPlayer.CheckBatches(engine), Does.Contain("reactor_a called").And.Contain("for a need of"));

        reactor.Batch.Lots = 501;
        Assert.That(RandomPlayer.CheckBatches(engine), Does.Contain("which no line of its program asks for"));
    }

    /// <summary>
    /// A room answers the need there is when it is asked, and a room asked after it can end that need in the same tick
    /// (issue #119). Alpha's queued work takes half the Components, Beta makes more for the two bulkheads Gamma waits to
    /// load for, and Gamma then loads for one and waits no more. The check knew the need before the tick and after it, and
    /// both are nothing.
    /// </summary>
    [Test]
    public void TheBatchCheck_Passes_ABatchForWhatARoomAskedLaterWasStillWaitingFor()
    {
        var engine = LastPartsOfThree();

        Assert.That(RandomPlayer.CheckBatchesOfATick(engine), Is.Null);

        var kits = new[] { DefaultVessel.FactoryA, DefaultVessel.FactoryB, DefaultVessel.FactoryC }
            .Select(f => OrderEngine.Room(engine, f).Batch?.Lots);
        Assert.That(kits, Is.EqualTo(new int?[] { 1, 4, 1 }), "fixture: Beta made for Gamma's need, and Gamma then loaded for one");
        Assert.That(OrderEngine.Room(engine, DefaultVessel.FactoryC).Standing, Is.Empty, "fixture");
    }

    /// <summary>And the need as it was when the room was asked is still a limit: a second batch passes it.</summary>
    [Test]
    public void TheBatchCheck_SaysSo_WhenABatchIsLargerThanWhatARoomAskedLaterWasWaitingFor()
    {
        var engine = LastPartsOfThree();

        Assert.That(RandomPlayer.CheckBatchesOfATick(engine, () => OrderEngine.Room(engine, DefaultVessel.FactoryB).Batch!.Lots += 1),
            Is.EqualTo("factory_b called 5 lots of component for a need of 4000"));
    }

    /// <summary>The tick before that one: eight Components, four of them for Alpha's order, and Gamma waiting for eight.</summary>
    private static SimulationEngine LastPartsOfThree()
    {
        var engine = OrderEngine.WithFactoryBeta(
            new ItemAmount(DefaultVessel.BasicMetals, 20_000_000), new ItemAmount(DefaultVessel.Component, 4_000));
        OrderEngine.Room(engine, DefaultVessel.FactoryC).Built = true;
        OrderEngine.Order(engine, OrderEngine.Bulkhead, 1_000, OrderEngine.AssembleBulkheads, DefaultVessel.FactoryA);
        var hold = engine.State.Vessel.Storages.Single(s => s.Id == DefaultVessel.ResourceStorage).Stock;
        hold.RemoveAll(s => s.Item == DefaultVessel.Component);
        OrderEngine.Run(engine, DefaultVessel.FactoryC, "Bulkheads",
            SpecPrograms.Job(new SetJob(OrderEngine.Bulkhead, SpecPrograms.FullRuns(2))), SpecPrograms.LoadWhatJobNeeds);
        OrderEngine.Run(engine, DefaultVessel.FactoryB, "Nothing");
        engine.Advance(1);
        Assert.That(OrderEngine.Room(engine, DefaultVessel.FactoryC).Standing,
            Is.EqualTo(new[] { new ProgramTask(OrderEngine.AssembleBulkheads, 2) }), "fixture");
        OrderEngine.Run(engine, DefaultVessel.FactoryB, "Parts only",
            SpecPrograms.Job(new SetJob(DefaultVessel.Component, SpecPrograms.UpToNeed(5))), SpecPrograms.LoadWhatJobNeeds);
        hold.Add(new StoredItem(DefaultVessel.Component, 8_000));
        return engine;
    }

    /// <summary>
    /// The player breaks a ring of two though a third factory stands idle beside it, whose program answers no need.
    /// </summary>
    [Test]
    public void ThePlayer_BreaksARingOfTwoFactories_BesideAThirdThatStandsIdle()
    {
        var engine = OrderEngine.WithFactoryBeta(
            new ItemAmount(DefaultVessel.BasicMetals, 20_000_000), new ItemAmount(DefaultVessel.Component, 8_000));
        OrderEngine.Room(engine, DefaultVessel.FactoryC).Built = true;
        OrderEngine.TakesQueuedWorkOnly(engine, DefaultVessel.FactoryA, DefaultVessel.FactoryB, DefaultVessel.FactoryC);
        OrderEngine.Order(engine, OrderEngine.Bulkhead, 1_000, OrderEngine.AssembleBulkheads, DefaultVessel.FactoryA);
        OrderEngine.Order(engine, OrderEngine.Bulkhead, 1_000, OrderEngine.AssembleBulkheads, DefaultVessel.FactoryB);
        engine.State.Vessel.Storages.Single(s => s.Id == DefaultVessel.ResourceStorage).Stock.RemoveAll(s => s.Item == DefaultVessel.Component);
        OrderEngine.Order(engine, DefaultVessel.Component, 16_000, DefaultVessel.PressComponents, DefaultVessel.FactoryA);
        OrderEngine.Order(engine, DefaultVessel.Component, 16_000, DefaultVessel.PressComponents, DefaultVessel.FactoryB);
        engine.Advance(2);
        Assert.That(OrderEngine.WaitLine(engine, DefaultVessel.FactoryA), Does.EndWith("ARE WAITING ON EACH OTHER"), "fixture");
        Assert.That(OrderEngine.Room(engine, DefaultVessel.FactoryC).Wait, Is.EqualTo(RoomWait.NoOrders), "fixture: idle");

        Assert.That(RandomPlayer.FinishOrders(engine), Is.Null);
    }

    /// <summary>And the task a batch was loaded for left standing beside it, which would make its goods twice.</summary>
    [Test]
    public void TheBatchCheck_SaysSo_WhenTheTaskOfABatchStillStands()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.MatterMix, 1_000_000));
        OrderEngine.Order(engine, DefaultVessel.Component, 16_000, DefaultVessel.PressComponents, DefaultVessel.FactoryA);
        engine.Advance(1);
        OrderEngine.Room(engine, DefaultVessel.ReactorA).Standing.Add(new ProgramTask(DefaultVessel.SeparateBasic, 1));

        Assert.That(RandomPlayer.CheckBatches(engine), Does.Contain("reactor_a has a batch and the task it was loaded for still standing"));
    }

    /// <summary>
    /// Reactor Alpha's order is held while its first kit of Matter Mix is on the feed, so the cut call
    /// brings it back to storage by itself; everything else that was free is ejected, and Reactor Beta is
    /// given an order for the same metal. Returns the engine one tick on, the Matter Mix still aboard.
    /// </summary>
    private static SimulationEngine ACallCutShort_AndAnotherRoomWaitingForItsCargo()
    {
        var engine = OrderEngine.WithReactorBeta(new ItemAmount(DefaultVessel.MatterMix, 500_000));
        var first = OrderEngine.Order(engine, DefaultVessel.BasicMetals, 100_000, DefaultVessel.SeparateBasic, DefaultVessel.ReactorA);
        for (var tick = 0; tick < 20 && !OrderEngine.Hauls(engine, HaulPurpose.Call).Any(h => h.LoadedQuantity > 0); tick++)
        {
            engine.Advance(1);
        }

        Assert.That(engine.Execute(new HoldOrder(first.Id)), Is.TypeOf<CommandAccepted>());
        Assert.That(engine.Execute(new EjectStock(DefaultVessel.MatterMix, engine.Free(DefaultVessel.ResourceStorage, DefaultVessel.MatterMix))),
            Is.TypeOf<CommandAccepted>());
        OrderEngine.Order(engine, DefaultVessel.BasicMetals, 50_000, DefaultVessel.SeparateBasic, DefaultVessel.ReactorB);
        engine.Advance(1);
        Assert.That(OrderEngine.Hauls(engine, HaulPurpose.Call).Single().LoadedQuantity, Is.GreaterThan(0), "fixture: Matter Mix is aboard the cut call");
        return engine;
    }

    /// <summary>
    /// The outcome check can fail (ruling R17): a room made to say by hand that nobody is making the
    /// Matter Mix a cut call is bringing back fails it once that Matter Mix reaches storage.
    /// </summary>
    [Test]
    public void TheOutcomeCheck_SaysSo_WhenWhatARoomSaidNobodyWasMaking_ThenArrivesFromWhatWasAboard()
    {
        var engine = ACallCutShort_AndAnotherRoomWaitingForItsCargo();
        var factory = OrderEngine.Room(engine, DefaultVessel.FactoryA);
        factory.Wait = RoomWait.MissingMaterial;
        factory.Missing = new ItemAmount(DefaultVessel.MatterMix, 1);
        factory.SomebodyIsMakingIt = false;

        Assert.That(RandomPlayer.WatchArrivals(engine, 40), Does.Contain("factory_a said at tick").And.Contain("nobody was making matter_mix"));
    }

    /// <summary>
    /// And it finds nothing false in the kernel's own words over the same world (Task 12, C): Reactor
    /// Beta says the Matter Mix is on its way, and it lands in storage.
    /// </summary>
    [Test]
    public void TheOutcomeCheck_FindsNothingFalse_WhenACallCutShortBringsItsCargoBack()
    {
        var engine = ACallCutShort_AndAnotherRoomWaitingForItsCargo();
        var loaded = OrderEngine.Hauls(engine, HaulPurpose.Call).Single().LoadedQuantity;

        Assert.That(RandomPlayer.WatchArrivals(engine, 40), Is.Null);
        Assert.That(OrderEngine.InHold(engine, DefaultVessel.MatterMix), Is.EqualTo(loaded), "fixture: what the cut call had loaded is back in storage");
        Assert.That(OrderEngine.Room(engine, DefaultVessel.ReactorB).Wait, Is.EqualTo(RoomWait.MissingMaterial), "fixture: short of a kit, Beta still waits");
    }

    /// <summary>
    /// Item 2's world (fix round 1): a call held, released and called again for the same job, its first
    /// cargo still aboard and more than the new batch needs, while the new call goes on loading out of
    /// storage, and Reactor Beta waiting for Matter Mix.
    /// </summary>
    private static SimulationEngine ACallCalledAgain_WithItsOldCargoGoingHome()
    {
        var engine = OrderEngine.WithReactorBeta(new ItemAmount(DefaultVessel.MatterMix, 750_000));
        var first = OrderEngine.Order(engine, DefaultVessel.BasicMetals, 50_000, DefaultVessel.SeparateBasic, DefaultVessel.ReactorA);
        for (var tick = 0; tick < 20 && !OrderEngine.Hauls(engine, HaulPurpose.Call).Any(h => h.LoadedQuantity > 0); tick++)
        {
            engine.Advance(1);
        }

        Assert.That(engine.Execute(new HoldOrder(first.Id)), Is.TypeOf<CommandAccepted>());
        Assert.That(engine.Execute(new ReleaseOrder(first.Id)), Is.TypeOf<CommandAccepted>());
        engine.Advance(1);
        Assert.That(engine.Execute(new EjectStock(DefaultVessel.MatterMix, engine.Free(DefaultVessel.ResourceStorage, DefaultVessel.MatterMix))),
            Is.TypeOf<CommandAccepted>());
        OrderEngine.Order(engine, DefaultVessel.BasicMetals, 50_000, DefaultVessel.SeparateBasic, DefaultVessel.ReactorB);
        Assert.That(OrderEngine.Hauls(engine, HaulPurpose.Call).Count(h => h.Transfer.To == DefaultVessel.ReactorABuffer), Is.EqualTo(2),
            "fixture: the first call, cut short, and the second, beside it");
        return engine;
    }

    /// <summary>
    /// The witness has to be able to see each wrong it watches for: a bot gone from the roster, one built otherwise than
    /// anybody made it, one that stands in the hangar and says it does not, and a unit nobody made.
    /// </summary>
    [Test]
    public void TheBotWitness_SaysSo_WhenABotIsLost_Rebuilt_Misplaced_OrOneTooMany() => Assert.Multiple(() =>
    {
        Assert.That(After(_ => { }), Is.Null, "fixture: nothing is wrong yet");
        Assert.That(After(state => state.Bots.Bots.RemoveAt(0)), Does.StartWith("the roster has bots 2, and there are 1, 2"));
        Assert.That(After(state => state.Bots.Bots[0].Build = state.Bots.Bots[0].Build.With("tool", null)), Does.StartWith("bot 1 is fitted"));
        Assert.That(After(state => state.Bots.Bots[0].Hangar = null), Does.EndWith("by what moved it is in the hangar"));
        Assert.That(After(state => Units(state, 1_000)), Does.Contain("that no factory made or refitted"));
        Assert.That(After(state => Units(state, -1_000)), Does.Contain("2 bots of it never left"));

        static string? After(Action<WorldState> wrong)
        {
            var engine = OrderEngine.WithHold();
            Roster.Put(engine.State, engine.Catalog, DefaultVessel.Hangar, DefaultVessel.Hauler, 2);
            var witness = new BotWitness(engine);
            wrong(engine.State);
            return witness.Follow(engine, Array.Empty<TaskInstance>());
        }

        static void Units(WorldState state, long more)
        {
            var stock = state.Vessel.Storages.Single(s => s.Id == DefaultVessel.Hangar).Stock;
            var at = stock.FindIndex(s => s.Item == DefaultVessel.Hauler);
            stock[at] = stock[at] with { Amount = stock[at].Amount + more };
        }
    });

    /// <summary>
    /// Fix round 1, item 4: the outcome check counted every load out of storage after a room spoke as
    /// supply, so the second call's loads hid the first call's cargo coming home. Made to say by hand that
    /// nobody is making the Matter Mix, Factory Alpha is caught once that cargo lands.
    /// </summary>
    [Test]
    public void TheOutcomeCheck_SaysSo_WhenWhatARoomSaidNobodyWasMaking_ArrivesBesideASecondCallLoadingOutOfStorage()
    {
        var engine = ACallCalledAgain_WithItsOldCargoGoingHome();
        var factory = OrderEngine.Room(engine, DefaultVessel.FactoryA);
        factory.Wait = RoomWait.MissingMaterial;
        factory.Missing = new ItemAmount(DefaultVessel.MatterMix, 1);
        factory.SomebodyIsMakingIt = false;

        Assert.That(RandomPlayer.WatchArrivals(engine, 60), Does.Contain("factory_a said at tick").And.Contain("nobody was making matter_mix"));
    }

    /// <summary>And it finds nothing false in the kernel's own words over the same world: Reactor Beta says the Matter Mix is on its way.</summary>
    [Test]
    public void TheOutcomeCheck_FindsNothingFalse_WhenACallCalledAgainSendsItsOldCargoHome()
    {
        var engine = ACallCalledAgain_WithItsOldCargoGoingHome();
        var toLoad = OrderEngine.Hauls(engine, HaulPurpose.Call).Sum(h => (h.Transfer.Quantity ?? 0) - h.LoadedQuantity);
        var inHold = OrderEngine.InHold(engine, DefaultVessel.MatterMix);

        Assert.That(RandomPlayer.WatchArrivals(engine, 60), Is.Null);
        Assert.That(OrderEngine.InHold(engine, DefaultVessel.MatterMix), Is.GreaterThan(inHold - toLoad), "fixture: the old cargo reached storage");
    }
}
