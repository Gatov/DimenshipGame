using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// What a bot is called, whether or not the vessel still has it (drone swarm spec, Decision 18). A trip can lose a bot for good, and the
/// trips it flew, the orders that refitted it and the journal go on naming it: a view that looked for it on the roster would throw, or call it by
/// nothing.
/// </summary>
public static class BotNames
{
    /// <summary>
    /// The name the roster has for it now, or, once it is gone, the one the last trip it flew kept, which is the one it was lost
    /// under. So a bot has one name in every view, whichever of its trips is shown. Null for an id no bot of this vessel ever had.
    /// </summary>
    public static string? Of(WorldSnapshot snapshot, BotId bot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.Bots.FirstOrDefault(b => b.Id == bot) is { } aboard)
        {
            return aboard.Name;
        }

        var last = snapshot.Missions.LastOrDefault(m => m.Bots.Contains(bot));
        return last?.Names[last.Bots.Select((id, i) => (id, i)).First(b => b.id == bot).i];
    }
}
