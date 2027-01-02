using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The dark over a bot's card that cannot go: faint colours alone looked almost like a bot that can. The launch screen's hangar and its bay
/// picker both lay it, so a bot refused in one looks refused in the other.
/// <para>
/// <b>Where it is drawn from is what it covers.</b> Godot draws in tree order and a control before its children, so everything added to the card
/// before the control that lays it is dimmed, and what stands in that control or after it, the reason, is not. A raised <c>ZIndex</c> on the reason
/// would draw it over whatever opens above the card too.
/// </para>
/// </summary>
public static class CardVeil
{
    /// <summary>Lays the veil over the whole of <paramref name="card"/>, drawn by <paramref name="from"/>, which is in it and takes no more room for it, and
    /// brightens <paramref name="reason"/>, the one thing on the card the player can act on.</summary>
    public static void Lay(Control card, Control from, Label? reason)
    {
        reason?.AddThemeColorOverride("font_color", ShellPalette.TextTitle);
        from.Draw += () => from.DrawRect(from.GetGlobalTransform().AffineInverse() * card.GetGlobalRect(), ShellPalette.BgScrim);
        card.Resized += from.QueueRedraw;
        from.ItemRectChanged += from.QueueRedraw;
    }
}
