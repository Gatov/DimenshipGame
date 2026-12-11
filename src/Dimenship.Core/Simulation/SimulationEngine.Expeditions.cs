using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// Expeditions: a launch pad sends what a site requires and, the site's travel ticks later, gets it
/// back with what the site yields (the publisher demo, spec D7). This is the near side of a
/// mission and all of it the kernel owns. The far side, what happens at the site, is authored
/// outside the kernel on purpose (spec D6): the demo's site plays an animation the player cannot
/// change, and the game design review's P6 makes a mission a pure function of the site and what was
/// sent, so nothing that happens there can change the cargo.
/// <para>
/// Everything here is ordinary storage and the existing <see cref="Mission"/> ledger, which save
/// version 4 already carries. No robot is created: a bot is an item until robots are designed, so
/// <see cref="Mission.Group"/> stays empty, and a mission draws no random number, so
/// <see cref="Mission.RngStream"/> stays 0.
/// </para>
/// </summary>
public sealed partial class SimulationEngine
{
    /// <summary>
    /// Sends an expedition from <paramref name="dock"/> to <paramref name="site"/>: the site's
    /// requirements are withdrawn from the pad's hold and a mission is recorded, outbound, due back
    /// after the site's <see cref="StratumDefinition.TravelTicks"/>. Public, like the other command
    /// methods, for the kernel suite; everything else goes through <see cref="Execute"/>.
    /// <para>
    /// It takes <b>free stock only</b>, as commissioning does. A bot held for the plan that made it
    /// is that plan's until a command lets it go; launching it would leave the plan's claim
    /// standing over stock that has left the vessel.
    /// </para>
    /// </summary>
    public MissionId Launch(ExecutorId dock, StratumId site)
    {
        var (pad, stratum) = RequireLaunchable(dock, site);
        var now = State.Clock.Tick;

        foreach (var required in stratum.Requires)
        {
            _storage.Withdraw(pad.LocalStorage, required.Item, required.Quantity);
        }

        var mission = new Mission
        {
            Id = State.Missions.Mint(),
            Target = stratum.Id,
            Kind = stratum.Kind,
            Phase = MissionPhase.Outbound,
            Dock = pad.Id,
            DepartedAtTick = now,
            ArrivesAtTick = now + stratum.TravelTicks,
            Destination = pad.LocalStorage,
        };
        mission.Manifest.AddRange(stratum.Requires);
        State.Missions.Missions.Add(mission);

        Emit(EventCategory.Logistics, EventCode.ExpeditionLaunched, pad.Id.Value,
            new Dictionary<string, long> { ["mission"] = mission.Id.Value });
        Snapshot = BuildSnapshot();
        return mission.Id;
    }

    /// <summary>
    /// Every check a launch makes, in the order its refusals are worded, and none of them changes
    /// anything: <see cref="Execute"/> reports a refusal as "nothing happened", which is honest
    /// only if the last check runs before the first write.
    /// <para>
    /// Requirements of one item are summed before they are compared, so a site that lists an item
    /// twice is refused for the total rather than launched with half of it withdrawn.
    /// </para>
    /// </summary>
    private (FacilityInstance Pad, StratumDefinition Site) RequireLaunchable(ExecutorId dock, StratumId site)
    {
        if (!_facilitiesById.TryGetValue(dock, out var pad))
        {
            throw new ArgumentException($"No facility '{dock}' aboard.");
        }

        var name = WorldState.NameOf(Catalog, pad);
        if (Archetype(pad).Type != FacilityType.MissionDock)
        {
            throw new ArgumentException($"'{name}' is not a launch pad.");
        }

        if (!pad.Built)
        {
            throw new ArgumentException($"'{name}' is not built yet.");
        }

        if (Catalog.Stratum(site) is not { } stratum)
        {
            throw new ArgumentException($"No site '{site}' in the catalog.");
        }

        if (State.Missions.Missions.Any(m =>
                m.Dock == dock && m.Phase is MissionPhase.Outbound or MissionPhase.Inbound))
        {
            throw new ArgumentException($"'{name}' already has an expedition away.");
        }

        var needs = new List<ItemAmount>();
        foreach (var required in stratum.Requires)
        {
            var at = needs.FindIndex(n => n.Item == required.Item);
            if (at < 0)
            {
                needs.Add(required);
            }
            else
            {
                needs[at] = needs[at] with { Quantity = needs[at].Quantity + required.Quantity };
            }
        }

        foreach (var need in needs)
        {
            var free = Free(pad.LocalStorage, need.Item);
            if (free < need.Quantity)
            {
                var label = Catalog.Item(need.Item)?.Label ?? need.Item.Value;
                throw new ArgumentException(
                    $"'{name}' has {Units.Format(free)} {label} free to send; the site needs {Units.Format(need.Quantity)}.");
            }
        }

        // The return brings back what goes out plus the yields, so against the hold as it stands
        // now, with what goes out still in it, the yields alone are the difference. A trip whose
        // return could never land is refused here, where the player can be told, rather than
        // left waiting for room at the far end of the trip.
        if (!_storage.Fits(pad.LocalStorage, stratum.Yields))
        {
            throw new ArgumentException($"'{name}' has no room in its hold for what {stratum.Label} sends back.");
        }

        return (pad, stratum);
    }
    /// <summary>
    /// The tick's first phase after standing draw: every expedition due back lands, in ledger
    /// order, with what went out (<see cref="Mission.Manifest"/>) followed by what the site
    /// yields. A return is an unload, and it comes before transport for the reason a belt unloads
    /// before it advances: cargo landing this tick can be picked up by a line leaving the pad this
    /// same tick, rather than sitting a tick for nothing.
    /// <para>
    /// A return lands <b>whole or not at all</b> (<see cref="StorageMath.Fits"/>). One that does
    /// not fit reads <see cref="MissionPhase.Inbound"/>, deposits nothing and emits nothing, and
    /// tries again every tick until the hold has room. Depositing what fits would drop the rest:
    /// material destroyed, which GDD §5.10 forbids, and there is no other place in the kernel to
    /// keep it. Waiting is honest because the cargo still exists, on its way home.
    /// </para>
    /// <para>
    /// Each item landed is offered to outstanding claims (<see cref="AllocateFree"/>): a return is
    /// an arrival, and free stock left beside a plan that needs it breaks the claims invariant.
    /// A site the catalog has lost cannot reach here, because a load reports it as drift.
    /// </para>
    /// </summary>
    private void ReturnExpeditions()
    {
        var now = State.Clock.Tick;
        foreach (var mission in State.Missions.Missions)
        {
            if (mission.Phase is not (MissionPhase.Outbound or MissionPhase.Inbound) || mission.ArrivesAtTick > now)
            {
                continue;
            }

            var cargo = new List<ItemAmount>(mission.Manifest);
            cargo.AddRange(Catalog.Stratum(mission.Target)!.Yields);

            if (!_storage.Fits(mission.Destination, cargo))
            {
                mission.Phase = MissionPhase.Inbound;
                continue;
            }

            foreach (var landed in cargo)
            {
                _storage.Deposit(mission.Destination, landed.Item, landed.Quantity);
            }

            mission.Phase = MissionPhase.Delivered;
            Emit(EventCategory.Logistics, EventCode.ExpeditionReturned, mission.Dock.Value,
                new Dictionary<string, long> { ["mission"] = mission.Id.Value });

            foreach (var landed in cargo)
            {
                AllocateFree(mission.Destination, landed.Item);
            }
        }
    }
}
