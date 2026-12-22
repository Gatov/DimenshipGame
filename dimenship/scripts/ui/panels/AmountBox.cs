using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The amount beside a command: MAKE's and EJECT's. A <see cref="SpinBox"/> keeps the keyboard after Enter, after an
/// arrow and after the button beside it is pressed, and Space, the pause key, is then typed into it; and an amount typed
/// without Enter is not its <see cref="Range.Value"/>. So this one gives the focus up, and the command takes what is
/// typed with <see cref="Commit"/> before it reads the value: EJECT once threw away the amount it was armed for under a
/// box that showed another.
/// <para>
/// Not a <c>NumberBox</c>, which is Programs' own: that one keeps the focus and has the editor's undo to answer to.
/// </para>
/// </summary>
public sealed partial class AmountBox : SpinBox
{
    public AmountBox()
    {
        UpdateOnTextChanged = false;
        GetLineEdit().TextSubmitted += _ => Release();

        // The arrows are the box's own and give its text the focus; a click in the text never comes here.
        GuiInput += @event =>
        {
            if (@event is InputEventMouseButton { Pressed: false, ButtonIndex: MouseButton.Left })
            {
                Release();
            }
        };
    }

    /// <summary>Whether the player is typing in it, when a refresh must leave it alone.</summary>
    public bool Typing => GetLineEdit().HasFocus();

    /// <summary>Gives the keyboard back.</summary>
    public void Release() => GetLineEdit().ReleaseFocus();

    /// <summary>Takes an amount typed and not submitted as the value, and gives the keyboard back.</summary>
    public void Commit()
    {
        Apply();
        Release();
    }
}
