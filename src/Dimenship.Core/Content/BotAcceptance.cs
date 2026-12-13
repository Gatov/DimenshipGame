using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>
/// Which storages accept which bots (launch holoscreen spec Decision 2). A bot is accepted by a
/// hangar, a storage some facility names as its <c>Hangar</c>, and by the buffer of a facility
/// whose type has a schematic in the catalog that makes or consumes it, and nowhere else. A hangar
/// takes bots only (Question 4). Every other item is accepted wherever it was.
/// <para>
/// <b>Derived, never authored</b>, as <see cref="WorkpieceAcceptance"/> is and for its reasons: an
/// accept-list per storage would be a second record of what the schematics and the docks already
/// say, and it would drift. It reads the whole catalog rather than the unlocked schematics, so
/// acceptance never changes mid-campaign on an unlock, and a facility's <i>type</i> rather than its
/// configured schematic, so a factory set up for something else does not bounce a bot it works.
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
    private readonly HashSet<(StorageId Storage, ItemId Item)> _accepted = new();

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

        if (_bots.Count == 0)
        {
            return;
        }

        var worked = new Dictionary<FacilityType, HashSet<ItemId>>();
        foreach (var schematic in catalog.Schematics.All)
        {
            if (!worked.TryGetValue(schematic.RequiredFacilityType, out var items))
            {
                items = new HashSet<ItemId>();
                worked[schematic.RequiredFacilityType] = items;
            }

            if (_bots.Contains(schematic.Output.Item))
            {
                items.Add(schematic.Output.Item);
            }

            foreach (var input in schematic.Inputs)
            {
                if (_bots.Contains(input.Item))
                {
                    items.Add(input.Item);
                }
            }
        }

        foreach (var (buffer, type) in buffers)
        {
            if (worked.TryGetValue(type, out var items))
            {
                foreach (var item in items)
                {
                    _accepted.Add((buffer, item));
                }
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
    /// in a hangar or a buffer that works it, and anything else anywhere but a hangar.</summary>
    public bool Accepts(StorageId storage, ItemId item) =>
        _bots.Contains(item)
            ? _hangars.Contains(storage) || _accepted.Contains((storage, item))
            : !_hangars.Contains(storage);

    /// <summary>The sentence a refusal gives, for a bot out of place and for anything else put in a
    /// hangar alike, the same at <c>Enqueue</c>, in the draft and in a save's drift report.</summary>
    public static string Refusal(ItemId item, StorageId storage) =>
        $"'{storage}' does not accept '{item}': a bot goes only to a hangar or the buffer of a " +
        "facility whose type works it, and a hangar takes bots only.";
}
