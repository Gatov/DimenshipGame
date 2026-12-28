using Dimenship.Core.Presentation;
using Dimenship.Core.State;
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

    /// <summary>The pad's graph card is too narrow for both readings, and the kilograms landed are the one it keeps.</summary>
    [Test]
    public void TheShortForm_IsWhatHasLanded_Alone()
    {
        Assert.That(TripHeader.Landed(new RunProgress(2_400_000, 800_000, 8_000_000)), Is.EqualTo("LANDED 2,400 kg"));
    }

    [Test]
    public void TheCountdown_SaysWhereTo()
    {
        Assert.That(TripHeader.Caption(new TripCountdown(Home: false, 24)), Is.EqualTo("SITE IN"));
        Assert.That(TripHeader.Caption(new TripCountdown(Home: true, 200)), Is.EqualTo("HOME IN"));
    }

    [Test]
    public void AFraction_IsKept()
    {
        Assert.That(TripHeader.Progress(new RunProgress(12_345_500, 1_500, 20_000_000)), Is.EqualTo("LANDED 12,345.5 kg · ABOARD 1.5 kg"));
    }

    /// <summary>A lost crew's craft comes back too, and LANDED over it would say that its bots did.</summary>
    [Test]
    public void ATripThatIsOver_ReadsLanded_AndALostOneLost()
    {
        Assert.That(TripHeader.Over(MissionPhase.Delivered), Is.EqualTo("LANDED"));
        Assert.That(TripHeader.Over(MissionPhase.Unloading), Is.EqualTo("LANDED"));
        Assert.That(TripHeader.Over(MissionPhase.Lost), Is.EqualTo("LOST"));
    }
}
