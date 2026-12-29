using Dimenship.Core.Orders;

namespace Dimenship.Core.Presentation;

/// <summary>Where one thing an order takes comes from, as the order's plan has it.</summary>
public enum InputSource
{
    /// <summary>Storage's unbooked stock covers it.</summary>
    Held,

    /// <summary>Storage lacks some, and somebody makes it.</summary>
    Made,

    /// <summary>Storage lacks some, and nobody makes it.</summary>
    Short,
}

/// <summary>
/// Where a thing an order takes comes from, read off its line of the order plan (tasks book their material spec,
/// Decision 8). The Robotics screen's strip asks it of each.
/// <para>
/// The alternative it replaced compared each input with the raw hold, and read SHORT in warning colours over an order
/// whose metal a reactor then made. A second copy of that reading in the view would be one more place for the two to
/// disagree, so this reads the plan and decides nothing.
/// </para>
/// </summary>
public static class RecipeSupply
{
    public static InputSource Of(Ingredient taken)
    {
        ArgumentNullException.ThrowIfNull(taken);
        return taken switch
        {
            { Lacked: > 0, BeingMade: false } => InputSource.Short,
            { Lacked: > 0 } => InputSource.Made,
            _ => InputSource.Held,
        };
    }
}
