using System;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One row of the Programs screen's lists: a name, what is said of it at the right, and a second line under both
/// when there is one.
/// <para>
/// A <see cref="PanelContainer"/> rather than a <see cref="Button"/>, following
/// <see cref="NodeCard"/>: a Button lays out no children at all, so its label would be the only
/// thing it could ever hold. The control states are drawn here instead.
/// </para>
/// <para>
/// The active row keeps its highlight permanently rather than only on hover, so what is picked can be read without
/// moving the pointer. A row with nothing to press is drawn dim and takes no focus.
/// </para>
/// </summary>
public sealed partial class ListRow : PanelContainer
{
    private readonly string _name;
    private readonly string _note;
    private readonly string? _under;
    private readonly bool _active;
    private readonly Action? _pressed;

    private bool _hovered;

    public ListRow(string name, string note, string? under, bool active, Action? pressed)
    {
        _name = name;
        _note = note;
        _under = under;
        _active = active;
        _pressed = pressed;
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = pressed is null ? FocusModeEnum.None : FocusModeEnum.All;
        TooltipText = under is null ? name : $"{name}\n{under}";
    }

    public override void _Ready()
    {
        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 0);
        AddChild(column);

        var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        top.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        column.AddChild(top);

        var name = Text(_name, ShellTheme.Strong);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        if (_pressed is null)
        {
            name.AddThemeColorOverride("font_color", ShellPalette.TextFaint);
        }

        top.AddChild(name);
        var note = Text(_note, _pressed is null ? ShellTheme.Note : ShellTheme.Caption);
        note.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        top.AddChild(note);

        if (_under is not null)
        {
            column.AddChild(Text(_under, ShellTheme.Caption));
        }

        MouseEntered += () => Hover(true);
        MouseExited += () => Hover(false);
        FocusEntered += Apply;
        FocusExited += Apply;

        Apply();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_pressed is null)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }:
                GrabFocus();
                AcceptEvent();
                _pressed();
                break;

            case InputEventKey { Pressed: true, Echo: false, Keycode: Key.Enter or Key.KpEnter }:
                AcceptEvent();
                _pressed();
                break;
        }
    }

    private static Label Text(string text, string style)
    {
        var label = ShellTheme.Text(text, style);
        label.MouseFilter = MouseFilterEnum.Ignore;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        return label;
    }

    private void Hover(bool hovered)
    {
        _hovered = hovered;
        Apply();
    }

    private void Apply() => AddThemeStyleboxOverride("panel", ShellTheme.Block(
        _active || (_hovered && _pressed is not null) ? ShellPalette.BgGlassHover : ShellPalette.BgPanel,
        highlighted: _active || HasFocus()));
}
