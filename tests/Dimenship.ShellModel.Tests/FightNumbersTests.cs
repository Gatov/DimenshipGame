using System.Collections.Concurrent;
using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// What the shipped numbers of a fight were tuned to (<c>2026-12-29-fighter-programs-worth-writing-design.md</c>, Decisions 1 and 3; the reasons are in
/// <c>docs/design/balance.md</c>). A fight's numbers have no meaning one by one: a drone that turns a little quicker makes circling worthless, and nothing else
/// would say so. So a retune of a weapon, a plate, a drone or a preset is held to these.
/// <para>
/// Each is of Haulers on the basic set, a pair unless it says one, over <see cref="Seeds"/> swarms of every site. What they do not say: a program a player
/// writes may well be the best at both sites, and one that circles and never leaves nearly is. Two crews are measured by <see cref="Metal"/>, one number for
/// the bill the player reads: the metal that landed as Scrap, less the metal REPAIR takes, less what building the lost bots anew would take. The bill has no
/// price for a lost bot, and two crews of which one is lost cannot be compared without one.
/// </para>
/// <para>
/// They take some ten seconds together, so they are quick tests and not the Medium ones the spec foresaw: a retune is held on every edit.
/// </para>
/// </summary>
public class FightNumbersTests
{
    /// <summary>Few enough to fly in seconds, and enough for every bound but those that say <see cref="Many"/>.</summary>
    private const int Seeds = 400;

    /// <summary>For two crews that are close, whose lead over fewer swarms is as much the draw's as the numbers'.</summary>
    private const int Many = 2_000;

    private static readonly ContentCatalog Catalog = Vessel.Catalog;
    private static readonly StratumDefinition Wreck = Site("ship_wreck");
    private static readonly StratumDefinition Freighter = Site("lost_freighter");
    private static readonly FittingId PulseGun = new("pulse_gun_mk1");
    private static readonly FittingId RailGun = new("rail_gun_mk1");

    /// <summary>The programs a player is offered for a fighter, with nothing written.</summary>
    private static readonly IReadOnlyList<FacilityProgram> Presets = Catalog.Programs.Where(p => p.For == ProgramFor.OfPurpose(Fights.Fighting)).ToList();

    private static readonly FacilityProgram Basic = Fights.Fighter;

    /// <summary>Basic Fighter without its armour line: it goes home only once it cannot fire.</summary>
    private static readonly FacilityProgram Stays = Basic with
    {
        Rules = Basic.Rules.Select(r => r.Name == "Go home" ? r with { Body = r.Body.Skip(1).ToArray() } : r).ToArray(),
    };

    /// <summary>Basic Fighter with one number changed: it goes home under 15 % of armour where it shipped with 30.</summary>
    private static readonly FacilityProgram FleesUnder15 = Fights.FleeingUnder(Basic, 15);

    /// <summary>Basic Fighter without a line that leaves at all.</summary>
    private static readonly FacilityProgram NeverLeaves = Fights.ToTheEnd;

    private static readonly ConcurrentDictionary<(StratumId, FittingId, FacilityProgram, int, int), IReadOnlyList<Fight>> Flown = new();

    /// <summary>One fight's outcome: how many drones it met, whether they all fell, how many did not, what the crew is left with, and whether anything broke or anybody is gone.</summary>
    private sealed record Fight(int Drones, int Left, bool Won, long Metal, bool Unhurt, int BotsLost);

    private static StratumDefinition Site(string id) => Catalog.Stratum(new StratumId(id))!;

    private static IReadOnlyList<StratumDefinition> SitesWithASwarm => Catalog.Strata.Where(s => s.Field?.Swarm is not null).ToList();

    private static IReadOnlyList<Fight> Fly(StratumDefinition site, FacilityProgram program, FittingId? gun = null, int bots = 2, int seeds = Seeds) =>
        Flown.GetOrAdd((site.Id, gun ?? PulseGun, program, bots, seeds), _ =>
        {
            var member = new CrewMember(With(gun ?? PulseGun), program);
            var crew = Enumerable.Repeat(member, bots).ToArray();
            return Enumerable.Range(1, seeds).AsParallel().AsOrdered()
                .Select(seed => Outcome(FieldRun.Of(site, Runs.Dock, crew, Catalog, (ulong)seed), member.Build, bots)).ToList();
        });

    private static BotBuild With(FittingId gun) =>
        Fights.Build with { Sockets = Fights.Build.Sockets.Select(s => s.Socket == "tool" ? s with { Fitting = gun } : s).ToArray() };

    private static Fight Outcome(FieldRun run, BotBuild build, int bots)
    {
        var trip = Fights.Over(run) with { Bots = Enumerable.Range(1, bots).Select(n => new BotId(n)).ToArray(), Builds = Enumerable.Repeat(build, bots).ToArray() };
        var bill = FightBill.Of(trip, Catalog)!;
        return new Fight(
            run.Drones.Count, Enumerable.Range(0, run.Drones.Count).Count(d => run.DroneDownAt(d) is null), !run.Lost && Enumerable.Range(0, run.Drones.Count).All(d => run.DroneDownAt(d) is not null),
            MetalIn(bill.Landed) - MetalIn(bill.Repair) - (bill.BotsLost * ANewBot(build)), bill.Repair.Count == 0 && bill.BotsLost == 0, bill.BotsLost);
    }

    /// <summary>Metal as it is, and Scrap as the metal a recycler makes of it.</summary>
    private static long MetalIn(IEnumerable<ItemAmount> amounts) => amounts.Sum(a =>
    {
        var recycled = Catalog.Schematics.All.FirstOrDefault(s => s.Output.Item == Metals && s.Inputs.Count == 1 && s.Inputs[0].Item == a.Item);
        return recycled is null ? a.Quantity : a.Quantity * recycled.Output.Quantity / recycled.Inputs[0].Quantity;
    });

    private static readonly ItemId Metals = new("basic_metals");

    private static long ANewBot(BotBuild build) => MetalIn(JobRecipe.Of(Catalog, new Assemble(new BotDesign(build, null))).Inputs);

    /// <summary>The mean of a crew's fights, in kilograms of metal.</summary>
    private static long Metal(IReadOnlyList<Fight> fights) => fights.Sum(f => f.Metal) / fights.Count / 1000;

    private static int Won(IReadOnlyList<Fight> fights) => 100 * fights.Count(f => f.Won) / fights.Count;

    /// <summary>The fights against the fewest drones the site grows, and against the most.</summary>
    private static (IReadOnlyList<Fight> Fewest, IReadOnlyList<Fight> Most) BySize(StratumDefinition site, IReadOnlyList<Fight> fights) =>
        (fights.Where(f => f.Drones == site.Field!.Swarm!.Fewest).ToList(), fights.Where(f => f.Drones == site.Field!.Swarm!.Most).ToList());

    [Test]
    public void BasicFighter_WinsSomeFightsAtEverySite_AndNotAllOfThem()
    {
        foreach (var site in SitesWithASwarm)
        {
            Assert.That(Won(Fly(site, Basic)), Is.InRange(15, 85), site.Label);
        }
    }

    /// <summary>A program for a build beats the one that is for none, whichever gun the build has, and at each site.</summary>
    [Test]
    public void ForEveryWeapon_APresetDoesBetterThanBasicFighter_OnTheSameBuild()
    {
        var guns = Catalog.Fittings.Where(f => f.Tool?.Weapon is not null).Select(f => f.Id).ToList();
        Assert.That(guns, Is.EquivalentTo(new[] { PulseGun, RailGun }), "a new weapon needs a preset that is better on it");

        foreach (var (gun, site) in guns.SelectMany(gun => SitesWithASwarm.Select(site => (gun, site))))
        {
            Assert.That(Presets.Max(p => Metal(Fly(site, p, gun))), Is.GreaterThan(Metal(Fly(site, Basic, gun)) + 10), $"{gun} at {site.Label}");
        }
    }

    /// <summary>
    /// Only an enemy that behaves otherwise makes another program the right one, so a swarm the same preset is best against has no reason to be. It is of
    /// Pulse Guns: with Rail Guns Take Turns and Stand Off are level at the wreck.
    /// </summary>
    [Test]
    public void WithPulseGuns_ThePresetThatIsBestAtOneSite_IsNotTheBestAtTheOther()
    {
        string Best(StratumDefinition site) => Presets.MaxBy(p => Metal(Fly(site, p)))!.Label;

        Assert.That((Best(Wreck), Best(Freighter)), Is.EqualTo(("Take Turns", "Focus Fire")));
    }

    /// <summary>The spec's first anti-goal: a tactic, or a line taken out, that wins alone would leave nothing to write after it.</summary>
    [Test]
    public void NoOneLineChangedInBasicFighter_IsBestAtBothSites()
    {
        var changed = new[] { Flying("circle"), Flying("break_distance"), FleesUnder15, Stays, NeverLeaves };

        foreach (var (gun, program) in new[] { PulseGun, RailGun }.SelectMany(gun => changed.Select(p => (gun, p))))
        {
            Assert.That(
                SitesWithASwarm.Max(site => Presets.Max(p => Metal(Fly(site, p, gun))) - Metal(Fly(site, program, gun))), Is.GreaterThan(10),
                $"{gun}: {program.Rules.Count} rules, {program.Id}");
        }
    }

    /// <summary>
    /// The number a program may put on a tactic (Decision 11), added alone, for either gun and whatever it says. It is what holds the most a tactic
    /// allows in <c>tactics.json</c>: a Rail Gun told to stay a quarter past its best range is out of every drone's reach, and nothing else would be left
    /// to write.
    /// </summary>
    [Test]
    public void NoNumberAlone_IsBestAtBothSites()
    {
        foreach (var tactic in Catalog.Tactics.Where(t => t.Range is not null))
        {
            // The most is flown whatever it is: a step of ten from the least could pass over the one number the test is about.
            var (least, most) = (tactic.Range!.Least, tactic.Range.Most);
            foreach (var percent in Enumerable.Range(least, most - least + 1).Where(p => (p - least) % 10 == 0 || p == most))
            {
                foreach (var gun in new[] { PulseGun, RailGun })
                {
                    var program = Flying(tactic.Id.Value, percent);
                    Assert.That(
                        SitesWithASwarm.Any(site => Presets.Max(p => Metal(Fly(site, p, gun))) > Metal(Fly(site, program, gun)) + 10), Is.True,
                        $"{gun}: {tactic.Label} at {percent} %");
                }
            }
        }
    }

    /// <summary>What the number is for: the one gun is worth holding off with, and the other is flown out of its own fight.</summary>
    [Test]
    public void StandOff_IsAheadOfBasicFighterWithARailGun_AndBehindItWithAPulseGun_AtEverySite()
    {
        var standOff = Presets.Single(p => p.Id == new ProgramId("stand_off"));

        foreach (var site in SitesWithASwarm)
        {
            Assert.That(Metal(Fly(site, standOff, RailGun)), Is.GreaterThan(Metal(Fly(site, Basic, RailGun)) + 10), $"Rail Gun at {site.Label}");
            Assert.That(Metal(Fly(site, standOff, PulseGun)), Is.LessThan(Metal(Fly(site, Basic, PulseGun)) - 40), $"Pulse Gun at {site.Label}");
        }
    }

    /// <summary>
    /// A crew is two, and the second bot has to be worth building. A lone bot whose gun reaches further than the drones' wins every fight on a program that
    /// backs off before they reach it, so this is what holds the distance Take Turns breaks away at.
    /// </summary>
    [Test]
    public void OneBotAlone_IsBehindAPair_AndWinsHardlyAFightAtTheFreighter()
    {
        foreach (var (gun, site) in new[] { PulseGun, RailGun }.SelectMany(gun => SitesWithASwarm.Select(site => (gun, site))))
        {
            Assert.That(
                Presets.Max(p => Metal(Fly(site, p, gun, bots: 1))), Is.LessThan(Presets.Max(p => Metal(Fly(site, p, gun))) - 40), $"{gun} at {site.Label}");
        }

        Assert.That(Presets.Max(p => Won(Fly(Freighter, p, RailGun, bots: 1))), Is.LessThan(20));
    }

    private static FacilityProgram Flying(string tactic, int? percent = null) => Basic with
    {
        Rules = Basic.Rules.Select(r => r.Name == "Fight" ? r with { Body = r.Body.Append(new SetTactics(new TacticId(tactic), percent)).ToArray() } : r).ToArray(),
    };

    /// <summary>
    /// Two bots with rail guns that hold their ground, and one line between the two pairs: whether a bot picks the drone its partner has, or one it has not.
    /// Both pairs lose metal at the freighter, and the one that spreads loses less.
    /// </summary>
    [Test]
    public void TwoBotsOnOneDrone_AreAheadAtOneSite_AndBehindAtTheOther()
    {
        long Pair(StratumDefinition site, SortOrder locks) => Metal(Fly(site, locks == SortOrder.High ? Focuses : Spreads, RailGun, seeds: Many));

        Assert.That(Pair(Wreck, SortOrder.High), Is.GreaterThan(Pair(Wreck, SortOrder.Low) + 10), Wreck.Label);
        Assert.That(Pair(Freighter, SortOrder.High), Is.LessThan(Pair(Freighter, SortOrder.Low) - 10), Freighter.Label);
    }

    private static readonly FacilityProgram Focuses = Picking(SortOrder.High);
    private static readonly FacilityProgram Spreads = Picking(SortOrder.Low);

    private static FacilityProgram Picking(SortOrder locks) => Stays with
    {
        Rules = Stays.Rules.Select(r => r.Name != "Fight" ? r : r with
        {
            Body = new RuleStep[]
            {
                new Branch(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new SetTarget(new TargetKindId("enemy"), new TargetStage[] { new SortBy("locks", locks), new SortBy("distance", SortOrder.Low) }) }, null),
            },
        }).ToArray(),
    };

    /// <summary>
    /// Basic Fighter's armour line is the one retreat every player meets first. Against the freighter's most drones it saves more than the fight would bring,
    /// and against the wreck's most it gives a won fight away. It is a gamble and no rule: nobody aboard counts the drones, and over every size a swarm has,
    /// the line costs more than it saves at both sites.
    /// </summary>
    [Test]
    public void LeavingInTime_IsRightAgainstOneSwarm_AndWrongAgainstAnother()
    {
        long Most(StratumDefinition site, FacilityProgram program) => Metal(BySize(site, Fly(site, program, seeds: Many)).Most);

        foreach (var stays in new[] { Stays, NeverLeaves })
        {
            Assert.That(Most(Freighter, Basic), Is.GreaterThan(Most(Freighter, stays) + 40), Freighter.Label);
            Assert.That(Most(Wreck, Basic), Is.LessThan(Most(Wreck, stays) - 40), Wreck.Label);
        }
    }

    /// <summary>
    /// How many drones a seed grows is luck, and luck alone neither gives every crew the fight nor takes it. The fewest cost a crew that stays a plate now
    /// and then; a preset beats them unhurt.
    /// </summary>
    [Test]
    public void TheFewestDrones_AreNotFreeToACrewThatStays_AndTheMost_AreNotHopeless()
    {
        foreach (var site in SitesWithASwarm)
        {
            var fewest = BySize(site, Fly(site, Stays)).Fewest;
            Assert.That(100 * fewest.Count(f => f.Unhurt) / fewest.Count, Is.LessThan(95), $"{site.Label}: a pair that stays breaks nothing");
            Assert.That(Presets.Max(p => Won(BySize(site, Fly(site, p)).Most)), Is.AtLeast(20), $"{site.Label}: no preset wins against the most");
        }
    }

    /// <summary>A crew is lost by a program that never leaves, often enough at the freighter's most to be seen, and by one that ships hardly ever.</summary>
    [Test]
    public void ACrewIsLost_ByAProgramThatNeverLeaves_AndHardlyEverByAPreset()
    {
        var never = BySize(Freighter, Fly(Freighter, NeverLeaves)).Most;
        Assert.That(100 * never.Count(f => f.BotsLost == 2) / never.Count, Is.InRange(20, 90));

        foreach (var (site, preset) in SitesWithASwarm.SelectMany(site => Presets.Select(p => (site, p))))
        {
            Assert.That(Fly(site, preset).Count(f => f.BotsLost > 0), Is.AtMost(Seeds / 50), $"{preset.Label} at {site.Label}");
        }
    }

    /// <summary>
    /// The first fight finds a player who has written nothing, and is what they learn to write by (<c>2026-12-31-three-drones-and-a-lower-line-design.md</c>): it is lost
    /// more often than won, by one drone and with nobody lost, and one number lowered in the shipped program wins it. Lost by more it would ask for a better gun, and
    /// won at once it would ask for nothing.
    /// </summary>
    [Test]
    public void TheFirstFight_IsLostByOneDroneWithNothingWritten_AndWonByALowerArmourLine()
    {
        var first = Fly(Wreck, Basic);
        var lost = first.Where(f => !f.Won).ToList();
        var lowered = Fly(Wreck, FleesUnder15);

        Assert.That(first.Concat(lowered).Select(f => f.Drones), Is.All.EqualTo(3));
        Assert.That(first.Concat(lowered).Sum(f => f.BotsLost), Is.Zero);
        Assert.That(Won(first), Is.InRange(25, 50));
        Assert.That(100 * lost.Count(f => f.Left == 1) / lost.Count, Is.AtLeast(85), "lost by one drone");
        Assert.That(Won(lowered), Is.AtLeast(85));
    }

    /// <summary>With every gun, some fights stay open to the best program that ships, or the better gun would end the writing of programs.</summary>
    [Test]
    public void NoGunAndPreset_WinEveryFightAtTheFreighter()
    {
        foreach (var gun in new[] { PulseGun, RailGun })
        {
            Assert.That(Presets.Max(p => Won(BySize(Freighter, Fly(Freighter, p, gun)).Most)), Is.LessThan(90), gun.Value);
        }
    }
}
