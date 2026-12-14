using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>
/// Where an item may be put down, every tier at once: <see cref="WorkpieceAcceptance"/> and
/// <see cref="BotAcceptance"/>, both of which must accept. It exists so the engine, the save's
/// drift check, the content loader's scenario check and the planner ask one question and cannot
/// forget a tier. Each once held a <see cref="WorkpieceAcceptance"/> of its own, and a bot rule
/// added beside it would have had four places to be left out of, the one that forgot it letting a
/// bot into the hold that the other three refuse.
/// <para>
/// Derived and never saved, as both of its parts are.
/// </para>
/// </summary>
public sealed class ItemAcceptance(WorkpieceAcceptance workpieces, BotAcceptance bots)
{
    /// <summary>Builds both tiers from the catalog and the vessel's facilities.</summary>
    /// <param name="facilities">Each facility's local storage, its type, and the hangar it names
    /// (null for any facility that is not a mission dock).</param>
    public static ItemAcceptance For(
        ContentCatalog catalog, IEnumerable<(StorageId Buffer, FacilityType Type, StorageId? Hangar)> facilities)
    {
        var list = facilities.ToList();
        var buffers = list.Select(f => (f.Buffer, f.Type)).ToList();
        var hangars = list.Where(f => f.Hangar is not null).Select(f => f.Hangar!.Value);
        return new ItemAcceptance(
            new WorkpieceAcceptance(catalog, buffers), new BotAcceptance(catalog, buffers, hangars));
    }

    /// <summary>
    /// Whether <paramref name="item"/> may be put down in <paramref name="storage"/>: only if
    /// every tier agrees. A conjunction and not a lookup by the item's tier, because the hangar's
    /// rule is about the storage: ore is an ordinary item and is still refused there.
    /// </summary>
    public bool Accepts(StorageId storage, ItemId item) =>
        workpieces.Accepts(storage, item) && bots.Accepts(storage, item);

    /// <summary>Whether the catalog flags the item a workpiece. Exposed so a caller holding the one
    /// acceptance never builds a second <see cref="WorkpieceAcceptance"/> to ask.</summary>
    public bool IsWorkpiece(ItemId item) => workpieces.IsWorkpiece(item);

    /// <summary>Whether the catalog flags the item a bot. The planner's view answers
    /// <c>IWorldView.IsBot</c> from here, so the draft and the engine read one flag.</summary>
    public bool IsBot(ItemId item) => bots.IsBot(item);

    /// <summary>Whether some facility names the storage as its hangar. It picks the refusal
    /// sentence here and the draft's issue kind, so ore sent to the hangar is told it is in a
    /// bots-only room and not that it is a misplaced workpiece.</summary>
    public bool IsHangar(StorageId storage) => bots.IsHangar(storage);

    /// <summary>
    /// The sentence for a refusal <see cref="Accepts"/> gave: the bot sentence for a bot, or for
    /// anything put in a hangar, and the workpiece sentence otherwise. Asked of the instance
    /// because which sentence is true depends on the vessel's hangars.
    /// </summary>
    public string Refusal(ItemId item, StorageId storage) =>
        bots.IsBot(item) || bots.IsHangar(storage)
            ? BotAcceptance.Refusal(item, storage)
            : WorkpieceAcceptance.Refusal(item, storage);
}
