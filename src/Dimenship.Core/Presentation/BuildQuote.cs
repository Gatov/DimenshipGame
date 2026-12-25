using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>
/// What a construction will take, read off the order plan BUILD would place, projected and
/// thrown away (U4; <c>2026-10-11-playable-inspector-and-move-control-design.md</c>; room programs
/// plan, Task 10). Reading the plan that would be placed is what keeps the quote and the
/// order from saying one build two ways.
/// <para>
/// It lists what the order plan takes (<see cref="OrderPlan.Takes"/>), one line an ingredient, or a unit already made. What is
/// lacked never stops placing, and the work waits on it. The plan's warnings are in words
/// (<see cref="Notes"/>, from <see cref="WaitText.Warnings"/>), and its refusal is all that blocks.
/// </para>
/// </summary>
public sealed record BuildQuote(
    ExecutorId Slot,
    ItemId Unit,
    ExecutorId? MadeAt,
    IReadOnlyList<Ingredient> Takes,
    long EstimatedTicks)
{
    /// <summary>Whether placing would accept it: the order plan is not refused.</summary>
    public bool Committable => Refusal is null;

    /// <summary>The order plan's warnings in the player's words.</summary>
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();

    /// <summary>Where each of <see cref="Takes"/> comes from, in the same order and in the words MAKE HERE shows (<see cref="WaitText.Takes"/>).</summary>
    public IReadOnlyList<string> TakesWords { get; init; } = Array.Empty<string>();

    /// <summary>Why the order plan cannot be placed, in the kernel's words, or null.</summary>
    public string? Refusal { get; init; }

    /// <summary>The quote of an order plan for a construction unit.</summary>
    public static BuildQuote For(OrderPlan plan, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (plan.Request.AssemblyTarget is not { } slot)
        {
            throw new ArgumentException(
                "A build quote reads a construction order, and this plan assembles nothing.", nameof(plan));
        }

        return new BuildQuote(
            slot,
            plan.Request.Goal.Item,
            plan.Job?.Room,
            plan.Takes,
            plan.EstimatedTicks)
        {
            Notes = WaitText.Warnings(plan, snapshot, catalog),
            TakesWords = plan.Takes.Select(t => WaitText.Takes(t, catalog)).ToList(),
            Refusal = plan.Refusal,
        };
    }
}
