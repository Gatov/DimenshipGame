using System.Globalization;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Launch;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The launch holoscreen's trip as a bar (launch holoscreen spec, Decision 3; mockup
/// <c>C-flight-plan.png</c>): preparation, the leg out, the work and the leg back, each as long as
/// its share of the trip, with the work cut into its rounds of sorties, and the phases named under
/// it in the Missions feed's words. It draws the composer's <see cref="TripEstimate"/>, which is the
/// kernel's own numbers, so the bar and the trip the craft flies cannot disagree.
/// <para>
/// The legs and the preparation are drawn in the glass's guide colour and the work in the projection
/// colour: the work is what the trip is for, and the rest is getting there. The short phases share
/// one caption at the left, the work's stands under its own span and the leg back's at the right
/// end, because a caption per phase would overlap under a ten-tick preparation.
/// </para>
/// </summary>
public sealed partial class TripBar : Control
{
    private const float BarHeight = 10f;

    /// <summary>The gap between two segments, in pixels: enough to tell four rounds apart.</summary>
    private const float SegmentGap = 2f;

    private readonly Label _lead;
    private readonly Label _work;
    private readonly Label _back;

    private TripEstimate _estimate;

    public TripBar()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;

        _lead = Caption();
        _work = Caption();
        _back = Caption();
        AddChild(_lead);
        AddChild(_work);
        AddChild(_back);

        Resized += Layout;
    }

    /// <summary>Measured in the tree, where the caption has the shell's theme and so its real height.</summary>
    public override void _Ready() =>
        CustomMinimumSize = new Vector2(0, BarHeight + ShellPalette.SpaceXs + _lead.GetCombinedMinimumSize().Y);

    /// <summary>Trip time as <c>m:ss</c>: a trip is minutes long, and the player reads it as a duration, not a clock.</summary>
    public static string Clock(long ticks) => string.Create(
        CultureInfo.InvariantCulture,
        $"{ticks / Units.TicksPerMinute}:{ticks % Units.TicksPerMinute:00}");

    public void Show(TripEstimate estimate)
    {
        if (estimate == _estimate)
        {
            return;
        }

        _estimate = estimate;
        _lead.Text = $"PREP {Clock(estimate.Prep)} · OUT {Clock(estimate.Out)}";
        _work.Text = $"WORK {Clock(estimate.Work)}";
        _back.Text = $"BACK {Clock(estimate.Back)}";
        Layout();
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (_estimate.Total <= 0)
        {
            return;
        }

        var x = 0f;
        Segment(ref x, _estimate.Prep, ShellPalette.ProjectionGuide);
        Segment(ref x, _estimate.Out, ShellPalette.ProjectionGuide);

        var rounds = System.Math.Max(1, _estimate.Rounds);
        for (var round = 0; round < rounds; round++)
        {
            Segment(ref x, _estimate.Work / rounds, ShellPalette.Projection);
        }

        Segment(ref x, _estimate.Back, ShellPalette.ProjectionGuide);
    }

    private void Segment(ref float x, long ticks, Color colour)
    {
        var width = Size.X * ticks / _estimate.Total;
        if (width > SegmentGap)
        {
            DrawRect(new Rect2(x, 0, width - SegmentGap, BarHeight), colour);
        }

        x += width;
    }

    private void Layout()
    {
        var y = BarHeight + ShellPalette.SpaceXs;
        _lead.Position = new Vector2(0, y);
        _lead.Size = _lead.GetCombinedMinimumSize();

        _back.Size = _back.GetCombinedMinimumSize();
        _back.Position = new Vector2(Size.X - _back.Size.X, y);

        _work.Size = _work.GetCombinedMinimumSize();
        if (_estimate.Total > 0)
        {
            var start = Size.X * (_estimate.Prep + _estimate.Out) / _estimate.Total;
            var span = Size.X * _estimate.Work / _estimate.Total;
            // Kept clear of the captions at either end, the left one winning when the bar is too
            // short for both: a clamp would throw there, its least being past its most.
            var x = Mathf.Max(
                _lead.Size.X + ShellPalette.SpaceMd,
                Mathf.Min(start + ((span - _work.Size.X) / 2), _back.Position.X - _work.Size.X - ShellPalette.SpaceMd));
            _work.Position = new Vector2(x, y);
        }
    }

    private static Label Caption()
    {
        var label = ShellTheme.Text("", ShellTheme.Value);
        label.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        label.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        label.MouseFilter = MouseFilterEnum.Ignore;
        return label;
    }
}
