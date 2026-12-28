using System.Text.Json.Serialization;
using Dimenship.Core.Content.Json;

namespace Dimenship.Core.State.Save;

// The shape a save has on disk. One DTO per state type, mirroring the tree rather than reusing it,
// for two reasons.
//
// The state types are mutable classes with construction rules the engine relies on — required
// members, collections that own their own ordering — and a serializer that reached into them would
// quietly become a second way to build a world. And the save is a format with a version, which
// means it has to be able to differ from the tree: the day a field moves, the old shape still has
// to be readable, and it can only be readable if it was written down somewhere.
//
// Everything is nullable so a missing field is a reported error rather than a silent default, on
// the same terms as the content loader. Sets are written sorted, so two saves of one world are
// byte-identical and a diff between two saves means something.

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SaveEnvelope
{
    /// <summary>
    /// The format's own version. It lives here and not inside the world, because it describes the
    /// file rather than the vessel — holding it in both places is holding two answers to one
    /// question, and the day they disagree nothing can say which is right.
    /// </summary>
    public int? SaveVersion { get; init; }

    /// <summary>Which catalog this world was played against. Compared, never absorbed.</summary>
    public string? ContentVersion { get; init; }

    /// <summary>The tick this was written at. A save browser reads it without parsing the world.</summary>
    public long? SavedAtTick { get; init; }

    public WorldStateDto? State { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WorldStateDto
{
    /// <summary>
    /// Pinned by id and re-read from content on every load, never copied in. That is what lets an
    /// edited layout reach a campaign already in progress.
    /// </summary>
    public string? ScenarioId { get; init; }

    public ClockDto? Clock { get; init; }

    public ulong[]? RandomStreams { get; init; }

    public VesselDto? Vessel { get; init; }

    public TasksDto? Tasks { get; init; }

    public ProgressDto? Progress { get; init; }

    /// <summary>The room programs' orders and their rank (version 7).</summary>
    public OrdersDto? Orders { get; init; }

    public MissionsDto? Missions { get; init; }

    /// <summary>Who each of the vessel's bots is (version 16).</summary>
    public BotsDto? Bots { get; init; }

    public AlertsDto? Alerts { get; init; }

    public JournalDto? Journal { get; init; }

    public long? NextProgramInstanceId { get; init; }

    /// <summary>The programs the player wrote, in the order written (version 9). Required, and empty when there are none.</summary>
    public IReadOnlyList<WrittenProgramDto>? Programs { get; init; }

    /// <summary>
    /// The program a new bot of each kind starts on, where the player set one, sorted by bot (version 16; until then
    /// <c>launchPrograms</c>). Required, and empty when none was set.
    /// </summary>
    public IReadOnlyList<NewBotProgramDto>? NewBotPrograms { get; init; }

    /// <summary>
    /// Whether the campaign's sites wait for their story flags, as its scenario says. Required; a
    /// value that disagrees with the scenario is drift, reported naming the scenario.
    /// </summary>
    public bool? StoryLocks { get; init; }

    /// <summary>
    /// The story flags recorded, sorted ordinally and written even when empty. Required; a flag no
    /// site's <c>unlock</c> names is drift, each one listed.
    /// </summary>
    public IReadOnlyList<string>? StoryFlags { get; init; }
}

/// <summary>
/// The clock, less its flow. Every load resumes paused: 0× is the one state where every action is
/// available, and a save that resumed at 4× would resume a vessel moving before its owner had
/// looked at it. The auto-pause preference is saved, because it is a preference the player set
/// rather than a speed they happened to leave running.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ClockDto
{
    public long? Tick { get; init; }

    public bool? AutoPauseOnCriticalAlert { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record VesselDto
{
    public string? Hold { get; init; }

    public IReadOnlyList<StorageDto>? Storages { get; init; }

    public IReadOnlyList<FacilityDto>? Facilities { get; init; }

    public IReadOnlyList<TransportDto>? Transports { get; init; }

    public IReadOnlyList<ReactorDto>? Reactors { get; init; }

    public IReadOnlyList<string>? Sinks { get; init; }

    public BudgetDto? Energy { get; init; }

    /// <summary>
    /// The preparation of bare slots (version 6). Null on a vessel with none, which is a value and
    /// not a gap; a space that is not ready on such a vessel is reported instead.
    /// </summary>
    public PreparationDto? Preparation { get; init; }

    /// <summary>
    /// The vessel's computer (version 20). Null on a vessel with none, which is a value and not a gap; where the scenario
    /// says otherwise it is reported.
    /// </summary>
    public ComputerDto? Computer { get; init; }
}

/// <summary>The vessel's computer: its model, whether a simulation is open on it and what the last tick charged for it (version 20). What is in use is worked out and never written.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ComputerDto
{
    public string? Model { get; init; }

    public bool? SimulationOpen { get; init; }

    public long? PowerDrawLastTick { get; init; }
}

/// <summary>
/// The vessel's preparation, copied from its scenario when the game began and saved rather than
/// re-read: the prices are indexed by starts the world has made, and a list read back from content
/// would re-price a campaign under way. A retuned price list is therefore not drift.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PreparationDto
{
    public string? Material { get; init; }

    /// <summary>In milli-units of the material, in the scenario's order, which <see cref="Started"/> indexes.</summary>
    public IReadOnlyList<long>? Prices { get; init; }

    /// <summary>In the scenario's order, as copied.</summary>
    public IReadOnlyList<string>? LinesLeftUnbuilt { get; init; }

    public int? Started { get; init; }
}

/// <summary>
/// One slot's space (version 6), on every facility.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SpaceDto
{
    /// <summary>By name.</summary>
    public string? State { get; init; }

    public long? Price { get; init; }

    public long? Fitted { get; init; }

    /// <summary>Null on a space that was never bare, which is a value and not a gap.</summary>
    public string? SupplyLine { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StoredItemDto
{
    public string? Item { get; init; }

    public long? Amount { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StorageDto
{
    public string? Id { get; init; }

    public string? Archetype { get; init; }

    public string? NameOverride { get; init; }

    public IReadOnlyList<StoredItemDto>? Stock { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record UtilizationDto
{
    public long? WindowTicks { get; init; }

    public long? BucketTicks { get; init; }

    public int? Head { get; init; }

    public long? Measured { get; init; }

    public long[]? Working { get; init; }

    public long[]? Idle { get; init; }

    public long[]? WaitingForDelivery { get; init; }

    public long[]? MissingMaterial { get; init; }

    public long[]? StorageFull { get; init; }

    public long[]? Throttled { get; init; }

    public long[]? SwitchingOver { get; init; }

    /// <summary>
    /// Appended after saves already existed. Missing reads as zeros, as every other array here
    /// does, because a save without it predates it rather than being damaged.
    /// </summary>
    public long[]? Held { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record FacilityDto
{
    public string? Id { get; init; }

    public string? Archetype { get; init; }

    public string? NameOverride { get; init; }

    public string? LocalStorage { get; init; }

    /// <summary>A mission dock's hangar (version 5). Null on every other facility, which is a value and not a gap.</summary>
    public string? Hangar { get; init; }

    public bool? Built { get; init; }

    /// <summary>Whether the hull around the slot can take a facility yet (version 6). Required on every facility.</summary>
    public SpaceDto? Space { get; init; }

    public string? Configured { get; init; }

    public long? SwitchOverRemaining { get; init; }

    public long? SwitchTarget { get; init; }

    public IReadOnlyList<long>? Queue { get; init; }

    public long? Current { get; init; }

    public string? Status { get; init; }

    public string? BlockReason { get; init; }

    public long? PowerDrawLastTick { get; init; }

    public UtilizationDto? Utilization { get; init; }

    /// <summary>The facility's program, by id; absent on one no program may touch, and on no other.</summary>
    public string? Program { get; init; }

    /// <summary>What the room has called and is making. Null when it has called nothing, which is a value and not a gap.</summary>
    public BatchDto? Batch { get; init; }

    /// <summary>The tasks its program has made and not begun, in the order its lines made them (version 15). Written empty when there is none.</summary>
    public IReadOnlyList<ProgramTaskDto>? ProgramTasks { get; init; }

    /// <summary>Scrap waiting to be put down, in milli-units (version 7).</summary>
    public long? PendingScrap { get; init; }

    /// <summary>Why the room is not working, by name (version 7). Required on every facility, a room or not.</summary>
    public string? Wait { get; init; }

    /// <summary>What the room's first job lacks while it waits on material; null otherwise, which is a value and not a gap.</summary>
    public ItemAmountDto? Missing { get; init; }

    /// <summary>Whether anything will make what the room lacks (version 7).</summary>
    public bool? SomebodyIsMakingIt { get; init; }
}

/// <summary>A task a facility's program made and has not begun: the recipe and its lots (version 15).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProgramTaskDto
{
    public string? Recipe { get; init; }

    public int? Lots { get; init; }
}

/// <summary>
/// One program the player wrote (version 9). Its rules are in the one form the shipped file has
/// (<see cref="ProgramJson"/>); its type is an enum's name, as every enum in a save is.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record WrittenProgramDto
{
    public string? Id { get; init; }

    public string? Label { get; init; }

    public string? For { get; init; }

    public IReadOnlyList<RuleDto>? Rules { get; init; }
}

/// <summary>The program a new bot of one purpose starts on (version 10; keyed by the purpose from 17).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record NewBotProgramDto
{
    public string? Purpose { get; init; }

    public string? Program { get; init; }
}

/// <summary>A room's batch: the job, the lots called for, and those started (version 7).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BatchDto
{
    public long? Job { get; init; }

    public int? Lots { get; init; }

    public int? StartedLots { get; init; }

    /// <summary>The tick it asked the computer for its micro-cores (version 20). Null on one that has not, or has started, which is a value and not a gap.</summary>
    public long? AskedAtTick { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TransportDto
{
    public string? Id { get; init; }

    public string? Archetype { get; init; }

    public string? NameOverride { get; init; }

    public string? From { get; init; }

    public string? To { get; init; }

    public bool? Built { get; init; }

    public long? ThroughputPermille { get; init; }

    public IReadOnlyList<long>? Queue { get; init; }

    public long? Current { get; init; }

    public long? LengthTicks { get; init; }

    /// <summary>
    /// What is on the belt, sparse and sorted by position, index 0 at the destination end. Sparse
    /// rather than an array with a null per empty slot, because most belts are mostly empty and a
    /// diff between two saves should show the cargo that moved, not the padding around it.
    /// </summary>
    public IReadOnlyList<BeltSlotDto>? Belt { get; init; }

    public long? LoadedLastTick { get; init; }

    public long? DeliveredLastTick { get; init; }

    public long? PowerDrawLastTick { get; init; }

    public string? Status { get; init; }

    public string? BlockReason { get; init; }
}

/// <summary>One tick of cargo on a belt, and how far along the belt it has got.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BeltSlotDto
{
    public long? Position { get; init; }

    public long? Task { get; init; }

    public string? Item { get; init; }

    public long? Quantity { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ReactorDto
{
    public string? Id { get; init; }

    public string? Archetype { get; init; }

    public string? NameOverride { get; init; }

    public bool? Built { get; init; }

    public long? IntegrityPermille { get; init; }

    public string? FuelStore { get; init; }

    public long? OutputPermille { get; init; }

    public IReadOnlyList<long>? Programs { get; init; }

    public string? Status { get; init; }

    public string? BlockReason { get; init; }

    public UtilizationDto? Utilization { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BudgetDto
{
    public long? Capacity { get; init; }

    public long? DrawLastTick { get; init; }

    public int? CapHits { get; init; }

    public int? StarvedTicks { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AttemptDto
{
    public long? Tick { get; init; }

    public string? Outcome { get; init; }

    public string? Reason { get; init; }
}

/// <summary>
/// Discriminated task action on disk. <see cref="Kind"/> is <c>produce</c>, <c>transfer</c>, <c>assemble</c> or
/// <c>refit</c>; the other fields belong to one kind and are null for the others.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskActionDto
{
    public string? Kind { get; init; }

    public string? Schematic { get; init; }

    public int? Lots { get; init; }

    public string? Item { get; init; }

    public long? Quantity { get; init; }

    public string? From { get; init; }

    public string? To { get; init; }

    /// <summary>What an <c>assemble</c> builds, and absent on anything else.</summary>
    public BotDesignDto? Design { get; init; }

    /// <summary>Whose fittings a <c>refit</c> changes, and absent on anything else.</summary>
    public long? Bot { get; init; }

    /// <summary>What that bot had as the refit was ordered. Not <see cref="From"/>, which is a storage.</summary>
    public BotBuildDto? FromBuild { get; init; }

    /// <summary>What it is to have.</summary>
    public BotBuildDto? ToBuild { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskDto
{
    public long? Id { get; init; }

    public string? Executor { get; init; }

    public TaskActionDto? Action { get; init; }

    public string? State { get; init; }

    public int? LotsDone { get; init; }

    public int? RunLots { get; init; }

    public bool? RunAwaitingDeposit { get; init; }

    public long? TicksDoneThisRun { get; init; }

    public long? MovedQuantity { get; init; }

    public long? LoadedQuantity { get; init; }

    public string? LastReason { get; init; }

    public long? PostponedAtTick { get; init; }

    /// <summary>
    /// Null is a value here, not an omission, exactly as it is for <see cref="PostponedAtTick"/>:
    /// a task not yet started has no start tick. A save from before the lifecycle ticks loads
    /// with all three null, which reads as "not known" rather than as tick zero.
    /// </summary>
    public long? EnqueuedAtTick { get; init; }

    public long? FirstStartedAtTick { get; init; }

    public long? CompletedAtTick { get; init; }

    /// <summary>What a kernel haul is for, by name (version 7); <c>None</c> on every other task. Required.</summary>
    public string? Purpose { get; init; }

    /// <summary>The job a call or return is for. Null on every other task, which is a value and not a gap.</summary>
    public long? ForJob { get; init; }

    /// <summary>The order a haul serves. Null on every other task, which is a value and not a gap.</summary>
    public long? ForOrder { get; init; }

    public IReadOnlyList<AttemptDto>? History { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TasksDto
{
    public long? NextTaskId { get; init; }

    public IReadOnlyList<TaskDto>? Tasks { get; init; }

    public IReadOnlyList<long>? Retired { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ProgressDto
{
    public IReadOnlyList<string>? UnlockedSchematics { get; init; }

    public IReadOnlyList<string>? DiscoveredItems { get; init; }

    public IReadOnlyList<string>? Flags { get; init; }
}

/// <summary>
/// The orders (version 7): every one the book keeps, in placing order, and the rank as the ids of the
/// unfinished ones, top first. The rank is its own list rather than a number on each order, because
/// it is one list in the world and a number per order is a second answer a hand edit could break.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OrdersDto
{
    public long? NextOrderId { get; init; }

    public IReadOnlyList<OrderDto>? Orders { get; init; }

    public IReadOnlyList<long>? Ranked { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OrderDto
{
    public long? Id { get; init; }

    public string? GoalItem { get; init; }

    public long? GoalQuantity { get; init; }

    /// <summary>Null for an order to storage, which is a value and not a gap.</summary>
    public string? Destination { get; init; }

    /// <summary>Null for an order that builds no slot, which is a value and not a gap.</summary>
    public string? AssemblyTarget { get; init; }

    public long? PlacedAtTick { get; init; }

    /// <summary>Its job's task id, or none for an order that makes nothing; more than one is refused.</summary>
    public IReadOnlyList<long>? Jobs { get; init; }

    /// <summary>By name.</summary>
    public string? State { get; init; }

    public bool? Held { get; init; }

    public long? Delivered { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ItemAmountDto
{
    public string? Item { get; init; }

    public long? Quantity { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MissionDto
{
    public long? Id { get; init; }

    public string? Target { get; init; }

    public string? Kind { get; init; }

    public string? Phase { get; init; }

    public string? Dock { get; init; }

    public long? DepartedAtTick { get; init; }

    public long? ArrivesAtTick { get; init; }

    public IReadOnlyList<ItemAmountDto>? Manifest { get; init; }

    /// <summary>
    /// Each bay's program as it launched, whole, in the written programs' form (version 10). Required, and empty at a
    /// site whose bots run none.
    /// </summary>
    public IReadOnlyList<WrittenProgramDto>? Crew { get; init; }

    /// <summary>The bay each bot flew from, going up, one per bot (version 10). Required.</summary>
    public IReadOnlyList<int>? Bays { get; init; }

    /// <summary>Which bots flew, by id, in bay order (version 16). Required, and empty at a site that asks for no bot.</summary>
    public IReadOnlyList<long>? Bots { get; init; }

    /// <summary>What each of those bots carried as it left, in the same order (version 17). Required, and empty with them.</summary>
    public IReadOnlyList<BotBuildDto>? Builds { get; init; }

    /// <summary>
    /// What each of those bots was called, in the same order (version 19). Required, and empty with them: a bot the trip lost is on no
    /// roster to be asked.
    /// </summary>
    public IReadOnlyList<string>? Names { get; init; }

    public string? Destination { get; init; }

    /// <summary>
    /// What a rock field trip's field is grown from (version 13). Absent at a site that is no field, and the drift check
    /// refuses either without the other, since only the catalog says which a site is.
    /// </summary>
    public ulong? FieldSeed { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MissionsDto
{
    public long? NextMissionId { get; init; }

    public IReadOnlyList<MissionDto>? Missions { get; init; }
}

/// <summary>
/// One bot (version 16). Its name is saved, unlike a label, because the player may have given it. A save that has both a
/// <c>hangar</c> and a <c>mission</c>, or neither, is refused, and so is one with no <c>program</c> whose tool the catalog
/// has programs for, and one whose <c>name</c> no command would have left.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BotDto
{
    public long? Id { get; init; }

    /// <summary>Its frame, which is its item, and its fittings (version 17, where version 16 wrote the item alone as <c>kind</c>).</summary>
    public BotBuildDto? Build { get; init; }

    /// <summary>The letters it was named by, which are what its serial is counted in (version 17).</summary>
    public string? Letters { get; init; }

    public long? Serial { get; init; }

    public string? Name { get; init; }

    public string? Program { get; init; }

    public string? Hangar { get; init; }

    public long? Mission { get; init; }

    /// <summary>The factory it is being refitted at. Exactly one of this, the hangar and the mission is written.</summary>
    public string? Factory { get; init; }
}

/// <summary>A bot's frame, and every socket the frame declares in the frame's order, the empty ones too (version 17).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BotBuildDto
{
    public string? Frame { get; init; }

    public IReadOnlyList<SocketFittingDto>? Sockets { get; init; }
}

/// <summary>What a new bot is built to be. The program is absent when the vessel is to choose one.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BotDesignDto
{
    public BotBuildDto? Build { get; init; }

    public string? Program { get; init; }
}

/// <summary>One unit of a frame on its way to a hangar: a new bot's <c>design</c>, or the <c>bot</c> it is, and never both.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record HomeboundDto
{
    public string? Hangar { get; init; }

    public string? Frame { get; init; }

    public BotDesignDto? Design { get; init; }

    public long? Bot { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SocketFittingDto
{
    public string? Socket { get; init; }

    /// <summary>Absent for an empty socket, which is a value: the socket itself is always written.</summary>
    public string? Fitting { get; init; }

    /// <summary>Whether what is in it is broken (version 19). Required, or a save that lost it would mend a bot without a word.</summary>
    public bool? Broken { get; init; }
}

/// <summary>The last serial given out for one pair of letters, or a frame's alone (version 16; by letters from 17).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BotSerialDto
{
    public string? Letters { get; init; }

    public long? Last { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BotsDto
{
    public long? NextBotId { get; init; }

    /// <summary>Sorted by letters, so two saves of one world are byte-identical.</summary>
    public IReadOnlyList<BotSerialDto>? Serials { get; init; }

    /// <summary>In the order they were enrolled, which is the order a launch takes them in.</summary>
    public IReadOnlyList<BotDto>? Bots { get; init; }

    /// <summary>In the order their runs were finished, which is the order the hangar meets them in.</summary>
    public IReadOnlyList<HomeboundDto>? Homebound { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AlertDto
{
    public long? Id { get; init; }

    public string? Severity { get; init; }

    public string? Code { get; init; }

    public string? SubjectId { get; init; }

    public long? RaisedAtTick { get; init; }

    public string? RootCause { get; init; }

    /// <summary>Absent when the alert names no other party.</summary>
    public string? RelatedSubjectId { get; init; }

    public bool? Acknowledged { get; init; }

    public bool? Pinned { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AlertsDto
{
    public long? NextAlertId { get; init; }

    public IReadOnlyList<AlertDto>? Alerts { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EventDto
{
    public long? Tick { get; init; }

    public string? Category { get; init; }

    public string? Code { get; init; }

    public string? Subject { get; init; }

    /// <summary>Written key-sorted, so one world always serialises to one byte sequence.</summary>
    public IReadOnlyDictionary<string, long>? Data { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record JournalDto
{
    public long? TotalEmitted { get; init; }

    /// <summary>Saved in full. A console that goes blank on load is a bug report.</summary>
    public IReadOnlyList<EventDto>? Events { get; init; }
}
