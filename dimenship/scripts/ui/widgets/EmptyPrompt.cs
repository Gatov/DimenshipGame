using System;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What stands in the middle of a view with nothing in it yet: that it is empty, over the one command that fills it.
/// <para>
/// The same command is at the top of the view once there is something to look at. On an empty view that left the player with a
/// blank middle and the way on in a corner, so a view shows this in its place and hides the other meanwhile: the
/// same command twice would read as two. It is a main command of the usual size: filled and alone it is found at once, and a larger one shouted.
/// </para>
/// </summary>
public sealed partial class EmptyPrompt : CenterContainer
{
    private readonly Label _note;
    private readonly Button _command;

    public EmptyPrompt(string note, string command, Action pressed)
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceLg);
        AddChild(column);

        _note = ShellTheme.Text(note, ShellTheme.Note);
        _note.HorizontalAlignment = HorizontalAlignment.Center;
        column.AddChild(_note);

        _command = new Button { Text = command, SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        ShellTheme.ApplyPrimary(_command);
        Ladder.OnPress(_command, pressed);
        column.AddChild(_command);
    }

    /// <param name="offered">Whether the command is there to press; without it the note stands alone.</param>
    public void Refresh(string note, bool offered)
    {
        _note.Text = note;
        _command.Visible = offered;
    }
}
