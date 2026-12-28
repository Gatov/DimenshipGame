using Dimenship.ShellModel.Computing;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Draws the computer's <see cref="BusyChart"/>, on its card and on its panel
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 9). What a bar is worth, and which one was over the
/// capacity, is the chart's to say. It asks for no width, and its height is whatever its owner gives it.
/// <para>
/// A drawing and not sixty controls, and drawn again only when <see cref="Show"/> finds the bars have moved: the card is told of every
/// snapshot, and one made by a command while the game is paused moves none.
/// </para>
/// </summary>
public sealed partial class BusyChartView : Control
{
    /// <summary>The space between two bars. Under a pixel at a card's width, so sixty bars read as one shape and still as bars.</summary>
    private const float Gap = 0.75f;

    private static readonly StyleBoxFlat Trough = ShellTheme.MeterTrough(0);

    private BusyChart? _chart;
    private int _revision;

    public BusyChartView(int height = 0)
    {
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        CustomMinimumSize = new Vector2(0, height);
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
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawStyleBox(Trough, new Rect2(Vector2.Zero, Size));
        if (_chart is not { } chart)
        {
            return;
        }

        // The newest bar stands at the right edge and time runs to it, so a chart that has not filled yet grows from there.
        var heights = chart.Heights;
        var step = Size.X / BusyChart.Bars;
        for (var i = 0; i < heights.Count; i++)
        {
            var height = Size.Y * heights[i] / 1000f;
            var x = Size.X - ((heights.Count - i) * step);
            DrawRect(new Rect2(x, Size.Y - height, step - Gap, height), chart.IsOver(i) ? ShellPalette.StateWarn : ShellPalette.Accent);
        }
    }
}
