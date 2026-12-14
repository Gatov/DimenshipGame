using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One row of a <see cref="FittingPicker"/>: a name over a subline, an image (<c>res://</c> path,
/// <see cref="LineArtThumb.Create"/>; null draws a cross), a chip and a note on the right, whether
/// it can be chosen, and whether it is what the box holds now.
/// </summary>
public sealed record PickerChoice(
    string Name,
    string? Subline,
    string? Art,
    bool Enabled,
    string? Note,
    string? Chip,
    bool Current);

/// <summary>
/// The choices one box offers, opened beside that box: the fittings a socket accepts in the loadout
/// console, the bots a craft bay can take on the launch holoscreen (launch holoscreen spec,
/// Decision 3). One picker for both, which draws the rows it is handed and knows neither, so a bay's
/// picker and a socket's are one look and not two copies.
/// <para>
/// For a socket, compatibility is the catalog's (<see cref="LoadoutCatalog.OfKind"/>), so there is no
/// incompatible row to list and explain. The last row is <c>CLEAR SOCKET</c>, the ticket's explicit
/// clear action, disabled and marked <c>ALREADY EMPTY</c> on an empty socket. Hovering or focusing a
/// row previews it: the row shows what choosing it would change (its subline, shown on hover only),
/// and the view hatches the same change onto the strip. A preview is never an edit — the view rolls
/// up a copy of the template — so it cannot reach the undo stack or the template.
/// </para>
/// </summary>
public sealed partial class FittingPicker : StagePopover
{
    private const int ImageSize = 40;

    /// <summary>A glass row's picture: a bot's frame drawing is wide, and in a 40px square it was a speck.</summary>
    private static readonly Vector2 GlassImage = new(72, 44);

    private readonly bool _sublineOnHover;
    private readonly List<Row> _rows = new();
    private IReadOnlyList<PickerChoice> _choices;

    /// <summary>The fitting id behind each of a socket picker's rows, null for <c>CLEAR SOCKET</c>.</summary>
    private readonly IReadOnlyList<string?>? _fittings;

    /// <param name="title">The line across the top.</param>
    /// <param name="choices">The rows, top to bottom.</param>
    /// <param name="sublineOnHover">
    /// Whether a row's subline shows only while it is hovered or focused: a socket's stat change is a
    /// preview, where a bay's frame name is part of what the row is.
    /// </param>
    /// <param name="glass">Drawn as glass, popover and rows, for the launch holoscreen's lit pane.</param>
    public FittingPicker(string title, IReadOnlyList<PickerChoice> choices, bool sublineOnHover = false, bool glass = false)
        : base(title)
    {
        _choices = choices;
        _sublineOnHover = sublineOnHover;
        Glass = glass;
    }

    /// <summary>A loadout socket's picker: every fitting of its kind, then <c>CLEAR SOCKET</c>.</summary>
    public FittingPicker(SocketDef socket, string? fitted)
        : this(
            $"COMPATIBLE {LoadoutCatalog.Label(socket.Kind).ToUpperInvariant()} FITTINGS",
            SocketChoices(socket, fitted),
            sublineOnHover: true)
    {
        _fittings = LoadoutCatalog.OfKind(socket.Kind).Select(fitting => (string?)fitting.Id).Append(null).ToList();
        Picked = index => Chosen?.Invoke(_fittings[index]);
        Hovered = index => Previewed?.Invoke(_fittings[index]);
        HoverLeft = () => PreviewCleared?.Invoke();
    }

    /// <summary>Raised with the index of the chosen row.</summary>
    public Action<int>? Picked { get; set; }

    /// <summary>Raised with the index of the row hovered or focused.</summary>
    public Action<int>? Hovered { get; set; }

    public Action? HoverLeft { get; set; }

    /// <summary>A socket picker's choice: the fitting's id, or null for <c>CLEAR SOCKET</c>.</summary>
    public Action<string?>? Chosen { get; set; }

    /// <summary>A socket picker's preview: the fitting's id, or null when <c>CLEAR SOCKET</c> is previewed.</summary>
    public Action<string?>? Previewed { get; set; }

    public Action? PreviewCleared { get; set; }

    /// <summary>The current row when there is one, so opening the picker previews no change.</summary>
    public override void FocusFirst()
    {
        foreach (var row in _rows)
        {
            if (row.Current)
            {
                row.GrabFocus();
                return;
            }
        }

        base.FocusFirst();
    }

    /// <summary>
    /// Redraws the rows when what they say has changed (the hangar's count moved under an open bay
    /// picker), and leaves them alone otherwise, so a refresh per snapshot does not take the hover
    /// or the focus from the row under the player's pointer.
    /// </summary>
    public void Refresh(IReadOnlyList<PickerChoice> choices)
    {
        if (choices.SequenceEqual(_choices))
        {
            return;
        }

        _choices = choices;
        if (!IsNodeReady())
        {
            return;
        }

        foreach (var row in _rows)
        {
            Rows.RemoveChild(row);
            row.QueueFree();
        }

        _rows.Clear();
        Fill(Rows);
    }

    protected override void Fill(VBoxContainer rows)
    {
        for (var i = 0; i < _choices.Count; i++)
        {
            var index = i;
            var row = new Row(_choices[i], _sublineOnHover, Glass)
            {
                Previewed = () => Hovered?.Invoke(index),
                Left = () => HoverLeft?.Invoke(),
                Chosen = () => Picked?.Invoke(index),
            };

            _rows.Add(row);
            rows.AddChild(row);
        }
    }

    private static IReadOnlyList<PickerChoice> SocketChoices(SocketDef socket, string? fitted)
    {
        var current = LoadoutCatalog.Fitting(fitted);
        var baseline = current?.Delta ?? default;

        var choices = LoadoutCatalog.OfKind(socket.Kind)
            .Select(fitting => new PickerChoice(
                fitting.Label,
                StatFormat.Change(fitting.Delta - baseline),
                LoadoutCatalog.FittingArtPath(fitting.Id),
                Enabled: true,
                Note: null,
                Chip: fitting.Id == fitted ? "FITTED" : null,
                Current: fitting.Id == fitted))
            .ToList();

        choices.Add(new PickerChoice(
            "CLEAR SOCKET",
            StatFormat.Change(default(StatBlock) - baseline),
            Art: null,
            Enabled: fitted is not null,
            Note: null,
            Chip: fitted is null ? "ALREADY EMPTY" : null,
            Current: false));

        return choices;
    }

    /// <summary>
    /// One candidate: image, name, a chip, and a subline with a note beside it. A row that is not
    /// enabled is drawn dim and takes no focus, and a press on it does nothing.
    /// </summary>
    private sealed partial class Row : PanelContainer
    {
        private readonly PickerChoice _choice;
        private readonly bool _sublineOnHover;
        private readonly bool _glass;

        private Label? _subline;
        private bool _hot;

        public Row(PickerChoice choice, bool sublineOnHover, bool glass)
        {
            _choice = choice;
            _sublineOnHover = sublineOnHover;
            _glass = glass;

            FocusMode = choice.Enabled ? FocusModeEnum.All : FocusModeEnum.None;
            MouseFilter = MouseFilterEnum.Stop;
        }

        public Action? Previewed { get; set; }

        public Action? Left { get; set; }

        public Action? Chosen { get; set; }

        public bool Current => _choice.Current;

        public override void _Ready()
        {
            AddThemeStyleboxOverride("panel", Chrome(hot: false));

            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
            AddChild(row);

            // A bot the bay cannot take is greyed, its picture drawn in the faint text colour.
            var area = _glass ? GlassImage : new Vector2(ImageSize, ImageSize);
            Control image = _choice.Art is null
                ? new IconSlot("control", "close", ImageSize, ShellPalette.TextDim)
                : LineArtThumb.Create(
                    _choice.Art, area, _choice.Enabled ? ShellPalette.Projection : ShellPalette.TextFaint);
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
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            };
            name.AddThemeColorOverride("font_color", _choice.Enabled ? ShellPalette.TextTitle : ShellPalette.TextDim);
            line.AddChild(name);

            if (_choice.Chip is not null)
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
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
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
            var pressed = @event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left }
                || @event.IsActionPressed("ui_accept");

            if (!pressed)
            {
                return;
            }

            if (_choice.Enabled)
            {
                Chosen?.Invoke();
            }

            AcceptEvent();
        }

        private StyleBoxFlat Chrome(bool hot) =>
            _glass ? ShellTheme.GlassCard(selected: hot) : ShellTheme.Card(selected: hot);

        private void Enter()
        {
            if (!_choice.Enabled)
            {
                return;
            }

            _hot = true;
            AddThemeStyleboxOverride("panel", Chrome(hot: true));
            if (_sublineOnHover && _subline is not null)
            {
                _subline.Visible = true;
            }

            Previewed?.Invoke();
        }

        private void Exit()
        {
            if (!_hot)
            {
                return;
            }

            _hot = false;
            AddThemeStyleboxOverride("panel", Chrome(hot: false));
            if (_sublineOnHover && _subline is not null)
            {
                _subline.Visible = false;
            }

            Left?.Invoke();
        }
    }
}
