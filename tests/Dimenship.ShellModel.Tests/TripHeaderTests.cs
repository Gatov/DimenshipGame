using Dimenship.Core.Presentation;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class TripHeaderTests
{
    [Test]
    public void TripHeader_CountsRocksAndCargo()
    {
        Assert.That(TripHeader.Progress(new RunProgress(2, 4, 4_000_000, 8_000_000)), Is.EqualTo("2/4 ROCKS · 4,000/8,000"));
    }

    [Test]
    public void BeforeTheFirstCut_ItCountsFromNothing()
    {
        Assert.That(TripHeader.Progress(new RunProgress(0, 4, 0, 8_000_000)), Is.EqualTo("0/4 ROCKS · 0/8,000"));
    }

    [Test]
    public void OneRock_IsNotWordedAsMany_AndAFractionIsKept()
    {
        Assert.That(TripHeader.Progress(new RunProgress(1, 1, 1_500, 12_345_500)), Is.EqualTo("1/1 ROCK · 1.5/12,345.5"));
    }
}
