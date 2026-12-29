using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// Builds a <see cref="WorldSnapshot"/> from the state and the catalog. Split out of the engine
/// (R2.2) so that what the snapshot may read is decided by its constructor rather than by
/// discipline: it is handed the catalog, the state, the <see cref="Resolver"/>, the
/// <see cref="StorageMath"/>, the <see cref="Needs"/>, the <see cref="Bookings"/> and the <see cref="CoreUse"/>, and nothing else. The engine's per-tick scratch (the power grants,
/// the starved flag, the reserved power) is out of its reach, so a reading on the shell can never
/// depend on how far through a tick the snapshot was taken, and
/// <c>EveryValueTheSnapshotShows_ComesFromTheCatalogAndTheState</c> stays true by construction.
/// <para>
/// Lists are built in declaration order, never dictionary order, so two snapshots of one world are
/// equal item for item.
/// </para>
/// </summary>
internal sealed class SnapshotBuilder
{
    private readonly ContentCatalog _catalog;
    private readonly WorldState _state;
    private readonly Resolver _resolve;
    private readonly StorageMath _storage;
    private readonly Needs _needs;
    private readonly Bookings _bookings;
    private readonly CoreUse _cores;

    /// <summary>
    /// Each item's capacity summed over every storage aboard. Computed once: capacity is the
    /// catalog's item ceiling through each storage's archetype, and neither changes during a run.
    /// </summary>
    private readonly Dictionary<ItemId, long> _holdCapacity = new();

    public SnapshotBuilder(ContentCatalog catalog, WorldState state, Resolver resolve, StorageMath storage, Needs needs, Bookings bookings, CoreUse cores)
    {
        _catalog = catalog;
        _state = state;
        _resolve = resolve;
        _storage = storage;
        _needs = needs;
        _bookings = bookings;
        _cores = cores;

        foreach (var item in catalog.Items)
        {
            _holdCapacity[item.Id] = 0;
        }

        foreach (var storageInstance in state.Vessel.Storages)
        {
            foreach (var item in catalog.Items)
            {
                _holdCapacity[item.Id] += storage.CapacityOf(storageInstance, item);
            }
        }
    }

    /// <summary>
    /// The world as it stands, with <paramref name="lastDelta"/> as each item's change over the last
    /// tick. The delta is passed in rather than read because it is the one figure here that is not
    /// in the state: the engine measures it across a tick, and a builder that could read the
    /// engine's fields to find it could read the rest of its scratch as well. <paramref name="deliveries"/>
    /// is passed in too: what an order sending goods to a slot reads (<c>SimulationEngine.DeliveryReadings</c>)
    /// is the engine's own next call, decided and not made, and what help it can expect, which this builder cannot work out. So are
    /// <paramref name="rooms"/>, what each empty room's program comes to in that call, and <paramref name="help"/>, what
    /// each room that lacks material can expect (<see cref="RoomHelp.OfRooms"/>).
    /// </summary>
    public WorldSnapshot Build(
        IReadOnlyDictionary<ItemId, long> lastDelta,
        IReadOnlyDictionary<OrderId, (bool Delivering, HelpReading? Help)> deliveries,
        IReadOnlyDictionary<ExecutorId, RoomReading> rooms,
        IReadOnlyDictionary<ExecutorId, HelpReading> help)
    {
        // Built from the definition's ordering rather than dictionary ordering, so the lists
        // are stable across runs.
        var resources = new List<ResourceStock>(_catalog.Items.Count);
        foreach (var item in _catalog.Items)
        {
            resources.Add(new ResourceStock(
                item.Id, _storage.TotalOf(item.Id), _holdCapacity[item.Id], lastDelta[item.Id]));
        }

        var handout = _bookings.Walk();
        var setAside = SetAside(handout);
        var storages = new List<StorageState>(_state.Vessel.Storages.Count);
        foreach (var storage in _state.Vessel.Storages)
        {
            var contents = new List<ItemStock>(_catalog.Items.Count);
            foreach (var item in _catalog.Items)
            {
                contents.Add(new ItemStock(
                    item.Id,
                    _storage.Available(storage.Id, item.Id),
                    _storage.CapacityOf(storage, item),
                    setAside.GetValueOrDefault((storage.Id, item.Id))));
            }

            storages.Add(new StorageState(
                storage.Id,
                WorldState.NameOf(_catalog, storage),
                _storage.FillPermille(storage.Id),
                contents));
        }

        var computer = _cores.Read();
        var firsts = RoomList.Of(_state);
        var executors = new List<ExecutorState>(_state.Vessel.Facilities.Count);
        foreach (var executor in _state.Vessel.Facilities)
        {
            executors.Add(new ExecutorState(
                executor.Id,
                executor.Archetype,
                WorldState.NameOf(_catalog, executor),
                _resolve.Archetype(executor).Type,
                executor.LocalStorage,
                executor.Built,
                executor.Status,
                executor.Configured,
                executor.Current,
                executor.PowerDrawLastTick,
                RunTicksRemaining(executor),
                RunTicksTotal(executor),
                executor.SwitchOverRemaining,
                executor.BlockReason,
                Reading(executor.Utilization),
                _resolve.CurrentOf(executor) is { RunActive: true } running
                    ? JobRecipe.Made(_catalog, running)
                    : null,
                executor.SwitchTarget is { } target && executor.SwitchOverRemaining > 0 && _state.Tasks.Task(target) is { } loading
                    ? JobRecipe.SetupOf(loading.Job)
                    : null,
                _resolve.SwitchOverTicks(executor))
            {
                Hangar = executor.Hangar,
                Run = _resolve.RunOrNone(executor),
                Program = executor.Program,
                Cores = computer is null ? null : _cores.Of(executor),
                Space = SpaceOf(executor),
                Room = RoomOf(executor, firsts, rooms.GetValueOrDefault(executor.Id), help.GetValueOrDefault(executor.Id)),
            });
        }

        var transports = new List<TransportExecutorState>(_state.Vessel.Transports.Count);
        foreach (var hauler in _state.Vessel.Transports)
        {
            transports.Add(new TransportExecutorState(
                hauler.Id,
                WorldState.NameOf(_catalog, hauler),
                hauler.From,
                hauler.To,
                hauler.Built,
                hauler.Status,
                hauler.Current,
                Cargo(hauler),
                _resolve.Throughput(hauler),
                hauler.LengthTicks,
                _resolve.Capacity(hauler),
                FillPermille(hauler),
                hauler.LoadedLastTick,
                hauler.DeliveredLastTick,
                hauler.PowerDrawLastTick,
                hauler.BlockReason,
                Parcels(hauler)));
        }

        var sinks = new List<PowerSinkState>();
        foreach (var sink in _resolve.Sinks())
        {
            sinks.Add(new PowerSinkState(sink.Id.Value, sink.Label, sink.PowerDraw));
        }

        var tasks = new List<TaskInstanceState>(_state.Tasks.All.Count);
        foreach (var task in _state.Tasks.All)
        {
            tasks.Add(new TaskInstanceState(
                task.Id,
                task.ExecutorId,
                task.Script.Action,
                task.State,
                task.LastReason,
                task.PostponedAtTick,
                task.LotsDone,
                task.MovedQuantity,
                task.LoadedQuantity,
                task.EnqueuedAtTick,
                task.FirstStartedAtTick,
                task.CompletedAtTick)
            {
                Purpose = task.Purpose,
                ForOrder = task.ForOrder,
            });
        }

        var alerts = _state.Alerts.Alerts
            .Select(a => new AlertState(
                a.Id, a.Severity, a.Code, a.SubjectId, a.RaisedAtTick, a.RootCause, a.RelatedSubjectId,
                a.Acknowledged, a.Pinned))
            .ToList();

        return new WorldSnapshot(
            _state.Clock.Tick,
            resources,
            storages,
            new EnergyState(
                _state.Vessel.Energy.Capacity,
                _state.Vessel.Energy.DrawLastTick,
                _state.Vessel.Energy.Capacity - _state.Vessel.Energy.DrawLastTick,
                _state.Vessel.Energy.CapHits,
                _state.Vessel.Energy.StarvedTicks),
            executors,
            transports,
            sinks,
            tasks,
            _state.Journal.Events.ToList(),
            _state.Journal.TotalEmitted,
            InProcess(),
            alerts,
            _state.Missions.Missions.Select(Reading).ToList(),
            _state.StoryLocks,
            _state.StoryFlags.ToList())
        {
            PreparationMaterial = _state.Vessel.Preparation?.Material,
            Computer = computer,
            Location = SiteLocation.Of(_state, _catalog),
            Orders = Orders(deliveries),
            Programs = _state.AllPrograms(_catalog).Where(p => IsOpen(p.For)).ToList(),
            NewBotPrograms = NewBotPrograms(),
            Bots = _state.Bots.Bots.Select(Reading).ToList(),
            UnlockedRecipes = _catalog.Schematics.All.Select(r => r.Id).Where(_state.Progress.UnlockedSchematics.Contains).ToList(),
            Hold = _state.Vessel.Hold,
            Scrap = _catalog.Scrap,
            Needs = _needs.All(handout),
            Booked = handout.Tasks
                .SelectMany(t => t.Inputs.Where(i => i.Quantity > 0)
                    .Select(i => new BookedReading(i.Item, i.Quantity, t.Room, t.Recipe.Id, t.Order?.Id)))
                .ToList(),
            Lacked = handout.Tasks
                .SelectMany(t => t.Recipe.Inputs.Where(i => t.Lacks(i.Item) > 0)
                    .Select(i => new LackedReading(i.Item, t.Lacks(i.Item), t.Room, t.Recipe.Id, t.Order?.Id)))
                .ToList(),
        };
    }

    /// <summary>
    /// One mission as the shell sees it. <b>A rock field's work and run are left out until the craft is there</b> (seeded
    /// rock field spec, Decision 9), and for good on a trip called back before it left: a launch can be cancelled while it
    /// prepares, so anything told of the field then, its length included, could be cancelled and drawn again until a rich
    /// one came. They are withheld here and not hidden by each view, because the view that forgot would give the field
    /// away. A timed site is known before anyone goes there, so its work is always told.
    /// </summary>
    private MissionState Reading(Mission mission)
    {
        var seen = _catalog.Stratum(mission.Target)?.Field is null || MissionPhases.HasArrived(mission.Phase);
        return new MissionState(
            mission.Id, mission.Target, mission.Dock, mission.Kind, mission.Phase, mission.DepartedAtTick,
            mission.Phase is MissionPhase.Preparing or MissionPhase.Outbound or MissionPhase.Working
                or MissionPhase.Inbound
                ? mission.ArrivesAtTick
                : null,
            mission.Manifest.ToList(), mission.Bays.ToList(), mission.Destination,
            seen ? _resolve.WorkOf(mission) : null, seen ? _resolve.RunOf(mission) : null,
            mission.Crew.ToList(), mission.FieldSeed)
        {
            Bots = mission.Bots.ToList(),
            Builds = mission.Builds.ToList(),
            Names = mission.Names.ToList(),
            DockedAtTick = MissionPhases.HasDocked(mission.Phase) ? mission.ArrivesAtTick : null,
        };
    }

    private BotState Reading(Bot bot) => new(
        bot.Id, bot.Build, bot.Serial, bot.Name, bot.Program, bot.Hangar, bot.Mission, BotReading.PurposeOf(_catalog, bot.Build))
    {
        Factory = bot.Factory,
        RefitOrder = _state.RefitOf(bot)?.Id,
    };

    /// <summary>
    /// The program a new bot of each purpose with any program starts on, resolved (<see cref="WorldState.NewBotProgramOf"/>),
    /// in the catalog's order. Work the story keeps back is left out, as its programs are of <see cref="WorldSnapshot.Programs"/>: a list
    /// that held it would leave every screen to remember the lock for itself.
    /// </summary>
    private IReadOnlyDictionary<PurposeId, ProgramId> NewBotPrograms()
    {
        var starts = new Dictionary<PurposeId, ProgramId>();
        foreach (var purpose in _catalog.Purposes)
        {
            if (IsOpen(ProgramFor.OfPurpose(purpose.Id)) && _state.NewBotProgramOf(_catalog, purpose.Id) is { } id)
            {
                starts[purpose.Id] = id;
            }
        }

        return starts;
    }

    private bool IsOpen(ProgramFor program) => StoryLock.ClosedBy(program, _catalog, _state.StoryLocks, _state.StoryFlags) is null;

    /// <summary>
    /// What every unfinished call and delivery has still to load, per storage and item: the stock set
    /// aside for them (<see cref="StorageMath.SetAside"/>), summed in one pass over the tasks rather
    /// than one pass per storage and item.
    /// </summary>
    private Dictionary<(StorageId, ItemId), long> SetAside(Handout handout)
    {
        var aside = new Dictionary<(StorageId, ItemId), long>();
        foreach (var task in _state.Tasks.All)
        {
            if (!task.IsFinished
                && task.Purpose is HaulPurpose.Call or HaulPurpose.Delivery
                && task.Script.Action is Transfer { Quantity: { } quantity } transfer)
            {
                var key = (transfer.From, transfer.Item);
                aside[key] = aside.GetValueOrDefault(key) + Math.Max(0, quantity - task.LoadedQuantity);
            }
        }

        foreach (var task in handout.Tasks)
        {
            foreach (var input in task.Inputs)
            {
                var key = (_state.Vessel.Hold, input.Item);
                aside[key] = aside.GetValueOrDefault(key) + input.Quantity;
            }
        }

        return aside;
    }

    /// <summary>
    /// A room's program, batch size and wait, as the tick left them, and the job it is on: its batch's
    /// while it has one, else its first job by rank, which for a reactor is a stock order's and only once its
    /// program has come to it: before that it works for every order, and a job shown would say it did not.
    /// Null for anything that is not a room.
    /// <para>
    /// A reactor whose source landed after it was asked is the one exception to "as the tick left them": it reads what
    /// its call will leave it (<see cref="RoomReading.OnceCalled"/>).
    /// </para>
    /// </summary>
    private RoomState? RoomOf(
        FacilityInstance facility, Dictionary<ExecutorId, RoomList.First> firsts, RoomReading? reading,
        HelpReading? help)
    {
        if (!EngineOrderWorld.IsRoom(_resolve.Archetype(facility)))
        {
            return null;
        }

        var decision = reading?.Decision;
        var job = facility.Batch?.Job
            ?? (decision is null ? firsts.GetValueOrDefault(facility.Id).Job?.Id : decision.Ordered?.Id);
        var recipe = job is { } on && _state.Tasks.Task(on) is { } task ? JobRecipe.Of(_catalog, task.Job) : decision?.Recipe;
        var inHand = _resolve.CurrentOf(facility)?.RunLots ?? 0;
        var found = reading?.OnceCalled;
        return new RoomState(
            facility.Program ?? throw new InvalidOperationException($"Room '{facility.Id}' runs no program."),
            found ?? facility.Wait, found is null ? facility.Missing : null,
            found is null && facility.SomebodyIsMakingIt, job)
        {
            PendingScrap = facility.PendingScrap,
            Lots = facility.Batch?.Lots ?? 0,
            Made = facility.Batch is { } batch ? batch.StartedLots - inHand : 0,
            Recipe = recipe?.Id,
            Product = recipe?.Output.Item ?? decision?.Product,
            Standing = facility.Standing.Count == 0 ? Array.Empty<ProgramTask>() : facility.Standing.ToList(),
            Help = help,
            ForCores = facility.Wait == RoomWait.NoCores ? _cores.WaitOf(facility) : null,
            AnyOf = facility.Wait == RoomWait.MissingMaterial && decision is { Unmet: { Count: > 0 } unmet }
                ? unmet.Select(u => u.Item).ToList()
                : Array.Empty<ItemId>(),
        };
    }

    /// <summary>
    /// Every order the book keeps, in placing order, with its place in the rank, its jobs, and for one
    /// sending goods to a slot whether they are moving and whether help is coming.
    /// </summary>
    private IReadOnlyList<OrderReading> Orders(IReadOnlyDictionary<OrderId, (bool Delivering, HelpReading? Help)> deliveries)
    {
        var readings = new List<OrderReading>(_state.Orders.All.Count);
        foreach (var order in _state.Orders.All)
        {
            var jobs = new List<JobState>(order.Jobs.Count);
            foreach (var id in order.Jobs)
            {
                if (_state.Tasks.Task(id) is { } job)
                {
                    jobs.Add(new JobState(id, JobRecipe.SetupOf(job.Job), job.ExecutorId, job.Lots ?? 0, job.LotsDone, job.Job));
                }
            }

            var place = order.IsFinished ? -1 : IndexIn(_state.Orders.Ranked, order);
            var delivery = deliveries.GetValueOrDefault(order.Id);
            readings.Add(new OrderReading(
                order.Id, order.Goal, order.Destination, order.AssemblyTarget, place, order.State, order.Held,
                order.Delivered, jobs)
            {
                Delivering = delivery.Delivering,
                Help = delivery.Help,
                BotAway = _state.BotAwayFor(order)?.Id,
            });
        }

        return readings;

        static int IndexIn(IReadOnlyList<Order> ranked, Order order)
        {
            for (var i = 0; i < ranked.Count; i++)
            {
                if (ranked[i] == order)
                {
                    return i;
                }
            }

            return -1;
        }
    }

    /// <summary>
    /// A slot's space as the state holds it, except that a bare slot reads the price the next start
    /// would fix, <c>Prices[Started]</c>, since it has none of its own yet. With every price taken
    /// there is none to quote, and it reads zero; the command refuses that start in words.
    /// </summary>
    private SpaceReading SpaceOf(FacilityInstance facility)
    {
        var space = facility.Space;
        if (space.State == SpaceState.Ready && space.Price == 0 && space.Fitted == 0)
        {
            return SpaceReading.ReadySpace;
        }

        var price = space.Price;
        if (space.State == SpaceState.Bare)
        {
            price = _state.Vessel.Preparation is { } preparation && preparation.Started < preparation.Prices.Count
                ? preparation.Prices[preparation.Started]
                : 0;
        }

        return new SpaceReading(space.State, price, space.Fitted, _storage.Owed(facility));
    }

    private static UtilizationReading Reading(UtilizationWindow window) =>
        new(
            window.Measured,
            window.Total(UtilizationCategory.Working),
            window.Total(UtilizationCategory.Idle),
            window.Total(UtilizationCategory.WaitingForDelivery),
            window.Total(UtilizationCategory.MissingMaterial),
            window.Total(UtilizationCategory.StorageFull),
            window.Total(UtilizationCategory.Throttled),
            window.Total(UtilizationCategory.SwitchingOver),
            window.Total(UtilizationCategory.Held));

    /// <summary>
    /// Material tied up in unfinished work, one entry per catalog item in catalog order, including
    /// items nothing holds, so a reader gets a stable set of rows.
    /// <para>
    /// A run's inputs are read from its schematic rather than recorded when withdrawn, because the
    /// run consumes exactly those and nothing else: <c>RunActive</c> is true from the withdrawal
    /// to the deposit, held deposits included, which is precisely the span the material is in
    /// neither storage.
    /// </para>
    /// </summary>
    private IReadOnlyList<ItemInProcess> InProcess()
    {
        var inRuns = new Dictionary<ItemId, long>();
        foreach (var task in _state.Tasks.All)
        {
            if (!task.IsJob || !task.RunActive)
            {
                continue;
            }

            foreach (var input in JobRecipe.Of(_catalog, task.Job).Inputs)
            {
                inRuns[input.Item] = inRuns.GetValueOrDefault(input.Item) + task.RunLots * input.Quantity;
            }

            if (JobRecipe.Bot(task.Job) is { } bot)
            {
                inRuns[bot] = inRuns.GetValueOrDefault(bot) + Units.MilliPerUnit;
            }
        }

        var onBelts = new Dictionary<ItemId, long>();
        foreach (var line in _state.Vessel.Transports)
        {
            foreach (var slot in line.Belt)
            {
                if (slot is not null)
                {
                    onBelts[slot.Item] = onBelts.GetValueOrDefault(slot.Item) + slot.Quantity;
                }
            }
        }

        var items = new List<ItemInProcess>(_catalog.Items.Count);
        foreach (var item in _catalog.Items)
        {
            items.Add(new ItemInProcess(
                item.Id, inRuns.GetValueOrDefault(item.Id), onBelts.GetValueOrDefault(item.Id)));
        }

        return items;
    }

    /// <summary>
    /// Ticks left on the run in progress, derived from the ticks already worked rather than stored
    /// separately. One source of truth: a stored countdown and a count of ticks worked would
    /// drift apart the first time a run was postponed.
    /// </summary>
    private long RunTicksRemaining(FacilityInstance executor)
    {
        return _resolve.CurrentOf(executor) is { RunActive: true } task ? Math.Max(0, RunTicksTotal(executor) - task.TicksDoneThisRun) : 0;
    }

    /// <summary>
    /// Ticks a whole run costs, derived the same way and for the same reason. Neither the
    /// schematic's energy nor the facility's run can change while a run is in progress, so
    /// this is fixed from the moment the run starts without needing a field to hold it — and a
    /// postponement, which does no work, cannot move it.
    /// </summary>
    private long RunTicksTotal(FacilityInstance executor)
    {
        if (_resolve.CurrentOf(executor) is not { RunActive: true } task)
        {
            return 0;
        }

        return _resolve.Shape(executor, task.Job).TicksOf(task.RunLots);
    }

    /// <summary>
    /// How full the belt is, in permille of <see cref="Resolver.Capacity"/>. Quantities are summed
    /// across items rather than converted to volume, because throughput — the number capacity is
    /// built from — is itself a quantity a tick and not a volume a tick.
    /// </summary>
    private long FillPermille(TransportInstance line)
    {
        var capacity = _resolve.Capacity(line);
        return capacity <= 0 ? 0 : line.CargoQuantity * StorageArchetype.FullHold / capacity;
    }

    /// <summary>
    /// What is on the belt, one entry per item, in the order the items first appear travelling
    /// from the destination end back to the source. Aggregated because the view asks what a line
    /// is carrying, not which stretch of belt each parcel is on.
    /// </summary>
    private static IReadOnlyList<BeltCargo> Cargo(TransportInstance line)
    {
        var order = new List<ItemId>();
        var totals = new Dictionary<ItemId, long>();
        foreach (var slot in line.Belt)
        {
            if (slot is null)
            {
                continue;
            }

            if (!totals.ContainsKey(slot.Item))
            {
                order.Add(slot.Item);
                totals[slot.Item] = 0;
            }

            totals[slot.Item] += slot.Quantity;
        }

        var cargo = new List<BeltCargo>(order.Count);
        foreach (var item in order)
        {
            cargo.Add(new BeltCargo(item, totals[item]));
        }

        return cargo;
    }

    /// <summary>
    /// The belt's occupied slots, head first. Empty for an idle line, and shared as one empty list
    /// rather than allocated per line per tick, because most lines on a quiet vessel are idle.
    /// </summary>
    private static IReadOnlyList<BeltParcel> Parcels(TransportInstance line)
    {
        List<BeltParcel>? parcels = null;
        for (var position = 0; position < line.Belt.Count; position++)
        {
            if (line.Belt[position] is { } slot)
            {
                (parcels ??= new List<BeltParcel>()).Add(new BeltParcel(position, slot.Item, slot.Quantity));
            }
        }

        return parcels ?? (IReadOnlyList<BeltParcel>)Array.Empty<BeltParcel>();
    }
}
