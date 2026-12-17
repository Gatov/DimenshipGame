using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// What the shell reads of one slot's space: where it stands, what it costs, how much of that is
/// fitted, what the hold has of the material, the order bringing it, and the order that would bring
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
/// <paramref name="Order"/> is the newest order still active whose goal is the material and which ends
/// at the slot's own buffer, and null when there is none. "Newest" is the highest id, because a
/// cancelled order is followed by the remainder's and two can be live for a moment; the inspector's
/// HOLD and CANCEL should reach the one the player last asked for. <paramref name="InHold"/> is
/// storage's <i>free</i> stock of the material: what it contains less what a room's call or a delivery
/// has set aside and not loaded (<see cref="ItemStock.Held"/>), which an order cannot plan on.
/// </para>
/// <para>
/// <paramref name="Remainder"/> is the order for everything still owed, delivered into the slot's
/// buffer, and null unless the space is <see cref="SpaceState.Preparing"/> and something is owed.
/// <see cref="SpaceReading.Owed"/> is already net of cargo on the line and of every order still to
/// send, so a covered space owes nothing and offers nothing, a partly covered one offers what is
/// left, and an offer can never be an over-order, which the kernel would refuse at placing
/// (<c>docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md</c>, Decision 4). There is no
/// batch limit: the whole price is ordered at once. PREPARE orders nothing and ORDER BULKHEADS is a
/// separate press (Decision 3, amended). It has no assembly target: nothing is commissioned by it.
/// </para>
/// <para>
/// It read the old committed plans beside the orders until the plans went (room programs plan,
/// Task 12).
/// </para>
/// </summary>
public sealed record SpacePreparation(
    SpaceState State,
    ItemId Material,
    long Price,
    long Fitted,
    long InHold,
    OrderId? Order,
    OrderRequest? Remainder)
{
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

        var remainder = space.State == SpaceState.Preparing && space.Owed > 0
            ? new OrderRequest(new ItemAmount(material, space.Owed), executor.LocalStorage)
            : null;

        OrderId? order = null;
        foreach (var candidate in snapshot.Orders)
        {
            if (candidate.State == OrderState.Active
                && candidate.Goal.Item == material
                && candidate.Destination == executor.LocalStorage
                && (order is not { } newest || candidate.Id.Value > newest.Value))
            {
                order = candidate.Id;
            }
        }

        return new SpacePreparation(space.State, material, space.Price, space.Fitted, inHold, order, remainder);
    }
}
