using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A number on a block, which knows whether one is being typed into it and not given yet.
/// <para>
/// Pressing an arrow puts the focus in the box's text, and a text box keeps Ctrl+Z and Ctrl+Y for its own text. With
/// nothing typed there is none to undo, so the program's undo did nothing after the commonest edit of all;
/// <see cref="ProgramsFocus"/> asks <see cref="Typing"/> to tell whose undo is meant.
/// </para>
/// </summary>
public sealed partial class NumberBox : SpinBox
{
    public bool Typing { get; private set; }

    public override void _Ready()
    {
        // TextChanged is the player's typing alone; the arrows and the editor set the text without it.
        var text = GetLineEdit();
        text.TextChanged += _ => Typing = true;
        text.TextSubmitted += _ => Typing = false;
        text.FocusExited += () => Typing = false;
        ValueChanged += _ => Typing = false;
    }
}
