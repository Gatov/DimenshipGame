using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>
/// What a construction will take, read off the order plan the composer would place, projected and
/// thrown away (U4; <c>2026-10-11-playable-inspector-and-move-control-design.md</c>; room programs
/// plan, Task 10). The inspector builds from it without a trip to Operations, and reading the
/// composer's own plan is what keeps the two from quoting one build two ways.
/// <para>
/// Cost is what leaves storage (<see cref="OrderPlan.Uses"/>), not the unit recipe's inputs: raw
/// material and any unit already made, never an intermediate the plan makes for itself. A shortage
/// is listed apart from what blocks: it never stops placing, and the work waits on its input, so the
/// inspector says "will wait for", not "cannot". The plan's warnings are in words
/// (<see cref="Notes"/>, from <see cref="WaitText.Warnings"/>), and its refusal is all that blocks.
/// </para>
/// <para>
/// It read the old plans' draft too, with its issues split into warnings and blocking ones; the
/// draft went with the plans (room programs plan, Task 12).
/// </para>
/// </summary>
public sealed record BuildQuote(
    ExecutorId Slot,
    ItemId Unit,
    ExecutorId? MadeAt,
    IReadOnlyList<ItemAmount> FromHold,
    IReadOnlyList<ItemAmount> Short,
    long EstimatedTicks)
{
    /// <summary>Whether placing would accept it: the order plan is not refused.</summary>
    public bool Committable => Refusal is null;

    /// <summary>The order plan's warnings in the player's words.</summary>
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();

    /// <summary>
    /// What the build takes that reactors make, and what making it takes (<see cref="OrderPlan.Raws"/>): no
    /// part of <see cref="FromHold"/> beyond what storage has, because the order does not make the rest.
    /// </summary>
    public IReadOnlyList<RawNeed> Raws { get; init; } = Array.Empty<RawNeed>();

    /// <summary>Where each of <see cref="Raws"/> comes from, in the same order and in the composer's words (<see cref="WaitText.Raw"/>).</summary>
    public IReadOnlyList<string> RawWords { get; init; } = Array.Empty<string>();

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

        var unit = plan.Request.Goal.Item;
        ExecutorId? madeAt = null;
        foreach (var job in plan.Jobs)
        {
            if (catalog.Schematics.TryGet(job.Schematic, out var schematic) && schematic.Output.Item == unit)
            {
                madeAt = job.Room;
            }
        }

        return new BuildQuote(
            slot,
            unit,
            madeAt,
            plan.Uses.Select(u => new ItemAmount(u.Item, u.Quantity)).ToList(),
            plan.Shortages.Select(s => new ItemAmount(s.Item, s.Quantity)).ToList(),
            plan.EstimatedTicks)
        {
            Notes = WaitText.Warnings(plan, snapshot, catalog),
            Raws = plan.Raws,
            RawWords = plan.Raws.Select(r => WaitText.Raw(r, plan, catalog)).ToList(),
            Refusal = plan.Refusal,
        };
    }
}
