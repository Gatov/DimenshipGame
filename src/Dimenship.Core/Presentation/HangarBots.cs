using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;

namespace Dimenship.Core.Presentation;

/// <summary>
/// Who could fly from a hangar now. A launch names its bots, so whoever forms one needs this list: the launch screen, which
/// offers it, and the replay tool, which takes the first of it. Written once, because the two would otherwise disagree over
/// who is free and the replay would launch a crew the screen could not.
/// </summary>
public static class HangarBots
{
    /// <summary>
    /// Every bot in <paramref name="storage"/>, of any kind, in roster order, or null for a storage that is no hangar. A
    /// hangar is the storage a Launch Pad names, read off the pads and not off the storage's archetype, so a renamed
    /// archetype changes nothing here.
    /// </summary>
    public static IReadOnlyList<BotState>? In(WorldSnapshot snapshot, StorageId storage)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Executors.Any(e => e.Hangar == storage) ? snapshot.Bots.Where(b => b.Hangar == storage).ToList() : null;
    }

    /// <summary>
    /// Every bot that keeps a place in <paramref name="storage"/>, in roster order, or null for a storage that is no hangar: the
    /// ones in it, the ones away on a trip from a pad of it, and the ones at a factory. A card that listed only who is in
    /// (<see cref="In"/>) closed up as a crew left, and nothing on it said who was out. One whose <see cref="BotState.Hangar"/>
    /// is the storage is home. A bot at a factory is counted for the hangar new bots go to, as <see cref="Count"/> counts it.
    /// </summary>
    public static IReadOnlyList<BotState>? Kept(WorldSnapshot snapshot, StorageId storage)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (!snapshot.Executors.Any(e => e.Hangar == storage))
        {
            return null;
        }

        var refits = BotOrder.Hangar(snapshot) == storage;
        return snapshot.Bots.Where(bot => KeepsAPlace(snapshot, bot, storage, refits)).ToList();
    }

    /// <summary>Whether <paramref name="bot"/> keeps a place in <paramref name="hangar"/>; <paramref name="refits"/> when a bot at a factory comes back to it.</summary>
    private static bool KeepsAPlace(WorldSnapshot snapshot, BotState bot, StorageId hangar, bool refits) =>
        bot.Hangar == hangar || (refits && bot.Factory is not null)
        || (bot.Mission is { } trip && snapshot.Mission(trip) is { } mission
            && snapshot.Executor(mission.Dock)?.Hangar == hangar);

    /// <summary>
    /// How many of the vessel's bots keep a place in the hangar new ones go to, and how many places it has. One away or at a
    /// factory keeps its own, as the kernel counts when it refuses a bot for want of one. A bot still being made is not
    /// counted, though the kernel holds a place for it: it is nobody yet, and only an order's plan says that the hangar is full.
    /// </summary>
    public static (int Bots, long Places) Count(WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        if (BotOrder.Hangar(snapshot) is not { } hangar || catalog.Items.FirstOrDefault(i => i.Bot) is not { } frame)
        {
            return (0, 0);
        }

        var room = snapshot.Storage(hangar)?.Items.FirstOrDefault(i => i.Id == frame.Id)?.Capacity ?? 0;
        return (snapshot.Bots.Count(bot => KeepsAPlace(snapshot, bot, hangar, refits: true)), room / Units.MilliPerUnit);
    }

    /// <summary>
    /// The bots in <paramref name="hangar"/> whose tool is for <paramref name="purpose"/> and that are free to go, of every
    /// frame, in roster order. No more of a frame than the hangar's free stock of it, for a launch takes no other: a bot set
    /// aside for a delivery is still in the hangar by name, and stock does not say which one it is, so the last ones of its
    /// frame are left out, whatever they are fitted with. A bot that cannot do its work is listed, because a field takes it;
    /// a timed site does not (<see cref="SiteWork.Takes"/>), and whoever crews a trip there asks that too. A bot waiting for
    /// its refit is not: it still has its unit of the stock, and a launch refuses it.
    /// </summary>
    public static IReadOnlyList<BotState> Free(WorldSnapshot snapshot, StorageId hangar, PurposeId purpose)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var stock = snapshot.Storage(hangar)?.Items;
        var left = new Dictionary<ItemId, long>();
        var free = new List<BotState>();
        foreach (var bot in snapshot.Bots.Where(b => b.Hangar == hangar))
        {
            if (!left.TryGetValue(bot.Kind, out var units))
            {
                units = (stock?.FirstOrDefault(i => i.Id == bot.Kind)?.Free ?? 0) / Units.MilliPerUnit;
            }

            left[bot.Kind] = units - 1;
            if (units > 0 && bot.Purpose == purpose && bot.RefitOrder is null)
            {
                free.Add(bot);
            }
        }

        return free;
    }
}
