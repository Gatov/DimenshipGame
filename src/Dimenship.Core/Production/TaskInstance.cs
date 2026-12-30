using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Production;

/// <summary>
/// What a haul the kernel made is for (room programs spec, Decisions 4, 5 and 7). Saved by name and
/// appended to, never inserted into.
/// <para>
/// A purpose on the task rather than a guess from its ends, because two hauls on one line between one
/// pair of storages can mean different things: stock a room has called (set aside in storage until
/// loaded), and stock a room is sending home are both "storage to buffer" or "buffer to storage" only
/// on a vessel with one line each way.
/// </para>
/// </summary>
public enum HaulPurpose
{
    /// <summary>Not a kernel haul: a room's job, or a standing order or haul the scenario seeded.</summary>
    None,

    /// <summary>A kit's input, called by a room from storage. Set aside from the moment it is called.</summary>
    Call,

    /// <summary>What a room no longer needs, or what it made, going home.</summary>
    Return,

    /// <summary>An order's goods leaving storage for where the order sends them (a slot).</summary>
    Delivery,

    /// <summary>A pad's hold emptied into storage at the player's press.</summary>
    Unload,
}

/// <summary>
/// A request that one executor carries out — produce or transfer, one mutable body. A haul and a passive source's standing order wait
/// in their executor's queue. A room's job is in none: the room finds it through the orders, or its program made it.
/// <para>
/// Progress is a flat union (runs / work / energy / moved quantity) rather than a nested
/// <c>Progress</c> record: one save DTO is what makes the file diffable, and a nested optional
/// would put half the fields behind a null check for every reader.
/// </para>
/// <para>
/// Mutable, and mutated only by the engine. The snapshot carries an immutable projection.
/// </para>
/// </summary>
public sealed class TaskInstance
{
    /// <summary>
    /// How many attempts a task remembers. Bounded for the same reason the engine's event buffer
    /// is: a task postponed and retried for an hour of simulated time is ordinary operation, not
    /// a pathological case, and an unbounded list would grow for as long as the session lasts.
    /// </summary>
    public const int AttemptHistoryCapacity = 64;

    private readonly List<TaskAttempt> _history = new();

    private TaskScript _script = null!;

    /// <summary>
    /// What the task was asked to do. Replaced only when a hold or a cancel cuts a call or a delivery
    /// back to what it has loaded (room programs spec, Decision 9). The truncated script is the saved
    /// one, so a cut haul needs no state of its own and finishes by the ordinary completion path.
    /// </summary>
    public required TaskScript Script { get => _script; init => _script = value; }

    /// <summary>The executor that carries this task out, whether or not it waits in a queue there.</summary>
    public required ExecutorId ExecutorId { get; init; }

    public TaskId Id { get; internal set; }

    public TaskState State { get; internal set; } = TaskState.NotStarted;

    /// <summary>The lots made and put down. Those of the run in hand are <see cref="RunLots"/>.</summary>
    public int LotsDone { get; internal set; }

    /// <summary>
    /// True from the moment a run's inputs are consumed until its output is deposited, a run waiting to be put down included.
    /// Read off <see cref="RunLots"/> and never kept beside it, since lots with no run in hand would be goods for ever coming.
    /// </summary>
    public bool RunActive => RunLots > 0;

    /// <summary>
    /// True when the run in hand has finished its work but its output would not fit. The run is held —
    /// neither the work nor the consumed inputs are lost — until room appears.
    /// </summary>
    public bool RunAwaitingDeposit { get; internal set; }

    /// <summary>
    /// The lots of the run in hand, from the withdrawal of its inputs until its output is put down, and 0 between runs. State
    /// and saved, because a run may be short: worked out again from what is left of the job, a run that started as 4 would
    /// be read as a full one the moment the job was cut or the machine changed, and put down goods nothing was taken for.
    /// </summary>
    public int RunLots { get; internal set; }

    /// <summary>
    /// Ticks of the run in progress that were worked. A tick refused power is none. Resets when a run is deposited. What the
    /// run has drawn follows from it (<see cref="RunShape.ChargedBy"/>), so it is kept nowhere.
    /// </summary>
    public long TicksDoneThisRun { get; internal set; }

    /// <summary>Takes a run of so many lots in hand, its material withdrawn. The one place a run begins, a room's or a standing order's.</summary>
    internal void BeginRun(int lots)
    {
        RunLots = lots;
        TicksDoneThisRun = 0;
        Resume();
    }

    /// <summary>At work again, or for the first time. The reason and its tick go too, or a task at work would still say why it waits.</summary>
    internal void Resume()
    {
        State = TaskState.Running;
        LastReason = null;
        PostponedAtTick = null;
    }

    /// <summary>
    /// Done, at <paramref name="tick"/>: written together, or a finished task could be saved with no tick it finished at. The attempt is
    /// the caller's to record, since a kernel haul that lands and a job a cancel stops leave none.
    /// </summary>
    internal void Finish(long tick)
    {
        State = TaskState.Complete;
        CompletedAtTick = tick;
    }

    /// <summary>The run in hand is made and put down: its lots are done.</summary>
    internal void PutDownRun()
    {
        LotsDone += RunLots;
        DropRun();
    }

    /// <summary>Leaves no run in hand, and nothing made of it: a run scrapped.</summary>
    internal void DropRun()
    {
        RunLots = 0;
        RunAwaitingDeposit = false;
        TicksDoneThisRun = 0;
    }

    /// <summary>
    /// How much of a transfer has arrived at its destination. Progress counts deliveries, not
    /// pickups: cargo still on the belt has not been moved yet, and completing a transfer when the
    /// last of it was picked up would tell a room its kit was in place a whole belt early.
    /// </summary>
    public long MovedQuantity { get; internal set; }

    /// <summary>
    /// How much of a transfer has been put on the belt. What the line loads against, so a haul
    /// whose cargo is all in flight stops being picked up without being finished.
    /// </summary>
    public long LoadedQuantity { get; internal set; }

    /// <summary>What a transfer has still to put on the belt: nothing for a standing haul, which asks for no amount, and for a job.</summary>
    internal long StillToLoad => LeftAfter(LoadedQuantity);

    /// <summary>What a transfer has still to put down at its destination, what is aboard included, by the same rule.</summary>
    internal long StillToLand => LeftAfter(MovedQuantity);

    private long LeftAfter(long done) => Script.Action is Transfer { Quantity: { } quantity } ? Math.Max(0, quantity - done) : 0;

    public PostponeReason? LastReason { get; internal set; }

    public long? PostponedAtTick { get; internal set; }

    /// <summary>
    /// The tick the task was queued at. Tick 0 for a scenario's opening work, which is queued
    /// before the first tick runs. Null only on a save from before the field existed.
    /// <para>
    /// The three lifecycle ticks are state rather than a scan of <see cref="History"/>, because the
    /// history is bounded and de-duplicated: an hour of postponements rolls the first start out of
    /// it. They are what queue wait (start minus queue) and a job's finish are measured from, and an executor-level window cannot attribute either to a
    /// task.
    /// </para>
    /// </summary>
    public long? EnqueuedAtTick { get; internal set; }

    /// <summary>
    /// The tick the first run started, or the first cargo of a transfer was picked up. Set once and
    /// never moved by a later run.
    /// </summary>
    public long? FirstStartedAtTick { get; internal set; }

    /// <summary>
    /// The tick the last requested run deposited, or the last of a transfer was delivered. Never
    /// set on a standing order, which does not complete.
    /// </summary>
    public long? CompletedAtTick { get; internal set; }

    /// <summary>
    /// Why the kernel made this haul (room programs spec, Decision 4), or <see cref="HaulPurpose.None"/>
    /// for every task it did not: a room's job, or a standing order or haul the scenario seeded. Saved, because what a
    /// haul is for decides what it counts toward (a call sets stock aside, a return sends it home).
    /// </summary>
    public HaulPurpose Purpose { get; init; }

    /// <summary>The job a call or return is for, or null.</summary>
    public TaskId? ForJob { get; init; }

    /// <summary>The order a haul serves, or null. A delivery has an order and no job.</summary>
    public OrderId? ForOrder { get; init; }

    public IReadOnlyList<TaskAttempt> History => _history;

    public bool IsFinished => State == TaskState.Complete;

    /// <summary>
    /// True when this task is work for a facility: a production, a new bot or a refit, and so anything but a transfer. Asked
    /// this way round, so that a job of a new kind is not passed over by every sum that means all the work there is.
    /// </summary>
    public bool IsJob => !IsTransfer;

    /// <summary>What the facility is to do, for <see cref="JobRecipe"/>. Only valid on a job.</summary>
    public TaskAction Job => IsJob ? Script.Action : throw new InvalidOperationException($"Task {Id} is a haul and no job.");

    /// <summary>How many lots the job is, null for a standing order, which has no end. One for a bot's. Only valid on a job.</summary>
    public int? Lots => Job is Produce produce ? produce.Lots : 1;

    /// <summary>The transfer action. Only valid on a haul — callers have already dispatched.</summary>
    public Transfer Transfer => (Transfer)Script.Action;

    /// <summary>True when this task's action is a transfer.</summary>
    public bool IsTransfer => Script.Action is Transfer;

    /// <summary>Replaces the script, for a hold or a cancel cutting a haul back.</summary>
    internal void Replace(TaskScript script) => _script = script;

    /// <summary>
    /// Replaces the history wholesale, for a load. <see cref="RecordAttempt"/> de-duplicates, which
    /// is right while a task is running and wrong when replaying what already happened: a save that
    /// went back through it would collapse entries the original never merged.
    /// </summary>
    internal void RestoreHistory(IEnumerable<TaskAttempt> history)
    {
        _history.Clear();
        _history.AddRange(history);
    }

    /// <summary>
    /// Records an attempt, ignoring one that repeats the previous entry's outcome and reason.
    /// A task blocked on the same thing for a thousand ticks made one decision, not a thousand,
    /// and a history of a thousand identical rows would say less than a history of one.
    /// Returns whether anything was recorded.
    /// </summary>
    internal bool RecordAttempt(long tick, TaskAttemptOutcome outcome, PostponeReason? reason)
    {
        if (_history.Count > 0)
        {
            var last = _history[^1];
            if (last.Outcome == outcome && last.Reason == reason)
            {
                return false;
            }
        }

        _history.Add(new TaskAttempt(tick, outcome, reason));
        while (_history.Count > AttemptHistoryCapacity)
        {
            _history.RemoveAt(0);
        }

        return true;
    }
}
