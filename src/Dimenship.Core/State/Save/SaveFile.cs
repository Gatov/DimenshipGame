using System.Text.Json.Serialization;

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

    public PlansDto? Plans { get; init; }

    /// <summary>The room programs' orders and their rank (version 7).</summary>
    public OrdersDto? Orders { get; init; }

    public MissionsDto? Missions { get; init; }

    public AlertsDto? Alerts { get; init; }

    public JournalDto? Journal { get; init; }

    public long? NextProgramInstanceId { get; init; }

    public RobotsDto? Robots { get; init; }

    /// <summary>
    /// Material held for committed plans (K6b), sorted by plan, storage, then item. Only what is
    /// held: need and inbound are derived from the plan's tasks on every read and never saved.
    /// </summary>
    public IReadOnlyList<ClaimDto>? Claims { get; init; }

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

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ClaimDto
{
    public long? Plan { get; init; }

    public string? Storage { get; init; }

    public string? Item { get; init; }

    public long? Held { get; init; }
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

    public BudgetDto? Compute { get; init; }

    public IReadOnlyList<ReservationDto>? Reservations { get; init; }

    /// <summary>
    /// The preparation of bare slots (version 6). Null on a vessel with none, which is a value and
    /// not a gap; a space that is not ready on such a vessel is reported instead.
    /// </summary>
    public PreparationDto? Preparation { get; init; }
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

    public long? WorkRatePermille { get; init; }

    public long? EnergyEfficiencyPermille { get; init; }

    public long? IntegrityPermille { get; init; }

    public string? Configured { get; init; }

    public long? SwitchOverRemaining { get; init; }

    public long? SwitchTarget { get; init; }

    public IReadOnlyList<long>? Queue { get; init; }

    public long? Current { get; init; }

    public IReadOnlyList<long>? Programs { get; init; }

    public string? Status { get; init; }

    public string? BlockReason { get; init; }

    public long? PowerDrawLastTick { get; init; }

    public UtilizationDto? Utilization { get; init; }

    /// <summary>The room program, by id (version 7). Required on every facility, a room or not.</summary>
    public string? Program { get; init; }

    /// <summary>The number in the program's <c>batch(n)</c> (version 7).</summary>
    public int? BatchRuns { get; init; }

    /// <summary>What the room has called and is making. Null when it has called nothing, which is a value and not a gap.</summary>
    public BatchDto? Batch { get; init; }

    /// <summary>Scrap waiting to be put down, in milli-units (version 7).</summary>
    public long? PendingScrap { get; init; }

    /// <summary>Why the room is not working, by name (version 7). Required on every facility, a room or not.</summary>
    public string? Wait { get; init; }

    /// <summary>What the room's first job lacks while it waits on material; null otherwise, which is a value and not a gap.</summary>
    public ItemAmountDto? Missing { get; init; }

    /// <summary>Whether anything will make what the room lacks (version 7).</summary>
    public bool? SomebodyIsMakingIt { get; init; }
}

/// <summary>A room's batch: the job, the kits called, and the runs started from them (version 7).</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record BatchDto
{
    public long? Job { get; init; }

    public int? Kits { get; init; }

    public int? Started { get; init; }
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
public sealed record ReservationDto
{
    public string? Storage { get; init; }

    public string? Item { get; init; }

    public long? Quantity { get; init; }

    public long? Owner { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AttemptDto
{
    public long? Tick { get; init; }

    public string? Outcome { get; init; }

    public string? Reason { get; init; }

    /// <summary>
    /// Who a postponement waited behind (K8): the task chosen instead, or the plan holding the
    /// stock or the room. Absent when the reason names no other party, and on every attempt saved
    /// before K8, which named none.
    /// </summary>
    public long? ByTask { get; init; }

    public long? ByPlan { get; init; }
}

/// <summary>
/// Discriminated task action on disk. <see cref="Kind"/> is <c>produce</c> or <c>transfer</c>;
/// the other fields belong to one kind and are null for the other.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskActionDto
{
    public string? Kind { get; init; }

    public string? Schematic { get; init; }

    public int? Runs { get; init; }

    public string? Item { get; init; }

    public long? Quantity { get; init; }

    public string? From { get; init; }

    public string? To { get; init; }
}

/// <summary>
/// A condition on disk. Written in the order the script declares them: conditions are an ordered
/// list rather than a set, so unlike the sorted collections elsewhere in this file they keep their
/// declaration order, which is the order the evaluator reads them in.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConditionDto
{
    public string? Kind { get; init; }

    public IReadOnlyList<OperandDto>? Operands { get; init; }

    public string? Op { get; init; }

    public OperandDto? Value { get; init; }
}

/// <summary>
/// One operand on disk. <see cref="Kind"/> is the discriminator and decides which of the remaining
/// fields must be present; the others stay null, which is why they cannot each be required the way
/// a flat DTO's fields are.
/// <para>
/// An enum operand is written by <see cref="EnumName"/> and never by its ordinal. An ordinal on the
/// wire is a number whose meaning lives in a C# declaration order: inserting a member ahead of
/// another silently re-points every save that named it, and nothing about the file would look
/// wrong. The name costs bytes and cannot drift.
/// </para>
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record OperandDto
{
    public string? Kind { get; init; }

    public long? Literal { get; init; }

    public string? Name { get; init; }

    public string? TargetKind { get; init; }

    public string? Id { get; init; }

    public string? EnumKind { get; init; }

    /// <summary>Enum member name on the wire; resolved to an ordinal on load.</summary>
    public string? EnumName { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record TaskDto
{
    public long? Id { get; init; }

    public string? Executor { get; init; }

    public IReadOnlyList<ConditionDto>? Conditions { get; init; }

    public TaskActionDto? Action { get; init; }

    public string? State { get; init; }

    public int? CompletedRuns { get; init; }

    public bool? RunActive { get; init; }

    public bool? RunAwaitingDeposit { get; init; }

    public long? WorkDoneThisRun { get; init; }

    public long? EnergyChargedThisRun { get; init; }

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

    /// <summary>
    /// Saved by name, never by ordinal, and only for a task queued by hand: a plan task reads its
    /// plan's priority, and an order's job or a kernel haul has none. A load reports either mistake —
    /// such a task with one, a task queued by hand without — rather than guessing which was meant.
    /// </summary>
    public string? Priority { get; init; }

    /// <summary>
    /// Whether a task queued by hand is held, on the same terms as <see cref="Priority"/>: present
    /// only for a task queued by hand, because a plan's task reads its plan's flag and a job its
    /// order's. A load reports either mistake.
    /// </summary>
    public bool? Held { get; init; }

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

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PlanDto
{
    public long? Id { get; init; }

    public string? GoalItem { get; init; }

    public long? GoalQuantity { get; init; }

    public string? Destination { get; init; }

    public long? CommittedAtTick { get; init; }

    public IReadOnlyList<long>? SpawnedTasks { get; init; }

    public int? CompletedTasks { get; init; }

    public string? State { get; init; }

    /// <summary>By name.</summary>
    public string? Priority { get; init; }

    public bool? Held { get; init; }

    /// <summary>
    /// Absent on a save from before K8, which loads it as the commit tick: a stall is then measured
    /// from the commit, which can only raise a waiting alert sooner than the true figure would.
    /// </summary>
    public long? LastProgressAtTick { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record PlansDto
{
    public long? NextPlanId { get; init; }

    public IReadOnlyList<PlanDto>? Plans { get; init; }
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

    /// <summary>Its jobs' task ids, makers first, as placed.</summary>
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

    public IReadOnlyList<long>? Group { get; init; }

    public long? DepartedAtTick { get; init; }

    public long? ArrivesAtTick { get; init; }

    public IReadOnlyList<ItemAmountDto>? Manifest { get; init; }

    public string? Destination { get; init; }

    public long? ForPlan { get; init; }

    public ulong? RngStream { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record MissionsDto
{
    public long? NextMissionId { get; init; }

    public IReadOnlyList<MissionDto>? Missions { get; init; }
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

/// <summary>One socket and the storage behind it, written in the frame's declaration order.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RobotSocketDto
{
    public string? Socket { get; init; }

    public string? Storage { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RobotDto
{
    public long? Id { get; init; }

    public string? Frame { get; init; }

    public string? NameOverride { get; init; }

    /// <summary>
    /// Every socket the frame declares, in its order. An empty socket is an entry whose storage
    /// holds nothing, not a missing entry — which is the distinction the flat list of fitted ids
    /// this replaced could not make, and the reason the shape changed while it was still free to.
    /// </summary>
    public IReadOnlyList<RobotSocketDto>? Sockets { get; init; }

    public long? IntegrityPermille { get; init; }

    public string? Group { get; init; }

    public long? OnMission { get; init; }
}

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RobotsDto
{
    public long? NextRobotId { get; init; }

    public IReadOnlyList<RobotDto>? Robots { get; init; }
}
