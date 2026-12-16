using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// One storage's admitted work and the floors it is owed
/// (<c>docs/superpowers/specs/2026-12-16-co-input-room-design.md</c>, Decisions 2 and 3): the
/// longest prefix of the queued work there, in task-id order, whose floors fit beside everything
/// already in, aboard and pending, and the floors themselves, kept per owner (<see cref="Kits"/>).
/// <para>
/// <b>Floors are kept per plan</b>, because claims make stock a plan's and not the storage's. A
/// floor kept per item was "satisfied" by stock another plan held, which the owner of the floor
/// could not spend: in the replays, two plans at one buffer each held what the other's run lacked,
/// and each line refused to book the missing input because the item's floor already read full
/// (<c>docs/reviews/2026-12-16-co-input-room-replays.md</c>, section 2, Cause 3). A plan's floor is
/// measured against its own holding, cargo and pending output, so no other plan's stock can fill it.
/// </para>
/// <para>
/// Derived from state and never saved (spec Decision 5): <see cref="RoomBudget.Admit"/> builds it,
/// and every rule that decides who may take room at the storage reads the one it was handed, so a
/// booking, a run's start and a launch measure against the same floors. Every list is a tally in
/// first-seen order, never a dictionary, because declaration order is the determinism contract and
/// a hash order is not one.
/// </para>
/// <para>
/// <see cref="NeedIn"/> and <see cref="NeedOut"/> are the floors summed over every owner: what the
/// share rule (spec Decision 4) divides room by, and what a reader asks of the storage as a whole.
/// The two needs are kept apart rather than summed into one floor because the share rule divides
/// the room left after the outputs in proportion to the inputs alone.
/// </para>
/// </summary>
internal sealed record Admission(
    IReadOnlyList<TaskId> Tasks,
    IReadOnlyList<KitFloor> Kits,
    IReadOnlyList<ItemAmount> NeedIn,
    IReadOnlyList<ItemAmount> NeedOut)
{
    /// <summary>
    /// Nothing admitted and nothing owed: what a storage no facility works out of admits (the main
    /// hold, a pad's hold, a hangar), and what a storage the engine has not derived reads as. Its
    /// floors are empty, so the rules over it are the plain room the storage physically has, less
    /// what it holds back for expeditions away.
    /// </summary>
    public static Admission None { get; } =
        new(Array.Empty<TaskId>(), Array.Empty<KitFloor>(), Array.Empty<ItemAmount>(), Array.Empty<ItemAmount>());

    /// <summary>The floor of one item over every owner: one run's kit of it plus one run's output.</summary>
    public long Floor(ItemId item) => StorageMath.AmountIn(NeedIn, item) + StorageMath.AmountIn(NeedOut, item);

    /// <summary>Whether any admitted task takes this item at all.</summary>
    public bool Takes(ItemId item) => StorageMath.AmountIn(NeedIn, item) > 0;

    /// <summary>Whether the task is in the admitted prefix.</summary>
    public bool Admits(TaskId task) => Tasks.Contains(task);

    /// <summary>One owner's floors, or none: an owner with no admitted task here is owed nothing.</summary>
    public KitFloor? KitOf(PlanId? owner)
    {
        foreach (var kit in Kits)
        {
            if (kit.Owner == owner)
            {
                return kit;
            }
        }

        return null;
    }
}

/// <summary>
/// One owner's floors at a storage: the plan whose admitted tasks they are, or null for the tasks
/// queued by hand, which draw free stock only and so share one partition with it. <see cref="NeedIn"/>
/// is the most of each item one run of any of the owner's admitted schematics takes, and
/// <see cref="NeedOut"/> the most one run of them makes, per facility, summed over the facilities.
/// </summary>
internal sealed record KitFloor(PlanId? Owner, IReadOnlyList<ItemAmount> NeedIn, IReadOnlyList<ItemAmount> NeedOut)
{
    /// <summary>The owner's floor of one item: its kit of it plus its output of it.</summary>
    public long Floor(ItemId item) => StorageMath.AmountIn(NeedIn, item) + StorageMath.AmountIn(NeedOut, item);

    /// <summary>Whether one of the owner's admitted tasks takes this item.</summary>
    public bool Takes(ItemId item) => StorageMath.AmountIn(NeedIn, item) > 0;
}
