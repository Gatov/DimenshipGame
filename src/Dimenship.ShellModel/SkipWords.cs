using System.Globalization;
using Dimenship.ShellModel.Demo;

namespace Dimenship.ShellModel;

/// <summary>
/// Every word of the status bar's SKIP and of the question a press asks
/// (<c>docs/superpowers/specs/2027-01-02-skip-to-the-next-event-design.md</c>, Decisions 1, 3, 9 and 10), in one place, because the
/// button, its question and the settings menu name one thing, and a second copy would one day call it by two names.
/// <para>
/// <b>The question names what is under way and never which of them ends first.</b> Nothing aboard promises when an order
/// is done (a room may wait for a part or for power), so a line that said "the order, in 0:40" would be wrong as often as
/// right, and the press would then have jumped somewhere it did not say.
/// </para>
/// </summary>
public static class SkipWords
{
    /// <summary>The button's tooltip while it can be pressed, and the question's title.</summary>
    public const string Title = "SKIP TO NEXT EVENT";

    /// <summary>The button's tooltip while nothing is under way, which is why it is off.</summary>
    public const string Nothing = "NOTHING UNDER WAY";

    /// <summary>
    /// What a press does, over the line of what is under way. It promises an hour at most, which is
    /// <see cref="FastForward.Cap"/>: an order that never finishes (a factory stopped at a part nobody makes) still hands the
    /// clock back, and a player told nothing of it would take that hour for a fault.
    /// </summary>
    public const string Sentence = "The clock jumps to the first of these to end, and an hour at most:";

    /// <summary>The question's tick: set, SKIP also turns the question off for good.</summary>
    public const string DontAsk = "DON'T ASK AGAIN";

    /// <summary>The question's command.</summary>
    public const string Skip = "SKIP";

    /// <summary>The question's way out, which changes nothing.</summary>
    public const string Back = "BACK";

    /// <summary>The setting's row in the settings menu, where the question is turned on again.</summary>
    public const string Setting = "ASK BEFORE SKIPPING";

    /// <summary>What the setting's row says it is for, beside its control.</summary>
    public const string SettingNote = "A press of SKIP asks first";

    /// <summary>
    /// What is under way, as the question's one line: <c>2 ORDERS · 1 CRAFT AWAY · SCAN</c>. Orders first, since they are
    /// what the button was asked for. A pad's unloading is said once whatever it hauls: it is a haul an item, and that
    /// number is how many kinds of thing the craft brought, which the player counts nowhere.
    /// </summary>
    /// <param name="count">The waits, as <see cref="FastForward.Count"/> counts them.</param>
    /// <param name="storyPending">
    /// Whether the story's reply is on its way (<see cref="DemoDirector.ReplyPending"/>), which a press in a Campaign also
    /// runs to and no snapshot says.
    /// </param>
    /// <returns>The line, or the empty string when nothing is under way, which is when the button is off.</returns>
    public static string Waits(WaitCount count, bool storyPending)
    {
        var parts = new List<string>();

        if (count.Orders > 0)
            parts.Add(Counted(count.Orders, "ORDER", "ORDERS"));

        if (count.Crafts > 0)
            parts.Add(Counted(count.Crafts, "CRAFT AWAY", "CRAFT AWAY"));

        if (count.Scan)
            parts.Add("SCAN");

        if (count.Unloads > 0)
            parts.Add("UNLOADING");

        if (count.Hauls > 0)
            parts.Add(Counted(count.Hauls, "HAUL", "HAULS"));

        if (storyPending)
            parts.Add("A REPLY");

        return string.Join(" · ", parts);
    }

    private static string Counted(int count, string one, string many) =>
        count.ToString(CultureInfo.InvariantCulture) + " " + (count == 1 ? one : many);
}
