using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The unfinished vessel's bare slots: starting a space's preparation, fitting the bulkheads that
/// reach it, and laying its lines when it is ready
/// (<c>docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md</c>, Decisions 2, 4 and 5).
/// <para>
/// Nothing here is a task. The bulkheads are an ordinary plan delivering into the slot's own buffer,
/// so production, hauling, priority, hold and cancel are the ones the player already knows; this
/// file only consumes what arrives, which is what keeps a 24-bulkhead order from filling a buffer
/// that holds two and a half and freezing the line its construction unit must come in on.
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
    public void PrepareSpace(ExecutorId facility)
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
        Snapshot = BuildSnapshot();
    }

    /// <inheritdoc cref="StorageMath.Owed"/>
    public long Owed(ExecutorId facility) =>
        _facilitiesById.TryGetValue(facility, out var slot) ? _storage.Owed(slot) : 0;

    /// <summary>
    /// The head of the commissioning phase: each space being prepared, in declaration order, takes
    /// the free preparation material in its buffer, up to what it still lacks. A space whose price is
    /// then fitted becomes <see cref="SpaceState.Ready"/>, has its lines laid
    /// (<see cref="LayLines"/>) and emits <see cref="EventCode.SpaceReady"/>, all in this tick.
    /// <para>
    /// Free stock only, as commissioning takes its unit: stock a plan holds is that plan's to spend.
    /// A bulkhead a plan delivers here arrives free, because no plan withdraws the material from a
    /// bare slot's buffer (every line out of it is unbuilt, and its facility is not), so the plan's
    /// need there is nothing and <see cref="AllocateArrival"/> holds none of it. Fitting therefore
    /// only lowers free stock, which can leave no outstanding claim unoffered, and needs no claim
    /// released or reallocated.
    /// </para>
    /// <para>
    /// Material past the price stays in the buffer. Nothing aboard consumes it there, which is why
    /// the order for a space is for what is still owed (<see cref="StorageMath.Owed"/>) and no more.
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
