using System;
using System.Collections.Generic;
using Godot;

namespace Dimenship.Ui;

/// <summary>The three looks a command wears on the console: see <see cref="ShellTheme.ApplyPrimary"/>,
/// <see cref="ShellTheme.ApplySecondary"/> and <see cref="ShellTheme.ApplyDestructive"/>.</summary>
public enum CommandLook
{
    Primary,
    Secondary,
    Destructive,
}

/// <summary>
/// Builds the shell's Godot theme from <see cref="ShellPalette"/>, and supplies the box vocabulary
/// everything in the console is made of: pane, box, card, chip, meter and divider. Each recipe is
/// built here and nowhere else, so a site that wants a rounded bordered surface asks for one by
/// name rather than assembling a <see cref="StyleBoxFlat"/> and choosing its own radius.
/// </summary>
public static class ShellTheme
{
    /// <summary>
    /// The shortest bar a rounded end is legible on. Below it, a <see cref="ShellPalette.RadiusSm"/>
    /// corner rounds away a third of the bar's length at each end and a low fill becomes a lozenge
    /// that never reaches zero width.
    /// </summary>
    private const int MinRoundedBarHeight = 6;

    /// <summary>
    /// A slider's track. Its height is the stylebox's own content margins, because that is what
    /// Godot measures a slider's track by — a track styled like a <see cref="MeterTrough"/>, whose
    /// margins are zero, would draw as a 2px hairline.
    /// </summary>
    private const int SliderTrackHeight = 6;

    /// <summary>
    /// The slider's handle, which Godot draws from a texture rather than a stylebox. Square, and
    /// wide enough to grab with a mouse without covering the track's ends at either extreme.
    /// </summary>
    public const int SliderGrabberSize = 10;

    /// <summary>
    /// The shortest distance <see cref="DrawDashedPolyline"/> will walk in one step. The stride
    /// comes out of a modulus, and floating point can hand back a remainder of a few billionths at
    /// a pattern boundary; added to a distance of a couple of thousand pixels that rounds to no
    /// movement at all and the walk never reaches the end of its segment. A hundredth of a pixel is
    /// far below anything drawable and far above a <c>float</c>'s resolution at this scale.
    /// </summary>
    private const float MinDashStep = 0.01f;

    /// <summary>
    /// The type variation for a <see cref="Label"/> that shows a reading: a quantity, a
    /// percentage, a clock, a count. Set as <c>ThemeTypeVariation</c>. A site marks the role and
    /// never names a font, so changing the face stays a one-line change in
    /// <see cref="ShellPalette"/>. A label left unmarked is a caption, which is what most of the
    /// console is.
    /// </summary>
    public const string Value = "Value";

    /// <summary>
    /// The type variation for a <see cref="Label"/> holding a sentence a player reads as prose, such
    /// as a facility's purpose or a refusal. Kept rare on purpose. The console speaks in captions
    /// and readings, and a panel of prose is a panel nobody scans.
    /// </summary>
    public const string Prose = "Prose";

    // The label styles (R6). Each is a colour and a size from ShellPalette, set as a Label's
    // ThemeTypeVariation instead of two inline overrides at the call site. 265 such overrides once
    // spelled these six combinations out by hand, which is how a caption in one view drifted a
    // shade from the caption beside it. A colour that changes with state (a fault, a warning)
    // stays an override, set where the state is read, and an override still wins over the style
    // underneath it.

    /// <summary>A small dim label naming what sits beside it: <c>TARGET:</c>, <c>PLANS</c>.</summary>
    public const string Caption = "Caption";

    /// <summary>A small faint line: an empty state, a hint, a note under a reading.</summary>
    public const string Note = "Note";

    /// <summary>Small routine text at the primary colour, for a dense row.</summary>
    public const string Micro = "Micro";

    /// <summary>A small bright label: a chip's word, a column head.</summary>
    public const string Tag = "Tag";

    /// <summary>A bright label at body size: a row's own name.</summary>
    public const string Strong = "Strong";

    /// <summary>A bright label at heading size: a section or a view's title.</summary>
    public const string Heading = "Heading";

    /// <summary>
    /// A story plate's sentence: the prose face at <see cref="ShellPalette.FontPlate"/>, bright. Its
    /// own style and not <see cref="Prose"/> with two overrides, because a label carries one
    /// variation, so this one sets the prose face itself.
    /// </summary>
    public const string Plate = "Plate";

    /// <summary>
    /// A briefing's title on the projector glass: the label face, bright, at
    /// <see cref="ShellPalette.FontHeadline"/>. A directive's title at <see cref="Heading"/> was one
    /// size up from the shell's captions, under a body that was the same size again.
    /// </summary>
    public const string Headline = "Headline";

    /// <summary>
    /// A label in one of the styles above, or in <see cref="Value"/> or <see cref="Prose"/>. The
    /// one label factory: a view that needs alignment or overrun as well sets them on what this
    /// returns, or writes its own initializer with the same <c>ThemeTypeVariation</c>.
    /// </summary>
    public static Label Text(string text, string variation) =>
        new() { Text = text, ThemeTypeVariation = variation };

    /// <summary>
    /// Empties a container to be filled again. Removed now and freed later: <c>QueueFree</c> is deferred, so a child
    /// left in place would still be laid out beside the ones replacing it for a frame.
    /// </summary>
    public static void Clear(Node parent)
    {
        foreach (var child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }

    /// <summary>
    /// Gives a list <paramref name="count"/> rows made by <paramref name="make"/>, and leaves them alone while it has that
    /// many: a list refreshed on every snapshot is filled in place, so nothing under the pointer is replaced each tick.
    /// </summary>
    public static void Rows(Node list, int count, Func<Control> make)
    {
        if (list.GetChildCount() == count)
        {
            return;
        }

        Clear(list);
        for (var i = 0; i < count; i++)
        {
            list.AddChild(make());
        }
    }

    /// <summary>The line a control shows the kernel's refusal on, hidden until there is one.</summary>
    public static Label RefusalLine()
    {
        var line = Text(string.Empty, Prose);
        line.Visible = false;
        line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        line.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        line.AddThemeColorOverride("font_color", ShellPalette.StateFault);
        return line;
    }

    /// <summary>
    /// Colours a label, and only when it is another colour: an override is set again however little it changes, and
    /// most lines are refreshed on every snapshot. Read off the label, so there is no second copy to go stale.
    /// </summary>
    public static void Tint(Label label, Color colour)
    {
        if (!label.HasThemeColorOverride("font_color") || label.GetThemeColor("font_color") != colour)
        {
            label.AddThemeColorOverride("font_color", colour);
        }
    }

    public static Theme Build()
    {
        var theme = new Theme { DefaultFontSize = ShellPalette.FontBody };

        // Each face is optional at run time. A font Godot has not imported yet loads as null, and
        // that is a reason to draw in the engine's own font, not to refuse to open the shell.
        // Failing loudly is for content, which decides what the vessel does. A typeface only
        // decides how it looks.
        if (Typeface(ShellPalette.TypefaceLabel) is { } label)
        {
            theme.DefaultFont = label;
        }

        theme.SetTypeVariation(Value, "Label");
        theme.SetTypeVariation(Prose, "Label");

        if (Typeface(ShellPalette.TypefaceValue) is { } value)
        {
            theme.SetFont("font", Value, value);

            // The event log is the console's only rich text, and its event codes are padded to
            // five characters so the messages after them start in one column. That layout assumes
            // a fixed-width face.
            theme.SetFont("normal_font", "RichTextLabel", value);
            theme.SetFont("mono_font", "RichTextLabel", value);
        }

        if (Typeface(ShellPalette.TypefaceProse) is { } prose)
        {
            theme.SetFont("font", Prose, prose);
            theme.SetFont("font", Plate, prose);
        }

        theme.SetColor("font_color", "Label", ShellPalette.TextPrimary);

        LabelStyle(theme, Caption, ShellPalette.TextDim, ShellPalette.FontMicro);
        LabelStyle(theme, Note, ShellPalette.TextFaint, ShellPalette.FontMicro);
        LabelStyle(theme, Micro, ShellPalette.TextPrimary, ShellPalette.FontMicro);
        LabelStyle(theme, Tag, ShellPalette.TextTitle, ShellPalette.FontMicro);
        LabelStyle(theme, Strong, ShellPalette.TextTitle, ShellPalette.FontBody);
        LabelStyle(theme, Heading, ShellPalette.TextTitle, ShellPalette.FontHeading);
        LabelStyle(theme, Plate, ShellPalette.TextTitle, ShellPalette.FontPlate);
        LabelStyle(theme, Headline, ShellPalette.TextTitle, ShellPalette.FontHeadline);

        // Theme uses SetStylebox. AddThemeStyleboxOverride is the Control-level method and does
        // not exist here; SetStyleboxOverride exists on neither.
        theme.SetStylebox("panel", "PanelContainer", Panel());
        theme.SetColor("font_color", "Button", ShellPalette.TextPrimary);
        theme.SetColor("font_hover_color", "Button", ShellPalette.TextTitle);
        theme.SetColor("font_disabled_color", "Button", ShellPalette.TextDim);
        // A button draws its icon at the texture's own size, and the icons are imported at
        // svg/scale=2.0 — 80px of artwork in a 26px bar. Capped once here rather than per button,
        // so an icon added to a button anywhere in the shell is the size of the text beside it.
        theme.SetConstant("icon_max_width", "Button", IconSlot.RowSize);

        // A button's icon is white artwork, so it is put on the same colour ramp as the button's
        // label. Left alone it would draw at full white and read brighter than the word beside it.
        theme.SetColor("icon_normal_color", "Button", ShellPalette.TextPrimary);
        theme.SetColor("icon_hover_color", "Button", ShellPalette.TextTitle);
        theme.SetColor("icon_pressed_color", "Button", ShellPalette.TextTitle);
        theme.SetColor("icon_disabled_color", "Button", ShellPalette.TextDim);

        theme.SetStylebox("normal", "Button", Button(ShellPalette.BgPanel));
        theme.SetStylebox("hover", "Button", Button(ShellPalette.Border));
        theme.SetStylebox("pressed", "Button", Button(ShellPalette.Border));
        theme.SetStylebox("disabled", "Button", Button(ShellPalette.BgBase));
        theme.SetStylebox("focus", "Button", Focus(ShellPalette.BgPanel));

        // Sliders are the settings menu's one genuinely new control. OptionButton needs no entry
        // of its own: it derives from Button, and Godot resolves a theme item through the class
        // chain, which is why the menu-bar MenuButtons already wear the styling above.
        theme.SetStylebox("slider", "HSlider", SliderTrack(ShellPalette.BgBase));
        theme.SetStylebox("grabber_area", "HSlider", SliderTrack(ShellPalette.Accent));
        theme.SetStylebox("grabber_area_highlight", "HSlider", SliderTrack(ShellPalette.Accent));
        theme.SetIcon("grabber", "HSlider", Grabber(ShellPalette.Accent));
        theme.SetIcon("grabber_highlight", "HSlider", Grabber(ShellPalette.TextTitle));
        theme.SetIcon("grabber_disabled", "HSlider", Grabber(ShellPalette.TextDim));

        // Without this the handle rides above the track rather than on it.
        theme.SetConstant("center_grabber", "HSlider", 1);

        theme.SetConstant("separation", "HBoxContainer", ShellPalette.SpaceMd);
        theme.SetConstant("separation", "VBoxContainer", ShellPalette.SpaceSm);
        theme.SetConstant("separation", "HSplitContainer", ShellPalette.SpaceXs);
        theme.SetConstant("separation", "VSplitContainer", ShellPalette.SpaceXs);

        return theme;
    }

    private static void LabelStyle(Theme theme, string name, Color colour, int size)
    {
        theme.SetTypeVariation(name, "Label");
        theme.SetColor("font_color", name, colour);
        theme.SetFontSize("font_size", name, size);
    }

    /// <summary>
    /// One of <see cref="ShellPalette"/>'s typefaces, or null with a warning when it cannot be
    /// loaded. That happens on a checkout the editor has not opened yet, because the font's
    /// <c>.import</c> sidecar is what the editor writes on its first import.
    /// </summary>
    private static Font? Typeface(string path)
    {
        if (ResourceLoader.Exists(path) && ResourceLoader.Load<Font>(path) is { } font)
        {
            return font;
        }

        GD.PushWarning($"Typeface {path} did not load; the shell falls back to Godot's own font.");
        return null;
    }

    /// <summary>
    /// A panel's main command (BUILD, LAUNCH, ASSEMBLE, APPROVE, FIT): a solid accent fill with dark text, at
    /// a command's size. A panel shows at most one at rest, because two main commands are none
    /// (<c>docs/superpowers/specs/2026-12-22-command-buttons-design.md</c>). Solid because BUILD and
    /// LAUNCH once wore <see cref="ApplyGlass"/>, which left a hairline at 1.2:1 around the panel's own
    /// colour, and a playtester and the owner both hunted for them.
    /// </summary>
    public static void ApplyPrimary(Button button) => ApplyLook(
        button,
        ShellPalette.ActionButtonWidth,
        normal: Filled(ShellPalette.Accent),
        hover: Filled(ShellPalette.TextTitle),
        pressed: Filled(ShellPalette.Projection),
        focus: ShellPalette.TextTitle,
        text: ShellPalette.BgBase,
        lit: ShellPalette.BgBase);

    /// <summary>A main command at the size of an empty view's only one (<see cref="EmptyPrompt"/>).</summary>
    public static void ApplyPrimaryLarge(Button button)
    {
        ApplyPrimary(button);
        button.CustomMinimumSize = new Vector2(ShellPalette.LargeButtonWidth, ShellPalette.LargeButtonHeight);
        button.AddThemeFontSizeOverride("font_size", ShellPalette.FontPlate);
    }

    /// <summary>
    /// The confirming press of something that cannot be got back (CONFIRM EJECT, CONFIRM DELETE), and
    /// nothing else: <see cref="ApplyPrimary"/>'s shape in the fault colour. Never a button at rest,
    /// and never a cancel, which drops work and loses none of it for good: red on every cancel is red
    /// the player learns to read past. It stays red hovered and pressed, because the pointer is on it from
    /// the arming press on: with the main command's pale hover, CONFIRM DELETE looked like CONFIRM BUILD
    /// at the one moment the colour was for.
    /// </summary>
    public static void ApplyDestructive(Button button) => ApplyLook(
        button,
        ShellPalette.ActionButtonWidth,
        normal: Filled(ShellPalette.StateFault),
        hover: Filled(ShellPalette.StateFaultLit),
        pressed: Filled(ShellPalette.StateFault),
        focus: ShellPalette.TextTitle,
        text: ShellPalette.BgBase,
        lit: ShellPalette.BgBase);

    /// <summary>
    /// What stands beside a main command: navigation, leaving, cancelling. No fill, and an outline that can
    /// be seen, which the <see cref="ShellPalette.Border"/> hairline cannot. It asks for no width, so BACK
    /// and DISCARD stay narrower than the command they stand beside.
    /// </summary>
    public static void ApplySecondary(Button button) => ApplyLook(
        button,
        minimumWidth: 0,
        normal: Command(Colors.Transparent, ShellPalette.TextFaint),
        hover: Command(ShellPalette.BgGlassHover, ShellPalette.TextDim),
        pressed: Command(ShellPalette.BgGlassPressed, ShellPalette.TextDim),
        focus: ShellPalette.Accent,
        text: ShellPalette.TextPrimary,
        lit: ShellPalette.TextTitle);

    /// <summary>One of the three looks by name, for a button that is told which it wears.</summary>
    public static void ApplyCommand(Button button, CommandLook look)
    {
        switch (look)
        {
            case CommandLook.Primary:
                ApplyPrimary(button);
                break;
            case CommandLook.Destructive:
                ApplyDestructive(button);
                break;
            default:
                ApplySecondary(button);
                break;
        }
    }

    /// <summary>
    /// The three looks' one recipe. Every item is set here for all of them, because one live button changes from one
    /// look to another (<see cref="ConfirmRow"/>), and an override one look left behind would mix them. A filled
    /// look's focus border is <see cref="ShellPalette.TextTitle"/>, since the accent every other control is
    /// focused with would vanish on an accent fill. A disabled command has no fill in any look, or a BUILD the
    /// kernel refuses would look like one waiting to be pressed.
    /// </summary>
    private static void ApplyLook(
        Button button,
        int minimumWidth,
        StyleBoxFlat normal,
        StyleBoxFlat hover,
        StyleBoxFlat pressed,
        Color focus,
        Color text,
        Color lit)
    {
        CommandSize(button, minimumWidth);
        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", hover);
        button.AddThemeStyleboxOverride("pressed", pressed);
        button.AddThemeStyleboxOverride("disabled", Command(Colors.Transparent, ShellPalette.Border));
        button.AddThemeStyleboxOverride("focus", Command(Colors.Transparent, focus));
        CommandText(button, text, lit);
    }

    /// <summary>
    /// A command's size, on the console and on the projector glass: at least <paramref name="minimumWidth"/> by
    /// <see cref="ShellPalette.ActionButtonHeight"/>, at heading size. A minimum size is a <see cref="Control"/>
    /// property and not a theme item, so it is set here, once, rather than at each command's call site.
    /// </summary>
    private static void CommandSize(Button button, int minimumWidth)
    {
        button.CustomMinimumSize = new Vector2(minimumWidth, ShellPalette.ActionButtonHeight);
        button.AddThemeFontSizeOverride("font_size", ShellPalette.FontHeading);
    }

    private static StyleBoxFlat Filled(Color fill) => Command(fill, fill);

    private static StyleBoxFlat Command(Color fill, Color border)
    {
        var box = Surface(fill, ShellPalette.RadiusMd, border);
        box.SetContentMarginAll(ShellPalette.SpaceSm);
        return box;
    }

    /// <summary>
    /// A command's text in each state. The focus colour is set with the rest, because Godot draws a focused
    /// button's text from its own item, and a filled APPROVE would otherwise turn pale on pale blue.
    /// </summary>
    private static void CommandText(Button button, Color rest, Color lit)
    {
        button.AddThemeColorOverride("font_color", rest);
        button.AddThemeColorOverride("font_focus_color", rest);
        button.AddThemeColorOverride("font_hover_color", lit);
        button.AddThemeColorOverride("font_pressed_color", lit);
        button.AddThemeColorOverride("font_hover_pressed_color", lit);
        button.AddThemeColorOverride("font_disabled_color", ShellPalette.TextFaint);
    }

    /// <summary>
    /// Restyles a small control (a tab, a toggle, RENAME) that sits over a <see cref="FrostPane"/>: the pane
    /// supplies the surface, so the button's own fills drop out and only mark state. Applied per node
    /// rather than in the theme because glass is a property of where a button sits, not of buttons in
    /// general. Not for a command: see <see cref="ApplyPrimary"/> and <see cref="ApplySecondary"/>.
    /// </summary>
    public static void ApplyGlass(Button button)
    {
        button.AddThemeStyleboxOverride("normal", Button(Colors.Transparent));
        button.AddThemeStyleboxOverride("hover", Button(ShellPalette.BgGlassHover));
        button.AddThemeStyleboxOverride("pressed", Button(ShellPalette.BgGlassPressed));
        button.AddThemeStyleboxOverride("disabled", Button(Colors.Transparent));
        button.AddThemeStyleboxOverride("focus", Focus(Colors.Transparent));
    }

    /// <summary>
    /// A flat fill with a 1px hairline border and the given corner radius.
    /// <para>
    /// The radius is a parameter rather than a constant because this one recipe serves both pane
    /// chrome and progress-bar fills. A bar under 6px tall must pass zero: <see
    /// cref="ShellPalette.RadiusSm"/> on a 4px bar rounds away a third of its length at each end,
    /// and a bar at 3% fill becomes a lozenge that never reaches zero width.
    /// </para>
    /// </summary>
    public static StyleBoxFlat Surface(Color fill, int radius) =>
        Surface(fill, radius, ShellPalette.Border);

    /// <summary>The top-level frosted container: a pane's own chrome, drawn beneath its frost.</summary>
    public static StyleBoxFlat Pane()
    {
        var box = Surface(ShellPalette.BgPanel, ShellPalette.RadiusLg);
        box.SetContentMarginAll(ShellPalette.Space2Xl);
        return box;
    }

    /// <summary>
    /// A bordered sub-container that is not itself frosted: the legend, a dock box, a grouped
    /// section inside a pane. It does not frost, because a second frosted layer samples the same
    /// backdrop and produces no visible depth — only cost.
    /// </summary>
    public static StyleBoxFlat Box()
    {
        var box = Surface(ShellPalette.BgPanel, ShellPalette.RadiusLg);
        box.SetContentMarginAll(ShellPalette.SpaceLg);
        return box;
    }

    /// <summary>
    /// A <see cref="Box"/> for one line of micro text and nothing else, a replay's sentence under its lanes: no inset
    /// above or below, because every unit of its height is taken from the picture over it.
    /// </summary>
    public static StyleBoxFlat LineBox()
    {
        var box = Surface(ShellPalette.BgPanel, ShellPalette.RadiusSm);
        box.SetContentMarginAll(0);
        box.ContentMarginLeft = ShellPalette.SpaceMd;
        box.ContentMarginRight = ShellPalette.SpaceMd;
        return box;
    }

    /// <summary>
    /// A <see cref="Box"/> with the tighter inset a row of many small readouts needs: the resource
    /// strip's thirteen tiles spent a quarter of their width on <see cref="Box"/>'s padding.
    /// </summary>
    public static StyleBoxFlat Tile()
    {
        var box = Surface(ShellPalette.BgPanel, ShellPalette.RadiusLg);
        box.SetContentMarginAll(ShellPalette.SpaceMd);
        return box;
    }

    /// <summary>
    /// A graph node's chrome. Selection is a border colour change and nothing else: growth would
    /// shift the card's hit area and reflow its neighbours on a laid-out canvas.
    /// <para>
    /// An unbuilt card gives up the border, because <c>NodeCard</c> draws that border itself and
    /// draws it dashed — see <see cref="DrawDashedPolyline"/>. A solid hairline underneath a dashed
    /// stroke would read as a rendering fault rather than as a slot nothing has commissioned yet.
    /// It also takes the recessed <see cref="ShellPalette.BgSlot"/> fill in place of the raised
    /// <see cref="ShellPalette.BgCard"/>, so built and unbuilt differ in depth before they differ in
    /// anything else. The <c>built</c> default is what keeps every caller that only cares about
    /// selection compiling and behaving as it did.
    /// </para>
    /// </summary>
    public static StyleBoxFlat Card(bool selected, bool built = true)
    {
        var box = Surface(
            built ? ShellPalette.BgCard : ShellPalette.BgSlot,
            ShellPalette.RadiusLg,
            selected ? ShellPalette.Accent : ShellPalette.BorderCard,
            built ? 1 : 0);
        box.SetContentMarginAll(ShellPalette.SpaceMd);
        return box;
    }

    /// <summary>
    /// A card marked as the one chosen in a list while another may be hovered: the projection colour,
    /// with a thick bar down its left edge, so it never reads as the hovered card
    /// (<see cref="Card"/> selected, an accent hairline all round). Robotics' side panel draws its
    /// clicked or fitted row with it, and the hovered row, whose statistics are shown, with the accent.
    /// </summary>
    public static StyleBoxFlat CardMarked()
    {
        var box = Surface(ShellPalette.BgCard, ShellPalette.RadiusLg, ShellPalette.Projection);
        box.BorderWidthLeft = MarkedEdgeWidth;
        box.SetContentMarginAll(ShellPalette.SpaceMd);
        return box;
    }

    /// <summary>The left bar of <see cref="CardMarked"/>: wide enough to read as a mark, not a border.</summary>
    private const int MarkedEdgeWidth = 4;

    /// <summary>
    /// A bare-hull slot's chrome (unfinished vessel spec, Decision 8): the recessed
    /// <see cref="ShellPalette.BgSlot"/> an unbuilt card stands in, edged with the
    /// <see cref="ShellPalette.Border"/> hairline, which is meant to vanish into what is around it, and
    /// nothing written inside: the card draws the facility's icon there and no word. The point of a bare slot is that it does not ask for the eye, so it
    /// takes neither the dashed outline that marks a place to build nor any colour of its own; the
    /// plate only keeps the slot's place, so that nothing moves when its space is prepared. Selected,
    /// the hairline turns <see cref="ShellPalette.Accent"/>, as every card's border does.
    /// </summary>
    public static StyleBoxFlat BareSlot(bool selected)
    {
        var box = Surface(
            ShellPalette.BgSlot,
            ShellPalette.RadiusLg,
            selected ? ShellPalette.Accent : ShellPalette.Border);
        box.SetContentMarginAll(ShellPalette.SpaceMd);
        return box;
    }

    /// <summary>
    /// A dashed stroke along a polyline, in <see cref="ShellPalette.DashLength"/> marks separated by
    /// <see cref="ShellPalette.DashGap"/> spaces. The one drawing primitive the shell needed and did
    /// not have, and it lives here beside the <see cref="Grabber"/> texture for the same reason: a
    /// mark drawn at a call site is a length and a colour outside the palette the first time either
    /// moves. Its two callers are an unbuilt card's outline (<c>NodeCard</c>) and an unbuilt route
    /// (<c>GraphCanvas</c>), so a slot and the line into it say the same thing about one condition.
    /// <para>
    /// Godot's own <c>CanvasItem.DrawDashedLine</c> is deliberately not used, and it is worth saying
    /// why so nobody swaps it back in. It takes a single <c>dash</c> length and documents the gap as
    /// being that same length, so the two constants above could not both be honoured through it. It
    /// also restarts its pattern on every call, which over the eight two-pixel segments
    /// <c>GraphCanvas</c> builds each elbow arc from would put a full-length mark on every one of
    /// them and draw a rounded corner solid.
    /// </para>
    /// <para>
    /// The phase is therefore measured along the whole path's arc length rather than reset per
    /// segment: a mark that reaches a corner carries on around it, which is what makes a rectangle a
    /// closed five-point polyline here instead of four separate strokes.
    /// </para>
    /// </summary>
    public static void DrawDashedPolyline(
        CanvasItem node, IReadOnlyList<Vector2> points, Color color, float width)
    {
        const float period = ShellPalette.DashLength + ShellPalette.DashGap;

        var travelled = 0f;

        for (var i = 1; i < points.Count; i++)
        {
            var from = points[i - 1];
            var to = points[i];
            var length = from.DistanceTo(to);

            // A repeated point carries no length and no phase, and normalising it would divide by
            // zero. GraphGeometry's polylines can hold one where an elbow had no radius to spare.
            if (length <= 0f)
            {
                continue;
            }

            var direction = (to - from) / length;
            var walked = 0f;

            while (walked < length)
            {
                var phase = Mathf.PosMod(travelled + walked, period);
                var marking = phase < ShellPalette.DashLength;
                var remaining = marking ? ShellPalette.DashLength - phase : period - phase;
                var step = Mathf.Max(Mathf.Min(remaining, length - walked), MinDashStep);

                if (marking)
                {
                    node.DrawLine(
                        from + (direction * walked),
                        from + (direction * Mathf.Min(walked + step, length)),
                        color,
                        width,
                        antialiased: true);
                }

                walked += step;
            }

            travelled += length;
        }
    }

    /// <summary>
    /// A rule block's row in the programming view, and the keyword cap inside it. A <see
    /// cref="Row"/> is the wrong recipe: a block is not a label-and-value pair, it carries its
    /// category in its fill, and it is short enough that a <see cref="Box"/>'s inset would leave no
    /// room for the slots.
    /// <para>
    /// Highlighted covers both selection and focus, and is a border colour change only — a block
    /// that grew when selected would shift its own hit area and reflow every row beneath it.
    /// </para>
    /// </summary>
    public static StyleBoxFlat Block(Color fill, bool highlighted)
    {
        var box = Surface(
            fill,
            ShellPalette.RadiusMd,
            highlighted ? ShellPalette.Accent : ShellPalette.Border);

        box.ContentMarginLeft = ShellPalette.SpaceMd;
        box.ContentMarginRight = ShellPalette.SpaceMd;
        box.ContentMarginTop = ShellPalette.SpaceXs;
        box.ContentMarginBottom = ShellPalette.SpaceXs;
        return box;
    }

    /// <summary>A small pill: identifier badges, speed multipliers, alert counts. No border.</summary>
    public static StyleBoxFlat Chip(bool active)
    {
        var box = new StyleBoxFlat
        {
            BgColor = active ? ShellPalette.Accent : ShellPalette.Border,
            ContentMarginLeft = ShellPalette.SpaceSm,
            ContentMarginRight = ShellPalette.SpaceSm,
            ContentMarginTop = ShellPalette.SpaceXs,
            ContentMarginBottom = ShellPalette.SpaceXs,
        };
        box.SetCornerRadiusAll(ShellPalette.RadiusMd);
        return box;
    }

    /// <summary>
    /// A popover's chrome: the launch holoscreen's bay picker. An opaque panel
    /// fill rather than glass, because a popover sits over the glowing frame art and a translucent
    /// one would put line art behind its text. The accent border ties it to the box it opened from,
    /// which is selected in the same colour.
    /// </summary>
    public static StyleBoxFlat Popover()
    {
        var box = Surface(ShellPalette.BgPanel, ShellPalette.RadiusLg, ShellPalette.Accent);
        box.SetContentMarginAll(ShellPalette.SpaceMd);
        return box;
    }

    /// <summary>
    /// The demo director's glass: the briefing panel, and with <paramref name="compact"/> the
    /// objective tracker in the corner. A <see cref="Pane"/> in every respect but its border, which
    /// is <see cref="ShellPalette.ProjectionGuide"/> instead of the hairline
    /// <see cref="ShellPalette.Border"/>. The publisher demo spec (section 3) draws the briefing in
    /// the projection colours a bot's frame is drawn in; with the pane's own hairline it
    /// would read as one more docked panel that happened to open, and a directive the player is
    /// meant to stop and read has to look like it came from somewhere else.
    /// <para>
    /// Compact takes <see cref="Box"/>'s inset rather than the pane's, because the tracker sits over
    /// the working shell for the whole of a beat and every pixel of padding is shell it hides.
    /// </para>
    /// </summary>
    public static StyleBoxFlat Briefing(bool compact = false)
    {
        var box = Surface(ShellPalette.BgPanel, ShellPalette.RadiusLg, ShellPalette.ProjectionGuide);
        box.SetContentMarginAll(compact ? ShellPalette.SpaceLg : ShellPalette.Space2Xl);
        return box;
    }

    /// <summary>
    /// A strip laid over a mission scene so a reading on it can be read (the Missions panel's header,
    /// cargo bar and ticker, and a card's words): the deep glass, square and borderless, with the
    /// least inset a micro line needs. Just dark enough and no larger, because the spec keeps 80% of
    /// a featured scene unobscured and every pixel of padding is picture hidden.
    /// </summary>
    public static StyleBoxFlat Scrim()
    {
        var box = new StyleBoxFlat { BgColor = ShellPalette.BgGlassDeep };
        box.SetContentMarginAll(ShellPalette.SpaceXs);
        box.ContentMarginLeft = ShellPalette.SpaceSm;
        box.ContentMarginRight = ShellPalette.SpaceSm;
        return box;
    }

    /// <summary>
    /// A container on a <see cref="Scrim"/> that lets clicks through to what it lies over: the strip a
    /// reading over a mission scene sits in, the feed's header and foot and a card's.
    /// </summary>
    public static PanelContainer ScrimStrip()
    {
        var strip = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        strip.AddThemeStyleboxOverride("panel", Scrim());
        return strip;
    }

    /// <summary>
    /// A Missions panel card's frame: a recessed slot with the card's hairline, inset by that
    /// hairline only, so the still inside fills the square and the frame does not crop it a second
    /// time. Selection is not shown here: what a card stands for is shown in the main space.
    /// </summary>
    public static StyleBoxFlat MonitorCard()
    {
        var box = Surface(ShellPalette.BgSlot, ShellPalette.RadiusLg, ShellPalette.BorderCard);
        box.SetContentMarginAll(1);
        return box;
    }

    /// <summary>
    /// The projector glass's own box (<see cref="ProjectorGlass"/>): no fill and no border, only the
    /// pane's inset. The glass is drawn by the panel itself, beneath its children, because a
    /// stylebox has no gradient, no lit rim and nothing outside its rect, where the emitter sits.
    /// </summary>
    public static StyleBoxEmpty Projector()
    {
        var box = new StyleBoxEmpty();
        box.SetContentMarginAll(ShellPalette.Space2Xl);
        return box;
    }

    /// <summary>
    /// A reading set into the projector glass (the launch holoscreen's TRIP readout): no fill, so the
    /// glass shows through, and a square hairline in <see cref="ShellPalette.ProjectionGuide"/>, the
    /// colour the glass's own guides are drawn in. A <see cref="Briefing"/> box there would be an
    /// opaque panel laid on the glass, which reads as a second window and not as part of the pane.
    /// </summary>
    public static StyleBoxFlat GlassWell()
    {
        var box = Surface(Colors.Transparent, 0, ShellPalette.ProjectionGuide);
        box.SetContentMarginAll(ShellPalette.SpaceLg);
        return box;
    }

    /// <summary>
    /// A box set into the projector glass (the launch holoscreen's bays, its hangar rows and its
    /// picker's rows): the glass's own dark fill and a square hairline in
    /// <see cref="ShellPalette.ProjectionLine"/>, or the full projection colour when
    /// <paramref name="selected"/>. A <see cref="Card"/> there is an opaque, rounded console card laid
    /// on the glass, and a closed bay drawn as a recessed <see cref="ShellPalette.BgSlot"/> read as a
    /// black slab. A box that is not <paramref name="open"/> has no fill and gives its border up, so
    /// the dashed outline drawn over it is all there is: glass with nothing in it.
    /// </summary>
    public static StyleBoxFlat GlassCard(bool selected, bool open = true)
    {
        var box = Surface(
            open ? ShellPalette.GlassFill : Colors.Transparent,
            0,
            selected ? ShellPalette.Projection : ShellPalette.ProjectionLine,
            open ? 1 : 0);
        box.SetContentMarginAll(ShellPalette.SpaceMd);
        return box;
    }

    /// <summary>
    /// A lit mark on the projector glass: a band or a chip filled with the projection colour, its words dark on it
    /// (<see cref="LitText"/>). The one filled thing on the glass beside the trip's bar and a chosen entry, so it is kept
    /// for what must not be missed: that a screen is a simulation and a bot a virtual one (trip simulation spec,
    /// Decision 7). <paramref name="chip"/> is a word's size; a band takes a row's margins.
    /// </summary>
    public static StyleBoxFlat Lit(bool chip)
    {
        var box = new StyleBoxFlat { BgColor = ShellPalette.Projection };
        box.ContentMarginLeft = chip ? ShellPalette.SpaceSm : ShellPalette.SpaceLg;
        box.ContentMarginRight = box.ContentMarginLeft;
        box.ContentMarginTop = chip ? 0 : ShellPalette.SpaceXs;
        box.ContentMarginBottom = box.ContentMarginTop;
        return box;
    }

    /// <summary>A word on a <see cref="Lit"/> fill: dark, as a main command's text is on the accent.</summary>
    public static Label LitText(string text, string style)
    {
        var label = Text(text, style);
        label.AddThemeColorOverride("font_color", ShellPalette.BgBase);
        label.MouseFilter = Control.MouseFilterEnum.Ignore;
        return label;
    }

    /// <summary>A <see cref="Lit"/> chip holding one word, for beside a name.</summary>
    public static PanelContainer LitChip(string text)
    {
        var chip = new PanelContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
        };
        chip.AddThemeStyleboxOverride("panel", Lit(chip: true));
        chip.AddChild(LitText(text, Micro));
        return chip;
    }

    /// <summary>
    /// A word in a dashed outline of the projection colour, where a <see cref="LitChip"/> would stand: a note about
    /// what is shown that is no alarm and no command (a replay flown under other rules than its trip was). Dashed as
    /// the shell draws what is not quite the thing itself, an unbuilt slot and a simulation's edge. It takes the
    /// pointer, so it can carry a tooltip.
    /// </summary>
    public static PanelContainer DashedChip(string text)
    {
        var chip = new PanelContainer { SizeFlagsVertical = Control.SizeFlags.ShrinkCenter };
        var box = new StyleBoxEmpty
        {
            ContentMarginLeft = ShellPalette.SpaceSm + ShellPalette.SpaceXs,
            ContentMarginRight = ShellPalette.SpaceSm + ShellPalette.SpaceXs,
            ContentMarginTop = ShellPalette.SpaceXs,
            ContentMarginBottom = ShellPalette.SpaceXs,
        };
        chip.AddThemeStyleboxOverride("panel", box);

        var word = Text(text, Micro);
        word.AddThemeColorOverride("font_color", ShellPalette.Projection);
        word.MouseFilter = Control.MouseFilterEnum.Ignore;
        chip.AddChild(word);

        // Half a line in from the chip's own edge, so none of the outline is clipped.
        chip.Draw += () =>
        {
            var a = new Vector2(0.5f, 0.5f);
            var b = chip.Size - a;
            DrawDashedPolyline(chip, [a, new Vector2(b.X, a.Y), b, new Vector2(a.X, b.Y), a], ShellPalette.Projection, 1f);
        };
        return chip;
    }

    /// <summary>
    /// A popover on the projector glass (the launch holoscreen's bay picker): the glass's lit fill,
    /// opaque enough that the craft beneath does not show through its rows, under a full projection
    /// border, square as everything on the glass is. <see cref="Popover"/> is the console's.
    /// </summary>
    public static StyleBoxFlat GlassPopover()
    {
        var box = Surface(ShellPalette.GlassFillLit, 0, ShellPalette.Projection);
        box.SetContentMarginAll(ShellPalette.SpaceMd);
        return box;
    }

    /// <summary>
    /// An entry on the projector glass that is chosen by pressing it (the launch holoscreen's mission
    /// types and sites): a <see cref="GlassCard"/> at rest, lit on hover, and with the full
    /// projection border and corner brackets while chosen (a toggle's pressed state).
    /// <paramref name="inset"/> moves the text right of a picture the entry carries on its left, and
    /// <paramref name="below"/> lifts it over a line the entry carries under its name.
    /// </summary>
    public static void ApplyGlassEntry(Button button, int inset = 0, int below = 0)
    {
        StyleBoxFlat Entry(bool selected, Color fill)
        {
            var box = GlassCard(selected);
            box.BgColor = fill;
            box.ContentMarginLeft += inset;
            box.ContentMarginBottom += below;
            return box;
        }

        button.AddThemeStyleboxOverride("normal", Entry(false, ShellPalette.GlassFill));
        button.AddThemeStyleboxOverride("hover", Entry(false, ShellPalette.GlassFillLit));
        button.AddThemeStyleboxOverride("pressed", Entry(true, ShellPalette.GlassFillLit));
        button.AddThemeStyleboxOverride("hover_pressed", Entry(true, ShellPalette.GlassFillLit));
        button.AddThemeStyleboxOverride("disabled", Entry(false, Colors.Transparent));
        button.AddThemeStyleboxOverride("focus", Focus(Colors.Transparent));
        button.Draw += () =>
        {
            if (button.ButtonPressed)
            {
                ProjectorGlass.DrawBrackets(button, new Rect2(Vector2.Zero, button.Size));
            }
        };
    }

    /// <summary>
    /// A command on the projector glass (ACKNOWLEDGE, BEGIN): lit glass with a lit border, square, at a
    /// command's size, with corner brackets drawn just outside it, as the owner's sketch draws
    /// INITIATE MISSION. The brackets are drawn on the button's draw signal, which Godot emits after
    /// the button's own box and label, so they sit over its border and never under it.
    /// </summary>
    public static void ApplyProjected(Button button)
    {
        CommandSize(button, ShellPalette.ActionButtonWidth);
        var normal = Projected(ShellPalette.GlassCommand, ShellPalette.Projection);
        var lit = Projected(ShellPalette.GlassCommandHover, ShellPalette.GlassRim);
        button.AddThemeStyleboxOverride("normal", normal);
        button.AddThemeStyleboxOverride("hover", lit);
        button.AddThemeStyleboxOverride("pressed", lit);
        button.AddThemeStyleboxOverride("disabled", normal);
        button.AddThemeStyleboxOverride("focus", Projected(Colors.Transparent, ShellPalette.GlassRim));
        button.AddThemeColorOverride("font_color", ShellPalette.TextTitle);
        button.Draw += () => ProjectorGlass.DrawBrackets(button, new Rect2(Vector2.Zero, button.Size));
    }

    private static StyleBoxFlat Projected(Color fill, Color border)
    {
        var box = Surface(fill, 0, border);
        box.SetContentMarginAll(ShellPalette.SpaceMd);
        return box;
    }

    /// <summary>
    /// A bar's trough. Squared below 6px for the same reason its fill is: a curve larger than the
    /// shape carrying it reads as a rendering fault rather than as a style.
    /// </summary>
    public static StyleBoxFlat MeterTrough(int height) =>
        Surface(ShellPalette.BgBase, BarRadius(height));

    /// <summary>A bar's fill, in a single flat state colour. Flat, never a gradient.</summary>
    public static StyleBoxFlat MeterFill(Color color, int height) =>
        Surface(color, BarRadius(height));

    /// <summary>
    /// A thin bar of a permille reading (0 to 1000, as every ratio from the kernel is), filled in
    /// <paramref name="fill"/> over a <see cref="MeterTrough"/>, with no percentage and no mouse: the
    /// Missions feed's cargo bar and a card's trip bar. <paramref name="width"/> of 0 takes the width
    /// its container gives it.
    /// </summary>
    public static ProgressBar PermilleMeter(Color fill, int height, int width = 0)
    {
        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1000,
            ShowPercentage = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(width, height),
        };
        bar.AddThemeStyleboxOverride("fill", MeterFill(fill, height));
        bar.AddThemeStyleboxOverride("background", MeterTrough(height));
        return bar;
    }

    /// <summary>
    /// A 1px rule, square because a 1px rule has no corner to round. It carries no margin of its
    /// own — the surrounding layout owns the space around it.
    /// </summary>
    public static Control Divider() => new ColorRect
    {
        Color = ShellPalette.Border,
        CustomMinimumSize = new Vector2(0, 1),
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    /// <summary>A 1px vertical rule, for sections laid out side by side. The same square, marginless rule as <see cref="Divider"/>.</summary>
    public static Control VerticalDivider() => new ColorRect
    {
        Color = ShellPalette.Border,
        CustomMinimumSize = new Vector2(1, 0),
        MouseFilter = Control.MouseFilterEnum.Ignore,
    };

    private static StyleBoxFlat SliderTrack(Color fill)
    {
        var box = Surface(fill, ShellPalette.RadiusSm);
        box.ContentMarginTop = SliderTrackHeight / 2;
        box.ContentMarginBottom = SliderTrackHeight / 2;
        return box;
    }

    /// <summary>
    /// A flat square in one palette colour, for the one place Godot insists on a texture. Built
    /// here rather than shipped as an asset so the handle cannot drift off the palette the way an
    /// SVG with a colour baked into it would.
    /// </summary>
    private static ImageTexture Grabber(Color color)
    {
        var image = Image.CreateEmpty(SliderGrabberSize, SliderGrabberSize, false, Image.Format.Rgba8);
        image.Fill(color);
        return ImageTexture.CreateFromImage(image);
    }

    private static int BarRadius(int height) =>
        height >= MinRoundedBarHeight ? ShellPalette.RadiusSm : 0;

    /// <summary>
    /// The one recipe every box here is built from. <paramref name="borderWidth"/> defaults to the
    /// hairline everything wears, and exists so <see cref="Card"/> can ask for none at all without a
    /// second recipe to keep in step with this one.
    /// </summary>
    private static StyleBoxFlat Surface(Color fill, int radius, Color border, int borderWidth = 1)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = border };
        box.SetBorderWidthAll(borderWidth);
        box.SetCornerRadiusAll(radius);
        return box;
    }

    private static StyleBoxFlat Panel()
    {
        var box = Surface(ShellPalette.BgPanel, ShellPalette.RadiusLg);
        box.SetContentMarginAll(ShellPalette.SpaceMd);
        return box;
    }

    private static StyleBoxFlat Button(Color fill) => Command(fill, ShellPalette.Border);

    /// <summary>
    /// Focus replaces the resting border rather than adding a ring around it: a ring grows the
    /// control's drawn bounds inside a container that has already laid it out, and the neighbours
    /// shift as the player tabs through them.
    /// </summary>
    private static StyleBoxFlat Focus(Color fill) => Command(fill, ShellPalette.Accent);
}
