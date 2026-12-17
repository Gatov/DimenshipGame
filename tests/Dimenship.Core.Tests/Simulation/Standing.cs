using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Tests;

/// <summary>
/// Puts work on an executor's queue by writing it into the state, as <c>ScenarioSeeder</c> writes a
/// scenario's standing hauls and a passive source's standing order. Nothing in play queues work by
/// hand any more (the command went with the old plans, room programs plan Task 12), but a line still
/// carries the hauls a scenario authors and a passive source still runs its queue, so the tests of
/// those mechanics (the belt, power, utilization) set their work up here.
/// <para>
/// It is not a way to run a room: a commandable factory or reactor runs its program and never reads
/// its queue, so a <see cref="Produce"/> written onto one is never started. The snapshot shows the
/// work from the next tick, because a write to the state is not a command and rebuilds nothing.
/// </para>
/// </summary>
internal static class Standing
{
    /// <summary>Queues <paramref name="action"/> on <paramref name="executor"/>, last in its queue, and returns its id.</summary>
    public static TaskId Queue(this SimulationEngine engine, TaskAction action, ExecutorId executor)
    {
        var state = engine.State;
        var task = new TaskInstance
        {
            Id = state.Tasks.Mint(),
            Script = new TaskScript(action),
            ExecutorId = executor,
            EnqueuedAtTick = state.Clock.Tick,
        };

        var queue = state.Vessel.Facilities.FirstOrDefault(f => f.Id == executor)?.Queue
            ?? state.Vessel.Transports.FirstOrDefault(t => t.Id == executor)?.Queue
            ?? throw new ArgumentException($"No executor '{executor}'.", nameof(executor));
        state.Tasks.Add(task);
        queue.Add(task.Id);
        return task.Id;
    }
}
