using Dimenship.Core.Presentation;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class TripHeaderTests
{
    [Test]
    public void ASortie_ReadsAsItsNumberOfTheCount()
    {
        Assert.That(TripHeader.Sortie(new SortieReading(2, 4, 40000, 80000)), Is.EqualTo("SORTIE 2/4"));
    }

    [Test]
    public void BeforeTheFirstSortie_ItCountsFromNothing()
    {
        Assert.That(TripHeader.Sortie(new SortieReading(0, 4, 0, 80000)), Is.EqualTo("SORTIE 0/4"));
    }
}
