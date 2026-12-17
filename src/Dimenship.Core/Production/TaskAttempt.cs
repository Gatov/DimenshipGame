using Dimenship.Core.Simulation;

namespace Dimenship.Core.Production;

/// <summary>
/// One recorded step in a task's execution history.
/// <para>
/// A postponement once named who it waited behind: the task that outranked it, or the plan holding
/// its stock or its room. Priorities and plans went with the old rules (room programs plan, Task 12),
/// and a room's wait now names its own cause, so an attempt records the reason alone.
/// </para>
/// </summary>
public sealed record TaskAttempt(
    long Tick,
    TaskAttemptOutcome Outcome,
    PostponeReason? Reason);
