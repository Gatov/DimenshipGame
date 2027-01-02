using System;
using Dimenship.ShellModel;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The question a press of the status bar's SKIP asks before it jumps the clock
/// (<c>docs/superpowers/specs/2027-01-02-skip-to-the-next-event-design.md</c>, Decision 9): what is under way, that the
/// clock jumps to the first of it to end and an hour at most, a tick to not be asked again, BACK and SKIP. A small panel
/// over the shell above the button, and a <see cref="Control"/>, never a <see cref="Window"/>, as every surface here is.
/// <para>
/// <b>It holds no keys and stops no clock</b>: it is on no <c>ModalLayer</c>, the vessel runs on behind it, and the line of
/// what is under way follows the vessel. So none of its buttons takes the keyboard's focus, or Space would press one where
/// it should pause. Enter is SKIP and Esc is BACK, read here, ahead of the GUI; a press anywhere else is BACK and is not
/// spent, so it still does what it was for.
/// </para>
/// <para>
/// It decides nothing. What it shows is <see cref="SkipState"/>'s, and it goes by itself once
/// <see cref="SkipPress.Withdrawn"/> says so (the last wait ended behind it, or a briefing, the launch screen or the
/// settings came up), asked every frame, because a paused vessel sends no snapshot and a modal surface opens on none.
/// </para>
/// </summary>
public sealed partial class SkipAsk : PanelContainer
{
    /// <summary>Wide enough that the sentence stands on two lines and a crowded vessel's waits on one.</summary>
    private const int Width = 340;

    /// <summary>The room between the panel and the button it stands over, and the least between it and the window's edge.</summary>
    private const int Gap = ShellPalette.SpaceMd;

    private const int ToggleWidth = 56;

    private readonly Func<SkipState> _state;
    private readonly Func<Control?> _anchor;

    private Label _waits = null!;
    private Button _dontAsk = null!;
    private string _shownLine = string.Empty;
    private bool _closing;

    /// <param name="state">What SKIP stands on now, read every frame.</param>
    /// <param name="anchor">The button the panel stands over; null, or out of the tree, and it stands in the window's corner.</param>
    public SkipAsk(Func<SkipState> state, Func<Control?> anchor)
    {
        _state = state;
        _anchor = anchor;
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = new Vector2(Width, 0);
    }

    /// <summary>Raised by SKIP, after the panel has closed, with whether DON'T ASK AGAIN was ticked.</summary>
    public Action<bool>? Confirmed { get; set; }

    /// <summary>Raised once, as the panel closes for any reason.</summary>
    public Action? Closed { get; set; }

    public override void _Ready()
    {
        // The tracker's box: solid, since it opens over working text, and bordered, since it is not of the panel it covers.
        AddThemeStyleboxOverride("panel", ShellTheme.Briefing());

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(column);

        column.AddChild(ShellTheme.Text(SkipWords.Title, ShellTheme.Tag));
        column.AddChild(ShellTheme.Wrapped(SkipWords.Sentence, ShellTheme.Prose));

        _waits = ShellTheme.Wrapped(string.Empty, ShellTheme.Strong);
        column.AddChild(_waits);

        var remember = new HBoxContainer();
        column.AddChild(remember);

        var caption = ShellTheme.Text(SkipWords.DontAsk, ShellTheme.Caption);
        caption.VerticalAlignment = VerticalAlignment.Center;
        caption.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        remember.AddChild(caption);

        // The settings menu's two-state button and not a check box, for its reason: the state is said in a word.
        _dontAsk = new Button
        {
            Text = "OFF",
            ToggleMode = true,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new Vector2(ToggleWidth, 0),
        };
        _dontAsk.Toggled += on => _dontAsk.Text = on ? "ON" : "OFF";
        remember.AddChild(_dontAsk);

        var commands = new HBoxContainer();
        column.AddChild(commands);

        // The way out stands left of the command, as everywhere.
        var back = new Button { Text = SkipWords.Back, FocusMode = FocusModeEnum.None };
        ShellTheme.ApplySecondary(back);
        back.Pressed += Close;
        commands.AddChild(back);

        commands.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        var skip = new Button { Text = SkipWords.Skip, FocusMode = FocusModeEnum.None };
        ShellTheme.ApplyPrimary(skip);
        skip.Pressed += Confirm;
        commands.AddChild(skip);

        Show(_state());
        Place();
    }

    public override void _Process(double delta)
    {
        var state = _state();
        if (SkipPress.Withdrawn(state))
        {
            Close();
            return;
        }

        Show(state);
        Place();
    }

    public override void _Input(InputEvent @event)
    {
        switch (@event)
        {
            // A press on the button the panel stands over is left to the button, whose press then does nothing while the
            // question is up: closed here first, that same press would open the question again.
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right } press
                when !Holds(this, press.Position) && !Holds(_anchor(), press.Position):
                Close();
                break;

            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }:
                GetViewport().SetInputAsHandled();
                Close();
                break;

            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Enter or Key.KpEnter }:
                GetViewport().SetInputAsHandled();
                Confirm();
                break;
        }
    }

    public void Close()
    {
        if (_closing)
        {
            return;
        }

        _closing = true;
        Closed?.Invoke();
        QueueFree();
    }

    /// <summary>Closed first, so whoever hears of the press finds no question up and the jump is not asked about twice.</summary>
    private void Confirm()
    {
        if (_closing)
        {
            return;
        }

        var dontAsk = _dontAsk.ButtonPressed;
        Close();
        Confirmed?.Invoke(dontAsk);
    }

    /// <summary>
    /// Whether a press landed on a control, asked of the press and not of where the pointer is now: the two differ for a
    /// press the rehearsal's hands push, and a panel that asked the pointer would stay up under a press made elsewhere.
    /// </summary>
    private static bool Holds(Control? control, Vector2 at) =>
        control is not null && control.IsInsideTree() && control.GetGlobalRect().HasPoint(at);

    private void Show(SkipState state)
    {
        var line = state.Line;
        if (line != _shownLine)
        {
            _shownLine = line;
            _waits.Text = line;
        }
    }

    /// <summary>
    /// Stands the panel over its button, left edge to left edge, and inside the window. Every frame: its height follows the
    /// line of what is under way, which may wrap, and the window may be resized under it. It is in no container, so
    /// nothing else gives it a size.
    /// </summary>
    private void Place()
    {
        ResetSize();

        var window = GetViewportRect().Size;
        var at = window - Size - new Vector2(Gap, Gap);
        if (_anchor() is { } anchor && anchor.IsInsideTree())
        {
            var button = anchor.GetGlobalRect();
            at = new Vector2(button.Position.X, button.Position.Y - Size.Y - Gap);
        }

        GlobalPosition = new Vector2(
            Mathf.Clamp(at.X, Gap, Mathf.Max(Gap, window.X - Size.X - Gap)),
            Mathf.Clamp(at.Y, Gap, Mathf.Max(Gap, window.Y - Size.Y - Gap)));
    }
}
