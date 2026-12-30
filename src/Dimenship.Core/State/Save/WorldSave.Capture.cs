using Dimenship.Core.Content;
using Dimenship.Core.Content.Json;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.State.Save;

/// <summary>
/// The world as its saved form: one method per part of the state, and no decision in any of them. A field left out here
/// is one a loaded campaign quietly starts again from its default, which <c>DeterminismSurvivesASave</c> is there to catch.
/// </summary>
public static partial class WorldSave
{
    private static WorldStateDto Capture(WorldState state) => new()
    {
        ScenarioId = state.ScenarioId,
        Clock = new ClockDto
        {
            Tick = state.Clock.Tick,
            AutoPauseOnCriticalAlert = state.Clock.AutoPauseOnCriticalAlert,
        },
        RandomStreams = state.Random.Streams.ToArray(),
        Vessel = Capture(state.Vessel),
        Tasks = new TasksDto
        {
            NextTaskId = state.Tasks.NextTaskId,
            Tasks = state.Tasks.All.Select(Capture).ToList(),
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
            Orders = state.Orders.All.Select(Capture).ToList(),
            Ranked = state.Orders.Ranked.Select(o => o.Id.Value).ToList(),
        },
        Missions = new MissionsDto
        {
            NextMissionId = state.Missions.NextMissionId,
            Missions = state.Missions.Missions.Select(Capture).ToList(),
        },
        Bots = new BotsDto
        {
            NextBotId = state.Bots.NextBotId,
            Serials = state.Bots.NextSerial
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => new BotSerialDto { Letters = pair.Key, Last = pair.Value })
                .ToList(),
            Bots = state.Bots.Bots.Select(b => new BotDto
            {
                Id = b.Id.Value,
                Build = Capture(b.Build),
                Letters = b.Letters,
                Serial = b.Serial,
                Name = b.Name,
                Program = b.Program?.Value,
                Hangar = b.Hangar?.Value,
                Mission = b.Mission?.Value,
                Factory = b.Factory?.Value,
            }).ToList(),
            Homebound = state.Bots.Homebound.Select(h => new HomeboundDto
            {
                Hangar = h.Hangar.Value,
                Frame = h.Frame.Value,
                Design = h.Design is { } design ? Capture(design) : null,
                Bot = h.Bot?.Value,
            }).ToList(),
        },
        Alerts = new AlertsDto
        {
            NextAlertId = state.Alerts.NextAlertId,
            Alerts = state.Alerts.Alerts.Select(Capture).ToList(),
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
        NewBotPrograms = state.NewBotPrograms
            .OrderBy(pair => pair.Key.Value, StringComparer.Ordinal)
            .Select(pair => new NewBotProgramDto { Purpose = pair.Key.Value, Program = pair.Value.Value })
            .ToList(),

        // In the order found, which play made the same whatever machine it ran on.
        Finds = state.Finds.Select(f => new FindDto { Id = f.Id.Value, Trip = f.Trip.Value }).ToList(),

        // Written even when empty, and sorted here rather than left to the set's comparer, as
        // progress.flags is, so two saves of one world are byte-identical whatever the set was
        // built with.
        StoryLocks = state.StoryLocks,
        StoryFlags = state.StoryFlags.OrderBy(s => s, StringComparer.Ordinal).ToList(),
    };

    private static VesselDto Capture(VesselState vessel) => new()
    {
        Hold = vessel.Hold.Value,
        Storages = vessel.Storages.Select(s => new StorageDto
        {
            Id = s.Id.Value,
            Archetype = s.Archetype.Value,
            NameOverride = s.NameOverride,
            Stock = s.Stock
                .Select(x => new StoredItemDto { Item = x.Item.Value, Amount = x.Amount })
                .ToList(),
        }).ToList(),
        Facilities = vessel.Facilities.Select(Capture).ToList(),
        Transports = vessel.Transports.Select(Capture).ToList(),
        Reactors = vessel.Reactors.Select(Capture).ToList(),
        Sinks = vessel.Sinks.Select(s => s.Value).ToList(),
        Energy = new BudgetDto
        {
            Capacity = vessel.Energy.Capacity,
            DrawLastTick = vessel.Energy.DrawLastTick,
            CapHits = vessel.Energy.CapHits,
            StarvedTicks = vessel.Energy.StarvedTicks,
        },
        Preparation = vessel.Preparation is { } preparation
            ? new PreparationDto
            {
                Material = preparation.Material.Value,
                Prices = preparation.Prices.ToList(),
                LinesLeftUnbuilt = preparation.LinesLeftUnbuilt.Select(l => l.Value).ToList(),
                Started = preparation.Started,
            }
            : null,
        Computer = vessel.Computer is { } computer
            ? new ComputerDto
            {
                Model = computer.Model.Value,
                SimulationOpen = computer.SimulationOpen,
                PowerDrawLastTick = computer.PowerDrawLastTick,
                ScanDone = computer.ScanDone,
                Found = computer.Found is { } found ? new FoundSiteDto { Site = found.Site.Value, FoundAtTick = found.FoundAtTick } : null,
            }
            : null,
    };

    private static FacilityDto Capture(FacilityInstance f) => new()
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
        Configured = f.Configured?.Value,
        SwitchOverRemaining = f.SwitchOverRemaining,
        SwitchTarget = f.SwitchTarget?.Value,
        Queue = f.Queue.Select(t => t.Value).ToList(),
        Current = f.Current?.Value,
        Status = f.Status.ToString(),
        BlockReason = f.BlockReason?.ToString(),
        PowerDrawLastTick = f.PowerDrawLastTick,
        Utilization = Capture(f.Utilization),
        Program = f.Program?.Value,
        Batch = f.Batch is { } batch
            ? new BatchDto { Job = batch.Job.Value, Lots = batch.Lots, StartedLots = batch.StartedLots, AskedAtTick = batch.AskedAtTick }
            : null,
        ProgramTasks = f.Standing.Select(t => new ProgramTaskDto { Recipe = t.Recipe.Value, Lots = t.Lots }).ToList(),
        PendingScrap = f.PendingScrap,
        Wait = f.Wait.ToString(),
        Missing = f.Missing is { } missing ? Capture(missing) : null,
        SomebodyIsMakingIt = f.SomebodyIsMakingIt,
    };

    private static TransportDto Capture(TransportInstance t) => new()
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
    };

    private static ReactorDto Capture(ReactorInstance r) => new()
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
    };

    private static TaskDto Capture(TaskInstance t) => new()
    {
        Id = t.Id.Value,
        Executor = t.ExecutorId.Value,
        Action = Capture(t.Script.Action),
        State = t.State.ToString(),
        LotsDone = t.LotsDone,
        RunLots = t.RunLots,
        RunAwaitingDeposit = t.RunAwaitingDeposit,
        TicksDoneThisRun = t.TicksDoneThisRun,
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
    };

    private static OrderDto Capture(Order o) => new()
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
    };

    private static MissionDto Capture(Mission m) => new()
    {
        Id = m.Id.Value,
        Target = m.Target.Value,
        Kind = m.Kind.ToString(),
        Phase = m.Phase.ToString(),
        Dock = m.Dock.Value,
        DepartedAtTick = m.DepartedAtTick,
        ArrivesAtTick = m.ArrivesAtTick,
        Manifest = m.Manifest.Select(Capture).ToList(),
        Crew = m.Crew.Select(ProgramDto).ToList(),
        Bays = m.Bays.ToList(),
        Bots = m.Bots.Select(b => b.Value).ToList(),
        Builds = m.Builds.Select(Capture).ToList(),
        Names = m.Names.ToList(),
        Destination = m.Destination.Value,
        FieldSeed = m.FieldSeed,
    };

    private static ItemAmountDto Capture(ItemAmount amount) => new() { Item = amount.Item.Value, Quantity = amount.Quantity };

    private static BotBuildDto Capture(BotBuild build) => new()
    {
        Frame = build.Frame.Value,
        Sockets = build.Sockets.Select(s => new SocketFittingDto { Socket = s.Socket, Fitting = s.Fitting?.Value, Broken = s.Broken }).ToList(),
    };

    private static BotDesignDto Capture(BotDesign design) => new() { Build = Capture(design.Build), Program = design.Program?.Value };

    private static AlertDto Capture(Alert a) => new()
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
    };

    /// <summary>A program in its saved form: id, label, what it is for and its rules as the content writes them.</summary>
    private static WrittenProgramDto ProgramDto(Programs.FacilityProgram program) => new()
    {
        Id = program.Id.Value,
        Label = program.Label,
        For = program.For.ToString(),
        Rules = ProgramJson.Write(program.Rules),
    };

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
                Lots = produce.Lots,
            },
            Transfer transfer => new TaskActionDto
            {
                Kind = "transfer",
                Item = transfer.Item.Value,
                Quantity = transfer.Quantity,
                From = transfer.From.Value,
                To = transfer.To.Value,
            },
            Assemble assemble => new TaskActionDto { Kind = "assemble", Design = Capture(assemble.Design) },
            Refit refit => new TaskActionDto
            {
                Kind = "refit",
                Bot = refit.Bot.Value,
                FromBuild = Capture(refit.From),
                ToBuild = Capture(refit.To),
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
}
