using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Computing;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Draws sixty bars of ten seconds: the computer's <see cref="BusyChart"/>, on its card and on its panel
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 9), and a facility's own work on its card
/// (<c>docs/superpowers/specs/2027-01-02-busyness-chart-on-buildings-design.md</c>, Decision 6). One control for both, so the two cannot
/// come to look like different things. What a bar is worth, and which one was over the capacity, is its owner's to say. Its height is
/// whatever its owner gives it, and it asks for no width unless it is given one to keep.
/// <para>
/// A facility's bar may be two things: its work, which stands on the floor so that every bar's work is measured from one line, and on
/// that what it spent changing over, a dark body under a bright cap
/// (<c>docs/superpowers/specs/2027-01-02-changeovers-on-the-busyness-chart-design.md</c>, Decisions 2 and 3). The computer changes over to
/// nothing, and its bars are work alone.
/// </para>
/// <para>
/// A drawing and not sixty controls, and drawn again only when a <c>Show</c> finds the bars have moved: a card is told of every
/// snapshot, and one made by a command while the game is paused moves none.
/// </para>
/// </summary>
public sealed partial class BusyChartView : Control
{
    /// <summary>The space between two of the computer's bars. Under a pixel at a card's width, so sixty bars read as one shape and still as bars.</summary>
    public const float WideGap = 0.75f;

    /// <summary>
    /// How tall a changeover's cap is, in the chart's own units. Two, because at the demo's zoom one is under a pixel, and a line that
    /// thin is drawn on some cards and missed on others. A changeover shorter than its cap, one tick of a bar's ten, is all cap, so the
    /// least of them is still seen.
    /// </summary>
    private const float CapHeight = 2f;

    private static readonly StyleBoxFlat Trough = ShellTheme.MeterTrough(0);

    private readonly float _gap;
    private BusyChart? _chart;
    private int _revision;
    private IReadOnlyList<WorkBar> _bars = System.Array.Empty<WorkBar>();
    private int _full = BusyChart.Bars;

    /// <summary>
    /// <paramref name="width"/> above 0 is a width the chart keeps, at the end of its row: a chart that took what its row's words
    /// left would be rescaled whenever they changed, and read as a changed history. <paramref name="gap"/> is the space between
    /// two bars, which a chart with narrower bars sets smaller or the gap takes half of each.
    /// </summary>
    public BusyChartView(int height = 0, int width = 0, float gap = WideGap)
    {
        _gap = gap;
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsHorizontal = width > 0 ? SizeFlags.ShrinkEnd : SizeFlags.ExpandFill;
        CustomMinimumSize = new Vector2(width, height);
    }

    /// <summary>
    /// Takes the chart as it is now. It is handed over each time and not kept from the first, because another world in play has
    /// another chart, and one kept here would go on showing the last world's.
    /// </summary>
    public void Show(BusyChart chart)
    {
        if (ReferenceEquals(chart, _chart) && chart.Revision == _revision)
        {
            return;
        }

        _chart = chart;
        _revision = chart.Revision;
        _bars = chart.Heights.Select(height => new WorkBar(height, 0)).ToArray();
        _full = BusyChart.Bars;
        QueueRedraw();
    }

    /// <summary>
    /// Takes a facility's bars as they are now, oldest first, of a chart that is <paramref name="full"/> bars wide once it has
    /// filled. No bar of these is ever over.
    /// </summary>
    public void Show(IReadOnlyList<WorkBar> bars, int full)
    {
        if (_chart is null && full == _full && bars.SequenceEqual(_bars))
        {
            return;
        }

        _chart = null;
        _bars = bars;
        _full = full;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawStyleBox(Trough, new Rect2(Vector2.Zero, Size));

        // The newest bar stands at the right edge and time runs to it, so a chart that has not filled yet grows from there.
        var step = Size.X / _full;
        for (var i = 0; i < _bars.Count; i++)
        {
            var x = Size.X - ((_bars.Count - i) * step);
            var width = step - _gap;
            var work = Size.Y * _bars[i].Worked / 1000f;
            var over = _chart is { } chart && chart.IsOver(i);
            DrawRect(new Rect2(x, Size.Y - work, width, work), over ? ShellPalette.StateWarn : ShellPalette.Accent);

            if (_bars[i].ChangingOver > 0)
            {
                var changing = Size.Y * _bars[i].ChangingOver / 1000f;
                var top = Size.Y - work - changing;
                var cap = Mathf.Min(CapHeight, changing);
                DrawRect(new Rect2(x, top + cap, width, changing - cap), ShellPalette.ChartChangeover);
                DrawRect(new Rect2(x, top, width, cap), ShellPalette.ChartChangeoverCap);
            }
        }
    }
}
