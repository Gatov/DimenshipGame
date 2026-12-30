using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>What a storage holds, changed by hand, for a test that needs goods there and not how they came. Test support.</summary>
internal static class Stocks
{
    /// <summary>
    /// Adds to a storage's stock of an item. Nothing asks whether it fits, and a bot added here is on no roster:
    /// <see cref="Roster.Put(WorldState, Content.ContentCatalog, StorageId, Content.BotBuild)"/> is for those.
    /// </summary>
    public static void Add(WorldState state, StorageId storage, ItemId item, long amount)
    {
        var stock = state.Vessel.Storages.Single(s => s.Id == storage).Stock;
        var at = stock.FindIndex(s => s.Item == item);
        if (at < 0)
        {
            stock.Add(new StoredItem(item, amount));
        }
        else
        {
            stock[at] = stock[at] with { Amount = stock[at].Amount + amount };
        }
    }
}
