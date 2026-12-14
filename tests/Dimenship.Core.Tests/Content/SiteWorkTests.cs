using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// A site's work as the kernel derives it: a timed site's authored ticks, or a mining site's
/// whole number of sorties, each carrying one load, until the amount or the craft's hold runs out
/// (the space mining bot spec). Nothing here is saved; it is a function of the site and the pad.
/// </summary>
public class SiteWorkTests
{
    private static readonly ItemId MatterMix = new("matter_mix");

    private static StratumDefinition Rift(long amount = 80000) => new(
        new StratumId("rift"), "Rift", MissionKind.Mining,
        new[] { new ItemAmount(new ItemId("extraction_bot"), 1000) },
        new[] { new ItemAmount(MatterMix, amount) },
        TransitTicks: 20, WorkTicks: null, EnergyCost: 0, HazardPermille: 0, BotLimit: 2,
        Sortie: new SortiePlan(Load: 20000, Ticks: 40));

    private static StratumDefinition Archive() => new(
        new StratumId("archive"), "Archive", MissionKind.Investigation,
        Array.Empty<ItemAmount>(), new[] { new ItemAmount(MatterMix, 500) },
        TransitTicks: 20, WorkTicks: 200, EnergyCost: 0, HazardPermille: 0, BotLimit: 1);

    [Test]
    public void ARiftSite_IsFourSortiesOfForty_AndLandsEighty()
    {
        var work = SiteWork.Of(Rift(), craftHold: 100000);

        Assert.That(work.WorkTicks, Is.EqualTo(160));
        Assert.That(work.Sorties, Is.EqualTo(4));
        Assert.That(work.Amount, Is.EqualTo(80000));
        Assert.That(SiteWork.YieldsOf(Rift(), 100000), Is.EqualTo(new[] { new ItemAmount(MatterMix, 80000) }));
    }

    [Test]
    public void ACraftHoldBelowTheAmount_ShortensTheTrip_AndLandsOnlyTheHold()
    {
        var work = SiteWork.Of(Rift(), craftHold: 50000);

        Assert.That(work.Sorties, Is.EqualTo(3));
        Assert.That(work.WorkTicks, Is.EqualTo(120));
        Assert.That(work.Amount, Is.EqualTo(50000));
        Assert.That(SiteWork.YieldsOf(Rift(), 50000), Is.EqualTo(new[] { new ItemAmount(MatterMix, 50000) }));
    }

    [Test]
    public void AMissingHold_IsUncapped()
    {
        Assert.That(SiteWork.Of(Rift(), craftHold: null), Is.EqualTo(SiteWork.Of(Rift(), craftHold: 100000)));
    }

    [Test]
    public void ATimedSite_KeepsItsWorkTicks_AndItsYields()
    {
        var work = SiteWork.Of(Archive(), craftHold: 100000);

        Assert.That(work.WorkTicks, Is.EqualTo(200));
        Assert.That(work.Sorties, Is.EqualTo(0));
        Assert.That(SiteWork.YieldsOf(Archive(), 100000), Is.SameAs(Archive().Yields).Or.EqualTo(Archive().Yields));
    }

    [Test]
    public void RoundAt_AndRoundStart_Agree_ForEveryCount()
    {
        for (var bots = 1; bots <= 2; bots++)
        {
            for (var n = 1; n <= SiteWork.MaxSorties; n++)
            {
                var work = SiteWork.Of(Rift(n * 20000L), craftHold: null, bots);
                var rounds = work.Rounds;
                Assert.That(work.Sorties, Is.EqualTo(n));
                Assert.That(rounds, Is.EqualTo((n + bots - 1) / bots), $"n={n} bots={bots}");
                Assert.That(work.RoundStart(0), Is.EqualTo(0), $"n={n}");
                Assert.That(work.RoundStart(rounds), Is.EqualTo(1000), $"n={n}");

                for (var p = 0; p <= 1000; p++)
                {
                    var k = work.RoundAt(p);
                    Assert.That(k, Is.InRange(0, rounds - 1), $"n={n} p={p}");
                    Assert.That(work.RoundStart(k) <= p && (p < work.RoundStart(k + 1) || (k == rounds - 1 && p == 1000)),
                        Is.True, $"n={n} bots={bots} p={p} k={k}");
                }
            }
        }
    }

    [Test]
    public void TwoBotsToTheRift_WorkEightyTicks_AndTheTripIsOneHundredThirty()
    {
        var work = SiteWork.Of(Rift(), craftHold: 100000, bots: 2);

        Assert.That(work.WorkTicks, Is.EqualTo(80));
        Assert.That(work.Rounds, Is.EqualTo(2));
        Assert.That(work.Sorties, Is.EqualTo(4));
        Assert.That(work.Amount, Is.EqualTo(80000));
        Assert.That(work.Bots, Is.EqualTo(2));
        Assert.That(SimulationEngine.LaunchPreparationTicks + 2 * Rift().TransitTicks + work.WorkTicks, Is.EqualTo(130));
    }

    [Test]
    public void OneBot_IsTheSameWorkAsBefore()
    {
        var work = SiteWork.Of(Rift(), craftHold: 100000);

        Assert.That(work, Is.EqualTo(SiteWork.Of(Rift(), craftHold: 100000, bots: 1)));
        Assert.That(work, Is.EqualTo(new SiteWork(160, 4, 20000, MatterMix, 80000)), "the record a one-bot trip always had");
        Assert.That(work.WorkTicks, Is.EqualTo(160));
        Assert.That(work.Rounds, Is.EqualTo(work.Sorties));
        for (var k = 0; k <= work.Sorties; k++)
        {
            Assert.That(work.SortiesIn(k), Is.EqualTo(k < work.Sorties ? 1 : 0), $"round {k}");
        }
    }

    [Test]
    public void ThreeSortiesTwoBots_TheLastRoundCarriesOne()
    {
        var work = SiteWork.Of(Rift(), craftHold: 50000, bots: 2);

        Assert.That(work.Sorties, Is.EqualTo(3));
        Assert.That(work.Rounds, Is.EqualTo(2));
        Assert.That(work.WorkTicks, Is.EqualTo(80));
        Assert.That(work.SortiesIn(0), Is.EqualTo(2));
        Assert.That(work.SortiesIn(1), Is.EqualTo(1));
        Assert.That(work.SortiesIn(2), Is.EqualTo(0), "past the last round nothing flies");
    }

    [Test]
    public void ACrewLargerThanTheSorties_FliesOneRound_AndTheSpareBotSitsItOut()
    {
        var work = SiteWork.Of(Rift(), craftHold: 20000, bots: 2);

        Assert.That(work.Sorties, Is.EqualTo(1));
        Assert.That(work.Rounds, Is.EqualTo(1));
        Assert.That(work.SortiesIn(0), Is.EqualTo(1));
        Assert.That(work.WorkTicks, Is.EqualTo(40), "one sortie's ticks, not two");
        Assert.That(work.RoundAt(1000), Is.Zero);
        Assert.That(work.RoundStart(1), Is.EqualTo(1000));
    }

    [Test]
    public void ATimedSite_IgnoresTheCrew()
    {
        var one = SiteWork.Of(Archive(), craftHold: 100000);
        var two = SiteWork.Of(Archive(), craftHold: 100000, bots: 2);

        Assert.That(two.WorkTicks, Is.EqualTo(one.WorkTicks));
        Assert.That(two.Rounds, Is.Zero);
        Assert.That(two.RoundAt(500), Is.Zero);
    }

    private static FacilityArchetype Dock(int? bays) => new(
        new FacilityArchetypeId("dock"), "Dock", FacilityType.MissionDock, 0, 0, 0, 0, false, null, "A dock.",
        CraftHold: 100000, CraftBays: bays);

    [Test]
    public void MostBots_IsTheLeastOfTheSitesLimitAndTheCraftsBays()
    {
        Assert.That(SiteWork.MostBots(Rift(), Dock(4)), Is.EqualTo(2), "the site's botLimit is the lower");
        Assert.That(SiteWork.MostBots(Rift(), Dock(2)), Is.EqualTo(2));
        Assert.That(SiteWork.MostBots(Rift(), Dock(1)), Is.EqualTo(1), "the craft's one bay is the lower");
    }

    [Test]
    public void MostBots_IsOneForADockThatNeverAuthoredBays()
    {
        Assert.That(SiteWork.MostBots(Rift(), Dock(null)), Is.EqualTo(1));
    }

    [Test]
    public void MostBots_IsOneAtASiteThatRequiresNoBot_WhateverTheBays()
    {
        var site = Archive() with { BotLimit = 3 };

        Assert.That(SiteWork.MostBots(site, Dock(4)), Is.EqualTo(1), "a second bay would carry nothing");
    }

    [Test]
    public void ACrewBelowOne_IsACrewOfOne()
    {
        Assert.That(SiteWork.Of(Rift(), craftHold: 100000, bots: 0), Is.EqualTo(SiteWork.Of(Rift(), craftHold: 100000)));
    }
}
