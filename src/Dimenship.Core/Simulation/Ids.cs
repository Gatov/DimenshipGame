namespace Dimenship.Core.Simulation;

/// <summary>
/// Identifier for a kind of item. Stable across saves.
/// <para>
/// Raw materials, refined materials, components and finished items share one namespace: a
/// schematic input may be any of them, and any schematic's output may be another's input.
/// Separate identifier types would only buy conversion code between them.
/// </para>
/// </summary>
public readonly record struct ItemId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Identifier for a schematic. Stable across saves.</summary>
public readonly record struct SchematicId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Identifier for a storage location. Stable across saves.</summary>
public readonly record struct StorageId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Identifier for an executor instance — a production facility or a transport line.</summary>
public readonly record struct ExecutorId(string Value)
{
    public override string ToString() => Value;
}

/// <summary>Identifier for a runtime task. Assigned by the engine when the task is queued.</summary>
public readonly record struct TaskId(long Value)
{
    public override string ToString() =>
        Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// The class of production facility a schematic requires. Matched against an executor's type:
/// a facility can execute only schematics whose <c>RequiredFacilityType</c> is its own.
/// <para>
/// The members are the GDD's own names for the facilities on the production schematic. In
/// particular a <see cref="MatterReactor"/> is not the Power Core — the GDD is explicit that they
/// are different systems, and the Power Core is not a facility at all.
/// </para>
/// </summary>
public enum FacilityType
{
    /// <summary>
    /// The Emergency Dust Collector. One passive orbital collector, gathering void dust at a
    /// deliberately very low rate, so that the vessel always has a path back from a state where
    /// missions have stopped. The GDD keeps it out of the automation graph: no program may
    /// disable it, and nothing here reconfigures it.
    /// </summary>
    Extractor,

    /// <summary>
    /// Separates recovered Matter Mix into standardized resources, in one of several processing
    /// modes. It makes no power — that is the Power Core, which is a state card and not a node.
    /// </summary>
    MatterReactor,

    /// <summary>Builds components, robot frames and modules, equipment and facility upgrades.</summary>
    Factory,

    /// <summary>
    /// Where missions leave from and where their cargo arrives. No schematic runs on it, so as an executor it is always
    /// idle: what it does is its missions, which are kept apart from every task (<see cref="State.Mission"/>), and its
    /// program, which empties its hold.
    /// </summary>
    MissionDock,
}

/// <summary>
/// What an executor is doing. Deliberately separate from <see cref="TaskState"/>: a transport
/// task never reports "waiting for transport", because whether it can run is the transport
/// executor's determination, and the answer lands on the task as a postponement.
/// </summary>
public enum ExecutorStatus
{
    /// <summary>Nothing is queued that has not already finished.</summary>
    NoTasksQueued,

    RunningTask,

    /// <summary>Reconfiguring for a different schematic. No work is done and none is charged.</summary>
    SwitchingOver,

    /// <summary>Work is queued, and none of it can proceed. Each task carries its own reason.</summary>
    AllQueuedTasksBlocked,

    /// <summary>
    /// Transport only. Work is queued and there was nothing to pick up for any of it, and the belt
    /// is empty, so the line is not carrying anything and is not stopping anything.
    /// <para>
    /// Distinct from <see cref="AllQueuedTasksBlocked"/> on purpose. For a line, blocked means
    /// cargo aboard that the destination will not take — a fault on this line, which the schematic
    /// paints red and the status bar counts. A line with nothing to carry is downstream of someone
    /// else’s shortage: the storage it draws from already reports that, and lighting the line up
    /// as well would put a fault on the one part of the chain that has none.
    /// </para>
    /// <para>
    /// Appended, not inserted: the status is saved by name, and the order of this enum is read by
    /// nothing, but appending is the habit that keeps it that way.
    /// </para>
    /// </summary>
    NothingToCarry,
}

public enum TaskState
{
    NotStarted,
    Running,

    /// <summary>Selected, then found unable to proceed. Carries a reason and resumes on its own.</summary>
    Postponed,

    Complete,
}

/// <summary>
/// Why an executor could not start or continue a task.
/// <para>
/// <b>Declaration order is the root-cause order, highest priority first.</b> Blocked reasons have
/// to be stable, explainable and prioritized consistently, and "root cause" means the highest
/// priority explanation among several true ones — so the order is declared once, here, and every
/// surface reads it through <see cref="PostponeReasons.RootCause"/>. Two panels disagreeing about
/// why a factory is stalled is exactly the small lie the base graph refuses to tell.
/// </para>
/// <para>
/// Members may be reordered only by deciding the priority again. Adding one means placing it.
/// </para>
/// <para>
/// Three reasons that followed <see cref="InsufficientSourceMaterial"/> went with the old rules (room
/// programs plan, Task 12): a task script's false condition, a task passed over for a higher
/// priority, and stock held for another plan. They were last, so no other reason moved.
/// </para>
/// </summary>
public enum PostponeReason
{
    /// <summary>The player, or a program, stopped it. Nothing else is worth reporting over this.</summary>
    SafetyLock,

    /// <summary>A prerequisite the world does not have yet: an unlock, a built facility, a robot.</summary>
    PrerequisiteMissing,

    /// <summary>The route exists and cannot be used. A stronger statement than having no route.</summary>
    RouteUnsafe,

    OutputRouteUnavailable,

    /// <summary>The power core has no fuel. Reported over a refusal, because it explains one.</summary>
    InsufficientFuel,

    InsufficientEnergy,

    ComputeDeferred,

    /// <summary>A run finished and its output would not fit. The work is held, not lost.</summary>
    DestinationFull,

    InsufficientInputMaterial,

    /// <summary>Nothing at the source to haul. The most ordinary reason, and the least specific.</summary>
    InsufficientSourceMaterial,
}

/// <summary>The one comparer every surface uses to pick a root cause.</summary>
public static class PostponeReasons
{
    /// <summary>
    /// The highest-priority reason among several true ones, or null when there are none. Priority
    /// is declaration order, which is where it is decided.
    /// </summary>
    public static PostponeReason? RootCause(IEnumerable<PostponeReason> reasons)
    {
        PostponeReason? best = null;
        foreach (var reason in reasons)
        {
            if (best is null || reason < best)
            {
                best = reason;
            }
        }

        return best;
    }

    /// <summary>Where a reason sits in the root-cause order. Lower wins.</summary>
    public static int Priority(PostponeReason reason) => (int)reason;

    /// <summary>
    /// Which event a postponement is journalled as, and back. One table, read both ways: the engine
    /// once mapped reason to code in a switch of its own, and the event log mapped code back to
    /// reason line by line to colour it, so a reason given a code in one place and not the other
    /// would have logged in the wrong colour with nothing to say so. Reasons with no code here
    /// (<see cref="PostponeReason.PrerequisiteMissing"/>, <see cref="PostponeReason.RouteUnsafe"/>,
    /// <see cref="PostponeReason.InsufficientFuel"/>, <see cref="PostponeReason.ComputeDeferred"/>)
    /// belong to systems not built yet and are never postponed for.
    /// </summary>
    private static readonly (PostponeReason Reason, EventCode Code)[] Events =
    {
        (PostponeReason.InsufficientInputMaterial, EventCode.PostponeInsufficientInput),
        (PostponeReason.InsufficientSourceMaterial, EventCode.PostponeInsufficientSource),
        (PostponeReason.DestinationFull, EventCode.PostponeDestinationFull),
        (PostponeReason.InsufficientEnergy, EventCode.PostponeInsufficientEnergy),
        (PostponeReason.OutputRouteUnavailable, EventCode.PostponeOutputRoute),
        (PostponeReason.SafetyLock, EventCode.PostponeSafetyLock),
    };

    /// <summary>The event a postponement for <paramref name="reason"/> is journalled as.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The reason has no event, which is an engine bug.</exception>
    public static EventCode EventCodeOf(PostponeReason reason)
    {
        foreach (var (candidate, code) in Events)
        {
            if (candidate == reason)
            {
                return code;
            }
        }

        throw new ArgumentOutOfRangeException(nameof(reason), reason, "Unmapped postpone reason.");
    }

    /// <summary>The reason a postponement event records, or null for an event that is not one.</summary>
    public static PostponeReason? FromEventCode(EventCode code)
    {
        foreach (var (reason, candidate) in Events)
        {
            if (candidate == code)
            {
                return reason;
            }
        }

        return null;
    }
}

public enum TaskAttemptOutcome
{
    Started,
    Postponed,
    RunCompleted,
    Completed,
}

public enum EventCategory
{
    Production,

    /// <summary>Material moving between storages.</summary>
    Logistics,

    /// <summary>The player's own decisions: an order finished, a story flag recorded, a scan's find.</summary>
    Planning,

    Power,
    Fault,
}

/// <summary>
/// What happened. Postponement reasons are codes rather than a field inside
/// <see cref="SimEvent.Data"/> because the console's filter and severity mapping switch over
/// codes — a reason buried in a dictionary could not be filtered on.
/// <para>
/// Saved by name, and appended to, never inserted into. The codes of the old plans, claims,
/// priorities and held or cancelled tasks were removed with them (room programs plan, Task 12):
/// nothing emits them, and a save naming one is from a version this build refuses.
/// </para>
/// </summary>
public enum EventCode
{
    /// <summary>
    /// A task was added to an executor's queue. <b>No longer written</b> (Task 12 fix round 1, ruling
    /// R30): nothing in play queues work, since a room's jobs are in no queue and a passive source's
    /// standing order and a scenario's standing hauls are seeded before the first tick, and seeding
    /// emitted nothing. It stays because the enum is saved by name and appended to, never edited, so
    /// removing the first member would only make an old journal entry unreadable for nothing.
    /// </summary>
    TaskQueued,

    /// <summary>One execution of a schematic began. Inputs were consumed this tick.</summary>
    RunStarted,

    /// <summary>One execution finished and its output was deposited.</summary>
    RunCompleted,

    /// <summary>
    /// Every requested run of a task is done. Nothing writes it now: a standing order has no end, and a job's is
    /// <see cref="JobFinished"/>. It keeps its place because the codes are appended to and never removed.
    /// </summary>
    TaskCompleted,

    /// <summary>
    /// A changeover began. <b>No longer written</b> (Task 12 fix round 2, ruling R32): only the many-task
    /// executor that changed over between queued recipes wrote it, and it went with the queues; a room's
    /// changeover starts on its call (<c>SetUp</c>) and shows as its CHANGING OVER wait, and a facility
    /// that is not a room never changes over. It stays because the enum is saved by name and appended to.
    /// </summary>
    SwitchOverStarted,

    /// <summary>
    /// A changeover finished. <b>No longer written</b>, for the reason <see cref="SwitchOverStarted"/>
    /// gives: a room's changeover ends in <c>StepRoom</c>, which writes no event.
    /// </summary>
    SwitchOverCompleted,

    /// <summary>A transfer moved material for the first time.</summary>
    TransferStarted,

    /// <summary>A transfer has moved everything it was asked to move.</summary>
    TransferCompleted,

    /// <summary>Per-executor: work is queued and none of it can proceed.</summary>
    AllTasksBlocked,

    PostponeInsufficientInput,
    PostponeInsufficientSource,
    PostponeDestinationFull,
    PostponeInsufficientEnergy,
    PostponeOutputRoute,
    PostponeSafetyLock,

    /// <summary>Vessel-wide: total draw reached capacity, whether or not anything was refused.</summary>
    PowerCapReached,

    /// <summary>
    /// An unbuilt facility consumed its construction unit and became built. Category
    /// <see cref="EventCategory.Production"/>.
    /// </summary>
    FacilityBuilt,

    /// <summary>
    /// An alert was raised (K8). The subject is the alert's subject. The one alert the kernel raised,
    /// a plan waiting behind another, went with the old plans (room programs plan, Task 12).
    /// </summary>
    AlertRaised,

    /// <summary>An alert's condition cleared, and the alert with it.</summary>
    AlertCleared,

    /// <summary>
    /// A launch pad sent an expedition, taking the bots it names out of the pad's hangar.
    /// Category <see cref="EventCategory.Logistics"/>; the subject is the pad, and it carries
    /// <c>mission</c>.
    /// </summary>
    ExpeditionLaunched,

    /// <summary>
    /// An expedition came back and its whole cargo landed: the bots that went out in the pad's
    /// hangar, and what the site yields in the pad's hold. Category <see cref="EventCategory.Logistics"/>; the subject is
    /// the pad, and it carries <c>mission</c>. A return that does not fit emits nothing until it
    /// lands: it is waiting, not failing.
    /// </summary>
    ExpeditionReturned,

    /// <summary>
    /// A launch was called back while its craft prepared, and the bot went back into the pad's
    /// hangar, where the launch took it from. Category <see cref="EventCategory.Logistics"/>; the
    /// subject is the pad, and it carries <c>mission</c>.
    /// </summary>
    ExpeditionCancelled,

    /// <summary>
    /// A command recorded a story flag (<see cref="RecordStoryFlag"/>). Category
    /// <see cref="EventCategory.Planning"/>, the player's own decisions, since a plate the player
    /// closed is one; the subject is the flag itself, because event data carries numbers only and
    /// the flag is a name. Appended last: codes are never inserted.
    /// </summary>
    StoryFlagRecorded,

    /// <summary>
    /// A command started preparing a bare slot's space (<see cref="PrepareSpace"/>), fixing its price
    /// and building its supply line. Category <see cref="EventCategory.Production"/>; the subject is
    /// the facility, and it carries <c>price</c>, in milli-units of the preparation material, because
    /// the price is the one thing decided at that moment that nothing later can recompute.
    /// </summary>
    SpacePreparationStarted,

    /// <summary>
    /// A space being prepared was fitted with its last bulkhead and became ready, and its lines were
    /// laid in the same tick. Category <see cref="EventCategory.Production"/>; the subject is the
    /// facility. A construction unit already waiting in its buffer commissions in that tick too, and
    /// says so with its own <see cref="FacilityBuilt"/>.
    /// </summary>
    SpaceReady,

    /// <summary>
    /// A room started the first run of an order's job (room programs spec, Decision 2). Category
    /// <see cref="EventCategory.Production"/>; the subject is the room, and it carries <c>task</c> and
    /// <c>amount</c>. One event per job and not per run, nor per call or haul: a room calling kits all
    /// day would bury the log, and the room's own reading already says what it is doing every tick.
    /// </summary>
    JobStarted,

    /// <summary>A room finished the last run of an order's job. Category <see cref="EventCategory.Production"/>; the subject is the room, and it carries <c>task</c>.</summary>
    JobFinished,

    /// <summary>
    /// An order is complete: its jobs are done and its goods are where it sent them. Category
    /// <see cref="EventCategory.Planning"/>; the subject is <c>order</c>, and it carries <c>order</c>.
    /// </summary>
    OrderCompleted,

    /// <summary>
    /// A whole bot reached a hangar and was given its name. Category <see cref="EventCategory.Logistics"/>; the subject is
    /// the bot's id and not its name, because the player may rename it and the log should then say who it is now. A bot a
    /// campaign opens with, or one home from a trip, writes none.
    /// </summary>
    BotEnrolled,

    /// <summary>
    /// An expedition came back with every bot that had left it down (<see cref="State.MissionPhase.Lost"/>), so nothing landed but those
    /// that had stayed aboard. Category <see cref="EventCategory.Logistics"/>; the subject is the pad, and it carries <c>mission</c>.
    /// A code of its own and not an <see cref="ExpeditionReturned"/>, or the log would say the cargo is in.
    /// </summary>
    ExpeditionLost,

    /// <summary>
    /// The computer's scan ended and found a site. Category <see cref="EventCategory.Planning"/>, since the scan was the player's own
    /// asking, as an order is; the subject is the site's id, because event data carries numbers only.
    /// </summary>
    SiteFound,

    /// <summary>
    /// The location a scan found ran out of time with no craft launched at it. Written on that one tick, and never for a location a craft
    /// had taken, or the log would tell a player whose crew is there that it cannot be. Category <see cref="EventCategory.Planning"/>;
    /// the subject is the site's id.
    /// </summary>
    LocationObsolete,
}
