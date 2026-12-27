using Dimenship.Core.Programs;
using Dimenship.Core.Production;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

public sealed partial class SimulationEngine
{
    /// <summary>
    /// One whole construction unit in milli-units. Commissioning withdraws exactly this; more in
    /// local storage is left for a later slot or a failed haul, never consumed as change. Public
    /// because an order to build a slot must ask for exactly this much (<c>ConstructionOrder</c>).
    /// </summary>
    public const long WholeConstructionUnit = Units.MilliPerUnit;

    /// <summary>
    /// After transport, before production: unbuilt facilities whose local storage holds a whole
    /// construction unit become Built. Local storage stands in for an upgrade socket until sockets
    /// exist — nothing here builds a line.
    /// <para>
    /// A slot whose space is not <see cref="SpaceState.Ready"/> is passed over, with its unit left
    /// in the buffer: commissioning a facility into bare hull would build a machine in a place the
    /// vessel has not got, and withdrawing the unit to do it would lose material the player may
    /// still need once the space is prepared.
    /// </para>
    /// <para>
    /// Spaces are fitted first (<see cref="FitSpaces"/>), so a unit that waited in the buffer of a
    /// space readied this tick commissions this tick, as a unit delivered this tick does.
    /// </para>
    /// </summary>
    private void CommissionFacilities()
    {
        FitSpaces();

        foreach (var facility in State.Vessel.Facilities)
        {
            if (facility.Built)
            {
                continue;
            }

            if (facility.Space.State != SpaceState.Ready)
            {
                continue;
            }

            if (Archetype(facility).ConstructionUnit is not { } unit)
            {
                continue;
            }

            if (Free(facility.LocalStorage, unit) < WholeConstructionUnit)
            {
                continue;
            }

            _storage.Withdraw(facility.LocalStorage, unit, WholeConstructionUnit);
            facility.Built = true;
            Emit(EventCategory.Production, EventCode.FacilityBuilt, facility.Id.Value, SimEvent.NoData);
        }
    }

    /// <summary>
    /// One tick of a facility that is not a room: a passive source working its standing order (the
    /// extractor and its void dust), or anything else with nothing to do. A room never comes here; it
    /// runs its program (<see cref="StepRoom"/>).
    /// <para>
    /// A facility that is not a room holds at most its one standing order (ruling R31, Task 12 fix
    /// round 1): one task of its configured recipe, with no run count, never finished, which the seeder
    /// gives a built passive source and a save may hold and nothing else (<c>WorldSave</c> refuses any
    /// other queue). So there is no choice to make among tasks and no changeover to pay: put down a run
    /// that would not fit, work a run, else start the next run of the standing order. The many-task
    /// executor that chose among queued work by setup and queue order, and changed over between
    /// recipes, kept nothing alive but test fixtures once hand-queued work went, and went with them.
    /// </para>
    /// </summary>
    private void StepProducer(FacilityInstance executor)
    {
        executor.BlockReason = null;

        // A finished run whose output would not fit holds the facility. Neither the work nor the
        // consumed inputs are lost; the run is deposited as soon as room appears.
        if (CurrentOf(executor) is { RunAwaitingDeposit: true } holding)
        {
            if (TryDeposit(executor, holding))
            {
                executor.Status = ExecutorStatus.RunningTask;
            }

            return;
        }

        if (CurrentOf(executor) is { RunActive: true } running)
        {
            AdvanceRun(executor, running);
            return;
        }

        StartStandingRun(executor);
    }

    /// <summary>
    /// Starts the standing order's next run when it can start; when it cannot, the order records why
    /// and the facility reads blocked, writing <see cref="EventCode.AllTasksBlocked"/> once as it
    /// becomes so. With no standing order the facility has nothing to do.
    /// </summary>
    private void StartStandingRun(FacilityInstance executor)
    {
        if (Queued(executor).FirstOrDefault() is not { } standing)
        {
            executor.Status = ExecutorStatus.NoTasksQueued;
            executor.Current = null;
            return;
        }

        var lots = NextRunOf(executor, standing);
        if (CanStart(executor, standing, lots, out var reason))
        {
            executor.Current = standing.Id;
            StartRun(executor, standing, lots);
            return;
        }

        Postpone(executor, standing, reason);
        if (executor.Status != ExecutorStatus.AllQueuedTasksBlocked)
        {
            Emit(EventCategory.Production, EventCode.AllTasksBlocked, executor.Id.Value,
                new Dictionary<string, long> { ["queued"] = 1 });
        }

        executor.Status = ExecutorStatus.AllQueuedTasksBlocked;
    }

    /// <summary>
    /// The lots of the next run of a standing order, always a full one until one with an end comes to its last: nobody asks a
    /// passive source for an amount, so there is none to keep to.
    /// </summary>
    private int NextRunOf(FacilityInstance executor, TaskInstance standing) =>
        _resolve.Shape(executor, standing.Job).NextRun((standing.Lots ?? long.MaxValue) - standing.LotsDone);

    /// <summary>
    /// Whether a run of so many lots can start now: every input in the facility's buffer, and room there for its output
    /// beside the stock and every cargo aboard a line bound for it, so a run that starts can always put
    /// its output down. Room is checked before anything is consumed: a facility that cannot place its
    /// output must not shred its input for nothing.
    /// </summary>
    private bool CanStart(FacilityInstance executor, TaskInstance task, int lots, out PostponeReason reason)
    {
        var schematic = JobRecipe.Of(Catalog, task.Job);
        var storage = executor.LocalStorage;

        foreach (var input in schematic.Inputs)
        {
            if (Available(storage, input.Item) < lots * input.Quantity)
            {
                reason = PostponeReason.InsufficientInputMaterial;
                return false;
            }
        }

        if (!_storage.RunFits(storage, schematic, lots))
        {
            reason = PostponeReason.DestinationFull;
            return false;
        }

        reason = PostponeReason.SafetyLock;
        return true;
    }

    private void StartRun(FacilityInstance executor, TaskInstance task, int lots)
    {
        var schematic = JobRecipe.Of(Catalog, task.Job);
        var storage = executor.LocalStorage;

        foreach (var input in schematic.Inputs)
        {
            _storage.Withdraw(storage, input.Item, lots * input.Quantity);
        }

        executor.Current = task.Id;
        task.RunActive = true;
        task.RunLots = lots;
        task.TicksDoneThisRun = 0;
        task.EnergyChargedThisRun = 0;
        task.State = TaskState.Running;
        task.LastReason = null;
        task.PostponedAtTick = null;
        task.FirstStartedAtTick ??= State.Clock.Tick;
        task.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.Started, null);

        var started = new Dictionary<string, long>
        {
            ["task"] = task.Id.Value,
            ["amount"] = lots * schematic.Output.Quantity,
        };
        if (task.Lots is { } asked)
        {
            started["of"] = asked * schematic.Output.Quantity;
        }

        Emit(EventCategory.Production, EventCode.RunStarted, executor.Id.Value, started);

        AdvanceRun(executor, task);
    }

    private void AdvanceRun(FacilityInstance executor, TaskInstance task)
    {
        var charge = RunCharge(executor, task);

        if (PowerRefused(task, charge) is { } left)
        {
            _starvedThisTick = true;
            Postpone(executor, task, PostponeReason.InsufficientEnergy, new Dictionary<string, long>
            {
                ["required"] = charge,
                ["reserve"] = left,
            });
            executor.Status = ExecutorStatus.AllQueuedTasksBlocked;
            return;
        }

        Work(executor, task, charge);
        executor.Status = ExecutorStatus.RunningTask;

        if (RunIsWorked(executor, task))
        {
            TryDeposit(executor, task);
        }
    }

    /// <summary>
    /// The reserve left when a run is refused this tick's charge, or null when it is granted. A run
    /// already in progress at the start of the tick was granted or refused power before any facility
    /// stepped (<see cref="GrantPowerToRunsInProgress"/>). A run starting this tick draws on what those
    /// grants left, in visit order. A standing order and a room's run both ask here, so power is one
    /// rule for both.
    /// </summary>
    private long? PowerRefused(TaskInstance task, long charge)
    {
        if (_powerGrants.Remove(task.Id, out var grant))
        {
            if (grant.Granted)
            {
                _reservedPower -= charge;
                return null;
            }

            return grant.Reserve;
        }

        if (State.Vessel.Energy.DrawLastTick + _reservedPower + charge > State.Vessel.Energy.Capacity)
        {
            return State.Vessel.Energy.Capacity - State.Vessel.Energy.DrawLastTick - _reservedPower;
        }

        return null;
    }

    /// <summary>One tick of granted work on a run: its charge drawn, a tick of it done, and it running.</summary>
    private void Work(FacilityInstance executor, TaskInstance task, long charge)
    {
        State.Vessel.Energy.DrawLastTick += charge;
        executor.PowerDrawLastTick += charge;
        task.EnergyChargedThisRun += charge;
        task.TicksDoneThisRun++;
        task.State = TaskState.Running;
        task.LastReason = null;
        task.PostponedAtTick = null;
    }

    /// <summary>
    /// What a run draws in its next tick: all it will have drawn by the end of that tick less what it has drawn already, so the
    /// rounding remainder settles itself (<see cref="RunShape.ChargedBy"/>).
    /// </summary>
    private long RunCharge(FacilityInstance executor, TaskInstance task) =>
        _resolve.Shape(executor, task.Job).ChargedBy(task.RunLots, task.TicksDoneThisRun + 1) - task.EnergyChargedThisRun;

    /// <summary>Whether every tick of the run in progress is done, so that its output can be put down.</summary>
    private bool RunIsWorked(FacilityInstance executor, TaskInstance task) =>
        task.TicksDoneThisRun >= _resolve.Shape(executor, task.Job).TicksOf(task.RunLots);

    private bool TryDeposit(FacilityInstance executor, TaskInstance task)
    {
        var output = JobRecipe.Made(Catalog, task);
        var storage = executor.LocalStorage;

        // The occupancy the buffer will read once this output and every cargo aboard has landed,
        // each holding floored once (co-input plan, Calls 8). The start check asked the same, and a
        // line loads only what will land beside it, so this fits in play and RunAwaitingDeposit is
        // a defensive path. Ignoring the cargo would let a deposit take room a head is about to land
        // in; comparing a quantity with a floored room instead would refuse by a rounding unit
        // exactly where the start check, flooring each holding once, said yes.
        if (_storage.Find(storage) is null
            || !_storage.Fits(storage, new[] { output }, countAboard: true))
        {
            task.RunAwaitingDeposit = true;
            Postpone(executor, task, PostponeReason.DestinationFull, new Dictionary<string, long>
            {
                ["room"] = Room(storage, output.Item),
                ["need"] = output.Quantity,
            });
            executor.Status = ExecutorStatus.AllQueuedTasksBlocked;
            return false;
        }

        _storage.Deposit(storage, output.Item, output.Quantity);
        task.LotsDone += task.RunLots;
        task.RunActive = false;
        task.RunAwaitingDeposit = false;
        task.RunLots = 0;
        task.TicksDoneThisRun = 0;
        task.EnergyChargedThisRun = 0;
        task.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.RunCompleted, null);

        // In what it makes and not in lots, which are no word of the player's: the log prints these as they are.
        var lot = JobRecipe.Of(Catalog, task.Job).Output.Quantity;
        var done = new Dictionary<string, long>
        {
            ["task"] = task.Id.Value,
            ["done"] = task.LotsDone * lot,
        };
        if (task.Lots is { } asked)
        {
            done["of"] = asked * lot;
        }

        Emit(EventCategory.Production, EventCode.RunCompleted, executor.Id.Value, done);

        if (task.Lots is { } target && task.LotsDone >= target)
        {
            task.State = TaskState.Complete;
            task.CompletedAtTick = State.Clock.Tick;
            task.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.Completed, null);
            executor.Current = null;
            Emit(EventCategory.Production, EventCode.TaskCompleted, executor.Id.Value,
                new Dictionary<string, long> { ["task"] = task.Id.Value });
            Retire(executor.Queue, task.Id);
        }

        return true;
    }

    private static EventCategory CategoryFor(PostponeReason reason) =>
        reason == PostponeReason.InsufficientEnergy ? EventCategory.Power : EventCategory.Production;

    private void Postpone(FacilityInstance executor, TaskInstance task, PostponeReason reason) =>
        Postpone(executor, task, reason, SimEvent.NoData);

    private void Postpone(
        FacilityInstance executor,
        TaskInstance task,
        PostponeReason reason,
        IReadOnlyDictionary<string, long> data)
    {
        executor.BlockReason = reason;
        PostponeTask(executor.Id, task, reason, CategoryFor(reason), data);
    }

    /// <summary>
    /// Records a postponement on the task alone. The executor's <c>BlockReason</c> is not touched:
    /// a task passed over while its executor runs something else is a fact about that task, and
    /// the executor is not blocked.
    /// </summary>
    private void PostponeTask(
        ExecutorId executor,
        TaskInstance task,
        PostponeReason reason,
        EventCategory category,
        IReadOnlyDictionary<string, long>? data = null)
    {
        task.State = TaskState.Postponed;
        task.LastReason = reason;
        task.PostponedAtTick = State.Clock.Tick;

        // Edge-triggered. A task blocked on the same thing for a thousand ticks made one decision,
        // not a thousand, and emitting it every tick would bury everything else in the console. A
        // room's haul or job says why it waits on its own row and on its room, and writes no event:
        // the room programs journal a job started, a job finished and an order complete, and nothing
        // per haul or run (room programs spec, Decision 11). A job is no haul, so it is excluded by its
        // amount, which a room's job always has and a standing order never: without that a room with no
        // power, or a run it cannot put down, wrote a postpone event (fix round 1, item 7). Its order would
        // not tell, since a reactor's batch for a need has none.
        if (task.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.Postponed, reason)
            && task.Purpose == HaulPurpose.None
            && !(task.IsJob && task.Lots is not null))
        {
            Emit(category, PostponeReasons.EventCodeOf(reason), executor.Value, data ?? SimEvent.NoData);
        }
    }
}
