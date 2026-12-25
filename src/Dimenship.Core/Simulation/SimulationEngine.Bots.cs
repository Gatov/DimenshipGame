using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The vessel's bots as individuals (bots are individuals spec, Decision 1): naming the ones that arrive, and moving them
/// between the hangar and a trip together with their stock. Storage holds the bots as a quantity and the roster holds who
/// they are, so <b>every write to a hangar's stock goes with its write here</b>: a landing that moved the stock alone would
/// leave whole bots nobody is named for, and the next tick would enrol them again under new names.
/// </summary>
public sealed partial class SimulationEngine
{
    private void EnrolBots()
    {
        foreach (var bot in State.EnrolArrivals(Catalog))
        {
            Emit(EventCategory.Logistics, EventCode.BotEnrolled, bot.Id.ToString(), SimEvent.NoData);
        }
    }

    /// <summary>Gives a bot another program (<see cref="Simulation.SetBotProgram"/>).</summary>
    internal void SetBotProgram(BotId id, ProgramId program)
    {
        var bot = State.Bots.Find(id) ?? throw new ArgumentException($"There is no bot {id}.");
        if (bot.Hangar is null)
        {
            throw new ArgumentException(NotHome(bot));
        }

        var given = RequireProgram(program);
        if (given.For != ProgramFor.OfBot(bot.Kind))
        {
            throw new ArgumentException(NotFor(given, Catalog.Item(bot.Kind)!));
        }

        bot.Program = program;
        Snapshot = AfterCommand();
    }

    /// <summary><c>M4-B3 is not in the hangar.</c></summary>
    private string NotHome(Bot bot) => $"{WorldState.NameOf(Catalog, bot)} is not in the hangar.";

    /// <summary>
    /// The bots a launch names, in its order, each one the pad can send to <paramref name="site"/> from
    /// <paramref name="hangar"/> (bots are individuals spec, Decision 4). Changes nothing, so it can run before the launch's
    /// first write, and a refusal names the bot, since the player chose that very one.
    /// </summary>
    private IReadOnlyList<Bot> RequireBots(IReadOnlyList<BotId> named, StorageId hangar, StratumDefinition site)
    {
        var bots = new List<Bot>(named.Count);
        foreach (var id in named)
        {
            var bot = State.Bots.Find(id) ?? throw new ArgumentException($"There is no bot {id}.");
            if (bots.Contains(bot))
            {
                throw new ArgumentException($"{WorldState.NameOf(Catalog, bot)} is named twice.");
            }

            if (bot.Hangar != hangar)
            {
                throw new ArgumentException(NotHome(bot));
            }

            if (site.Requires.All(r => r.Item != bot.Kind))
            {
                throw new ArgumentException($"{WorldState.NameOf(Catalog, bot)} is not what {site.Label} takes.");
            }

            bots.Add(bot);
        }

        return bots;
    }

    /// <summary>Puts bots aboard a trip, out of the hangar, in the bays' order.</summary>
    private static void Board(Mission mission, IReadOnlyList<Bot> bots)
    {
        foreach (var bot in bots)
        {
            bot.Hangar = null;
            bot.Mission = mission.Id;
            mission.Bots.Add(bot.Id);
        }
    }

    /// <summary>
    /// Brings a trip's bots home to the hangar their stock was put back in, the same bots with the names and programs they
    /// left with. The mission keeps their ids, since a finished trip still says who flew it.
    /// </summary>
    private void Disembark(Mission mission, StorageId hangar)
    {
        foreach (var id in mission.Bots)
        {
            var bot = State.Bots.Find(id) ?? throw new InvalidOperationException($"Mission {mission.Id} carries no bot {id} of the roster's.");
            bot.Mission = null;
            bot.Hangar = hangar;
        }
    }
}
