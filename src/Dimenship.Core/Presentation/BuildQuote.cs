using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>
/// What a construction will take, read off the draft the composer would commit, projected and
/// thrown away (U4; <c>2026-10-11-playable-inspector-and-move-control-design.md</c>). The inspector
/// builds from it without a trip to Operations, and reading the composer's own draft is what keeps
/// the two from quoting one build two ways.
/// <para>
/// Cost is what leaves the hold, not the unit schematic's inputs. A unit whose inputs must first be
/// made costs their raw materials, and those are what the player is short of. A shortage is listed
/// apart from what blocks: <see cref="DraftIssueKind.MaterialShortage"/> never stops approval, and
/// the work waits on its input, so the inspector says "will wait for", not "cannot".
/// </para>
/// <para>
/// <see cref="Warnings"/> are every other issue that does not block approval but means the build
/// may not finish, such as no line from the factory to the slot. Hiding them would put a clean BUILD
/// over a plan that can never deliver.
/// </para>
/// <para>
/// <b>An order plan is quoted too</b> (room programs plan, Task 10; the draft reading goes in Task 12):
/// the room of the job making the unit, the stock it uses from storage, its shortages, its warnings in
/// words (<see cref="Notes"/>, from <see cref="WaitText.Warnings"/>) and its refusal, which is all that
/// blocks an order. An order plan has no draft issues, so its <see cref="Warnings"/> and
/// <see cref="Blocking"/> are empty.
/// </para>
/// </summary>
public sealed record BuildQuote(
    ExecutorId Slot,
    ItemId Unit,
    ExecutorId? MadeAt,
    IReadOnlyList<ItemAmount> FromHold,
    IReadOnlyList<ItemAmount> Short,
    IReadOnlyList<DraftIssue> Warnings,
    IReadOnlyList<DraftIssue> Blocking,
    long EstimatedTicks)
{
    /// <summary>Whether approval would accept it: nothing structural is wrong with the draft, and the order plan is not refused.</summary>
    public bool Committable => Blocking.Count == 0 && Refusal is null;

    /// <summary>An order plan's warnings in the player's words; empty for a draft.</summary>
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();

    /// <summary>Why the order plan cannot be placed, in the kernel's words, or null.</summary>
    public string? Refusal { get; init; }

    /// <summary>
    /// The quote of an order plan for a construction unit: what <see cref="For(PlanDraft, SchematicCatalog, StorageId)"/>
    /// reads off a draft, read off the plan the room programs place. Cost is the stock it uses from storage
    /// (<see cref="OrderPlan.Uses"/>), which is raw material and any unit already made, never an
    /// intermediate the plan makes for itself.
    /// </summary>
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
            Array.Empty<DraftIssue>(),
            Array.Empty<DraftIssue>(),
            plan.EstimatedTicks)
        {
            Notes = WaitText.Warnings(plan, snapshot, catalog),
            Refusal = plan.Refusal,
        };
    }

    public static BuildQuote For(PlanDraft draft, SchematicCatalog schematics, StorageId hold)
    {
        if (draft.AssemblyTarget is not { } slot)
        {
            throw new ArgumentException(
                "A build quote reads a construction draft, and this draft assembles nothing.", nameof(draft));
        }

        var unit = draft.Goal.Item;
        ExecutorId? madeAt = null;
        var outOfHold = new List<ItemAmount>();
        var intoHold = new List<ItemAmount>();
        foreach (var step in draft.Steps)
        {
            switch (step.Work)
            {
                case DraftProduce produce when madeAt is null
                    && schematics.TryGet(produce.Schematic, out var schematic) && schematic.Output.Item == unit:
                    madeAt = step.Executor;
                    break;
                case DraftMove move when move.From == hold:
                    Merge(outOfHold, move.Item, move.Quantity);
                    break;
                case DraftMove move when move.To == hold:
                    Merge(intoHold, move.Item, move.Quantity);
                    break;
            }
        }

        // An ordinary item made in the plan travels producer, hold, consumer, so its leg out of the
        // hold is the plan moving its own output. Netting each item's moves out against the plan's
        // moves in leaves what the hold actually gives up: raw material, and a unit taken from
        // stock rather than made. Counting every leg out charged an in-plan intermediate on top of
        // the raw material it is made from, and the unit for itself.
        var fromHold = new List<ItemAmount>();
        foreach (var taken in outOfHold)
        {
            var net = taken.Quantity - intoHold.Where(i => i.Item == taken.Item).Sum(i => i.Quantity);
            if (net > 0)
            {
                fromHold.Add(taken with { Quantity = net });
            }
        }

        var shortages = new List<ItemAmount>();
        var warnings = new List<DraftIssue>();
        var blocking = new List<DraftIssue>();
        foreach (var issue in draft.Issues)
        {
            // Which kinds block is decided in one place, beside the enum, rather than copied here
            // where it would drift.
            if (issue.Kind.IsStructural())
            {
                blocking.Add(issue);
            }
            else if (issue.Kind == DraftIssueKind.MaterialShortage)
            {
                Merge(shortages, issue.Item, issue.Quantity);
            }
            else
            {
                warnings.Add(issue);
            }
        }

        return new BuildQuote(slot, unit, madeAt, fromHold, shortages, warnings, blocking, draft.EstimatedTicks);
    }

    private static void Merge(List<ItemAmount> amounts, ItemId item, long quantity)
    {
        var index = amounts.FindIndex(a => a.Item == item);
        if (index < 0)
        {
            amounts.Add(new ItemAmount(item, quantity));
        }
        else
        {
            amounts[index] = amounts[index] with { Quantity = amounts[index].Quantity + quantity };
        }
    }
}
