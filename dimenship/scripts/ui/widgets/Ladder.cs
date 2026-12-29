using System;
using System.Collections.Generic;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The rows a program is drawn as: a number in a gutter, an indent with its branch rules, and a block. Here and
/// not in the canvas, so a bot's program, when bots get programs the kernel runs, is drawn as a facility's is.
/// <para>
/// And what a press on Programs or Robotics does with the keyboard's focus: a button that lets go of it (<see cref="OnPress"/>),
/// and a name that is typed again in its place (<see cref="WireRename"/>).
/// </para>
/// </summary>
public static class Ladder
{
    /// <summary>One indent level.</summary>
    public const int IndentWidth = 20;

    /// <summary>The gutter, wide enough for a three-digit block number.</summary>
    private const int GutterWidth = 28;

    /// <summary>The vertical rule marking a branch body. Drawn at full opacity, never dimmed:
    /// it is the only thing carrying nesting depth visually.</summary>
    public const int GuideWidth = 2;

    /// <summary>
    /// One row: the gutter number, the indent and its vertical rules, the block, and whatever the row carries on
    /// its right. <paramref name="guides"/> are the colours of the rules it stands under, outermost first, one to each
    /// level it is indented.
    /// </summary>
    public static Control Row(Control content, IReadOnlyList<Color> guides, int? number, Control? trailing = null)
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 0);

        row.AddChild(new Label
        {
            Text = number?.ToString() ?? string.Empty,
            CustomMinimumSize = new Vector2(GutterWidth, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ThemeTypeVariation = ShellTheme.Note,
        });
        row.AddChild(new LadderIndent(guides));
        content.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(content);
        if (trailing is not null)
        {
            row.AddChild(trailing);
        }

        return row;
    }

    /// <summary>A button wired through <see cref="OnPress"/>.</summary>
    /// <param name="look">The look of a command; null for the small controls, which wear the glass.</param>
    public static Button Button(string text, Action pressed, Action<Button>? look = null)
    {
        var button = new Button { Text = text };
        (look ?? ShellTheme.ApplyGlass)(button);
        OnPress(button, pressed);
        return button;
    }

    /// <summary>The same for a row of the ladder: small and dim, since a block is one row high.</summary>
    public static Button SmallButton(string text, Action pressed)
    {
        var button = Button(text, pressed);
        button.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        button.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        return button;
    }

    /// <summary>
    /// Wires a button of this screen to let go of the focus as it is pressed. Space pauses the game everywhere, and a
    /// button that kept the focus took it as a second press: a pause after CLONE made another copy, and one after
    /// DELETE confirmed it. Not a button that takes no focus, because the press on APPLY taking it is what makes a
    /// number being typed count.
    /// </summary>
    public static void OnPress(Button button, Action pressed) => button.Pressed += () =>
    {
        button.ReleaseFocus();
        pressed();
    };

    /// <summary>
    /// Makes <paramref name="field"/> the place where <paramref name="name"/> is typed again, once <see cref="BeginRename"/>
    /// shows it. Enter gives what was typed; Escape, or the focus going anywhere else, leaves the name as it was.
    /// </summary>
    public static void WireRename(LineEdit field, Label name, Action<string> given)
    {
        field.TextSubmitted += text =>
        {
            EndRename(field, name);
            given(text);
        };
        field.FocusExited += () => EndRename(field, name);
        field.GuiInput += @event =>
        {
            if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
            {
                field.AcceptEvent();
                EndRename(field, name);
            }
        };
    }

    public static void BeginRename(LineEdit field, Label name)
    {
        field.Text = name.Text;
        name.Visible = false;
        field.Visible = true;
        field.GrabFocus();
        field.SelectAll();
    }

    /// <summary>The name is no longer being typed. For whatever else ends it than the field itself, such as another subject on the screen.</summary>
    public static void EndRename(LineEdit field, Label name)
    {
        field.Visible = false;
        name.Visible = true;
    }
}
