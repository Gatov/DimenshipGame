using Dimenship.Core.Orders;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>A button's two seconds of QUEUING, which the owner asked for so a press is seen to have worked.</summary>
public class QueuingHoldTests
{
    [Test]
    public void TheHold_LastsTwoSeconds_AndEndsOnce()
    {
        var hold = new QueuingHold();
        Assert.That((hold.Active, hold.Advance(100)), Is.EqualTo((false, false)), "nothing placed yet");

        hold.Start(new OrderId(7));
        Assert.That(hold.Advance(1_999), Is.False);
        Assert.That((hold.Active, hold.Order), Is.EqualTo((true, (OrderId?)new OrderId(7))));

        Assert.That(hold.Advance(1), Is.True, "the view redraws on this call");
        Assert.That((hold.Active, hold.Order), Is.EqualTo((false, (OrderId?)null)));
        Assert.That(hold.Advance(1), Is.False);
    }

    [Test]
    public void AHoldEnded_StartsWholeAgain()
    {
        var hold = new QueuingHold();
        hold.Start(new OrderId(1));
        hold.Advance(1_500);
        hold.End();
        Assert.That((hold.Active, hold.Order), Is.EqualTo((false, (OrderId?)null)));

        hold.Start(new OrderId(2));
        Assert.That(hold.Advance(1_500), Is.False);
    }
}
