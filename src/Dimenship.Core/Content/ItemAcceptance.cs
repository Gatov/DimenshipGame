using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>
/// Where an item may be put down (launch holoscreen spec, Decision 2). It exists so the engine, the save's drift check, the
/// content loader's scenario check and the planner ask one question and cannot each phrase it their own way: a rule with four
/// places to be left out of would one day let a bot into the hold the other three refuse.
/// <para>
/// A bot is accepted by a hangar, a storage some facility names as its <c>Hangar</c>, and by the buffer of a facility
/// whose type builds bots (<see cref="JobRecipe.MadeIn"/>), and nowhere else. A hangar
/// takes bots only (Question 4). Every other item is accepted anywhere but a hangar. Bots are the one tier with a rule of
/// its own, and one added later belongs here, where the same four callers meet it.
/// </para>
/// <para>
/// <b>Derived, never authored</b>: an
/// accept-list per storage would be a second record of what the docks and the kernel already
/// say, and it would drift. Every frame is taken wherever one is, since any may be built or refitted there, and it is read
/// from a facility's <i>type</i> rather than what it is set up for, so a factory set up for something else does not bounce a
/// bot it works.
/// </para>
/// <para>
/// Why the main hold refuses a bot: the hangar is the one place a pad crews from, and a bot left in
/// the hold is a bot no launch can find. Why the hangar refuses everything else: it is a crew room
/// and not overflow storage, and ore delivered there would sit where no line takes it home.
/// </para>
/// <para>
/// With no bot in the catalog and no hangar aboard it accepts everything everywhere, which keeps
/// such a vessel byte-identical to one from before bots existed. Never saved: the engine rebuilds
/// it from state, like every other index.
/// </para>
/// </summary>
public sealed class ItemAcceptance
{
    private readonly HashSet<ItemId> _bots;
    private readonly HashSet<StorageId> _hangars = new();
    private readonly HashSet<StorageId> _works = new();

    private ItemAcceptance(ContentCatalog catalog, IEnumerable<(StorageId Buffer, FacilityType Type, StorageId? Hangar)> facilities)
    {
        _bots = catalog.Items.Where(i => i.Bot).Select(i => i.Id).ToHashSet();
        foreach (var (buffer, type, hangar) in facilities)
        {
            if (type == JobRecipe.MadeIn)
            {
                _works.Add(buffer);
            }

            if (hangar is { } named)
            {
                _hangars.Add(named);
            }
        }
    }

    /// <summary>Builds the acceptance from the catalog and the vessel's facilities.</summary>
    /// <param name="facilities">Each facility's local storage, its type, and the hangar it names
    /// (null for any facility that is not a mission dock).</param>
    public static ItemAcceptance For(
        ContentCatalog catalog, IEnumerable<(StorageId Buffer, FacilityType Type, StorageId? Hangar)> facilities) => new(catalog, facilities);

    /// <summary>The same of a scenario's facilities, for a check made before there is a vessel. The catalog has all their archetypes.</summary>
    public static ItemAcceptance For(ContentCatalog catalog, IEnumerable<ScenarioFacility> facilities) =>
        new(catalog, facilities.Select(f => (f.LocalStorage, catalog.Facility(f.Archetype)!.Type, f.Hangar)));

    /// <summary>
    /// Whether <paramref name="item"/> may be put down in <paramref name="storage"/>. The hangar's
    /// rule is about the storage as well as the item: ore is an ordinary item and is still refused there.
    /// </summary>
    public bool Accepts(StorageId storage, ItemId item) =>
        _bots.Contains(item)
            ? _hangars.Contains(storage) || _works.Contains(storage)
            : !_hangars.Contains(storage);

    /// <summary>Whether the catalog flags the item a bot. Read from the item's own flag, which the
    /// loader requires, so nothing infers a bot from where it happens to be made or stored.</summary>
    public bool IsBot(ItemId item) => _bots.Contains(item);

    /// <summary>Whether some facility names the storage as its hangar. Derived from the docks and
    /// never from a storage archetype, so a hangar no dock names is an ordinary storage and does
    /// not quietly refuse everything.</summary>
    public bool IsHangar(StorageId storage) => _hangars.Contains(storage);

    /// <summary>The sentence for a refusal <see cref="Accepts"/> gave, for a bot out of place and for anything else put in a
    /// hangar alike, the same when an order is placed and in a save's drift report.</summary>
    public string Refusal(ItemId item, StorageId storage) =>
        $"'{storage}' does not accept '{item}': a bot goes only to a hangar or the buffer of a " +
        "facility whose type builds bots, and a hangar takes bots only.";
}
