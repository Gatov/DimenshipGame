namespace Dimenship.Core.Programs;

/// <summary>
/// How a reading is compared to a value: the condition language's one comparison, which the demo's
/// mission programs (<c>MissionProgram</c>, <c>CorridorWatch</c>) read in the shell model.
/// <para>
/// It stood beside the task-script gate (a <c>Condition</c> on every task, with its operands and
/// evaluator) until that gate went with the old plans (room programs plan, Task 12). The comparison
/// stays in the kernel's program vocabulary rather than moving into the demo, so the programs a player
/// will write compare the same way the demo's do, and a second set of names is never made for it.
/// </para>
/// </summary>
public enum Comparison
{
    LessThan,
    LessOrEqual,
    Equal,
    NotEqual,
    GreaterOrEqual,
    GreaterThan,
}
