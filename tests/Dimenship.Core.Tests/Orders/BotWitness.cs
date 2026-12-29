using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;

namespace Dimenship.Core.Tests.Orders;

/// <summary>Where a refit's order stands, as somebody watching the vessel would put it (<see cref="BotWitness.StageOf"/>).</summary>
internal enum RefitStage
{
    /// <summary>No factory has loaded it: the only stage at which its bot has not left for it yet.</summary>
    InTheHangar,

    /// <summary>Loaded, and part of the bot is still to go on the line.</summary>
    Leaving,

    /// <summary>All of it is on the line, or part has landed.</summary>
    OnTheWayThere,

    /// <summary>In the factory, which has not begun: it changes over, or waits for material or for power.</summary>
    AtTheFactory,

    BeingRefitted,

    /// <summary>Done, and no unit of its frame has brought the bot home yet.</summary>
    OnTheWayHome,

    /// <summary>The bot is home, on a unit that landed first, and the order still waits for its own.</summary>
    HomeBeforeItsUnit,

    /// <summary>The same, and the bot has since left for a newer refit: it is away, and not for this order.</summary>
    AwayForANewerOne,
}

/// <summary>
/// Who every bot is and where, worked out by watching: what the factories load and finish, what the lines carry, what stands
/// in the hangar, which trips are under way, and whom the shots of a fight hit (bot equipment spec, Decisions 8 and 9; drone swarm spec,
/// Decision 18). Test support for random play, which
/// needs an answer of its own to whether a refit's bot has left and whether any bot was lost.
/// <para>
/// It never reads what the roster says of either (<c>Bot.Hangar</c>, <c>Bot.Factory</c>, <c>BotRoster.Homebound</c>,
/// <c>WorldState.BotAwayFor</c> and <c>RefitOf</c>) to work it out, and compares its answer with the first two after every
/// tick. A witness that asked the roster would agree with whatever the kernel forgot.
/// </para>
/// </summary>
internal sealed class BotWitness
{
    /// <summary>A unit on its way to the hangar and who it will be there: a design's new bot, or a bot that was refitted.</summary>
    private readonly record struct Owed(ItemId Frame, BotDesign? Design, BotId? Bot);

    /// <summary>Every bot there is, and what it is fitted with by the refits that were finished since and the fights it was in.</summary>
    private readonly Dictionary<BotId, BotBuild> _builds;

    /// <summary>The refit each bot not back from one left the hangar for.</summary>
    private readonly Dictionary<BotId, TaskId> _leftFor = new();

    /// <summary>Every refit a factory was ever seen to load.</summary>
    private readonly HashSet<TaskId> _loaded = new();

    /// <summary>What the hangar is owed, in the order the factories finished it.</summary>
    private readonly List<Owed> _owed = new();

    /// <summary>The bots that fell with their whole crew, and what each was called as it did.</summary>
    private readonly Dictionary<BotId, string> _lost = new();

    /// <summary>Every trip that is over and was looked at.</summary>
    private readonly HashSet<MissionId> _over;

    /// <summary>Starts from a vessel whose bots all stand in the hangar.</summary>
    public BotWitness(SimulationEngine engine)
    {
        _builds = engine.State.Bots.Bots.ToDictionary(b => b.Id, b => b.Build);
        _over = engine.State.Missions.Missions.Where(m => !m.IsUnderWay).Select(m => m.Id).ToHashSet();
    }

    /// <summary>How many bots there have ever been.</summary>
    public int Ever => _builds.Count + _lost.Count;

    /// <summary>How many never came back from a fight.</summary>
    public int Lost => _lost.Count;

    /// <summary>How many fittings were broken in fights their bot came home from, and how many of them a refit has made whole or taken out.</summary>
    public (int Broken, int Mended) Parts { get; private set; }

    /// <summary>How many have come home from a refit.</summary>
    public int CameHome { get; private set; }

    /// <summary>Whether every unit a factory took or made has reached the hangar.</summary>
    public bool NobodyIsAwayAtAFactory => _leftFor.Count == 0 && _owed.Count == 0;

    /// <summary>Whether a bot is at a factory, or on a line to one or from one.</summary>
    public bool IsAwayAtAFactory(BotId bot) => _leftFor.ContainsKey(bot);

    /// <summary>
    /// Whether an order's bot has left the hangar for this very refit and is not back, which is exactly when it may be neither
    /// held nor cancelled. A bot back from it and sent to another has left for the other.
    /// </summary>
    public bool HasLeftFor(SimulationEngine engine, Order order) =>
        RefitOf(engine, order) is { } job && _leftFor.TryGetValue(((Refit)job.Job).Bot, out var left) && left == job.Id;

    /// <summary>Where a refit's order stands, or null for an order that is for no refit.</summary>
    public RefitStage? StageOf(SimulationEngine engine, Order order)
    {
        if (RefitOf(engine, order) is not { } job)
        {
            return null;
        }

        if (!_loaded.Contains(job.Id))
        {
            return RefitStage.InTheHangar;
        }

        if (!HasLeftFor(engine, order))
        {
            return IsAwayAtAFactory(((Refit)job.Job).Bot) ? RefitStage.AwayForANewerOne : RefitStage.HomeBeforeItsUnit;
        }

        if (job.LotsDone > 0)
        {
            return RefitStage.OnTheWayHome;
        }

        var frame = ((Refit)job.Job).To.Frame;
        return job.RunActive || job.RunAwaitingDeposit ? RefitStage.BeingRefitted
            : engine.State.Tasks.All.SingleOrDefault(t => t.IsTransfer && !t.IsFinished && t.ForJob == job.Id && t.Transfer.Item == frame) is not { } haul
                ? RefitStage.AtTheFactory
            : haul.LoadedQuantity < haul.Transfer.Quantity ? RefitStage.Leaving
            : RefitStage.OnTheWayThere;
    }

    /// <summary>An order's refit, or null for one that is for anything else.</summary>
    public static TaskInstance? RefitOf(SimulationEngine engine, Order order) =>
        order.Jobs.Select(engine.State.Tasks.Task).FirstOrDefault(job => job is { IsJob: true, Job: Refit });

    /// <summary>
    /// Follows one tick that has just been played, given the jobs that made a run in it: who left, who landed and what was
    /// finished, in the order a tick does them. Answers where the roster says otherwise, or null.
    /// </summary>
    public string? Follow(SimulationEngine engine, IEnumerable<TaskInstance> made)
    {
        var state = engine.State;
        if (Docked(engine) is { } wrong)
        {
            return wrong;
        }

        foreach (var factory in state.Vessel.Facilities)
        {
            if (factory.Batch is { } batch && state.Tasks.Task(batch.Job) is { IsJob: true, Job: Refit loaded } job && _loaded.Add(job.Id)
                && !_leftFor.TryAdd(loaded.Bot, job.Id))
            {
                return $"{factory.Id} loaded a refit of bot {loaded.Bot}, which is away for refit {_leftFor[loaded.Bot]}";
            }
        }

        if (Landed(engine) is { } fault)
        {
            return fault;
        }

        // Units of one frame are alike, so which of two finished in one tick is which goes by who works first in it.
        var facilities = state.Vessel.Facilities.Select(f => f.Id).ToList();
        foreach (var job in made.OrderBy(j => facilities.IndexOf(j.ExecutorId)))
        {
            switch (job.Job)
            {
                case Assemble { Design: var design }:
                    _owed.Add(new Owed(design.Build.Frame, design, null));
                    break;
                case Refit refit:
                    _owed.Add(new Owed(refit.To.Frame, null, refit.Bot));
                    Parts = Parts with { Mended = Parts.Mended + _builds[refit.Bot].Sockets.Zip(refit.To.Sockets).Count(s => s.First.Broken && s.First != s.Second) };
                    _builds[refit.Bot] = refit.To;
                    break;
            }
        }

        return Compare(engine);
    }

    /// <summary>
    /// Takes each trip that has just ended by its shots: what broke of whoever came home, and who did not. One called back before it
    /// left was shot at by nobody.
    /// </summary>
    private string? Docked(SimulationEngine engine)
    {
        foreach (var mission in engine.State.Missions.Missions.Where(m => !m.IsUnderWay && _over.Add(m.Id)))
        {
            var trip = engine.Snapshot.Missions.Single(m => m.Id == mission.Id);
            var home = FightSums.Homecoming(engine.Catalog, trip);
            if (home.Contains(null) != (mission.Phase == MissionPhase.Lost))
            {
                return $"mission {mission.Id} is {mission.Phase}, and by its shots {home.Count(b => b is null)} of {home.Count} bots are lost";
            }

            for (var i = 0; i < home.Count; i++)
            {
                var bot = mission.Bots[i];
                if (_builds[bot] != mission.Builds[i])
                {
                    return $"bot {bot} left on mission {mission.Id} as [{Listed(_builds[bot])}], and the mission says [{Listed(mission.Builds[i])}]";
                }

                if (home[i] is { } build)
                {
                    Parts = Parts with { Broken = Parts.Broken + build.Sockets.Count(s => s.Broken) - _builds[bot].Sockets.Count(s => s.Broken) };
                    _builds[bot] = build;
                }
                else
                {
                    _builds.Remove(bot);
                    _lost.Add(bot, mission.Names[i]);
                }
            }
        }

        return null;
    }

    /// <summary>Gives each whole unit in the hangar that is nobody's yet to the oldest it can be for.</summary>
    private string? Landed(SimulationEngine engine)
    {
        var state = engine.State;
        foreach (var frame in engine.Catalog.Items.Where(i => i.Bot).Select(i => i.Id))
        {
            var units = state.Vessel.Facilities.Select(f => f.Hangar).OfType<StorageId>().Distinct()
                .Sum(hangar => Roster.FreeWholeUnits(state, hangar, frame));
            var home = _builds.Count(b => b.Value.Frame == frame && IsHome(state, b.Key));
            if (units < home)
            {
                return $"the hangar holds {units} whole {frame}, and {home} bots of it never left";
            }

            for (; home < units; home++)
            {
                var at = _owed.FindIndex(o => o.Frame == frame);
                if (at < 0)
                {
                    return $"a whole {frame} stands in the hangar that no factory made or refitted";
                }

                var owed = _owed[at];
                _owed.RemoveAt(at);
                if (owed.Bot is { } back)
                {
                    _leftFor.Remove(back);
                    CameHome++;
                }
                else if (state.Bots.Bots.FirstOrDefault(b => !_builds.ContainsKey(b.Id)) is { } named)
                {
                    if (_lost.ContainsKey(named.Id) || _lost.Values.Any(name => string.Equals(name, named.Name, StringComparison.OrdinalIgnoreCase)))
                    {
                        return $"the new bot {named.Id}, '{named.Name}', was given the id or the name of one that was lost";
                    }

                    _builds[named.Id] = owed.Design!.Build;
                }
                else
                {
                    return $"a new {frame} stands in the hangar and the roster has nobody new";
                }
            }
        }

        return null;
    }

    private bool IsHome(WorldState state, BotId bot) => !IsAwayAtAFactory(bot) && !IsOnATrip(state, bot);

    /// <summary>Whether a trip under way carries a bot.</summary>
    public static bool IsOnATrip(WorldState state, BotId bot) => state.Missions.Missions.Any(m => m.IsUnderWay && m.Bots.Contains(bot));

    private string? Compare(SimulationEngine engine)
    {
        var state = engine.State;
        if (state.Bots.Bots.Count != _builds.Count || state.Bots.Bots.Any(b => !_builds.ContainsKey(b.Id)))
        {
            return $"the roster has bots {string.Join(", ", state.Bots.Bots.Select(b => b.Id))}, and there are {string.Join(", ", _builds.Keys)}";
        }

        foreach (var bot in state.Bots.Bots)
        {
            if (bot.Build != _builds[bot.Id])
            {
                return $"bot {bot.Id} is fitted [{Listed(bot.Build)}], and what was made and finished comes to [{Listed(_builds[bot.Id])}]";
            }

            if ((bot.Hangar is not null, bot.Factory is not null) != (IsHome(state, bot.Id), IsAwayAtAFactory(bot.Id)))
            {
                return $"bot {bot.Id} is in hangar '{bot.Hangar}' and at factory '{bot.Factory}', and by what moved it is "
                    + (IsAwayAtAFactory(bot.Id) ? $"away for refit {_leftFor[bot.Id]}" : IsOnATrip(state, bot.Id) ? "on a trip" : "in the hangar");
            }
        }

        return null;
    }

    private static string Listed(BotBuild build) =>
        string.Join(", ", build.Sockets.Select(s => $"{s.Socket} {s.Fitting?.ToString() ?? "-"}{(s.Broken ? " broken" : "")}"));
}
