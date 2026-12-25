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
        if (PurposeOf(bot) is not { } purpose)
        {
            throw new ArgumentException(NoTool(bot));
        }

        if (given.For != ProgramFor.OfPurpose(purpose))
        {
            throw new ArgumentException(NotFor(given, purpose));
        }

        bot.Program = program;
        Snapshot = AfterCommand();
    }

    /// <summary>Gives a bot the player's name for it (<see cref="Simulation.RenameBot"/>).</summary>
    internal void RenameBot(BotId id, string name)
    {
        var bot = State.Bots.Find(id) ?? throw new ArgumentException($"There is no bot {id}.");
        switch (BotDesignation.Check(name))
        {
            case NameProblem.Empty:
                throw new ArgumentException("A bot's name cannot be empty.");
            case NameProblem.TooLong:
                throw new ArgumentException($"A bot's name is {BotDesignation.MaxLength} characters at most.");
            case NameProblem.BadCharacter:
                throw new ArgumentException("A bot's name takes letters, digits, spaces and hyphens.");
        }

        if (State.Bots.Named(name, except: id) is { } other)
        {
            throw new ArgumentException($"'{other.Name}' is another bot's name.");
        }

        bot.Name = BotDesignation.Tidy(name);
        Snapshot = AfterCommand();
    }

    /// <summary><c>HM-K8 is not in the hangar.</c></summary>
    private static string NotHome(Bot bot) => $"{bot.Name} is not in the hangar.";

    /// <summary><c>H-K8 has no tool.</c></summary>
    private static string NoTool(Bot bot) => $"{bot.Name} has no tool.";

    /// <summary>What a bot is for: its tool's purpose, or null with none in it. Its frame says nothing of it.</summary>
    private PurposeId? PurposeOf(Bot bot) => BotReading.Of(Catalog, bot.Build).Purpose;

    /// <summary>
    /// The bots a launch names, in its order, each one the pad can send to <paramref name="site"/> from
    /// <paramref name="hangar"/> (bots are individuals spec, Decision 4; <see cref="SiteWork.Takes"/>). Changes nothing, so it can run before the launch's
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
                throw new ArgumentException($"{bot.Name} is named twice.");
            }

            if (bot.Hangar != hangar)
            {
                throw new ArgumentException(NotHome(bot));
            }

            // A site that takes no bot turns away every one alike, so it is not the missing tool that is told there.
            var can = BotReading.Of(Catalog, bot.Build);
            if (can.Purpose is null && site.Purpose is not null)
            {
                throw new ArgumentException(NoTool(bot));
            }

            if (site.Purpose is null || can.Purpose != site.Purpose)
            {
                throw new ArgumentException($"{bot.Name} is not what {site.Label} takes.");
            }

            // With a tool for the work, power is all a bot can be short of where there is nowhere to fly and nothing to carry.
            if (!SiteWork.Takes(site, can))
            {
                throw new ArgumentException($"{bot.Name} is short of power.");
            }

            bots.Add(bot);
        }

        return bots;
    }

    /// <summary>
    /// Puts bots aboard a trip, out of the hangar, in the bays' order, and writes down what each carries: a build is never
    /// changed but replaced, so the mission's is the one that left whatever is fitted to the bot after.
    /// </summary>
    private static void Board(Mission mission, IReadOnlyList<Bot> bots)
    {
        foreach (var bot in bots)
        {
            bot.Hangar = null;
            bot.Mission = mission.Id;
            mission.Bots.Add(bot.Id);
            mission.Builds.Add(bot.Build);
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
