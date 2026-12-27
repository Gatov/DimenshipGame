using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Orders;

/// <summary>
/// Identifier for an order. Assigned by the engine when an order is placed, in placing order, and
/// never reused, so an event, a haul or a card can name an order without holding the order itself, which it would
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
/// pick for a recipe the plan does not use is ignored. A room picked makes the whole amount, whatever storage already
/// holds of the goal, and so does <paramref name="Recipe"/>, which is how the player asks for a recipe planning never picks by
/// itself (recycling Scrap, Decision 9) and how a reactor converts what storage is full of (Decision 5).
/// </para>
/// <para>
/// <paramref name="Destination"/> and <paramref name="AssemblyTarget"/> say where the goods go once
/// made (a slot, Decision 7); planning reads storage for such a goal like any other, because the
/// goods pass through storage on their way.
/// </para>
/// <para>
/// <paramref name="Design"/> asks for a new bot instead (bot equipment spec, Decision 8): the goal is then one unit of the
/// design's frame, and the one job is to build it. No recipe makes a bot, so a bot's goal without a design is refused.
/// </para>
/// <para>
/// <paramref name="Refit"/> asks instead for a bot of the roster to be fitted otherwise (Decision 9). The goal is one unit
/// of its frame too, since the unit that leaves the hangar for it is the one that comes back.
/// </para>
/// </summary>
public sealed record OrderRequest(
    ItemAmount Goal,
    StorageId? Destination = null,
    ExecutorId? AssemblyTarget = null,
    SchematicId? Recipe = null,
    IReadOnlyDictionary<SchematicId, ExecutorId>? Rooms = null,
    BotDesign? Design = null,
    BotRefit? Refit = null);

/// <summary>
/// One bot, and every fitting it is to have after one visit to a factory (bot equipment spec, Decision 9). What it has now is
/// not named: planning reads it off the roster (<see cref="OrderPlan.From"/>), so no caller can state it wrong.
/// </summary>
public sealed record BotRefit(BotId Bot, BotBuild To);

/// <summary>
/// One job of an order: one recipe, a number of lots, and the room that will make them (Decision 1). For a design the recipe
/// is the setup of its frame (<see cref="JobRecipe.SetupOf(ItemId)"/>) and the lot is one.
/// The room is chosen here and never changes after approval (Decision 3), which is why it is part of
/// the plan the player sees rather than something the kernel decides later and the player cannot read.
/// <paramref name="EstimatedTicks"/> is when the job is expected done, counted from now, were everything it takes in
/// storage: when a part nobody makes will come is not the planner's to guess.
/// </summary>
public sealed record PlannedJob(SchematicId Schematic, int Lots, ExecutorId Room, long EstimatedTicks);

/// <summary>
/// One thing an order takes (tasks book their material spec, Decision 8): how much, how much of that a new order at the
/// bottom of the ranking would be handed, and whether anybody makes the rest.
/// <para>
/// It is an input of the order's job, or the goal itself for the part storage already has or that nothing makes to order.
/// Stock booked by the orders above is not in <paramref name="InStorage"/>: counted, two orders would each read that the
/// same Components are there, and one would wait for them with no word before it was placed.
/// </para>
/// </summary>
public sealed record Ingredient(ItemId Item, long Asked, long InStorage, bool BeingMade)
{
    /// <summary>What the order would wait for.</summary>
    public long Lacked => Asked - InStorage;

    /// <summary>What the reactors that would make the rest have nothing of, any one of which would do; see <see cref="Supply"/>.</summary>
    public IReadOnlyList<ItemId> ReactorsNeed { get; init; } = Array.Empty<ItemId>();

    /// <summary>
    /// By what it holds, the list included: MAKE HERE places a plan only when planning again gives an equal one, and two
    /// equal lists that are not one list would refuse every press.
    /// </summary>
    public bool Equals(Ingredient? other) =>
        other is not null && (Item, Asked, InStorage, BeingMade) == (other.Item, other.Asked, other.InStorage, other.BeingMade)
        && ReactorsNeed.SequenceEqual(other.ReactorsNeed);

    /// <inheritdoc />
    public override int GetHashCode() => HashCode.Combine(Item, Asked, InStorage, BeingMade, ReactorsNeed.Count);
}

/// <summary>
/// Whether more of an item will come once an order lacks it. <paramref name="ReactorsNeed"/> is for one nobody can start
/// on yet, though reactors would: what they have nothing of. Said as being made, metal nothing aboard can yield had the
/// unbuilt card read READY TO BUILD over a slot that waits for a mining trip.
/// </summary>
public sealed record Supply(bool BeingMade, IReadOnlyList<ItemId> ReactorsNeed)
{
    public static readonly Supply Made = new(true, Array.Empty<ItemId>());

    public static readonly Supply Nobody = new(false, Array.Empty<ItemId>());
}

/// <summary>
/// A request planned against storage as it stands: the one job that makes it, what it takes, whether it would overfill
/// storage, and when it is expected done (tasks book their material spec, Decisions 1 and 8).
/// <para>
/// <paramref name="Job"/> is null when storage already covers the goal, when nothing makes it to order (Matter Mix, void
/// dust), and when no room can run it, which <paramref name="Refusal"/> then says. A plan with a refusal cannot be placed.
/// An ingredient lacked and an overfill are never refusals: the player may know a trip is on its way, mean to queue the
/// part next, or mean to eject.
/// </para>
/// </summary>
public sealed record OrderPlan(
    OrderRequest Request,
    PlannedJob? Job,
    IReadOnlyList<Ingredient> Takes,
    bool WillOverfillStorage,
    long EstimatedTicks,
    string? Refusal)
{
    /// <summary>
    /// What the bot of a refit was fitted with as this was planned, or null for any other plan. What goes in and what comes out
    /// were counted from it, so placing refuses a plan whose bot has been refitted since.
    /// </summary>
    public BotBuild? From { get; init; }

    /// <summary>
    /// The job as the kernel holds it, or null with none. One reading for placing the plan and for a screen that shows what it
    /// takes: <see cref="PlannedJob.Schematic"/> alone would have a bot's looked up among the recipes, which hold none.
    /// </summary>
    public TaskAction? Work =>
        Job is not { } job ? null
        : Request.Refit is { } refit ? From is { } from ? new Refit(refit.Bot, from, refit.To) : null
        : Request.Design is { } design ? new Assemble(design)
        : new Produce(job.Schematic, job.Lots);
}
