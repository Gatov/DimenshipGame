using Dimenship.Core.Orders;

namespace Dimenship.ShellModel;

/// <summary>
/// The two seconds after an order is placed in which its button reads <c>QUEUING</c> and takes no press
/// (<c>docs/superpowers/specs/2026-12-22-facility-queues-design.md</c>, Decisions 2 and 8; the owner's ask). It
/// shows that the press did something, and a double-click places one order. MAKE HERE and ASSEMBLE each hold one.
/// <para>
/// The order is placed at the press, not when the hold ends: a button that waited would lose the order to a
/// change of view. The time is real, summed from frames by the view, so it passes while the game is
/// paused, where most orders are placed.
/// </para>
/// </summary>
public sealed class QueuingHold
{
    public const long HoldMs = 2_000;

    private long _leftMs;

    /// <summary>The order placed, while the hold lasts: the view outlines its card, so the player sees where the work went.</summary>
    public OrderId? Order { get; private set; }

    public bool Active => _leftMs > 0;

    public void Start(OrderId order)
    {
        Order = order;
        _leftMs = HoldMs;
    }

    /// <summary>Spends a frame's time. True on the one call that ends the hold, which is when the view redraws.</summary>
    public bool Advance(long ms)
    {
        if (!Active)
        {
            return false;
        }

        _leftMs -= ms;
        if (Active)
        {
            return false;
        }

        Order = null;
        return true;
    }

    /// <summary>Ends it now, because the button is for something else. True when it was active.</summary>
    public bool End()
    {
        var was = Active;
        _leftMs = 0;
        Order = null;
        return was;
    }
}
