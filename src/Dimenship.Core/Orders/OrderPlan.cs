using Dimenship.Core.Simulation;

namespace Dimenship.Core.Orders;

/// <summary>
/// Identifier for an order. Assigned by the engine when an order is placed, in placing order, and
/// never reused, so a plan can name another order as one that counts on the same stock
/// (<see cref="StockUse.AlsoCountedOnBy"/>) without holding the order itself, which the plan would
/// then keep alive past its finishing.
/// </summary>
public readonly record struct OrderId(long Value)
{
    public override string ToString() =>
        Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

/// <summary>
/// What the player asks for: an item and a quantity, and where it goes (room programs spec,
/// Decisions 1, 3, 7 and 9). A request is planned, never placed: <see cref="OrderPlanner.Plan"/> turns
/// it into an <see cref="OrderPlan"/>, and the plan is what the player approves.
/// <para>
/// <paramref name="Rooms"/> are the player's own picks, by recipe, before approval (Decision 3); a
/// pick for a recipe the plan does not use is ignored, so a pick survives a quantity change that
/// drops the job and comes back with it. <paramref name="Recipe"/> runs that recipe whatever storage
/// already holds of its product, which is how the player asks for a recipe planning never picks by
/// itself (recycling Scrap, Decision 9) and how a reactor converts what storage is full of (Decision 5).
/// </para>
/// <para>
/// <paramref name="Destination"/> and <paramref name="AssemblyTarget"/> say where the goods go once
/// made (a slot, Decision 7); planning reads storage for such a goal like any other, because the
/// goods pass through storage on their way.
/// </para>
/// </summary>
public sealed record OrderRequest(
    ItemAmount Goal,
    StorageId? Destination = null,
    ExecutorId? AssemblyTarget = null,
    SchematicId? Recipe = null,
    IReadOnlyDictionary<SchematicId, ExecutorId>? Rooms = null);

/// <summary>
/// One job of an order: one recipe, a number of runs, and the room that will run them (Decision 1).
/// The room is chosen here and never changes after approval (Decision 3), which is why it is part of
/// the plan the player sees rather than something the kernel decides later and the player cannot read.
/// <paramref name="EstimatedTicks"/> is when the job is expected done, counted from now: the room's own
/// estimate, or later when the jobs that make its inputs are expected to end after it.
/// </summary>
public sealed record PlannedJob(SchematicId Schematic, int Runs, ExecutorId Room, long EstimatedTicks);

/// <summary>
/// Material nothing aboard makes and storage lacks: mined material (Decision 1). The order can still
/// be approved, and its room waits for the material and says so; refusing it would leave a player who
/// has a trip on the way unable to order what the trip is for.
/// </summary>
public sealed record Shortage(ItemId Item, long Quantity);

/// <summary>
/// Stock in storage this order counts on (Decision 6). No order owns stock, so two orders may count
/// on the same; <paramref name="AlsoCountedOnBy"/> names the unfinished orders that also do, filled
/// only when storage has too little for them all, so the plan says
/// <c>USES 2 COMPONENTS FROM STORAGE · BULKHEADS #1 NEEDS THEM TOO</c> when it bites and stays quiet
/// when there is plenty. It shows the double-booking and fixes nothing: fixing it is the player's.
/// </summary>
public sealed record StockUse(ItemId Item, long Quantity, IReadOnlyList<OrderId> AlsoCountedOnBy);

/// <summary>
/// Where a raw material an order takes has to come from (reactor program spec, Decision 1), so the plan says
/// before it is approved whether to mine.
/// </summary>
public enum RawSource
{
    /// <summary>Storage has all of it free.</summary>
    InStorage,

    /// <summary>The reactors have to make the rest.</summary>
    Reactors,

    /// <summary>Storage lacks some, and either a miner brings it or the reactors do without it, slowly, from what the vessel gathers by itself.</summary>
    MineOrWait,

    /// <summary>Storage lacks some, and something that needs it can be made from nothing else.</summary>
    MineOnly,
}

/// <summary>
/// One raw material of an order (reactor program spec, Decision 1): what its factory jobs take of something a
/// reactor makes, or what making what is missing takes of a mined one, in whole runs.
/// <paramref name="InStorage"/> is how much of <paramref name="Needed"/> storage has free, never more than
/// it. Other orders' needs are not counted, because the reactors count every order together and make more.
/// </summary>
public sealed record RawNeed(ItemId Item, long Needed, long InStorage, RawSource Source)
{
    /// <summary>Whether the player has to act or wait on it: storage lacks some, and the reactors alone do not simply make it.</summary>
    public bool NeedsMining => Source is RawSource.MineOrWait or RawSource.MineOnly;
}

/// <summary>
/// A request planned against storage as it stands: the jobs that make it, makers first, what only
/// mining can bring, what it takes from storage, whether it would overfill storage, and when it is
/// expected done (Decisions 1, 3, 5 and 6).
/// <para>
/// A plan with a <paramref name="Refusal"/> cannot be placed. It still carries every job that found a
/// room, so the player sees what the rest of the order would be while fixing what was refused; a job
/// no room could take is left out of <paramref name="Jobs"/>. Shortages and an overfill are warnings and
/// never refusals (Decisions 1 and 5): the player may know a trip is on its way, or mean to eject.
/// </para>
/// </summary>
public sealed record OrderPlan(
    OrderRequest Request,
    IReadOnlyList<PlannedJob> Jobs,
    IReadOnlyList<Shortage> Shortages,
    IReadOnlyList<StockUse> Uses,
    bool WillOverfillStorage,
    long EstimatedTicks,
    string? Refusal)
{
    /// <summary>
    /// What the order takes that reactors make, in the order it was first needed, then what making the
    /// missing part of it takes. Empty for an order of something a reactor makes, which lists its own job.
    /// </summary>
    public IReadOnlyList<RawNeed> Raws { get; init; } = Array.Empty<RawNeed>();
}
