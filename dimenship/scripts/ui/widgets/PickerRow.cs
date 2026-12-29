using System;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One candidate: image, name, a chip, and a subline with a note beside it. A row that is not
/// enabled is drawn dim and takes no focus, and a press on it does nothing.
/// <para>
/// Its own type, out of <see cref="FittingPicker"/>, so the launch bay's popover and Robotics' side
/// panel list their candidates in one row and not two that drift.
/// A wrapping row's name wraps as its subline does, because the side zone is a fixed width and
/// nothing in it may ask for more; there is no tooltip repeating the name, which said nothing the
/// row did not already show.
/// </para>
/// </summary>
public sealed partial class PickerRow : PanelContainer
{
    private const int ImageSize = 40;

    /// <summary>A glass row's picture, wide because it is a bot's frame drawing, which in a 40px square was a speck.</summary>
    private static readonly Vector2 WideImage = new(72, 44);

    private readonly PickerChoice _choice;
    private readonly bool _sublineOnHover;
    private readonly bool _glass;
    private readonly bool _wrap;

    private Label? _subline;
    private bool _hot;
    private bool _selected;

    /// <param name="wrap">
    /// Whether the name and the subline wrap rather than cutting with an ellipsis: a popover can be as
    /// wide as its longest row, but the side zone cannot, and a name or a stat change cut short there
    /// is a reading lost.
    /// </param>
    public PickerRow(PickerChoice choice, bool sublineOnHover, bool glass, bool wrap = false)
    {
        _choice = choice;
        _sublineOnHover = sublineOnHover;
        _glass = glass;
        _wrap = wrap;

        FocusMode = choice.Enabled ? FocusModeEnum.All : FocusModeEnum.None;
        MouseFilter = MouseFilterEnum.Stop;
    }

    /// <summary>The row took the pointer or the keyboard focus: it is the one being looked at.</summary>
    public Action? Entered { get; set; }

    /// <summary>The row lost the pointer and the focus it had taken.</summary>
    public Action? Exited { get; set; }

    /// <summary>
    /// The row's commitment: a click, or with <see cref="SelectFirst"/> a double-click; <c>Enter</c>
    /// on a focused row either way.
    /// </summary>
    public Action? Chosen { get; set; }

    /// <summary>A single click on a <see cref="SelectFirst"/> row: it is selected, and nothing is committed.</summary>
    public Action? Picked { get; set; }

    /// <summary>
    /// Whether a single click selects the row rather than choosing it, for a list whose rows are read
    /// before one is taken (Robotics' side panel, whose statistics follow the selected row). A
    /// double-click or <c>Enter</c> still chooses. A popover's rows choose on a click, as they always did.
    /// </summary>
    public bool SelectFirst { get; init; }

    /// <inheritdoc cref="FittingBox.LeavesSpace"/>
    public bool LeavesSpace { get; init; }

    /// <summary>
    /// Drawn greyed, as a disabled row is, while still taking the hover, the focus and a click: for a
    /// choice that can be read but not taken (a fitting with no room for it). A disabled row cannot be
    /// highlighted, so its statistics could not be read at all.
    /// </summary>
    public bool Muted { get; init; }

    /// <summary>Whether the row is drawn in its full colours rather than greyed.</summary>
    private bool Lit => _choice.Enabled && !Muted;

    public bool Current => _choice.Current;

    /// <summary>
    /// Marks the row as the one chosen in its list (<see cref="ShellTheme.CardMarked"/>) until told
    /// otherwise. Drawn unlike a hovered row, so a list with one row marked and another hovered says
    /// which is which.
    /// </summary>
    public void SetSelected(bool selected)
    {
        _selected = selected;

        if (IsNodeReady())
        {
            AddThemeStyleboxOverride("panel", Chrome());
        }
    }

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", Chrome());

        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(row);

        // A bot the bay cannot take is greyed, its picture drawn in the faint text colour.
        var area = _glass ? WideImage : new Vector2(ImageSize, ImageSize);
        Control image = _choice.Art is null
            ? new IconSlot("control", "close", ImageSize, ShellPalette.TextDim)
            : LineArtThumb.Create(
                _choice.Art, area, Lit ? ShellPalette.Projection : ShellPalette.TextFaint);
        if (_choice.Art is null && _glass)
        {
            // The cross stands in the width a picture takes, so LEAVE EMPTY's name lines up with the bots'.
            var holder = new CenterContainer { CustomMinimumSize = area, MouseFilter = MouseFilterEnum.Ignore };
            holder.AddChild(image);
            image = holder;
        }

        row.AddChild(image);

        var column = new VBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        row.AddChild(column);

        var line = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        line.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        column.AddChild(line);

        var name = new Label
        {
            Text = _choice.Name,
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = _wrap ? TextServer.OverrunBehavior.NoTrimming : TextServer.OverrunBehavior.TrimEllipsis,
            AutowrapMode = _wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
        };
        name.AddThemeColorOverride("font_color", Lit ? ShellPalette.TextTitle : ShellPalette.TextDim);
        line.AddChild(name);

        if (_choice.Chip is not null && _glass)
        {
            // On the glass a chip is a lit mark, as a bay's is: the same bot wears the same chip in its row and its bay.
            line.AddChild(ShellTheme.LitChip(_choice.Chip));
        }
        else if (_choice.Chip is not null)
        {
            var chip = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            chip.AddThemeStyleboxOverride("panel", ShellTheme.Chip(active: _choice.Current));

            var text = new Label { Text = _choice.Chip, MouseFilter = MouseFilterEnum.Ignore };
            text.AddThemeColorOverride("font_color", _choice.Current ? ShellPalette.TextTitle : ShellPalette.TextDim);
            text.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
            chip.AddChild(text);
            line.AddChild(chip);
        }

        MouseEntered += Enter;
        MouseExited += Exit;
        FocusEntered += Enter;
        FocusExited += Exit;

        if (_choice.Subline is null && _choice.Note is null)
        {
            return;
        }

        var under = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        under.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        column.AddChild(under);

        _subline = new Label
        {
            Text = _choice.Subline ?? "",
            Visible = !_sublineOnHover,
            MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = _wrap ? TextServer.OverrunBehavior.NoTrimming : TextServer.OverrunBehavior.TrimEllipsis,
            AutowrapMode = _wrap ? TextServer.AutowrapMode.WordSmart : TextServer.AutowrapMode.Off,
            ThemeTypeVariation = _sublineOnHover ? ShellTheme.Micro : ShellTheme.Note,
        };
        under.AddChild(_subline);

        if (_choice.Note is not null)
        {
            var note = ShellTheme.Text(_choice.Note, ShellTheme.Note);
            note.MouseFilter = MouseFilterEnum.Ignore;
            note.HorizontalAlignment = HorizontalAlignment.Right;
            under.AddChild(note);
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } click)
        {
            // The first click of a double-click selects too, so the second only has to choose.
            if (SelectFirst && !click.DoubleClick)
            {
                if (_choice.Enabled)
                {
                    Picked?.Invoke();
                }

                AcceptEvent();
                return;
            }
        }
        else if (!@event.IsActionPressed("ui_accept") || (LeavesSpace && @event is InputEventKey { Keycode: Key.Space }))
        {
            return;
        }

        if (_choice.Enabled)
        {
            Chosen?.Invoke();
        }

        AcceptEvent();
    }

    /// <summary>
    /// Keeps the row drawn as hovered after the pointer has left it, while its list still shows its
    /// statistics: Robotics' side panel holds the last hovered row while the pointer travels from it
    /// to the FIT button below, and the row should still say which one FIT is for.
    /// </summary>
    public void SetLit(bool lit)
    {
        if (_lit == lit)
        {
            return;
        }

        _lit = lit;

        if (IsNodeReady())
        {
            AddThemeStyleboxOverride("panel", Chrome());
        }
    }

    private bool _lit;

    /// <summary>
    /// Lit only by <see cref="SetLit"/>, never by its own hover or focus. Robotics' side panel sets it
    /// and lights the one row whose statistics it shows: lit by itself, a row with the keyboard focus
    /// and another under the pointer both drew the hover outline, and nothing said which of the two the
    /// statistics followed.
    /// </summary>
    public bool LitByOwner { get; init; }

    private bool Hot => LitByOwner ? _lit : _hot || _lit;

    /// <summary>Hovered, focused or held lit first, then marked, then plain.</summary>
    private StyleBoxFlat Chrome() =>
        _glass ? ShellTheme.GlassCard(selected: Hot)
        : Hot ? ShellTheme.Card(selected: true)
        : _selected ? ShellTheme.CardMarked()
        : ShellTheme.Card(selected: false);

    private void Enter()
    {
        if (!_choice.Enabled)
        {
            return;
        }

        _hot = true;
        AddThemeStyleboxOverride("panel", Chrome());
        if (_sublineOnHover && _subline is not null)
        {
            _subline.Visible = true;
        }

        Entered?.Invoke();
    }

    private void Exit()
    {
        if (!_hot)
        {
            return;
        }

        _hot = false;
        AddThemeStyleboxOverride("panel", Chrome());
        if (_sublineOnHover && _subline is not null)
        {
            _subline.Visible = false;
        }

        Exited?.Invoke();
    }
}
