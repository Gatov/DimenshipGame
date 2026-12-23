using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The unfinished vessel's bare slots: starting a space's preparation, fitting the bulkheads that
/// reach it, and laying its lines when it is ready
/// (<c>docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md</c>, Decisions 2, 4 and 5).
/// <para>
/// Nothing here is a task. The bulkheads are an ordinary plan delivering into the slot's own buffer,
/// so production, hauling, priority, hold and cancel are the ones the player already knows; this
/// file consumes what arrives, which is what keeps a 24-bulkhead order from filling a buffer
/// that holds two and a half and freezing the line its construction unit must come in on, and
/// refuses at the order anything that would send a slot more than it is still owed.
/// </para>
/// </summary>
public sealed partial class SimulationEngine
{
    /// <summary>
    /// Starts preparing a bare slot's space (<see cref="Simulation.PrepareSpace"/>): fixes its price
    /// at <c>Prices[Started]</c>, counts the start, builds the supply line and emits
    /// <see cref="EventCode.SpacePreparationStarted"/>. Moves no material. Public, like the other
    /// command methods, for the kernel suite.
    /// <para>
    /// Every check runs before the first write, so a refusal leaves the world and its snapshot as
    /// they were. The price is indexed by starts and not completions, so two spaces begun together
    /// take the first and second prices and neither can wait for the other to finish to pay less.
    /// </para>
    /// </summary>
    internal void PrepareSpace(ExecutorId facility)
    {
        var slot = _facilitiesById.GetValueOrDefault(facility)
            ?? throw new ArgumentException($"No facility '{facility}'.");

        if (State.Vessel.Preparation is not { } preparation)
        {
            throw new ArgumentException("This vessel has no bare hull to prepare.");
        }

        var name = WorldState.NameOf(Catalog, slot);
        switch (slot.Space.State)
        {
            case SpaceState.Ready:
                throw new ArgumentException($"{name} is ready to be built in already.");
            case SpaceState.Preparing:
                throw new ArgumentException($"{name} is being prepared already.");
        }

        if (preparation.Started >= preparation.Prices.Count)
        {
            throw new ArgumentException("No price is left for another space.");
        }

        // A bare space is given its supply line by the seeder, from a scenario the loader checked.
        // One without is a broken world, not a refusal, so it faults rather than reads as declined.
        if (slot.Space.SupplyLine is not { } supplyId || !_linesById.TryGetValue(supplyId, out var supply))
        {
            throw new InvalidOperationException(
                $"Bare slot '{facility}' has no supply line '{slot.Space.SupplyLine}' aboard.");
        }

        var price = preparation.Prices[preparation.Started];
        slot.Space.State = SpaceState.Preparing;
        slot.Space.Price = price;
        preparation.Started++;
        supply.Built = true;

        Emit(EventCategory.Production, EventCode.SpacePreparationStarted, facility.Value,
            new Dictionary<string, long> { ["price"] = price });
        Snapshot = AfterCommand();
    }

    /// <inheritdoc cref="StorageMath.Owed"/>
    public long Owed(ExecutorId facility) =>
        _facilitiesById.TryGetValue(facility, out var slot) ? _storage.Owed(slot) : 0;

    /// <summary>
    /// A quantity of the preparation material in its own unit, for the surplus refusals. The catalog
    /// always has the material (the loader checks it), so a missing one is a bug and not a fallback.
    /// </summary>
    private string Material(VesselPreparation preparation, long milliUnits) =>
        ItemQuantity.Format(Catalog.Item(preparation.Material)!, milliUnits);

    /// <summary>
    /// Refuses an order's delivery that would send an unbuilt facility's buffer more of the preparation
    /// material than its space is still owed (<see cref="StorageMath.Owed"/>, which counts every
    /// unfinished transfer and order sending it there), or a construction unit it does not need
    /// (<see cref="RefuseSurplusUnits"/>). Called by <see cref="RequireDeliverable"/> before anything is
    /// placed, so a refusal changes nothing. Does nothing on a vessel with no preparation.
    /// <para>
    /// A surplus is refused at the order and never at the belt head (spec Decision 4). Nothing in
    /// an unbuilt slot's buffer consumes the material but the space's fitting, so bulkheads past the
    /// price would sit there for good, and a buffer holds two and a half: a surplus fills it and
    /// freezes the one line the facility's construction unit must arrive on. A space that is
    /// <see cref="SpaceState.Bare"/>, or <see cref="SpaceState.Ready"/> and not yet built, is owed
    /// nothing, so every such delivery is refused; a built facility's buffer is ordinary storage and
    /// is never checked.
    /// </para>
    /// </summary>
    private void RefuseSurplus(ItemAmount goods, StorageId to)
    {
        RefuseSurplusUnits(goods, to);
        if (State.Vessel.Preparation is not { } preparation || goods.Item != preparation.Material
            || UnbuiltAt(to) is not { } slot)
        {
            return;
        }

        var owed = _storage.Owed(slot);
        if (goods.Quantity > owed)
        {
            throw new ArgumentException(
                $"'{WorldState.NameOf(Catalog, slot)}' is owed {Material(preparation, owed)} more " +
                $"and cannot be sent {Material(preparation, goods.Quantity)}.");
        }
    }

    /// <summary>
    /// Refuses an order's delivery that would send an unbuilt slot a construction unit it does not need
    /// (the owner, 2026-12-17; random play's finding 4): one of another facility's kind, or more of its
    /// own than <see cref="StorageMath.UnitsOwed"/> says it still needs. Every space state is checked,
    /// bare, preparing and ready, until the slot is built; a built facility's buffer is ordinary storage
    /// and is never checked. Called from <see cref="RefuseSurplus"/>, so a refusal changes nothing.
    /// <para>
    /// Nothing in an unbuilt slot's buffer takes a unit but commissioning, which takes its own kind,
    /// one. A unit past that stays in the buffer for good, and three fill it: no bulkhead can then
    /// arrive, the space is never ready, and the slot can never be finished. Nothing is trimmed,
    /// repaired or reserved: the order is refused, in words, and the player orders what is needed.
    /// </para>
    /// </summary>
    private void RefuseSurplusUnits(ItemAmount goods, StorageId to)
    {
        if (!IsConstructionUnit(goods.Item) || UnbuiltAt(to) is not { } slot)
        {
            return;
        }

        var own = Archetype(slot).ConstructionUnit;
        if (own != goods.Item)
        {
            var sent = Catalog.Item(goods.Item)!.Label;
            throw new ArgumentException(own is { } unit
                ? $"'{WorldState.NameOf(Catalog, slot)}' is built from a {Catalog.Item(unit)!.Label} and cannot be sent a {sent}."
                : $"'{WorldState.NameOf(Catalog, slot)}' is built from no construction unit and cannot be sent a {sent}.");
        }

        if (goods.Quantity > _storage.UnitsOwed(slot))
        {
            throw new ArgumentException(
                $"'{WorldState.NameOf(Catalog, slot)}' needs {UnitsWanted()} and cannot be sent {Count(goods.Quantity)}.");
        }

        // "1 more Matter Reactor Construction Unit", or "no more" when nothing is owed.
        string UnitsWanted()
        {
            var owed = _storage.UnitsOwed(slot);
            var label = Catalog.Item(own!.Value)!.Label;
            return owed > 0 ? $"{Count(owed)} more {label}" : $"no more {label}";
        }

        // A unit is counted whole; a fraction, which only a test could order, keeps its digits.
        static string Count(long milliUnits) => milliUnits % Units.MilliPerUnit == 0
            ? (milliUnits / Units.MilliPerUnit).ToString("N0", System.Globalization.CultureInfo.InvariantCulture)
            : Units.Format(milliUnits);
    }

    /// <summary>Whether some facility archetype is commissioned by <paramref name="item"/>.</summary>
    private bool IsConstructionUnit(ItemId item) =>
        Catalog.Facilities.Any(f => f.ConstructionUnit == item);

    /// <summary>
    /// The first unbuilt facility, in declaration order, working out of a storage: the slot whose
    /// space a delivery there is for. Null for a storage no unbuilt facility works out of.
    /// </summary>
    private FacilityInstance? UnbuiltAt(StorageId storage) =>
        State.Vessel.Facilities.FirstOrDefault(f => !f.Built && f.LocalStorage == storage);

    /// <summary>
    /// The head of the commissioning phase: each space being prepared, in declaration order, takes
    /// the free preparation material in its buffer, up to what it still lacks. A space whose price is
    /// then fitted becomes <see cref="SpaceState.Ready"/>, has its lines laid
    /// (<see cref="LayLines"/>) and emits <see cref="EventCode.SpaceReady"/>, all in this tick.
    /// <para>
    /// Free stock only, as commissioning takes its unit (<see cref="StorageMath.Free"/>): nothing calls
    /// out of a slot's buffer, so in play that is all of it.
    /// </para>
    /// <para>
    /// Material past the price stays in the buffer. Nothing aboard consumes it there, which is why
    /// no order may send a space more than it is still owed (<see cref="RefuseSurplus"/>).
    /// </para>
    /// </summary>
    private void FitSpaces()
    {
        if (State.Vessel.Preparation is not { } preparation)
        {
            return;
        }

        foreach (var facility in State.Vessel.Facilities)
        {
            var space = facility.Space;
            if (space.State != SpaceState.Preparing)
            {
                continue;
            }

            var fit = Math.Min(space.Price - space.Fitted, Free(facility.LocalStorage, preparation.Material));
            if (fit > 0)
            {
                _storage.Withdraw(facility.LocalStorage, preparation.Material, fit);
                space.Fitted += fit;
            }

            if (space.Fitted < space.Price)
            {
                continue;
            }

            space.State = SpaceState.Ready;
            LayLines(facility, preparation);
            Emit(EventCategory.Production, EventCode.SpaceReady, facility.Id.Value, SimEvent.NoData);
        }
    }

    /// <summary>
    /// Builds every unbuilt line with an end at a newly ready slot's buffer, in declaration order,
    /// except the lines the scenario leaves unbuilt and any whose other end is the buffer of a slot
    /// whose space is not ready yet. That line is laid when the second space is ready, by this same
    /// rule run from the other side, so no line ever runs into hull that is not there.
    /// <para>
    /// A line authored unbuilt elsewhere is built here too when it reaches this buffer: a slot's
    /// lines are those the hull around it carries, which is how Factory Beta and Gamma get the hangar
    /// lines nothing else in the game can build. The factory interconnects are the exception the
    /// scenario names, since the planner carries goods through Resource Storage and they would draw
    /// power for nothing.
    /// </para>
    /// </summary>
    private void LayLines(FacilityInstance ready, VesselPreparation preparation)
    {
        var buffer = ready.LocalStorage;
        foreach (var line in State.Vessel.Transports)
        {
            if (line.Built || (line.From != buffer && line.To != buffer)
                || preparation.LinesLeftUnbuilt.Contains(line.Id))
            {
                continue;
            }

            var other = line.From == buffer ? line.To : line.From;
            if (State.Vessel.Facilities.Any(f => f.LocalStorage == other && f.Space.State != SpaceState.Ready))
            {
                continue;
            }

            line.Built = true;
        }
    }
}
