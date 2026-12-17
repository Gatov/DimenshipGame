using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>
/// Where an item may be put down. It exists so the engine, the save's drift check, the content
/// loader's scenario check and the planner ask one question and cannot each phrase it their own way:
/// when there were two tiers, a bot rule added beside the workpiece rule had four places to be left
/// out of, and the one that forgot it would have let a bot into the hold the other three refuse.
/// <para>
/// One tier is left, the bots (<see cref="BotAcceptance"/>): the workpiece tier went with the
/// hardening of blanks (room programs spec, Decision 8), so everything that is not a bot is stored
/// anywhere but a hangar. The one question stays, because a tier added later meets the same four
/// callers.
/// </para>
/// <para>
/// Derived and never saved, as its part is.
/// </para>
/// </summary>
public sealed class ItemAcceptance(BotAcceptance bots)
{
    /// <summary>Builds the acceptance from the catalog and the vessel's facilities.</summary>
    /// <param name="facilities">Each facility's local storage, its type, and the hangar it names
    /// (null for any facility that is not a mission dock).</param>
    public static ItemAcceptance For(
        ContentCatalog catalog, IEnumerable<(StorageId Buffer, FacilityType Type, StorageId? Hangar)> facilities)
    {
        var list = facilities.ToList();
        var buffers = list.Select(f => (f.Buffer, f.Type)).ToList();
        var hangars = list.Where(f => f.Hangar is not null).Select(f => f.Hangar!.Value);
        return new ItemAcceptance(new BotAcceptance(catalog, buffers, hangars));
    }

    /// <summary>
    /// Whether <paramref name="item"/> may be put down in <paramref name="storage"/>. The hangar's
    /// rule is about the storage as well as the item: ore is an ordinary item and is still refused there.
    /// </summary>
    public bool Accepts(StorageId storage, ItemId item) => bots.Accepts(storage, item);

    /// <summary>Whether the catalog flags the item a bot. The planner's view answers
    /// <c>IWorldView.IsBot</c> from here, so the draft and the engine read one flag.</summary>
    public bool IsBot(ItemId item) => bots.IsBot(item);

    /// <summary>Whether some facility names the storage as its hangar. The draft's issue kind reads
    /// it, so ore sent to the hangar is told it is in a bots-only room.</summary>
    public bool IsHangar(StorageId storage) => bots.IsHangar(storage);

    /// <summary>The sentence for a refusal <see cref="Accepts"/> gave, the same at <c>Enqueue</c>, in
    /// the draft and in a save's drift report.</summary>
    public string Refusal(ItemId item, StorageId storage) => BotAcceptance.Refusal(item, storage);
}
