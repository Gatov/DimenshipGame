using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// Which sortie a craft is on and how much its bot has mined, read off the work and the moment
/// (the space mining bot spec). A sortie's load counts once its slot has ended, which is when the
/// bot has unloaded it.
/// </summary>
public class MissionSortiesTests
{
    /// <summary>The Rift: four sorties of 20 units, 80 in all.</summary>
    private static readonly SiteWork Rift = new(160, 4, 40, 20000, new ItemId("matter_mix"), 80000);

    /// <summary>The Rift under a 50-unit hold: three sorties, the last carrying 10.</summary>
    private static readonly SiteWork Capped = new(120, 3, 40, 20000, new ItemId("matter_mix"), 50000);

    [TestCase(MissionPhase.Preparing)]
    [TestCase(MissionPhase.Outbound)]
    public void BeforeTheWork_NoSortieHasFlown(MissionPhase phase)
    {
        Assert.That(MissionSorties.Of(Rift, phase, 0), Is.EqualTo(new SortieReading(0, 4, 0, 80000)));
    }

    [Test]
    public void InTheFirstSlot_SortieOneIsUnderWay_AndNothingIsMined()
    {
        Assert.That(MissionSorties.Of(Rift, MissionPhase.Working, 0), Is.EqualTo(new SortieReading(1, 4, 0, 80000)));
        Assert.That(MissionSorties.Of(Rift, MissionPhase.Working, Rift.SlotStart(1) - 1),
            Is.EqualTo(new SortieReading(1, 4, 0, 80000)));
    }

    [Test]
    public void AtEachSlotStart_TheCountAdvances_AndTheLastLoadIsCounted()
    {
        for (var k = 1; k < 4; k++)
        {
            Assert.That(MissionSorties.Of(Rift, MissionPhase.Working, Rift.SlotStart(k)),
                Is.EqualTo(new SortieReading(k + 1, 4, k * 20000L, 80000)), $"slot {k}");
        }
    }

    [Test]
    public void ACappedTrip_CountsTheRemainderOnce()
    {
        for (var p = 0; p <= 1000; p++)
        {
            Assert.That(MissionSorties.Of(Capped, MissionPhase.Working, p)!.Mined, Is.LessThanOrEqualTo(50000));
        }

        Assert.That(MissionSorties.Of(Capped, MissionPhase.Inbound, 0)!.Mined, Is.EqualTo(50000));
    }

    [TestCase(MissionPhase.Inbound)]
    [TestCase(MissionPhase.Unloading)]
    [TestCase(MissionPhase.Delivered)]
    public void AfterTheWork_EverySortieIsHome(MissionPhase phase)
    {
        Assert.That(MissionSorties.Of(Rift, phase, 0), Is.EqualTo(new SortieReading(4, 4, 80000, 80000)));
    }

    [Test]
    public void ATimedSite_OrACancelledTrip_HasNoSortieReading()
    {
        Assert.That(MissionSorties.Of(new SiteWork(200, 0, 0, 0, null, 0), MissionPhase.Working, 500), Is.Null);
        Assert.That(MissionSorties.Of(Rift, MissionPhase.Cancelled, 0), Is.Null);
    }
}
