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
    private bool _focused;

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

        var name = Text(_name, _pressed is null ? ShellPalette.TextFaint : ShellPalette.TextTitle, ShellPalette.FontBody);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(name);
        var note = Text(_note, _pressed is null ? ShellPalette.TextFaint : ShellPalette.TextDim, ShellPalette.FontMicro);
        note.TextOverrunBehavior = TextServer.OverrunBehavior.NoTrimming;
        top.AddChild(note);

        if (_under is not null)
        {
            column.AddChild(Text(_under, ShellPalette.TextDim, ShellPalette.FontMicro));
        }

        MouseEntered += () => Set(ref _hovered, true);
        MouseExited += () => Set(ref _hovered, false);
        FocusEntered += () => Set(ref _focused, true);
        FocusExited += () => Set(ref _focused, false);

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

    private static Label Text(string text, Color colour, int size)
    {
        var label = new Label
        {
            Text = text,
            MouseFilter = MouseFilterEnum.Ignore,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        };
        label.AddThemeColorOverride("font_color", colour);
        label.AddThemeFontSizeOverride("font_size", size);
        return label;
    }

    private void Set(ref bool state, bool value)
    {
        if (state == value)
        {
            return;
        }

        state = value;
        Apply();
    }

    private void Apply() => AddThemeStyleboxOverride("panel", ShellTheme.Block(
        _active || (_hovered && _pressed is not null) ? ShellPalette.BgGlassHover : ShellPalette.BgPanel,
        highlighted: _active || _focused));
}
