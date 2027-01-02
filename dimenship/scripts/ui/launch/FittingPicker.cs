using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One row of a <see cref="FittingPicker"/> or of Robotics' side panel, drawn by
/// a <see cref="PickerRow"/>: a name over a subline, an image (<c>res://</c> path,
/// <see cref="LineArtThumb.Create"/>; null draws a cross), a chip and a note on the right, whether
/// it can be chosen, whether it is what the box holds now, and whether it is a bot the launch refuses, whose subline is
/// then the reason and stands over a <see cref="CardVeil"/>. A row that only says something is not enabled and not refused.
/// </summary>
public sealed record PickerChoice(
    string Name,
    string? Subline = null,
    string? Art = null,
    bool Enabled = true,
    string? Note = null,
    string? Chip = null,
    bool Current = false,
    bool Refused = false);

/// <summary>
/// The choices one box offers, opened beside that box: the bots a craft bay can take on the launch
/// holoscreen (launch holoscreen spec, Decision 3). It draws the rows it is handed and knows nothing
/// of bays, in <see cref="PickerRow"/>s, under a title and a close button, with a notch pointing at the box.
/// It is glass (<see cref="ShellTheme.GlassPopover"/>), because an opaque popover read as a window laid on the pane.
/// <para>
/// A <see cref="Control"/> laid over the stage, never a <c>Window</c> or <c>PopupPanel</c>, for
/// the reason <see cref="SettingsOverlay"/> gives: the shell's frost shader samples
/// <c>SCREEN_UV</c>, and a second viewport would sample nothing.
/// </para>
/// <para>
/// It closes on its own close button, on a click anywhere outside it, and when the view asks
/// (<c>Esc</c>, a choice made, another field). The outside click is seen in <see cref="_Input"/> and
/// deliberately not consumed, so the click still lands on whatever it was aimed at — a click on
/// another box closes this picker and opens that box's in one gesture.
/// </para>
/// </summary>
public sealed partial class FittingPicker : PanelContainer
{
    private const int Width = 300;

    private const float NotchSize = 8f;

    private readonly string _title;
    private readonly List<PickerRow> _rows = new();
    private IReadOnlyList<PickerChoice> _choices;
    private VBoxContainer _list = null!;
    private bool _closing;

    /// <param name="title">The line across the top.</param>
    /// <param name="choices">The rows, top to bottom.</param>
    public FittingPicker(string title, IReadOnlyList<PickerChoice> choices)
    {
        _title = title;
        _choices = choices;
        MouseFilter = MouseFilterEnum.Stop;
        CustomMinimumSize = new Vector2(Width, 0);
    }

    /// <summary>Raised with the index of the chosen row.</summary>
    public Action<int>? Picked { get; set; }

    /// <summary>Raised once, as the picker closes for any reason.</summary>
    public Action? Closed { get; set; }

    /// <summary>Where the notch meets the picker's side, in its own coordinates.</summary>
    public float NotchY { get; set; }

    /// <summary>True when the notch is on the left edge, pointing left at a box to the picker's left.</summary>
    public bool NotchOnLeft { get; set; }

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", ShellTheme.GlassPopover());

        var column = new VBoxContainer();
        AddChild(column);

        var header = new HBoxContainer();
        column.AddChild(header);

        var title = new Label
        {
            Text = _title,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            ThemeTypeVariation = ShellTheme.Caption,
        };
        header.AddChild(title);

        var close = new Button
        {
            Icon = IconSlot.Load("control", "close"),
            FocusMode = FocusModeEnum.None,
            TooltipText = "Close",
        };

        if (close.Icon is null)
        {
            close.Text = "✕";
        }

        ShellTheme.ApplyGlass(close);
        close.Pressed += Close;
        header.AddChild(close);

        _list = new VBoxContainer();
        _list.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        column.AddChild(_list);

        Fill();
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

    /// <summary>
    /// Gives the keyboard's focus to the current row when there is one, so opening the picker asks for no change, and else to the first
    /// that takes it.
    /// </summary>
    public void FocusFirst() =>
        (_rows.Find(row => row.Current) ?? _rows.Find(row => row.FocusMode == FocusModeEnum.All))?.GrabFocus();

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
        ShellTheme.Clear(_list);
        _rows.Clear();
        Fill();
    }

    public override void _Input(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left or MouseButton.Right }
            && !GetGlobalRect().HasPoint(GetGlobalMousePosition()))
        {
            Close();
        }
    }

    public override void _Draw()
    {
        var edge = NotchOnLeft ? 0f : Size.X;
        var tip = new Vector2(edge + (NotchOnLeft ? -NotchSize : NotchSize), NotchY);
        var upper = new Vector2(edge, NotchY - NotchSize);
        var lower = new Vector2(edge, NotchY + NotchSize);

        DrawColoredPolygon(new[] { upper, tip, lower }, ShellPalette.GlassFillLit);
        DrawPolyline(new[] { upper, tip, lower }, ShellPalette.Projection, 1f, antialiased: true);
    }

    private void Fill()
    {
        for (var i = 0; i < _choices.Count; i++)
        {
            var index = i;
            var row = new PickerRow(_choices[i], glass: true) { Chosen = () => Picked?.Invoke(index) };
            _rows.Add(row);
            _list.AddChild(row);
        }
    }
}
