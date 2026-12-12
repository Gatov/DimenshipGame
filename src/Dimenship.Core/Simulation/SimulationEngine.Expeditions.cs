using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// Expeditions: a launch pad sends what a site requires and, once the craft has prepared, flown
/// out, worked and flown home (spec D13), gets it back with what the site yields (the publisher
/// demo, spec D7). This is the near side of a mission and all of it the kernel owns. The far side,
/// what happens at the site, is authored outside the kernel on purpose (spec D6): the demo's site
/// plays an animation the player cannot change, and the game design review's P6 makes a mission a
/// pure function of the site and what was sent, so nothing that happens there can change the
/// cargo.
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
    /// How long a craft charges and loads on the pad before it leaves: the
    /// <see cref="MissionPhase.Preparing"/> phase. A constant of the pad rather than of the site
    /// (spec D13), because what happens on the pad is the same whichever site the craft is bound
    /// for. Ten seconds is long enough to see and to call a launch back in, and short enough not to
    /// stand between the player and the trip.
    /// </summary>
    public const long LaunchPreparationTicks = 10;

    /// <summary>
    /// Sends an expedition from <paramref name="dock"/> to <paramref name="site"/>: the site's
    /// requirements are withdrawn from the pad's hold and a mission is recorded,
    /// <see cref="MissionPhase.Preparing"/> until <see cref="LaunchPreparationTicks"/> from now.
    /// The bots leave the hold at the launch and not at departure, because they are aboard the
    /// craft while it prepares: stock left in the hold for ten seconds could be taken by a
    /// delivery or a plan, and the craft would leave without them. Public, like the other command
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
            Phase = MissionPhase.Preparing,
            Dock = pad.Id,
            DepartedAtTick = now,
            ArrivesAtTick = now + LaunchPreparationTicks,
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

        // Under way covers a craft preparing or unloading on the pad as well as one away from it:
        // one craft per pad, and a second launch would have none to fly.
        if (State.Missions.Missions.Any(m => m.Dock == dock && m.IsUnderWay))
        {
            throw new ArgumentException($"'{name}' already has an expedition away.");
        }

        // GroupBy keeps first-seen order, so the shortage named is still the first one listed.
        var needs = stratum.Requires.GroupBy(
            r => r.Item, (item, amounts) => new ItemAmount(item, amounts.Sum(a => a.Quantity)));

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
        // now, with what goes out still in it, the yields alone are the difference. Room the hold
        // already holds back counts as taken. A trip whose return could never land is refused
        // here, where the player can be told, rather than left waiting at the far end of the trip.
        if (!_storage.Fits(pad.LocalStorage, SiteWork.YieldsOf(stratum, Archetype(pad).CraftHold), besideReservations: true))
        {
            throw new ArgumentException($"'{name}' has no room in its hold for what {stratum.Label} sends back.");
        }

        return (pad, stratum);
    }

    /// <summary>
    /// Calls a launch back: the bots go back into the pad's hold, the mission becomes
    /// <see cref="MissionPhase.Cancelled"/> and stays in the ledger. Only while the craft is still
    /// <see cref="MissionPhase.Preparing"/>, because that is the one phase in which nothing has left
    /// the pad (spec D13); once it has flown, the bots are away and a call-back would have to
    /// invent a flight home. Public, like the other command methods, for the kernel suite.
    /// <para>
    /// The hold always has room: <see cref="Mission.IsUnderWay"/> kept the room for the whole
    /// return, the manifest included, from the launch on. The room check is still made, as the net
    /// under that reservation, because a bot deposited past capacity would be material from
    /// nowhere. A cancel is an arrival, so each item put back is offered to outstanding claims
    /// (<see cref="AllocateFree"/>); free stock left beside a plan that needs it would break the
    /// claims invariant.
    /// </para>
    /// </summary>
    public void CancelExpedition(MissionId mission)
    {
        var cancelled = RequireCancellable(mission);

        foreach (var amount in cancelled.Manifest)
        {
            _storage.Deposit(cancelled.Destination, amount.Item, amount.Quantity);
        }

        cancelled.Phase = MissionPhase.Cancelled;
        Emit(EventCategory.Logistics, EventCode.ExpeditionCancelled, cancelled.Dock.Value,
            new Dictionary<string, long> { ["mission"] = cancelled.Id.Value });

        foreach (var amount in cancelled.Manifest)
        {
            AllocateFree(cancelled.Destination, amount.Item);
        }

        Snapshot = BuildSnapshot();
    }

    /// <summary>
    /// Every check a cancel makes, none of which changes anything, so a refusal is honestly
    /// "nothing happened". A mission past preparing is refused whether it is away or finished: the
    /// player's question in both cases is "can I still call it back", and the answer is the same.
    /// </summary>
    private Mission RequireCancellable(MissionId id)
    {
        var mission = State.Missions.Missions.FirstOrDefault(m => m.Id == id)
            ?? throw new ArgumentException($"No mission {id}.");

        if (mission.Phase != MissionPhase.Preparing)
        {
            var site = Catalog.Stratum(mission.Target)?.Label ?? mission.Target.Value;
            throw new ArgumentException(
                $"The craft to {site} has left; only a craft still preparing can be called back.");
        }

        if (!_storage.Fits(mission.Destination, mission.Manifest))
        {
            var pad = _facilitiesById[mission.Dock];
            throw new ArgumentException($"'{WorldState.NameOf(Catalog, pad)}' has no room to take the bots back.");
        }

        return mission;
    }

    /// <summary>
    /// The tick's first phase after standing draw: every mission whose timed phase ends this tick
    /// steps to the next, in ledger order, and every craft docked lands its cargo if it can.
    /// <see cref="MissionPhase.Preparing"/> becomes <see cref="MissionPhase.Outbound"/> for the
    /// site's transit, that becomes <see cref="MissionPhase.Working"/> for its work, that becomes
    /// <see cref="MissionPhase.Inbound"/> for the transit home, and that becomes
    /// <see cref="MissionPhase.Unloading"/>, which tries to land the same tick.
    /// <para>
    /// One timed step per mission per tick: every length is at least one tick, so a phase never
    /// ends on the tick it began. The site is read only at a transition, to find the next phase's
    /// length; the stored end tick is the one truth about the phase the craft is in, so a content
    /// edit reaches a mission in flight at its next phase rather than moving the end of this one.
    /// A site the catalog has lost cannot reach here, because a load reports it as drift. No
    /// transition emits an event: the snapshot carries the phase, and the journal keeps to a
    /// launch and a return per trip (spec D13, left to the builder).
    /// </para>
    /// <para>
    /// A return is an unload, and this phase comes before transport for the reason a belt unloads
    /// before it advances: cargo landing this tick can be picked up by a line leaving the pad this
    /// same tick, rather than sitting a tick for nothing.
    /// </para>
    /// </summary>
    private void AdvanceExpeditions()
    {
        var now = State.Clock.Tick;
        foreach (var mission in State.Missions.Missions)
        {
            if (!mission.IsUnderWay)
            {
                continue;
            }

            if (mission.Phase != MissionPhase.Unloading && mission.ArrivesAtTick <= now)
            {
                var stratum = Catalog.Stratum(mission.Target)!;
                (mission.Phase, mission.ArrivesAtTick) = mission.Phase switch
                {
                    MissionPhase.Preparing => (MissionPhase.Outbound, mission.ArrivesAtTick + stratum.TransitTicks),
                    MissionPhase.Outbound => (MissionPhase.Working, mission.ArrivesAtTick + WorkOf(mission, stratum).WorkTicks),
                    MissionPhase.Working => (MissionPhase.Inbound, mission.ArrivesAtTick + stratum.TransitTicks),
                    MissionPhase.Inbound => (MissionPhase.Unloading, mission.ArrivesAtTick),
                    _ => throw new InvalidOperationException($"Mission {mission.Id} is under way in an untimed phase {mission.Phase}."),
                };
            }

            if (mission.Phase == MissionPhase.Unloading)
            {
                Unload(mission);
            }
        }
    }

    /// <summary>
    /// The work of <paramref name="mission"/> at <paramref name="stratum"/>, from the craft's hold on
    /// the pad it launched from (<see cref="SiteWork"/>). Read at the transition into Working only,
    /// like every other length the site authors.
    /// </summary>
    private SiteWork WorkOf(Mission mission, StratumDefinition stratum) =>
        SiteWork.Of(stratum, Archetype(_facilitiesById[mission.Dock]).CraftHold);

    /// <summary>
    /// Lands a docked craft's cargo in the pad's hold: what went out
    /// (<see cref="Mission.Manifest"/>) followed by what the site yields, <b>whole or not at
    /// all</b> (<see cref="StorageMath.Fits"/>). Cargo that does not fit stays aboard, the mission
    /// stays <see cref="MissionPhase.Unloading"/>, nothing is deposited or emitted, and the landing
    /// is tried again every tick until the hold has room. Depositing what fits would drop the
    /// rest: material destroyed, which GDD §5.10 forbids, and there is no other place in the
    /// kernel to keep it. Waiting is honest because the cargo still exists, docked at the pad.
    /// <para>
    /// Each item landed is offered to outstanding claims (<see cref="AllocateFree"/>): a return is
    /// an arrival, and free stock left beside a plan that needs it breaks the claims invariant.
    /// </para>
    /// </summary>
    private void Unload(Mission mission)
    {
        var cargo = _storage.ReturnCargo(mission);

        if (!_storage.Fits(mission.Destination, cargo))
        {
            return;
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
