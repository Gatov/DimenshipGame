using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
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

    /// <summary>
    /// The order that makes every broken fitting of <paramref name="bot"/> whole at once, as the Robotics screen's REPAIR and one press of
    /// its button come to, or null where nothing is broken, or there is no such bot.
    /// </summary>
    public static OrderRequest? Repair(WorldSnapshot snapshot, BotId bot) =>
        snapshot.Bot(bot) is { } broken && broken.Build.IsBroken()
            ? BotOrder.Refit(snapshot, bot, broken.Build.Repaired())
            : null;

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
    /// bots in a hangar are the whole bots of its stock that nothing has set aside, every bot is in one place, one away is on a
    /// trip under way that names it or at a factory that is refitting it or has done, every unit of a frame not at home is one
    /// owed to a hangar or one going to its refit, no two share an id or a name, and each keeps a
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
                var whole = FreeWholeUnits(state, hangar, kind.Id);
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

            // A run that is refitting a bot has taken its unit out of the room and not put it down again.
            var going = state.Bots.Bots.Count(b => b.Kind == kind.Id && b.Factory is not null
                && RefitUnderWay(state, b) is { RunActive: false, RunAwaitingDeposit: false });
            if (aboard != (home + owed + going) * 1_000)
            {
                return $"{aboard} of {kind.Id} is aboard, for {home} at home, {owed} owed to a hangar and {going} going to a refit";
            }
        }

        foreach (var bot in state.Bots.Bots)
        {
            if (new[] { bot.Hangar is not null, bot.Mission is not null, bot.Factory is not null }.Count(there => there) != 1)
            {
                return $"bot {bot.Id} is in hangar '{bot.Hangar}' and on mission '{bot.Mission}' and at factory '{bot.Factory}'";
            }

            // Its refit is loaded there, or done and the bot owed to the hangar: never both, and never a bot anywhere else.
            var refit = RefitUnderWay(state, bot);
            var coming = state.Bots.Homebound.Count(h => h.Bot == bot.Id);
            if (coming + (refit is null ? 0 : 1) != (bot.Factory is null ? 0 : 1) || (refit is not null && refit.ExecutorId != bot.Factory))
            {
                return $"bot {bot.Id} is at factory '{bot.Factory}', with refit {refit?.Id} loaded in '{refit?.ExecutorId}' and {coming} units owed to it";
            }

            if (state.Tasks.All.Count(t => !t.IsFinished && t.Script.Action is Refit r && r.Bot == bot.Id) > 1)
            {
                return $"bot {bot.Id} has two refits to come";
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

    /// <summary>
    /// The whole units of a frame in a hangar that no haul out of it has still to load, summed here from the stock and the
    /// hauls: a bot sent to its refit goes in halves, and its second half is nobody's.
    /// </summary>
    public static long FreeWholeUnits(WorldState state, StorageId hangar, ItemId frame)
    {
        var there = state.Vessel.Storages.Single(s => s.Id == hangar).Stock.Where(s => s.Item == frame).Sum(s => s.Amount);
        var leaving = state.Tasks.All
            .Where(t => t.IsTransfer && !t.IsFinished && t.Transfer.From == hangar && t.Transfer.Item == frame)
            .Sum(t => (t.Transfer.Quantity ?? 0) - t.LoadedQuantity);
        return Math.Max(0, there - leaving) / 1_000;
    }

    /// <summary>The unfinished refit of a bot that a factory has loaded, or null.</summary>
    private static TaskInstance? RefitUnderWay(WorldState state, Bot bot) =>
        state.Tasks.All.SingleOrDefault(t => !t.IsFinished && t.Script.Action is Refit refit && refit.Bot == bot.Id
            && state.Vessel.Facilities.Any(f => f.Batch?.Job == t.Id));

    public static void AssertHolds(SimulationEngine engine) =>
        Assert.That(Fault(engine), Is.Null, $"at tick {engine.State.Clock.Tick}");
}
