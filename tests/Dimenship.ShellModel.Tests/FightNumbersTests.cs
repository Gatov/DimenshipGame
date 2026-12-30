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
/// would say so. So a retune of a weapon, a plate, a drone or a preset is held to these, and one that fails here has brought back a single best program.
/// <para>
/// Each is of a pair of Haulers on the basic set, over <see cref="Seeds"/> swarms of every site. Two crews are measured by <see cref="Metal"/>, one number for
/// the bill the player reads: the metal that landed as Scrap, less the metal REPAIR takes, less what building the lost bots anew would take. The bill has no
/// price for a lost bot, and two crews of which one is lost cannot be compared without one.
/// </para>
/// <para>
/// They take a second or two together, so they are quick tests and not the Medium ones the spec foresaw: a retune is held on every edit.
/// </para>
/// </summary>
public class FightNumbersTests
{
    /// <summary>Enough that the closest of these holds by several times its own error, and few enough to fly in seconds.</summary>
    private const int Seeds = 400;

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

    /// <summary>Basic Fighter without a line that leaves at all.</summary>
    private static readonly FacilityProgram NeverLeaves = Fights.ToTheEnd;

    private static readonly ConcurrentDictionary<(StratumId, FittingId, FacilityProgram), IReadOnlyList<Fight>> Flown = new();

    /// <summary>One fight's outcome: how many drones it met, whether they all fell, what the pair is left with, and whether anything broke or anybody is gone.</summary>
    private sealed record Fight(int Drones, bool Won, long Metal, bool Unhurt, int BotsLost);

    private static StratumDefinition Site(string id) => Catalog.Stratum(new StratumId(id))!;

    private static IReadOnlyList<StratumDefinition> SitesWithASwarm => Catalog.Strata.Where(s => s.Field?.Swarm is not null).ToList();

    private static IReadOnlyList<Fight> Fly(StratumDefinition site, FacilityProgram program, FittingId? gun = null) =>
        Flown.GetOrAdd((site.Id, gun ?? PulseGun, program), _ =>
        {
            var member = new CrewMember(With(gun ?? PulseGun), program);
            return Enumerable.Range(1, Seeds).AsParallel().AsOrdered()
                .Select(seed => Outcome(FieldRun.Of(site, Runs.Dock, new[] { member, member }, Catalog, (ulong)seed), member.Build)).ToList();
        });

    private static BotBuild With(FittingId gun) =>
        Fights.Build with { Sockets = Fights.Build.Sockets.Select(s => s.Socket == "tool" ? s with { Fitting = gun } : s).ToArray() };

    private static Fight Outcome(FieldRun run, BotBuild build)
    {
        var bill = FightBill.Of(Fights.Over(run) with { Bots = new[] { new BotId(1), new BotId(2) }, Builds = new[] { build, build } }, Catalog)!;
        return new Fight(
            run.Drones.Count, !run.Lost && Enumerable.Range(0, run.Drones.Count).All(d => run.DroneDownAt(d) is not null),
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

    /// <summary>Only an enemy that behaves otherwise makes another program the right one, so a swarm the same preset is best against has no reason to be.</summary>
    [Test]
    public void ThePresetThatIsBestAtOneSite_IsNotTheBestAtTheOther()
    {
        string Best(StratumDefinition site) => Presets.MaxBy(p => Metal(Fly(site, p)))!.Label;

        Assert.That((Best(Wreck), Best(Freighter)), Is.EqualTo(("Take Turns", "Focus Fire")));
    }

    /// <summary>
    /// Two bots with rail guns that hold their ground, and one line between the two pairs: whether a bot picks the drone its partner has, or one it has not.
    /// </summary>
    [Test]
    public void TwoBotsOnOneDrone_AreAheadAtOneSite_AndBehindAtTheOther()
    {
        long Pair(StratumDefinition site, SortOrder locks) => Metal(Fly(site, locks == SortOrder.High ? Focuses : Spreads, RailGun));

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
    /// and against the wreck's most it gives a won fight away.
    /// </summary>
    [Test]
    public void LeavingInTime_IsRightAgainstOneSwarm_AndWrongAgainstAnother()
    {
        long Most(StratumDefinition site, FacilityProgram program) => Metal(BySize(site, Fly(site, program)).Most);

        foreach (var stays in new[] { Stays, NeverLeaves })
        {
            Assert.That(Most(Freighter, Basic), Is.GreaterThan(Most(Freighter, stays) + 40), Freighter.Label);
            Assert.That(Most(Wreck, Basic), Is.LessThan(Most(Wreck, stays) - 40), Wreck.Label);
        }
    }

    /// <summary>How many drones a seed grows is luck, and luck alone neither gives a fight away nor takes it.</summary>
    [Test]
    public void TheFewestDrones_AreNotFree_AndTheMost_AreNotHopeless()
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

    /// <summary>The first fight finds a player who has written nothing.</summary>
    [Test]
    public void TheFirstFight_IsWonWithNothingWritten()
    {
        var first = BySize(Wreck, Fly(Wreck, Basic)).Fewest;

        Assert.That(first.Sum(f => f.BotsLost), Is.Zero);
        Assert.That(Won(first), Is.AtLeast(95));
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
