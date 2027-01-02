using System.Text;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Programs;
using Dimenship.Core.Tests.Simulation;

namespace Dimenship.Core.Tests.Orders;

/// <summary>The vessels random play is played on: two for orders of every kind, one for refits, and one for fights and what they leave.</summary>
public enum PlayedVessel
{
    /// <summary>The default vessel with a hold stocked for bulk work (<see cref="Shipped.StockedEngine"/>).</summary>
    Stocked,

    /// <summary>
    /// The default vessel, four slots bare, on a thin hold: 6,300 kg of Basic Metals and 1,500 kg of
    /// Void Dust, and no Matter Mix. Not the shipped opening, but the one every recorded seed was played
    /// on, and a seed is the same session only on the same stock.
    /// </summary>
    Unfinished,

    /// <summary>
    /// <see cref="Stocked"/> with two factories that build and refit bots, four bots aboard, and Factory Alpha's line to the
    /// hangar <see cref="RandomPlayer.LongerWayHome"/> ticks longer. A bot comes home on another's unit only when a factory
    /// finishes one of its frame after it and is nearer, and the shipped lines, one factory's and a tick's difference, leave
    /// that to luck.
    /// </summary>
    TwoBotFactories,

    /// <summary>
    /// <see cref="TwoBotFactories"/> over <see cref="ShippedFight"/>'s content, with fighters aboard: its bots come home broken, or
    /// not at all, and are repaired and replaced (drone swarm spec, Decisions 6 and 7).
    /// </summary>
    Fighting,

    /// <summary>
    /// <see cref="Fighting"/> on the content that ships: the ship wreck, its drones and what may be fitted against them. It has to be
    /// found for every trip, by a scan of 20 ticks.
    /// </summary>
    ShipWreck,
}

/// <summary>
/// What one session of random play came to: the fault it found, or null; the world as saved when the
/// random part ended, for a twin to compare; the tick its last order finished; the player's remedies
/// in the finishing part, which say what it took to finish, each counted per use; and, for a remedy used
/// on an order, how many orders it was used on.
/// </summary>
internal sealed record RandomPlayResult(
    string? Fault,
    string? PlayedSave,
    long FinishedAtTick,
    IReadOnlyDictionary<string, int> Remedies,
    IReadOnlyList<string> Actions)
{
    public IReadOnlyDictionary<string, int> RemedyOrders { get; init; } = new Dictionary<string, int>();

    /// <summary>
    /// What the player did with the bots, counted by how it ended, so a gate can tell that it did anything. A hold or a cancel
    /// tried on a refit is counted by the stage it was tried at (<see cref="Tried"/>).
    /// </summary>
    public IReadOnlyDictionary<string, int> BotMoves { get; init; } = new Dictionary<string, int>();

    /// <summary>How many bots there ever were, how many of them stood in the hangar when the session was over, and how many fights took.</summary>
    public (int Ever, int Home, int Lost) Bots { get; init; }

    /// <summary>How many fittings fights broke of bots that came home, and how many of those were made whole or taken out again.</summary>
    public (int Broken, int Mended) Parts { get; init; }

    /// <summary>
    /// What the computer was asked: simulations <c>opened</c>, <c>closed</c> and <c>refused</c> for want of micro-cores, and the ticks a room
    /// <c>waited</c> in and those in which <c>several</c> did.
    /// </summary>
    public IReadOnlyDictionary<string, int> Computer { get; init; } = new Dictionary<string, int>();

    /// <summary>What <see cref="BotMoves"/> calls a <c>hold</c> or a <c>cancel</c> tried on a refit, and what came of it.</summary>
    public static string Tried(string what, RefitStage stage, bool accepted) => $"{what} {(accepted ? "accepted" : "refused")} {stage}";
}

/// <summary>
/// One session of random play (room programs spec, "How we know it works", item 1; plan Task 8). A
/// seeded <see cref="Random"/>, never the kernel's, does one thing a player can do every 1 to 60 ticks
/// for <see cref="PlayTicks"/> ticks: place an order (any shipped item to storage, a bot to the hangar, a
/// construction unit or the bulkheads a slot still owes to a slot), cancel, hold, release, re-rank,
/// eject, set, clone, change or delete a program, launch, unload, recycle Scrap, start a slot's space, or queue the part a
/// stopped room says nobody is making. In two sessions of three Factory Alpha starts on a program that makes parts.
/// Refusals are expected and ignored, but a refusal must change nothing.
/// On ticks and numbers of its own it also opens and closes a simulation, which is refused exactly when <see cref="CoreWitness"/> says so.
/// Beside that, on others, it gives a bot a program of its kind, which is refused exactly when the bot is
/// away, sets what a new bot starts on, or tries to delete a program a bot keeps, which is always refused. In a session that
/// sends the bots out it also orders new ones and refits, and holds, releases and cancels the refits wherever they stand,
/// which must be refused exactly while the bot is away for that refit. Whether it is, is <see cref="BotWitness"/>'s to say.
/// <para>
/// <see cref="WatchedVessel"/> says what is checked after every tick and at every command. After the random part <see cref="FinishingPlayer"/>
/// finishes what was ordered, with only the remedies the design allows, on a better reactor program than the shipped one in the sessions of
/// <see cref="PlayedOnOptimizedPrograms"/>.
/// </para>
/// <para>
/// Test support. It holds nothing between sessions, so sessions run in parallel.
/// </para>
/// </summary>
internal sealed class RandomPlayer
{
    public const long PlayTicks = 6_000;

    /// <summary>
    /// The sessions whose orders take so much metal, about 680 t of it, that a player would write the reactors a better
    /// program, and this one does (<see cref="FinishingPlayer.OptimizedReactor"/>). On the shipped one they finish too, but past
    /// <see cref="FinishingPlayer.FinishLimit"/>: this player mines only once the Matter Mix is gone, and each time the reactor changes over to
    /// void dust and back. All others keep the shipped program here, so that turn to void dust goes on being played.
    /// </summary>
    private static readonly IReadOnlySet<(PlayedVessel Vessel, int Seed)> PlayedOnOptimizedPrograms = new HashSet<(PlayedVessel, int)>
    {
        (PlayedVessel.Unfinished, 1641), (PlayedVessel.Unfinished, 1855),
    };

    /// <summary>How much longer Factory Alpha's line to the hangar is on <see cref="PlayedVessel.TwoBotFactories"/>.</summary>
    public const long LongerWayHome = 240;

    /// <summary>The longest the player leaves a simulation open, or none, before it presses again.</summary>
    private const int SimulationTicks = 600;

    private static readonly SchematicId RecycleScrap = new("recycle_scrap");

    private readonly PlayedVessel _played;
    private readonly int _seed;
    private readonly Random _random;

    /// <summary>
    /// The numbers of what the player does with the bots: a stream of its own, so a seed goes on placing the orders its
    /// failure was recorded for.
    /// </summary>
    private readonly Random _botRandom;

    /// <summary>The numbers of the simulations it opens and closes: a stream of its own, for the same reason.</summary>
    private readonly Random _simulationRandom;

    private readonly Dictionary<string, int> _computer = new();

    /// <summary>
    /// Whether the player also sends the bots out and unloads what they bring. Its other launches are a random site from a
    /// random pad, so few that a session seldom has a trip; the orders' gate keeps those few, as its seeds were recorded.
    /// Such a session starts with Launch Pad 1 built, because random orders hardly ever finish a pad, and on the unfinished
    /// vessel with one miner aboard, because few sessions there make a bot that can fly a trip: an order makes one bot, and a
    /// random design may be a bare frame or carry a camera. On the stocked vessel every bot it sends is one the factories built.
    /// </summary>
    private readonly bool _sendsBots;

    private readonly WatchedVessel _vessel;
    private readonly FinishingPlayer _finisher;

    private RandomPlayer(PlayedVessel played, int seed, bool sendsBots)
    {
        _played = played;
        _seed = seed;
        _random = new Random(seed);
        _botRandom = new Random(seed + 1_000_000);
        _simulationRandom = new Random(seed + 2_000_000);
        _sendsBots = sendsBots;
        _vessel = new WatchedVessel(NewGame(played, seed, sendsBots));
        _finisher = new FinishingPlayer(_vessel, PlayedOnOptimizedPrograms.Contains((played, seed)));
    }

    private RoomSums Sums => _vessel.Sums;

    private SimulationEngine Engine => _vessel.Engine;

    private ContentCatalog Catalog => Sums.Catalog;

    private WorldState State => Sums.State;

    /// <summary>The scenarios a save of this session is held to.</summary>
    private IReadOnlyList<Scenario> Scenarios => _played switch
    {
        PlayedVessel.Stocked => Shipped.ReadyScenarios,
        PlayedVessel.TwoBotFactories or PlayedVessel.Fighting or PlayedVessel.ShipWreck => new[] { LongWayHome },
        _ => Shipped.Scenarios,
    };

    /// <summary>The world a session starts from.</summary>
    private static SimulationEngine NewGame(PlayedVessel vessel, int seed, bool sendsBots)
    {
        var engine = vessel switch
        {
            PlayedVessel.Stocked => WithFactoryBetaOnEvenSeeds(seed),
            PlayedVessel.TwoBotFactories => WithTwoBotFactories(
                ShippedFight.Peace, Shipped.BasicSet(DefaultVessel.Hauler), Shipped.BasicSet(DefaultVessel.Hauler), Shipped.BasicSet(DefaultVessel.Hauler),
                Shipped.BasicSet(DefaultVessel.Surveyor)),
            PlayedVessel.Fighting => WithTwoBotFactories(
                ShippedFight.Catalog, ShippedFight.Fighter, ShippedFight.Fighter, ShippedFight.Fighter, ShippedFight.Miner),
            PlayedVessel.ShipWreck => WithTwoBotFactories(
                QuickToFind, Shipped.BasicSet("combat", DefaultVessel.Hauler), Shipped.BasicSet("combat", DefaultVessel.Hauler),
                Shipped.BasicSet("combat", DefaultVessel.Hauler).With("tool", new FittingId("rail_gun_mk1")), ShippedFight.Miner),
            _ => SimulationEngine.NewGame(ShippedFight.Peace, Shipped.DefaultVessel.WithHoldStock(new[]
            {
                new ItemAmount(DefaultVessel.BasicMetals, 6_300_000), new ItemAmount(DefaultVessel.Hydrogen, 1_500_000),
            })),
        };
        engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built |= sendsBots;
        if (sendsBots && vessel == PlayedVessel.Unfinished)
        {
            // Two, or a refit keeps the only one from its trips for most of the session.
            Roster.Put(engine.State, engine.Catalog, DefaultVessel.Hangar, DefaultVessel.Hauler, 2);
        }

        return engine;
    }

    /// <summary>The scenario of <see cref="PlayedVessel.TwoBotFactories"/>, which its saves are held to as well.</summary>
    private static readonly Scenario LongWayHome = Shipped.StockedVessel with
    {
        Routes = Shipped.StockedVessel.Routes
            .Select(r => r.Id == DefaultVessel.FactoryAHangar ? r with { LengthTicks = r.LengthTicks + LongerWayHome } : r)
            .ToList(),
    };

    /// <summary>
    /// The shipped catalog with a scan of 20 ticks. The shipped length is content to be tuned, and a session that waited for it before every
    /// fight would have few of them.
    /// </summary>
    private static readonly ContentCatalog QuickToFind = Shipped.Catalog with
    {
        Computers = Shipped.Catalog.Computers.Select(c => c with { Scan = c.Scan with { WorkTicks = 20 } }).ToList(),
    };

    private static SimulationEngine WithTwoBotFactories(ContentCatalog catalog, params BotBuild[] bots)
    {
        var state = ScenarioSeeder.Seed(catalog, LongWayHome);
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryB).Built = true;
        foreach (var line in state.Vessel.Transports.Where(t => t.Id == DefaultVessel.FactoryBHangar || t.Id == DefaultVessel.HangarFactoryB))
        {
            line.Built = true;
        }

        foreach (var build in bots)
        {
            Roster.Put(state, catalog, DefaultVessel.Hangar, build);
        }

        return new SimulationEngine(catalog, state);
    }

    /// <summary>
    /// The stocked vessel, with Factory Beta built on even seeds. A session hardly ever builds a second factory by
    /// itself, and with one alone no factory's program can answer what another waits for.
    /// </summary>
    private static SimulationEngine WithFactoryBetaOnEvenSeeds(int seed)
    {
        var state = ScenarioSeeder.Seed(ShippedFight.Peace, Shipped.StockedVessel);
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryB).Built |= seed % 2 == 0;
        return new SimulationEngine(ShippedFight.Peace, state);
    }

    /// <summary>
    /// Plays one session: <paramref name="ticks"/> of random play, saved and loaded once at
    /// <paramref name="saveAt"/> when given, then, when <paramref name="finish"/>, the finishing part. One that
    /// <paramref name="sendsBots"/> is saved from that tick on instead, once at each stage a refit's order is first seen at
    /// (<see cref="SavedAt"/>): at a tick chosen beforehand no refit need be under way.
    /// </summary>
    public static RandomPlayResult Play(PlayedVessel vessel, int seed, long ticks = PlayTicks, long? saveAt = null, bool finish = true, bool sendsBots = false) =>
        new RandomPlayer(vessel, seed, sendsBots).Run(ticks, saveAt, finish);

    private RandomPlayResult Run(long ticks, long? saveAt, bool finish)
    {
        try
        {
            if (StartOnAProgramThatMakesParts() is { } unset)
            {
                return Failed(unset);
            }

            var nextAction = (long)_random.Next(1, 61);
            var nextBotAction = (long)_botRandom.Next(1, 61);
            var nextSimulation = (long)_simulationRandom.Next(1, SimulationTicks + 1);
            for (var tick = 1L; tick <= ticks; tick++)
            {
                if (saveAt is { } from && (_sendsBots ? tick >= from && AtAStageNotSaved() : tick == from))
                {
                    _vessel.SaveAndLoad(Scenarios);
                }

                var fault = WhenDue(ref nextAction, _random, 60, Act)
                    ?? WhenDue(ref nextBotAction, _botRandom, 60, ActOnABot)
                    ?? WhenDue(ref nextSimulation, _simulationRandom, SimulationTicks, OpenOrCloseASimulation)
                    ?? (_sendsBots ? TryWhatPasses() : null) ?? _vessel.Tick();
                if (fault is not null)
                {
                    return Failed(fault);
                }
            }

            var played = WorldSave.Write(Catalog, State);
            if (State.Vessel.Computer is { SimulationOpen: true } && (!_vessel.Do(new CloseSimulation(), out var unclosed) || unclosed is not null))
            {
                return Failed(unclosed ?? "the open simulation would not close");
            }

            var left = (finish ? _finisher.Finish() : null) ?? (_sendsBots ? _finisher.BringTheBotsHome() : null);
            return left is not null
                ? Failed(left) with { PlayedSave = played }
                : new RandomPlayResult(null, played, State.Clock.Tick, _finisher.Remedies, _vessel.Actions)
                {
                    RemedyOrders = _finisher.RemedyOrders,
                    BotMoves = _vessel.BotMoves,
                    Bots = (_vessel.BotWitness.Ever, State.Bots.Bots.Count(b => b.Hangar is not null), _vessel.BotWitness.Lost),
                    Parts = _vessel.BotWitness.Parts,
                    Computer = new Dictionary<string, int>(_computer) { ["waited"] = _vessel.CoreWitness.Waited.Any, ["several"] = _vessel.CoreWitness.Waited.Several },
                };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return Failed($"threw {ex}");
        }
    }

    /// <summary>Acts once its tick has come, and draws the next, at most <paramref name="longest"/> ticks on. Answers a fault, or null.</summary>
    private string? WhenDue(ref long next, Random numbers, int longest, Func<string?> act)
    {
        if (State.Clock.Tick < next)
        {
            return null;
        }

        var fault = act();
        next = State.Clock.Tick + numbers.Next(1, longest + 1);
        return fault;
    }

    /// <summary>
    /// By its seed a session leaves Factory Alpha on Basic, or sets it on the spec's program that makes its own parts, or
    /// on the one that also makes what the others lack.
    /// </summary>
    private string? StartOnAProgramThatMakesParts()
    {
        if (_seed % 3 == 0)
        {
            return null;
        }

        var (name, rules) = _seed % 3 == 1 ? ("Makes its parts", SpecPrograms.MakesItsParts) : ("Answers needs", SpecPrograms.AnswersNeeds);
        if (_vessel.Do(new AddProgram(FacilityType.Factory, name, rules), out var fault) && fault is null)
        {
            _vessel.Do(new SetRoomProgram(DefaultVessel.FactoryA, State.Programs.Written[^1].Id), out fault);
        }

        return fault;
    }

    /// <summary>
    /// Opens a simulation, or closes the one that is open, and one time in four asks for the other of the two, which has to be refused.
    /// </summary>
    private string? OpenOrCloseASimulation()
    {
        var open = State.Vessel.Computer is { SimulationOpen: true };
        Command command = open == (_simulationRandom.Next(4) == 0) ? new OpenSimulation() : new CloseSimulation();
        var accepted = _vessel.Do(command, out var fault);
        var came = accepted ? command is OpenSimulation ? "opened" : "closed" : command is OpenSimulation && !open ? "refused" : null;
        if (came is not null)
        {
            _computer.CountUp(came);
        }

        return fault;
    }

    private RandomPlayResult Failed(string fault)
    {
        var text = new StringBuilder();
        text.AppendLine($"{_played} seed {_seed}, tick {State.Clock.Tick}: {fault}");
        text.AppendLine(_vessel.Describe());
        text.AppendLine("actions:");
        foreach (var action in _vessel.Actions)
        {
            text.AppendLine("  " + action);
        }

        return new RandomPlayResult(text.ToString(), null, State.Clock.Tick, _finisher.Remedies, _vessel.Actions) { RemedyOrders = _finisher.RemedyOrders };
    }

    /// <summary>One random thing a player can do, or a fault if what it did moved material it should not have.</summary>
    private string? Act()
    {
        var ranked = State.Orders.Ranked.ToList();
        switch (_random.Next(13))
        {
            case 0:
            case 1:
            case 2:
                return PlaceRandomOrder();
            case 3:
                return ranked.Count > 0 ? _vessel.Try(new CancelOrder(_random.OneOf(ranked).Id)) : null;
            case 4:
                return ranked.Count > 0 ? _vessel.Try(new HoldOrder(_random.OneOf(ranked).Id)) : null;
            case 5:
                var held = ranked.Where(o => o.Held).ToList();
                return held.Count > 0 ? _vessel.Try(new ReleaseOrder(_random.OneOf(held).Id)) : null;
            case 6:
                return ranked.Count > 0 ? _vessel.Try(new RankOrder(_random.OneOf(ranked).Id, _random.Next(ranked.Count))) : null;
            case 7:
                // Mostly a raw material; one time in four any good with free stock, as a player may
                // eject anything in storage (the owner, 2026-12-17).
                var anyGood = _random.Next(4) == 0;
                var stocked = Catalog.Items.Where(i => !i.Bot && Sums.FreeInHold(i.Id) > 0).Select(i => i.Id).ToList();
                var item = _random.OneOf(anyGood && stocked.Count > 0 ? stocked : FinishingPlayer.RawMaterials);
                var free = Sums.FreeInHold(item);
                return _vessel.Try(new EjectStock(item, free <= 0 ? 1_000 : 1 + (long)(_random.NextDouble() * free)));
            case 8:
                return ChangeAProgram();
            case 9:
                var site = _random.OneOf(Catalog.Strata).Id;
                return _vessel.Try(Launches.Of(Engine, _random.OneOf(Sums.Docks()).Id, site, _random.Next(1, 3)));
            case 10:
                return _vessel.Try(new UnloadPad(_random.OneOf(Sums.Docks()).Id));
            case 11:
                return RoomsToldNobodyMakesAPart().FirstOrDefault() is { } stopped
                    ? _vessel.QueueParts(stopped, stopped.Missing!.Value, ranked.IndexOf(Sums.WorkOrderedOf(stopped).Order!))
                    : null;
            default:
                if (_random.Next(2) == 0)
                {
                    return RecycleRandomScrap();
                }

                var bare = State.Vessel.Facilities.Where(f => f.Space.State == SpaceState.Bare).ToList();
                return bare.Count > 0 ? _vessel.Try(new PrepareSpace(_random.OneOf(bare).Id)) : null;
        }
    }

    /// <summary>
    /// One thing a player does with a bot, or a fault if the kernel answered it wrongly. Which answer is right is read from
    /// the trips and from what the lines and the factories did, and not from the roster, since the roster is what is being
    /// tried: a bot some trip under way carries is away, and so is one that left for its refit.
    /// </summary>
    private string? ActOnABot()
    {
        var bots = State.Bots.Bots;
        if (_sendsBots)
        {
            var move = _botRandom.Next(10);
            if (move == 0 || bots.Count == 0)
            {
                var frames = Catalog.Items.Where(i => i.Bot).ToList();
                return PlaceForABot(ARandomBot(_botRandom.OneOf(frames).Id), _botRandom.Next(2) == 0, out _);
            }

            switch (move)
            {
                case <= 3:
                    return SendBots(ItFights && _botRandom.Next(4) > 0
                        ? ShippedFight.Fighting : PurposeOf(_botRandom.OneOf(bots)));
                case <= 5:
                    return ItFights && _botRandom.Next(2) == 0 && bots.Where(b => b.Build.Sockets.Any(s => s.Broken)).ToList() is { Count: > 0 } broken
                        ? RepairOne(_botRandom.OneOf(broken))
                        : RefitOneOrAPair(_botRandom.OneOf(bots));
                case 6:
                    return ChangeTheirMindAboutARefit(_ => true);
            }
        }

        if (bots.Count == 0)
        {
            return null;
        }

        // Half the time one that is away, if any is: trips are few, and the refusal is the rule's harder half.
        var onTrips = bots.Where(b => BotWitness.IsOnATrip(State, b.Id) || _vessel.BotWitness.IsAwayAtAFactory(b.Id)).ToList();
        var bot = onTrips.Count > 0 && _botRandom.Next(2) == 0 ? _botRandom.OneOf(onTrips) : _botRandom.OneOf(bots);
        var purpose = PurposeOf(bot);
        var programs = Catalog.Programs.Concat(State.Programs.Written).Where(p => purpose is not null && p.For.Purpose == purpose).ToList();
        if (programs.Count == 0)
        {
            return null;
        }

        var program = _botRandom.OneOf(programs).Id;
        string? fault;
        switch (_botRandom.Next(6))
        {
            case 0 when programs.Count < 4:
                return _vessel.Try(new CloneProgram(program, null));
            case 1:
                return _vessel.Do(new SetNewBotProgram(purpose!.Value, program), out fault) ? fault : fault ?? $"a new bot for {purpose} could not start on {program}: {_vessel.Actions[^1]}";
            case 2 when bots.Where(b => b.Program is { IsWritten: true }).ToList() is { Count: > 0 } keepers:
                var kept = _botRandom.OneOf(keepers).Program!.Value;
                if (_vessel.Do(new DeleteProgram(kept), out fault))
                {
                    return $"{kept} was deleted while a bot keeps it";
                }

                _vessel.CountBotMove("kept, not deleted");
                return fault;
            default:
                var away = onTrips.Contains(bot);
                if (_vessel.Do(new SetBotProgram(bot.Id, program), out fault) == away)
                {
                    return $"bot {bot.Id} is {(away ? "away" : "at home")}, and giving it {program} came to: {_vessel.Actions[^1]}";
                }

                _vessel.CountBotMove(away ? "refused while away" : "given at home");
                return fault;
        }
    }

    /// <summary>
    /// Refits a bot, or, half the time there are two of its frame at home and two factories to send them to, both at once at
    /// the top of the ranking: the way to have two units of one frame on two lines, where the later one may land first.
    /// </summary>
    private string? RefitOneOrAPair(Bot bot)
    {
        var ways = FactoriesThatRefit();
        var mate = State.Bots.Bots.FirstOrDefault(b => b.Id != bot.Id && b.Kind == bot.Kind && MayBeRefitted(b.Id));
        if (ways.Count < 2 || mate is null || !MayBeRefitted(bot.Id) || _botRandom.Next(2) == 0)
        {
            // Left to the planner, every refit goes to the factory that is nearer while both are idle.
            return OrderARefit(bot, _botRandom.Next(2) == 0 ? _botRandom.OneOf(ways) : null, _botRandom.Next(2) == 0);
        }

        return OrderARefit(bot, ways[0], true) ?? OrderARefit(mate, ways[1], true);
    }

    /// <summary>The built factories a bot can be sent to and sent back from, in declaration order.</summary>
    private List<ExecutorId> FactoriesThatRefit() => State.Vessel.Facilities
        .Where(f => f.Built && Sums.KindOf(f).Type == FacilityType.Factory
            && State.Vessel.Transports.Any(t => t.Built && t.From == DefaultVessel.Hangar && t.To == f.LocalStorage)
            && State.Vessel.Transports.Any(t => t.Built && t.From == f.LocalStorage && t.To == DefaultVessel.Hangar))
        .Select(f => f.Id).ToList();

    private bool MayBeRefitted(BotId bot) => !_vessel.BotWitness.IsAwayAtAFactory(bot) && !BotWitness.IsOnATrip(State, bot) && !_vessel.WaitsForARefit(bot);

    /// <summary>
    /// Orders a random refit of a bot, which is refused exactly when the bot is not at home or has one ordered that no factory
    /// has loaded: what is asked for is always something else than it has, and fits.
    /// </summary>
    private string? OrderARefit(Bot bot, ExecutorId? factory, bool first) =>
        OrderARefit(bot, BotOrder.Refit(Engine.Snapshot, bot.Id, ARandomRefit(bot.Build)), factory, first);

    /// <summary>
    /// Orders what a bot's repair is: the same parts and none of them broken, all in one refit, refused exactly when any is.
    /// </summary>
    private string? RepairOne(Bot bot)
    {
        if (Roster.Repair(Engine.Snapshot, bot.Id) is not { Refit: { } repair } request
            || repair.Bot != bot.Id || !repair.To.Sockets.SequenceEqual(bot.Build.Sockets.Select(s => new SocketFitting(s.Socket, s.Fitting))))
        {
            return $"the repair of bot {bot.Id} is not its own parts whole";
        }

        _vessel.CountBotMove("repair asked for");
        return OrderARefit(bot, request, null, true);
    }

    private string? OrderARefit(Bot bot, OrderRequest request, ExecutorId? factory, bool first)
    {
        var may = MayBeRefitted(bot.Id);
        if (factory is { } picked)
        {
            request = request with { Rooms = new Dictionary<SchematicId, ExecutorId> { [new($"frame:{bot.Kind}")] = picked } };
        }

        var fault = PlaceForABot(request, first, out var placed);
        return fault ?? (placed == may ? null : $"a refit of bot {bot.Id} had to be {(may ? "accepted" : "refused")}, and came to: {string.Join(" / ", _vessel.Actions.TakeLast(2))}");
    }

    /// <summary>Places a bot's order, and moves it to the top if it is to be <paramref name="first"/>: the orders before it keep the factories for most of a session.</summary>
    private string? PlaceForABot(OrderRequest request, bool first, out bool placed)
    {
        var order = _vessel.Place(request, out var fault);
        placed = order is not null;
        if (fault is null && order is { IsFinished: false } && first)
        {
            _vessel.Do(new RankOrder(order.Id, 0), out fault);
        }

        return fault;
    }

    /// <summary>
    /// Half the time a purpose's basic set, or a session would soon have no bot fit to send out; else the bot's build with one
    /// to three sockets changed, to a random fitting that goes there or to nothing: a bot that cannot work among them, and
    /// never one with a part for another size or larger than its frame by the sum of the volumes here, so the plan has no such excuse.
    /// </summary>
    private BotBuild ARandomRefit(BotBuild from)
    {
        var frame = Catalog.Item(from.Frame)!.Frame!;
        var sets = Catalog.Purposes.SelectMany(p => p.BasicSets).Where(s => s.Frame == from.Frame && s != from).ToList();
        if (sets.Count > 0 && _botRandom.Next(2) == 0)
        {
            return _botRandom.OneOf(sets);
        }

        while (true)
        {
            var to = from;
            for (var changes = _botRandom.Next(1, 4); changes > 0; changes--)
            {
                var socket = _botRandom.OneOf(frame.Sockets);
                var fits = Catalog.Fittings.Where(f => f.Kind == socket.Kind && frame.Takes(f.Size)).Select(f => (FittingId?)f.Id).Append(null).ToList();
                to = to.With(socket.Name, _botRandom.OneOf(fits));
            }

            if (to != from && to.Sockets.Sum(s => Catalog.Fittings.SingleOrDefault(f => f.Id == s.Fitting)?.Volume ?? 0) <= frame.Volume)
            {
                return to;
            }
        }
    }

    /// <summary>
    /// Tries the stages after the hangar, which last a few ticks each and which a move a minute would meet by luck alone, one
    /// tick in four that a refit is at one. While its bot is away for it each must refuse, and a refusal changes nothing, so
    /// trying often costs the session nothing. A bot home before its order's unit is as often sent off again, which has to be
    /// done before that unit lands: only then is an order's bot away and not for that order.
    /// </summary>
    private string? TryWhatPasses()
    {
        static bool Passes(RefitStage stage) => stage != RefitStage.InTheHangar;
        if (!State.Orders.Ranked.Any(o => _vessel.BotWitness.StageOf(Engine, o) is { } stage && Passes(stage)) || _botRandom.Next(4) != 0)
        {
            return null;
        }

        var early = State.Orders.Ranked.Where(o => _vessel.BotWitness.StageOf(Engine, o) == RefitStage.HomeBeforeItsUnit)
            .SelectMany(o => State.Bots.Bots.Where(b => b.Id == ((Refit)BotWitness.RefitOf(Engine, o)!.Job).Bot))
            .FirstOrDefault(b => MayBeRefitted(b.Id));
        return early is not null && _botRandom.Next(2) == 0
            ? OrderARefit(early, null, true)
            : ChangeTheirMindAboutARefit(Passes);
    }

    /// <summary>
    /// Holds, releases or cancels a refit that stands at one of some stages. A stage is picked first and then an order at it:
    /// most of a refit's time is spent waiting for the factory, and picked by the order the short stages would hardly ever be
    /// tried. One still waiting is left alone half the time, or few refits would ever be loaded.
    /// </summary>
    private string? ChangeTheirMindAboutARefit(Func<RefitStage, bool> at)
    {
        var refits = State.Orders.Ranked.Select(o => (Order: o, Stage: _vessel.BotWitness.StageOf(Engine, o)))
            .Where(r => r.Stage is { } stands && at(stands)).ToList();
        if (refits.Count == 0)
        {
            return null;
        }

        var stages = refits.Select(r => r.Stage).Distinct().ToList();
        var stage = _botRandom.OneOf(stages);
        var there = refits.Where(r => r.Stage == stage).Select(r => r.Order).ToList();
        var order = _botRandom.OneOf(there);
        if (_botRandom.Next(4) is var pick && order.Held && pick > 0)
        {
            return _vessel.Try(new ReleaseOrder(order.Id));
        }

        return stage == RefitStage.InTheHangar && pick > 1 ? null : _vessel.Try(pick % 2 == 0 ? new CancelOrder(order.Id) : new HoldOrder(order.Id));
    }

    /// <summary>Whether this vessel's bots are sent to fight.</summary>
    private bool ItFights => _played is PlayedVessel.Fighting or PlayedVessel.ShipWreck;

    private PurposeId? PurposeOf(Bot bot) => BotReading.Of(Catalog, bot.Build).Purpose;

    /// <summary>
    /// Unloads a random pad and sends one or two free bots of a purpose from it, to a random site that takes them. Where that site has to be
    /// found and no good location is held, a scan is started first unless one runs. The launch is tried all the same and refused, and a later one goes
    /// once the scan has had its micro-cores: a scan standing still costs the session its fights and is no fault.
    /// </summary>
    private string? SendBots(PurposeId? purpose)
    {
        var pads = Sums.Docks();
        var pad = _botRandom.OneOf(pads).Id;
        var sites = Catalog.Strata.Where(s => purpose is not null && s.Purpose == purpose).ToList();
        if (_played == PlayedVessel.Fighting && purpose == ShippedFight.Fighting && _botRandom.Next(4) > 0)
        {
            // Nobody comes back from the other, and a session that is all losses breaks and mends nothing.
            sites.RemoveAll(s => s.Id != ShippedFight.Skirmish);
        }

        _vessel.Do(new UnloadPad(pad), out var fault);
        if (fault is not null || sites.Count == 0)
        {
            return fault;
        }

        var site = _botRandom.OneOf(sites);
        if (site.Scan is not null && State.Vessel.Computer is { ScanDone: null }
            && Engine.Snapshot.Location is not { Standing: LocationStanding.Good })
        {
            _vessel.Do(new StartScan(), out fault);
        }

        if (fault is null && _vessel.Do(Launches.Of(Engine, pad, site.Id, _botRandom.Next(1, 3)), out fault))
        {
            _vessel.CountBotMove("sent out");
            if (site.Field?.Swarm is not null)
            {
                _vessel.CountBotMove("sent to fight");
            }
        }

        return fault;
    }

    /// <summary>The rooms stopped on an order's work for a part a factory makes and nobody is making.</summary>
    private IEnumerable<FacilityInstance> RoomsToldNobodyMakesAPart() => Sums.Rooms.Where(f =>
        f is { Wait: RoomWait.MissingMaterial, SomebodyIsMakingIt: false, Missing: { } missing } && Sums.PartRecipe(missing.Item) is not null
        && Sums.WorkOrderedOf(f).Order is not null);

    /// <summary>
    /// Seven programs a player might write: bulkheads kept in storage, Components before queued work, the spec's two that make
    /// parts, parts made a few at a time in runs that are never full, Technical Materials before metal, and a pad that unloads
    /// while storage has room.
    /// </summary>
    private static readonly (FacilityType For, IReadOnlyList<ProgramRule> Rules)[] Written =
    {
        (FacilityType.Factory, new[]
        {
            SpecPrograms.Job(SpecPrograms.If(new FactHolds(Fact.HasNoJob), new RuleStep[]
            {
                SpecPrograms.If(new FactHolds(Fact.HasOrderedWork), new RuleStep[] { new TakeOrderedWork(SpecPrograms.FullRuns(3)) }, new RuleStep[]
                {
                    SpecPrograms.If(new StockIs(SpecPrograms.Bulkhead, Comparison.LessThan, 5_000), new RuleStep[] { new SetJob(SpecPrograms.Bulkhead, SpecPrograms.FullRuns(2)) }),
                }),
            })),
            SpecPrograms.LoadWhatJobNeeds,
        }),
        (FacilityType.Factory, new[]
        {
            SpecPrograms.Job(SpecPrograms.If(new FactHolds(Fact.HasNoJob), new RuleStep[]
            {
                SpecPrograms.If(SpecPrograms.Needed(DefaultVessel.Component), new RuleStep[] { new SetJob(DefaultVessel.Component, SpecPrograms.UpToNeed(5)) },
                    new RuleStep[] { SpecPrograms.If(new FactHolds(Fact.HasOrderedWork), new RuleStep[] { new TakeOrderedWork(SpecPrograms.All) }) }),
            })),
            SpecPrograms.LoadWhatJobNeeds,
        }),
        (FacilityType.Factory, SpecPrograms.MakesItsParts),
        (FacilityType.Factory, SpecPrograms.AnswersNeeds),
        (FacilityType.Factory, new[]
        {
            SpecPrograms.QueuedWorkFirst,
            new ProgramRule("Modules", new RuleStep[]
            {
                SpecPrograms.If(SpecPrograms.Needed(DefaultVessel.Module), new RuleStep[] { new SetJob(DefaultVessel.Module, SpecPrograms.UpToNeedAmount(3_000)) }),
            }),
            new ProgramRule("Components", new RuleStep[]
            {
                SpecPrograms.If(SpecPrograms.Needed(DefaultVessel.Component), new RuleStep[] { new SetJob(DefaultVessel.Component, SpecPrograms.UpToNeedAmount(1_000)) }),
            }),
            SpecPrograms.LoadWhatJobNeeds,
        }),
        (FacilityType.MatterReactor, FinishingPlayer.TechnicalFirst),
        (FacilityType.MissionDock, SpecPrograms.UnloadBelow80.Rules),
    };

    /// <summary>
    /// One thing a player does with a program: sets one on a facility of its kind, half the time; clones the one a
    /// facility runs; writes one of the seven and runs it; or deletes one, which is refused while it is run.
    /// </summary>
    private string? ChangeAProgram()
    {
        var facilities = State.Vessel.Facilities.Where(f => f.Program is not null).ToList();
        var facility = _random.OneOf(facilities);
        var type = Sums.KindOf(facility).Type;
        var written = State.Programs.Written.ToList();
        switch (_random.Next(6))
        {
            case 0:
                return _vessel.Try(new CloneProgram(facility.Program!.Value, facility.Id));
            case 1:
                var (kind, rules) = _random.OneOf(Written);
                var same = written.Where(p => p.For == kind).ToList();
                if (!_vessel.Do(same.Count < 2
                        ? new AddProgram(kind, $"Mine {State.Clock.Tick}", rules)
                        : new ChangeProgram(_random.OneOf(same).Id, rules), out var fault) || fault is not null)
                {
                    return fault;
                }

                // Written to be run: left for a later move to pick, one factory hardly ever made parts for another.
                var ofKind = facilities.Where(f => Sums.KindOf(f).Type == kind).ToList();
                return _vessel.Try(new SetRoomProgram(_random.OneOf(ofKind).Id, State.Programs.Written.Last(p => p.For == kind).Id));
            case 2:
                return written.Count > 0 ? _vessel.Try(new DeleteProgram(_random.OneOf(written).Id)) : null;
            default:
                var programs = Catalog.Programs.Concat(written).Where(p => p.For == type).ToList();
                return _vessel.Try(new SetRoomProgram(facility.Id, _random.OneOf(programs).Id));
        }
    }

    /// <summary>
    /// An order a player could give: any shipped item, any amount up to 10 full runs of its first recipe (or 1 to 10 of
    /// it when nothing makes it), so most orders end in a run that is not full; and for a frame one bot (<see cref="ARandomBot"/>); to its slot when it is a construction unit some unbuilt slot takes, or
    /// the bulkheads a slot still owes, half the time; and now and then with each job in another room.
    /// </summary>
    private string? PlaceRandomOrder()
    {
        var item = _random.OneOf(Catalog.Items).Id;
        var maker = Catalog.Schematics.All.FirstOrDefault(s => s.Output.Item == item && !s.ByRequestOnly);
        var quantity = _random.Next(1, (maker is null ? 10 : TenRuns(maker)) + 1) * (maker?.Output.Quantity ?? 1_000);
        var request = Catalog.Item(item)!.Bot ? ARandomBot(item) : new OrderRequest(new ItemAmount(item, quantity));

        var slots = State.Vessel.Facilities.Where(f => !f.Built && Sums.KindOf(f).ConstructionUnit == item).ToList();
        if (slots.Count > 0 && _random.Next(2) == 0)
        {
            var slot = _random.OneOf(slots);
            request = new OrderRequest(new ItemAmount(item, 1_000), slot.LocalStorage, slot.Id);
        }

        if (State.Vessel.Preparation is { } preparation && preparation.Material == item && _random.Next(2) == 0)
        {
            var owing = State.Vessel.Facilities.Where(f => Engine.Owed(f.Id) >= 1_000).ToList();
            if (owing.Count > 0)
            {
                var slot = _random.OneOf(owing);
                var pieces = _random.Next(1, (int)(Engine.Owed(slot.Id) / 1_000) + 1);
                request = new OrderRequest(new ItemAmount(item, pieces * 1_000L), slot.LocalStorage, slot.Id);
            }
        }

        _vessel.Place(_random.Next(5) == 0 ? InARandomRoom(request) : request, out var fault);
        return fault;
    }

    /// <summary>
    /// A new bot on a frame: the basic set of some purpose, or one time in four the bare frame, which cannot work and may be
    /// built all the same. Where it fights, a frame that can is built to, and one that takes no weapon as it ever is. Chosen by the bots' own numbers, so what is asked of the factories stays the seed's.
    /// </summary>
    private OrderRequest ARandomBot(ItemId frame)
    {
        var sets = ItFights && Catalog.Purpose(ShippedFight.Fighting)!.BasicSet(frame) is { } fighter
            ? new List<BotBuild> { fighter }
            : Catalog.Purposes.Select(p => p.BasicSet(frame)).OfType<BotBuild>().ToList();
        var build = _botRandom.Next(4) == 0 ? BotBuilds.Empty(Catalog, frame) : _botRandom.OneOf(sets);
        return BotOrder.New(Engine.Snapshot, new BotDesign(build, null));
    }

    /// <summary>A request with its job in a random built room of its kind, or as it was when it has none to move.</summary>
    private OrderRequest InARandomRoom(OrderRequest request)
    {
        var plan = Engine.PlanOrder(request);
        if (plan is not { Refusal: null, Job: { } job })
        {
            return request;
        }

        var type = MaterialLedger.Recipe(Catalog, plan.Work!).RequiredFacilityType;
        var able = Sums.Rooms.Where(f => Sums.KindOf(f).Type == type).ToList();
        return request with { Rooms = new Dictionary<SchematicId, ExecutorId> { [job.Schematic] = _random.OneOf(able).Id } };
    }

    /// <summary>The lots of ten full runs of a recipe on the machine that makes it.</summary>
    private int TenRuns(SchematicDefinition recipe) =>
        10 * (int)Sums.FullRun(State.Vessel.Facilities.First(f => Sums.KindOf(f).Type == recipe.RequiredFacilityType), recipe);

    /// <summary>Orders some of the free Scrap recycled, up to 10 full runs of it, in a reactor the planner picks.</summary>
    private string? RecycleRandomScrap()
    {
        if (Catalog.Scrap is not { } scrap || !Catalog.Schematics.TryGet(RecycleScrap, out var recycle))
        {
            return null;
        }

        var most = (int)Math.Min(TenRuns(recycle), Sums.FreeInHold(scrap) / recycle.Inputs[0].Quantity);
        if (most <= 0)
        {
            return null;
        }

        var pick = _random.Next(1, most + 1);
        _vessel.Place(new OrderRequest(new ItemAmount(recycle.Output.Item, pick * recycle.Output.Quantity), Recipe: RecycleScrap), out var fault);
        return fault;
    }

    /// <summary>What <see cref="RandomPlayResult.BotMoves"/> calls a save made while a refit's order stood at a stage.</summary>
    public static string SavedAt(RefitStage stage) => $"saved {stage}";

    /// <summary>The same of a save made while a trip to a swarm was in a phase, under way or just over.</summary>
    public static string SavedAt(MissionPhase phase) => $"saved fight {phase}";

    /// <summary>Whether a refit's order, or a trip to a swarm, stands at a stage the session has not been saved at, which it now will be.</summary>
    private bool AtAStageNotSaved()
    {
        var fresh = State.Orders.Ranked.Select(o => _vessel.BotWitness.StageOf(Engine, o)).OfType<RefitStage>().Distinct().Select(SavedAt)
            .Concat(State.Missions.Missions.Where(m => Catalog.Stratum(m.Target)!.Field?.Swarm is not null).Select(m => m.Phase).Distinct().Select(SavedAt))
            .Where(stage => !_vessel.BotMoves.ContainsKey(stage)).ToList();
        fresh.ForEach(_vessel.CountBotMove);
        return fresh.Count > 0;
    }
}
