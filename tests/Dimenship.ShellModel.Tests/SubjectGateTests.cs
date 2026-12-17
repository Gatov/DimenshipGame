using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The armed state of EJECT and of an order's CANCEL (task 11 fix round 1, items 2 and 3): armed for one
/// subject, confirmed only by a press for that same subject, and disarmed by anything that changes what
/// the second press would do, whether the player changed it or a refresh did.
/// </summary>
public class SubjectGateTests
{
    private static readonly ItemId MatterMix = new("matter_mix");
    private static readonly ItemId Scrap = new("scrap");

    [Test]
    public void TheFirstPressArms_AndASecondPressForTheSameSubjectConfirms()
    {
        var gate = new SubjectGate<(ItemId, long)>();

        Assert.That(gate.Press((MatterMix, 500_000)), Is.False);
        Assert.That(gate.IsArmedFor((MatterMix, 500_000)));
        Assert.That(gate.Press((MatterMix, 500_000)), Is.True);
        Assert.That(gate.Armed, Is.False, "a confirm leaves the gate ready to arm again");
    }

    [Test]
    public void APressForAnotherSubject_ArmsForIt_AndNeverConfirms()
    {
        var gate = new SubjectGate<(ItemId, long)>();
        gate.Press((MatterMix, 500_000));

        Assert.That(gate.Press((MatterMix, 300_000)), Is.False, "the warning the player read named 500 kg");
        Assert.That(gate.IsArmedFor((MatterMix, 300_000)));
        Assert.That(gate.IsArmedFor((MatterMix, 500_000)), Is.False);
    }

    [Test]
    public void ARefreshThatClampsTheAmount_Disarms()
    {
        // Stock fell below the armed amount, and the stepper's clamp changed what EJECT would take.
        var gate = new SubjectGate<(ItemId, long)>();
        gate.Press((MatterMix, 500_000));

        Assert.That(gate.See((MatterMix, 300_000)), Is.True, "the view is told to relabel");
        Assert.That(gate.Armed, Is.False);
        Assert.That(gate.Press((MatterMix, 300_000)), Is.False, "the next press arms again, for 300 kg");
    }

    [Test]
    public void ARefreshThatChangesTheItem_Disarms()
    {
        var gate = new SubjectGate<(ItemId, long)>();
        gate.Press((MatterMix, 500_000));

        gate.See((Scrap, 500_000));

        Assert.That(gate.Armed, Is.False);
    }

    [Test]
    public void ARefreshThatChangesNothing_KeepsItArmed()
    {
        var gate = new SubjectGate<(ItemId, long)>();
        gate.Press((MatterMix, 500_000));

        Assert.That(gate.See((MatterMix, 500_000)), Is.False);
        Assert.That(gate.Press((MatterMix, 500_000)), Is.True);
    }

    [Test]
    public void HidingTheControl_OrChangingTheSelection_Disarms()
    {
        var gate = new SubjectGate<(ItemId, long)>();
        gate.Press((MatterMix, 500_000));

        Assert.That(gate.Disarm(), Is.True);
        Assert.That(gate.Press((MatterMix, 500_000)), Is.False, "back on the hold, the first press arms again");
        Assert.That(gate.Disarm(), Is.True);
        Assert.That(gate.Disarm(), Is.False, "nothing was armed");
    }

    [Test]
    public void ACancelArmedUnderOneWarning_IsDisarmedWhenTheWarningWouldChange()
    {
        // An order's CANCEL is armed for the order and for what cancelling it would do: a run starting
        // after the arming press changes the warning, and the confirm must not cost what was not said.
        var gate = new SubjectGate<(OrderId, bool)>();
        gate.Press((new OrderId(3), false));

        gate.See((new OrderId(3), true));

        Assert.That(gate.Armed, Is.False);
    }

    [Test]
    public void TheGate_SaysWhatItIsArmedFor_AndNothingOnceDisarmed()
    {
        var gate = new SubjectGate<(OrderId, bool)>();
        Assert.That(gate.ArmedFor(out _), Is.False);

        gate.Press((new OrderId(3), true));
        Assert.That(gate.ArmedFor(out var subject), Is.True);
        Assert.That(subject, Is.EqualTo((new OrderId(3), true)));

        gate.Disarm();
        Assert.That(gate.ArmedFor(out _), Is.False);
    }
}
