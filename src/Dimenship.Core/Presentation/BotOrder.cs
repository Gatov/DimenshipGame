using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// The order for a new bot, and how the ones under way stand (bot equipment spec, Decision 8). As
/// <see cref="ConstructionOrder"/> serves BUILD, so the cost a button shows and the order it places are one object. The
/// order names a design and no recipe, and two designs on one frame are two different things to wait for.
/// </summary>
public static class BotOrder
{
    /// <summary>
    /// The order for one bot of <paramref name="design"/>, delivered to the hangar of the vessel's first pad in declaration
    /// order. A pad not yet built still names its hangar, so a bot ordered before any pad stands has a place to go. On a
    /// vessel with no hangar at all there is no destination, and planning refuses it for having no place.
    /// </summary>
    public static OrderRequest New(WorldSnapshot snapshot, BotDesign design) =>
        new(new ItemAmount(design.Build.Frame, Units.MilliPerUnit), Hangar(snapshot), Design: design);

    /// <summary>
    /// The order to fit <paramref name="bot"/> as <paramref name="to"/> (Decision 9), sent home to the hangar a new bot goes
    /// to. Whether the bot may be refitted at all, and what it is taken from, is for planning to say.
    /// </summary>
    public static OrderRequest Refit(WorldSnapshot snapshot, BotId bot, BotBuild to) =>
        new(new ItemAmount(to.Frame, Units.MilliPerUnit), Hangar(snapshot), Refit: new BotRefit(bot, to));

    /// <summary>
    /// The program a bot of <paramref name="design"/> would start on were it made now, by the rule it is enrolled by
    /// (<see cref="WorldState.Enrol"/>), or null for one that keeps none. The design's own may be gone, or for another tool.
    /// </summary>
    public static ProgramId? StartsOn(WorldSnapshot snapshot, ContentCatalog catalog, BotDesign design)
    {
        var purpose = BotReading.PurposeOf(catalog, design.Build);
        return WorldState.ProgramToKeep(
            purpose,
            design.Program is { } wanted ? snapshot.Program(wanted) : null,
            purpose is { } work && snapshot.NewBotPrograms.TryGetValue(work, out var usual) ? usual : null);
    }

    /// <summary>
    /// The bot an order refits, finished or not, or null for any other order and one the book has let go of. An order's goal is
    /// a unit of the frame for a new bot and for a refit alike, so whoever words one by its goal says a bot was made that was not. By its
    /// id, because a trip may have lost the bot since: <see cref="BotNames"/> still has its name.
    /// </summary>
    public static BotId? Refitted(WorldSnapshot snapshot, OrderId id) =>
        snapshot.Order(id)?.Jobs.Select(job => job.Work).OfType<Refit>().FirstOrDefault()?.Bot;

    /// <summary>What a refit is called where an order's goods would be named, on its card and on its job's line.</summary>
    public const string RefitWord = "REFIT";

    /// <summary><c>HM-K8 · REFIT</c>, the name of a refit's order, or null for one that is named by its goal (<see cref="Refitted"/>).</summary>
    public static string? RefitTitle(WorldSnapshot snapshot, OrderId id) =>
        Refitted(snapshot, id) is { } bot && BotNames.Of(snapshot, bot) is { } name ? $"{name} · {RefitWord}" : null;

    /// <summary>The hangar every new and refitted bot is sent to, or null on a vessel with none.</summary>
    internal static StorageId? Hangar(WorldSnapshot snapshot) =>
        snapshot.Executors.FirstOrDefault(e => e.Type == FacilityType.MissionDock)?.Hangar;

    /// <summary>
    /// Whether a new bot whose first tool is for <paramref name="purpose"/> is ordered and not finished. Asked by purpose and
    /// not by frame, since either frame may be built for either work. It is what keeps the replay's policies and the demo's
    /// playthrough from ordering a second miner on every tick the first is being made.
    /// </summary>
    public static bool UnderWay(WorldSnapshot snapshot, ContentCatalog catalog, PurposeId purpose) =>
        UnderWay(snapshot, build => BotReading.PurposeOf(catalog, build) == purpose);

    /// <summary>The same of a new bot whose build is as <paramref name="wanted"/> asks, for a caller that needs more of it than its tool.</summary>
    public static bool UnderWay(WorldSnapshot snapshot, Func<BotBuild, bool> wanted) =>
        snapshot.Orders.Any(order => order.State == OrderState.Active
            && order.Jobs.Any(job => job.Work is Assemble { Design.Build: var build } && wanted(build)));

    /// <summary>
    /// How one bot's order stands: <c>ASSEMBLING</c> once its factory has made it or has called for all it takes, which it
    /// keeps while the bot is on its way to the hangar, and <c>ORDERED · WAITING</c> until then. Null once it is finished, and
    /// for an order that is not for a new bot. It is no time left, because a changeover or a shortage ahead of the run
    /// would make any estimate wrong.
    /// </summary>
    public static string? Progress(WorldSnapshot snapshot, OrderId id) =>
        snapshot.Order(id) is { State: OrderState.Active } order && order.Jobs.FirstOrDefault(job => job.Work is Assemble) is { } job
            ? HasBegun(snapshot, job) ? "ASSEMBLING" : "ORDERED · WAITING"
            : null;

    private static bool HasBegun(WorldSnapshot snapshot, JobState job) =>
        job.Made > 0
        || (snapshot.Executor(job.Room)?.Room is { Wait: not RoomWait.MissingMaterial, Lots: > 0 } room && room.Job == job.Id);
}
