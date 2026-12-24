using System.Collections.Generic;
using Dimenship.ShellModel;
using Dimenship.ShellModel.Inspector;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Draws a list of the inspector's rows. Its nodes are reused from one list to the next by position, so nothing in a row
/// may be pressed or hold a state of its own: a control that needs either belongs to a section
/// (<see cref="InspectorSection"/>), beside the lists.
/// </summary>
public sealed partial class RowList : VBoxContainer
{
    public RowList() => AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

    public void Show(IReadOnlyList<InspectorRow> rows)
    {
        while (GetChildCount() < rows.Count)
        {
            AddChild(new DetailRow());
        }

        while (GetChildCount() > rows.Count)
        {
            var extra = GetChild(GetChildCount() - 1);
            RemoveChild(extra);
            extra.QueueFree();
        }

        for (var i = 0; i < rows.Count; i++)
        {
            ((DetailRow)GetChild(i)).Update(rows[i]);
        }
    }

    /// <summary>
    /// A name, a value, and optionally a bar. One row type rather than three keeps
    /// <see cref="Show"/> a single loop no matter what is selected.
    /// </summary>
    private sealed partial class DetailRow : VBoxContainer
    {
        /// <summary>These bars are 4px, which is below the height a rounded fill is legible at.</summary>
        private const int BarHeight = 4;

        /// <summary>
        /// The widest a row's name may stand, in pixels, before it is cut with an ellipsis (its whole
        /// text in the tooltip). A name keeps its own width up to this and the value takes the rest,
        /// wrapping there; a 40-letter line's label as an INCOMING row's name once set the width of
        /// the whole panel (ShellRoot.InspectorWidth).
        /// </summary>
        private const int NameMaxWidth = 170;

        private IconSlot _icon = null!;
        private Label _name = null!;
        private Label _value = null!;
        private ProgressBar _bar = null!;
        private RowColour? _lastColour;
        private bool? _lastHeading;
        private bool? _lastProse;

        public override void _Ready()
        {
            AddThemeConstantOverride("separation", 0);

            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
            AddChild(row);

            // Always present, empty when the line has no icon: rows are recycled between
            // selections, and a slot that came and went would step every name in the list
            // sideways as the player clicked from one node to the next.
            _icon = new IconSlot(IconSlot.RowSize, ShellPalette.TextDim);
            row.AddChild(_icon);

            _name = new Label
            {
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                MouseFilter = MouseFilterEnum.Pass,
            };
            _name.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
            row.AddChild(_name);

            // The value takes the rest of the row, right-aligned, and wraps there rather than asking
            // for more: the panel is a fixed width (ShellRoot.InspectorWidth), and a reading that
            // widened it moved the whole graph beside it. A label ignores the mouse, so the press on
            // a queue row still lands on the row.
            _value = new Label
            {
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                HorizontalAlignment = HorizontalAlignment.Right,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            _value.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
            row.AddChild(_value);

            _bar = new ProgressBar
            {
                MinValue = 0,
                MaxValue = 1,
                ShowPercentage = false,
                CustomMinimumSize = new Vector2(0, BarHeight),
                MouseFilter = MouseFilterEnum.Ignore,
            };
            _bar.AddThemeStyleboxOverride("background", ShellTheme.MeterTrough(BarHeight));
            AddChild(_bar);
        }

        public void Update(InspectorRow line)
        {
            MouseFilter = MouseFilterEnum.Pass;
            if (_name.Text != line.Name)
            {
                _name.Text = line.Name;
                Cap(_name);
            }

            _value.Text = line.Value;

            // Rows are recycled between selections, so the face is set from the line each time,
            // and only when it changes, like the colour below.
            if (_lastProse != line.IsProse)
            {
                _lastProse = line.IsProse;
                _value.ThemeTypeVariation = line.IsProse ? ShellTheme.Prose : ShellTheme.Value;
            }

            if (line.Icon is { } reference)
            {
                _icon.SetIcon(reference.Domain, reference.Name);
            }
            else
            {
                _icon.Clear();
            }

            _bar.Visible = line.Fill.HasValue;
            if (line.Fill is { } fill)
            {
                _bar.Value = fill;
            }

            // Text dedupes internally; the theme overrides do not, so they are skipped whenever
            // nothing about the row's colour or kind has actually changed.
            if (_lastColour != line.Colour || _lastHeading != line.IsHeading)
            {
                _lastColour = line.Colour;
                var colour = Conditions.Colour(line.Colour);
                _lastHeading = line.IsHeading;
                _name.AddThemeColorOverride(
                    "font_color", line.IsHeading ? ShellPalette.TextFaint : ShellPalette.TextDim);
                _value.AddThemeColorOverride("font_color", colour);
                _bar.AddThemeStyleboxOverride("fill", ShellTheme.MeterFill(colour, BarHeight));

                // The glyph takes the row's own colour, so a blocked line reads as blocked from
                // its icon as well as from the word and the bar beside it.
                _icon.SetTint(line.IsHeading ? ShellPalette.TextFaint : colour);
            }
        }

        /// <summary>
        /// A trimmed label asks for no width of its own, so the name is given its text's width up to
        /// <see cref="NameMaxWidth"/>, and the tooltip carries the whole of it once it is cut.
        /// </summary>
        private static void Cap(Label name)
        {
            var width = name.GetThemeFont("font")
                .GetStringSize(name.Text, HorizontalAlignment.Left, -1, name.GetThemeFontSize("font_size")).X;
            name.CustomMinimumSize = new Vector2(Mathf.Ceil(Mathf.Min(width, NameMaxWidth)), 0);
            name.TooltipText = width > NameMaxWidth ? name.Text : string.Empty;
        }
    }
}
