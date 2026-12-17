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
    /// extractor and its hydrogen), or anything else with nothing queued. A room never comes here; it
    /// runs its program (<see cref="StepRoom"/>).
    /// <para>
    /// What is left of the old executor is what a standing order needs: finish a changeover, put down
    /// a run that would not fit, work a run, else start the next run of the first task in the queue
    /// that can start, changing over first when the facility is set up for another recipe. Priorities,
    /// holds, start conditions, claims and the room budget went with the old plans (room programs plan,
    /// Task 12): a standing order is queued by no one, so none of them could ever apply to it.
    /// </para>
    /// </summary>
    private void StepProducer(FacilityInstance executor)
    {
        executor.BlockReason = null;

        if (executor.SwitchOverRemaining > 0)
        {
            AdvanceSwitchOver(executor);
            return;
        }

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

        SelectAndStart(executor);
    }

    /// <summary>
    /// Starts the first task that can start: the one in hand, then any queued on the recipe the facility
    /// is set up for, then the rest in queue order, so a facility keeps producing instead of
    /// reconfiguring; a task on another recipe begins a changeover. When nothing can start, every
    /// unfinished task records why.
    /// </summary>
    private void SelectAndStart(FacilityInstance executor)
    {
        var current = CurrentOf(executor);
        var queued = Queued(executor).ToList();
        var setUp = queued.Where(t => t.Produce.Schematic == executor.Configured);
        var candidates = (current is { IsFinished: false } ? new[] { current } : Array.Empty<TaskInstance>())
            .Concat(setUp)
            .Concat(queued.Where(t => t.Produce.Schematic != executor.Configured));
        foreach (var task in candidates)
        {
            if (task.IsFinished || !CanStart(executor, task, out _))
            {
                continue;
            }

            executor.Current = task.Id;
            if (executor.Configured is null || executor.Configured == task.Produce.Schematic || SwitchOverTicks(executor) <= 0)
            {
                executor.Configured = task.Produce.Schematic;
                StartRun(executor, task);
            }
            else
            {
                BeginSwitchOver(executor, task);
            }

            return;
        }

        var pending = 0;
        foreach (var task in Queued(executor))
        {
            if (task.IsFinished)
            {
                continue;
            }

            pending++;
            CanStart(executor, task, out var reason);
            Postpone(executor, task, reason);
        }

        if (pending == 0)
        {
            executor.Status = ExecutorStatus.NoTasksQueued;
            executor.Current = null;
            return;
        }

        if (executor.Status != ExecutorStatus.AllQueuedTasksBlocked)
        {
            Emit(EventCategory.Production, EventCode.AllTasksBlocked, executor.Id.Value,
                new Dictionary<string, long> { ["queued"] = pending });
        }

        executor.Status = ExecutorStatus.AllQueuedTasksBlocked;
    }

    private void BeginSwitchOver(FacilityInstance executor, TaskInstance task)
    {
        executor.SwitchOverRemaining = SwitchOverTicks(executor);
        executor.SwitchTarget = task.Id;
        Emit(EventCategory.Production, EventCode.SwitchOverStarted, executor.Id.Value,
            new Dictionary<string, long>
            {
                ["task"] = task.Id.Value,
                ["ticks"] = SwitchOverTicks(executor),
            });

        // The tick that decides to reconfigure is the first tick of the reconfiguration, not
        // a free one spent deciding. Otherwise a switch-over always costs its ticks plus one.
        AdvanceSwitchOver(executor);
    }

    private void AdvanceSwitchOver(FacilityInstance executor)
    {
        executor.SwitchOverRemaining--;
        executor.Status = ExecutorStatus.SwitchingOver;

        if (executor.SwitchOverRemaining > 0)
        {
            return;
        }

        var target = State.Tasks.Task(executor.SwitchTarget!.Value)!;
        executor.Configured = target.Produce.Schematic;
        executor.SwitchTarget = null;
        Emit(EventCategory.Production, EventCode.SwitchOverCompleted, executor.Id.Value,
            new Dictionary<string, long> { ["task"] = target.Id.Value });

    }

    /// <summary>
    /// Whether a run can start now: every input in the facility's buffer, and room there for its output
    /// beside the stock and every cargo aboard a line bound for it, so a run that starts can always put
    /// its output down. Room is checked before anything is consumed: a facility that cannot place its
    /// output must not shred its input for nothing.
    /// </summary>
    private bool CanStart(FacilityInstance executor, TaskInstance task, out PostponeReason reason)
    {
        var schematic = Catalog.Schematics.Get(task.Produce.Schematic);
        var storage = executor.LocalStorage;

        foreach (var input in schematic.Inputs)
        {
            if (Available(storage, input.Item) < input.Quantity)
            {
                reason = PostponeReason.InsufficientInputMaterial;
                return false;
            }
        }

        if (!_storage.RunFits(storage, schematic))
        {
            reason = PostponeReason.DestinationFull;
            return false;
        }

        reason = PostponeReason.SafetyLock;
        return true;
    }

    private void StartRun(FacilityInstance executor, TaskInstance task)
    {
        var schematic = Catalog.Schematics.Get(task.Produce.Schematic);
        var storage = executor.LocalStorage;

        foreach (var input in schematic.Inputs)
        {
            _storage.Withdraw(storage, input.Item, input.Quantity);
        }

        executor.Current = task.Id;
        task.RunActive = true;
        task.WorkDoneThisRun = 0;
        task.EnergyChargedThisRun = 0;
        task.State = TaskState.Running;
        task.LastReason = null;
        task.PostponedAtTick = null;
        task.FirstStartedAtTick ??= State.Clock.Tick;
        task.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.Started, null);

        var started = new Dictionary<string, long>
        {
            ["task"] = task.Id.Value,
            ["run"] = task.CompletedRuns + 1,
        };
        if (task.Produce.Runs is { } requestedRuns)
        {
            started["of"] = requestedRuns;
        }

        Emit(EventCategory.Production, EventCode.RunStarted, executor.Id.Value, started);

        AdvanceRun(executor, task);
    }

    private void AdvanceRun(FacilityInstance executor, TaskInstance task)
    {
        var effort = Catalog.Schematics.Get(task.Produce.Schematic).EffortPerRun.Value;
        var charge = RunCharge(executor, task, out var work, out var targetTotal);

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

        Work(executor, task, charge, work, targetTotal);
        executor.Status = ExecutorStatus.RunningTask;

        if (task.WorkDoneThisRun >= effort)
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

    /// <summary>One tick of granted work on a run: its charge drawn, its work done, and it running.</summary>
    private void Work(FacilityInstance executor, TaskInstance task, long charge, long work, long targetTotal)
    {
        State.Vessel.Energy.DrawLastTick += charge;
        executor.PowerDrawLastTick += charge;
        task.EnergyChargedThisRun = targetTotal;
        task.WorkDoneThisRun += work;
        task.State = TaskState.Running;
        task.LastReason = null;
        task.PostponedAtTick = null;
    }

    /// <summary>
    /// This tick's energy charge for a run, and the work it buys. Charged cumulatively rather than
    /// as a per-tick slice: the final tick's work equals the full effort, so the target lands
    /// exactly on the schematic's energy and the rounding remainder settles itself.
    /// </summary>
    private long RunCharge(FacilityInstance executor, TaskInstance task, out long work, out long targetTotal)
    {
        var schematic = Catalog.Schematics.Get(task.Produce.Schematic);
        var effort = schematic.EffortPerRun.Value;
        work = Math.Min(WorkRate(executor), effort - task.WorkDoneThisRun);
        targetTotal = schematic.EnergyPerRun.Value * (task.WorkDoneThisRun + work) / effort;
        return targetTotal - task.EnergyChargedThisRun;
    }

    private bool TryDeposit(FacilityInstance executor, TaskInstance task)
    {
        var schematic = Catalog.Schematics.Get(task.Produce.Schematic);
        var storage = executor.LocalStorage;

        // The occupancy the buffer will read once this output and every cargo aboard has landed,
        // each holding floored once (co-input plan, Calls 8). The start check asked the same, and a
        // line loads only what will land beside it, so this fits in play and RunAwaitingDeposit is
        // a defensive path. Ignoring the cargo would let a deposit take room a head is about to land
        // in; comparing a quantity with a floored room instead would refuse by a rounding unit
        // exactly where the start check, flooring each holding once, said yes.
        if (_storage.Find(storage) is null
            || !_storage.Fits(storage, new[] { schematic.Output }, countAboard: true))
        {
            task.RunAwaitingDeposit = true;
            Postpone(executor, task, PostponeReason.DestinationFull, new Dictionary<string, long>
            {
                ["room"] = Room(storage, schematic.Output.Item),
                ["need"] = schematic.Output.Quantity,
            });
            executor.Status = ExecutorStatus.AllQueuedTasksBlocked;
            return false;
        }

        _storage.Deposit(storage, schematic.Output.Item, schematic.Output.Quantity);
        task.RunActive = false;
        task.RunAwaitingDeposit = false;
        task.WorkDoneThisRun = 0;
        task.EnergyChargedThisRun = 0;
        task.CompletedRuns++;
        task.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.RunCompleted, null);

        var done = new Dictionary<string, long>
        {
            ["task"] = task.Id.Value,
            ["done"] = task.CompletedRuns,
        };
        if (task.Produce.Runs is { } requestedRuns)
        {
            done["of"] = requestedRuns;
        }

        Emit(EventCategory.Production, EventCode.RunCompleted, executor.Id.Value, done);

        if (task.Produce.Runs is { } target && task.CompletedRuns >= target)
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
        // order: without that a room with no power, or a run it cannot put down, wrote a postpone
        // event, which an order's job never did before Task 12 (fix round 1, item 7).
        if (task.RecordAttempt(State.Clock.Tick, TaskAttemptOutcome.Postponed, reason)
            && task.Purpose == HaulPurpose.None
            && State.Orders.Owning(task.Id) is null)
        {
            Emit(category, PostponeReasons.EventCodeOf(reason), executor.Value, data ?? SimEvent.NoData);
        }
    }
}
