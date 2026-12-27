using System.Globalization;

namespace Dimenship.Core.Simulation;

/// <summary>A quantity of one item. The unit of every schematic input and output.</summary>
public readonly record struct ItemAmount(ItemId Item, long Quantity)
{
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"{Quantity} {Item.Value}");
}

/// <summary>
/// An amount of energy, in the same milliwatt units as the vessel's capacity and draw. A tick is a second and a player reads
/// draw in MW, so one unit reads as a kilojoule.
/// </summary>
public readonly record struct EnergyAmount(long Value)
{
    public override string ToString() => Value.ToString(CultureInfo.InvariantCulture);
}
