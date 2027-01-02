using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel;

/// <summary>
/// The reading row of a facility's card on the base graph: its words, and the bars of its chart where it has one
/// (<c>docs/superpowers/specs/2027-01-02-busyness-chart-on-buildings-design.md</c>, Decisions 1 and 4; what a bar holds is
/// <c>2027-01-02-changeovers-on-the-busyness-chart-design.md</c>'s).
/// <para>
/// <b>Which facility has a chart is decided here and not by the card.</b> A reactor, a factory and the dust collector
/// have one once built. A Launch Pad has none: it makes nothing, so its window reads idle for ever, and its usage is
/// its trips. An unbuilt slot has none either, since nothing is recorded before a facility is built.
/// </para>
/// <para>
/// <b>Beside a chart the row says only what is ordered.</b> The chart is a fixed width, or one that grew and shrank
/// with the words would read as a changed history, and beside it there is room for <c>4 ORDERED</c> and not for the
/// buffer's percent too. The percent is the one to go: the card's gauge draws the same reading and the inspector has
/// the number, while nothing else on the graph says a room has orders waiting. What a source makes goes as well,
/// since its recipe row says it.
/// </para>
/// <para>
/// <b>A buffer the snapshot does not carry is said, and never drawn over</b>: it is a fault, and a chart in its place
/// would show a facility at work with nowhere to put anything.
/// </para>
/// </summary>
/// <param name="Words">What the row reads, which may be nothing.</param>
/// <param name="Bars">What each ten seconds went on, oldest first, and null for no chart.</param>
public sealed record WorkRow(string Words, IReadOnlyList<WorkBar>? Bars)
{
    /// <summary>
    /// How many bars a chart has once its facility is ten minutes old: the kernel's window over its bucket. A view
    /// sets a bar's width by it, so a young chart's bars are the width they will keep.
    /// </summary>
    public static readonly int FullChart = (int)(UtilizationWindow.DefaultWindowTicks / UtilizationWindow.DefaultBucketTicks);

    /// <summary>Whether a facility's card draws a chart of its work.</summary>
    public static bool HasChart(ExecutorState executor) =>
        executor.Built && executor.Type is FacilityType.Extractor or FacilityType.MatterReactor or FacilityType.Factory;

    /// <summary>
    /// The row of <paramref name="executor"/>. <paramref name="makes"/> is what a facility that is no room says it makes
    /// (<c>MAKES VOID DUST</c>), or nothing, and is said only on a row with no chart.
    /// </summary>
    public static WorkRow Of(WorldSnapshot snapshot, ExecutorState executor, string makes)
    {
        var ordered = RoomReport.OrderedFor(snapshot, executor) is > 0 and var count ? $"{count} ORDERED" : string.Empty;
        var buffer = snapshot.Storage(executor.LocalStorage);
        if (buffer is not null && HasChart(executor))
        {
            return new WorkRow(ordered, executor.History.Bars);
        }

        var said = executor.Room is null ? makes : ordered;
        var lead = said.Length > 0 ? $"{said} · " : string.Empty;
        return new WorkRow(
            buffer is null ? $"{lead}BUFFER ABSENT" : $"{lead}BUF {Units.FormatPermille(buffer.FillPermille)}",
            null);
    }
}
