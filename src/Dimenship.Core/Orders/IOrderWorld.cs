using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Orders;

/// <summary>
/// A room as planning sees it: a built, commandable factory or reactor, how fast it works, the work
/// already listed for it, and what it was last set up for (room programs spec, Decision 3).
/// <para>
/// <paramref name="ListedTicks"/> is the ticks of work its unfinished jobs still have. A room is
/// chosen by when it would finish, counting that work, so a free room with a slow line home can lose
/// to a busy one: counting runs alone once sent pressing to Factory Gamma, whose line home is the
/// slowest aboard. <paramref name="LastRecipe"/> is null for a room never set up, which pays no
/// changeover for its first recipe; <paramref name="SwitchOverTicks"/> is what any other change costs.
/// </para>
/// </summary>
public sealed record RoomView(
    ExecutorId Id,
    FacilityType Type,
    long WorkRatePerTick,
    long ListedTicks,
    SchematicId? LastRecipe,
    long SwitchOverTicks)
{
    /// <summary>Whether its program has a line that takes queued work (<see cref="Programs.FacilityProgram.TakesOrderedWork"/>).</summary>
    public bool TakesOrderedWork { get; init; } = true;
}

/// <summary>
/// A bot as planning a refit sees it (bot equipment spec, Decision 9): what a refusal calls it, what it is fitted with, the
/// hangar it stands in or null while it is away, and whether it is waiting there for a refit already ordered.
/// </summary>
public sealed record BotView(string Name, BotBuild Build, StorageId? Hangar, bool RefitOrdered);

/// <summary>
/// What <see cref="OrderPlanner"/> reads of the world, and nothing more: storage as it stands, the
/// rooms, the lines between them, and what the orders already placed have booked.
/// <para>
/// An interface rather than the engine, so planning is a pure function a test drives with a
/// hand-written vessel and the engine answers in one place (Task 4). Planning that read the state
/// directly would be tested only through ticks, where a number under the test can move for a reason
/// that has nothing to do with planning.
/// </para>
/// <para>
/// Every list is in declaration order and every quantity in milli-units, as everywhere in the kernel;
/// planning breaks ties by that order, so an answer in hash order would make two machines plan the
/// same request differently.
/// </para>
/// </summary>
public interface IOrderWorld
{
    /// <summary>Every recipe in the world, unlocked or not, in declaration order.</summary>
    SchematicCatalog Schematics { get; }

    /// <summary>Resource Storage: where every input is called from and every output goes home to (Decision 4).</summary>
    StorageId Storage { get; }

    /// <summary>The built, commandable rooms, in declaration order. A passive source is never one.</summary>
    IReadOnlyList<RoomView> Rooms { get; }

    /// <summary>
    /// What storage holds of an item that no call, no delivery and no task has set aside (tasks book their material spec,
    /// Decision 2): what an order placed now, at the bottom of the ranking, would be handed for its job, and what it finds
    /// of its own goal (Decision 1). It is the only stock planning reads. Told what is merely there, an order would be
    /// complete by goods a higher task is waiting to use, with nothing made.
    /// </summary>
    long Unbooked(ItemId item);

    /// <summary>
    /// Whether more of an item will come once an order in <paramref name="room"/> (null for one with no job) lacks this
    /// much of it: somebody is making it, or a program would.
    /// </summary>
    Supply SupplyOf(ItemId item, long lacked, ExecutorId? room);

    bool IsUnlocked(SchematicId schematic);

    /// <summary>
    /// Whether a mining trip could bring more: a bot whose tool does the work of some site with a yield is aboard, away,
    /// or being made. A stock order for metal on a vessel that cannot mine plans on void dust (kilogram economy,
    /// Decision 5); metal an order needs is no plan's to choose a source for (reactor program spec, Decision 1).
    /// </summary>
    bool CanMine { get; }

    /// <summary>
    /// Whether a passive source is set up to make <paramref name="item"/>, so it arrives in storage by
    /// itself. Such an item is never a job, and never a shortage either: it comes without the player
    /// doing anything.
    /// </summary>
    bool IsMadePassively(ItemId item);

    /// <summary>The fastest built line from one storage to another, in milli-units a tick; null when no built line joins them.</summary>
    long? FastestLine(StorageId from, StorageId to);

    /// <summary>The storage a room works out of.</summary>
    StorageId BufferOf(ExecutorId room);

    /// <summary>
    /// Where a bot goes once made, which storage never holds (Decision 7): non-null for a bot, null
    /// for everything else, whose way home is the line to <see cref="Storage"/>.
    /// </summary>
    StorageId? HangarFor(ItemId item);

    /// <summary>Whether an item is a bot's frame, which no recipe makes and no order asks for but by a design.</summary>
    bool IsBot(ItemId item);

    /// <summary>Why a bot may not be built so, in the player's words, or null when it may (<see cref="BotBuilds.Fault(ContentCatalog, BotBuild)"/>).</summary>
    string? FaultOf(BotBuild build);

    /// <summary>What building or refitting a bot takes and costs (<see cref="JobRecipe.Of"/>). Only for builds with no fault.</summary>
    SchematicDefinition RecipeOf(TaskAction job);

    /// <summary>A bot of the roster as an order for its refit meets it, or null when there is none of that id.</summary>
    BotView? BotOf(BotId bot);

    /// <summary>
    /// How many more bots the hangar has a place for: what it holds, less every bot whose home it is, less those made and on
    /// their way, less those ordered and not made (Decision 7). One away on a trip or at a factory for its refit keeps its
    /// place, since it comes back to it. A bot that found no
    /// place would sit in its factory for good, so an order for one is refused instead.
    /// </summary>
    long HangarPlacesLeft { get; }

    /// <summary>
    /// How full storage would be, in permille of full, with <paramref name="takenOut"/> gone and
    /// <paramref name="putIn"/> added. Above 1,000 is <c>WILL OVERFILL STORAGE</c> (Decision 5).
    /// <para>
    /// <paramref name="takenOut"/> may be more than storage holds: an order planned on a shortage, or
    /// on void dust the extractor has still to make, takes out what is not there yet. An item never goes
    /// below nothing, so a shortage of one item never makes room for another.
    /// </para>
    /// </summary>
    long StorageVolumeAfter(IReadOnlyList<ItemAmount> takenOut, IReadOnlyList<ItemAmount> putIn);

    /// <summary>
    /// An item's label, for a refusal the shell shows as it is: a player reads Basic Metals, not
    /// <c>basic_metals</c>. The id when the catalog has no such item.
    /// </summary>
    string LabelOf(ItemId item);

    /// <summary>A room's name as the player reads it (<c>WorldState.NameOf</c>); the id for a room the vessel lacks.</summary>
    string NameOf(ExecutorId room);
}
