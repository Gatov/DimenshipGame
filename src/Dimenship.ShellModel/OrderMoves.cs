using Dimenship.Core.Presentation;
using Dimenship.Core.Orders;

namespace Dimenship.ShellModel;

/// <summary>
/// Where UP and DOWN move an order (<c>docs/superpowers/specs/2026-12-22-facility-queues-design.md</c>,
/// Decision 3): past its neighbour in the list the player is looking at. There is one ranking for the vessel, and a
/// facility's queue shows only some of it, so a step of one place would often pass an order that is not
/// shown and look like a press that did nothing.
/// </summary>
public static class OrderMoves
{
    /// <summary>
    /// The place to give <paramref name="order"/> with <c>RankOrder</c>: its neighbour's, above it for
    /// <paramref name="by"/> -1 and below it for +1, or null when it has none there. The kernel takes an order
    /// out before it puts it in, so the neighbour's own place lands it past the neighbour either way.
    /// </summary>
    public static int? Past(IReadOnlyList<OrderRow> list, OrderId order, int by)
    {
        ArgumentNullException.ThrowIfNull(list);
        for (var i = 0; i < list.Count; i++)
        {
            if (list[i].Id == order)
            {
                return i + by >= 0 && i + by < list.Count ? list[i + by].Place : null;
            }
        }

        return null;
    }
}
