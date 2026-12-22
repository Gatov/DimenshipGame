using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>Where one input of an order's recipe comes from, as the order's plan plans it.</summary>
public enum InputSource
{
    /// <summary>Storage's free stock covers it; the plan makes none.</summary>
    Held,

    /// <summary>A job makes it, or a reactor will because the order needs it, and nothing that making needs is short.</summary>
    Made,

    /// <summary>
    /// The plan cannot get it all: it, or something its making needs, is a shortage storage cannot
    /// cover (mined material).
    /// </summary>
    Short,
}

/// <summary>
/// One input of a recipe, for one run, and where the plan gets it. <see cref="MadeFrom"/> names the
/// inputs of the recipe it is made with, in that recipe's order: the plan's job's, or for what a reactor
/// makes, the recipe storage can pay for now, else the one fed by what the vessel gathers by itself. While
/// <see cref="Source"/> is <see cref="InputSource.Made"/>, and is empty otherwise.
/// </summary>
public sealed record InputSupply(ItemAmount Input, InputSource Source, IReadOnlyList<ItemId> MadeFrom);

/// <summary>
/// Where each input of an order's recipe comes from, read off the order plan
/// (<c>docs/superpowers/specs/2026-12-16-kilogram-economy-design.md</c>, Decision 5; room programs
/// plan, Task 10), projected and thrown away as <see cref="BuildQuote"/> is. The Loadouts mock's cost
/// readouts ask it for a recipe-bound bot.
/// <para>
/// The alternative it replaced compared each input with the raw hold. Since planning chooses a
/// recipe by what can pay for it, an input storage lacks is often made, from rock or from the
/// extractor's void dust, and the order finishes: the raw comparison read SHORT in warning colours
/// on three demo screens whose ASSEMBLE then worked. A second copy of the recipe choice in the view
/// would be one more place for the two to disagree, so this reads the plan and decides nothing.
/// </para>
/// <para>
/// An input no job makes is held, or short when a shortage names it; one a job makes is made, unless
/// a shortage names it or anything the jobs beneath it consume. A passively made input is neither job
/// nor shortage in an order plan, so it reads held; an input made from it reads made from it. It read
/// the old plans' draft the same way until the draft went with the plans (Task 12).
/// </para>
/// <para>
/// What a reactor makes has no job in the plan either, and is read off <see cref="OrderPlan.Raws"/>: held
/// when storage has it all, short when only mining can bring what making it takes, and made otherwise.
/// </para>
/// </summary>
public static class RecipeSupply
{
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
                    if (missing.Contains(input.Item) || OfReactors(plan, input.Item, schematics) is { Source: InputSource.Short })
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
            if (OfReactors(plan, input.Item, schematics) is { } reactors)
            {
                supply.Add(new InputSupply(input, reactors.Source, reactors.MadeFrom));
            }
            else if (MakerOf(input.Item) is not { } maker)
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

    /// <summary>Where the plan gets something a reactor makes, or null when it lists no need of it.</summary>
    private static (InputSource Source, IReadOnlyList<ItemId> MadeFrom)? OfReactors(
        OrderPlan plan, ItemId item, SchematicCatalog schematics)
    {
        if (plan.Raws.FirstOrDefault(r => r.Item == item) is not { Source: var source }
            || source is not (RawSource.InStorage or RawSource.Reactors))
        {
            return null;
        }

        if (source == RawSource.InStorage)
        {
            return (InputSource.Held, Array.Empty<ItemId>());
        }

        foreach (var recipe in ReactorRecipes(item, schematics))
        {
            foreach (var needed in recipe.Inputs)
            {
                switch (plan.Raws.FirstOrDefault(r => r.Item == needed.Item)?.Source)
                {
                    case RawSource.InStorage:
                        return (InputSource.Made, recipe.Inputs.Select(i => i.Item).ToList());
                    case RawSource.MineOnly:
                        return (InputSource.Short, Array.Empty<ItemId>());
                }
            }
        }

        return (InputSource.Made, GatheredInputs(item, schematics));
    }

    /// <summary>
    /// What a reactor can make the item from with nothing mined: the inputs of its first recipe fed only by
    /// what the vessel gathers by itself, or none when it has no such recipe.
    /// </summary>
    internal static IReadOnlyList<ItemId> GatheredInputs(ItemId item, SchematicCatalog schematics) =>
        ReactorRecipes(item, schematics)
            .Where(r => r.Inputs.All(i => schematics.ForOutput(i.Item).Any(s => s.RequiredFacilityType == FacilityType.Extractor)))
            .Select(r => (IReadOnlyList<ItemId>)r.Inputs.Select(i => i.Item).ToList())
            .FirstOrDefault() ?? Array.Empty<ItemId>();

    private static IEnumerable<SchematicDefinition> ReactorRecipes(ItemId item, SchematicCatalog schematics) =>
        schematics.ForOutput(item).Where(s => s.RequiredFacilityType == FacilityType.MatterReactor && !s.ByRequestOnly);
}
