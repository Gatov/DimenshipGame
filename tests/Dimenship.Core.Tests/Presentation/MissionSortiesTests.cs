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
    /// <summary>
    /// A hand-built site shaped like the Rift, not the shipped one: four sorties of 20 kg, 80 kg in
    /// all, over the Rift's 160 ticks of work. The shipped Rift carries 2,000 kg a sortie; nothing
    /// read here depends on the amount.
    /// </summary>
    private static readonly SiteWork Rift = new(160, 4, 20000, new ItemId("matter_mix"), 80000);

    /// <summary>The same site under a 50 kg hold: three sorties, the last carrying 10 kg.</summary>
    private static readonly SiteWork Capped = new(120, 3, 20000, new ItemId("matter_mix"), 50000);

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
        Assert.That(MissionSorties.Of(Rift, MissionPhase.Working, Rift.RoundStart(1) - 1),
            Is.EqualTo(new SortieReading(1, 4, 0, 80000)));
    }

    [Test]
    public void AtEachRoundStart_TheCountAdvances_AndTheLastLoadIsCounted()
    {
        for (var k = 1; k < 4; k++)
        {
            Assert.That(MissionSorties.Of(Rift, MissionPhase.Working, Rift.RoundStart(k)),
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
        Assert.That(MissionSorties.Of(new SiteWork(200, 0, 0, null, 0), MissionPhase.Working, 500), Is.Null);
        Assert.That(MissionSorties.Of(Rift, MissionPhase.Cancelled, 0), Is.Null);
    }

    [Test]
    public void MissionSorties_TwoBots()
    {
        var crew = new SiteWork(80, 4, 20000, new ItemId("matter_mix"), 80000, Bots: 2);

        Assert.That(MissionSorties.Of(crew, MissionPhase.Working, 0), Is.EqualTo(new SortieReading(2, 4, 0, 80000, 2)),
            "the first round flies sorties one and two at once, and the highest is the one named");
        Assert.That(MissionSorties.Of(crew, MissionPhase.Working, crew.RoundStart(1)), Is.EqualTo(new SortieReading(4, 4, 40000, 80000, 2)),
            "in round 2 of 2 both of the first round's loads are home");
        Assert.That(MissionSorties.Of(crew, MissionPhase.Outbound, 0), Is.EqualTo(new SortieReading(0, 4, 0, 80000, 2)));
        Assert.That(MissionSorties.Of(crew, MissionPhase.Inbound, 0), Is.EqualTo(new SortieReading(4, 4, 80000, 80000, 2)));

        var spare = new SiteWork(40, 1, 20000, new ItemId("matter_mix"), 20000, Bots: 2);
        for (var p = 0; p <= 1000; p++)
        {
            Assert.That(MissionSorties.Of(spare, MissionPhase.Working, p), Is.EqualTo(new SortieReading(1, 1, 0, 20000, 2)),
                $"p={p}: a crew larger than the sorties flies the one sortie in round 0, and nothing is home until it lands");
        }

        var odd = new SiteWork(80, 3, 20000, new ItemId("matter_mix"), 50000, Bots: 2);
        for (var p = odd.RoundStart(1); p <= 1000; p++)
        {
            var reading = MissionSorties.Of(odd, MissionPhase.Working, p)!;
            Assert.That(reading.Current, Is.EqualTo(3), $"p={p}: three sorties, so never a fourth");
            Assert.That(reading.Mined, Is.EqualTo(40000));
        }
    }
}
