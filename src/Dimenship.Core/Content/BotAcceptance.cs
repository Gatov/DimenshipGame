using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>
/// Which storages accept which bots (launch holoscreen spec Decision 2). A bot is accepted by a
/// hangar, a storage some facility names as its <c>Hangar</c>, and by the buffer of a facility
/// whose type builds bots (<see cref="JobRecipe.MadeIn"/>), and nowhere else. A hangar
/// takes bots only (Question 4). Every other item is accepted wherever it was.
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
public sealed class BotAcceptance
{
    private readonly HashSet<ItemId> _bots = new();
    private readonly HashSet<StorageId> _hangars = new();
    private readonly HashSet<StorageId> _works = new();

    /// <param name="buffers">Each facility's local storage and the facility's type.</param>
    /// <param name="hangars">Every storage a facility names as its hangar; repeats are fine, since
    /// both pads name the one hangar.</param>
    public BotAcceptance(
        ContentCatalog catalog,
        IEnumerable<(StorageId Buffer, FacilityType Type)> buffers,
        IEnumerable<StorageId> hangars)
    {
        foreach (var hangar in hangars)
        {
            _hangars.Add(hangar);
        }

        foreach (var item in catalog.Items)
        {
            if (item.Bot)
            {
                _bots.Add(item.Id);
            }
        }

        foreach (var (buffer, type) in buffers)
        {
            if (type == JobRecipe.MadeIn)
            {
                _works.Add(buffer);
            }
        }
    }

    /// <summary>Whether the catalog flags the item a bot. Read from the item's own flag, which the
    /// loader requires, so nothing infers a bot from where it happens to be made or stored.</summary>
    public bool IsBot(ItemId item) => _bots.Contains(item);

    /// <summary>Whether some facility names the storage as its hangar. Derived from the docks and
    /// never from a storage archetype, so a hangar no dock names is an ordinary storage and does
    /// not quietly refuse everything.</summary>
    public bool IsHangar(StorageId storage) => _hangars.Contains(storage);

    /// <summary>Whether <paramref name="item"/> may be put down in <paramref name="storage"/>: a bot
    /// in a hangar or the buffer of a facility that builds bots, and anything else anywhere but a hangar.</summary>
    public bool Accepts(StorageId storage, ItemId item) =>
        _bots.Contains(item)
            ? _hangars.Contains(storage) || _works.Contains(storage)
            : !_hangars.Contains(storage);

    /// <summary>The sentence a refusal gives, for a bot out of place and for anything else put in a
    /// hangar alike, the same when an order is placed and in a save's drift report.</summary>
    public static string Refusal(ItemId item, StorageId storage) =>
        $"'{storage}' does not accept '{item}': a bot goes only to a hangar or the buffer of a " +
        "facility whose type builds bots, and a hangar takes bots only.";
}
