using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.State;
using Dimenship.Core.Trips;

namespace Dimenship.Core.Simulation;

/// <summary>
/// Expeditions: a launch pad crews its craft with the bots a launch names, taken from the pad's
/// hangar, and, once the craft has prepared, flown out, worked and flown home (spec D13), gets the
/// bot back in the hangar and what the site yields in the pad's hold (the publisher demo, spec D7;
/// launch holoscreen spec Decision 7). This is the near side of a mission and all of it the
/// kernel owns. The far side, what happens at the site, is authored outside the kernel on purpose
/// (spec D6): the demo's site plays an animation the player cannot change, and the game design
/// review's P6 makes a mission a pure function of the site, what was sent and, at a rock field, the seed the
/// launch drew, so nothing that happens there can change the cargo.
/// <para>
/// The return splits because a pad's hold accepts no bot (spec Decision 2): the hangar is the one
/// place a launch crews from. Each part's room is held at its own destination from the launch on
/// (<c>StorageMath.ReturningVolume</c>), so a bot assembled while its brother is away cannot take
/// the room the returning one needs, and waits in the factory instead: a line loads only what will land.
/// </para>
/// <para>
/// Everything here is ordinary storage and the existing <see cref="Mission"/> ledger, which save
/// version 4 already carried. A launch neither makes nor ends a bot: it takes a unit of each one's frame out of the hangar's stock, and
/// the roster (<see cref="BotRoster"/>) keeps who they are while they are away. A launch to a rock field draws one number and keeps it on the mission
/// (<see cref="Mission.FieldSeed"/>), from which the trip's field is grown; nothing after the launch is left to chance,
/// and a launch to a timed site draws nothing.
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
    /// Sends an expedition from <paramref name="dock"/> to <paramref name="site"/>: the bots named
    /// are withdrawn from the pad's hangar and a mission is recorded,
    /// <see cref="MissionPhase.Preparing"/> until <see cref="LaunchPreparationTicks"/> from now.
    /// <see cref="Mission.Destination"/> stays the pad's hold, where the yield lands; the bot comes
    /// home to the hangar it left, found from the pad (<c>StorageMath.HangarOf</c>). The bots
    /// leave the hangar at the launch and not at departure, because they are aboard the craft
    /// while it prepares: a bot left in the hangar for ten seconds could be taken by another pad's
    /// launch, and the craft would leave without it. Internal and not private, like the other command
    /// methods, for the kernel suite; everything else goes through <see cref="Execute"/>.
    /// <para>
    /// It takes <b>free stock only</b> (<see cref="StorageMath.Free"/>), as commissioning does: nothing
    /// calls out of a hangar, so in play that is every bot in it.
    /// </para>
    /// <para>
    /// <paramref name="bots"/> is the crew: a unit of each one's frame is taken, in one withdrawal per frame after every
    /// check, and the manifest records each frame once with the total, in the order the bots are named. A crew may mix frames
    /// (bot equipment spec, Decision 4). The mission keeps both: who flew, which the work reads (<c>Resolver.RunOf</c>), and what left the hangar as
    /// stock, which the room held for the return and a cancel read. A load holds the two to each other.
    /// </para>
    /// <para>
    /// The field's seed is drawn after every check, with the other writes: a refused launch that had drawn would change
    /// the next trip's field while the player was told nothing happened. A cancelled launch has used its number, and
    /// putting it back would hand the player the same field again for the price of a cancel.
    /// </para>
    /// </summary>
    internal MissionId Launch(ExecutorId dock, StratumId site, IReadOnlyList<BotId> bots, IReadOnlyList<int>? bays = null)
    {
        var (pad, hangar, stratum, crew, aboard) = RequireLaunchable(dock, site, bots);
        var flown = RequirePrograms(stratum, aboard);

        // A craft with nobody aboard flies from bay 1, as one bay of it is what goes.
        var from = RequireBays(pad, stratum, Math.Max(1, aboard.Count), bays);
        var now = State.Clock.Tick;

        foreach (var required in crew)
        {
            _storage.Withdraw(hangar, required.Item, required.Quantity);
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
            FieldSeed = stratum.Field is null ? null : State.Random.Next(RngDomain.Mission),
        };
        mission.Manifest.AddRange(crew);
        mission.Crew.AddRange(flown);
        mission.Bays.AddRange(from);
        Board(mission, aboard);
        State.Missions.Missions.Add(mission);

        Emit(EventCategory.Logistics, EventCode.ExpeditionLaunched, pad.Id.Value,
            new Dictionary<string, long> { ["mission"] = mission.Id.Value });
        Snapshot = AfterCommand();
        return mission.Id;
    }

    /// <summary>
    /// Every check a launch makes, in the order its refusals are worded, and none of them changes
    /// anything: <see cref="Execute"/> reports a refusal as "nothing happened", which is honest
    /// only if the last check runs before the first write.
    /// <para>
    /// The units of one frame are summed before they are compared, so two bots on it are refused for the total rather than
    /// launched with half of it withdrawn. The sums are what the launch withdraws and the manifest records.
    /// </para>
    /// <para>
    /// The count is checked before the bots and the stock, so a crew no pad could carry is told the limit and
    /// not sent to find bots it could never launch. The limit is the least of the site's
    /// <c>botLimit</c> and the pad's <c>craftBays</c> (a dock that never authored bays has one). A site that takes no bot
    /// is flown to by nobody. A limit of one is worded as one ("can send only 1 bot"), because "1 to 1 bots" reads as a typo.
    /// </para>
    /// <para>
    /// The bots are checked before the stock because they say more: which one cannot go, and why. The stock check behind
    /// them stays for what the roster does not know, a bot in the hangar set aside for a delivery.
    /// </para>
    /// </summary>
    private (FacilityInstance Pad, StorageId Hangar, StratumDefinition Site, IReadOnlyList<ItemAmount> Crew, IReadOnlyList<Bot> Bots)
        RequireLaunchable(ExecutorId dock, StratumId site, IReadOnlyList<BotId> bots)
    {
        if (_resolve.Facility(dock) is not { } pad)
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

        // A site the story has not reached yet is closed whatever else holds, so it is said before
        // the pad, the crew or the hold are asked about. StoryLock is the one question, and the
        // launch holoscreen asks it too, so the screen and the kernel cannot disagree.
        if (StoryLock.ClosedBy(stratum, State.StoryLocks, State.StoryFlags) is not null)
        {
            throw new ArgumentException(StoryLock.Refusal(stratum.Label));
        }

        // One a scan cannot find yet is no place anybody has heard of, and telling the player to scan for it would send them to scan for ever.
        if (!SiteLocation.IsFindable(stratum, State, Catalog))
        {
            throw new ArgumentException(StoryLock.Refusal(stratum.Label));
        }

        // Before the pad too: without coordinates no pad can go, and a craft already on its way there is
        // told in the same words to the pad it left and to the other.
        if (SiteLocation.Refusal(stratum, SiteLocation.Of(State, Catalog)) is { } refusal)
        {
            throw new ArgumentException(refusal);
        }

        // Under way covers a craft preparing or unloading on the pad as well as one away from it:
        // one craft per pad, and a second launch would have none to fly.
        if (State.Missions.Missions.Any(m => m.Dock == dock && m.IsUnderWay))
        {
            throw new ArgumentException($"'{name}' already has an expedition away.");
        }

        // Reachable only from test content: the loader requires a hangar on every mission dock.
        if (pad.Hangar is not { } hangar)
        {
            throw new ArgumentException($"'{name}' has no hangar to launch from.");
        }

        var most = SiteWork.MostBots(stratum, Archetype(pad));
        if (bots.Count > most || (bots.Count < 1 && stratum.Purpose is not null))
        {
            throw new ArgumentException(most == 1
                ? $"'{name}' can send only 1 bot to {stratum.Label}."
                : $"'{name}' can send 1 to {most} bots to {stratum.Label}.");
        }

        var aboard = RequireBots(bots, hangar, stratum);

        var needs = StorageMath.UnitsOf(aboard.Select(b => b.Kind));

        foreach (var need in needs)
        {
            var free = Free(hangar, need.Item);
            if (free < need.Quantity)
            {
                var frame = Catalog.Item(need.Item)!;
                var hangarName = _storage.Find(hangar) is { } storage ? WorldState.NameOf(Catalog, storage) : hangar.Value;
                throw new ArgumentException(
                    $"'{hangarName}' has {ItemQuantity.Format(frame, free)} {frame.Label} free to send; the launch takes {ItemQuantity.Format(frame, need.Quantity)}.");
            }
        }

        // Only the yield is asked about, at the pad's hold where it lands. The bots come back to
        // the hangar they leave, into room their leaving frees and the return then holds, so they
        // always fit. Room the hold already holds back counts as taken, and so does cargo aboard a
        // line bound for the hold, which booked its room when it loaded (co-input spec Decision 1):
        // a launch that forgot it would promise the return room the cargo is about to land in. The
        // stock, the cargo and the yield are floored once per item, as the occupancy will read
        // them, which can refuse a launch one volume unit sooner than flooring the yield apart did,
        // and never later. A trip whose return could never land is refused here, where the player
        // can be told, rather than left waiting at the far end of the trip. Asked of the storage alone
        // (StorageMath.FitsBesideReturns): the room budget it once asked went with the old rules
        // (room programs spec, "What goes away").
        if (!_storage.FitsBesideReturns(pad.LocalStorage, SiteWork.MostYields(stratum, Archetype(pad))))
        {
            throw new ArgumentException($"'{name}' has no room in its hold for what {stratum.Label} sends back.");
        }

        return (pad, hangar, stratum, needs, aboard);
    }

    /// <summary>
    /// The bay each bot flies from: those named, one per bot, going up, each one the craft can send a bot from here
    /// (<see cref="SiteWork.MostBots"/>), or 1 up to the crew when none are named. Checked before anything is written.
    /// </summary>
    private IReadOnlyList<int> RequireBays(FacilityInstance pad, StratumDefinition site, int bots, IReadOnlyList<int>? named)
    {
        if (named is not { Count: > 0 })
        {
            return Enumerable.Range(1, bots).ToList();
        }

        if (named.Count != bots)
        {
            throw new ArgumentException($"{bots} bots go to {site.Label}, and {named.Count} bays were named for them.");
        }

        if (named.Zip(named.Skip(1)).Any(pair => pair.Second <= pair.First))
        {
            throw new ArgumentException($"Bays {string.Join(", ", named)} are not in bay order.");
        }

        var most = SiteWork.MostBots(site, Archetype(pad));
        var outside = named.Where(bay => bay < 1 || bay > most).ToList();
        if (outside.Count > 0)
        {
            throw new ArgumentException(
                $"'{WorldState.NameOf(Catalog, pad)}' sends bots from bays 1 to {most}, not bay {outside[0]}.");
        }

        return named.ToList();
    }

    /// <summary>
    /// The program each bay flies, in bay order: the one its bot keeps (bots are individuals spec, Decision 3), checked
    /// before anything changes. A site that is no field takes none, because nothing there reads them. The programs are the
    /// records as they stand now, and immutable, so the mission's copy is the program launched whatever is done to it after.
    /// </summary>
    private IReadOnlyList<FacilityProgram> RequirePrograms(StratumDefinition site, IReadOnlyList<Bot> aboard) =>
        site.Field is null
            ? Array.Empty<FacilityProgram>()
            : aboard.Select(bot => (bot.Program is { } kept ? State.ProgramOf(Catalog, kept) : null)
                ?? throw new ArgumentException($"{bot.Name} has no program to fly at {site.Label}.")).ToList();

    /// <summary>
    /// Calls a launch back: the bots go back into the pad's hangar, the mission becomes
    /// <see cref="MissionPhase.Cancelled"/> and stays in the ledger. Only while the craft is still
    /// <see cref="MissionPhase.Preparing"/>, because that is the one phase in which nothing has left
    /// the pad (spec D13); once it has flown, the bots are away and a call-back would have to
    /// invent a flight home. Internal and not private, like the other command methods, for the kernel suite.
    /// <para>
    /// The hangar always has room: <see cref="Mission.IsUnderWay"/> kept the room for the bots
    /// there from the launch on. The room check is still made, as the net
    /// under that reservation, because a bot deposited past capacity would be material from
    /// nowhere.
    /// </para>
    /// </summary>
    internal void CancelExpedition(MissionId mission)
    {
        var (cancelled, hangar) = RequireCancellable(mission);

        foreach (var amount in cancelled.Manifest)
        {
            _storage.Deposit(hangar, amount.Item, amount.Quantity);
        }

        Disembark(cancelled, hangar, run: null);
        cancelled.Phase = MissionPhase.Cancelled;
        Emit(EventCategory.Logistics, EventCode.ExpeditionCancelled, cancelled.Dock.Value,
            new Dictionary<string, long> { ["mission"] = cancelled.Id.Value });

        Snapshot = AfterCommand();
    }

    /// <summary>
    /// Every check a cancel makes, none of which changes anything, so a refusal is honestly
    /// "nothing happened". A mission past preparing is refused whether it is away or finished: the
    /// player's question in both cases is "can I still call it back", and the answer is the same.
    /// </summary>
    private (Mission Mission, StorageId Hangar) RequireCancellable(MissionId id)
    {
        var mission = State.Missions.Missions.FirstOrDefault(m => m.Id == id)
            ?? throw new ArgumentException($"No mission {id}.");

        if (mission.Phase != MissionPhase.Preparing)
        {
            var site = Catalog.Stratum(mission.Target)?.Label ?? mission.Target.Value;
            throw new ArgumentException(
                $"The craft to {site} has left; only a craft still preparing can be called back.");
        }

        // A launch is refused without a hangar, so a mission preparing always has one; the check is
        // the net under that, and under the room the hangar held for the bots since the launch.
        if (_storage.HangarOf(mission) is not { } hangar || !_storage.Fits(hangar, mission.Manifest))
        {
            var pad = _resolve.Facility(mission.Dock)!;
            throw new ArgumentException($"'{WorldState.NameOf(Catalog, pad)}' has no room to take the bots back.");
        }

        return (mission, hangar);
    }

    /// <summary>
    /// The tick's first phase after standing draw: every mission whose timed phase ends this tick
    /// steps to the next, in ledger order, and every craft docked lands its cargo if it can.
    /// <see cref="MissionPhase.Preparing"/> becomes <see cref="MissionPhase.Outbound"/> for the
    /// site's transit, that becomes <see cref="MissionPhase.Working"/> for its work, that becomes
    /// <see cref="MissionPhase.Inbound"/> for the transit home, and that becomes
    /// <see cref="MissionPhase.Unloading"/>, which tries to land the same tick.
    /// <para>
    /// One timed step per mission per tick, so every timed phase is shown for a tick at least. The work of a crew that finds
    /// nothing to cut has no length and ends on the tick it began: the craft is shown <see cref="MissionPhase.Working"/>
    /// for that tick, steps on at the next, and is home no later for it, since the leg home is counted from the stored end.
    /// Whatever reads a share of a phase has to allow for one of no length. The site is read only at a transition, to find the next phase's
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
                    MissionPhase.Outbound => (MissionPhase.Working, mission.ArrivesAtTick + _resolve.WorkOf(mission).WorkTicks),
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
    /// Lands a docked craft's cargo, each part at its own destination: the bots that come home
    /// (<see cref="StorageMath.ReturnedBots"/>) in the pad's hangar, and what the site yields
    /// (<see cref="Resolver.YieldsOf"/>) in the pad's hold, <b>both or neither</b>. Each
    /// part is checked whole (<see cref="StorageMath.Fits"/>) against the storage's stock alone,
    /// with no reservation counted at all, not only this mission's own. That is safe because every
    /// other way in respects every reservation: a line, a bot's into the hangar included, loads only
    /// what will land beside the room held for expeditions away (<see cref="StorageMath.RoomForHaul"/>,
    /// co-input spec Decision 1), so stock and every cargo aboard together still leave that room,
    /// and a launch holds its yield's room only where that room is free beside the reservations
    /// already held and the cargo aboard, and its bots' room by taking them out of it. The only arrivals that pass the reservations by are a mission's own return and its
    /// cancel, each into room held for it alone, so stock plus every room still held never exceeds
    /// the storage, and a part that fits beside the stock lands in its own room and never in
    /// another's. Counting the reservations here would count this part's own room against it, and
    /// the return would wait for ever. Cargo that does not fit stays aboard, the mission stays
    /// <see cref="MissionPhase.Unloading"/>, nothing is deposited or emitted, and the landing is
    /// tried again every tick until both have room. Depositing what fits would drop the rest:
    /// material destroyed, which GDD §5.10 forbids, and there is no other place in the kernel to
    /// keep it. Waiting is honest because the cargo still exists, docked at the pad.
    /// <para>
    /// The split is what keeps a return from waiting for ever: a pad's hold accepts no bot, so a
    /// bot landed there could never fit, and the craft would sit in
    /// <see cref="MissionPhase.Unloading"/> with nothing to free it. A return deposits past every
    /// line, so <see cref="StorageMath.Fits"/>'s acceptance check is the one guard, and the hangar is
    /// the one place it lets a bot land.
    /// </para>
    /// <para>
    /// <b>What the trip did to its crew is applied here, in the step that lands it, and nowhere before</b> (drone swarm spec,
    /// Decision 18): what broke goes onto the roster with the bot, and a crew that fell to the last bot is
    /// <see cref="MissionPhase.Lost"/> and not <see cref="MissionPhase.Delivered"/>, with only those who never left the craft landed. The
    /// room held for the whole crew is let go in the same step and no sooner, since a hangar place that came free while the craft was
    /// still away would tell the player who is not coming back.
    /// </para>
    /// </summary>
    private void Unload(Mission mission)
    {
        var run = _resolve.RunOf(mission);
        var bots = _storage.ReturnedBots(mission);
        var yield = _resolve.YieldsOf(mission);
        var hangar = _storage.HangarOf(mission);

        var botsFit = bots.Count == 0 || (hangar is { } h && _storage.Fits(h, bots));
        if (!botsFit || !_storage.Fits(mission.Destination, yield))
        {
            return;
        }

        if (hangar is { } home)
        {
            foreach (var landed in bots)
            {
                _storage.Deposit(home, landed.Item, landed.Quantity);
            }

            Disembark(mission, home, run);
        }

        foreach (var landed in yield)
        {
            _storage.Deposit(mission.Destination, landed.Item, landed.Quantity);
        }

        var lost = run is { Lost: true };
        mission.Phase = lost ? MissionPhase.Lost : MissionPhase.Delivered;
        if (run is { LandedScrap: true })
        {
            FindIn(mission);
        }

        Emit(EventCategory.Logistics, lost ? EventCode.ExpeditionLost : EventCode.ExpeditionReturned, mission.Dock.Value,
            new Dictionary<string, long> { ["mission"] = mission.Id.Value });
    }

    /// <summary>
    /// What the vessel learns of the swarm a trip beat (fighter programs spec, Decision 20): every tactic and word the drones' program uses that it has not found
    /// yet. Decided here and told by no screen, since a find opens what the next command may say.
    /// </summary>
    private void FindIn(Mission mission)
    {
        if (State.StoryLocks)
        {
            State.Finds.AddRange(
                ProgramFinds.TaughtBy(Catalog.Stratum(mission.Target), Catalog).Except(State.MayUse(Catalog)).Select(id => new Find(id, mission.Id)).ToList());
        }
    }
}
