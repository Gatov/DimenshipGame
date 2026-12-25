using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// Who could fly from a hangar now. A launch names its bots, so whoever forms one needs this list: the launch screen, which
/// offers it, and the replay tool, which takes the first of it. Written once, because the two would otherwise disagree over
/// who is free and the replay would launch a crew the screen could not.
/// </summary>
public static class HangarBots
{
    /// <summary>
    /// The bots of <paramref name="kind"/> in <paramref name="hangar"/> a launch would take, in roster order. No more than
    /// the hangar's free stock, for a launch takes no other: a bot set aside for a delivery is still in the hangar by name,
    /// and stock does not say which one it is, so the last ones are left out.
    /// </summary>
    public static IReadOnlyList<BotState> Free(WorldSnapshot snapshot, StorageId hangar, ItemId kind)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var stock = snapshot.Storage(hangar)?.Items.FirstOrDefault(i => i.Id == kind);
        var free = stock is null ? 0 : (int)((stock.Amount - stock.Held) / Units.MilliPerUnit);
        return snapshot.Bots.Where(b => b.Hangar == hangar && b.Kind == kind).Take(free).ToList();
    }
}
