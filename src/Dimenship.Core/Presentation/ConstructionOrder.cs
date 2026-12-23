using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>
/// The order that builds one unbuilt slot: one whole construction unit, delivered into the slot's
/// own buffer, with the slot as the order's assembly target. The inspector's BUILD
/// asks for it here, and so does the demo's playthrough, where each surface once assembled it by hand.
/// <para>
/// Both halves of the rule are load-bearing. Commissioning withdraws exactly
/// <see cref="SimulationEngine.WholeConstructionUnit"/> from the slot's local storage, so an order
/// for less never builds and an order for more leaves the rest sitting in a buffer. And the unit
/// has to be delivered into that buffer: ordered to the hold, it arrives, the plan reads complete,
/// and the facility never builds.
/// </para>
/// <para>
/// The replay harness keeps its own one-line "a construction demand with no destination delivers
/// into the slot's buffer" default, because a script names its own quantity.
/// </para>
/// </summary>
public sealed record ConstructionOrder(ItemAmount Goal, StorageId Destination, ExecutorId Slot)
{
    /// <summary>
    /// The same order as the room programs plan it (<see cref="SimulationEngine.PlanOrder"/>): the unit
    /// into the slot's buffer, with the slot as its assembly target, so the kernel can refuse a unit the
    /// slot does not need and the order list can say which slot it is for.
    /// </summary>
    public OrderRequest Request => new(Goal, Destination, Slot);

    /// <summary>
    /// The order for <paramref name="slot"/>, or null when its archetype names no construction
    /// unit, which is a facility that is never commissioned this way.
    /// </summary>
    public static ConstructionOrder? For(FacilityArchetype archetype, ExecutorId slot, StorageId buffer) =>
        archetype.ConstructionUnit is { } unit
            ? new ConstructionOrder(new ItemAmount(unit, SimulationEngine.WholeConstructionUnit), buffer, slot)
            : null;

    /// <summary>
    /// The order for a facility as a snapshot shows it, its archetype read off <paramref name="catalog"/>
    /// through the id it carries, or null for one never commissioned this way. The base graph's card and the
    /// inspector both ask here, so the card cannot quote one build and the inspector place another.
    /// </summary>
    public static ConstructionOrder? For(ContentCatalog catalog, ExecutorState facility) =>
        catalog.Facility(facility.Archetype) is { } archetype
            ? For(archetype, facility.Id, facility.LocalStorage)
            : null;
}
