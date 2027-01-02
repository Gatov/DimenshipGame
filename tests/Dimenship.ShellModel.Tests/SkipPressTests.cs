using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class SkipPressTests
{
    private static readonly WaitCount AnOrder = new(Crafts: 0, Orders: 1, Scan: false, Unloads: 0, Hauls: 0);

    private static SkipState Waiting(bool faulted = false, bool held = false) =>
        new(AnOrder, StoryPending: false, faulted, held);

    private static readonly SkipState Idle = new(default, StoryPending: false, Faulted: false, Held: false);

    [Test]
    public void WithNothingUnderWay_TheButtonIsOff_AndSaysWhy()
    {
        Assert.That(Idle.Lit, Is.False);
        Assert.That(Idle.Tip, Is.EqualTo(SkipWords.Nothing));
        Assert.That(SkipPress.Of(Idle, asking: false, askFirst: true), Is.EqualTo(SkipAnswer.Nothing));
    }

    [Test]
    public void WithAnOrderUnderWay_TheButtonIsLit_AndAPressAsksFirst()
    {
        Assert.That(Waiting().Lit, Is.True);
        Assert.That(Waiting().Tip, Is.EqualTo(SkipWords.Title));
        Assert.That(SkipPress.Of(Waiting(), asking: false, askFirst: true), Is.EqualTo(SkipAnswer.Ask));
    }

    [Test]
    public void OnceThePlayerSaidNotToAsk_APressJumps()
    {
        Assert.That(SkipPress.Of(Waiting(), asking: false, askFirst: false), Is.EqualTo(SkipAnswer.Jump));
    }

    /// <summary>The key pressed twice must not be a confirmation: the second press would answer a question nobody read.</summary>
    [Test]
    public void APressWhileTheQuestionIsUp_DoesNothing()
    {
        Assert.That(SkipPress.Of(Waiting(), asking: true, askFirst: true), Is.EqualTo(SkipAnswer.Nothing));
        Assert.That(SkipPress.Of(Waiting(), asking: true, askFirst: false), Is.EqualTo(SkipAnswer.Nothing));
    }

    /// <summary>In a Campaign the wait for the story's reply is a wait, though nothing aboard moves.</summary>
    [Test]
    public void TheStorysReply_LightsTheButton_WithNothingElseUnderWay()
    {
        var waitingForMara = new SkipState(default, StoryPending: true, Faulted: false, Held: false);

        Assert.That(waitingForMara.Lit, Is.True);
        Assert.That(waitingForMara.Line, Is.EqualTo("A REPLY"));
        Assert.That(SkipPress.Of(waitingForMara, asking: false, askFirst: false), Is.EqualTo(SkipAnswer.Jump));
    }

    /// <summary>A kernel that has thrown will not advance, so a lit button there would be pressed for nothing.</summary>
    [Test]
    public void AFaultedVessel_CannotBeSkipped()
    {
        Assert.That(Waiting(faulted: true).Lit, Is.False);
        Assert.That(SkipPress.Of(Waiting(faulted: true), asking: false, askFirst: false), Is.EqualTo(SkipAnswer.Nothing));
    }

    /// <summary>A briefing, the launch screen and the settings hold the keys, and the button is off with them.</summary>
    [Test]
    public void WhileAModalSurfaceIsUp_TheButtonIsOff_ButDoesNotSayNothingIsUnderWay()
    {
        Assert.That(Waiting(held: true).Lit, Is.False);
        Assert.That(Waiting(held: true).Tip, Is.EqualTo(SkipWords.Title), "an order is under way, so that reason would be false");
        Assert.That(SkipPress.Of(Waiting(held: true), asking: false, askFirst: false), Is.EqualTo(SkipAnswer.Nothing));
    }

    /// <summary>The question names what is under way; once nothing is, or a briefing rises over it, SKIP would jump to nothing.</summary>
    [Test]
    public void AnOpenQuestion_IsWithdrawn_WhenTheButtonGoesOff()
    {
        Assert.That(SkipPress.Withdrawn(Waiting()), Is.False);
        Assert.That(SkipPress.Withdrawn(Idle), Is.True);
        Assert.That(SkipPress.Withdrawn(Waiting(held: true)), Is.True);
        Assert.That(SkipPress.Withdrawn(Waiting(faulted: true)), Is.True);
    }

    [Test]
    public void TheQuestionsLine_IsTheWaitsInWords()
    {
        Assert.That(Waiting().Line, Is.EqualTo(SkipWords.Waits(AnOrder, storyPending: false)));
    }
}
