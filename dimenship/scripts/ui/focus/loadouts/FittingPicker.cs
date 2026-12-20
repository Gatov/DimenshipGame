using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One row of a <see cref="FittingPicker"/> or of Robotics' <see cref="LoadoutSidePanel"/>, drawn by
/// a <see cref="PickerRow"/>: a name over a subline, an image (<c>res://</c> path,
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
/// The choices one box offers, opened beside that box: the bots a craft bay can take on the launch
/// holoscreen (launch holoscreen spec, Decision 3). It draws the rows it is handed and knows nothing
/// of bays, in <see cref="PickerRow"/>s.
/// <para>
/// It once opened beside a loadout socket's box too. Robotics lists a socket's fittings in its side
/// panel now (<see cref="LoadoutSidePanel"/>, issue #93), in the same rows, so the two still read as
/// one look and not two copies.
/// </para>
/// </summary>
public sealed partial class FittingPicker : StagePopover
{
    private readonly bool _sublineOnHover;
    private readonly List<PickerRow> _rows = new();
    private IReadOnlyList<PickerChoice> _choices;

    /// <param name="title">The line across the top.</param>
    /// <param name="choices">The rows, top to bottom.</param>
    /// <param name="sublineOnHover">
    /// Whether a row's subline shows only while it is hovered or focused, for a subline that is a
    /// preview rather than part of what the row is (a bay's frame name is the latter).
    /// </param>
    /// <param name="glass">Drawn as glass, popover and rows, for the launch holoscreen's lit pane.</param>
    public FittingPicker(string title, IReadOnlyList<PickerChoice> choices, bool sublineOnHover = false, bool glass = false)
        : base(title)
    {
        _choices = choices;
        _sublineOnHover = sublineOnHover;
        Glass = glass;
    }

    /// <summary>Raised with the index of the chosen row.</summary>
    public Action<int>? Picked { get; set; }

    /// <summary>Raised with the index of the row hovered or focused.</summary>
    public Action<int>? Hovered { get; set; }

    public Action? HoverLeft { get; set; }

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
            var row = new PickerRow(_choices[i], _sublineOnHover, Glass)
            {
                Previewed = () => Hovered?.Invoke(index),
                Left = () => HoverLeft?.Invoke(),
                Chosen = () => Picked?.Invoke(index),
            };

            _rows.Add(row);
            rows.AddChild(row);
        }
    }
}
