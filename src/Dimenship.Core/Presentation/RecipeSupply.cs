using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>Where one input of an order's recipe comes from, as the order's plan has it.</summary>
public enum InputSource
{
    /// <summary>Storage's unbooked stock covers it.</summary>
    Held,

    /// <summary>Storage lacks some, and somebody makes it.</summary>
    Made,

    /// <summary>Storage lacks some, and nobody makes it.</summary>
    Short,
}

/// <summary>One input of a recipe, for one run, and where the order gets it.</summary>
public sealed record InputSupply(ItemAmount Input, InputSource Source);

/// <summary>
/// Where each input of an order's recipe comes from, read off the order plan (tasks book their material spec,
/// Decision 8), projected and thrown away as <see cref="BuildQuote"/> is. The Robotics screen's
/// strip and the Loadouts mock's cost readouts ask it.
/// <para>
/// The alternative it replaced compared each input with the raw hold, and read SHORT in warning colours over an order
/// whose metal a reactor then made. A second copy of that reading in the view would be one more place for the two to
/// disagree, so this reads the plan and decides nothing.
/// </para>
/// </summary>
public static class RecipeSupply
{
    /// <summary>Where each input of <paramref name="recipe"/> comes from in an order plan.</summary>
    public static IReadOnlyList<InputSupply> Of(OrderPlan plan, SchematicDefinition recipe)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(recipe);
        return recipe.Inputs
            .Select(input => new InputSupply(input, plan.Takes.FirstOrDefault(t => t.Item == input.Item) switch
            {
                { Lacked: > 0, BeingMade: false } => InputSource.Short,
                { Lacked: > 0 } => InputSource.Made,
                _ => InputSource.Held,
            }))
            .ToList();
    }
}
