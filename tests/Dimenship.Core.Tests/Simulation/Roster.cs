using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// Test support for the roster of bots: a way to put bots into a hangar without assembling them, and the roster's rule
/// worked out apart from the kernel, for tests that play and look after every tick.
/// </summary>
internal static class Roster
{
    /// <summary>
    /// Puts <paramref name="count"/> whole bots in a hangar and enrols them, as a scenario that opened with them would.
    /// Stock written by hand and not enrolled would be a hangar whose bots nobody can name until the next tick.
    /// </summary>
    public static void Put(WorldState state, ContentCatalog catalog, StorageId hangar, ItemId kind, int count)
    {
        var usual = Usual(catalog, kind);
        for (var i = 0; i < count; i++)
        {
            Put(state, catalog, hangar, usual);
        }
    }

    /// <summary>
    /// What a test means by a bot when it names only the frame: a surveyor to gather evidence and any other to mine, as the
    /// demo builds them; else the first basic set there is for the frame, and else the bare frame. A shorthand of the tests
    /// and no rule of the game, where either frame is built for either work.
    /// </summary>
    public static BotBuild Usual(ContentCatalog catalog, ItemId kind) =>
        catalog.Purpose(new PurposeId(kind.Value == "surveyor" ? "evidence" : "mining"))?.BasicSet(kind)
        ?? catalog.Purposes.Select(p => p.BasicSet(kind)).FirstOrDefault(set => set is not null)
        ?? BotBuilds.Empty(catalog, kind);

    /// <summary>Puts one bot of this build in a hangar and enrols it, for a test in which the frame does not say what the bot is for.</summary>
    public static Bot Put(WorldState state, ContentCatalog catalog, StorageId hangar, BotBuild build)
    {
        AddStock(state, hangar, build.Frame, 1);
        return state.Enrol(catalog, new BotDesign(build, null), hangar);
    }

    private static void AddStock(WorldState state, StorageId hangar, ItemId kind, int count)
    {
        var stock = state.Vessel.Storages.Single(s => s.Id == hangar).Stock;
        var at = stock.FindIndex(s => s.Item == kind);
        if (at < 0)
        {
            stock.Add(new StoredItem(kind, count * 1_000L));
        }
        else
        {
            stock[at] = new StoredItem(kind, stock[at].Amount + count * 1_000L);
        }
    }

    /// <summary>Gives every bot in a hangar that keeps a program <paramref name="program"/> instead, as the player would one by one.</summary>
    public static void Keep(SimulationEngine engine, ProgramId program)
    {
        foreach (var bot in engine.State.Bots.Bots.Where(b => b.Hangar is not null && b.Program is not null))
        {
            Assert.That(engine.Execute(new SetBotProgram(bot.Id, program)), Is.InstanceOf<CommandAccepted>());
        }
    }

    /// <summary>
    /// The rule the roster is held by (bots are individuals spec, Decision 1), and what a bot must always be: the roster's
    /// bots in a hangar are the whole bots of its stock, every bot is in one place, one away is on a trip under way that
    /// names it, every unit of a frame not at home is one owed to a hangar, no two share an id or a name, and each keeps a
    /// program for what its tool is for, or none where no program is.
    /// </summary>
    public static string? Fault(SimulationEngine engine)
    {
        var state = engine.State;
        var catalog = engine.Catalog;
        var hangars = state.Vessel.Facilities.Select(f => f.Hangar).OfType<StorageId>().Distinct();
        foreach (var hangar in hangars)
        {
            foreach (var kind in catalog.Items.Where(i => i.Bot))
            {
                var whole = state.Vessel.Storages.Single(s => s.Id == hangar).Stock.Where(s => s.Item == kind.Id).Sum(s => s.Amount) / 1_000;
                var named = state.Bots.Bots.Count(b => b.Kind == kind.Id && b.Hangar == hangar);
                if (whole != named)
                {
                    return $"{hangar} holds {whole} whole {kind.Id} and the roster names {named} there";
                }
            }
        }

        foreach (var kind in catalog.Items.Where(i => i.Bot))
        {
            var aboard = state.Vessel.Storages.SelectMany(s => s.Stock).Where(s => s.Item == kind.Id).Sum(s => s.Amount)
                + state.Vessel.Transports.SelectMany(t => t.Belt).Where(slot => slot?.Item == kind.Id).Sum(slot => slot!.Quantity);
            var home = state.Bots.Bots.Count(b => b.Kind == kind.Id && b.Hangar is not null);
            var owed = state.Bots.Homebound.Count(h => h.Frame == kind.Id);
            if (aboard != (home + owed) * 1_000)
            {
                return $"{aboard} of {kind.Id} is aboard, for {home} at home and {owed} owed to a hangar";
            }
        }

        foreach (var bot in state.Bots.Bots)
        {
            if (bot.Hangar is null == bot.Mission is null)
            {
                return $"bot {bot.Id} is in hangar '{bot.Hangar}' and on mission '{bot.Mission}'";
            }

            if (bot.Mission is { } id
                && !state.Missions.Missions.Any(m => m.Id == id && m.IsUnderWay && m.Bots.Count(b => b == bot.Id) == 1))
            {
                return $"bot {bot.Id} is on mission {id}, which is not under way with it";
            }

            var kept = bot.Program is { } program ? state.ProgramOf(catalog, program) : null;
            ProgramFor? work = BotReading.Of(catalog, bot.Build).Purpose is { } purpose ? ProgramFor.OfPurpose(purpose) : null;
            if (bot.Program is null != kept is null || kept?.For != (catalog.Programs.Any(p => p.For == work) ? work : null))
            {
                return $"bot {bot.Id} keeps '{bot.Program}', no program for it";
            }
        }

        var names = state.Bots.Bots.Select(b => b.Name.ToUpperInvariant()).ToList();
        return names.Distinct().Count() != names.Count || state.Bots.Bots.Select(b => b.Id).Distinct().Count() != names.Count
            ? "two bots share a name or an id"
            : null;
    }

    public static void AssertHolds(SimulationEngine engine) =>
        Assert.That(Fault(engine), Is.Null, $"at tick {engine.State.Clock.Tick}");
}
