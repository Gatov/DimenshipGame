using Dimenship.Core.Presentation;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class TripHeaderTests
{
    [Test]
    public void TripHeader_SaysWhatHasLanded_AndWhatIsAboard()
    {
        Assert.That(TripHeader.Progress(new RunProgress(2_400_000, 800_000, 8_000_000)), Is.EqualTo("LANDED 2,400 kg · ABOARD 800 kg"));
    }

    [Test]
    public void BeforeTheFirstCut_BothAreNothing()
    {
        Assert.That(TripHeader.Progress(new RunProgress(0, 0, 8_000_000)), Is.EqualTo("LANDED 0 kg · ABOARD 0 kg"));
    }

    [Test]
    public void AFraction_IsKept()
    {
        Assert.That(TripHeader.Progress(new RunProgress(12_345_500, 1_500, 20_000_000)), Is.EqualTo("LANDED 12,345.5 kg · ABOARD 1.5 kg"));
    }
}
