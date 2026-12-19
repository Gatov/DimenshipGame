using System;
using System.Collections.Generic;
using Godot;

namespace Dimenship.Ui;

/// <summary>A vertical rule to draw down a ladder's row, at the indent column it belongs to.</summary>
public readonly record struct Guide(int Column, Color Colour);

/// <summary>
/// The rows a program is drawn as: a number in a gutter, an indent with its branch rules, and a block. Here and
/// not in the canvas, so a bot's program, when bots get programs the kernel runs, is drawn as a facility's is.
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
    /// its right.
    /// </summary>
    public static Control Row(Control content, int depth, List<Guide>? guides, int? number, Control? trailing = null)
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
        row.AddChild(new LadderIndent(depth, guides));
        content.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        row.AddChild(content);
        if (trailing is not null)
        {
            row.AddChild(trailing);
        }

        return row;
    }

    public static List<Guide> With(List<Guide>? guides, int column, Color colour)
    {
        var next = guides is null ? new List<Guide>() : new List<Guide>(guides);
        next.Add(new Guide(column, colour));
        return next;
    }

    public static Button SmallButton(string text, Action pressed)
    {
        var button = new Button { Text = text, FocusMode = Control.FocusModeEnum.All };
        ShellTheme.ApplyGlass(button);
        button.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        button.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        OnPress(button, pressed);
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
}
