using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The vessel's bots as individuals (bots are individuals spec, Decision 1): naming the ones that arrive, and moving them
/// between the hangar and a trip together with their stock. Storage holds the bots as a quantity and the roster holds who
/// they are, so <b>every write to a hangar's stock goes with its write here</b>: a landing that moved the stock alone would
/// leave whole bots nobody is named for, and the next tick would enrol them again under new names. A bot sent to its refit
/// leaves by the call that sets its unit aside (<see cref="Send(Refit, FacilityInstance, TaskId, OrderId?)"/>).
/// </summary>
public sealed partial class SimulationEngine
{
    /// <summary>Meets the bots that have landed whole. Only a new one is news: one home from its refit was on the roster all along.</summary>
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

        // The trip keeps the name too, for when the bot is not there to say it, and must keep the one it is lost under.
        if (State.Missions.Missions.Find(m => m.Id == bot.Mission) is { } trip)
        {
            trip.Names[trip.Bots.IndexOf(id)] = bot.Name;
        }

        Snapshot = AfterCommand();
    }

    /// <summary><c>HM-K8 is not in the hangar.</c></summary>
    private static string NotHome(Bot bot) => $"{bot.Name} is not in the hangar.";

    /// <summary><c>H-K8 has no tool.</c></summary>
    private static string NoTool(Bot bot) => $"{bot.Name} has no tool.";

    /// <summary>
    /// <c>SE-K8 is short of power.</c> Why a site turned a bot of the right tool away, by what it lacks and not by what a timed
    /// site can lack today, so a site that asks for more does not refuse a bot with the wrong reason.
    /// </summary>
    private static string CannotWork(Bot bot, BotReading can, BotLack lack) => lack switch
    {
        BotLack.NoTool => NoTool(bot),
        BotLack.ShortOfPower => $"{bot.Name} is short of power.",
        BotLack.CannotFly => can.HasThruster ? $"{bot.Name} is too heavy for its thruster." : $"{bot.Name} has no thruster.",
        BotLack.NoHold => $"{bot.Name} has no room for cargo.",
        BotLack.BrokenTool => $"{bot.Name} has a broken {(can.Weapon is null ? "tool" : "weapon")}.",
        BotLack.BrokenPowerCore => $"{bot.Name} has a broken power core.",
        BotLack.BrokenThruster => $"{bot.Name} has a broken thruster.",
        _ => throw new InvalidOperationException($"A site refused bot {bot.Id}, which lacks nothing ({lack})."),
    };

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

            // It is still in the hangar and set aside for a factory, which will find it gone if it flies.
            if (State.RefitOf(bot) is not null)
            {
                throw new ArgumentException($"{bot.Name} is waiting for its refit.");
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

            if (!SiteWork.Takes(site, can))
            {
                throw new ArgumentException(CannotWork(bot, can, can.Lack(atField: site.Field is not null)));
            }

            bots.Add(bot);
        }

        return bots;
    }

    /// <summary>
    /// Puts bots aboard a trip, out of the hangar, in the bays' order, and writes down what each carries and is called: a build is never
    /// changed but replaced, so the mission's is the one that left whatever is fitted to the bot, or broken of it, after.
    /// </summary>
    private static void Board(Mission mission, IReadOnlyList<Bot> bots)
    {
        foreach (var bot in bots)
        {
            bot.Hangar = null;
            bot.Mission = mission.Id;
            mission.Bots.Add(bot.Id);
            mission.Builds.Add(bot.Build);
            mission.Names.Add(bot.Name);
        }
    }

    /// <summary>
    /// Brings a trip's bots home to the hangar their stock was put back in, the same bots with the names and programs they
    /// left with, and what the <paramref name="run"/> broke of each broken; null where there was none, at a timed site or for a launch
    /// called back. One that does not come home (<see cref="FieldRun.ComesHome"/>) is gone from the roster for good (drone swarm spec,
    /// Decision 6), and its unit with it, which <see cref="HomeComing"/> has left out. The mission keeps the ids, builds and names of them
    /// all, since a finished trip still says who flew it.
    /// </summary>
    private void Disembark(Mission mission, StorageId hangar, FieldRun? run)
    {
        for (var i = 0; i < mission.Bots.Count; i++)
        {
            var bot = State.Bots.Find(mission.Bots[i])
                ?? throw new InvalidOperationException($"Mission {mission.Id} carries no bot {mission.Bots[i]} of the roster's.");
            if (run is not null && !run.ComesHome(i))
            {
                State.Bots.Bots.Remove(bot);
                continue;
            }

            bot.Build = run?.Outcomes[i].Broken.Aggregate(bot.Build, (build, part) => build.WithBroken(part.Socket)) ?? bot.Build;
            bot.Mission = null;
            bot.Hangar = hangar;
        }
    }
}
