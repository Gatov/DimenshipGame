using System;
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
/// A command that takes two presses (BUILD, PREPARE SPACE, EJECT, ASSEMBLE, DELETE, CANCEL ORDER), drawn one way
/// everywhere (<c>docs/superpowers/specs/2026-12-22-command-buttons-design.md</c>, rule 4): the command, which its
/// first press turns into <c>BACK</c> and <c>CONFIRM …</c>, over a line saying what the second press costs
/// when it costs something. Each of the six once armed in its own way, and none could be backed out of
/// except by selecting something else, which the player had to guess.
/// <para>
/// <b>It holds no gate and sends no command.</b> The owner's <c>ConfirmGate</c> or <c>SubjectGate</c> decides whether a
/// press confirms and what else disarms it; this reports presses and draws what it is told. A second copy
/// of the armed state here would one day confirm a press the gate had disarmed.
/// </para>
/// <para>
/// The command is one <see cref="Button"/> for the row's whole life, because a button replaced or hidden between
/// a press and its release loses the click. BACK stands on its left and is narrow, so a second press on
/// the middle of a wide command still confirms, as it did before BACK was there.
/// </para>
/// </summary>
public sealed partial class ConfirmRow : VBoxContainer
{
    private const string BackText = "BACK";

    private readonly Label _cost;
    private readonly Button _back;
    private readonly Button _command;

    private string _text = string.Empty;
    private string _confirm = string.Empty;
    private CommandLook _resting;
    private CommandLook _confirming;
    private CommandLook? _drawn;

    /// <param name="wide">
    /// True where the row is given its width (the inspector, an order's card): the command takes all of it and a
    /// long text is cut, whole in the tooltip, because nothing in the inspector may ask for width. False where
    /// it stands among others at its own size (DELETE), where a text that may be cut asks for none and
    /// the button would have no width at all.
    /// </param>
    public ConfirmRow(bool wide = true)
    {
        AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        _cost = ShellTheme.Text(string.Empty, ShellTheme.Prose);
        _cost.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _cost.AddThemeColorOverride("font_color", ShellPalette.TextTitle);
        _cost.Visible = false;

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(row);

        // Neither takes the focus: Space pauses the game everywhere, and a focused command would read a
        // pause as its second press.
        _back = new Button { Text = BackText, FocusMode = FocusModeEnum.None, Visible = false };
        ShellTheme.ApplySecondary(_back);
        _back.Pressed += () => BackPressed?.Invoke();
        row.AddChild(_back);

        _command = new Button
        {
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = wide ? TextServer.OverrunBehavior.TrimEllipsis : TextServer.OverrunBehavior.NoTrimming,
            ClipText = wide,
        };
        _command.Pressed += () => Pressed?.Invoke();
        row.AddChild(_command);

        // Under the row and not above it: a line that appears above the command pushes it down as it arms,
        // and the second press, in the same place, landed on the line.
        AddChild(_cost);
    }

    /// <summary>The command was pressed, at rest or armed. The owner's gate says which it counts as.</summary>
    public event Action? Pressed;

    /// <summary>BACK was pressed: the owner disarms its gate and calls <see cref="SetArmed"/>.</summary>
    public event Action? BackPressed;

    /// <summary>Draws a two-press command. <paramref name="cost"/> is shown only while armed.</summary>
    /// <param name="tooltip">Said on hover instead of the command's own text, such as why it is disabled.</param>
    public void Refresh(
        string text,
        string confirm,
        bool armed,
        string? cost = null,
        bool disabled = false,
        CommandLook resting = CommandLook.Primary,
        CommandLook confirming = CommandLook.Primary,
        string? tooltip = null)
    {
        _text = text;
        _confirm = confirm;
        _resting = resting;
        _confirming = confirming;
        _command.Disabled = disabled;
        SetArmed(armed, cost);
        if (tooltip is not null)
        {
            _command.TooltipText = tooltip;
        }
    }

    /// <summary>Draws a command that takes one press in the same place (VIEW ORDER, ORDER BULKHEADS).</summary>
    public void RefreshPlain(string text, CommandLook look, bool disabled = false) =>
        Refresh(text, text, armed: false, disabled: disabled, resting: look, confirming: look);

    /// <summary>
    /// Draws the row armed or at rest now, from the last <see cref="Refresh"/>. The owner calls it on the press
    /// itself: a paused game delivers no snapshot, and a row that waited for one stayed as it was.
    /// </summary>
    public void SetArmed(bool armed, string? cost = null)
    {
        _command.Text = armed ? _confirm : _text;
        _command.TooltipText = _command.Text;
        _back.Visible = armed;
        _cost.Text = cost ?? string.Empty;
        _cost.Visible = armed && cost is not null;

        var look = armed ? _confirming : _resting;
        if (look == _drawn)
        {
            return;
        }

        _drawn = look;
        switch (look)
        {
            case CommandLook.Primary:
                ShellTheme.ApplyPrimary(_command);
                break;
            case CommandLook.Destructive:
                ShellTheme.ApplyDestructive(_command);
                break;
            default:
                ShellTheme.ApplySecondary(_command);
                break;
        }
    }
}
