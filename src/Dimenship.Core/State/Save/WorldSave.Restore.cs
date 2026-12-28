using Dimenship.Core.Content;
using Dimenship.Core.Content.Json;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.State.Save;

/// <summary>
/// The saved form as a world again: one method per part of the state, each handed the reader that reports what is missing
/// and the list every fault is added to, so one load names them all. What needs the catalog or the whole world is not
/// asked here but in the checks (<see cref="CheckDrift"/> and those beside it).
/// </summary>
public static partial class WorldSave
{
    private static WorldState? Restore(WorldStateDto dto, List<SaveError> errors)
    {
        var read = new SaveFields(errors);

        // The four branches nothing else can be rebuilt without. Each is named, so a save missing
        // two of them says which two.
        var clock = read.Branch(dto.Clock, "clock");
        var vesselDto = read.Branch(dto.Vessel, "vessel");
        var tasksDto = read.Branch(dto.Tasks, "tasks");
        var streams = read.Branch(dto.RandomStreams, "randomStreams");
        if (clock is null || vesselDto is null || tasksDto is null || streams is null)
        {
            return null;
        }

        var vessel = new VesselState
        {
            Hold = new StorageId(read.Text(vesselDto.Hold, "vessel.hold")),
            Energy = Budget(read.Branch(vesselDto.Energy, "vessel.energy"), "vessel.energy", read),
            Preparation = Restore(vesselDto.Preparation, "vessel.preparation", read),
            Computer = vesselDto.Computer is { } computer
                ? new ComputerInstance
                {
                    Model = new ComputerId(read.Text(computer.Model, "vessel.computer.model")),
                    SimulationOpen = read.Value(computer.SimulationOpen, "vessel.computer.simulationOpen"),
                    PowerDrawLastTick = read.Value(computer.PowerDrawLastTick, "vessel.computer.powerDrawLastTick"),
                }
                : null,
        };

        RestoreStorages(vesselDto, vessel, read);
        RestoreFacilities(vesselDto, vessel, read, errors);
        RestoreTransports(vesselDto, vessel, read, errors);
        RestoreReactors(vesselDto, vessel, read);
        foreach (var sink in read.List(vesselDto.Sinks, "vessel.sinks"))
        {
            vessel.Sinks.Add(new PowerSinkId(sink));
        }

        var tasks = RestoreTasks(tasksDto, read, errors);

        var progress = read.Branch(dto.Progress, "progress");
        var ordersDto = read.Branch(dto.Orders, "orders");
        var missionsDto = read.Branch(dto.Missions, "missions");
        var alertsDto = read.Branch(dto.Alerts, "alerts");
        var journalDto = read.Branch(dto.Journal, "journal");

        var state = new WorldState
        {
            ScenarioId = read.Text(dto.ScenarioId, "scenarioId"),
            Clock = new OperationalClock
            {
                Tick = read.Value(clock.Tick, "clock.tick"),
                AutoPauseOnCriticalAlert = read.Value(clock.AutoPauseOnCriticalAlert, "clock.autoPauseOnCriticalAlert"),
            },

            // Extended rather than rejected: domains are append-only, so a shorter array is an
            // older save and never a re-pointed one.
            Random = new RandomState { Streams = streams.ToArray() }
                .Extended(ScenarioSeeder.DefaultSeed),
            Vessel = vessel,
            Tasks = tasks,
            Progress = new ProgressLedger(),
            Orders = new OrderBook
            {
                NextOrderId = ordersDto is null ? 0 : read.Value(ordersDto.NextOrderId, "orders.nextOrderId"),
            },
            Missions = new MissionLedger
            {
                NextMissionId = missionsDto is null ? 0 : read.Value(missionsDto.NextMissionId, "missions.nextMissionId"),
            },
            Alerts = new AlertLedger
            {
                NextAlertId = alertsDto is null ? 0 : read.Value(alertsDto.NextAlertId, "alerts.nextAlertId"),
            },
            Journal = new JournalLedger
            {
                TotalEmitted = journalDto is null ? 0 : read.Value(journalDto.TotalEmitted, "journal.totalEmitted"),
            },
            Programs = new ProgramLedger
            {
                NextInstanceId = read.Value(dto.NextProgramInstanceId, "nextProgramInstanceId"),
            },
            StoryLocks = read.Value(dto.StoryLocks, "storyLocks"),
            StoryFlags = StoryFlags(dto.StoryFlags, read, errors),
        };

        RestorePrograms(dto.Programs, state, read, errors);
        RestoreNewBotPrograms(dto.NewBotPrograms, state, read, errors);
        RestoreProgress(progress, state, read);
        if (ordersDto is not null)
        {
            Restore(ordersDto, state, read, errors);
        }

        RestoreMissions(missionsDto, state, read, errors);
        RestoreBots(read.Branch(dto.Bots, "bots"), state, read, errors);
        RestoreAlerts(alertsDto, state, read);
        RestoreJournal(journalDto, state, read);

        return state;
    }

    /// <summary>
    /// Restores the orders, and reports every way the book and the tasks could disagree rather than
    /// mending one: a job that names no facility's job for an amount, one in a queue, or another
    /// order's job; a rank that is not exactly the unfinished orders once each; a batch for a job no
    /// order in that room has and that is not the batch's own (<see cref="IsForBatchAlone"/>), or holding material for
    /// more than its job has left; a haul naming an order or job that is gone, or riding no line; a
    /// production nothing names, which no tick would ever run or forget. (A job in no room that can run it needs the catalog, and is
    /// checked with the drift.) Any of them, loaded,
    /// would have a room call kits for work nobody ordered or an order wait on a job that cannot run.
    /// </summary>
    private static void Restore(OrdersDto dto, WorldState state, SaveFields read, List<SaveError> errors)
    {
        var orders = new List<Order>();
        var ids = new HashSet<OrderId>();
        var owners = new Dictionary<TaskId, OrderId>();
        var orderDtos = read.List(dto.Orders, "orders.orders");
        for (var i = 0; i < orderDtos.Count; i++)
        {
            var o = orderDtos[i];
            var at = $"orders.orders[{i}]";
            var order = new Order
            {
                Id = new OrderId(read.Value(o.Id, $"{at}.id")),
                Goal = new ItemAmount(
                    new ItemId(read.Text(o.GoalItem, $"{at}.goalItem")),
                    read.Value(o.GoalQuantity, $"{at}.goalQuantity")),
                Destination = o.Destination is null ? null : new StorageId(o.Destination),
                AssemblyTarget = o.AssemblyTarget is null ? null : new ExecutorId(o.AssemblyTarget),
                PlacedAtTick = read.Value(o.PlacedAtTick, $"{at}.placedAtTick"),
                Jobs = read.List(o.Jobs, $"{at}.jobs").Select(j => new TaskId(j)).ToList(),
                State = read.Enum<OrderState>(o.State, $"{at}.state"),
                Held = read.Value(o.Held, $"{at}.held"),
                Delivered = read.Value(o.Delivered, $"{at}.delivered"),
            };

            if (!ids.Add(order.Id))
            {
                errors.Add(new SaveError($"{at}.id", $"order {order.Id} is saved twice."));
                continue;
            }

            if (o.GoalQuantity is not null && order.Goal.Quantity <= 0)
            {
                errors.Add(new SaveError($"{at}.goalQuantity", $"is {order.Goal.Quantity}; an order is for something."));
            }

            if (o.Delivered is not null && (order.Delivered < 0 || order.Delivered > order.Goal.Quantity))
            {
                errors.Add(new SaveError(
                    $"{at}.delivered", $"is {order.Delivered}, outside nothing to the goal of {order.Goal.Quantity}."));
            }

            if (order.Jobs.Count > 1)
            {
                errors.Add(new SaveError($"{at}.jobs", $"lists {order.Jobs.Count} jobs; an order is one job."));
            }

            foreach (var job in order.Jobs)
            {
                if (state.Tasks.Task(job) is not { IsJob: true } task || task.Lots is null)
                {
                    errors.Add(new SaveError($"{at}.jobs", $"job {job} names no facility's job for an amount."));
                }
                else if (state.Tasks.Retired.Contains(job))
                {
                    // Never retired, which would let the window forget a job while its order reads it.
                    errors.Add(new SaveError(
                        $"{at}.jobs", $"job {job} is in the retired window; a job is forgotten only with its order."));
                }
                else if (Queued(state, job) is { } queue)
                {
                    // In no queue: a room runs its jobs from its batch, and a job queued as well
                    // would be a second way to run it.
                    errors.Add(new SaveError($"{at}.jobs", $"job {job} is queued on '{queue}'; a job is in no queue."));
                }
                else if (!owners.TryAdd(job, order.Id))
                {
                    errors.Add(new SaveError($"{at}.jobs", $"job {job} is already a job of order {owners[job]}."));
                }
            }

            orders.Add(order);
        }

        var ranked = read.List(dto.Ranked, "orders.ranked").Select(r => new OrderId(r)).ToList();
        var active = orders.Where(o => !o.IsFinished).Select(o => o.Id).ToHashSet();
        if (ranked.Count != active.Count || ranked.Distinct().Count() != ranked.Count || !ranked.All(active.Contains))
        {
            errors.Add(new SaveError(
                "orders.ranked", "the rank must list every unfinished order once, and nothing else."));
            ranked.Clear();
        }

        state.Orders.Restore(orders, ranked);

        CheckBatches(state, errors);
        CheckOwnedWork(state, errors);
    }

    /// <summary>Every batch is for a job of its own room, and is for no more than that job has left to make.</summary>
    private static void CheckBatches(WorldState state, List<SaveError> errors)
    {
        for (var i = 0; i < state.Vessel.Facilities.Count; i++)
        {
            var facility = state.Vessel.Facilities[i];
            if (facility.Batch is not { } batch)
            {
                continue;
            }

            if (state.Tasks.Task(batch.Job) is not { } job || job.ExecutorId != facility.Id
                || (state.Orders.Owning(batch.Job) is null && !IsForBatchAlone(state, job, batch)))
            {
                errors.Add(new SaveError(
                    $"vessel.facilities[{i}].batch.job", $"job {batch.Job} is no order's job in '{facility.Id}'."));
                continue;
            }

            // What a room still holds material for, unstarted or in the run in hand, is at most what the job has
            // left (final fix wave, item 6): a call never takes more than that, and each finished run takes its
            // lots from both. More would be material called for goods nobody ordered.
            // The batch's lots alone are not the measure: they never shrink as runs finish, so a batch of three for
            // a job of three would read as too many once one run was done.
            var inHand = facility.Current == job.Id ? job.RunLots : 0;
            var holds = batch.Unstarted + inHand;
            var left = RoomList.LotsLeft(job);
            if (holds > left)
            {
                errors.Add(new SaveError(
                    $"vessel.facilities[{i}].batch.lots",
                    $"holds material for {holds} of job {batch.Job} unstarted or in hand, and the job has {left} left to make."));
            }
        }
    }

    /// <summary>Every haul rides a line for an order or job that is there, and every production is somebody's to run.</summary>
    private static void CheckOwnedWork(WorldState state, List<SaveError> errors)
    {
        var batchJobs = state.Vessel.Facilities.Where(f => f.Batch is not null).Select(f => f.Batch!.Job).ToHashSet();
        for (var i = 0; i < state.Tasks.All.Count; i++)
        {
            var task = state.Tasks.All[i];

            // A haul rides a line (Decision 5): a haul on a facility or on nothing would never move, and
            // its cargo, set aside for a call or a delivery, would be held for ever (final fix wave, item 6).
            if (task.Purpose != HaulPurpose.None && state.Vessel.Transports.All(t => t.Id != task.ExecutorId))
            {
                errors.Add(new SaveError(
                    $"tasks.tasks[{i}].executor", $"is '{task.ExecutorId}', and a {task.Purpose} haul rides a line."));
            }

            if (task.ForOrder is { } forOrder && state.Orders.Find(forOrder) is null)
            {
                errors.Add(new SaveError($"tasks.tasks[{i}].forOrder", $"names no order {forOrder}."));
            }

            if (task.ForJob is { } forJob && state.Orders.Owning(forJob) is null && !batchJobs.Contains(forJob))
            {
                errors.Add(new SaveError($"tasks.tasks[{i}].forJob", $"names no order's job {forJob}."));
            }

            // Its goods would be counted as coming and never come.
            if (task.RunActive && state.Vessel.Facilities.All(f => f.Id != task.ExecutorId || f.Current != task.Id))
            {
                errors.Add(new SaveError($"tasks.tasks[{i}].runLots", $"is {task.RunLots}, and no facility is on job {task.Id}."));
            }

            if (task.IsJob && state.Orders.Owning(task.Id) is null && !batchJobs.Contains(task.Id)
                && !state.Tasks.Retired.Contains(task.Id) && Queued(state, task.Id) is null)
            {
                errors.Add(new SaveError(
                    $"tasks.tasks[{i}]", $"job {task.Id} is no order's, no batch's and in no queue, so nothing would ever run it."));
            }
        }
    }

    /// <summary>
    /// Whether a job is one a room's program made for this batch alone: a
    /// production of exactly the lots called for, in no queue and not finished with. One of another amount could
    /// never end with its batch, and would be forgotten with some still to make. That its room can run it
    /// needs the catalog, and is checked with the drift.
    /// </summary>
    private static bool IsForBatchAlone(WorldState state, TaskInstance job, Batch batch) =>
        job.Script.Action is Produce { Lots: { } lots } && lots == batch.Lots
        && !state.Tasks.Retired.Contains(job.Id) && Queued(state, job.Id) is null;

    /// <summary>
    /// A program read back from its saved form, or null when its rules cannot be read (each fault reported at its
    /// path). A bot's program names its purpose, whose id is lower case; a facility's names its type's enum name.
    /// </summary>
    private static Programs.FacilityProgram? ReadProgram(WrittenProgramDto dto, string at, SaveFields read, List<SaveError> errors)
    {
        var id = new ProgramId(read.Text(dto.Id, $"{at}.id"));
        var label = read.Text(dto.Label, $"{at}.label");
        var type = dto.For is { Length: > 0 } word && char.IsLower(word[0])
            ? Programs.ProgramFor.OfPurpose(new PurposeId(word))
            : Programs.ProgramFor.Of(read.Enum<FacilityType>(dto.For, $"{at}.for"));
        var rules = ProgramJson.Read(dto.Rules, (where, message) => errors.Add(new SaveError($"{at}.{where}", message)));
        return new Programs.FacilityProgram(id, label, type, rules ?? Array.Empty<Programs.ProgramRule>());
    }

    /// <summary>
    /// The player's programs, in the order written. An id that is not the player's, or is one the counter has still
    /// to give, would be answered for by the catalog's program or given to the next one written as well, so each is
    /// reported. Whether the rules can run needs the catalog, and is checked with the drift.
    /// </summary>
    private static void RestorePrograms(
        IReadOnlyList<WrittenProgramDto>? saved, WorldState state, SaveFields read, List<SaveError> errors)
    {
        var programs = read.List(saved, "programs");
        for (var i = 0; i < programs.Count; i++)
        {
            var at = $"programs[{i}]";
            var program = ReadProgram(programs[i], at, read, errors)!;
            var (id, label, type) = (program.Id, program.Label, program.For);
            if (programs[i].Id is not null
                && (!id.IsWritten
                    || !long.TryParse(id.Value[ProgramId.WrittenPrefix.Length..], System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out var number)
                    || number < 1 || number > state.Programs.NextInstanceId
                    || state.Programs.Written.Any(p => p.Id == id)))
            {
                errors.Add(new SaveError($"{at}.id", $"is '{id}', which is no id of its own this campaign gave a program."));
                continue;
            }

            if (programs[i].Label is not null
                && Programs.ProgramCheck.NameFault(label, state.Programs.Written.Where(p => p.For == type).Select(p => p.Label)) is { } fault)
            {
                errors.Add(new SaveError($"{at}.label", fault));
            }

            state.Programs.Write(program);
        }
    }

    /// <summary>
    /// The new bots' programs the player set (version 10, and named for launches until 16). Whether each purpose and program exists, and fit each other, needs
    /// the catalog and the programs, and is checked with the drift; a purpose named twice is reported here.
    /// </summary>
    private static void RestoreNewBotPrograms(
        IReadOnlyList<NewBotProgramDto>? saved, WorldState state, SaveFields read, List<SaveError> errors)
    {
        var pairs = read.List(saved, "newBotPrograms");
        for (var i = 0; i < pairs.Count; i++)
        {
            var at = $"newBotPrograms[{i}]";
            var purpose = new PurposeId(read.Text(pairs[i].Purpose, $"{at}.purpose"));
            var program = new ProgramId(read.Text(pairs[i].Program, $"{at}.program"));
            if (!state.NewBotPrograms.TryAdd(purpose, program))
            {
                errors.Add(new SaveError($"{at}.purpose", $"'{purpose}' already has a program for its new bots."));
            }
        }
    }

    /// <summary>The executor whose queue holds a task, or null when none does.</summary>
    private static ExecutorId? Queued(WorldState state, TaskId task) =>
        state.Vessel.Facilities.FirstOrDefault(f => f.Queue.Contains(task))?.Id
        ?? state.Vessel.Transports.FirstOrDefault(t => t.Queue.Contains(task))?.Id;

    /// <summary>
    /// Reports a room no play could leave (room programs spec, Decisions 2, 4 and 9), by path, rather
    /// than loading it: a program's task of no batches or a second of one recipe, a batch
    /// with lots called for or started below nothing or more started than called for, scrap below
    /// nothing, a <c>missing</c> named beside a wait that is not missing material, missing material with
    /// nothing named, and <c>somebodyIsMakingIt</c> with nothing missing named. Each would have a room
    /// call, send home or say something the rules never could: a room that misses material always
    /// knows which (<c>SimulationEngine.StepRoom</c>), and every room steps by its program now. A field
    /// the save lacks is reported as missing already, and is not reported twice.
    /// </summary>
    private static void CheckRoom(FacilityInstance facility, FacilityDto saved, string at, List<SaveError> errors)
    {
        for (var i = 0; i < facility.Standing.Count; i++)
        {
            var task = facility.Standing[i];
            if (saved.ProgramTasks![i].Lots is not null && task.Lots < 1)
            {
                errors.Add(new SaveError($"{at}.programTasks[{i}].lots", $"is {task.Lots}; a task is to make something."));
            }

            if (facility.Standing.FindIndex(t => t.Recipe == task.Recipe) < i)
            {
                errors.Add(new SaveError($"{at}.programTasks[{i}]", $"is a second task to run '{task.Recipe}'; a program has one of a recipe."));
            }
        }

        if (facility.Batch is { } batch && saved.Batch is { } savedBatch)
        {
            if (savedBatch.Lots is not null && batch.Lots < 0)
            {
                errors.Add(new SaveError($"{at}.batch.lots", $"is {batch.Lots}; a batch is never for less than nothing."));
            }

            if (savedBatch.StartedLots is not null && savedBatch.Lots is not null && (batch.StartedLots < 0 || batch.StartedLots > batch.Lots))
            {
                errors.Add(new SaveError(
                    $"{at}.batch.startedLots", $"is {batch.StartedLots}; runs are started from the {batch.Lots} lots called for, and no fewer than none."));
            }
        }

        if (saved.PendingScrap is not null && facility.PendingScrap < 0)
        {
            errors.Add(new SaveError($"{at}.pendingScrap", $"is {facility.PendingScrap}; scrap is never below nothing."));
        }

        if (saved.Wait is not null && facility.Missing is { } missing && facility.Wait != RoomWait.MissingMaterial)
        {
            errors.Add(new SaveError(
                $"{at}.missing", $"names {missing.Item}, and the room's wait is {facility.Wait}, not missing material."));
        }

        if (saved.Wait is not null && facility.Wait == RoomWait.MissingMaterial && facility.Missing is null)
        {
            errors.Add(new SaveError(
                $"{at}.missing", "is not named, and the room's wait is missing material; a room that misses material names it."));
        }

        if (saved.Wait is not null && facility.SomebodyIsMakingIt
            && (facility.Wait != RoomWait.MissingMaterial || facility.Missing is null))
        {
            errors.Add(new SaveError(
                $"{at}.somebodyIsMakingIt", $"is true, and the room names nothing missing to be made (its wait is {facility.Wait})."));
        }
    }

    /// <summary>
    /// Puts saved cargo back onto a belt already sized from the line's length. A position the belt
    /// does not have is reported rather than dropped or clamped: it means a route was shortened in
    /// content while a save sat mid-haul, and both losing that cargo and piling it onto the last
    /// slot are a vessel silently changing how much material it owns across a load.
    /// </summary>
    private static void Restore(
        TransportInstance line, IReadOnlyList<BeltSlotDto>? slots, string path, List<SaveError> errors)
    {
        var read = new SaveFields(errors);
        var all = read.List(slots, path);
        for (var i = 0; i < all.Count; i++)
        {
            var slot = all[i];
            var at = $"{path}[{i}]";
            if (slot.Position is not { } position)
            {
                read.Value(slot.Position, $"{at}.position");
                continue;
            }

            if (position < 0 || position >= line.Belt.Count)
            {
                errors.Add(new SaveError(
                    path,
                    $"carries cargo at position {position} on a belt {line.Belt.Count} ticks long."));
                continue;
            }

            if (line.Belt[(int)position] is not null)
            {
                errors.Add(new SaveError(path, $"carries two loads at position {position}."));
                continue;
            }

            line.Belt[(int)position] = new BeltSlot
            {
                Task = new TaskId(read.Value(slot.Task, $"{at}.task")),
                Item = new ItemId(read.Text(slot.Item, $"{at}.item")),
                Quantity = read.Value(slot.Quantity, $"{at}.quantity"),
            };
        }
    }

    private static TaskAction? Restore(TaskActionDto? dto, string path, List<SaveError> errors)
    {
        // A run count or a transfer quantity is optional: absent is a standing order, which is a
        // value, not a gap.
        var read = new SaveFields(errors);
        switch (dto?.Kind)
        {
            case "produce":
                return new Produce(new SchematicId(read.Text(dto!.Schematic, $"{path}.action.schematic")), dto.Lots);
            case "transfer":
                return new Transfer(
                    new ItemId(read.Text(dto!.Item, $"{path}.action.item")),
                    dto.Quantity,
                    new StorageId(read.Text(dto.From, $"{path}.action.from")),
                    new StorageId(read.Text(dto.To, $"{path}.action.to")));
            case "assemble":
                return new Assemble(RestoreDesign(dto!.Design, $"{path}.action.design", read));
            case "refit":
                return new Refit(
                    new BotId(read.Value(dto!.Bot, $"{path}.action.bot")),
                    RestoreBuild(dto.FromBuild, $"{path}.action.fromBuild", read),
                    RestoreBuild(dto.ToBuild, $"{path}.action.toBuild", read));
            case null:
                errors.Add(new SaveError($"{path}.action", "is required."));
                return null;
            default:
                errors.Add(new SaveError($"{path}.action.kind", $"'{dto!.Kind}' is not a task action."));
                return null;
        }
    }

    private static void RestoreStorages(VesselDto vesselDto, VesselState vessel, SaveFields read)
    {
        var storages = read.List(vesselDto.Storages, "vessel.storages");
        for (var i = 0; i < storages.Count; i++)
        {
            var s = storages[i];
            var at = $"vessel.storages[{i}]";
            var storage = new StorageInstance
            {
                Id = new StorageId(read.Text(s.Id, $"{at}.id")),
                Archetype = new StorageArchetypeId(read.Text(s.Archetype, $"{at}.archetype")),
                NameOverride = s.NameOverride,
            };

            var stock = read.List(s.Stock, $"{at}.stock");
            for (var j = 0; j < stock.Count; j++)
            {
                storage.Stock.Add(new StoredItem(
                    new ItemId(read.Text(stock[j].Item, $"{at}.stock[{j}].item")),
                    read.Value(stock[j].Amount, $"{at}.stock[{j}].amount")));
            }

            vessel.Storages.Add(storage);
        }
    }

    private static void RestoreFacilities(VesselDto vesselDto, VesselState vessel, SaveFields read, List<SaveError> errors)
    {
        var facilities = read.List(vesselDto.Facilities, "vessel.facilities");
        for (var i = 0; i < facilities.Count; i++)
        {
            var f = facilities[i];
            var at = $"vessel.facilities[{i}]";
            var facility = new FacilityInstance
            {
                Id = new ExecutorId(read.Text(f.Id, $"{at}.id")),
                Archetype = new FacilityArchetypeId(read.Text(f.Archetype, $"{at}.archetype")),
                NameOverride = f.NameOverride,
                LocalStorage = new StorageId(read.Text(f.LocalStorage, $"{at}.localStorage")),
                Hangar = f.Hangar is { } hangar ? new StorageId(hangar) : null,
                Built = read.Value(f.Built, $"{at}.built"),
                Space = Restore(f.Space, $"{at}.space", read),
                Configured = f.Configured is null ? null : new SchematicId(f.Configured),
                SwitchOverRemaining = read.Value(f.SwitchOverRemaining, $"{at}.switchOverRemaining"),
                SwitchTarget = f.SwitchTarget is { } target ? new TaskId(target) : null,
                Current = f.Current is { } current ? new TaskId(current) : null,
                Status = read.Enum<ExecutorStatus>(f.Status, $"{at}.status"),
                BlockReason = read.OptionalEnum<PostponeReason>(f.BlockReason, $"{at}.blockReason"),
                PowerDrawLastTick = read.Value(f.PowerDrawLastTick, $"{at}.powerDrawLastTick"),
                Utilization = Restore(f.Utilization, $"{at}.utilization", read),
                Program = f.Program is { } program ? new ProgramId(program) : null,
                Batch = f.Batch is { } batch
                    ? new Batch
                    {
                        Job = new TaskId(read.Value(batch.Job, $"{at}.batch.job")),
                        Lots = read.Value(batch.Lots, $"{at}.batch.lots"),
                        StartedLots = read.Value(batch.StartedLots, $"{at}.batch.startedLots"),
                        AskedAtTick = batch.AskedAtTick,
                    }
                    : null,
                PendingScrap = read.Value(f.PendingScrap, $"{at}.pendingScrap"),
                Wait = read.Enum<RoomWait>(f.Wait, $"{at}.wait"),
                Missing = f.Missing is { } missing
                    ? new ItemAmount(
                        new ItemId(read.Text(missing.Item, $"{at}.missing.item")),
                        read.Value(missing.Quantity, $"{at}.missing.quantity"))
                    : null,
                SomebodyIsMakingIt = read.Value(f.SomebodyIsMakingIt, $"{at}.somebodyIsMakingIt"),
            };

            var tasks = read.List(f.ProgramTasks, $"{at}.programTasks");
            for (var j = 0; j < tasks.Count; j++)
            {
                facility.Standing.Add(new ProgramTask(
                    new SchematicId(read.Text(tasks[j].Recipe, $"{at}.programTasks[{j}].recipe")),
                    read.Value(tasks[j].Lots, $"{at}.programTasks[{j}].lots")));
            }

            CheckRoom(facility, f, at, errors);

            foreach (var id in read.List(f.Queue, $"{at}.queue"))
            {
                facility.Queue.Add(new TaskId(id));
            }

            vessel.Facilities.Add(facility);
        }
    }

    private static void RestoreTransports(VesselDto vesselDto, VesselState vessel, SaveFields read, List<SaveError> errors)
    {
        var transports = read.List(vesselDto.Transports, "vessel.transports");
        for (var i = 0; i < transports.Count; i++)
        {
            var t = transports[i];
            var at = $"vessel.transports[{i}]";
            var line = new TransportInstance
            {
                Id = new ExecutorId(read.Text(t.Id, $"{at}.id")),
                Archetype = new TransportArchetypeId(read.Text(t.Archetype, $"{at}.archetype")),
                NameOverride = t.NameOverride,
                From = new StorageId(read.Text(t.From, $"{at}.from")),
                To = new StorageId(read.Text(t.To, $"{at}.to")),
                Built = read.Value(t.Built, $"{at}.built"),
                ThroughputPermille = read.Value(t.ThroughputPermille, $"{at}.throughputPermille"),
                LengthTicks = read.Value(t.LengthTicks, $"{at}.lengthTicks"),
                Current = t.Current is { } current ? new TaskId(current) : null,
                LoadedLastTick = read.Value(t.LoadedLastTick, $"{at}.loadedLastTick"),
                DeliveredLastTick = read.Value(t.DeliveredLastTick, $"{at}.deliveredLastTick"),
                PowerDrawLastTick = read.Value(t.PowerDrawLastTick, $"{at}.powerDrawLastTick"),
                Status = read.Enum<ExecutorStatus>(t.Status, $"{at}.status"),
                BlockReason = read.OptionalEnum<PostponeReason>(t.BlockReason, $"{at}.blockReason"),
            };

            // A line with no slots has nowhere to put anything, and Unload would look at a head
            // that is not there. The loader cannot author one; a hand-edited save can. A missing
            // length is already reported, and is sized to one slot here only so the belt below
            // can still be read and its own problems reported in the same load.
            if (t.LengthTicks is not null && line.LengthTicks < 1)
            {
                errors.Add(new SaveError(
                    $"{at}.lengthTicks",
                    $"is {line.LengthTicks}; a line has to be at least one tick long."));
            }

            if (line.LengthTicks < 1)
            {
                line.LengthTicks = 1;
            }

            line.SizeBelt();
            Restore(line, t.Belt, $"{at}.belt", errors);

            foreach (var id in read.List(t.Queue, $"{at}.queue"))
            {
                line.Queue.Add(new TaskId(id));
            }

            vessel.Transports.Add(line);
        }
    }

    private static void RestoreReactors(VesselDto vesselDto, VesselState vessel, SaveFields read)
    {
        var reactors = read.List(vesselDto.Reactors, "vessel.reactors");
        for (var i = 0; i < reactors.Count; i++)
        {
            var r = reactors[i];
            var at = $"vessel.reactors[{i}]";
            var reactor = new ReactorInstance
            {
                Id = new ExecutorId(read.Text(r.Id, $"{at}.id")),
                Archetype = new ReactorArchetypeId(read.Text(r.Archetype, $"{at}.archetype")),
                NameOverride = r.NameOverride,
                Built = read.Value(r.Built, $"{at}.built"),
                IntegrityPermille = read.Value(r.IntegrityPermille, $"{at}.integrityPermille"),
                FuelStore = new StorageId(read.Text(r.FuelStore, $"{at}.fuelStore")),
                OutputPermille = read.Value(r.OutputPermille, $"{at}.outputPermille"),
                Status = read.Enum<ExecutorStatus>(r.Status, $"{at}.status"),
                BlockReason = read.OptionalEnum<PostponeReason>(r.BlockReason, $"{at}.blockReason"),
                Utilization = Restore(r.Utilization, $"{at}.utilization", read),
            };

            foreach (var id in read.List(r.Programs, $"{at}.programs"))
            {
                reactor.Programs.Add(new ProgramInstanceId(id));
            }

            vessel.Reactors.Add(reactor);
        }
    }

    private static TaskRegistry RestoreTasks(TasksDto tasksDto, SaveFields read, List<SaveError> errors)
    {
        var tasks = new TaskRegistry { NextTaskId = read.Value(tasksDto.NextTaskId, "tasks.nextTaskId") };

        var taskDtos = read.List(tasksDto.Tasks, "tasks.tasks");
        for (var i = 0; i < taskDtos.Count; i++)
        {
            var t = taskDtos[i];
            var at = $"tasks.tasks[{i}]";

            // A task whose action cannot be read is skipped rather than rebuilt
            // half-formed; the errors collected here fail the whole load, so the skipped task
            // never reaches a world.
            if (Restore(t.Action, at, errors) is not { } action)
            {
                continue;
            }

            // The timestamps are optional, because the task holds them as optional: a task never
            // postponed, started or finished has no tick for it.
            var task = new TaskInstance
            {
                Id = new TaskId(read.Value(t.Id, $"{at}.id")),
                Script = new TaskScript(action),
                ExecutorId = new ExecutorId(read.Text(t.Executor, $"{at}.executor")),
                State = read.Enum<TaskState>(t.State, $"{at}.state"),
                LotsDone = read.Value(t.LotsDone, $"{at}.lotsDone"),
                RunLots = read.Value(t.RunLots, $"{at}.runLots"),
                RunAwaitingDeposit = read.Value(t.RunAwaitingDeposit, $"{at}.runAwaitingDeposit"),
                TicksDoneThisRun = read.Value(t.TicksDoneThisRun, $"{at}.ticksDoneThisRun"),
                MovedQuantity = read.Value(t.MovedQuantity, $"{at}.movedQuantity"),
                LoadedQuantity = read.Value(t.LoadedQuantity, $"{at}.loadedQuantity"),
                LastReason = read.OptionalEnum<PostponeReason>(t.LastReason, $"{at}.lastReason"),
                PostponedAtTick = t.PostponedAtTick,
                EnqueuedAtTick = t.EnqueuedAtTick,
                FirstStartedAtTick = t.FirstStartedAtTick,
                CompletedAtTick = t.CompletedAtTick,
                Purpose = read.Enum<HaulPurpose>(t.Purpose, $"{at}.purpose"),
                ForJob = t.ForJob is { } forJob ? new TaskId(forJob) : null,
                ForOrder = t.ForOrder is { } forOrder ? new OrderId(forOrder) : null,
            };

            // A haul is a transfer the kernel made. A purpose on a run would make a job read as a call
            // or a return, and set stock aside, or send it home, that no haul is carrying.
            if (task.Purpose != HaulPurpose.None && task.IsJob)
            {
                errors.Add(new SaveError($"{at}.purpose", $"is {task.Purpose}, and only a transfer is a haul."));
            }

            // A run's lots are what its material was taken for and what it puts down, so one waiting to be put down has some. A
            // run above today's full one is let through: a machine whose content has changed since finishes what it started.
            if (task.RunLots < 0 || (task.RunAwaitingDeposit && !task.RunActive))
            {
                errors.Add(new SaveError($"{at}.runLots", $"is {task.RunLots}, which is no run to have in hand."));
            }

            task.RestoreHistory(Restore(t.History, $"{at}.history", read));
            tasks.Add(task);
        }

        foreach (var id in read.List(tasksDto.Retired, "tasks.retired"))
        {
            tasks.Retire(new TaskId(id));
        }

        return tasks;
    }

    private static void RestoreProgress(ProgressDto? progress, WorldState state, SaveFields read)
    {
        if (progress is null)
        {
            return;
        }

        foreach (var id in read.List(progress.UnlockedSchematics, "progress.unlockedSchematics"))
        {
            state.Progress.UnlockedSchematics.Add(new SchematicId(id));
        }

        foreach (var id in read.List(progress.DiscoveredItems, "progress.discoveredItems"))
        {
            state.Progress.DiscoveredItems.Add(new ItemId(id));
        }

        foreach (var flag in read.List(progress.Flags, "progress.flags"))
        {
            state.Progress.Flags.Add(flag);
        }
    }

    private static void RestoreMissions(MissionsDto? missionsDto, WorldState state, SaveFields read, List<SaveError> errors)
    {
        if (missionsDto is null)
        {
            return;
        }

        var missionDtos = read.List(missionsDto.Missions, "missions.missions");
        for (var i = 0; i < missionDtos.Count; i++)
        {
            var m = missionDtos[i];
            var at = $"missions.missions[{i}]";
            var mission = new Mission
            {
                Id = new MissionId(read.Value(m.Id, $"{at}.id")),
                Target = new StratumId(read.Text(m.Target, $"{at}.target")),
                Kind = read.Enum<MissionKind>(m.Kind, $"{at}.kind"),
                Phase = read.Enum<MissionPhase>(m.Phase, $"{at}.phase"),
                Dock = new ExecutorId(read.Text(m.Dock, $"{at}.dock")),
                DepartedAtTick = read.Value(m.DepartedAtTick, $"{at}.departedAtTick"),
                ArrivesAtTick = read.Value(m.ArrivesAtTick, $"{at}.arrivesAtTick"),
                Destination = new StorageId(read.Text(m.Destination, $"{at}.destination")),
                FieldSeed = m.FieldSeed,
            };

            var manifest = read.List(m.Manifest, $"{at}.manifest");
            for (var j = 0; j < manifest.Count; j++)
            {
                mission.Manifest.Add(new ItemAmount(
                    new ItemId(read.Text(manifest[j].Item, $"{at}.manifest[{j}].item")),
                    read.Value(manifest[j].Quantity, $"{at}.manifest[{j}].quantity")));
            }

            var crew = read.List(m.Crew, $"{at}.crew");
            for (var j = 0; j < crew.Count; j++)
            {
                mission.Crew.Add(ReadProgram(crew[j], $"{at}.crew[{j}]", read, errors)!);
            }

            mission.Bays.AddRange(read.List(m.Bays, $"{at}.bays"));
            mission.Bots.AddRange(read.List(m.Bots, $"{at}.bots").Select(b => new BotId(b)));
            mission.Builds.AddRange(read.List(m.Builds, $"{at}.builds").Select((b, j) => RestoreBuild(b, $"{at}.builds[{j}]", read)));
            mission.Names.AddRange(read.List(m.Names, $"{at}.names").Select((n, j) => read.Text(n, $"{at}.names[{j}]")));

            state.Missions.Missions.Add(mission);
        }
    }

    /// <summary>The roster as it was saved. Whether it agrees with the hangars, the trips and the catalog is the drift check's to say.</summary>
    private static void RestoreBots(BotsDto? saved, WorldState state, SaveFields read, List<SaveError> errors)
    {
        if (saved is null)
        {
            return;
        }

        state.Bots.NextBotId = read.Value(saved.NextBotId, "bots.nextBotId");
        var serials = read.List(saved.Serials, "bots.serials");
        for (var i = 0; i < serials.Count; i++)
        {
            var letters = read.Text(serials[i].Letters, $"bots.serials[{i}].letters");
            if (!state.Bots.NextSerial.TryAdd(letters, read.Value(serials[i].Last, $"bots.serials[{i}].last")))
            {
                errors.Add(new SaveError($"bots.serials[{i}].letters", $"'{letters}' is counted twice."));
            }
        }

        var bots = read.List(saved.Bots, "bots.bots");
        for (var i = 0; i < bots.Count; i++)
        {
            var at = $"bots.bots[{i}]";
            state.Bots.Bots.Add(new Bot
            {
                Id = new BotId(read.Value(bots[i].Id, $"{at}.id")),
                Build = RestoreBuild(bots[i].Build, $"{at}.build", read),
                Letters = read.Text(bots[i].Letters, $"{at}.letters"),
                Serial = read.Value(bots[i].Serial, $"{at}.serial"),
                Name = read.Text(bots[i].Name, $"{at}.name"),
                Program = bots[i].Program is { } program ? new ProgramId(program) : null,
                Hangar = bots[i].Hangar is { } hangar ? new StorageId(hangar) : null,
                Mission = bots[i].Mission is { } mission ? new MissionId(mission) : null,
                Factory = bots[i].Factory is { } factory ? new ExecutorId(factory) : null,
            });
        }

        var homebound = read.List(saved.Homebound, "bots.homebound");
        for (var i = 0; i < homebound.Count; i++)
        {
            var at = $"bots.homebound[{i}]";
            state.Bots.Homebound.Add(new Homebound(
                new StorageId(read.Text(homebound[i].Hangar, $"{at}.hangar")),
                new ItemId(read.Text(homebound[i].Frame, $"{at}.frame")),
                homebound[i].Design is { } design ? RestoreDesign(design, $"{at}.design", read) : null,
                homebound[i].Bot is { } bot ? new BotId(bot) : null));
        }
    }

    private static BotDesign RestoreDesign(BotDesignDto? saved, string at, SaveFields read)
    {
        var design = read.Branch(saved, at);
        return new BotDesign(
            design is null ? new BotBuild(new ItemId(string.Empty), Array.Empty<SocketFitting>()) : RestoreBuild(design.Build, $"{at}.build", read),
            design?.Program is { } program ? new ProgramId(program) : null);
    }

    /// <summary>A build as it was saved. Whether its frame has those sockets, and they those fittings, is the drift check's to say.</summary>
    private static BotBuild RestoreBuild(BotBuildDto? saved, string at, SaveFields read)
    {
        var build = read.Branch(saved, at);
        return new BotBuild(
            new ItemId(build is null ? string.Empty : read.Text(build.Frame, $"{at}.frame")),
            build is null
                ? Array.Empty<SocketFitting>()
                : read.List(build.Sockets, $"{at}.sockets").Select((s, i) => new SocketFitting(
                    read.Text(s.Socket, $"{at}.sockets[{i}].socket"),
                    s.Fitting is { } fitting ? new FittingId(fitting) : null,
                    read.Value(s.Broken, $"{at}.sockets[{i}].broken"))).ToList());
    }

    private static void RestoreAlerts(AlertsDto? alertsDto, WorldState state, SaveFields read)
    {
        if (alertsDto is null)
        {
            return;
        }

        var alertDtos = read.List(alertsDto.Alerts, "alerts.alerts");
        for (var i = 0; i < alertDtos.Count; i++)
        {
            var a = alertDtos[i];
            var at = $"alerts.alerts[{i}]";
            state.Alerts.Alerts.Add(new Alert
            {
                Id = new AlertId(read.Value(a.Id, $"{at}.id")),
                Severity = read.Enum<AlertSeverity>(a.Severity, $"{at}.severity"),
                Code = read.Enum<AlertCode>(a.Code, $"{at}.code"),
                SubjectId = read.Text(a.SubjectId, $"{at}.subjectId"),
                RaisedAtTick = read.Value(a.RaisedAtTick, $"{at}.raisedAtTick"),
                RootCause = read.OptionalEnum<PostponeReason>(a.RootCause, $"{at}.rootCause"),
                RelatedSubjectId = a.RelatedSubjectId,
                Acknowledged = read.Value(a.Acknowledged, $"{at}.acknowledged"),
                Pinned = read.Value(a.Pinned, $"{at}.pinned"),
            });
        }
    }

    private static void RestoreJournal(JournalDto? journalDto, WorldState state, SaveFields read)
    {
        if (journalDto is null)
        {
            return;
        }

        var eventDtos = read.List(journalDto.Events, "journal.events");
        for (var i = 0; i < eventDtos.Count; i++)
        {
            var e = eventDtos[i];
            var at = $"journal.events[{i}]";
            state.Journal.Events.Enqueue(new SimEvent(
                read.Value(e.Tick, $"{at}.tick"),
                read.Enum<EventCategory>(e.Category, $"{at}.category"),
                read.Enum<EventCode>(e.Code, $"{at}.code"),
                read.Text(e.Subject, $"{at}.subject"),
                read.Branch(e.Data, $"{at}.data") ?? SimEvent.NoData));
        }
    }

    /// <summary>
    /// The saved story flags, as the world keeps them. A flag with no name is reported rather than
    /// kept, because nothing could ever have recorded it. Whether each flag is one a site waits for
    /// is drift, checked once the world is whole (<see cref="CheckDrift"/>).
    /// </summary>
    private static SortedSet<string> StoryFlags(IReadOnlyList<string>? saved, SaveFields read, List<SaveError> errors)
    {
        var flags = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var flag in read.List(saved, "storyFlags"))
        {
            if (flag is null)
            {
                errors.Add(new SaveError("storyFlags", "a story flag needs a name."));
                continue;
            }

            flags.Add(flag);
        }

        return flags;
    }

    /// <summary>
    /// A slot's space, required on every facility. Whether it is one any play could have left is
    /// asked once the world is whole (<see cref="CheckSpaces"/>).
    /// </summary>
    private static FacilitySpace Restore(SpaceDto? dto, string path, SaveFields read)
    {
        if (read.Branch(dto, path) is null)
        {
            return new FacilitySpace();
        }

        return new FacilitySpace
        {
            State = read.Enum<SpaceState>(dto!.State, $"{path}.state"),
            Price = read.Value(dto.Price, $"{path}.price"),
            Fitted = read.Value(dto.Fitted, $"{path}.fitted"),
            SupplyLine = dto.SupplyLine is { } line ? new ExecutorId(line) : null,
        };
    }

    /// <summary>
    /// The vessel's preparation, or null on a vessel with none, which is the value a whole vessel
    /// holds and not a gap. Its prices are the saved ones and never the scenario's, so a retuned
    /// price list reaches new games and leaves this one at the prices it began with.
    /// </summary>
    private static VesselPreparation? Restore(PreparationDto? dto, string path, SaveFields read) =>
        dto is null
            ? null
            : new VesselPreparation
            {
                Material = new ItemId(read.Text(dto.Material, $"{path}.material")),
                Prices = read.List(dto.Prices, $"{path}.prices").ToArray(),
                LinesLeftUnbuilt = read.List(dto.LinesLeftUnbuilt, $"{path}.linesLeftUnbuilt")
                    .Select(line => new ExecutorId(line)).ToArray(),
                Started = read.Value(dto.Started, $"{path}.started"),
            };

    private static EnergyLedger Budget(BudgetDto? dto, string path, SaveFields read) => new()
    {
        Capacity = dto is null ? 0 : read.Value(dto.Capacity, $"{path}.capacity"),
        DrawLastTick = dto is null ? 0 : read.Value(dto.DrawLastTick, $"{path}.drawLastTick"),
        CapHits = dto is null ? 0 : read.Value(dto.CapHits, $"{path}.capHits"),
        StarvedTicks = dto is null ? 0 : read.Value(dto.StarvedTicks, $"{path}.starvedTicks"),
    };

    /// <summary>
    /// A utilization window. Every bucket array must be as long as <c>working</c>, since the
    /// window indexes them all by one head; a short one would throw on the tick that reached it,
    /// long after the load said yes.
    /// <para>
    /// <c>held</c> is the one array that may be absent, and loads as zeros. It was appended after
    /// saves already existed, without a version bump, and a window from before it held nothing.
    /// Every other array was there from the start, so its absence is a damaged save.
    /// </para>
    /// </summary>
    private static UtilizationWindow Restore(UtilizationDto? dto, string path, SaveFields read)
    {
        if (read.Branch(dto, path) is null || read.Branch(dto!.Working, $"{path}.working") is not { } working)
        {
            return UtilizationWindow.Empty();
        }

        long[] Bucket(long[]? buckets, string name)
        {
            if (read.Branch(buckets, $"{path}.{name}") is not { } present)
            {
                return new long[working.Length];
            }

            if (present.Length != working.Length)
            {
                read.Mismatch($"{path}.{name}", present.Length, working.Length);
                return new long[working.Length];
            }

            return present.ToArray();
        }

        var head = read.Value(dto.Head, $"{path}.head");
        if (dto.Head is not null && (head < 0 || head >= working.Length))
        {
            read.OutOfRange($"{path}.head", head, working.Length);
            head = 0;
        }

        return new UtilizationWindow
        {
            WindowTicks = read.Value(dto.WindowTicks, $"{path}.windowTicks"),
            BucketTicks = read.Value(dto.BucketTicks, $"{path}.bucketTicks"),
            Head = head,
            Measured = read.Value(dto.Measured, $"{path}.measured"),
            Working = working.ToArray(),
            Idle = Bucket(dto.Idle, "idle"),
            WaitingForDelivery = Bucket(dto.WaitingForDelivery, "waitingForDelivery"),
            MissingMaterial = Bucket(dto.MissingMaterial, "missingMaterial"),
            StorageFull = Bucket(dto.StorageFull, "storageFull"),
            Throttled = Bucket(dto.Throttled, "throttled"),
            SwitchingOver = Bucket(dto.SwitchingOver, "switchingOver"),
            Held = dto.Held is null ? new long[working.Length] : Bucket(dto.Held, "held"),
        };
    }

    private static List<TaskAttempt> Restore(IReadOnlyList<AttemptDto>? history, string path, SaveFields read)
    {
        var all = read.List(history, path);
        var attempts = new List<TaskAttempt>(all.Count);
        for (var i = 0; i < all.Count; i++)
        {
            var a = all[i];
            var at = $"{path}[{i}]";
            attempts.Add(new TaskAttempt(
                read.Value(a.Tick, $"{at}.tick"),
                read.Enum<TaskAttemptOutcome>(a.Outcome, $"{at}.outcome"),
                read.OptionalEnum<PostponeReason>(a.Reason, $"{at}.reason")));
        }

        return attempts;
    }
}
