using Dimenship.Core.Simulation;

namespace Dimenship.Core.Production;

/// <summary>
/// How one item is produced. The authoritative production instructions: a task references a
/// schematic by id and never copies its contents, so a facility upgrade that changes how long a run
/// takes or what it delivers changes execution without touching the schematic or any task in flight.
/// </summary>
public sealed record SchematicDefinition
{
    public required SchematicId Id { get; init; }

    /// <summary>One execution of the schematic produces this quantity.</summary>
    public required ItemAmount Output { get; init; }

    /// <summary>Materials and components consumed by one execution. May be empty, for extraction.</summary>
    public required IReadOnlyList<ItemAmount> Inputs { get; init; }

    /// <summary>
    /// What one execution takes in energy, and the only number that says how much of the product a machine makes in a run
    /// (<see cref="RunShape"/>). A second number for the work was rejected: it said the same thing three times larger, and two
    /// numbers for one thing are free to disagree.
    /// </summary>
    public required EnergyAmount Energy { get; init; }

    /// <summary>Which class of production facility executes this schematic.</summary>
    public required FacilityType RequiredFacilityType { get; init; }

    /// <summary>
    /// True for a recipe the player must ask for by name, which planning never picks by itself
    /// (room programs spec, Decision 9). Recycling Scrap is one: it makes Basic Metals, and a planner
    /// free to choose it would spend the player's Scrap on an order for metal without asking, or
    /// plan on Scrap the vessel does not have. Defaults to false, so a recipe is choosable unless
    /// content says otherwise.
    /// </summary>
    public bool ByRequestOnly { get; init; }
}
