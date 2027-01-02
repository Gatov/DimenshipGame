using Dimenship.ShellModel.Demo;

namespace Dimenship.ShellModel;

/// <summary>What a press of the status bar's SKIP does (<see cref="SkipPress.Of"/>).</summary>
public enum SkipAnswer
{
    /// <summary>The press is spent: there is nothing to skip to, or something holds it.</summary>
    Nothing,

    /// <summary>The question goes up, and nothing moves until it is answered.</summary>
    Ask,

    /// <summary>The clock jumps.</summary>
    Jump,
}

/// <summary>
/// What the status bar's SKIP stands on at this moment
/// (<c>docs/superpowers/specs/2027-01-02-skip-to-the-next-event-design.md</c>, Decisions 3 and 9): what is under way, and
/// the two things that stop a press whatever is. The button's light, its tooltip, the question's line and what a press
/// does are all read off this one value, so a lit button is never one whose press does nothing.
/// </summary>
/// <param name="Waits">What is under way in the snapshot, as <see cref="FastForward.Count"/> counts it.</param>
/// <param name="StoryPending">
/// Whether the story's reply is on its way (<see cref="DemoDirector.ReplyPending"/>), which is a wait with nothing
/// aboard moving; false outside a Campaign.
/// </param>
/// <param name="Faulted">Whether the kernel has thrown. It will not advance again, so there is nothing to jump to.</param>
/// <param name="Held">
/// Whether a modal surface is up (a briefing, the launch screen, a plate, the settings). It holds the key already, and
/// the button goes off with it: the question would have to stand over that surface and be closed by it at once.
/// </param>
public readonly record struct SkipState(WaitCount Waits, bool StoryPending, bool Faulted, bool Held)
{
    /// <summary>Whether anything is under way that a press would run to.</summary>
    private bool UnderWay => Waits.Any || StoryPending;

    /// <summary>Whether the button can be pressed.</summary>
    public bool Lit => UnderWay && !Faulted && !Held;

    /// <summary>
    /// The button's tooltip: its name, or why it is off when that is for want of anything under way. Off for a fault or a
    /// surface in front of it, it keeps its name, since "nothing under way" would then be false.
    /// </summary>
    public string Tip => UnderWay ? SkipWords.Title : SkipWords.Nothing;

    /// <summary>The question's line of what is under way (<see cref="SkipWords.Waits"/>).</summary>
    public string Line => SkipWords.Waits(Waits, StoryPending);
}

/// <summary>
/// The rule of a press of SKIP, kept out of the Godot shell so that it is tested: nothing under
/// <c>dimenship/scripts/</c> is reached by a unit test, and this is the rule that decides whether a clock jumps an hour.
/// </summary>
public static class SkipPress
{
    /// <summary>
    /// What a press does. A press while the question is up does nothing, by the key as by the button: a second press
    /// that confirmed would answer a question nobody had read, and the key is under the finger that pressed it.
    /// </summary>
    /// <param name="state">What SKIP stands on.</param>
    /// <param name="asking">Whether the question is already up.</param>
    /// <param name="askFirst">The player's setting (<c>GameplaySettings.AskBeforeSkip</c>).</param>
    public static SkipAnswer Of(SkipState state, bool asking, bool askFirst)
    {
        if (!state.Lit || asking)
            return SkipAnswer.Nothing;

        return askFirst ? SkipAnswer.Ask : SkipAnswer.Jump;
    }

    /// <summary>
    /// Whether a question that is up must go: the button it belongs to has gone off. The last wait ended behind it, or a
    /// briefing rose over it, and SKIP pressed then would jump to nothing or under a surface that holds the keys.
    /// </summary>
    public static bool Withdrawn(SkipState state) => !state.Lit;
}
