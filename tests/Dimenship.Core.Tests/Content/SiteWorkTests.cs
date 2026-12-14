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
    public void SortieAt_AndSlotStart_Agree_ForEveryCount()
    {
        for (var n = 1; n <= SiteWork.MaxSorties; n++)
        {
            var work = SiteWork.Of(Rift(n * 20000L), craftHold: null);
            Assert.That(work.Sorties, Is.EqualTo(n));
            Assert.That(work.SlotStart(0), Is.EqualTo(0), $"n={n}");
            Assert.That(work.SlotStart(n), Is.EqualTo(1000), $"n={n}");

            for (var p = 0; p <= 1000; p++)
            {
                var k = work.SortieAt(p);
                Assert.That(k, Is.InRange(0, n - 1), $"n={n} p={p}");
                Assert.That(work.SlotStart(k) <= p && (p < work.SlotStart(k + 1) || (k == n - 1 && p == 1000)),
                    Is.True, $"n={n} p={p} k={k}");
            }
        }
    }
}
