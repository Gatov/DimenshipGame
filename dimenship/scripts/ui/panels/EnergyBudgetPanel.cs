using System.Collections.Generic;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Computing;
using Godot;

namespace Dimenship.Ui;

/// <summary>Where the vessel's power goes, and how often it runs out.</summary>
public sealed partial class EnergyBudgetPanel : PanelBase
{
    /// <summary>A pane-scale meter, tall enough to carry the small radius.</summary>
    private const int DrawBarHeight = 6;

    private VBoxContainer _column = null!;
    private Label _capacity = null!;
    private Label _draw = null!;
    private ProgressBar _drawBar = null!;
    private VBoxContainer _consumers = null!;
    private Label _reserve = null!;
    private Label _capHits = null!;
    private Label _starved = null!;

    public override PanelId Id => ShellRoot.EnergyBudgetId;

    public override string Title => "Energy Budget";

    public override void _Ready()
    {
        _column = new VBoxContainer();
        AddChild(_column);

        _capacity = AddRow("CAPACITY", ShellPalette.TextPrimary, "capacity");
        // Readings, not warnings: amber means waiting (UX-04), and drawing power is what a working
        // vessel does, as the power card already reads it. Only a reserve run dry takes a state colour.
        _draw = AddRow("DRAW", ShellPalette.TextPrimary, "energy");

        _drawBar = Bar(DrawBarHeight);
        _drawBar.AddThemeStyleboxOverride("fill", ShellTheme.MeterFill(ShellPalette.Accent, DrawBarHeight));
        _column.AddChild(_drawBar);

        _column.AddChild(ShellTheme.Text("BY CONSUMER", ShellTheme.Note));

        _consumers = new VBoxContainer();
        _consumers.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        _column.AddChild(_consumers);

        _reserve = AddRow("RESERVE", ShellPalette.TextPrimary, "durability");
        _capHits = AddRow("CAP HITS", ShellPalette.StateFault, "alert");

        // Sits next to CAP HITS because the two answer different questions and the operator needs
        // both: CAP HITS is "ran flat out", STARVED is "something was refused". Neither implies
        // the other, and RESERVE reads healthy during starvation.
        _starved = AddRow("STARVED", ShellPalette.StateFault, "alert");
    }

    public override void OnSnapshot(WorldSnapshot snapshot)
    {
        var energy = snapshot.Energy;

        _capacity.Text = $"{Units.Format(energy.Capacity)} MW";
        _draw.Text = $"{Units.Format(energy.Draw)} MW";
        _drawBar.Value = ShellMath.Fill(energy.Draw, energy.Capacity);
        _reserve.Text = $"{Units.Format(energy.Reserve)} MW";
        ShellTheme.Tint(_reserve, energy.Reserve == 0 ? ShellPalette.StateFault : ShellPalette.TextPrimary);
        _capHits.Text = energy.CapHits.ToString();

        // Faint while nothing has starved, so a zero does not read as a live alarm.
        _starved.Text = energy.StarvedTicks.ToString();
        ShellTheme.Tint(_starved, energy.StarvedTicks > 0 ? ShellPalette.StateFault : ShellPalette.TextFaint);

        var consumers = Consumers(snapshot);
        ShellTheme.Rows(_consumers, consumers.Count, static () => new ConsumerRow());
        for (var i = 0; i < consumers.Count; i++)
        {
            _consumers.GetChild<ConsumerRow>(i).Update(consumers[i], energy.Capacity);
        }
    }

    /// <summary>
    /// Everything that draws power, in the order the engine grants it: sinks, the computer, then facilities,
    /// then transport lines. A budget that listed only some of its consumers would not add up to
    /// the draw shown above it, which is the one thing this panel exists to make true.
    /// </summary>
    private static List<Consumer> Consumers(WorldSnapshot snapshot)
    {
        var consumers = new List<Consumer>(
            snapshot.Sinks.Count + 1 + snapshot.Executors.Count + snapshot.Transports.Count);

        // Each kind brings its own glyph, so the list reads as three kinds of consumer rather than
        // as one undifferentiated column. A sink is the only one with no thing behind it to draw:
        // it is a standing load on the pool, and takes the pool's own glyph.
        foreach (var sink in snapshot.Sinks)
        {
            consumers.Add(new Consumer(sink.Label, sink.PowerDraw, "status", "energy"));
        }

        // What the tick charged, not what the computer draws now, which a command may have changed since.
        if (snapshot.Computer is { } computer)
        {
            consumers.Add(new Consumer(ComputingReport.Title, computer.PowerDrawLastTick, "facility", "computing"));
        }

        foreach (var executor in snapshot.Executors)
        {
            consumers.Add(new Consumer(
                executor.Label,
                executor.PowerDraw,
                "facility",
                executor.Type.ToString().ToLowerInvariant()));
        }

        foreach (var transport in snapshot.Transports)
        {
            consumers.Add(new Consumer(
                transport.Label, transport.PowerDraw, "control", "chevron_right"));
        }

        return consumers;
    }

    /// <summary>One power consumer, flattened from whichever kind of thing it is.</summary>
    private readonly record struct Consumer(
        string Name, long Draw, string IconDomain, string IconName);

    /// <summary>
    /// A fixed name-and-value line. The icon names a glyph in the status domain — these rows all
    /// report a condition rather than a thing, so none of them reach into another domain.
    /// </summary>
    private Label AddRow(string name, Color valueColor, string icon)
    {
        var value = ShellTheme.Text(string.Empty, ShellTheme.Value);
        value.AddThemeColorOverride("font_color", valueColor);
        var (slot, label) = Line(_column, value);
        slot.SetIcon("status", icon);
        label.Text = name;
        return value;
    }

    /// <summary>A line with <paramref name="value"/> at its far end, and the icon and the name before it for the caller to set.</summary>
    private static (IconSlot Icon, Label Name) Line(VBoxContainer column, Label value)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        column.AddChild(row);

        var icon = new IconSlot(IconSlot.RowSize, ShellPalette.TextDim);
        row.AddChild(icon);
        var name = ShellTheme.Text(string.Empty, ShellTheme.Caption);
        name.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(name);
        row.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });
        row.AddChild(value);
        return (icon, name);
    }

    /// <summary>A bar of a share, from 0 to 1, over its trough. Its fill is the caller's.</summary>
    private static ProgressBar Bar(int height)
    {
        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, height),
        };
        bar.AddThemeStyleboxOverride("background", ShellTheme.MeterTrough(height));
        return bar;
    }

    private sealed partial class ConsumerRow : VBoxContainer
    {
        /// <summary>These bars are 4px, which is below the height a rounded fill is legible at.</summary>
        private const int BarHeight = 4;

        // Only two fill styleboxes are ever needed (drawing or idle). Hoisted to statics created
        // once rather than allocated fresh by ShellTheme.MeterFill on every Update call.
        private static readonly StyleBoxFlat DrawingFill =
            ShellTheme.MeterFill(ShellPalette.StateOk, BarHeight);

        private static readonly StyleBoxFlat IdleFill =
            ShellTheme.MeterFill(ShellPalette.TextFaint, BarHeight);

        private IconSlot _icon = null!;
        private Label _name = null!;
        private Label _value = null!;
        private ProgressBar _bar = null!;
        private bool? _lastDrawing;

        public override void _Ready()
        {
            AddThemeConstantOverride("separation", 0);

            _value = ShellTheme.Reading(ShellPalette.FontMicro);
            (_icon, _name) = Line(this, _value);
            _bar = Bar(BarHeight);
            AddChild(_bar);
        }

        public void Update(Consumer facility, long capacity)
        {
            var drawing = facility.Draw > 0;

            _icon.SetIcon(facility.IconDomain, facility.IconName);
            _name.Text = facility.Name.ToUpperInvariant();
            _value.Text = $"{Units.Format(facility.Draw)} MW";
            _bar.Value = ShellMath.Fill(facility.Draw, capacity);

            // The colour and stylebox both derive from the same boolean, so one comparison
            // guards both writes and skips the theme-changed churn on every unchanged snapshot.
            if (_lastDrawing != drawing)
            {
                _lastDrawing = drawing;
                _value.AddThemeColorOverride(
                    "font_color", drawing ? ShellPalette.TextPrimary : ShellPalette.TextFaint);
                _bar.AddThemeStyleboxOverride("fill", drawing ? DrawingFill : IdleFill);
                _icon.SetTint(drawing ? ShellPalette.TextDim : ShellPalette.TextFaint);
            }
        }
    }
}
