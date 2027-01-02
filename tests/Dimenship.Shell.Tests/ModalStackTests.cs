using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class ModalStackTests
{
    [Test]
    public void OneSurfaceClosingOverAnother_LeavesTheKeysHeld()
    {
        var modals = new ModalStack();
        var launch = modals.Open(ModalLayer.Launch);
        var settings = modals.Open(ModalLayer.Settings);
        var briefing = modals.Open(ModalLayer.Demo);

        settings.Dispose();
        Assert.That(modals.Any, Is.True);

        briefing.Dispose();
        Assert.That(modals.Any, Is.True);

        launch.Dispose();
        Assert.That(modals.Any, Is.False);
    }

    /// <summary>What may open over what, whole: a row is what is up, and what it answers is every layer that may open over it.</summary>
    [TestCase(ModalLayer.Demo, new[] { ModalLayer.Launch, ModalLayer.Plate, ModalLayer.Settings })]
    [TestCase(ModalLayer.Launch, new[] { ModalLayer.Plate, ModalLayer.Settings })]
    [TestCase(ModalLayer.Plate, new[] { ModalLayer.Settings })]
    [TestCase(ModalLayer.Settings, new ModalLayer[0])]
    public void ASurface_OpensOverTheLayersBelowIt_AndNoOther(ModalLayer up, ModalLayer[] over)
    {
        var modals = new ModalStack();
        using var hold = modals.Open(up);

        Assert.That(Enum.GetValues<ModalLayer>().Where(modals.MayOpen), Is.EqualTo(over));
    }

    [Test]
    public void ABriefingUnderTheMenu_DoesNotLetALaunchScreenOpenBetweenThem()
    {
        var modals = new ModalStack();
        using var settings = modals.Open(ModalLayer.Settings);
        using var briefing = modals.Open(ModalLayer.Demo);

        Assert.That(modals.MayOpen(ModalLayer.Launch), Is.False);
    }

    [Test]
    public void AHoldLetGoTwice_TakesNobodyElsesWithIt()
    {
        var modals = new ModalStack();
        var first = modals.Open(ModalLayer.Demo);
        using var second = modals.Open(ModalLayer.Demo);

        first.Dispose();
        first.Dispose();

        Assert.That(modals.IsOpen(ModalLayer.Demo), Is.True);
    }

    [Test]
    public void TheStackSaysWhenItChanges_OnceAnOpening_AndOnceAClosing()
    {
        var modals = new ModalStack();
        var heard = new List<bool>();
        modals.Changed += () => heard.Add(modals.Any);

        var hold = modals.Open(ModalLayer.Launch);
        hold.Dispose();
        hold.Dispose();

        Assert.That(heard, Is.EqualTo(new[] { true, false }));
    }
}
