using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// What the shell reads of one slot's space: where it stands, what it costs, how much of that is
/// fitted, what the hold has of the material, the plan bringing it, and the order that would bring
/// the rest. A pure projection over a snapshot, thrown away when the caller is done, like
/// <see cref="ConstructionProgress"/> and for the same reason: the inspector and the Operations
/// composer need one answer, and the kernel owning interface vocabulary would be worse than either.
/// <para>
/// The projection names no content id. The material comes from the snapshot
/// (<see cref="WorldSnapshot.PreparationMaterial"/>) and the hold is the caller's argument, so the
/// kernel stays free of any shipped vessel and a scenario that calls its material something else
/// needs no change here.
/// </para>
/// <para>
/// <paramref name="Plan"/> is the newest plan still <see cref="PlanState.Active"/> whose goal is the
/// material and which ends at the slot's own buffer, and null when there is none. "Newest" is the
/// highest id, because a cancelled order is followed by the remainder's and two can be live for a
/// moment; the inspector's HOLD and CANCEL should reach the one the player last asked for.
/// <paramref name="InHold"/> is the hold's <i>free</i> stock of the material: what it contains less
/// what plans hold there. An order draws free stock only (the planner's supply is the hold's free
/// stock and nothing else), so the physical amount told the player there were bulkheads to send
/// when a batch under way had already claimed them, and the next order would have to make its own.
/// </para>
/// <para>
/// <paramref name="Remainder"/> is the next batch of what is still owed, delivered into the slot's
/// buffer: at most <see cref="BatchLimit"/>, and null unless the space is
/// <see cref="SpaceState.Preparing"/>, something is owed, and no preparation plan is active.
/// <see cref="SpaceReading.Owed"/> is already net of cargo on the line and of every plan still to
/// send, so a covered space owes nothing and offers nothing, and an offer can never be an
/// over-order, which the kernel would refuse at commit
/// (<c>docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md</c>, Decision 4). The "no
/// active plan" condition is the batching: while a batch is under way the rest is still owed, and
/// offering it would order a second batch beside the first, which is what the limit exists to
/// prevent. It has no assembly target: nothing is commissioned by it.
/// </para>
/// </summary>
public sealed record SpacePreparation(
    SpaceState State,
    ItemId Material,
    long Price,
    long Fitted,
    long InHold,
    PlanId? Plan,
    OrderGoal? Remainder)
{
    /// <summary>
    /// The most the <see cref="Remainder"/> orders at once: three bulkheads, in milli-units. A
    /// <b>stopgap</b>. One order for 3.8 or more bulkheads never completes, because the Factory
    /// Alpha and Reactor Alpha buffers each fill with what the other is waiting to send it
    /// (<c>docs/reviews/2026-12-16-co-input-deadlock.md</c>), and every preparation costs six or
    /// more, so the owner approved ordering a slot in sequential batches of three on 2026-12-16
    /// while the kernel fix is designed separately. It did <b>not</b> clear the deadlock: measured,
    /// batches of three stall too, and so do batches of one
    /// (<c>docs/reviews/2026-12-16-unfinished-vessel-first-choices.md</c>), so the limit is a
    /// smaller order, not a safe one, and no slot is yet finishable. This constant, and the "no
    /// active plan" condition on <see cref="Remainder"/>, go when the co-input fix
    /// (<c>docs/superpowers/specs/2026-12-16-co-input-room-design.md</c>) lands; until then do not
    /// read a batch under the limit as a guarantee that it completes.
    /// </summary>
    public const long BatchLimit = 3_000;

    /// <summary>
    /// Projects <paramref name="slot"/>'s space from a snapshot, or null when the vessel has no
    /// preparation. Throws, as <see cref="ConstructionProgress.For"/> does, when the snapshot has no
    /// such executor: a caller naming a slot that is not there has a bug to find, not a state to draw.
    /// </summary>
    public static SpacePreparation? For(WorldSnapshot snapshot, ExecutorId slot, StorageId hold)
    {
        if (snapshot.PreparationMaterial is not { } material)
        {
            return null;
        }

        var executor = snapshot.Executors.FirstOrDefault(e => e.Id == slot)
            ?? throw new KeyNotFoundException($"No executor '{slot}' in this snapshot.");
        var space = executor.Space;

        var stock = snapshot.Storages
            .FirstOrDefault(s => s.Id == hold)?.Items
            .FirstOrDefault(i => i.Id == material);
        var inHold = stock is null ? 0 : stock.Amount - stock.Held;

        PlanId? plan = null;
        foreach (var candidate in snapshot.Plans)
        {
            if (candidate.State == PlanState.Active
                && candidate.Goal.Item == material
                && candidate.Destination == executor.LocalStorage
                && (plan is not { } newest || candidate.Id.Value > newest.Value))
            {
                plan = candidate.Id;
            }
        }

        var remainder = space.State == SpaceState.Preparing && space.Owed > 0 && plan is null
            ? new OrderGoal(new ItemAmount(material, Math.Min(space.Owed, BatchLimit)), executor.LocalStorage)
            : null;

        return new SpacePreparation(space.State, material, space.Price, space.Fitted, inHold, plan, remainder);
    }
}
