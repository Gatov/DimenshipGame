using System.Text.Json;
using System.Text.Json.Serialization;
using Dimenship.Core.Content;
using Dimenship.Core.Content.Json;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.State.Save;

/// <summary>Source-generated serialization for the save file, for the same reason content has one.</summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    WriteIndented = true,
    // The reader's own 64 is fewer than the longest chain of else ifs a program may hold, two levels to a choice: one
    // program the player was allowed to write would have made the whole campaign impossible to save.
    MaxDepth = 256)]
[JsonSerializable(typeof(SaveEnvelope))]
internal sealed partial class SaveJsonContext : JsonSerializerContext;

/// <summary>Why a save could not be loaded. Collected, so one load reports every problem it found.</summary>
public sealed record SaveError(string Path, string Message)
{
    public override string ToString() => Path.Length == 0 ? Message : $"{Path}: {Message}";
}

/// <summary>What a load produced. A partially rebuilt world is worse than none.</summary>
public sealed record SaveLoadResult(WorldState? State, IReadOnlyList<SaveError> Errors)
{
    public bool Succeeded => Errors.Count == 0 && State is not null;

    public static SaveLoadResult Failed(params SaveError[] errors) => new(null, errors);

    public static SaveLoadResult Failed(IReadOnlyList<SaveError> errors) => new(null, errors);
}

/// <summary>
/// Writes a world to text and reads one back.
/// <para>
/// The contract is that <b>(catalog, state) is sufficient</b>: an engine rebuilt from a loaded
/// state and the catalog it names behaves identically to the one that saved it. Anything that
/// breaks that is a missing field here, and the determinism test is what finds it.
/// </para>
/// <para>
/// Nothing the catalog can answer is written. A save carries ids and the deltas a campaign made,
/// so retitling a machine or rebalancing its work rate reaches a game already in progress. The
/// content-drift check is the other half of that bargain: a save naming an id the catalog no longer
/// has fails, listing every one, rather than quietly loading a vessel with a hole in it.
/// </para>
/// </summary>
public static class WorldSave
{
    /// <summary>
    /// The format's version. Version 13 is the one in which a rock field is grown from a seed its mission saves (seeded rock
    /// field spec): a version 12 trip was flown among eight fixed rocks and names no seed, and its field could only be made
    /// up. Version 12 was the one in which a program is named rules run in order, with <c>exit</c>
    /// (named rules spec): a version 11 program's rules have kinds (<c>"rule": "job"</c>), which no rule has now, and it is
    /// refused rather than translated. Version 11 was the one in which a bot's target is a kind and the stages that pick one
    /// (target picker spec): a version 10 crew or player program says <c>nearest rock with locks</c>, which no step
    /// reads now, and is refused rather than translated. Version 10 added each mission's crew and bays. Version 9 is the world in which every facility runs rules (facility programs spec): the
    /// player's programs, a room's waiting job, and no batch size of the room's own. Version 8 was the one in which
    /// reactors run on need: a reactor's batch may be for a job no order owns. Version 7 carried the room programs: the orders and
    /// their rank, each room's program, batch size, batch and scrap waiting, and what each kernel haul is
    /// for. <b>Every older save is refused, and nothing upgrades one</b> (the owner, 2026-12-16 and
    /// 2026-12-18): a version 7 world's orders carry reactor jobs, which would be made as stock beside what
    /// the reactors now make for the same orders, while no released build wrote a player save and the
    /// demo's checkpoints are re-recorded by a tool. A newer save is refused too.
    /// </summary>
    public const int CurrentVersion = 13;

    public static string Write(ContentCatalog catalog, WorldState state) =>
        JsonSerializer.Serialize(
            new SaveEnvelope
            {
                SaveVersion = CurrentVersion,
                ContentVersion = catalog.ContentVersion,
                SavedAtTick = state.Clock.Tick,
                State = Capture(state),
            },
            SaveJsonContext.Default.SaveEnvelope);

    /// <summary>
    /// Reads a world back. The scenario is looked up by the id the save pins rather than restored
    /// from it, which is what lets an edited layout reach an existing campaign.
    /// </summary>
    private static SaveError OlderVersion(long version) => new(
        "saveVersion",
        $"This save is version {version}. This build plays by new production rules and reads version {CurrentVersion} only.");

    /// <summary>The top-level <c>saveVersion</c> of a save, or null when the text is no object with a whole-number one.</summary>
    private static long? PeekVersion(string json)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                && document.RootElement.TryGetProperty("saveVersion", out var version)
                && version.ValueKind == JsonValueKind.Number && version.TryGetInt64(out var number)
                    ? number
                    : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public static SaveLoadResult Read(
        string json, ContentCatalog catalog, IReadOnlyList<Scenario> scenarios)
    {
        // The version is read first and alone: an older save carries fields this build has dropped (a version 10 program's
        // locks filter), and read whole it would be refused with the serializer's words about one of them instead of the
        // version that is the reason. A file whose version cannot be peeked at goes on to the whole read, which says why.
        if (PeekVersion(json) is { } peeked && peeked < CurrentVersion)
        {
            return SaveLoadResult.Failed(OlderVersion(peeked));
        }

        SaveEnvelope? envelope;
        try
        {
            envelope = JsonSerializer.Deserialize(json, SaveJsonContext.Default.SaveEnvelope);
        }
        catch (JsonException failure)
        {
            return SaveLoadResult.Failed(new SaveError(failure.Path ?? string.Empty, failure.Message));
        }

        if (envelope?.State is not { } dto)
        {
            return SaveLoadResult.Failed(new SaveError("state", "is required; without it the save carries no world."));
        }

        if (envelope.SaveVersion is not { } version)
        {
            return SaveLoadResult.Failed(new SaveError("saveVersion", "is required."));
        }

        if (version > CurrentVersion)
        {
            // Refused rather than attempted. A newer file was written by a build that knew things
            // this one does not, and a best-effort read of it would silently drop them.
            return SaveLoadResult.Failed(new SaveError(
                "saveVersion",
                $"this save is version {version} and this build reads up to {CurrentVersion}. " +
                "It was written by a newer version of the game."));
        }

        if (version < CurrentVersion)
        {
            // Refused, never upgraded (the owner, 2026-12-16): an older world runs by rules this
            // build no longer has, and a vessel loaded half in each would be one nobody can read.
            return SaveLoadResult.Failed(OlderVersion(version));
        }

        var errors = new List<SaveError>();

        // Nothing reads the tick a save was written at, which is exactly why its absence would
        // otherwise go unnoticed: the file says when it is from, or it is not a whole save.
        if (envelope.SavedAtTick is null)
        {
            errors.Add(new SaveError("savedAtTick", "is required."));
        }

        if (envelope.ContentVersion is null)
        {
            errors.Add(new SaveError("contentVersion", "is required."));
        }
        else if (envelope.ContentVersion != catalog.ContentVersion)
        {
            // Reported, not absorbed. Drift may be harmless and may not, and the loader is not the
            // place that gets to decide — what it can do is say exactly what changed underneath.
            errors.Add(new SaveError(
                "contentVersion",
                $"this save was made against content '{envelope.ContentVersion}' and the catalog " +
                $"loaded is '{catalog.ContentVersion}'."));
        }

        var scenario = scenarios.FirstOrDefault(s => s.Id == dto.ScenarioId);
        if (scenario is null)
        {
            errors.Add(new SaveError(
                "scenarioId", $"no scenario '{dto.ScenarioId}' in the content loaded."));
        }

        var state = Restore(dto, errors);
        if (state is null || errors.Count > 0)
        {
            return SaveLoadResult.Failed(errors);
        }

        CheckDrift(state, catalog, errors);
        CheckLayout(state, scenario!, errors);
        CheckSpaces(state, errors);
        if (errors.Count == 0)
        {
            CheckAcceptance(state, catalog, errors);
        }

        return errors.Count > 0 ? SaveLoadResult.Failed(errors) : new SaveLoadResult(state, errors);
    }

    // ---- capture -----------------------------------------------------------------------------

    private static WorldStateDto Capture(WorldState state) => new()
    {
        ScenarioId = state.ScenarioId,
        Clock = new ClockDto
        {
            Tick = state.Clock.Tick,
            AutoPauseOnCriticalAlert = state.Clock.AutoPauseOnCriticalAlert,
        },
        RandomStreams = state.Random.Streams.ToArray(),
        Vessel = new VesselDto
        {
            Hold = state.Vessel.Hold.Value,
            Storages = state.Vessel.Storages.Select(s => new StorageDto
            {
                Id = s.Id.Value,
                Archetype = s.Archetype.Value,
                NameOverride = s.NameOverride,
                Stock = s.Stock
                    .Select(x => new StoredItemDto { Item = x.Item.Value, Amount = x.Amount })
                    .ToList(),
            }).ToList(),
            Facilities = state.Vessel.Facilities.Select(f => new FacilityDto
            {
                Id = f.Id.Value,
                Archetype = f.Archetype.Value,
                NameOverride = f.NameOverride,
                LocalStorage = f.LocalStorage.Value,
                Hangar = f.Hangar?.Value,
                Built = f.Built,
                Space = new SpaceDto
                {
                    State = f.Space.State.ToString(),
                    Price = f.Space.Price,
                    Fitted = f.Space.Fitted,
                    SupplyLine = f.Space.SupplyLine?.Value,
                },
                WorkRatePermille = f.WorkRatePermille,
                EnergyEfficiencyPermille = f.EnergyEfficiencyPermille,
                IntegrityPermille = f.IntegrityPermille,
                Configured = f.Configured?.Value,
                SwitchOverRemaining = f.SwitchOverRemaining,
                SwitchTarget = f.SwitchTarget?.Value,
                Queue = f.Queue.Select(t => t.Value).ToList(),
                Current = f.Current?.Value,
                Programs = f.Programs.Select(p => p.Value).ToList(),
                Status = f.Status.ToString(),
                BlockReason = f.BlockReason?.ToString(),
                PowerDrawLastTick = f.PowerDrawLastTick,
                Utilization = Capture(f.Utilization),
                Program = f.Program?.Value,
                Batch = f.Batch is { } batch
                    ? new BatchDto { Job = batch.Job.Value, Kits = batch.Kits, Started = batch.Started }
                    : null,
                Waiting = f.Waiting is { } waiting ? new WaitingJobDto { Recipe = waiting.Recipe.Value, Batches = waiting.Batches } : null,
                PendingScrap = f.PendingScrap,
                Wait = f.Wait.ToString(),
                Missing = f.Missing is { } missing
                    ? new ItemAmountDto { Item = missing.Item.Value, Quantity = missing.Quantity }
                    : null,
                SomebodyIsMakingIt = f.SomebodyIsMakingIt,
            }).ToList(),
            Transports = state.Vessel.Transports.Select(t => new TransportDto
            {
                Id = t.Id.Value,
                Archetype = t.Archetype.Value,
                NameOverride = t.NameOverride,
                From = t.From.Value,
                To = t.To.Value,
                Built = t.Built,
                ThroughputPermille = t.ThroughputPermille,
                Queue = t.Queue.Select(q => q.Value).ToList(),
                Current = t.Current?.Value,
                LengthTicks = t.LengthTicks,
                Belt = Capture(t.Belt),
                LoadedLastTick = t.LoadedLastTick,
                DeliveredLastTick = t.DeliveredLastTick,
                PowerDrawLastTick = t.PowerDrawLastTick,
                Status = t.Status.ToString(),
                BlockReason = t.BlockReason?.ToString(),
            }).ToList(),
            Reactors = state.Vessel.Reactors.Select(r => new ReactorDto
            {
                Id = r.Id.Value,
                Archetype = r.Archetype.Value,
                NameOverride = r.NameOverride,
                Built = r.Built,
                IntegrityPermille = r.IntegrityPermille,
                FuelStore = r.FuelStore.Value,
                OutputPermille = r.OutputPermille,
                Programs = r.Programs.Select(p => p.Value).ToList(),
                Status = r.Status.ToString(),
                BlockReason = r.BlockReason?.ToString(),
                Utilization = Capture(r.Utilization),
            }).ToList(),
            Sinks = state.Vessel.Sinks.Select(s => s.Value).ToList(),
            Energy = new BudgetDto
            {
                Capacity = state.Vessel.Energy.Capacity,
                DrawLastTick = state.Vessel.Energy.DrawLastTick,
                CapHits = state.Vessel.Energy.CapHits,
                StarvedTicks = state.Vessel.Energy.StarvedTicks,
            },
            Compute = new BudgetDto
            {
                Capacity = state.Vessel.Compute.Capacity,
                DrawLastTick = state.Vessel.Compute.DrawLastTick,
                CapHits = state.Vessel.Compute.CapHits,
                StarvedTicks = state.Vessel.Compute.StarvedTicks,
            },
            Reservations = state.Vessel.Reservations.Held.Select(r => new ReservationDto
            {
                Storage = r.Storage.Value,
                Item = r.Item.Value,
                Quantity = r.Quantity,
                Owner = r.Owner.Value,
            }).ToList(),
            Preparation = state.Vessel.Preparation is { } preparation
                ? new PreparationDto
                {
                    Material = preparation.Material.Value,
                    Prices = preparation.Prices.ToList(),
                    LinesLeftUnbuilt = preparation.LinesLeftUnbuilt.Select(l => l.Value).ToList(),
                    Started = preparation.Started,
                }
                : null,
        },
        Tasks = new TasksDto
        {
            NextTaskId = state.Tasks.NextTaskId,
            Tasks = state.Tasks.All.Select(t => new TaskDto
            {
                Id = t.Id.Value,
                Executor = t.ExecutorId.Value,
                Action = Capture(t.Script.Action),
                State = t.State.ToString(),
                CompletedRuns = t.CompletedRuns,
                RunActive = t.RunActive,
                RunAwaitingDeposit = t.RunAwaitingDeposit,
                WorkDoneThisRun = t.WorkDoneThisRun,
                EnergyChargedThisRun = t.EnergyChargedThisRun,
                MovedQuantity = t.MovedQuantity,
                LoadedQuantity = t.LoadedQuantity,
                LastReason = t.LastReason?.ToString(),
                PostponedAtTick = t.PostponedAtTick,
                EnqueuedAtTick = t.EnqueuedAtTick,
                FirstStartedAtTick = t.FirstStartedAtTick,
                CompletedAtTick = t.CompletedAtTick,
                History = Capture(t.History),
                Purpose = t.Purpose.ToString(),
                ForJob = t.ForJob?.Value,
                ForOrder = t.ForOrder?.Value,
            }).ToList(),
            Retired = state.Tasks.Retired.Select(t => t.Value).ToList(),
        },
        Progress = new ProgressDto
        {
            // Sorted, because a set has no order of its own and writing one in hash order would
            // make two saves of one world differ byte for byte.
            UnlockedSchematics = state.Progress.UnlockedSchematics
                .Select(s => s.Value).OrderBy(s => s, StringComparer.Ordinal).ToList(),
            DiscoveredItems = state.Progress.DiscoveredItems
                .Select(s => s.Value).OrderBy(s => s, StringComparer.Ordinal).ToList(),
            Flags = state.Progress.Flags.OrderBy(s => s, StringComparer.Ordinal).ToList(),
        },
        Orders = new OrdersDto
        {
            NextOrderId = state.Orders.NextOrderId,
            Orders = state.Orders.All.Select(o => new OrderDto
            {
                Id = o.Id.Value,
                GoalItem = o.Goal.Item.Value,
                GoalQuantity = o.Goal.Quantity,
                Destination = o.Destination?.Value,
                AssemblyTarget = o.AssemblyTarget?.Value,
                PlacedAtTick = o.PlacedAtTick,
                Jobs = o.Jobs.Select(j => j.Value).ToList(),
                State = o.State.ToString(),
                Held = o.Held,
                Delivered = o.Delivered,
            }).ToList(),
            Ranked = state.Orders.Ranked.Select(o => o.Id.Value).ToList(),
        },
        Missions = new MissionsDto
        {
            NextMissionId = state.Missions.NextMissionId,
            Missions = state.Missions.Missions.Select(m => new MissionDto
            {
                Id = m.Id.Value,
                Target = m.Target.Value,
                Kind = m.Kind.ToString(),
                Phase = m.Phase.ToString(),
                Dock = m.Dock.Value,
                Group = m.Group.Select(r => r.Value).ToList(),
                DepartedAtTick = m.DepartedAtTick,
                ArrivesAtTick = m.ArrivesAtTick,
                Manifest = m.Manifest
                    .Select(a => new ItemAmountDto { Item = a.Item.Value, Quantity = a.Quantity })
                    .ToList(),
                Crew = m.Crew.Select(ProgramDto).ToList(),
                Bays = m.Bays.ToList(),
                Destination = m.Destination.Value,
                FieldSeed = m.FieldSeed,
            }).ToList(),
        },
        Alerts = new AlertsDto
        {
            NextAlertId = state.Alerts.NextAlertId,
            Alerts = state.Alerts.Alerts.Select(a => new AlertDto
            {
                Id = a.Id.Value,
                Severity = a.Severity.ToString(),
                Code = a.Code.ToString(),
                SubjectId = a.SubjectId,
                RaisedAtTick = a.RaisedAtTick,
                RootCause = a.RootCause?.ToString(),
                RelatedSubjectId = a.RelatedSubjectId,
                Acknowledged = a.Acknowledged,
                Pinned = a.Pinned,
            }).ToList(),
        },
        Journal = new JournalDto
        {
            TotalEmitted = state.Journal.TotalEmitted,
            Events = state.Journal.Events.Select(e => new EventDto
            {
                Tick = e.Tick,
                Category = e.Category.ToString(),
                Code = e.Code.ToString(),
                Subject = e.Subject,
                Data = e.Data
                    .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                    .ToDictionary(pair => pair.Key, pair => pair.Value),
            }).ToList(),
        },
        NextProgramInstanceId = state.Programs.NextInstanceId,
        Programs = state.Programs.Written.Select(ProgramDto).ToList(),
        LaunchPrograms = state.LaunchPrograms
            .OrderBy(pair => pair.Key.Value, StringComparer.Ordinal)
            .Select(pair => new LaunchProgramDto { Bot = pair.Key.Value, Program = pair.Value.Value })
            .ToList(),

        // Written even when empty, and sorted here rather than left to the set's comparer, as
        // progress.flags is, so two saves of one world are byte-identical whatever the set was
        // built with.
        StoryLocks = state.StoryLocks,
        StoryFlags = state.StoryFlags.OrderBy(s => s, StringComparer.Ordinal).ToList(),
        Robots = new RobotsDto
        {
            NextRobotId = state.Robots.NextRobotId,
            Robots = state.Robots.Robots.Select(r => new RobotDto
            {
                Id = r.Id.Value,
                Frame = r.Frame.Value,
                NameOverride = r.NameOverride,
                Sockets = r.Sockets.Select(socket => new RobotSocketDto
                {
                    Socket = socket.Socket.Value,
                    Storage = socket.Storage.Value,
                }).ToList(),
                IntegrityPermille = r.IntegrityPermille,
                Group = r.Group?.Value,
                OnMission = r.OnMission?.Value,
            }).ToList(),
        },
    };

    /// <summary>
    /// Restores the orders, and reports every way the book and the tasks could disagree rather than
    /// mending one: a job that names no production task with a run count, one in a queue, or another
    /// order's job; a rank that is not exactly the unfinished orders once each; a batch for a job no
    /// order in that room has and that is not the batch's own (<see cref="IsForBatchAlone"/>), or holding more
    /// kits than its job has runs left; a haul naming an order or job that is gone, or riding no line; a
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

            foreach (var job in order.Jobs)
            {
                if (state.Tasks.Task(job) is not { Script.Action: Produce { Runs: not null } })
                {
                    errors.Add(new SaveError($"{at}.jobs", $"job {job} names no production task with a run count."));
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

        var batchJobs = state.Vessel.Facilities.Where(f => f.Batch is not null).Select(f => f.Batch!.Job).ToHashSet();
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

            // The kits a room still holds for its job, unstarted or in the run in hand, are at most the
            // job's runs left (final fix wave, item 6): a call never takes more than the runs left, and each
            // finished run takes one from both. More would be material called for runs nobody ordered.
            // Kits alone are not the measure: they never shrink as runs finish, so a batch of three for a job
            // of three would read as too many once one run was done.
            var inHand = facility.Current == job.Id && (job.RunActive || job.RunAwaitingDeposit) ? 1 : 0;
            var runsLeft = RoomList.RunsLeft(job);
            if (batch.Kits - batch.Started + inHand > runsLeft)
            {
                errors.Add(new SaveError(
                    $"vessel.facilities[{i}].batch.kits",
                    $"holds {batch.Kits - batch.Started + inHand} kits for job {batch.Job} unstarted or in hand, and the job has {runsLeft} left to run."));
            }
        }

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

            if (task.Script.Action is Produce && state.Orders.Owning(task.Id) is null && !batchJobs.Contains(task.Id)
                && !state.Tasks.Retired.Contains(task.Id) && Queued(state, task.Id) is null)
            {
                errors.Add(new SaveError(
                    $"tasks.tasks[{i}]", $"job {task.Id} is no order's, no batch's and in no queue, so nothing would ever run it."));
            }
        }
    }

    /// <summary>
    /// Whether a job is one a room's program made for this batch alone: a
    /// production of exactly the kits called, in no queue and not finished with. One of other runs could
    /// never end with its batch, and would be forgotten with runs still to make. That its room can run it
    /// needs the catalog, and is checked with the drift.
    /// </summary>
    private static bool IsForBatchAlone(WorldState state, TaskInstance job, Batch batch) =>
        job.Script.Action is Produce { Runs: { } runs } && runs == batch.Kits
        && !state.Tasks.Retired.Contains(job.Id) && Queued(state, job.Id) is null;

    /// <summary>A program in its saved form: id, label, what it is for and its rules as the content writes them.</summary>
    private static WrittenProgramDto ProgramDto(Programs.FacilityProgram program) => new()
    {
        Id = program.Id.Value,
        Label = program.Label,
        For = program.For.ToString(),
        Rules = ProgramJson.Write(program.Rules),
    };

    /// <summary>
    /// A program read back from its saved form, or null when its rules cannot be read (each fault reported at its
    /// path). A bot's program names the bot's item id, which is lower case; a facility's names its type's enum name.
    /// </summary>
    private static Programs.FacilityProgram? ReadProgram(WrittenProgramDto dto, string at, SaveFields read, List<SaveError> errors)
    {
        var id = new ProgramId(read.Text(dto.Id, $"{at}.id"));
        var label = read.Text(dto.Label, $"{at}.label");
        var type = dto.For is { Length: > 0 } word && char.IsLower(word[0])
            ? Programs.ProgramFor.OfBot(new ItemId(word))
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
    /// The launch programs the player set (version 10). Whether each bot and program exists, and fit each other, needs
    /// the catalog and the programs, and is checked with the drift; a bot named twice is reported here.
    /// </summary>
    private static void RestoreLaunchPrograms(
        IReadOnlyList<LaunchProgramDto>? saved, WorldState state, SaveFields read, List<SaveError> errors)
    {
        var pairs = read.List(saved, "launchPrograms");
        for (var i = 0; i < pairs.Count; i++)
        {
            var at = $"launchPrograms[{i}]";
            var bot = new ItemId(read.Text(pairs[i].Bot, $"{at}.bot"));
            var program = new ProgramId(read.Text(pairs[i].Program, $"{at}.program"));
            if (!state.LaunchPrograms.TryAdd(bot, program))
            {
                errors.Add(new SaveError($"{at}.bot", $"'{bot}' already has a launch program."));
            }
        }
    }

    /// <summary>What is wrong with the program a facility was saved on, or null when it is one of its own kind.</summary>
    private static string? ProgramDrift(ContentCatalog catalog, WorldState state, FacilityInstance facility)
    {
        if (catalog.Facility(facility.Archetype) is not { } archetype)
        {
            return null;
        }

        if (facility.Program is not { } id)
        {
            return archetype.Commandable && catalog.FirstProgramFor(archetype.Type) is not null
                ? $"'{facility.Id}' runs no program."
                : null;
        }

        return state.ProgramOf(catalog, id) switch
        {
            null when id.IsWritten => $"no program '{id}' in this save.",
            null => $"no program '{id}' in the catalog loaded.",
            { } program when !archetype.Commandable || program.For != archetype.Type =>
                $"program '{id}' is for {Programs.RuleText.Kind(program.For)}, and '{facility.Id}' is not one.",
            _ => null,
        };
    }

    /// <summary>The executor whose queue holds a task, or null when none does.</summary>
    private static ExecutorId? Queued(WorldState state, TaskId task) =>
        state.Vessel.Facilities.FirstOrDefault(f => f.Queue.Contains(task))?.Id
        ?? state.Vessel.Transports.FirstOrDefault(t => t.Queue.Contains(task))?.Id;

    /// <summary>
    /// Reports a room no play could leave (room programs spec, Decisions 2, 4 and 9), by path, rather
    /// than loading it: a waiting job of no batches or beside a batch, a batch
    /// with kits or runs started below nothing or more runs started than kits called, scrap below
    /// nothing, a <c>missing</c> named beside a wait that is not missing material, missing material with
    /// nothing named, and <c>somebodyIsMakingIt</c> with nothing missing named. Each would have a room
    /// call, send home or say something the rules never could: a room that misses material always
    /// knows which (<c>SimulationEngine.StepRoom</c>), and every room steps by its program now. A field
    /// the save lacks is reported as missing already, and is not reported twice.
    /// </summary>
    private static void CheckRoom(FacilityInstance facility, FacilityDto saved, string at, List<SaveError> errors)
    {
        if (facility.Waiting is { } waiting)
        {
            if (saved.Waiting?.Batches is not null && waiting.Batches is < 1 or > Programs.ProgramCheck.MostBatches)
            {
                errors.Add(new SaveError(
                    $"{at}.waiting.batches", $"is {waiting.Batches}; a job is 1 to {Programs.ProgramCheck.MostBatches} batches."));
            }

            if (facility.Batch is not null)
            {
                errors.Add(new SaveError($"{at}.waiting", "stands beside a batch; a room waits to load only while it has loaded nothing."));
            }
        }

        if (facility.Batch is { } batch && saved.Batch is { } savedBatch)
        {
            if (savedBatch.Kits is not null && batch.Kits < 0)
            {
                errors.Add(new SaveError($"{at}.batch.kits", $"is {batch.Kits}; a batch calls no fewer than no kits."));
            }

            if (savedBatch.Started is not null && savedBatch.Kits is not null && (batch.Started < 0 || batch.Started > batch.Kits))
            {
                errors.Add(new SaveError(
                    $"{at}.batch.started", $"is {batch.Started}; runs are started from the {batch.Kits} kits called, and no fewer than none."));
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

    private static UtilizationDto Capture(UtilizationWindow window) => new()
    {
        WindowTicks = window.WindowTicks,
        BucketTicks = window.BucketTicks,
        Head = window.Head,
        Measured = window.Measured,
        Working = window.Working.ToArray(),
        Idle = window.Idle.ToArray(),
        WaitingForDelivery = window.WaitingForDelivery.ToArray(),
        MissingMaterial = window.MissingMaterial.ToArray(),
        StorageFull = window.StorageFull.ToArray(),
        Throttled = window.Throttled.ToArray(),
        SwitchingOver = window.SwitchingOver.ToArray(),
        Held = window.Held.ToArray(),
    };

    private static List<AttemptDto> Capture(IReadOnlyList<TaskAttempt> history) =>
        history.Select(a => new AttemptDto
        {
            Tick = a.Tick,
            Outcome = a.Outcome.ToString(),
            Reason = a.Reason?.ToString(),
        }).ToList();

    private static TaskActionDto Capture(TaskAction action) =>
        action switch
        {
            Produce produce => new TaskActionDto
            {
                Kind = "produce",
                Schematic = produce.Schematic.Value,
                Runs = produce.Runs,
            },
            Transfer transfer => new TaskActionDto
            {
                Kind = "transfer",
                Item = transfer.Item.Value,
                Quantity = transfer.Quantity,
                From = transfer.From.Value,
                To = transfer.To.Value,
            },
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "Unknown task action."),
        };

    /// <summary>
    /// The belt as a sparse, position-ordered list, index 0 at the destination end. Empty slots are
    /// left out: the belt's size is <c>lengthTicks</c>, written beside it, so a reader rebuilds the
    /// padding and a diff between two saves shows the cargo that moved rather than the gaps around
    /// it.
    /// </summary>
    private static List<BeltSlotDto> Capture(IReadOnlyList<BeltSlot?> belt)
    {
        var slots = new List<BeltSlotDto>();
        for (var i = 0; i < belt.Count; i++)
        {
            if (belt[i] is not { } slot)
            {
                continue;
            }

            slots.Add(new BeltSlotDto
            {
                Position = i,
                Task = slot.Task.Value,
                Item = slot.Item.Value,
                Quantity = slot.Quantity,
            });
        }

        return slots;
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
                return new Produce(new SchematicId(read.Text(dto!.Schematic, $"{path}.action.schematic")), dto.Runs);
            case "transfer":
                return new Transfer(
                    new ItemId(read.Text(dto!.Item, $"{path}.action.item")),
                    dto.Quantity,
                    new StorageId(read.Text(dto.From, $"{path}.action.from")),
                    new StorageId(read.Text(dto.To, $"{path}.action.to")));
            case null:
                errors.Add(new SaveError($"{path}.action", "is required."));
                return null;
            default:
                errors.Add(new SaveError($"{path}.action.kind", $"'{dto!.Kind}' is not a task action."));
                return null;
        }
    }

    // ---- restore -----------------------------------------------------------------------------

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
            Compute = Compute(read.Branch(vesselDto.Compute, "vessel.compute"), "vessel.compute", read),
            Reservations = new ReservationLedger(),
            Preparation = Restore(vesselDto.Preparation, "vessel.preparation", read),
        };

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
                WorkRatePermille = read.Value(f.WorkRatePermille, $"{at}.workRatePermille"),
                EnergyEfficiencyPermille = read.Value(f.EnergyEfficiencyPermille, $"{at}.energyEfficiencyPermille"),
                IntegrityPermille = read.Value(f.IntegrityPermille, $"{at}.integrityPermille"),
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
                        Kits = read.Value(batch.Kits, $"{at}.batch.kits"),
                        Started = read.Value(batch.Started, $"{at}.batch.started"),
                    }
                    : null,
                Waiting = f.Waiting is { } waiting
                    ? new WaitingJob(
                        new SchematicId(read.Text(waiting.Recipe, $"{at}.waiting.recipe")),
                        read.Value(waiting.Batches, $"{at}.waiting.batches"))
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

            CheckRoom(facility, f, at, errors);

            foreach (var id in read.List(f.Queue, $"{at}.queue"))
            {
                facility.Queue.Add(new TaskId(id));
            }

            foreach (var id in read.List(f.Programs, $"{at}.programs"))
            {
                facility.Programs.Add(new ProgramInstanceId(id));
            }

            vessel.Facilities.Add(facility);
        }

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

        foreach (var sink in read.List(vesselDto.Sinks, "vessel.sinks"))
        {
            vessel.Sinks.Add(new PowerSinkId(sink));
        }

        var reservations = read.List(vesselDto.Reservations, "vessel.reservations");
        for (var i = 0; i < reservations.Count; i++)
        {
            var r = reservations[i];
            var at = $"vessel.reservations[{i}]";
            vessel.Reservations.Held.Add(new Reservation(
                new StorageId(read.Text(r.Storage, $"{at}.storage")),
                new ItemId(read.Text(r.Item, $"{at}.item")),
                read.Value(r.Quantity, $"{at}.quantity"),
                new ProgramInstanceId(read.Value(r.Owner, $"{at}.owner"))));
        }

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
                CompletedRuns = read.Value(t.CompletedRuns, $"{at}.completedRuns"),
                RunActive = read.Value(t.RunActive, $"{at}.runActive"),
                RunAwaitingDeposit = read.Value(t.RunAwaitingDeposit, $"{at}.runAwaitingDeposit"),
                WorkDoneThisRun = read.Value(t.WorkDoneThisRun, $"{at}.workDoneThisRun"),
                EnergyChargedThisRun = read.Value(t.EnergyChargedThisRun, $"{at}.energyChargedThisRun"),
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
            if (task.Purpose != HaulPurpose.None && action is Produce)
            {
                errors.Add(new SaveError($"{at}.purpose", $"is {task.Purpose}, and only a transfer is a haul."));
            }

            task.RestoreHistory(Restore(t.History, $"{at}.history", read));
            tasks.Add(task);
        }

        foreach (var id in read.List(tasksDto.Retired, "tasks.retired"))
        {
            tasks.Retire(new TaskId(id));
        }

        var progress = read.Branch(dto.Progress, "progress");
        var ordersDto = read.Branch(dto.Orders, "orders");
        var missionsDto = read.Branch(dto.Missions, "missions");
        var alertsDto = read.Branch(dto.Alerts, "alerts");
        var journalDto = read.Branch(dto.Journal, "journal");
        var robotsDto = read.Branch(dto.Robots, "robots");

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
            Robots = new RobotLedger
            {
                NextRobotId = robotsDto is null ? 0 : read.Value(robotsDto.NextRobotId, "robots.nextRobotId"),
            },
            StoryLocks = read.Value(dto.StoryLocks, "storyLocks"),
            StoryFlags = StoryFlags(dto.StoryFlags, read, errors),
            Case = new CaseLedger(),
        };

        RestorePrograms(dto.Programs, state, read, errors);
        RestoreLaunchPrograms(dto.LaunchPrograms, state, read, errors);

        if (progress is not null)
        {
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

        if (ordersDto is not null)
        {
            Restore(ordersDto, state, read, errors);
        }

        var missionDtos = missionsDto is null ? Array.Empty<MissionDto>() : read.List(missionsDto.Missions, "missions.missions");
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

            foreach (var robot in read.List(m.Group, $"{at}.group"))
            {
                mission.Group.Add(new RobotId(robot));
            }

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

            state.Missions.Missions.Add(mission);
        }

        var alertDtos = alertsDto is null ? Array.Empty<AlertDto>() : read.List(alertsDto.Alerts, "alerts.alerts");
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

        var eventDtos = journalDto is null ? Array.Empty<EventDto>() : read.List(journalDto.Events, "journal.events");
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

        var robotDtos = robotsDto is null ? Array.Empty<RobotDto>() : read.List(robotsDto.Robots, "robots.robots");
        for (var i = 0; i < robotDtos.Count; i++)
        {
            var r = robotDtos[i];
            var at = $"robots.robots[{i}]";
            var robot = new Robot
            {
                Id = new RobotId(read.Value(r.Id, $"{at}.id")),
                Frame = new RobotFrameId(read.Text(r.Frame, $"{at}.frame")),
                NameOverride = r.NameOverride,
                IntegrityPermille = read.Value(r.IntegrityPermille, $"{at}.integrityPermille"),
                Group = r.Group is null ? null : new RobotGroupId(r.Group),
                OnMission = r.OnMission is { } mission ? new MissionId(mission) : null,
            };

            var sockets = read.List(r.Sockets, $"{at}.sockets");
            for (var j = 0; j < sockets.Count; j++)
            {
                robot.Sockets.Add(new RobotSocket(
                    new SocketId(read.Text(sockets[j].Socket, $"{at}.sockets[{j}].socket")),
                    new StorageId(read.Text(sockets[j].Storage, $"{at}.sockets[{j}].storage"))));
            }

            state.Robots.Robots.Add(robot);
        }

        return state;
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

    private static ComputeLedger Compute(BudgetDto? dto, string path, SaveFields read) => new()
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

    /// <summary>
    /// A storage, facility or route the scenario has and the save does not is content drift (K4).
    /// The save holds the vessel whole, and nothing builds or removes a node in play, so the only
    /// way to get here is a scenario that gained one after the save was written: K4's treatment
    /// lines were the first. Loading anyway would run a vessel without them and say nothing, and
    /// adding them would put lines aboard a campaign that never had them. Either is a decision a
    /// loader should not take quietly, so every missing node is listed instead, the same as
    /// <c>contentVersion</c> already refuses a save from other content.
    /// </summary>
    private static void CheckLayout(WorldState state, Scenario scenario, List<SaveError> errors)
    {
        var storages = state.Vessel.Storages.Select(s => s.Id).ToHashSet();
        var facilities = state.Vessel.Facilities.Select(f => f.Id).ToHashSet();
        var transports = state.Vessel.Transports.Select(t => t.Id).ToHashSet();

        foreach (var storage in scenario.Storages.Where(s => !storages.Contains(s.Id)))
        {
            errors.Add(new SaveError(
                "vessel.storages", $"the scenario has a storage '{storage.Id}' this save does not."));
        }

        foreach (var facility in scenario.Facilities.Where(f => !facilities.Contains(f.Id)))
        {
            errors.Add(new SaveError(
                "vessel.facilities", $"the scenario has a facility '{facility.Id}' this save does not."));
        }

        // A dock's hangar is the scenario's to say, as its layout is. A saved dock that names another
        // storage, or none, would load as a pad that refuses every launch with nothing said, so the
        // load names the dock instead. A save that is missing the facility is reported above.
        for (var i = 0; i < state.Vessel.Facilities.Count; i++)
        {
            var saved = state.Vessel.Facilities[i];
            var authored = scenario.Facilities.FirstOrDefault(f => f.Id == saved.Id);
            if (authored is not null && authored.Hangar != saved.Hangar)
            {
                errors.Add(new SaveError(
                    $"vessel.facilities[{i}].hangar",
                    $"'{saved.Id}' has hangar '{saved.Hangar?.Value ?? "(none)"}' where the scenario " +
                    $"says '{authored.Hangar?.Value ?? "(none)"}'."));
            }

            // Which slots open bare, and the line that supplies each, are the scenario's to say, as a
            // dock's hangar is. The prices are not compared: they are expected to be retuned, and a
            // game keeps the ones it began with (spec Decision 9).
            var supply = scenario.Unfinished?.Slots.FirstOrDefault(s => s.Facility == saved.Id)?.SupplyLine;
            if (authored is not null && supply != saved.Space.SupplyLine)
            {
                errors.Add(new SaveError(
                    $"vessel.facilities[{i}].space",
                    $"'{saved.Id}' has supply line '{saved.Space.SupplyLine?.Value ?? "(none)"}' where the " +
                    $"scenario says '{supply?.Value ?? "(none)"}'."));
            }
        }

        foreach (var route in scenario.Routes.Where(r => !transports.Contains(r.Id)))
        {
            errors.Add(new SaveError(
                "vessel.transports", $"the scenario has a route '{route.Id}' this save does not."));
        }

        // Story locks are the scenario's to say, as a dock's hangar is. A save that disagreed would
        // open the archive under a campaign that keeps it closed, or close it in Sandbox, with
        // nothing said, so the load names the scenario instead of taking either side.
        if (state.StoryLocks != scenario.StoryLocks)
        {
            errors.Add(new SaveError(
                "storyLocks",
                $"this save has story locks {OnOff(state.StoryLocks)} where scenario '{scenario.Id}' " +
                $"has them {OnOff(scenario.StoryLocks)}."));
        }

        static string OnOff(bool on) => on ? "on" : "off";
    }

    /// <summary>
    /// A space no play could have left is reported, never repaired, as any holding the world cannot
    /// back is. Each rule is one the engine leans on: fitting stops at the price and readies a space
    /// at it, so a space fitted past its price, or ready short of it, was not made by fitting; a
    /// price is fixed at the start, from a list of positive prices, so a bare space has none and one
    /// being prepared has one; commissioning waits for a ready space, so nothing stands in one that
    /// is not; a space is prepared through its supply line and the vessel's preparation, and fits
    /// nothing without them; and the count of starts prices the next one, so it is at least the
    /// spaces already started and at most the prices it indexes.
    /// </summary>
    private static void CheckSpaces(WorldState state, List<SaveError> errors)
    {
        var preparation = state.Vessel.Preparation;
        var started = 0;
        for (var i = 0; i < state.Vessel.Facilities.Count; i++)
        {
            var facility = state.Vessel.Facilities[i];
            var space = facility.Space;
            var at = $"vessel.facilities[{i}].space";
            var problem = space.State switch
            {
                _ when space.Price < 0 || space.Fitted < 0 || space.Fitted > space.Price =>
                    $"has {space.Fitted} fitted of a price of {space.Price}.",
                SpaceState.Ready when space.Fitted != space.Price =>
                    $"is ready with {space.Fitted} fitted of a price of {space.Price}.",
                SpaceState.Ready => null,
                _ when preparation is null => $"is {space.State} on a vessel with nothing to prepare.",
                _ when space.SupplyLine is null => $"is {space.State} with no supply line.",
                SpaceState.Bare when space.Price != 0 || space.Fitted != 0 =>
                    $"is bare with a price of {space.Price} fixed, which only a start fixes.",
                SpaceState.Preparing when space.Price == 0 => "is being prepared at a price of nothing.",
                _ => null,
            };

            if (problem is not null)
            {
                errors.Add(new SaveError(at, $"'{facility.Id}' {problem}"));
            }

            if (facility.Built && space.State != SpaceState.Ready)
            {
                errors.Add(new SaveError(at, $"'{facility.Id}' is built in a space that is {space.State}."));
            }

            if (space.SupplyLine is not null && space.State != SpaceState.Bare)
            {
                started++;
            }
        }

        if (preparation is not null && (preparation.Started < started || preparation.Started > preparation.Prices.Count))
        {
            errors.Add(new SaveError(
                "vessel.preparation.started",
                $"is {preparation.Started}, where {started} spaces have been started and " +
                $"{preparation.Prices.Count} prices are listed."));
        }
    }

    /// <summary>
    /// An item somewhere it is not accepted is content drift (launch holoscreen Decision 2): stock in
    /// such a storage, cargo on a belt bound for one, or a transfer task naming one. This is what a
    /// catalog edit that turns an existing item into a bot looks like to a campaign already holding
    /// it in Resource Storage. Every reference is listed, and nothing is moved or dropped, because either would be the vessel silently
    /// changing what material it owns across a load. It asks <see cref="ItemAcceptance"/>, the
    /// engine's own question, so no tier is checked at load that the engine does not enforce, or
    /// the other way round. Run after <see cref="CheckDrift"/> has passed, so every archetype it
    /// reads exists.
    /// </summary>
    private static void CheckAcceptance(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        var acceptance = ItemAcceptance.For(
            catalog,
            state.Vessel.Facilities.Select(f => (f.LocalStorage, catalog.Facility(f.Archetype)!.Type, f.Hangar)));

        for (var i = 0; i < state.Vessel.Storages.Count; i++)
        {
            var storage = state.Vessel.Storages[i];
            foreach (var stock in storage.Stock)
            {
                if (stock.Amount > 0 && !acceptance.Accepts(storage.Id, stock.Item))
                {
                    errors.Add(new SaveError(
                        $"vessel.storages[{i}].stock", acceptance.Refusal(stock.Item, storage.Id)));
                }
            }
        }

        for (var i = 0; i < state.Vessel.Transports.Count; i++)
        {
            var line = state.Vessel.Transports[i];
            for (var j = 0; j < line.Belt.Count; j++)
            {
                if (line.Belt[j] is { } slot && !acceptance.Accepts(line.To, slot.Item))
                {
                    errors.Add(new SaveError(
                        $"vessel.transports[{i}].belt[{j}].item", acceptance.Refusal(slot.Item, line.To)));
                }
            }
        }

        for (var i = 0; i < state.Tasks.All.Count; i++)
        {
            if (state.Tasks.All[i].Script.Action is Transfer transfer && !acceptance.Accepts(transfer.To, transfer.Item))
            {
                errors.Add(new SaveError(
                    $"tasks.tasks[{i}].action", acceptance.Refusal(transfer.Item, transfer.To)));
            }
        }
    }

    /// <summary>
    /// What a facility's queue may hold. A room's holds nothing (ruling R30): it runs its program and
    /// never reads a queue, so a task there is work no tick reaches, and the room's changeover is its
    /// program's and is not checked here. One that is not a room holds at most its standing order
    /// (ruling R31, Task 12 fix round 1): one production of the recipe it is set up for, with no run
    /// count, and it never changes over. Its step starts the first task in its queue and nothing else
    /// (<c>StepProducer</c>), so a second task, a finite one, or one of another recipe would be work no
    /// tick ever reaches, and a changeover under way one no tick ever ends. Each is a state play cannot
    /// leave, so it is refused by path rather than run as something else.
    /// </summary>
    private static void CheckQueue(WorldState state, FacilityInstance facility, bool room, string at, List<SaveError> errors)
    {
        if (room)
        {
            if (facility.Queue.Count > 0)
            {
                errors.Add(new SaveError(
                    $"{at}.queue", $"'{facility.Id}' is a room, which runs its program and holds no queue."));
            }

            return;
        }

        if (facility.SwitchOverRemaining > 0)
        {
            errors.Add(new SaveError(
                $"{at}.switchOverRemaining", $"'{facility.Id}' is not a room and never changes over."));
        }

        var standingOnly = facility.Queue.Count == 0
            || (facility.Queue.Count == 1
                && state.Tasks.Task(facility.Queue[0]) is { Script.Action: Produce { Runs: null } produce }
                && produce.Schematic == facility.Configured);
        if (!standingOnly)
        {
            errors.Add(new SaveError(
                $"{at}.queue",
                $"'{facility.Id}' is not a room and holds at most its standing order: one production of the recipe it is set up for, with no run count."));
        }
    }

    /// <summary>
    /// Every id the world names, checked against the catalog it will run on. Reported together:
    /// a campaign that has drifted from its content has usually drifted in more than one place,
    /// and finding out one id at a time is finding out slowly.
    /// </summary>
    private static void CheckDrift(WorldState state, ContentCatalog catalog, List<SaveError> errors)
    {
        // A flag no site waits for is one the catalog lost (an `unlock` renamed or removed). Each is
        // listed, never dropped: dropping one would close again a site the player already opened
        // the day the content puts the name back.
        foreach (var flag in state.StoryFlags)
        {
            if (catalog.Strata.All(s => s.Unlock != flag))
            {
                errors.Add(new SaveError(
                    "storyFlags", $"no site in the catalog loaded waits for the story flag '{flag}'."));
            }
        }

        for (var i = 0; i < state.Vessel.Storages.Count; i++)
        {
            var storage = state.Vessel.Storages[i];
            if (catalog.Storage(storage.Archetype) is null)
            {
                errors.Add(new SaveError(
                    $"vessel.storages[{i}].archetype",
                    $"no storage archetype '{storage.Archetype}' in the catalog loaded."));
            }

            foreach (var stock in storage.Stock)
            {
                if (catalog.Item(stock.Item) is null)
                {
                    errors.Add(new SaveError(
                        $"vessel.storages[{i}].stock",
                        $"no item '{stock.Item}' in the catalog loaded."));
                }
            }
        }

        for (var i = 0; i < state.Vessel.Facilities.Count; i++)
        {
            var facility = state.Vessel.Facilities[i];
            if (catalog.Facility(facility.Archetype) is null)
            {
                errors.Add(new SaveError(
                    $"vessel.facilities[{i}].archetype",
                    $"no facility archetype '{facility.Archetype}' in the catalog loaded."));
            }

            if (facility.Hangar is { } hangar && state.Vessel.Storages.All(s => s.Id != hangar))
            {
                errors.Add(new SaveError(
                    $"vessel.facilities[{i}].hangar",
                    $"'{facility.Id}' names a hangar '{hangar}' the vessel has no storage for."));
            }

            if (facility.Configured is { } configured
                && !catalog.Schematics.TryGet(configured, out _))
            {
                errors.Add(new SaveError(
                    $"vessel.facilities[{i}].configured",
                    $"no schematic '{configured}' in the catalog loaded."));
            }

            // A program the catalog lost, or one of another kind, is listed, never swapped for the kind's
            // first: the room would then call and send home by rules the player never chose. None at all
            // is right only for a facility no program may touch.
            if (ProgramDrift(catalog, state, facility) is { } drift)
            {
                errors.Add(new SaveError($"vessel.facilities[{i}].program", drift));
            }

            if (facility.Waiting is { } waiting
                && (catalog.Facility(facility.Archetype) is not { } waits || !EngineOrderWorld.IsRoom(waits)
                    || !catalog.Schematics.TryGet(waiting.Recipe, out var wanted) || wanted.RequiredFacilityType != waits.Type))
            {
                errors.Add(new SaveError(
                    $"vessel.facilities[{i}].waiting", $"'{facility.Id}' waits to run '{waiting.Recipe}', which it cannot."));
            }

            // Waiting scrap is put down by the room's own step, as the catalog's Scrap item, and by
            // nothing else. On content that marks no scrap item the room's first tick would name an
            // item that is not there; on a pad or the extractor nothing would ever step it, and the
            // scrap would sit outside every ledger the player reads. Neither is a state play can
            // leave (only a cancel of a factory's run makes scrap), so both are reported here and the
            // load is refused, rather than the first tick throwing.
            if (facility.PendingScrap > 0)
            {
                if (catalog.Scrap is null)
                {
                    errors.Add(new SaveError(
                        $"vessel.facilities[{i}].pendingScrap",
                        $"'{facility.Id}' has scrap waiting and the catalog loaded marks no item as scrap."));
                }

                if (catalog.Facility(facility.Archetype) is { } archetype && !EngineOrderWorld.IsRoom(archetype))
                {
                    errors.Add(new SaveError(
                        $"vessel.facilities[{i}].pendingScrap",
                        $"'{facility.Id}' has scrap waiting and is not a room; only a room puts scrap down."));
                }
            }

            if (catalog.Facility(facility.Archetype) is { } kind)
            {
                CheckQueue(state, facility, EngineOrderWorld.IsRoom(kind), $"vessel.facilities[{i}]", errors);
            }

            if (facility.Missing is { } lacking && catalog.Item(lacking.Item) is null)
            {
                errors.Add(new SaveError(
                    $"vessel.facilities[{i}].missing.item",
                    $"no item '{lacking.Item}' in the catalog loaded."));
            }

            if (facility.Space.SupplyLine is { } supply && state.Vessel.Transports.All(t => t.Id != supply))
            {
                errors.Add(new SaveError(
                    $"vessel.facilities[{i}].space.supplyLine",
                    $"'{facility.Id}' names a supply line '{supply}' the vessel has no line for."));
            }
        }

        for (var i = 0; i < state.Orders.All.Count; i++)
        {
            var order = state.Orders.All[i];
            if (catalog.Item(order.Goal.Item) is null)
            {
                errors.Add(new SaveError($"orders.orders[{i}].goalItem", $"no item '{order.Goal.Item}' in the catalog loaded."));
            }

            if (order.Destination is { } destination && state.Vessel.Storages.All(s => s.Id != destination))
            {
                errors.Add(new SaveError($"orders.orders[{i}].destination", $"names no storage '{destination}' aboard."));
            }

            if (order.AssemblyTarget is { } target && state.Vessel.Facilities.All(f => f.Id != target))
            {
                errors.Add(new SaveError($"orders.orders[{i}].assemblyTarget", $"names no facility '{target}' aboard."));
            }

            // A job runs in its room for good (Decision 2), so a job in a facility that is no room, or in a
            // room of the wrong kind for its recipe, would be called for, set stock aside and never run: the
            // order would wait for ever on work the placing of an order refuses (final fix wave, item 6).
            foreach (var job in order.Jobs)
            {
                if (state.Tasks.Task(job) is not { Script.Action: Produce produce } task
                    || !catalog.Schematics.TryGet(produce.Schematic, out var schematic))
                {
                    continue;
                }

                if (state.Vessel.Facilities.FirstOrDefault(f => f.Id == task.ExecutorId) is not { } room
                    || catalog.Facility(room.Archetype) is not { } kind
                    || !EngineOrderWorld.IsRoom(kind)
                    || kind.Type != schematic.RequiredFacilityType)
                {
                    errors.Add(new SaveError(
                        $"orders.orders[{i}].jobs",
                        $"job {job} runs '{produce.Schematic}' in '{task.ExecutorId}', which is no room that can run it."));
                }
            }
        }

        for (var i = 0; i < state.Programs.Written.Count; i++)
        {
            var written = state.Programs.Written[i];
            if (written.For.Bot is { } bot && catalog.Item(bot) is not { Bot: true })
            {
                errors.Add(new SaveError($"programs[{i}].for", $"no bot '{bot}' in the catalog loaded."));
                continue;
            }

            errors.AddRange(Programs.ProgramCheck.Faults(written.For, written.Rules, catalog.Items, catalog.Schematics.All, catalog.TargetKinds)
                .Select(f => new SaveError($"programs[{i}].{f.Path}", f.Message)));
        }

        // A batch for no order's job is one the room's program chose, by a recipe the room can run.
        for (var i = 0; i < state.Vessel.Facilities.Count; i++)
        {
            var facility = state.Vessel.Facilities[i];
            if (facility.Batch is { } batch && state.Orders.Owning(batch.Job) is null
                && state.Tasks.Task(batch.Job) is { Script.Action: Produce produce }
                && catalog.Schematics.TryGet(produce.Schematic, out var made)
                && catalog.Facility(facility.Archetype) is { } kind
                && (!EngineOrderWorld.IsRoom(kind) || made.RequiredFacilityType != kind.Type))
            {
                errors.Add(new SaveError(
                    $"vessel.facilities[{i}].batch.job",
                    $"job {batch.Job} runs '{produce.Schematic}' in '{facility.Id}' for no order, which only a room that can run it does."));
            }
        }

        // The preparation's material is what a start prices and fitting takes, and its lines are
        // what readying a space leaves alone: a material the catalog lost, or a line the vessel
        // lacks, is listed rather than left to the first start or the first ready space.
        if (state.Vessel.Preparation is { } preparation)
        {
            if (catalog.Item(preparation.Material) is null)
            {
                errors.Add(new SaveError(
                    "vessel.preparation.material", $"no item '{preparation.Material}' in the catalog loaded."));
            }

            foreach (var line in preparation.LinesLeftUnbuilt.Where(l => state.Vessel.Transports.All(t => t.Id != l)))
            {
                errors.Add(new SaveError(
                    "vessel.preparation.linesLeftUnbuilt", $"names no line '{line}' aboard."));
            }
        }

        for (var i = 0; i < state.Vessel.Transports.Count; i++)
        {
            var line = state.Vessel.Transports[i];
            if (catalog.Transport(line.Archetype) is null)
            {
                errors.Add(new SaveError(
                    $"vessel.transports[{i}].archetype",
                    $"no transport archetype '{line.Archetype}' in the catalog loaded."));
            }

            // Cargo in flight is material the vessel owns. An item the catalog has dropped is
            // reported here rather than left on the belt, where the first delivery would try to
            // deposit something that no longer has a capacity.
            for (var j = 0; j < line.Belt.Count; j++)
            {
                if (line.Belt[j] is { } slot && catalog.Item(slot.Item) is null)
                {
                    errors.Add(new SaveError(
                        $"vessel.transports[{i}].belt[{j}].item",
                        $"no item '{slot.Item}' in the catalog loaded."));
                }
            }
        }

        for (var i = 0; i < state.Vessel.Sinks.Count; i++)
        {
            if (catalog.Sinks.All(s => s.Id != state.Vessel.Sinks[i]))
            {
                errors.Add(new SaveError(
                    $"vessel.sinks[{i}]",
                    $"no power sink '{state.Vessel.Sinks[i]}' in the catalog loaded."));
            }
        }

        for (var i = 0; i < state.Tasks.All.Count; i++)
        {
            var task = state.Tasks.All[i];
            switch (task.Script.Action)
            {
                case Produce produce when !catalog.Schematics.TryGet(produce.Schematic, out _):
                    errors.Add(new SaveError(
                        $"tasks.tasks[{i}].action.schematic",
                        $"no schematic '{produce.Schematic}' in the catalog loaded."));
                    break;
                case Transfer transfer when catalog.Item(transfer.Item) is null:
                    errors.Add(new SaveError(
                        $"tasks.tasks[{i}].action.item",
                        $"no item '{transfer.Item}' in the catalog loaded."));
                    break;
            }
        }

        // An expedition away is material the vessel owns, and its return reads the site's yields
        // off the catalog. A site, pad, hold or item that is gone is reported here, never left for
        // the return to trip over or the mission to be dropped in silence: either would be a
        // vessel losing a bot across a load with nothing said.
        for (var i = 0; i < state.Missions.Missions.Count; i++)
        {
            var mission = state.Missions.Missions[i];
            var at = $"missions.missions[{i}]";
            if (catalog.Stratum(mission.Target) is null)
            {
                errors.Add(new SaveError($"{at}.target", $"no site '{mission.Target}' in the catalog loaded."));
            }

            if (state.Vessel.Facilities.All(f => f.Id != mission.Dock))
            {
                errors.Add(new SaveError($"{at}.dock", $"names no facility '{mission.Dock}'."));
            }

            if (state.Vessel.Storages.All(s => s.Id != mission.Destination))
            {
                errors.Add(new SaveError($"{at}.destination", $"names no storage '{mission.Destination}'."));
            }

            for (var j = 0; j < mission.Manifest.Count; j++)
            {
                if (catalog.Item(mission.Manifest[j].Item) is null)
                {
                    errors.Add(new SaveError(
                        $"{at}.manifest[{j}].item", $"no item '{mission.Manifest[j].Item}' in the catalog loaded."));
                }
            }

            // A field trip with no seed has no field to fly, and any made up here would not be the one it left for. A seed at
            // a timed site is a trip launched under other rules.
            if (catalog.Stratum(mission.Target) is { } site && (site.Field is null) != (mission.FieldSeed is null))
            {
                errors.Add(new SaveError($"{at}.fieldSeed", mission.FieldSeed is null
                    ? $"is required: {site.Label} is a rock field, grown from the seed its launch drew."
                    : $"is {mission.FieldSeed}, but {site.Label} is no rock field and grows none."));
            }

            // Each bay's copy must still be a program the language can run, for the bot the mission carries; the
            // crew is one program per bot at a field and none elsewhere, or the run would fly a crew nobody launched.
            var bots = mission.Manifest.Where(a => catalog.Item(a.Item) is { Bot: true }).Sum(a => a.Quantity) / Units.MilliPerUnit;
            var field = catalog.Stratum(mission.Target) is { Field: not null } && bots > 0;
            if (mission.Crew.Count != (field ? bots : 0))
            {
                errors.Add(new SaveError($"{at}.crew",
                    $"names {mission.Crew.Count} programs for a crew of {(field ? bots : 0)} that flies one each."));
            }

            // One bay per bot, going up, each one the pad's craft has: the run numbers its bots by them, and a bay out of
            // order or past the craft would fly a crew the launch screen never showed.
            var crewCount = Math.Max(1, bots);
            var craftBays = state.Vessel.Facilities.FirstOrDefault(f => f.Id == mission.Dock) is { } dock
                ? Math.Max(1, catalog.Facility(dock.Archetype)?.CraftBays ?? 1)
                : int.MaxValue;
            if (mission.Bays.Count != crewCount
                || mission.Bays.Zip(mission.Bays.Skip(1)).Any(pair => pair.Second <= pair.First)
                || mission.Bays.Any(bay => bay < 1 || bay > craftBays))
            {
                errors.Add(new SaveError($"{at}.bays",
                    $"names bays {string.Join(", ", mission.Bays)} for a crew of {crewCount}; each bot needs its own bay of 1 to {craftBays}, going up."));
            }

            for (var j = 0; j < mission.Crew.Count; j++)
            {
                var flown = mission.Crew[j];
                errors.AddRange(Programs.ProgramCheck.Faults(flown.For, flown.Rules, catalog.Items, catalog.Schematics.All, catalog.TargetKinds)
                    .Select(f => new SaveError($"{at}.crew[{j}].{f.Path}", f.Message)));
                if (!flown.For.IsBot || mission.Manifest.All(a => a.Item != flown.For.Bot))
                {
                    errors.Add(new SaveError($"{at}.crew[{j}].for", $"is for {flown.For}, which is not the bot this trip carries."));
                }
            }
        }

        // A launch program for a bot or a program that is gone would send the next crew on nothing.
        var launch = state.LaunchPrograms.OrderBy(p => p.Key.Value, StringComparer.Ordinal).ToList();
        for (var i = 0; i < launch.Count; i++)
        {
            var (bot, id) = (launch[i].Key, launch[i].Value);
            if (catalog.Item(bot) is not { Bot: true })
            {
                errors.Add(new SaveError($"launchPrograms[{i}].bot", $"no bot '{bot}' in the catalog loaded."));
            }
            else if (state.ProgramOf(catalog, id) is not { } program)
            {
                errors.Add(new SaveError($"launchPrograms[{i}].program", id.IsWritten
                    ? $"no program '{id}' in this save."
                    : $"no program '{id}' in the catalog loaded."));
            }
            else if (program.For != Programs.ProgramFor.OfBot(bot))
            {
                errors.Add(new SaveError($"launchPrograms[{i}].program", $"program '{id}' is for {program.For}, and '{bot}' is not one."));
            }
        }

        foreach (var unlocked in state.Progress.UnlockedSchematics.OrderBy(s => s.Value, StringComparer.Ordinal))
        {
            if (!catalog.Schematics.TryGet(unlocked, out _))
            {
                errors.Add(new SaveError(
                    "progress.unlockedSchematics",
                    $"no schematic '{unlocked}' in the catalog loaded."));
            }
        }
    }
}
