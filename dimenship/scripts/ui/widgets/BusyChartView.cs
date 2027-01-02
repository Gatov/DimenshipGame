using System.Collections.Generic;
using System.Linq;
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
/// A drawing and not sixty controls, and drawn again only when a <c>Show</c> finds the bars have moved: a card is told of every
/// snapshot, and one made by a command while the game is paused moves none.
/// </para>
/// </summary>
public sealed partial class BusyChartView : Control
{
    /// <summary>The space between two of the computer's bars. Under a pixel at a card's width, so sixty bars read as one shape and still as bars.</summary>
    public const float WideGap = 0.75f;

    private static readonly StyleBoxFlat Trough = ShellTheme.MeterTrough(0);

    private readonly float _gap;
    private BusyChart? _chart;
    private int _revision;
    private IReadOnlyList<int> _bars = System.Array.Empty<int>();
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
        _bars = chart.Heights;
        _full = BusyChart.Bars;
        QueueRedraw();
    }

    /// <summary>
    /// Takes bars as they are now, each in permille of the chart's height and oldest first, of a chart that is
    /// <paramref name="full"/> bars wide once it has filled. No bar of these is ever over.
    /// </summary>
    public void Show(IReadOnlyList<int> bars, int full)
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
            var height = Size.Y * _bars[i] / 1000f;
            var x = Size.X - ((_bars.Count - i) * step);
            var over = _chart is { } chart && chart.IsOver(i);
            DrawRect(new Rect2(x, Size.Y - height, step - _gap, height), over ? ShellPalette.StateWarn : ShellPalette.Accent);
        }
    }
}
