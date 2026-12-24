namespace Dimenship.Core.Programs;

/// <summary>
/// How a reading is compared to a value: the condition language's one comparison.
/// <para>
/// It stood beside the task-script gate (a <c>Condition</c> on every task, with its operands and
/// evaluator) until that gate went with the old plans (room programs plan, Task 12). The comparison
/// stays in the kernel's program vocabulary, so every program a player writes compares the same way.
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
