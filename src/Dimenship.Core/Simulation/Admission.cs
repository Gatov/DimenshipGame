namespace Dimenship.Core.Simulation;

/// <summary>
/// One storage's admitted work and the floors it is owed
/// (<c>docs/superpowers/specs/2026-12-16-co-input-room-design.md</c>, Decisions 2 and 3): the
/// longest prefix of the queued work there, in task-id order, whose floors fit beside everything
/// already in, aboard and pending; <see cref="NeedIn"/>, the most of each item one run of any
/// admitted schematic takes; and <see cref="NeedOut"/>, the room one run's output of each
/// facility's configured schematic and of each admitted task needs, summed over the facilities.
/// <para>
/// Derived from state and never saved (spec Decision 5): <see cref="RoomBudget.Admit"/> builds it,
/// and every rule that decides who may take room at the storage reads the one it was handed, so a
/// booking, a run's start and a launch measure against the same floors. Both lists are per-item
/// tallies in first-seen order, never a dictionary, because declaration order is the determinism
/// contract and a hash order is not one.
/// </para>
/// <para>
/// The two needs are kept apart rather than summed into one floor because the share rule (spec
/// Decision 4) divides the room left after the outputs in proportion to the inputs alone; a single
/// floor list could not say which part of a component's floor is the bulkheads' kit and which the
/// pressing's output.
/// </para>
/// </summary>
internal sealed record Admission(IReadOnlyList<TaskId> Tasks, IReadOnlyList<ItemAmount> NeedIn, IReadOnlyList<ItemAmount> NeedOut)
{
    /// <summary>
    /// Nothing admitted and nothing owed: what a storage no facility works out of admits (the main
    /// hold, a pad's hold, a hangar), and what a storage the engine has not derived reads as. Its
    /// floors are empty, so the rules over it are the plain room the storage physically has, less
    /// what it holds back for expeditions away.
    /// </summary>
    public static Admission None { get; } =
        new(Array.Empty<TaskId>(), Array.Empty<ItemAmount>(), Array.Empty<ItemAmount>());

    /// <summary>
    /// The floor of one item: one run's kit of it plus one run's output of it, which is the least
    /// the storage keeps for that item whatever else fills it (spec Decision 2). A component that is
    /// both the bulkheads' input and the pressing's output is owed both.
    /// </summary>
    public long Floor(ItemId item) => StorageMath.AmountIn(NeedIn, item) + StorageMath.AmountIn(NeedOut, item);

    /// <summary>Whether an admitted task takes this item at all.</summary>
    public bool Takes(ItemId item) => StorageMath.AmountIn(NeedIn, item) > 0;

    /// <summary>Whether the task is in the admitted prefix.</summary>
    public bool Admits(TaskId task) => Tasks.Contains(task);
}
