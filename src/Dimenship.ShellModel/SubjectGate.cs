namespace Dimenship.ShellModel;

/// <summary>
/// A two-press control armed for one subject: what the second press would do. Each refresh tells it
/// the subject now on screen (<see cref="See"/>), and a change of subject disarms it, whoever made the
/// change: the player picking another item, or a refresh clamping the amount to the stock left. EJECT
/// (an item and an amount), an order's CANCEL (the order and whether cancelling it scraps a run) and a program's DELETE
/// (the program) use it.
/// <para>
/// <see cref="ConfirmGate"/> holds no subject and leaves disarming to its owner, which suits a control
/// whose subject only the player changes. These change under the player: stock fell below an armed
/// EJECT's amount, the clamp rewrote the amount, and EJECT stayed armed for an amount the player never
/// read a warning for; an armed CANCEL outlived a change of selection (task 11 fix round 1, items 2 and
/// 3). A rule checked by eye in each view missed the refresh path, so it lives here, tested.
/// </para>
/// </summary>
public sealed class SubjectGate<T> where T : notnull
{
    private T _subject = default!;

    /// <summary>True between the arming press and whatever comes next.</summary>
    public bool Armed { get; private set; }

    /// <summary>Armed, and for exactly this subject: what the view's relabel asks.</summary>
    public bool IsArmedFor(T subject) => Armed && EqualityComparer<T>.Default.Equals(_subject, subject);

    /// <summary>What the gate is armed for, when it is: the view finds which order's CANCEL to refresh by it.</summary>
    public bool ArmedFor(out T subject)
    {
        subject = _subject;
        return Armed;
    }

    /// <summary>
    /// A press of the guarded control for <paramref name="subject"/>. True only when the gate was armed
    /// for that same subject, so the caller acts; otherwise the gate arms for it and the caller relabels.
    /// </summary>
    public bool Press(T subject)
    {
        if (IsArmedFor(subject))
        {
            Armed = false;
            return true;
        }

        _subject = subject;
        Armed = true;
        return false;
    }

    /// <summary>
    /// The subject a refresh now shows. A different one disarms; true when this call disarmed, so the
    /// view relabels.
    /// </summary>
    public bool See(T subject)
    {
        if (!Armed || IsArmedFor(subject))
        {
            return false;
        }

        Armed = false;
        return true;
    }

    /// <summary>
    /// The control hidden, or the selection changed: the next press arms again. True when it was armed.
    /// </summary>
    public bool Disarm()
    {
        var was = Armed;
        Armed = false;
        return was;
    }
}
