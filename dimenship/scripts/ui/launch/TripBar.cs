using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The launch holoscreen's trip as a bar (launch holoscreen spec, Decision 3; mockup
/// <c>C-flight-plan.png</c>): preparation, the leg out, the work and the leg back, each as long as
/// its share of the trip, the work in one span (a crew's bots keep no common rounds; each flies its program), and the
/// phases named under
/// it in the Missions feed's words. It draws the composer's <see cref="TripEstimate"/>, which is the
/// kernel's own numbers: a timed site's exactly, and at a rock field the middle of the sample trips, whose work is
/// captioned <c>TYPICALLY</c> because the field flown has not been seen. Preparation and the two legs are exact at both.
/// <para>
/// The legs and the preparation are drawn in the glass's guide colour and the work in the projection
/// colour: the work is what the trip is for, and the rest is getting there. The short phases share
/// one caption at the left, the work's stands under its own span and the leg back's at the trip's
/// end, because a caption per phase would overlap under a ten-tick preparation.
/// </para>
/// <para>
/// <b>A crew is drawn against the one-bot ghost</b> (Decision 3): when the bots aboard save time,
/// the bar is scaled to the one-bot trip, the crew's trip ends short of it, and the rest of the
/// one-bot trip runs on as a dashed outline captioned with its length (<c>1 BOT 4:21</c>), so the
/// saving is a length the player sees and not only a number in the readout. At a rock field the ghost's length is the
/// middle of the sample trips and is captioned <c>ABOUT</c>, or it would read as exact beside the range.
/// </para>
/// </summary>
public sealed partial class TripBar : Control
{
    private const float BarHeight = 10f;

    /// <summary>The gap between two segments, in pixels: enough to tell the phases apart.</summary>
    private const float SegmentGap = 2f;

    private readonly Label _lead;
    private readonly Label _work;
    private readonly Label _back;
    private readonly Label _ghost;

    private TripEstimate _estimate;
    private (long Ticks, string Caption)? _beside;

    public TripBar()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;

        _lead = Caption();
        _work = Caption();
        _back = Caption();
        _ghost = Caption();
        AddChild(_lead);
        AddChild(_work);
        AddChild(_back);
        AddChild(_ghost);

        Resized += Layout;
    }

    /// <summary>Measured in the tree, where the caption has the shell's theme and so its real height.</summary>
    public override void _Ready() =>
        CustomMinimumSize = new Vector2(0, BarHeight + ShellPalette.SpaceXs + _lead.GetCombinedMinimumSize().Y);

    /// <summary>Shows <paramref name="estimate"/>, whose work and ghost say so when they are a sample field's middle and not the trip's own.</summary>
    /// <param name="beside">
    /// Another trip to measure this one against, and its caption, in place of the one-bot ghost: a simulation's trip as
    /// flown (<c>AS FLOWN 3:37</c>). It runs on as the dashed outline only where it is the longer; a shorter one has no
    /// length left to draw, and the readout beside the bar gives its number either way.
    /// </param>
    public void Show(TripEstimate estimate, (long Ticks, string Caption)? beside = null)
    {
        if (estimate == _estimate && beside == _beside)
        {
            return;
        }

        _estimate = estimate;
        _beside = beside;
        _lead.Text = $"PREP {TripClock.Text(estimate.Prep)} · OUT {TripClock.Text(estimate.Out)}";
        _work.Text = estimate.Sampled ? $"WORK TYPICALLY {TripClock.Text(estimate.Work)}" : $"WORK {TripClock.Text(estimate.Work)}";
        _back.Text = $"BACK {TripClock.Text(estimate.Back)}";
        _ghost.Text = estimate.Sampled ? $"1 BOT ABOUT {TripClock.Text(estimate.OneBotTotal)}" : $"1 BOT {TripClock.Text(estimate.OneBotTotal)}";
        _ghost.Visible = estimate.Saving > 0;
        if (beside is { } other)
        {
            _ghost.Text = other.Caption;
            _ghost.Visible = other.Ticks > estimate.Total;
        }

        Layout();
        QueueRedraw();
    }

    /// <summary>The ticks the bar's width stands for: the one-bot trip when the crew beats it, else the trip.</summary>
    private long Span => System.Math.Max(_estimate.Total, _beside?.Ticks ?? _estimate.OneBotTotal);

    /// <summary>Where the crew's trip ends on the bar, in pixels.</summary>
    private float TripEnd => Size.X * _estimate.Total / Span;

    public override void _Draw()
    {
        if (_estimate.Total <= 0)
        {
            return;
        }

        var x = 0f;
        Segment(ref x, _estimate.Prep, ShellPalette.ProjectionGuide);
        Segment(ref x, _estimate.Out, ShellPalette.ProjectionGuide);

        Segment(ref x, _estimate.Work, ShellPalette.Projection);

        Segment(ref x, _estimate.Back, ShellPalette.ProjectionGuide);

        if (_ghost.Visible)
        {
            var (from, to) = (TripEnd + 0.5f, Size.X - 0.5f);
            ShellTheme.DrawDashedPolyline(
                this,
                new[]
                {
                    new Vector2(from, 0.5f), new Vector2(to, 0.5f), new Vector2(to, BarHeight - 0.5f),
                    new Vector2(from, BarHeight - 0.5f),
                },
                ShellPalette.ProjectionLine,
                1f);
        }
    }

    private void Segment(ref float x, long ticks, Color colour)
    {
        var width = Size.X * ticks / Span;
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

        _ghost.Size = _ghost.GetCombinedMinimumSize();
        _ghost.Position = new Vector2(Size.X - _ghost.Size.X, y);

        // The leg back's caption ends where the trip does, which is short of the bar's end when a
        // ghost runs on past it, and never runs into the ghost's caption.
        _back.Size = _back.GetCombinedMinimumSize();
        var backEnd = _estimate.Total > 0 ? TripEnd : Size.X;
        if (_ghost.Visible)
        {
            backEnd = Mathf.Min(backEnd, _ghost.Position.X - ShellPalette.SpaceMd);
        }

        _back.Position = new Vector2(backEnd - _back.Size.X, y);

        _work.Size = _work.GetCombinedMinimumSize();
        if (_estimate.Total > 0)
        {
            var start = Size.X * (_estimate.Prep + _estimate.Out) / Span;
            var span = Size.X * _estimate.Work / Span;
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
