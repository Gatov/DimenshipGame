using Dimenship.Core.Orders;
using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>Where one input of an order's recipe comes from, as the order's draft plans it.</summary>
public enum InputSource
{
    /// <summary>The hold's free stock covers it; the draft makes none.</summary>
    Held,

    /// <summary>The draft makes what the hold does not cover, and nothing that making needs is short.</summary>
    Made,

    /// <summary>
    /// The draft cannot get it all: it, or something its making needs, is a material shortage the
    /// hold cannot cover, or is made only by a locked schematic.
    /// </summary>
    Short,
}

/// <summary>
/// One input of a recipe, for one run, and where the draft gets it. <see cref="MadeFrom"/> names the
/// inputs of the schematic the draft chose to make it with, in that schematic's order, while
/// <see cref="Source"/> is <see cref="InputSource.Made"/>, and is empty otherwise.
/// </summary>
public sealed record InputSupply(ItemAmount Input, InputSource Source, IReadOnlyList<ItemId> MadeFrom);

/// <summary>
/// Where each input of an order's recipe comes from, read off the draft the order would commit
/// (<c>docs/superpowers/specs/2026-12-16-kilogram-economy-design.md</c>, Decision 5), projected and
/// thrown away as <see cref="BuildQuote"/> is. The Loadouts mock's cost readouts ask it for a
/// recipe-bound bot, beside the HANGAR FULL test that already reads the same draft.
/// <para>
/// The alternative it replaced compared each input with the raw hold. Since the planner chooses a
/// recipe by what can pay for it, an input the hold lacks is often made, from rock or from the
/// extractor's hydrogen, and the order finishes: the raw comparison read SHORT in warning colours
/// on three demo screens whose ASSEMBLE then worked. A second copy of the recipe choice in the view
/// would be one more place for the two to disagree, so this reads the draft and decides nothing.
/// </para>
/// <para>
/// An input is <see cref="InputSource.Short"/> when a <see cref="DraftIssueKind.MaterialShortage"/> or
/// a <see cref="DraftIssueKind.LockedSchematic"/> names it, when the draft makes none of it, or names
/// any item in the rows beneath the row that makes it. Issues carry an item and no row, so two inputs
/// whose making both needs a material the hold is short of both read short: the reading errs toward
/// the warning, never toward a quiet line over an order that will wait.
/// </para>
/// <para>
/// <see cref="DraftIssueKind.NoExecutorOrLine"/> is deliberately not read. The passive extractor is
/// never scheduled, so hydrogen beneath a synthesis row always carries that issue while the extractor
/// makes it by itself; counting it would put SHORT over exactly the rescue order Decision 5 exists
/// for. The cost is that an input whose maker has no built facility at all reads as made; ASSEMBLE's
/// two bots are made by a factory every vessel starts with, so the mock never shows that case.
/// </para>
/// <para>
/// <b>An order plan is read the same way</b> (room programs plan, Task 10; the draft reading goes in
/// Task 12), by <see cref="Of(OrderPlan, SchematicDefinition, SchematicCatalog)"/>: an input no job makes
/// is held, or short when a shortage names it; one a job makes is made, unless a shortage names it or
/// anything the jobs beneath it consume. A passively made input is neither job nor shortage in an order
/// plan, so it reads held; an input made from it reads made from it, as above.
/// </para>
/// </summary>
public static class RecipeSupply
{
    public static IReadOnlyList<InputSupply> Of(PlanDraft draft, SchematicDefinition recipe, SchematicCatalog schematics)
    {
        var missing = draft.Issues
            .Where(issue => issue.Kind is DraftIssueKind.MaterialShortage or DraftIssueKind.LockedSchematic)
            .Select(issue => issue.Item)
            .ToHashSet();

        // The goal's own run: the root row that runs this recipe. Its inputs' rows hang beneath it.
        var root = draft.Steps.FirstOrDefault(step => step.Key.Parent is null
            && step.Key.Role == DraftRole.Output
            && step.Work is DraftProduce produce && produce.Schematic == recipe.Id);

        var supply = new List<InputSupply>(recipe.Inputs.Count);
        foreach (var input in recipe.Inputs)
        {
            var maker = root is null
                ? null
                : draft.Steps.FirstOrDefault(step => step.Key.Parent == root.Id
                    && step.Key.Role == DraftRole.Output
                    && step.Key.Item == input.Item
                    && step.Work is DraftProduce);

            if (maker is null)
            {
                supply.Add(new InputSupply(
                    input, missing.Contains(input.Item) ? InputSource.Short : InputSource.Held, Array.Empty<ItemId>()));
                continue;
            }

            if (Beneath(draft, maker).Any(missing.Contains) || missing.Contains(input.Item))
            {
                supply.Add(new InputSupply(input, InputSource.Short, Array.Empty<ItemId>()));
                continue;
            }

            var made = (DraftProduce)maker.Work;
            var from = schematics.TryGet(made.Schematic, out var chosen)
                ? chosen.Inputs.Select(i => i.Item).ToList()
                : new List<ItemId>();
            supply.Add(new InputSupply(input, InputSource.Made, from));
        }

        return supply;
    }

    /// <summary>Where each input of <paramref name="recipe"/> comes from in an order plan.</summary>
    public static IReadOnlyList<InputSupply> Of(OrderPlan plan, SchematicDefinition recipe, SchematicCatalog schematics)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var missing = plan.Shortages.Select(s => s.Item).ToHashSet();

        SchematicDefinition? MakerOf(ItemId item)
        {
            foreach (var job in plan.Jobs)
            {
                if (job.Schematic != recipe.Id
                    && schematics.TryGet(job.Schematic, out var schematic) && schematic.Output.Item == item)
                {
                    return schematic;
                }
            }

            return null;
        }

        bool ShortBeneath(SchematicDefinition maker)
        {
            var seen = new HashSet<ItemId>();
            var frontier = new Stack<SchematicDefinition>();
            frontier.Push(maker);
            while (frontier.Count > 0)
            {
                foreach (var input in frontier.Pop().Inputs)
                {
                    if (missing.Contains(input.Item))
                    {
                        return true;
                    }

                    if (seen.Add(input.Item) && MakerOf(input.Item) is { } below)
                    {
                        frontier.Push(below);
                    }
                }
            }

            return false;
        }

        var supply = new List<InputSupply>(recipe.Inputs.Count);
        foreach (var input in recipe.Inputs)
        {
            if (MakerOf(input.Item) is not { } maker)
            {
                supply.Add(new InputSupply(
                    input, missing.Contains(input.Item) ? InputSource.Short : InputSource.Held, Array.Empty<ItemId>()));
            }
            else if (missing.Contains(input.Item) || ShortBeneath(maker))
            {
                supply.Add(new InputSupply(input, InputSource.Short, Array.Empty<ItemId>()));
            }
            else
            {
                supply.Add(new InputSupply(input, InputSource.Made, maker.Inputs.Select(i => i.Item).ToList()));
            }
        }

        return supply;
    }

    /// <summary>The items of every row beneath <paramref name="maker"/>, at any depth.</summary>
    private static IEnumerable<ItemId> Beneath(PlanDraft draft, DraftStep maker)
    {
        var below = new HashSet<DraftStepId> { maker.Id };
        var items = new List<ItemId>();
        var grew = true;
        while (grew)
        {
            grew = false;
            foreach (var step in draft.Steps)
            {
                if (step.Key.Parent is { } parent && below.Contains(parent) && below.Add(step.Id))
                {
                    items.Add(step.Key.Item);
                    grew = true;
                }
            }
        }

        return items;
    }
}
