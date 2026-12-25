using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// Expeditions: a launch pad crews its craft with the bot a site requires, taken from the pad's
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
/// the room the returning one needs, and the factory's belt freezes at its head instead.
/// </para>
/// <para>
/// Everything here is ordinary storage and the existing <see cref="Mission"/> ledger, which save
/// version 4 already carried. No robot is created: a bot is an item until robots are designed. A launch to a rock field draws one number and keeps it on the mission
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
    /// Sends an expedition from <paramref name="dock"/> to <paramref name="site"/>: the site's bot
    /// is withdrawn from the pad's hangar and a mission is recorded,
    /// <see cref="MissionPhase.Preparing"/> until <see cref="LaunchPreparationTicks"/> from now.
    /// <see cref="Mission.Destination"/> stays the pad's hold, where the yield lands; the bot comes
    /// home to the hangar it left, found from the pad (<c>StorageMath.HangarOf</c>). The bots
    /// leave the hangar at the launch and not at departure, because they are aboard the craft
    /// while it prepares: a bot left in the hangar for ten seconds could be taken by another pad's
    /// launch, and the craft would leave without it. Public, like the other command
    /// methods, for the kernel suite; everything else goes through <see cref="Execute"/>.
    /// <para>
    /// It takes <b>free stock only</b> (<see cref="StorageMath.Free"/>), as commissioning does: nothing
    /// calls out of a hangar, so in play that is every bot in it.
    /// </para>
    /// <para>
    /// <paramref name="bots"/> is the crew: the site's <c>requires</c> is taken that many times, in
    /// one withdrawal per item after every check, and the manifest records each item once with the
    /// total. The manifest is the crew's one record; the work (<c>Resolver.WorkOf</c>), the room held
    /// for the return and a cancel all read it, so none keeps a second count.
    /// </para>
    /// <para>
    /// The field's seed is drawn after every check, with the other writes: a refused launch that had drawn would change
    /// the next trip's field while the player was told nothing happened. A cancelled launch has used its number, and
    /// putting it back would hand the player the same field again for the price of a cancel.
    /// </para>
    /// </summary>
    internal MissionId Launch(
        ExecutorId dock, StratumId site, int bots = 1, IReadOnlyList<ProgramId>? programs = null, IReadOnlyList<int>? bays = null)
    {
        var (pad, hangar, stratum, crew) = RequireLaunchable(dock, site, bots);
        var flown = RequirePrograms(stratum, bots, programs);
        var from = RequireBays(pad, stratum, bots, bays);
        var aboard = FreeBots(hangar, crew);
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
    /// Requirements of one item are summed before they are compared, so a site that lists an item
    /// twice is refused for the total rather than launched with half of it withdrawn. The sums are
    /// the crew's: the site's <c>requires</c> times <paramref name="bots"/>, which is what the
    /// launch withdraws and the manifest records, so the shortage named is for the whole crew.
    /// </para>
    /// <para>
    /// The count is checked before the stock, so a crew no pad could carry is told the limit and
    /// not sent to find bots it could never launch. The limit is the least of the site's
    /// <c>botLimit</c> and the pad's <c>craftBays</c> (a dock that never authored bays has one), and
    /// exactly one at a site that requires no bot, where a second bay would carry nothing. A limit
    /// of one is worded as one ("can send only 1 bot"), because "1 to 1 bots" reads as a typo.
    /// </para>
    /// </summary>
    private (FacilityInstance Pad, StorageId Hangar, StratumDefinition Site, IReadOnlyList<ItemAmount> Crew) RequireLaunchable(
        ExecutorId dock, StratumId site, int bots)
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

        // A site the story has not reached yet is closed whatever else holds, so it is said before
        // the pad, the crew or the hold are asked about. StoryLock is the one question, and the
        // launch holoscreen asks it too, so the screen and the kernel cannot disagree.
        if (StoryLock.ClosedBy(stratum, State.StoryLocks, State.StoryFlags) is not null)
        {
            throw new ArgumentException($"{stratum.Label} is closed until the story reaches it.");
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
        if (bots < 1 || bots > most)
        {
            throw new ArgumentException(most == 1
                ? $"'{name}' can send only 1 bot to {stratum.Label}."
                : $"'{name}' can send 1 to {most} bots to {stratum.Label}.");
        }

        // GroupBy keeps first-seen order, so the shortage named is still the first one listed.
        var needs = stratum.Requires.GroupBy(
            r => r.Item, (item, amounts) => new ItemAmount(item, amounts.Sum(a => a.Quantity) * bots)).ToList();

        foreach (var need in needs)
        {
            var free = Free(hangar, need.Item);
            if (free < need.Quantity)
            {
                var label = Catalog.Item(need.Item)?.Label ?? need.Item.Value;
                var definition = Catalog.Item(need.Item)!;
                var hangarName = _storage.Find(hangar) is { } storage ? WorldState.NameOf(Catalog, storage) : hangar.Value;
                throw new ArgumentException(
                    $"'{hangarName}' has {ItemQuantity.Format(definition, free)} {label} free to send; the site needs {ItemQuantity.Format(definition, need.Quantity)}.");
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

        return (pad, hangar, stratum, needs);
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
    /// The program each bay flies, in bay order (mining bot programs spec, Decision 7), checked before anything changes.
    /// At a rock field crewed by a bot: none named gives every bay its type's launch program, and names given must be one
    /// per bot, each an existing program for that bot. A site that is no field takes none, because nothing there reads
    /// them. The programs are the records as they stand now, and immutable, so the mission's copy is the program
    /// launched whatever is done to it after.
    /// </summary>
    private IReadOnlyList<FacilityProgram> RequirePrograms(StratumDefinition site, int bots, IReadOnlyList<ProgramId>? named)
    {
        var bot = site.Requires.Select(r => Catalog.Item(r.Item)).FirstOrDefault(i => i is { Bot: true });
        if (site.Field is null || bot is null)
        {
            return named is { Count: > 0 }
                ? throw new ArgumentException($"The bots sent to {site.Label} run no program.")
                : Array.Empty<FacilityProgram>();
        }

        if (named is not { Count: > 0 })
        {
            var launch = State.LaunchProgramOf(Catalog, bot.Id) is { } id ? State.ProgramOf(Catalog, id) : null;
            return launch is null
                ? throw new ArgumentException($"{bot.Label} has no program to fly at {site.Label}.")
                : Enumerable.Repeat(launch, bots).ToList();
        }

        if (named.Count != bots)
        {
            throw new ArgumentException($"{bots} bots go to {site.Label}, and {named.Count} programs were named for them.");
        }

        var flown = new List<FacilityProgram>();
        foreach (var id in named)
        {
            var program = State.ProgramOf(Catalog, id) ?? throw new ArgumentException($"There is no program '{id}'.");
            if (program.For != ProgramFor.OfBot(bot.Id))
            {
                throw new ArgumentException(NotFor(program, bot));
            }

            flown.Add(program);
        }

        return flown;
    }

    /// <summary>
    /// Calls a launch back: the bots go back into the pad's hangar, the mission becomes
    /// <see cref="MissionPhase.Cancelled"/> and stays in the ledger. Only while the craft is still
    /// <see cref="MissionPhase.Preparing"/>, because that is the one phase in which nothing has left
    /// the pad (spec D13); once it has flown, the bots are away and a call-back would have to
    /// invent a flight home. Public, like the other command methods, for the kernel suite.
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

        Disembark(cancelled, hangar);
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
        if (_storage.HangarOf(mission) is not { } hangar || !_storage.Fits(hangar, _storage.ReturnedBots(mission)))
        {
            var pad = _facilitiesById[mission.Dock];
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
    /// Lands a docked craft's cargo, each part at its own destination: the bots that went out
    /// (<see cref="StorageMath.ReturnedBots"/>) in the pad's hangar, and what the site yields
    /// (<see cref="StorageMath.ReturnedYield"/>) in the pad's hold, <b>both or neither</b>. Each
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
    /// </summary>
    private void Unload(Mission mission)
    {
        var bots = _storage.ReturnedBots(mission);
        var yield = _storage.ReturnedYield(mission);
        var hangar = _storage.HangarOf(mission);

        var botsFit = bots.Count == 0 || (hangar is { } h && _storage.Fits(h, bots));
        if (!botsFit || !_storage.Fits(mission.Destination, yield))
        {
            return;
        }

        foreach (var landed in bots)
        {
            _storage.Deposit(hangar!.Value, landed.Item, landed.Quantity);
        }

        if (hangar is { } home)
        {
            Disembark(mission, home);
        }

        foreach (var landed in yield)
        {
            _storage.Deposit(mission.Destination, landed.Item, landed.Quantity);
        }

        mission.Phase = MissionPhase.Delivered;
        Emit(EventCategory.Logistics, EventCode.ExpeditionReturned, mission.Dock.Value,
            new Dictionary<string, long> { ["mission"] = mission.Id.Value });
    }
}
