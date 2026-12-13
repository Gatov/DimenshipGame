using Dimenship.Core.Presentation;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class TripHeaderTests
{
    [Test]
    public void WithNoSortie_TheWordStandsAlone()
    {
        Assert.That(TripHeader.Word("OUTBOUND", null), Is.EqualTo("OUTBOUND"));
    }

    [Test]
    public void WithASortie_ItReadsTheSortieAndWhatIsMined()
    {
        var reading = new SortieReading(2, 4, 40000, 80000);

        Assert.That(TripHeader.Word("ON SITE", reading), Is.EqualTo("ON SITE · SORTIE 2/4 · 40/80"));
    }

    [Test]
    public void BeforeTheFirstSortie_ItCountsFromNothing()
    {
        Assert.That(TripHeader.Word("OUTBOUND", new SortieReading(0, 4, 0, 80000)), Is.EqualTo("OUTBOUND · SORTIE 0/4 · 0/80"));
    }

    [Test]
    public void AFractionOfAUnit_IsShownAndNotRoundedAway()
    {
        Assert.That(TripHeader.Word("ON SITE", new SortieReading(1, 3, 12500, 37500)), Is.EqualTo("ON SITE · SORTIE 1/3 · 12.5/37.5"));
    }
}
