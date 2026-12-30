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
/// <b>After every tick</b> three things are checked, and answered as text so a failure can name its seed,
/// tick and actions: nothing appeared or vanished (<see cref="MaterialLedger"/>, with each command's own
/// change worked out here before the command: an eject's stock, a cancel's scrap); no storage is over
/// full, by its stock and by its stock with every cargo bound for it; and every room on its program
/// that is not working names a cause that is true. A wait is read at the call and kept through the tick,
/// so a cause is false only when it has stayed false for <see cref="FalseCauseTicks"/> ticks running.
/// A fourth is an outcome rather than a derivation: an item a room said nobody was making must not then
/// reach storage from what was already aboard or in hand when it said so (<see cref="NothingSaidMissingArrives"/>).
/// And the roster of bots agrees with every hangar's stock (<see cref="Roster.Fault"/>), and with who left, was made and came
/// home by what moved (<see cref="BotWitness.Follow"/>). And the computer's line was kept (<see cref="CoreWitness.Judge"/>).
/// </para>
/// <para>
/// <b>Then it finishes</b> with only the remedies the design allows ("Why it cannot stall by itself"):
/// release every held order; supply mined material when it is what a room or an order lacks and nobody
/// is making it (a deposit standing in for a mission), or when the reactors would otherwise wait on the
/// extractor for a long while; queue at the top the factory part a room waits for and nobody is making, which is the way out
/// the screen names (never what a reactor makes: that comes by itself); eject something while something waits on full storage, as a person would choose
/// (the raw materials, then Scrap, then goods no order counts on, then any good, never what a waiting
/// room needs); unload a pad with cargo. Where the design's remedies are not enough it uses a named one
/// a player would have to find (a finding of the measurements review): <c>parts (promised)</c>, <c>cycle</c>, <c>prepare</c> and <c>program</c>
/// (a reactor told to make Technical Materials first, when the screen says metal comes before them); an order it could not order again is <c>dropped</c>. Nothing is given up
/// on: an order that still cannot finish is a failure. Every order must finish within <see cref="FinishLimit"/> ticks; one that
/// makes no progress anywhere for <see cref="StallTicks"/> ticks is a stall and is reported at once. In the sessions of
/// <see cref="PlayedOnOptimizedPrograms"/> the player finishes on a better reactor program than the shipped one.
/// </para>
/// <para>
/// Test support. It holds nothing between sessions, so sessions run in parallel.
/// </para>
/// </summary>
internal sealed class RandomPlayer
{
    public const long PlayTicks = 6_000;
    public const long FinishLimit = 200_000;
    public const long StallTicks = 20_000;
    public const int FalseCauseTicks = 3;

    /// <summary>
    /// The sessions whose orders take so much metal, about 680 t of it, that a player would write the reactors a better
    /// program, and this one does (<see cref="OptimizedReactor"/>). On the shipped one they finish too, but past
    /// <see cref="FinishLimit"/>: this player mines only once the Matter Mix is gone, and each time the reactor changes over to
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

    /// <summary>How long after its last order a session may take to bring every bot home, a trip's flight included.</summary>
    private const long HomeLimit = 5_000;

    /// <summary>
    /// How many refusals foreseen at one stage are held to leaving the save as it was, and of all other commands how many go
    /// by for one that is, should it be refused. A save is written before and after, too much for every one.
    /// </summary>
    private const int ForeseenCompared = 2, OneInSo = 25;

    private const long MinedDeposit = 8_000_000;
    private const long EjectPortion = 20_000_000;

    /// <summary>What a person ejects of a counted good at once: five pieces.</summary>
    private const long CountedEjectPortion = 5_000;

    /// <summary>The raw materials, which a trip or the extractor brings back: what a person ejects first.</summary>
    private static readonly ItemId[] RawMaterials = { new("matter_mix"), new("hydrogen"), new("basic_metals") };
    private const int MostReorders = 500;

    /// <summary>More of what reactors make than they make from the extractor's void dust in about fifteen thousand ticks.</summary>
    private const long PassiveBacklogLimit = 1_000_000;

    /// <summary>
    /// How long rooms wait on each other before the player breaks the wait, and how long one is told the reactors
    /// make something else first before the player changes a program: ten game minutes.
    /// </summary>
    private const int CycleTicks = 600;

    /// <summary>How long a slot order's goods may wait unsent for a bare slot before the player prepares its space.</summary>
    private const int UnsendableTicks = 2_000;

    private static readonly SchematicId RecycleScrap = new("recycle_scrap");

    private readonly PlayedVessel _vessel;
    private readonly int _seed;
    private readonly Random _random;

    /// <summary>
    /// The numbers of what the player does with the bots: a stream of its own, so a seed goes on placing the orders its
    /// failure was recorded for.
    /// </summary>
    private readonly Random _botRandom;

    /// <summary>The numbers of the simulations it opens and closes: a stream of its own, for the same reason.</summary>
    private readonly Random _simulationRandom;
    private readonly CoreWitness _cores = new();
    private readonly Dictionary<string, int> _computer = new();
    private readonly Dictionary<string, int> _botMoves = new();

    /// <summary>
    /// Whether the player also sends the bots out and unloads what they bring. Its other launches are a random site from a
    /// random pad, so few that a session seldom has a trip; the orders' gate keeps those few, as its seeds were recorded.
    /// Such a session starts with Launch Pad 1 built, because random orders hardly ever finish a pad, and on the unfinished
    /// vessel with one miner aboard, because few sessions there make a bot that can fly a trip: an order makes one bot, and a
    /// random design may be a bare frame or carry a camera. On the stocked vessel every bot it sends is one the factories built.
    /// </summary>
    private readonly bool _sendsBots;
    private readonly List<string> _actions = new();
    private readonly Dictionary<ExecutorId, int> _falseFor = new();
    private readonly Dictionary<ExecutorId, int> _blockedFor = new();
    private readonly Dictionary<OrderId, int> _starvedFor = new();
    private readonly Dictionary<string, int> _remedies = new();
    private readonly Dictionary<string, HashSet<OrderId>> _remedyOrders = new();
    private readonly HashSet<ItemId> _passive = new();
    private readonly Dictionary<ExecutorId, int> _cycleFor = new();
    private readonly Dictionary<ExecutorId, int> _behindFor = new();
    private readonly Dictionary<OrderId, int> _unsendableFor = new();

    /// <summary>What each order was placed as, so an order cancelled and placed again keeps its recipe and rooms.</summary>
    private readonly Dictionary<OrderId, OrderRequest> _requests = new();

    /// <summary>Orders the player has waited on once for their unmade input to come home (ruling R19, 1), logged once each.</summary>
    private readonly HashSet<OrderId> _waitedOn = new();
    private readonly HashSet<ExecutorId> _optimized = new();
    private int _reorders;
    private long _passiveAt = -1;

    /// <summary>
    /// Every production before the tick, with its lots made by then. The tasks themselves and not their
    /// ids: a reactor's job for a need is forgotten in the tick its last run is made.
    /// </summary>
    private List<(TaskInstance Task, int Made)> _jobsBefore = new();

    /// <summary>The rooms with no batch before the tick and the tasks each had standing, in the order the call asks them.</summary>
    private List<(ExecutorId Room, IReadOnlyList<ProgramTask> Standing)> _askedBefore = new();
    private readonly BotWitness _witness;
    private readonly Dictionary<string, int> _compared = new();
    private int _commands;
    private SimulationEngine _engine;
    private MaterialLedger _ledger;
    private StorageMath _storage;

    private RandomPlayer(PlayedVessel vessel, int seed, bool sendsBots)
    {
        _sendsBots = sendsBots;
        _vessel = vessel;
        _seed = seed;
        _random = new Random(seed);
        _botRandom = new Random(seed + 1_000_000);
        _simulationRandom = new Random(seed + 2_000_000);
        _engine = vessel switch
        {
            PlayedVessel.Stocked => WithFactoryBetaOnEvenSeeds(seed),
            PlayedVessel.TwoBotFactories => WithTwoBotFactories(
                ShippedFight.Peace, Shipped.BasicSet(DefaultVessel.Hauler), Shipped.BasicSet(DefaultVessel.Hauler), Shipped.BasicSet(DefaultVessel.Hauler),
                Shipped.BasicSet(DefaultVessel.Surveyor)),
            PlayedVessel.Fighting => WithTwoBotFactories(
                ShippedFight.Catalog, ShippedFight.Fighter, ShippedFight.Fighter, ShippedFight.Fighter, ShippedFight.Miner),
            PlayedVessel.ShipWreck => WithTwoBotFactories(
                QuickToFind, Shipped.BasicSet("combat", DefaultVessel.Hauler), Shipped.BasicSet("combat", DefaultVessel.Hauler),
                Shipped.BasicSet("combat", DefaultVessel.Surveyor), ShippedFight.Miner),
            _ => SimulationEngine.NewGame(ShippedFight.Peace, Shipped.DefaultVessel.WithHoldStock(new[]
            {
                new ItemAmount(DefaultVessel.BasicMetals, 6_300_000), new ItemAmount(DefaultVessel.Hydrogen, 1_500_000),
            })),
        };
        State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built |= sendsBots;
        if (sendsBots && vessel == PlayedVessel.Unfinished)
        {
            // Two, or a refit keeps the only one from its trips for most of the session.
            Roster.Put(State, Catalog, DefaultVessel.Hangar, DefaultVessel.Hauler, 2);
        }

        _witness = new BotWitness(_engine);
        _ledger = new MaterialLedger(_engine);
        _storage = Collaborators.Over(_engine.Catalog, _engine.State).Storage;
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

    /// <summary>A player over a world a test built, for <see cref="CheckRooms"/>.</summary>
    private RandomPlayer(SimulationEngine engine)
    {
        _vessel = PlayedVessel.Stocked;
        _seed = 0;
        _random = new Random(0);
        _botRandom = new Random(0);
        _simulationRandom = new Random(0);
        _engine = engine;
        _witness = new BotWitness(_engine);
        _ledger = new MaterialLedger(_engine);
        _storage = Collaborators.Over(_engine.Catalog, _engine.State).Storage;
        _jobsBefore = JobsNow();
    }

    /// <summary>What a job takes and makes: the catalog's recipe, or what a bot's parts come to by the ledger's own sum.</summary>
    private SchematicDefinition RecipeOf(TaskInstance job) => MaterialLedger.Recipe(Catalog, job.Job);

    /// <summary>The Scrap a run will leave beside what it makes, which only a refit's does.</summary>
    private long ScrapLeftBy(TaskInstance job) => job.Job is Refit refit && Catalog.Scrap is not null ? MaterialLedger.ScrapOf(Catalog, refit) : 0;

    /// <summary>What a lot puts in its room of an item, a refit's Scrap included.</summary>
    private long MadeByARun(TaskInstance job, ItemId item) =>
        (RecipeOf(job).Output is var output && output.Item == item ? output.Quantity : 0) + (item == Catalog.Scrap ? ScrapLeftBy(job) : 0);

    private List<(TaskInstance Task, int Made)> JobsNow() =>
        State.Tasks.All.Where(t => t.IsJob).Select(t => (t, t.LotsDone)).ToList();

    /// <summary>The jobs that finished runs since before the tick, and the lots they made, those forgotten within it included.</summary>
    private IEnumerable<(TaskInstance Task, int Made)> MadeThisTick()
    {
        var before = _jobsBefore.Select(j => j.Task.Id).ToHashSet();
        return _jobsBefore.Select(j => (j.Task, Made: j.Task.LotsDone - j.Made))
            .Concat(State.Tasks.All.Where(t => t.IsJob && !before.Contains(t.Id)).Select(t => (Task: t, Made: t.LotsDone)))
            .Where(j => j.Made > 0);
    }

    /// <summary>
    /// The room check random play runs every tick, run on a world as a test left it, for
    /// <see cref="FalseCauseTicks"/> ticks without advancing it: what it would fail a session with, or
    /// null. It is how a test shows the check can fail (ruling R17).
    /// </summary>
    internal static string? CheckRooms(SimulationEngine engine)
    {
        var player = new RandomPlayer(engine);
        string? fault = null;
        for (var i = 0; i < FalseCauseTicks && fault is null; i++)
        {
            fault = player.EveryIdleRoomNamesATrueCause();
        }

        return fault;
    }

    /// <summary>The batch check run on a world as a test left it, every batch in it taken as called this tick.</summary>
    internal static string? CheckBatches(SimulationEngine engine)
    {
        var player = new RandomPlayer(engine);
        player._jobsBefore.Clear();
        return player.NoBatchPassesItsSize(new Dictionary<(ExecutorId Room, ItemId Item), long>());
    }

    /// <summary>The batch check run on the next tick of a world a test built, with <paramref name="meddle"/> done between the two.</summary>
    internal static string? CheckBatchesOfATick(SimulationEngine engine, Action? meddle = null)
    {
        var player = new RandomPlayer(engine);
        player._askedBefore = player.RoomsAsked();
        var asked = player.NeedsNow();
        engine.Advance(1);
        meddle?.Invoke();
        return player.NoBatchPassesItsSize(asked);
    }

    /// <summary>The finishing part on a world a test built: what it would fail a session with, or null once every order has finished.</summary>
    internal static string? FinishOrders(SimulationEngine engine) => new RandomPlayer(engine).Finish();

    private ContentCatalog Catalog => _engine.Catalog;

    private WorldState State => _engine.State;

    private bool IsOptimized => PlayedOnOptimizedPrograms.Contains((_vessel, _seed));

    private StorageId Hold => State.Vessel.Hold;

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
                    SaveAndLoad();
                }

                if (State.Clock.Tick >= nextAction)
                {
                    if (Act() is { } refusalFault)
                    {
                        return Failed(refusalFault);
                    }

                    nextAction = State.Clock.Tick + _random.Next(1, 61);
                }

                if (State.Clock.Tick >= nextBotAction)
                {
                    if (ActOnABot() is { } botFault)
                    {
                        return Failed(botFault);
                    }

                    nextBotAction = State.Clock.Tick + _botRandom.Next(1, 61);
                }

                if (State.Clock.Tick >= nextSimulation)
                {
                    if (OpenOrCloseASimulation() is { } simulationFault)
                    {
                        return Failed(simulationFault);
                    }

                    nextSimulation = State.Clock.Tick + _simulationRandom.Next(1, SimulationTicks + 1);
                }

                if (_sendsBots && TryWhatPasses() is { } passed)
                {
                    return Failed(passed);
                }

                if (Tick() is { } fault)
                {
                    return Failed(fault);
                }
            }

            var played = WorldSave.Write(Catalog, State);
            if (State.Vessel.Computer is { SimulationOpen: true } && (!Do(new CloseSimulation(), out var unclosed) || unclosed is not null))
            {
                return Failed(unclosed ?? "the open simulation would not close");
            }

            var left = (finish ? Finish() : null) ?? (_sendsBots ? BringTheBotsHome() : null);
            return left is not null
                ? Failed(left) with { PlayedSave = played }
                : new RandomPlayResult(null, played, State.Clock.Tick, _remedies, _actions)
                {
                    RemedyOrders = RemedyOrderCounts(),
                    BotMoves = _botMoves,
                    Bots = (_witness.Ever, State.Bots.Bots.Count(b => b.Hangar is not null), _witness.Lost),
                    Parts = _witness.Parts,
                    Computer = new Dictionary<string, int>(_computer) { ["waited"] = _cores.Waited.Any, ["several"] = _cores.Waited.Several },
                };
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return Failed($"threw {ex}");
        }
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
        if (Do(new AddProgram(FacilityType.Factory, name, rules), out var fault) && fault is null)
        {
            Do(new SetRoomProgram(DefaultVessel.FactoryA, State.Programs.Written[^1].Id), out fault);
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
        var accepted = Do(command, out var fault);
        var came = accepted ? command is OpenSimulation ? "opened" : "closed" : command is OpenSimulation && !open ? "refused" : null;
        if (came is not null)
        {
            _computer[came] = _computer.GetValueOrDefault(came) + 1;
        }

        return fault;
    }

    private RandomPlayResult Failed(string fault)
    {
        var text = new StringBuilder();
        text.AppendLine($"{_vessel} seed {_seed}, tick {State.Clock.Tick}: {fault}");
        text.AppendLine(Describe());
        text.AppendLine("actions:");
        foreach (var action in _actions)
        {
            text.AppendLine("  " + action);
        }

        return new RandomPlayResult(text.ToString(), null, State.Clock.Tick, _remedies, _actions) { RemedyOrders = RemedyOrderCounts() };
    }

    // ------------------------------------------------------------------------------------------------
    // One tick and its checks.
    // ------------------------------------------------------------------------------------------------

    private string? Tick()
    {
        _jobsBefore = JobsNow();
        _askedBefore = RoomsAsked();
        var hauls = HaulsNow();
        var asked = NeedsNow();
        _cores.Look(_engine);
        var home = _witness.CameHome;
        var fault = _ledger.StepAndCheck() ?? _witness.Follow(_engine, MadeThisTick().Select(j => j.Task)) ?? NoStorageIsOverFull()
            ?? EveryIdleRoomNamesATrueCause() ?? NothingSaidMissingArrives(hauls) ?? NoBatchPassesItsSize(asked) ?? Roster.Fault(_engine)
            ?? _cores.Judge(_engine);
        for (; home < _witness.CameHome; home++)
        {
            CountBotMove("home from a refit");
        }

        return fault;
    }

    /// <summary>What each empty room's <c>min(need, n)</c> lines would read before a tick, by room and product.</summary>
    private Dictionary<(ExecutorId Room, ItemId Item), long> NeedsNow()
    {
        var needs = new Dictionary<(ExecutorId, ItemId), long>();
        foreach (var room in State.Vessel.Facilities.Where(f => f.Built && IsRoom(f) && f.Batch is null))
        {
            foreach (var set in ProgramPath.All(ProgramOf(room).Rules).Select(s => s.Step).OfType<SetJob>())
            {
                needs[(room.Id, set.Product)] = StillToMake(set.Product, room.Id);
            }
        }

        return needs;
    }

    /// <summary>
    /// Reactors and then factories; of each, those with queued work by their orders' rank and then the rest, equals in
    /// declaration order.
    /// </summary>
    private List<(ExecutorId Room, IReadOnlyList<ProgramTask> Standing)> RoomsAsked()
    {
        var orders = State.Orders.Ranked.Where(o => !o.Held).ToList();
        return State.Vessel.Facilities
            .Where(f => f.Built && IsRoom(f) && f.Batch is null)
            .OrderBy(f => Catalog.Facility(f.Archetype)!.Type == FacilityType.Factory)
            .ThenBy(f => orders.FindIndex(o => o.Jobs.Any(j => State.Tasks.Task(j) is { IsFinished: false } job && job.ExecutorId == f.Id)) is >= 0 and var rank
                ? rank
                : int.MaxValue)
            .Select(f => (f.Id, (IReadOnlyList<ProgramTask>)f.Standing.ToList()))
            .ToList();
    }

    /// <summary>
    /// What the rooms asked after this one did to the need of an item in the tick, which it could not know: the tasks
    /// their programs no longer make, less the ones they make now and what those they loaded took, and what is coming
    /// that was not. A load for an order leaves the need as it was, taking from storage what the order no longer asks for.
    /// </summary>
    private long EndedByRoomsAskedAfter(ExecutorId room, ItemId item)
    {
        long Takes(SchematicDefinition recipe, int batches) =>
            batches * recipe.Inputs.Where(i => i.Item == item).Sum(i => i.Quantity);

        long Makes(SchematicDefinition recipe, int batches) => recipe.Output.Item == item ? batches * recipe.Output.Quantity : 0;

        long Net(ProgramTask task) => Catalog.Schematics.Get(task.Recipe) is var recipe ? Takes(recipe, task.Lots) - Makes(recipe, task.Lots) : 0;

        var ended = 0L;
        foreach (var (id, waited) in _askedBefore.SkipWhile(a => a.Room != room).Skip(1))
        {
            var later = State.Vessel.Facilities.Single(f => f.Id == id);
            ended += waited.Sum(Net);
            ended -= later.Standing.Sum(Net);
            if (later.Batch is { } batch)
            {
                var recipe = RecipeOf(State.Tasks.Task(batch.Job)!);
                var order = State.Orders.Owning(batch.Job);
                ended -= order is null ? Takes(recipe, batch.Lots) : 0;
                ended += SentElsewhere(order, item) ? 0 : Makes(recipe, batch.Lots);
            }
        }

        return ended;
    }

    /// <summary>
    /// A batch called this tick is no more than its line says, and for <c>min(need, n)</c> never
    /// more than the need takes, rounded up to a lot. The need is the largest of three: what it was before the tick;
    /// what it would be after it without this batch, since rooms asked earlier in the tick may ask for more; and that
    /// again as it was when this room was asked, since one asked later may load for part of what it waited for and wait
    /// no more (issue #119). And the task a program's batch was loaded for is gone whole, however little the load brought.
    /// </summary>
    private string? NoBatchPassesItsSize(Dictionary<(ExecutorId Room, ItemId Item), long> before)
    {
        foreach (var room in State.Vessel.Facilities)
        {
            if (room.Batch is not { } batch)
            {
                continue;
            }

            if (State.Orders.Owning(batch.Job) is not null || _jobsBefore.Any(j => j.Task.Id == batch.Job))
            {
                continue;
            }

            var recipe = ((Produce)State.Tasks.Task(batch.Job)!.Job).Schematic;
            if (room.Standing.Any(t => t.Recipe == recipe))
            {
                return $"{room.Id} has a batch and the task it was loaded for still standing";
            }

            var made = Catalog.Schematics.Get(recipe);
            var output = made.Output;
            var lines = ProgramPath.All(ProgramOf(room).Rules).Select(s => s.Step).OfType<SetJob>().Where(j => j.Product == output.Item).ToList();
            if (lines.Count == 0 || batch.Lots > lines.Max(l => Most(room, l.Size, made)))
            {
                return $"{room.Id} called {batch.Lots} lots of {output.Item}, which no line of its program asks for";
            }

            var need = Math.Max(
                before.GetValueOrDefault((room.Id, output.Item)),
                AskedLessWhatThereIs(output.Item, room.Id) + batch.Lots * output.Quantity + Math.Max(0, EndedByRoomsAskedAfter(room.Id, output.Item)));
            if (lines.All(l => l.Size.Kind == SizeKind.UpToNeed) && (batch.Lots - 1) * output.Quantity >= need)
            {
                return $"{room.Id} called {batch.Lots} lots of {output.Item} for a need of {need}";
            }
        }

        return null;
    }

    // ------------------------------------------------------------------------------------------------
    // The outcome check for "nobody is making it" (Task 12, E).
    // ------------------------------------------------------------------------------------------------

    /// <summary>
    /// What a room said nobody was making, and when: an item a room read as missing with no help
    /// coming (<c>NOBODY IS MAKING IT</c>, or <c>MINING ONLY</c>), and, from that tick, how much of it has
    /// landed in storage and how much could have landed there without having been aboard or in hand
    /// then: made by a run that was not in hand then. <c>InHand</c> is the lots of the run each task had in hand when
    /// it was said, which may finish once without counting.
    /// </summary>
    private sealed class Said
    {
        public required ExecutorId Room { get; init; }

        public required long Tick { get; init; }

        public required Dictionary<TaskId, int> InHand { get; init; }

        public long Arrived { get; set; }

        public long Supplied { get; set; }
    }

    /// <summary>One haul as it stood before a tick: what it carries, from where to where, and how much it had loaded and landed.</summary>
    private readonly record struct HaulBefore(Transfer Transfer, long Loaded, long Moved);

    private readonly Dictionary<ItemId, Said> _said = new();

    /// <summary>The unfinished hauls before a tick, or null when no room has said anything the check follows.</summary>
    private Dictionary<TaskId, HaulBefore>? HaulsNow() =>
        _said.Count == 0
            ? null
            : State.Tasks.All.Where(t => t.IsTransfer && !t.IsFinished)
                .ToDictionary(t => t.Id, t => new HaulBefore(t.Transfer, t.LoadedQuantity, t.MovedQuantity));

    /// <summary>
    /// The outcome check (Task 12, E), which watches what happens rather than working out what should:
    /// when a room says nobody is making an item, and more of it then lands in storage than was made
    /// since, with no move between that changes where cargo already aboard ends up, the rest came from
    /// what was already aboard or in hand when the room said so, and the room's words were false. The
    /// help-coming derivation in <see cref="FalseCause"/> is held to the kernel's own list of what is on
    /// its way; this is held to what arrives, so a way home neither list knows (a call cut short, before
    /// Task 12's C) still fails a session.
    /// <para>
    /// What leaves storage after the room spoke is not counted (fix round 1, item 4): it was not aboard
    /// then, but with no move between nothing loaded after can come home, since a call loads only kits
    /// its batch will use and a delivery goes to a slot, and counted it hid a return of what was aboard
    /// (a second call of the same job loading beside the first's cargo coming home, item 2). What was
    /// said is forgotten only at a hold, a cancel or an unloading, which send cargo already aboard home,
    /// and at a supply, which puts goods in storage by hand (ruling R30); a save and load keeps it, task
    /// ids and all, and so does any other move.
    /// </para>
    /// </summary>
    private string? NothingSaidMissingArrives(Dictionary<TaskId, HaulBefore>? before)
    {
        if (before is not null)
        {
            // A pad's program unloads with no move by the player, and its cargo was in no hand when a room spoke.
            foreach (var unload in Hauls(HaulPurpose.Unload).Where(h => !before.ContainsKey(h.Id)).ToList())
            {
                _said.Remove(unload.Transfer.Item);
            }

            foreach (var (item, said) in _said)
            {
                foreach (var (id, was) in before)
                {
                    if (was.Transfer.Item == item && was.Transfer.To == Hold)
                    {
                        var moved = State.Tasks.Task(id)?.MovedQuantity ?? was.Transfer.Quantity ?? was.Moved;
                        said.Arrived += moved - was.Moved;
                    }
                }

                foreach (var (task, lots) in MadeThisTick())
                {
                    if (MadeByARun(task, item) is > 0 and var each)
                    {
                        said.Supplied += (lots - (said.InHand.Remove(task.Id, out var held) ? held : 0)) * each;
                    }
                }

                if (said.Arrived > said.Supplied)
                {
                    return $"{said.Room} said at tick {said.Tick} that nobody was making {item}, and {said.Arrived - said.Supplied} of it "
                        + "has since reached storage from what was already aboard or in hand then, with no move by the player between";
                }
            }
        }

        foreach (var room in State.Vessel.Facilities)
        {
            if (room.Built && IsRoom(room) && room is { Wait: RoomWait.MissingMaterial, SomebodyIsMakingIt: false, Missing: { } missing }
                && !_said.ContainsKey(missing.Item))
            {
                _said[missing.Item] = new Said
                {
                    Room = room.Id,
                    Tick = State.Clock.Tick,
                    InHand = State.Tasks.All
                        .Where(t => t.IsJob && (t.RunActive || t.RunAwaitingDeposit) && MadeByARun(t, missing.Item) > 0)
                        .ToDictionary(t => t.Id, t => t.RunLots),
                };
            }
        }

        return null;
    }

    /// <summary>
    /// The outcome check run on a world as a test left it, for <paramref name="ticks"/> ticks with no
    /// move between: what it would fail a session with, or null. It is how a test shows the check can
    /// fail (ruling R17).
    /// </summary>
    internal static string? WatchArrivals(SimulationEngine engine, long ticks)
    {
        var player = new RandomPlayer(engine);
        var fault = player.NothingSaidMissingArrives(null);
        for (var i = 0L; i < ticks && fault is null; i++)
        {
            player._jobsBefore = player.JobsNow();
            var hauls = player.HaulsNow();
            fault = player._ledger.StepAndCheck() ?? player.NothingSaidMissingArrives(hauls);
        }

        return fault;
    }

    /// <summary>Every storage's stock fits it, and so does its stock with every cargo bound for it.</summary>
    private string? NoStorageIsOverFull()
    {
        var aboard = new Dictionary<(StorageId, ItemId), long>();
        foreach (var line in State.Vessel.Transports)
        {
            foreach (var slot in line.Belt)
            {
                if (slot is not null)
                {
                    aboard[(line.To, slot.Item)] = aboard.GetValueOrDefault((line.To, slot.Item)) + slot.Quantity;
                }
            }
        }

        foreach (var storage in State.Vessel.Storages)
        {
            long held = 0, booked = 0;
            foreach (var stored in storage.Stock)
            {
                if (stored.Amount > _storage.CapacityOf(storage.Id, stored.Item) && stored.Amount > 0)
                {
                    return $"{storage.Id} holds {stored.Amount} of {stored.Item}, past its capacity {_storage.CapacityOf(storage.Id, stored.Item)}";
                }

                held += Volume(storage.Id, stored.Item, stored.Amount);
                booked += Volume(storage.Id, stored.Item, stored.Amount + aboard.GetValueOrDefault((storage.Id, stored.Item)));
                aboard.Remove((storage.Id, stored.Item));
            }

            foreach (var ((to, item), quantity) in aboard)
            {
                if (to == storage.Id)
                {
                    booked += Volume(to, item, quantity);
                }
            }

            if (held > StorageArchetype.FullVolume)
            {
                return $"{storage.Id} is over full: {held} of {StorageArchetype.FullVolume}";
            }

            if (booked > StorageArchetype.FullVolume)
            {
                return $"{storage.Id} is over full with its cargo aboard counted: {booked} of {StorageArchetype.FullVolume}";
            }
        }

        return null;
    }

    private long Volume(StorageId storage, ItemId item, long amount)
    {
        var capacity = _storage.CapacityOf(storage, item);
        return amount <= 0 || capacity <= 0 ? 0 : amount * StorageArchetype.FullVolume / capacity;
    }

    /// <summary>
    /// Every built room on its program reads <see cref="RoomWait.None"/> only when it worked this tick,
    /// and otherwise a cause that is true of the world, checked here from the world and not from the
    /// kernel's own reasons. A false cause is a fault once it has lasted <see cref="FalseCauseTicks"/>.
    /// </summary>
    private string? EveryIdleRoomNamesATrueCause()
    {
        if (State.Orders.All.Count == 0)
        {
            return null;
        }

        var firsts = WorkOrdered();
        foreach (var room in State.Vessel.Facilities)
        {
            if (!room.Built || !IsRoom(room))
            {
                continue;
            }

            var why = FalseCause(room, firsts);
            if (why is null)
            {
                _falseFor.Remove(room.Id);
                continue;
            }

            var ticks = _falseFor.GetValueOrDefault(room.Id) + 1;
            _falseFor[room.Id] = ticks;
            if (room.Wait == RoomWait.None || ticks >= FalseCauseTicks)
            {
                return $"{room.Id} reads {room.Wait}{(room.Missing is { } m ? $" ({m.Item} {m.Quantity}, somebody making it: {room.SomebodyIsMakingIt})" : "")} but {why}"
                    + (room.Wait == RoomWait.None ? "" : $", for {ticks} ticks running");
            }
        }

        return null;
    }

    /// <summary>Why a room's wait is not true of the world, or null when it is.</summary>
    private string? FalseCause(FacilityInstance room, Dictionary<ExecutorId, OrderedWork> firsts)
    {
        var buffer = room.LocalStorage;
        var current = room.Current is { } id ? State.Tasks.Task(id) : null;
        switch (room.Wait)
        {
            case RoomWait.None:
                var worked = current is { RunActive: true }
                    || MadeThisTick().Any(j => j.Task.ExecutorId == room.Id);
                return worked ? null : "it neither works a run nor finished one this tick";

            case RoomWait.NoOrders or RoomWait.NothingNeeded or RoomWait.OrdersHeld:
                if (room.Batch is not null || room.PendingScrap > 0)
                {
                    return "it has a batch or scrap in hand";
                }

                if (GoodsCannotGoHome(room))
                {
                    return "goods leaving it cannot go home for want of room, which rooms say as STORAGE FULL (spec)";
                }

                if (room.Wait != RoomWait.OrdersHeld && room.Wait == RoomWait.NothingNeeded != IsReactor(room))
                {
                    return "a reactor works from what is needed and says NOTHING NEEDED, and only a reactor does";
                }

                if (JobOf(room) is { } toDo)
                {
                    return $"its program comes to a job: {StillToMake(toDo.Item, room.Id)} of {toDo.Item} is still to be made";
                }

                if (firsts.GetValueOrDefault(room.Id).Job is not null && !TakesOrders(room))
                {
                    return "orders have work for it and its program takes none";
                }

                return firsts.GetValueOrDefault(room.Id).OnlyHeld == (room.Wait == RoomWait.OrdersHeld) ? null : "its orders are held, or are not";

            case RoomWait.NoOrderedWorkRule:
                return JobOf(room) is null && firsts.GetValueOrDefault(room.Id).Job is not null && !TakesOrders(room)
                    ? null : "it has no queued work, or a line for it, or another job";

            case RoomWait.NoLoadRule:
                return CycleOf(room) is { Job: not null, Load: null, Unmet.Count: 0 } ? null : "it has no job, or a rule loads it";

            case RoomWait.SourceNotNamed:
                return JobOf(room) is { Ordered: null } several && Recipes(room, several.Item).Count() > 1 ? null : "it has no job, or one made one way";

            case RoomWait.RecipeLocked:
                return ReadingOf(room).Recipe is { } recipe && !State.Progress.UnlockedSchematics.Contains(recipe)
                    ? null
                    : "the recipe it names is unlocked, or it names none";

            case RoomWait.MissingMaterial:
                if (room.Missing is not { } missing)
                {
                    return "it names nothing missing";
                }

                if (room.Batch is not null)
                {
                    return "it has a batch in hand";
                }

                return FalseMissing(room, missing);

            case RoomWait.WaitingForDelivery:
                if (room.Batch is not { } batch)
                {
                    return "it has no batch";
                }

                return Hauls(HaulPurpose.Call).Any(h => h.ForJob == batch.Job && h.Transfer.To == buffer && h.MovedQuantity < h.Transfer.Quantity)
                    ? null
                    : "nothing its batch called is on its way";

            case RoomWait.ChangingOver:
                return room is { SwitchOverRemaining: > 0, Batch: not null } ? null : "no batch waits for a changeover";

            case RoomWait.StorageFull:
                return current is { RunAwaitingDeposit: true } || GoodsCannotGoHome(room) ? null : "every good leaving it has room at home";

            case RoomWait.GoodsLeaving:
                return room.PendingScrap > 0 || Hauls(HaulPurpose.Return).Any(h => h.Transfer.From == buffer)
                    ? null
                    : "nothing is leaving it";

            case RoomWait.NoPower:
                return null;

            case RoomWait.NoCores:
                return CoreWitness.FalseWait(_engine, room);

            default:
                return $"{room.Wait} is not a wait random play knows";
        }
    }

    /// <summary>An item in the room on its way home (a return not yet loaded) whose home has no room a haul could load into.</summary>
    private bool GoodsCannotGoHome(FacilityInstance room)
    {
        foreach (var stored in State.Vessel.Storages.First(s => s.Id == room.LocalStorage).Stock)
        {
            var leaving = Hauls(HaulPurpose.Return)
                .Where(h => h.Transfer.From == room.LocalStorage && h.Transfer.Item == stored.Item)
                .Sum(h => (h.Transfer.Quantity ?? 0) - h.LoadedQuantity);
            if (stored.Amount > 0 && leaving > 0 && _storage.RoomForHaul(HomeOf(stored.Item), stored.Item) == 0)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Whether some of an item is already made and will reach storage by itself (finding 8's fix, spec
    /// Decision 6's "help is coming"), worked out here from the world: Scrap waiting in a room, a return or
    /// unloading to storage not fully landed, a room's run in hand or waiting to be put down, the Scrap a refit will leave once
    /// its bot was seen to go, cargo aboard a call that its room will send home as it lands (<see cref="WillSendHome"/>), or goods
    /// in a room that it will send home at the end of the tick, before any return carries them
    /// (<see cref="SendsHomeNow"/>, fix round 3).
    /// With <see cref="SomebodyMakes"/> it is what the room check holds a room's reading to; the remedies
    /// still read <see cref="SomebodyMakes"/> alone, as before.
    /// </summary>
    private bool OnItsWayToStorage(ItemId item) =>
        (item == Catalog.Scrap && State.Vessel.Facilities.Any(f => f.PendingScrap > 0))
        || State.Tasks.All.Any(t => !t.IsFinished
            && (((t.Purpose == HaulPurpose.Return || t.Purpose == HaulPurpose.Unload)
                 && t.Transfer.Item == item && t.Transfer.To == Hold && t.MovedQuantity < (t.Transfer.Quantity ?? 0))
                || (t.IsJob && (t.RunActive || t.RunAwaitingDeposit) && t.Lots is not null && MadeByARun(t, item) > 0)
                || (t is { IsJob: true, Job: Refit { Bot: var bot } } && _witness.IsAwayAtAFactory(bot) && item == Catalog.Scrap && ScrapLeftBy(t) > 0)
                || (t.Purpose == HaulPurpose.Call && t.Transfer.Item == item && t.LoadedQuantity > t.MovedQuantity
                    && WillSendHome(t))))
        || State.Vessel.Facilities.Any(f => f.Built && IsRoom(f) && SendsHomeNow(f, item));

    /// <summary>
    /// Whether a room holds some of an item, not already leaving, beyond what everything bound for it and
    /// its batch's kits not started leave it needing, with a built line home to storage (fix round 3),
    /// worked out here from the room: what it will send home at the end of the tick, which no return
    /// carries yet when the rooms are read at the call or after a command.
    /// </summary>
    private bool SendsHomeNow(FacilityInstance room, ItemId item) => WillGoHome(room, item, landed: true) > 0;

    /// <summary>
    /// How much of an item a room will send home, of what is in it and what is still to land there, or
    /// none when nothing in it is (<paramref name="landed"/>).
    /// </summary>
    private long WillGoHome(FacilityInstance room, ItemId item, bool landed)
    {
        var buffer = room.LocalStorage;
        var stored = State.Vessel.Storages.First(s => s.Id == buffer).Stock.FirstOrDefault(s => s.Item == item)?.Amount ?? 0;
        var leaving = Hauls(HaulPurpose.Return).Where(h => h.Transfer.From == buffer && h.Transfer.Item == item)
            .Sum(h => (h.Transfer.Quantity ?? 0) - h.LoadedQuantity);
        var here = stored - leaving;
        if ((landed && here <= 0) || HomeOf(item) != Hold || !State.Vessel.Transports.Any(l => l.Built && l.From == buffer && l.To == Hold))
        {
            return 0;
        }

        var bound = State.Tasks.All
            .Where(t => !t.IsFinished && t.Purpose is HaulPurpose.Call or HaulPurpose.Delivery
                && t.Transfer.To == buffer && t.Transfer.Item == item)
            .Sum(t => (t.Transfer.Quantity ?? 0) - t.MovedQuantity);
        var willTake = 0L;
        if (room.Batch is { } batch && State.Tasks.Task(batch.Job) is { } job)
        {
            var perLot = RecipeOf(job).Inputs.Where(i => i.Item == item).Sum(i => i.Quantity);
            willTake = (batch.Lots - batch.StartedLots) * perLot;
        }

        return Math.Max(0, here + bound - willTake);
    }

    /// <summary>
    /// Whether a call's room will send some of its cargo home as it lands (Task 12, C; fix round 1,
    /// item 2), worked out here from the room: everything bound for the room that has yet to land, set
    /// against what its batch will still take, the kits it has not started, each a run of the batch's
    /// recipe. Bound for it beyond that is more than the room will use, and a room keeps nothing it will
    /// not use. Asking why the call was cut instead (no batch, a batch for another job, no kit left) missed
    /// a hold, a release and the same job called again.
    /// </summary>
    private bool WillSendHome(TaskInstance call)
    {
        var room = State.Vessel.Facilities.FirstOrDefault(f => f.LocalStorage == call.Transfer.To);
        if (room is null)
        {
            return false;
        }

        var item = call.Transfer.Item;
        var bound = State.Tasks.All
            .Where(t => !t.IsFinished && t.Purpose is HaulPurpose.Call or HaulPurpose.Delivery
                && t.Transfer.To == room.LocalStorage && t.Transfer.Item == item)
            .Sum(t => (t.Transfer.Quantity ?? 0) - t.MovedQuantity);
        var willTake = 0L;
        if (room.Batch is { } batch && State.Tasks.Task(batch.Job) is { } job)
        {
            var perLot = RecipeOf(job).Inputs.Where(i => i.Item == item).Sum(i => i.Quantity);
            willTake = (batch.Lots - batch.StartedLots) * perLot;
        }

        return bound > willTake;
    }

    // ------------------------------------------------------------------------------------------------
    // What programs come to, worked out here from the orders, the storage and the program's own rules, and
    // never from the kernel's sum (Needs) or its call (RoomCall), which these checks are there to hold.
    // ------------------------------------------------------------------------------------------------

    /// <summary>
    /// A job a room's program comes to: what it makes, how much its line says with the need it read, the order's job when it
    /// is one, and the recipe when there is no choice of one.
    /// </summary>
    private sealed record Comes(ItemId Item, JobSize Size, long Need, TaskInstance? Ordered, SchematicDefinition? Recipe);

    /// <summary>The most lots a machine makes of a recipe in a run, by this player's own sum.</summary>
    private long FullRun(FacilityInstance room, SchematicDefinition recipe) =>
        Math.Max(1, Catalog.Facility(room.Archetype)!.Run!.Value.Energy / Math.Max(1, recipe.Energy.Value));

    /// <summary>The lots a line's number comes to.</summary>
    private long Most(FacilityInstance room, JobSize size, SchematicDefinition recipe) =>
        size.Unit == SizeUnit.FullRuns ? size.Number * FullRun(room, recipe) : LotsOf(size.Number, recipe);

    private static long LotsOf(long amount, SchematicDefinition recipe) => (amount + recipe.Output.Quantity - 1) / recipe.Output.Quantity;

    /// <summary>The lots a job is for by one recipe: what its line says, what is needed, and what is left of the order's.</summary>
    private long Wanted(FacilityInstance room, Comes job, SchematicDefinition recipe)
    {
        var lots = job.Size.Kind == SizeKind.All ? long.MaxValue : Most(room, job.Size, recipe);
        lots = job.Size.Kind == SizeKind.UpToNeed ? Math.Min(lots, LotsOf(job.Need, recipe)) : lots;
        return job.Ordered is { } ordered ? Math.Min(lots, ordered.Lots!.Value - ordered.LotsDone) : lots;
    }

    /// <summary>A task asking for material: an order's job at the lots nothing has been called for, or one a program made.</summary>
    private sealed record Ask(ExecutorId Room, SchematicDefinition Recipe, long Lots, TaskInstance? Job)
    {
        public long Of(ItemId item) => Lots * Recipe.Inputs.Where(i => i.Item == item).Sum(i => i.Quantity);
    }

    /// <summary>The unfinished jobs of the orders, down the ranking, held orders' among them.</summary>
    private IEnumerable<(Order Order, TaskInstance Job)> OpenJobs() =>
        from order in State.Orders.Ranked
        from id in order.Jobs
        let job = State.Tasks.Task(id)
        where job is { IsFinished: false }
        select (order, job);

    /// <summary>The ordered job a room is on and its order, or neither when it has none that is not held, and whether it has held ones only.</summary>
    private readonly record struct OrderedWork(TaskInstance? Job, Order? Order, bool OnlyHeld);

    /// <summary>
    /// What the orders have for each room that they have anything for: the first job of its own down the ranking, a held order passed over (room
    /// programs spec, Decision 2). Taken from the ranking here, and never from the kernel's list of it (<c>RoomList</c>), or a room on the wrong
    /// job would be judged by the same wrong job.
    /// </summary>
    private Dictionary<ExecutorId, OrderedWork> WorkOrdered() =>
        OpenJobs().GroupBy(open => open.Job.ExecutorId).ToDictionary(room => room.Key, room =>
        {
            var free = room.Where(open => !open.Order.Held).ToList();
            return free.Count > 0 ? new OrderedWork(free[0].Job, free[0].Order, false) : new OrderedWork(null, null, true);
        });

    /// <summary>The orders' jobs that ask for material, top first; a held order asks for nothing.</summary>
    private IEnumerable<Ask> AskedByOrders()
    {
        foreach (var (_, job) in OpenJobs().Where(open => !open.Order.Held))
        {
            var batch = State.Vessel.Facilities.FirstOrDefault(f => f.Batch?.Job == job.Id)?.Batch;
            var called = (batch is null ? 0 : batch.Lots - batch.StartedLots) + (job.RunActive || job.RunAwaitingDeposit ? job.RunLots : 0);
            var lots = job.Lots!.Value - job.LotsDone - called;
            if (lots > 0)
            {
                yield return new Ask(job.ExecutorId, RecipeOf(job), lots, job);
            }
        }
    }

    /// <summary>The tasks programs made that have not begun, with <paramref name="its"/> for what one room's cycle has made so far.</summary>
    private IEnumerable<Ask> AskedByPrograms(ExecutorId? cycling = null, IReadOnlyList<ProgramTask>? its = null) =>
        State.Vessel.Facilities.Where(f => f.Built).SelectMany(f => (its is not null && f.Id == cycling ? its : f.Standing)
            .Select(t => new Ask(f.Id, Catalog.Schematics.Get(t.Recipe), t.Lots, null)));

    /// <summary>
    /// Storage's free stock dealt out from the top order down (tasks book their material spec, Decision 2), a program's task
    /// just before the first task that is short of what it makes, and the rest of them last. Answers what each was given.
    /// </summary>
    private List<(Ask Ask, Dictionary<ItemId, long> Given)> Deal(ExecutorId cycling, IReadOnlyList<ProgramTask> its)
    {
        var left = Catalog.Items.ToDictionary(i => i.Id, i => FreeInHold(i.Id));
        var parts = AskedByPrograms(cycling, its).ToList();
        var dealt = new List<(Ask, Dictionary<ItemId, long>)>();
        foreach (var ask in AskedByOrders().ToList())
        {
            Give(ask);
        }

        while (parts.Count > 0)
        {
            Give(Next(0));
        }

        return dealt;

        Ask Next(int at)
        {
            var part = parts[at];
            parts.RemoveAt(at);
            return part;
        }

        void Give(Ask ask)
        {
            while (ask.Recipe.Inputs.Where(i => ask.Of(i.Item) > left[i.Item])
                       .Select(i => parts.FindIndex(p => p.Recipe.Output.Item == i.Item)).Where(at => at >= 0).ToList() is { Count: > 0 } first)
            {
                Give(Next(first[0]));
            }

            var given = new Dictionary<ItemId, long>();
            foreach (var input in ask.Recipe.Inputs)
            {
                given[input.Item] = Math.Min(ask.Of(input.Item), left[input.Item]);
                left[input.Item] -= given[input.Item];
            }

            dealt.Add((ask, given));
        }
    }

    /// <summary>
    /// A room's cycle by this player's own sums: each job line reached sets the job, nothing included, and the last load
    /// line reached is the load (named rules spec, Decision 3), written here again rather than read off the kernel.
    /// </summary>
    private sealed class Eyes(RandomPlayer player, FacilityInstance room, TaskInstance? ordered) : IProgramCycle
    {
        private readonly List<ProgramTask> _made = new();

        public Comes? Job { get; private set; }

        public LoadJob? Load { get; private set; }

        /// <summary>What was set aside for the job's own task, or null when it has none: a product made several ways is no task yet.</summary>
        private (Ask Ask, Dictionary<ItemId, long> Given)? Own => Job is not { Recipe: { } recipe } job ? null
            : player.Deal(room.Id, _made)
                .Where(d => job.Ordered is { } mine ? d.Ask.Job == mine : d.Ask.Job is null && d.Ask.Room == room.Id && d.Ask.Recipe.Id == recipe.Id)
                .Select(d => ((Ask, Dictionary<ItemId, long>)?)d).FirstOrDefault();

        public void Do(RuleStep action)
        {
            switch (action)
            {
                case TakeOrderedWork take:
                    Job = ordered is null ? null : new Comes(player.RecipeOf(ordered).Output.Item, take.Size, 0, ordered, player.RecipeOf(ordered));
                    break;
                case SetJob set:
                    var need = Need(set.Product);
                    if (set.Size.Kind == SizeKind.UpToNeed && need <= 0)
                    {
                        Job = null;
                        break;
                    }

                    var ways = player.Recipes(room, set.Product).Where(r => !r.ByRequestOnly).ToList();
                    Job = new Comes(set.Product, set.Size, need, null, ways.Count == 1 ? ways[0] : null);
                    if (Job.Recipe is { } recipe)
                    {
                        // One task a recipe, resized where it stands by a second line for the same product.
                        var at = _made.FindIndex(t => t.Recipe == recipe.Id);
                        _made.Insert(at < 0 ? _made.Count : at, new ProgramTask(recipe.Id, (int)player.Wanted(room, Job, recipe)));
                        if (at >= 0)
                        {
                            _made.RemoveAt(at + 1);
                        }
                    }

                    break;
                case LoadJob load:
                    Load = load;
                    break;
            }
        }

        public bool Holds(Fact fact) => fact switch
        {
            Fact.HasNoJob => room.Batch is null && room.PendingScrap == 0 && Job is null,
            Fact.HasOrderedWork => ordered is not null,
            Fact.JobNeedsMaterial => Job is not null,
            Fact.JobIsOrderedWork => Job?.Ordered is not null,
            Fact.JobLacksMaterial => Own is { } own
                && own.Ask.Recipe.Inputs.Any(i => own.Given[i.Item] < Math.Min(player.FullRun(room, own.Ask.Recipe), own.Ask.Lots) * i.Quantity),
            _ => throw new ArgumentOutOfRangeException(nameof(fact), fact, null),
        };

        public long Need(ItemId item) => player.StillToMake(item, room.Id, _made);

        /// <summary>What no task booked, and what the job's own did.</summary>
        public long Stock(ItemId item) =>
            Math.Max(0, player.FreeInHold(item) - player.AskedFor(item, room.Id, _made)) + (Own?.Given.GetValueOrDefault(item) ?? 0);

        public int StoragePercentFull => (int)(player._storage.FillPermille(player.Hold) / 10);

        public int CargoPercentFull => 0;

        public int ArmourPercent => 0;

        public bool? StockCovers(ItemId item, int runs) =>
            Job is not { } job ? null
            : player.TakenBy(room, job, item, runs) is > 0 and var takes && Stock(item) >= takes;
    }

    private FacilityProgram ProgramOf(FacilityInstance room) => State.ProgramOf(Catalog, room.Program!.Value)!;

    /// <summary>What an empty room's program comes to this cycle: its job, or null for nothing, its load, and what read short.</summary>
    private (Comes? Job, LoadJob? Load, IReadOnlyList<StockCovers> Unmet, Eyes Eyes) CycleOf(FacilityInstance room)
    {
        var eyes = new Eyes(this, room, WorkOrdered().GetValueOrDefault(room.Id).Job);
        var end = RuleRunner.Run(ProgramOf(room), eyes);
        return (eyes.Job, eyes.Load, end.Unmet, eyes);
    }

    /// <summary>What an empty room's program comes to, or null for nothing: a <c>min(need, n)</c> of nothing needed is nothing.</summary>
    private Comes? JobOf(FacilityInstance room) => CycleOf(room).Job;

    private bool TakesOrders(FacilityInstance room) => ProgramPath.All(ProgramOf(room).Rules).Any(s => s.Step is TakeOrderedWork);

    /// <summary>The recipes a room of this kind has for an item.</summary>
    private IEnumerable<SchematicDefinition> Recipes(FacilityInstance room, ItemId item) =>
        Catalog.Schematics.All.Where(r => r.Output.Item == item && r.RequiredFacilityType == Catalog.Facility(room.Archetype)!.Type);

    /// <summary>What so many full runs of a job take of an item, or all of the job when it is smaller; 0 when it takes none.</summary>
    private long TakenBy(FacilityInstance room, Comes job, ItemId item, int runs) =>
        (job.Ordered is { } ordered ? new[] { RecipeOf(ordered) } : Recipes(room, job.Item))
        .SelectMany(r => r.Inputs.Where(i => i.Item == item).Select(i => Math.Min(runs * FullRun(room, r), Wanted(room, job, r)) * i.Quantity))
        .DefaultIfEmpty(0).Min();

    private bool IsRunning(FacilityInstance room, TaskInstance job) => room.Current == job.Id && (job.RunActive || job.RunAwaitingDeposit);

    private bool IsReactor(FacilityInstance room) => IsRoom(room) && Catalog.Facility(room.Archetype)!.Type == FacilityType.MatterReactor;

    private bool IsReachedFromHold(FacilityInstance room) =>
        State.Vessel.Transports.Any(l => l.Built && l.From == Hold && l.To == room.LocalStorage);

    private RoomState ReadingOf(FacilityInstance room) => _engine.Snapshot.Executors.First(e => e.Id == room.Id).Room!;

    /// <summary>What a room's program has a line for, whatever asks for it, by a recipe one of its load lines loads and the campaign has.</summary>
    private List<SchematicDefinition> RecipesOf(FacilityInstance room)
    {
        var steps = ProgramPath.All(ProgramOf(room).Rules).Select(s => s.Step).ToList();
        var loads = steps.OfType<LoadJob>().ToList();
        return steps.OfType<SetJob>().Select(j => j.Product).Distinct()
            .SelectMany(item => Recipes(room, item))
            .Where(r => loads.Any(l => l.Item is { } source ? r.Inputs.Any(i => i.Item == source) : !r.ByRequestOnly))
            .ToList();
    }

    private bool MadeByReactors(ItemId item) =>
        Catalog.Schematics.All.Any(s => s.Output.Item == item && !s.ByRequestOnly && s.RequiredFacilityType == FacilityType.MatterReactor);

    /// <summary>What every task together asks for of an item, <paramref name="its"/> standing in for what one room's program had made.</summary>
    private long AskedFor(ItemId item, ExecutorId? cycling = null, IReadOnlyList<ProgramTask>? its = null) =>
        AskedByOrders().Concat(AskedByPrograms(cycling, its)).Sum(a => a.Of(item));

    /// <summary>
    /// How much of an item is still to be made, as <paramref name="asking"/> reads it (tasks book their material spec,
    /// Decision 3): what tasks lack, which is what they ask for beyond storage's free stock whoever is dealt it, less what
    /// is on the way.
    /// </summary>
    private long StillToMake(ItemId item, ExecutorId? asking, IReadOnlyList<ProgramTask>? its = null)
    {
        var lacked = AskedFor(item, asking, its) - FreeInHold(item);
        return lacked <= 0 ? 0 : Math.Max(0, lacked - OnTheWay(item, asking));
    }

    /// <summary>The same sum left below nothing when there is more than enough, for a check that adds back what a tick changed.</summary>
    private long AskedLessWhatThereIs(ItemId item, ExecutorId asking) => AskedFor(item) - FreeInHold(item) - OnTheWay(item, asking);

    /// <summary>
    /// What will reach storage of an item for whoever lacks it: the runs of batches called, what rooms will send home,
    /// returns and unloadings, and the tasks other rooms' programs have made and not begun. An order's runs not called for
    /// are not on the way, and neither are the goods of one that sends them on.
    /// </summary>
    private long OnTheWay(ItemId item, ExecutorId? asking)
    {
        var sum = AskedByPrograms().Where(a => a.Room != asking && a.Recipe.Output.Item == item).Sum(a => a.Lots * a.Recipe.Output.Quantity);
        foreach (var room in State.Vessel.Facilities.Where(f => f.Built && IsRoom(f)))
        {
            var job = room.Batch is { } held ? State.Tasks.Task(held.Job) : null;
            if (job is not null && SentElsewhere(State.Orders.Owning(job.Id), item))
            {
                continue;
            }

            sum += WillGoHome(room, item, landed: false);
            if (job is not null && RecipeOf(job).Output is { } output && output.Item == item)
            {
                sum += (room.Batch!.Lots - room.Batch.StartedLots + (IsRunning(room, job) ? job.RunLots : 0)) * output.Quantity;
            }
        }

        return sum + State.Tasks.All
            .Where(t => !t.IsFinished && t.Purpose is HaulPurpose.Return or HaulPurpose.Unload && t.Transfer.Item == item && t.Transfer.To == Hold
                && !(t.ForOrder is { } order && SentElsewhere(State.Orders.Find(order), item)))
            .Sum(t => (t.Transfer.Quantity ?? 0) - t.MovedQuantity);
    }

    /// <summary>Whether an item is what an unfinished order sends on to a slot or the hangar, and so nobody else's.</summary>
    private bool SentElsewhere(Order? order, ItemId item) =>
        order is { IsFinished: false } && order.Goal.Item == item
        && (order.AssemblyTarget is not null || (order.Destination is { } to && to != Hold) || Catalog.Item(item)!.Bot);

    /// <summary>
    /// Why a room's missing material is not true, or null. Any of the sources it looked for would do, so it is
    /// false when storage has enough of any of them that this room could be given: what the load line that looked for it asks
    /// about, or the first run of the job; and it lacks something only for the job its program comes to.
    /// </summary>
    private string? FalseMissing(FacilityInstance room, ItemAmount missing)
    {
        var cycle = CycleOf(room);
        if (cycle.Job is not { } job)
        {
            return "its program comes to no job";
        }

        var reading = ReadingOf(room);
        var looked = reading.AnyOf.Count > 0 ? reading.AnyOf : new[] { missing.Item };
        foreach (var item in looked)
        {
            var kit = TakenBy(room, job, item, cycle.Unmet.Where(u => u.Item == item).Select(u => u.Runs).DefaultIfEmpty(1).Min());
            if (kit == 0)
            {
                return $"{job.Item} takes no {item}";
            }

            if (IsReachedFromHold(room) && cycle.Eyes.Stock(item) >= kit)
            {
                return $"storage has {cycle.Eyes.Stock(item)} of {item} free for it, a kit's {kit}";
            }
        }

        var makes = looked.Any(i => SomebodyMakes(room.Id, i) || OnItsWayToStorage(i));
        return makes == room.SomebodyIsMakingIt ? null : $"help coming is {makes}";
    }

    /// <summary>
    /// Whether somebody makes what a room lacks: a built passive source, another room with it in work
    /// (<see cref="HasInWork"/>), or another room's program that would come to it (<see cref="AnswersTheNeed"/>) and that
    /// waits on nothing the player must bring, and not on a room that waits on it (<see cref="WaitsOnlyOn"/>).
    /// </summary>
    private bool SomebodyMakes(ExecutorId? waiting, ItemId item)
    {
        var asking = State.Vessel.Facilities.FirstOrDefault(f => f.Id == waiting);
        return MadePassively(item) || State.Vessel.Facilities.Where(f => f.Built && IsRoom(f)).Any(f => HasInWork(f, asking, item)
            || (AnswersTheNeed(f, asking, item) && (f.Wait != RoomWait.MissingMaterial || f.SomebodyIsMakingIt)
                && !WaitsOnlyOn(f, new[] { asking! })));
    }

    /// <summary>
    /// Whether a room short of material can have it from nobody but the rooms that wait on it, <paramref name="behind"/> being
    /// those, each waiting on the next and the last on this one (#114). Read off what the rooms say they lack, where the
    /// kernel asks their programs.
    /// </summary>
    private bool WaitsOnlyOn(FacilityInstance room, IReadOnlyList<FacilityInstance> behind)
    {
        if (room.Wait != RoomWait.MissingMaterial || room.Missing is not { } missing)
        {
            return false;
        }

        var waiting = behind.Append(room).ToList();
        var others = State.Vessel.Facilities.Where(f => f.Built && IsRoom(f) && !waiting.Contains(f)).ToList();
        var looked = ReadingOf(room).AnyOf is { Count: > 0 } anyOf ? anyOf : new[] { missing.Item };
        return !looked.Any(i => MadePassively(i) || OnItsWayToStorage(i)
            || waiting.Any(f => f.Batch is { } batch && State.Orders.Owning(batch.Job) is null && RecipeOf(State.Tasks.Task(batch.Job)!).Output.Item == i)
            || others.Any(f => HasInWork(f, room, i)
                || (AnswersTheNeed(f, room, i) && (f.Wait != RoomWait.MissingMaterial || f.SomebodyIsMakingIt) && !WaitsOnlyOn(f, waiting))));
    }

    /// <summary>
    /// Whether a room has runs left of a job making the item, of an order not held that its program takes, or a batch of
    /// it no order owns. A job behind the asking room's own first job is no help to it.
    /// </summary>
    private bool HasInWork(FacilityInstance maker, FacilityInstance? asking, ItemId item)
    {
        bool Makes(TaskInstance job) => RecipeOf(job).Output.Item == item;

        return (maker.Batch is { } batch && State.Orders.Owning(batch.Job) is null && Makes(State.Tasks.Task(batch.Job)!))
            || (maker != asking && TakesOrders(maker) && State.Orders.Ranked.Where(o => !o.Held).SelectMany(o => o.Jobs)
                .Any(id => State.Tasks.Task(id) is { IsFinished: false } job && job.ExecutorId == maker.Id
                    && (job.Lots ?? 0) > job.LotsDone && Makes(job)));
    }

    /// <summary>
    /// Whether a room's program has a line making the item that <paramref name="asking"/> lacks, whoever lacks it: an
    /// order's job or a program's (tasks book their material spec, Decision 3). An empty room whose program comes to nothing
    /// answers none, whatever lines it has, unless a task for the item stands in it.
    /// </summary>
    private bool AnswersTheNeed(FacilityInstance maker, FacilityInstance? asking, ItemId item) =>
        asking is not null && maker != asking
        && maker.Wait is not (RoomWait.RecipeLocked or RoomWait.NoLoadRule or RoomWait.SourceNotNamed)
        && (maker.Batch is not null || maker.PendingScrap > 0 || JobOf(maker) is not null
            || maker.Standing.Any(t => Catalog.Schematics.Get(t.Recipe).Output.Item == item))
        && RecipesOf(maker).Any(r => r.Output.Item == item && State.Progress.UnlockedSchematics.Contains(r.Id));

    private bool MadePassively(ItemId item)
    {
        if (_passiveAt != State.Clock.Tick)
        {
            _passiveAt = State.Clock.Tick;
            _passive.Clear();
            foreach (var facility in State.Vessel.Facilities)
            {
                if (facility.Built && !Catalog.Facility(facility.Archetype)!.Commandable)
                {
                    foreach (var id in facility.Queue)
                    {
                        if (State.Tasks.Task(id) is { IsJob: true } task)
                        {
                            _passive.Add(RecipeOf(task).Output.Item);
                        }
                    }
                }
            }
        }

        return _passive.Contains(item);
    }

    /// <summary>Whether a site yields the item: material only a mission brings.</summary>
    private bool IsMined(ItemId item) => Catalog.Strata.Any(s => s.Brings.Any(y => y.Item == item));

    private bool IsRoom(FacilityInstance facility) => Catalog.Facility(facility.Archetype)!.IsRoom();

    private StorageId HomeOf(ItemId item) =>
        Catalog.Item(item)!.Bot ? State.Vessel.Facilities.First(f => f.Hangar is not null).Hangar!.Value : Hold;

    private long FreeInHold(ItemId item) => Math.Max(0, _engine.Available(Hold, item) - _storage.SetAside(Hold, item));

    /// <summary>The free stock left once every task has what it asks for: all an order may count of its own goal.</summary>
    private long NobodyAsksFor(ItemId item) => Math.Max(0, FreeInHold(item) - AskedFor(item));

    private IEnumerable<TaskInstance> Hauls(HaulPurpose purpose) =>
        State.Tasks.All.Where(t => t.Purpose == purpose && !t.IsFinished);

    // ------------------------------------------------------------------------------------------------
    // Commands.
    // ------------------------------------------------------------------------------------------------

    /// <summary>
    /// Runs a command and checks what it moved: an accepted command changes the material tally by
    /// exactly <paramref name="change"/> (nothing, unless given), and a refused one changes nothing.
    /// Answers whether it was accepted, and a fault in <paramref name="fault"/>.
    /// </summary>
    private bool Do(Command command, out string? fault, Dictionary<ItemId, long>? change = null)
    {
        var foreseen = MustBeRefused(command);
        var refit = TriedOnARefit(command);
        var world = Compares(foreseen == true ? $"{command.GetType().Name} {refit.Stage}" : null) ? WorldSave.Write(Catalog, State) : null;
        var before = MaterialLedger.Weigh(_engine);
        var result = _engine.Execute(command);
        var after = MaterialLedger.Weigh(_engine);
        var moved = MaterialLedger.Change(before, after);
        var accepted = result is CommandAccepted;
        var expected = accepted ? change ?? new Dictionary<ItemId, long>() : new Dictionary<ItemId, long>();
        var said = command is PlaceOrder { Plan: var plan }
            ? $"place {plan.Request.Goal} to {plan.Request.Destination?.ToString() ?? "storage"}, job [{(plan.Job is { } j ? $"{j.Schematic}x{j.Lots}@{j.Room}" : "none")}]"
              + (plan.Takes.Any(t => t.Lacked > 0) ? $", lacks [{string.Join(", ", plan.Takes.Where(t => t.Lacked > 0).Select(t => $"{t.Item} {t.Lacked}"))}]" : "")
            : command.ToString();
        _actions.Add($"t{State.Clock.Tick} {said} -> {(accepted ? "accepted" + (result is CommandAccepted { Order: { } o } ? $" #{o}" : "") : "refused: " + ((CommandRefused)result).Reason)}");
        if (accepted && command is HoldOrder or CancelOrder or UnloadPad)
        {
            _said.Clear();
        }

        if (command is PlaceOrder { Plan: var placed } && result is CommandAccepted { Order: { } placedId })
        {
            _requests[placedId] = placed.Request;
        }

        fault = null;
        if (!expected.OrderBy(e => e.Key.Value).SequenceEqual(moved.OrderBy(e => e.Key.Value)))
        {
            fault = $"{command} changed the material by {Show(moved)}, expected {Show(expected)}";
        }
        else if (foreseen == accepted)
        {
            fault = $"{command} had to be {(accepted ? "refused" : "accepted")}, by where its order and its bots stood{(refit.Stage is { } at ? $" ({at})" : "")}, and came to: {_actions[^1]}";
        }
        else if (!accepted && world is not null && WorldSave.Write(Catalog, State) != world)
        {
            fault = $"{command} was refused and changed the world: {_actions[^1]}";
        }

        if (refit.Stage is { } stage)
        {
            CountBotMove(RandomPlayResult.Tried(refit.What, stage, accepted));
        }

        if (accepted && command is PlaceOrder { Plan.Request: { Design: not null } or { Refit: not null } })
        {
            CountBotMove(command is PlaceOrder { Plan.Request.Refit: null } ? "new bot ordered" : "refit ordered");
        }

        _ledger.Rebase();
        return accepted;
    }

    /// <summary>
    /// Whether a command holds or cancels a refit, and where its order stands. Holding one already held is not counted: it is
    /// refused for that, wherever the bot is.
    /// </summary>
    private (string What, RefitStage? Stage) TriedOnARefit(Command command) => command switch
    {
        HoldOrder hold when State.Orders.Find(hold.Order) is { Held: false } order => ("hold", _witness.StageOf(_engine, order)),
        CancelOrder cancel when State.Orders.Find(cancel.Order) is { } order => ("cancel", _witness.StageOf(_engine, order)),
        _ => ("", null),
    };

    /// <summary>
    /// Whether a command has to be refused, by what this player watched happen, or null for one it does not judge. A
    /// simulation is refused by <see cref="CoreWitness"/>'s own sum of what is in use. A hold and a
    /// cancel of an unfinished order are refused while the order's bot is away for it, a hold of one held already and a release
    /// of one that is not; a launch is refused that names a bot whose refit is ordered or that is away for one.
    /// </summary>
    private bool? MustBeRefused(Command command) => command switch
    {
        HoldOrder hold when State.Orders.Find(hold.Order) is { IsFinished: false } order => order.Held || _witness.HasLeftFor(_engine, order),
        CancelOrder cancel when State.Orders.Find(cancel.Order) is { IsFinished: false } order => _witness.HasLeftFor(_engine, order),
        ReleaseOrder release when State.Orders.Find(release.Order) is { IsFinished: false } order => !order.Held,
        OpenSimulation => !CoreWitness.MayOpen(_engine),
        CloseSimulation => State.Vessel.Computer is not { SimulationOpen: true },
        LaunchExpedition launch when launch.Bots.Any(b => _witness.IsAwayAtAFactory(b) || WaitsForARefit(b)) => true,
        _ => null,
    };

    /// <summary>Whether a refit of a bot is ordered that no factory has loaded.</summary>
    private bool WaitsForARefit(BotId bot) => State.Orders.Ranked.Any(o =>
        _witness.StageOf(_engine, o) == RefitStage.InTheHangar && ((Refit)BotWitness.RefitOf(_engine, o)!.Job).Bot == bot);

    /// <summary>Whether to hold this command to leaving the world as it was if it is refused; <paramref name="foreseen"/> names a refusal that is certain.</summary>
    private bool Compares(string? foreseen)
    {
        if (foreseen is null)
        {
            return ++_commands % OneInSo == 0;
        }

        _compared[foreseen] = _compared.GetValueOrDefault(foreseen) + 1;
        return _compared[foreseen] <= ForeseenCompared;
    }

    private static string Show(IReadOnlyDictionary<ItemId, long> change) =>
        change.Count == 0 ? "nothing" : string.Join(", ", change.Select(c => $"{c.Key} {c.Value:+#;-#}"));

    /// <summary>What a cancel turns into Scrap: each factory's run of the order being made, its inputs out and their weight in.</summary>
    private Dictionary<ItemId, long> ScrapOf(Order order)
    {
        var change = new Dictionary<ItemId, long>();
        if (Catalog.Scrap is not { } scrap)
        {
            return change;
        }

        foreach (var id in order.Jobs)
        {
            if (State.Tasks.Task(id) is not { RunActive: true, RunAwaitingDeposit: false } job)
            {
                continue;
            }

            var room = State.Vessel.Facilities.First(f => f.Id == job.ExecutorId);
            if (Catalog.Facility(room.Archetype)!.Type != FacilityType.Factory)
            {
                continue;
            }

            foreach (var input in RecipeOf(job).Inputs)
            {
                var taken = job.RunLots * input.Quantity;
                change[input.Item] = change.GetValueOrDefault(input.Item) - taken;
                change[scrap] = change.GetValueOrDefault(scrap) + Catalog.Item(input.Item)!.WeightOf(taken);
            }
        }

        return change;
    }

    private bool Cancel(Order order, out string? fault) => Do(new CancelOrder(order.Id), out fault, ScrapOf(order));

    /// <summary>One random thing a player can do, or a fault if what it did moved material it should not have.</summary>
    private string? Act()
    {
        string? fault = null;
        var ranked = State.Orders.Ranked.ToList();
        switch (_random.Next(13))
        {
            case 0:
            case 1:
            case 2:
                PlaceRandomOrder(out fault);
                break;
            case 3:
                if (ranked.Count > 0)
                {
                    Cancel(ranked[_random.Next(ranked.Count)], out fault);
                }

                break;
            case 4:
                if (ranked.Count > 0)
                {
                    Do(new HoldOrder(ranked[_random.Next(ranked.Count)].Id), out fault);
                }

                break;
            case 5:
                var held = ranked.Where(o => o.Held).ToList();
                if (held.Count > 0)
                {
                    Do(new ReleaseOrder(held[_random.Next(held.Count)].Id), out fault);
                }

                break;
            case 6:
                if (ranked.Count > 0)
                {
                    Do(new RankOrder(ranked[_random.Next(ranked.Count)].Id, _random.Next(ranked.Count)), out fault);
                }

                break;
            case 7:
                // Mostly a raw material; one time in four any good with free stock, as a player may
                // eject anything in storage (the owner, 2026-12-17).
                var anyGood = _random.Next(4) == 0;
                var stocked = Catalog.Items.Where(i => !i.Bot && FreeInHold(i.Id) > 0).Select(i => i.Id).ToList();
                var item = anyGood && stocked.Count > 0
                    ? stocked[_random.Next(stocked.Count)]
                    : RawMaterials[_random.Next(RawMaterials.Length)];
                var free = FreeInHold(item);
                var quantity = free <= 0 ? 1_000 : 1 + (long)(_random.NextDouble() * free);
                Do(new EjectStock(item, quantity), out fault, new Dictionary<ItemId, long> { [item] = -quantity });
                break;
            case 8:
                ChangeAProgram(out fault);
                break;
            case 9:
                var pads = Docks();
                var site = Catalog.Strata[_random.Next(Catalog.Strata.Count)].Id;
                Do(Launches.Of(_engine, pads[_random.Next(pads.Count)].Id, site, _random.Next(1, 3)), out fault);
                break;
            case 10:
                var docks = Docks();
                Do(new UnloadPad(docks[_random.Next(docks.Count)].Id), out fault);
                break;
            case 11:
                if (RoomsToldNobodyMakesAPart().FirstOrDefault() is { } stopped)
                {
                    var place = ranked.IndexOf(WorkOrdered()[stopped.Id].Order!);
                    fault = QueueParts(stopped, stopped.Missing!.Value, place);
                }

                break;
            default:
                if (_random.Next(2) == 0)
                {
                    RecycleRandomScrap(out fault);
                }
                else
                {
                    var bare = State.Vessel.Facilities.Where(f => f.Space.State == SpaceState.Bare).ToList();
                    if (bare.Count > 0)
                    {
                        Do(new PrepareSpace(bare[_random.Next(bare.Count)].Id), out fault);
                    }
                }

                break;
        }

        return fault;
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
                return PlaceForABot(ARandomBot(frames[_botRandom.Next(frames.Count)].Id), _botRandom.Next(2) == 0, out _);
            }

            switch (move)
            {
                case <= 3:
                    return SendBots(ItFights && _botRandom.Next(4) > 0
                        ? ShippedFight.Fighting : PurposeOf(bots[_botRandom.Next(bots.Count)]));
                case <= 5:
                    return ItFights && _botRandom.Next(2) == 0 && bots.Where(b => b.Build.Sockets.Any(s => s.Broken)).ToList() is { Count: > 0 } broken
                        ? RepairOne(broken[_botRandom.Next(broken.Count)])
                        : RefitOneOrAPair(bots[_botRandom.Next(bots.Count)]);
                case 6:
                    return ChangeTheirMindAboutARefit(_ => true);
            }
        }

        if (bots.Count == 0)
        {
            return null;
        }

        // Half the time one that is away, if any is: trips are few, and the refusal is the rule's harder half.
        var onTrips = bots.Where(b => BotWitness.IsOnATrip(State, b.Id) || _witness.IsAwayAtAFactory(b.Id)).ToList();
        var bot = onTrips.Count > 0 && _botRandom.Next(2) == 0 ? onTrips[_botRandom.Next(onTrips.Count)] : bots[_botRandom.Next(bots.Count)];
        var purpose = PurposeOf(bot);
        var programs = Catalog.Programs.Concat(State.Programs.Written).Where(p => purpose is not null && p.For.Purpose == purpose).ToList();
        if (programs.Count == 0)
        {
            return null;
        }

        var program = programs[_botRandom.Next(programs.Count)].Id;
        string? fault;
        switch (_botRandom.Next(6))
        {
            case 0 when programs.Count < 4:
                Do(new CloneProgram(program, null), out fault);
                return fault;
            case 1:
                return Do(new SetNewBotProgram(purpose!.Value, program), out fault) ? fault : fault ?? $"a new bot for {purpose} could not start on {program}: {_actions[^1]}";
            case 2 when bots.Where(b => b.Program is { IsWritten: true }).ToList() is { Count: > 0 } keepers:
                var kept = keepers[_botRandom.Next(keepers.Count)].Program!.Value;
                if (Do(new DeleteProgram(kept), out fault))
                {
                    return $"{kept} was deleted while a bot keeps it";
                }

                CountBotMove("kept, not deleted");
                return fault;
            default:
                var away = onTrips.Contains(bot);
                if (Do(new SetBotProgram(bot.Id, program), out fault) == away)
                {
                    return $"bot {bot.Id} is {(away ? "away" : "at home")}, and giving it {program} came to: {_actions[^1]}";
                }

                CountBotMove(away ? "refused while away" : "given at home");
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
            return OrderARefit(bot, _botRandom.Next(2) == 0 ? ways[_botRandom.Next(ways.Count)] : null, _botRandom.Next(2) == 0);
        }

        return OrderARefit(bot, ways[0], true) ?? OrderARefit(mate, ways[1], true);
    }

    /// <summary>The built factories a bot can be sent to and sent back from, in declaration order.</summary>
    private List<ExecutorId> FactoriesThatRefit() => State.Vessel.Facilities
        .Where(f => f.Built && Catalog.Facility(f.Archetype)!.Type == FacilityType.Factory
            && State.Vessel.Transports.Any(t => t.Built && t.From == DefaultVessel.Hangar && t.To == f.LocalStorage)
            && State.Vessel.Transports.Any(t => t.Built && t.From == f.LocalStorage && t.To == DefaultVessel.Hangar))
        .Select(f => f.Id).ToList();

    private bool MayBeRefitted(BotId bot) => !_witness.IsAwayAtAFactory(bot) && !BotWitness.IsOnATrip(State, bot) && !WaitsForARefit(bot);

    /// <summary>
    /// Orders a random refit of a bot, which is refused exactly when the bot is not at home or has one ordered that no factory
    /// has loaded: what is asked for is always something else than it has, and fits.
    /// </summary>
    private string? OrderARefit(Bot bot, ExecutorId? factory, bool first) =>
        OrderARefit(bot, BotOrder.Refit(_engine.Snapshot, bot.Id, ARandomRefit(bot.Build)), factory, first);

    /// <summary>
    /// Orders what a bot's repair is: the same parts and none of them broken, all in one refit, refused exactly when any is.
    /// </summary>
    private string? RepairOne(Bot bot)
    {
        if (Roster.Repair(_engine.Snapshot, bot.Id) is not { Refit: { } repair } request
            || repair.Bot != bot.Id || !repair.To.Sockets.SequenceEqual(bot.Build.Sockets.Select(s => new SocketFitting(s.Socket, s.Fitting))))
        {
            return $"the repair of bot {bot.Id} is not its own parts whole";
        }

        CountBotMove("repair asked for");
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
        return fault ?? (placed == may ? null : $"a refit of bot {bot.Id} had to be {(may ? "accepted" : "refused")}, and came to: {string.Join(" / ", _actions.TakeLast(2))}");
    }

    /// <summary>Places a bot's order, and moves it to the top if it is to be <paramref name="first"/>: the orders before it keep the factories for most of a session.</summary>
    private string? PlaceForABot(OrderRequest request, bool first, out bool placed)
    {
        var order = Place(request, false, out var fault);
        placed = order is not null;
        if (fault is null && order is { IsFinished: false } && first)
        {
            Do(new RankOrder(order.Id, 0), out fault);
        }

        return fault;
    }

    /// <summary>
    /// Half the time a purpose's basic set, or a session would soon have no bot fit to send out; else the bot's build with one
    /// to three sockets changed, to a random fitting that goes there or to nothing: a bot that cannot work among them, and
    /// never one larger than its frame by the sum of the volumes here, so the plan has no such excuse.
    /// </summary>
    private BotBuild ARandomRefit(BotBuild from)
    {
        var frame = Catalog.Item(from.Frame)!.Frame!;
        var sets = Catalog.Purposes.SelectMany(p => p.BasicSets).Where(s => s.Frame == from.Frame && s != from).ToList();
        if (sets.Count > 0 && _botRandom.Next(2) == 0)
        {
            return sets[_botRandom.Next(sets.Count)];
        }

        while (true)
        {
            var to = from;
            for (var changes = _botRandom.Next(1, 4); changes > 0; changes--)
            {
                var socket = frame.Sockets[_botRandom.Next(frame.Sockets.Count)];
                var fits = Catalog.Fittings.Where(f => f.Kind == socket.Kind).Select(f => (FittingId?)f.Id).Append(null).ToList();
                to = to.With(socket.Name, fits[_botRandom.Next(fits.Count)]);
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
        if (!State.Orders.Ranked.Any(o => _witness.StageOf(_engine, o) is { } stage && Passes(stage)) || _botRandom.Next(4) != 0)
        {
            return null;
        }

        var early = State.Orders.Ranked.Where(o => _witness.StageOf(_engine, o) == RefitStage.HomeBeforeItsUnit)
            .SelectMany(o => State.Bots.Bots.Where(b => b.Id == ((Refit)BotWitness.RefitOf(_engine, o)!.Job).Bot))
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
        var refits = State.Orders.Ranked.Select(o => (Order: o, Stage: _witness.StageOf(_engine, o)))
            .Where(r => r.Stage is { } stands && at(stands)).ToList();
        if (refits.Count == 0)
        {
            return null;
        }

        var stages = refits.Select(r => r.Stage).Distinct().ToList();
        var stage = stages[_botRandom.Next(stages.Count)];
        var there = refits.Where(r => r.Stage == stage).Select(r => r.Order).ToList();
        var order = there[_botRandom.Next(there.Count)];
        string? fault;
        if (_botRandom.Next(4) is var pick && order.Held && pick > 0)
        {
            Do(new ReleaseOrder(order.Id), out fault);
        }
        else if (stage == RefitStage.InTheHangar && pick > 1)
        {
            return null;
        }
        else if (pick % 2 == 0)
        {
            Cancel(order, out fault);
        }
        else
        {
            Do(new HoldOrder(order.Id), out fault);
        }

        return fault;
    }

    /// <summary>Whether this vessel's bots are sent to fight.</summary>
    private bool ItFights => _vessel is PlayedVessel.Fighting or PlayedVessel.ShipWreck;

    private PurposeId? PurposeOf(Bot bot) => BotReading.Of(Catalog, bot.Build).Purpose;

    /// <summary>
    /// Unloads a random pad and sends one or two free bots of a purpose from it, to a random site that takes them. Where that site has to be
    /// found and no good location is held, a scan is started first unless one runs. The launch is tried all the same and refused, and a later one goes
    /// once the scan has had its micro-cores: a scan standing still costs the session its fights and is no fault.
    /// </summary>
    private string? SendBots(PurposeId? purpose)
    {
        var pads = Docks();
        var pad = pads[_botRandom.Next(pads.Count)].Id;
        var sites = Catalog.Strata.Where(s => purpose is not null && s.Purpose == purpose).ToList();
        if (_vessel == PlayedVessel.Fighting && purpose == ShippedFight.Fighting && _botRandom.Next(4) > 0)
        {
            // Nobody comes back from the other, and a session that is all losses breaks and mends nothing.
            sites.RemoveAll(s => s.Id != ShippedFight.Skirmish);
        }

        Do(new UnloadPad(pad), out var fault);
        if (fault is not null || sites.Count == 0)
        {
            return fault;
        }

        var site = sites[_botRandom.Next(sites.Count)];
        if (site.Scan is not null && State.Vessel.Computer is { ScanDone: null }
            && _engine.Snapshot.Location is not { Standing: LocationStanding.Good })
        {
            Do(new StartScan(), out fault);
        }

        if (fault is null && Do(Launches.Of(_engine, pad, site.Id, _botRandom.Next(1, 3)), out fault))
        {
            CountBotMove("sent out");
            if (site.Field?.Swarm is not null)
            {
                CountBotMove("sent to fight");
            }
        }

        return fault;
    }

    private void CountBotMove(string move) => _botMoves[move] = _botMoves.GetValueOrDefault(move) + 1;

    /// <summary>The rooms stopped on an order's work for a part a factory makes and nobody is making.</summary>
    private IEnumerable<FacilityInstance> RoomsToldNobodyMakesAPart()
    {
        var firsts = WorkOrdered();
        return State.Vessel.Facilities.Where(f => f.Built && IsRoom(f)
            && f is { Wait: RoomWait.MissingMaterial, SomebodyIsMakingIt: false, Missing: { } missing } && PartRecipe(missing.Item) is not null
            && firsts.GetValueOrDefault(f.Id).Order is not null);
    }

    /// <summary>The recipe a factory makes a part by, or null for what no factory makes unasked.</summary>
    private SchematicDefinition? PartRecipe(ItemId item) => Catalog.Schematics.All.FirstOrDefault(s =>
        s.Output.Item == item && !s.ByRequestOnly && s.RequiredFacilityType == FacilityType.Factory);

    /// <summary>
    /// The way out the screen names: orders the part a room lacks, in whole pieces, and moves it to <paramref name="place"/>.
    /// The recipe is named, as MAKE HERE names it: an order that names none counts what storage has to spare of its goal
    /// first, and the parts are lacked whatever that is. A refusal is a fault, since a player who did what the screen says would meet it.
    /// </summary>
    private string? QueueParts(FacilityInstance room, ItemAmount missing, int place)
    {
        var recipe = PartRecipe(missing.Item)!;
        var made = recipe.Output.Quantity;
        var goal = new ItemAmount(missing.Item, (missing.Quantity + made - 1) / made * made);
        _actions.Add($"t{State.Clock.Tick} {room.Id} lacks {missing.Item}: the player queues {goal.Quantity} above it");
        var parts = Place(new OrderRequest(goal, Recipe: recipe.Id), false, out var fault);
        if (fault is not null)
        {
            return fault;
        }

        if (parts is null)
        {
            return $"the {missing.Item} {room.Id} lacks could not be queued: {_actions[^1]}";
        }

        return Do(new RankOrder(parts.Id, place), out fault) ? fault : fault ?? $"order #{parts.Id} could not be moved up";
    }

    /// <summary>
    /// Technical Materials before metal: the known answer to a reactor that never comes to them, because the open orders
    /// take more metal than storage can hold (<c>docs/known-issues.md</c>).
    /// </summary>
    private static readonly IReadOnlyList<ProgramRule> TechnicalFirst = new[]
    {
        SpecPrograms.Job(SpecPrograms.If(new FactHolds(Fact.HasNoJob), new RuleStep[]
        {
            SpecPrograms.If(SpecPrograms.Needed(DefaultVessel.TechnicalMaterials), new RuleStep[] { new SetJob(DefaultVessel.TechnicalMaterials, SpecPrograms.UpToNeed(10)) },
                new RuleStep[]
                {
                    SpecPrograms.If(SpecPrograms.Needed(DefaultVessel.BasicMetals), new RuleStep[] { new SetJob(DefaultVessel.BasicMetals, SpecPrograms.UpToNeed(10)) },
                        new RuleStep[] { SpecPrograms.If(new FactHolds(Fact.HasOrderedWork), new RuleStep[] { new TakeOrderedWork(SpecPrograms.FullRuns(10)) }) }),
                }),
        })),
        SpecPrograms.BasicReactor.Rules[1],
    };

    /// <summary>
    /// The load rule of <see cref="PlayedOnOptimizedPrograms"/>. A reactor out of Matter Mix waits for the next trip and does
    /// not spend two changeovers on a little void dust, until storage is all but full. Then it burns the dust: the collector
    /// goes on filling the last of the room with it, and the player, throwing things out to make room, throws out the
    /// Technical Materials the reactor has just made, round and round with no order any nearer.
    /// </summary>
    private static readonly ProgramRule LoadDustOnlyWhenFull = SpecPrograms.Load(SpecPrograms.If(new FactHolds(Fact.JobNeedsMaterial), new RuleStep[]
    {
        SpecPrograms.If(new FactHolds(Fact.JobIsOrderedWork), new RuleStep[] { new LoadJob(null) }, new RuleStep[]
        {
            SpecPrograms.If(new StockCovers(DefaultVessel.MatterMix, 1), new RuleStep[] { new LoadJob(DefaultVessel.MatterMix) }, new RuleStep[]
            {
                SpecPrograms.If(new StorageFillIs(Comparison.GreaterThan, 97), new RuleStep[]
                {
                    SpecPrograms.If(new StockCovers(DefaultVessel.Hydrogen, 1), new RuleStep[] { new LoadJob(DefaultVessel.Hydrogen) }),
                }),
            }),
        }),
    }));

    /// <summary>
    /// The reactor program of <see cref="PlayedOnOptimizedPrograms"/>. Metal still comes before Technical Materials: asked for
    /// first, they stopped the metal over and over beside a full storage the player was throwing them out of.
    /// </summary>
    private static readonly IReadOnlyList<ProgramRule> OptimizedReactor = new[] { SpecPrograms.BasicReactor.Rules[0], LoadDustOnlyWhenFull };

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
        (FacilityType.MatterReactor, TechnicalFirst),
        (FacilityType.MissionDock, SpecPrograms.UnloadBelow80.Rules),
    };

    /// <summary>
    /// One thing a player does with a program: sets one on a facility of its kind, half the time; clones the one a
    /// facility runs; writes one of the seven and runs it; or deletes one, which is refused while it is run.
    /// </summary>
    private void ChangeAProgram(out string? fault)
    {
        fault = null;
        var facilities = State.Vessel.Facilities.Where(f => f.Program is not null).ToList();
        var facility = facilities[_random.Next(facilities.Count)];
        var type = Catalog.Facility(facility.Archetype)!.Type;
        var written = State.Programs.Written.ToList();
        switch (_random.Next(6))
        {
            case 0:
                Do(new CloneProgram(facility.Program!.Value, facility.Id), out fault);
                break;
            case 1:
                var (kind, rules) = Written[_random.Next(Written.Length)];
                var same = written.Where(p => p.For == kind).ToList();
                if (!Do(same.Count < 2
                        ? new AddProgram(kind, $"Mine {State.Clock.Tick}", rules)
                        : new ChangeProgram(same[_random.Next(same.Count)].Id, rules), out fault) || fault is not null)
                {
                    break;
                }

                // Written to be run: left for a later move to pick, one factory hardly ever made parts for another.
                var ofKind = facilities.Where(f => Catalog.Facility(f.Archetype)!.Type == kind).ToList();
                Do(new SetRoomProgram(ofKind[_random.Next(ofKind.Count)].Id, State.Programs.Written.Last(p => p.For == kind).Id), out fault);
                break;
            case 2:
                if (written.Count > 0)
                {
                    Do(new DeleteProgram(written[_random.Next(written.Count)].Id), out fault);
                }

                break;
            default:
                var programs = Catalog.Programs.Concat(written).Where(p => p.For == type).ToList();
                Do(new SetRoomProgram(facility.Id, programs[_random.Next(programs.Count)].Id), out fault);
                break;
        }
    }

    private List<FacilityInstance> Docks() =>
        State.Vessel.Facilities.Where(f => Catalog.Facility(f.Archetype)!.Type == FacilityType.MissionDock).ToList();

    /// <summary>
    /// An order a player could give: any shipped item, any amount up to 10 full runs of its first recipe (or 1 to 10 of
    /// it when nothing makes it), so most orders end in a run that is not full; and for a frame one bot (<see cref="ARandomBot"/>); to its slot when it is a construction unit some unbuilt slot takes, or
    /// the bulkheads a slot still owes, half the time; and now and then with each job in another room.
    /// </summary>
    private void PlaceRandomOrder(out string? fault)
    {
        fault = null;
        var item = Catalog.Items[_random.Next(Catalog.Items.Count)].Id;
        var maker = Catalog.Schematics.All.FirstOrDefault(s => s.Output.Item == item && !s.ByRequestOnly);
        var quantity = _random.Next(1, (maker is null ? 10 : TenRuns(maker)) + 1) * (maker?.Output.Quantity ?? 1_000);
        var request = Catalog.Item(item)!.Bot ? ARandomBot(item) : new OrderRequest(new ItemAmount(item, quantity));

        var slots = State.Vessel.Facilities.Where(f => !f.Built && Catalog.Facility(f.Archetype)!.ConstructionUnit == item).ToList();
        if (slots.Count > 0 && _random.Next(2) == 0)
        {
            var slot = slots[_random.Next(slots.Count)];
            request = new OrderRequest(new ItemAmount(item, 1_000), slot.LocalStorage, slot.Id);
        }

        if (State.Vessel.Preparation is { } preparation && preparation.Material == item && _random.Next(2) == 0)
        {
            var owing = State.Vessel.Facilities.Where(f => _engine.Owed(f.Id) >= 1_000).ToList();
            if (owing.Count > 0)
            {
                var slot = owing[_random.Next(owing.Count)];
                var pieces = _random.Next(1, (int)(_engine.Owed(slot.Id) / 1_000) + 1);
                request = new OrderRequest(new ItemAmount(item, pieces * 1_000L), slot.LocalStorage, slot.Id);
            }
        }

        Place(request, _random.Next(5) == 0, out fault);
    }

    /// <summary>
    /// A new bot on a frame: the basic set of some purpose, or one time in four the bare frame, which cannot work and may be
    /// built all the same. Chosen by the bots' own numbers, so what is asked of the factories stays the seed's.
    /// </summary>
    private OrderRequest ARandomBot(ItemId frame)
    {
        var sets = Catalog.Purposes.Where(p => !ItFights || p.Id == ShippedFight.Fighting)
            .Select(p => p.BasicSet(frame)).OfType<BotBuild>().ToList();
        var build = _botRandom.Next(4) == 0 ? BotBuilds.Empty(Catalog, frame) : sets[_botRandom.Next(sets.Count)];
        return BotOrder.New(_engine.Snapshot, new BotDesign(build, null));
    }

    /// <summary>Plans and places a request, its job moved to a random built room of its kind when <paramref name="pickRooms"/>.</summary>
    private Order? Place(OrderRequest request, bool pickRooms, out string? fault)
    {
        var plan = _engine.PlanOrder(request);
        if (pickRooms && plan is { Refusal: null, Job: { } job })
        {
            var type = MaterialLedger.Recipe(Catalog, plan.Work!).RequiredFacilityType;
            var able = State.Vessel.Facilities.Where(f => f.Built && IsRoom(f) && Catalog.Facility(f.Archetype)!.Type == type).ToList();
            plan = _engine.PlanOrder(request with
            {
                Rooms = new Dictionary<SchematicId, ExecutorId> { [job.Schematic] = able[_random.Next(able.Count)].Id },
            });
        }

        if (plan.Refusal is { } refusal)
        {
            _actions.Add($"t{State.Clock.Tick} plan {request.Goal} to {request.Destination?.ToString() ?? "storage"} -> refused: {refusal}");
            fault = null;
            return null;
        }

        return Do(new PlaceOrder(plan), out fault) ? State.Orders.All[^1] : null;
    }

    /// <summary>The lots of ten full runs of a recipe on the machine that makes it.</summary>
    private int TenRuns(SchematicDefinition recipe) =>
        10 * (int)FullRun(State.Vessel.Facilities.First(f => Catalog.Facility(f.Archetype)!.Type == recipe.RequiredFacilityType), recipe);

    /// <summary>Orders some of the free Scrap recycled, up to 10 full runs of it, in a reactor the planner picks.</summary>
    private void RecycleRandomScrap(out string? fault)
    {
        fault = null;
        if (Catalog.Scrap is not { } scrap || !Catalog.Schematics.TryGet(RecycleScrap, out var recycle))
        {
            return;
        }

        var most = (int)Math.Min(TenRuns(recycle), FreeInHold(scrap) / recycle.Inputs[0].Quantity);
        if (most > 0)
        {
            var pick = _random.Next(1, most + 1);
            Place(new OrderRequest(new ItemAmount(recycle.Output.Item, pick * recycle.Output.Quantity), Recipe: RecycleScrap), false, out fault);
        }
    }

    /// <summary>What <see cref="RandomPlayResult.BotMoves"/> calls a save made while a refit's order stood at a stage.</summary>
    public static string SavedAt(RefitStage stage) => $"saved {stage}";

    /// <summary>The same of a save made while a trip to a swarm was in a phase, under way or just over.</summary>
    public static string SavedAt(MissionPhase phase) => $"saved fight {phase}";

    /// <summary>Whether a refit's order, or a trip to a swarm, stands at a stage the session has not been saved at, which it now will be.</summary>
    private bool AtAStageNotSaved()
    {
        var fresh = State.Orders.Ranked.Select(o => _witness.StageOf(_engine, o)).OfType<RefitStage>().Distinct().Select(SavedAt)
            .Concat(State.Missions.Missions.Where(m => Catalog.Stratum(m.Target)!.Field?.Swarm is not null).Select(m => m.Phase).Distinct().Select(SavedAt))
            .Where(stage => !_botMoves.ContainsKey(stage)).ToList();
        fresh.ForEach(CountBotMove);
        return fresh.Count > 0;
    }

    private void SaveAndLoad()
    {
        var text = WorldSave.Write(Catalog, State);
        var loaded = WorldSave.Read(text, Catalog, _vessel switch
        {
            PlayedVessel.Stocked => Shipped.ReadyScenarios,
            PlayedVessel.TwoBotFactories or PlayedVessel.Fighting or PlayedVessel.ShipWreck => new[] { LongWayHome },
            _ => Shipped.Scenarios,
        });
        if (!loaded.Succeeded)
        {
            throw new InvalidOperationException("the save did not load: " + string.Join("\n", loaded.Errors));
        }

        _engine = new SimulationEngine(Catalog, loaded.State!);
        _ledger = new MaterialLedger(_engine);
        _storage = Collaborators.Over(_engine.Catalog, _engine.State).Storage;
        _actions.Add($"t{State.Clock.Tick} saved and loaded");
    }

    // ------------------------------------------------------------------------------------------------
    // The finishing part.
    // ------------------------------------------------------------------------------------------------

    /// <summary>
    /// Plays on with the allowed remedies only until no order is unfinished, checking every tick as
    /// before. Answers a fault, or null once every order has finished.
    /// </summary>
    private string? Finish()
    {
        _actions.Add($"t{State.Clock.Tick} --- finishing ---");
        var start = State.Clock.Tick;
        var lastProgress = State.Clock.Tick;
        var signature = Progress();
        while (State.Orders.Ranked.Count > 0)
        {
            if (State.Clock.Tick - start >= FinishLimit)
            {
                return $"orders still unfinished after {FinishLimit} ticks of finishing";
            }

            if (Remedy() is { } fault)
            {
                return fault;
            }

            if (Tick() is { } tickFault)
            {
                return tickFault;
            }

            var now = Progress();
            if (now != signature)
            {
                signature = now;
                lastProgress = State.Clock.Tick;
            }
            else if (State.Clock.Tick - lastProgress >= StallTicks)
            {
                return $"stalled: nothing moved for {StallTicks} ticks";
            }
        }

        return null;
    }

    /// <summary>
    /// The end of a session that sent the bots out: every order that is not a bot's is called off, the bots' are finished as
    /// any are, and time runs until everybody who left is home. What is left behind then is a bot that was lost. Answers a
    /// fault, or null.
    /// </summary>
    private string? BringTheBotsHome()
    {
        _actions.Add($"t{State.Clock.Tick} --- bringing the bots home ---");
        foreach (var order in State.Orders.Ranked.Where(o => !Catalog.Item(o.Goal.Item)!.Bot).ToList())
        {
            Cancel(order, out var fault);
            if (fault is not null)
            {
                return fault;
            }
        }

        if (Finish() is { } stall)
        {
            return stall;
        }

        for (var tick = 0L; !_witness.NobodyIsAwayAtAFactory || State.Missions.Missions.Any(m => m.IsUnderWay); tick++)
        {
            if (tick == HomeLimit)
            {
                return $"not every bot is home {HomeLimit} ticks after the last order";
            }

            if (Tick() is { } fault)
            {
                return fault;
            }
        }

        return null;
    }

    /// <summary>A number that changes whenever anything is made, carried, delivered or finished.</summary>
    private long Progress()
    {
        long sum = State.Orders.All.Count(o => o.IsFinished) * 1_000_003L + State.Orders.NextOrderId * 7;
        foreach (var task in State.Tasks.All)
        {
            sum += task.LotsDone * 31L + task.MovedQuantity + task.LoadedQuantity + task.TicksDoneThisRun;
        }

        foreach (var order in State.Orders.Ranked)
        {
            sum += order.Delivered;
        }

        foreach (var mission in State.Missions.Missions)
        {
            sum += (long)mission.Phase * 13;
        }

        foreach (var room in State.Vessel.Facilities)
        {
            sum += room.SwitchOverRemaining + room.Space.Fitted + (room.Built ? 17 : 0);
        }

        return sum;
    }

    private void Count(string remedy) => _remedies[remedy] = _remedies.GetValueOrDefault(remedy) + 1;

    /// <summary>Counts a remedy used on an order, and the order it was used on.</summary>
    private void Count(string remedy, OrderId order)
    {
        Count(remedy);
        if (!_remedyOrders.TryGetValue(remedy, out var orders))
        {
            _remedyOrders[remedy] = orders = new HashSet<OrderId>();
        }

        orders.Add(order);
    }

    private Dictionary<string, int> RemedyOrderCounts() =>
        _remedyOrders.ToDictionary(r => r.Key, r => r.Value.Count);

    /// <summary>The allowed remedies, as a player who reads the rooms would apply them this tick.</summary>
    private string? Remedy()
    {
        string? fault = null;
        foreach (var order in State.Orders.Ranked.Where(o => o.Held).ToList())
        {
            Do(new ReleaseOrder(order.Id), out fault);
            Count("release", order.Id);
            if (fault is not null)
            {
                return fault;
            }
        }

        foreach (var dock in Docks().Where(d => d.Built))
        {
            var cargo = State.Vessel.Storages.First(s => s.Id == dock.LocalStorage).Stock.Any(s => s.Amount > 0);
            var unloading = Hauls(HaulPurpose.Unload).Any(h => h.Transfer.From == dock.LocalStorage);
            if (cargo && !unloading && Do(new UnloadPad(dock.Id), out fault))
            {
                Count("unload");
            }

            if (fault is not null)
            {
                return fault;
            }
        }

        if (IsOptimized && (fault = OptimizeReactors()) is not null)
        {
            return fault;
        }

        if (StorageIsFull() && Eject(out fault))
        {
            Count("eject");
        }

        if (fault is not null)
        {
            return fault;
        }

        // A room waiting for material nobody is making: mined material is supplied, a part is queued at the top, and
        // what is left, Scrap, has its order cancelled and ordered again.
        var firsts = WorkOrdered();
        foreach (var room in State.Vessel.Facilities.Where(f => f.Built && IsRoom(f)))
        {
            if (room.Wait != RoomWait.MissingMaterial || room.SomebodyIsMakingIt || room.Missing is not { } missing)
            {
                _blockedFor.Remove(room.Id);
                continue;
            }

            // Only a reading the room check accepts as true, held as long as the check takes to fail a
            // false one: a remedy any sooner would cancel the order of a room that says "nobody is
            // making it" beside a kit free in storage, and hide that stall as an ordinary re-order.
            var ticks = _blockedFor.GetValueOrDefault(room.Id) + 1;
            _blockedFor[room.Id] = ticks;
            if (ticks < FalseCauseTicks || FalseCause(room, firsts) is not null)
            {
                continue;
            }

            _blockedFor.Remove(room.Id);
            if (IsMined(missing.Item))
            {
                if ((fault = Supply(missing.Item, missing.Quantity)) is not null)
                {
                    return fault;
                }
            }
            else if (MadeByReactors(missing.Item))
            {
                // Never cancelled for: the reactor that would make it says what it lacks itself, and is
                // supplied above. A factory left waiting for what a reactor makes is a stall, and fails.
            }
            else if (firsts.GetValueOrDefault(room.Id).Order is not { } order)
            {
                // A task its program made for itself: no order waits for it.
            }
            else if (PartRecipe(missing.Item) is not null)
            {
                if (++_reorders > MostReorders)
                {
                    return $"more than {MostReorders} parts queued and new orders; the last because {room.Id} lacks {missing.Item}";
                }

                Count("parts", order.Id);
                if ((fault = QueueParts(room, missing, 0)) is not null)
                {
                    return fault;
                }

                // One at a time: what it takes may be what the next room lacks.
                break;
            }
            else if ((fault = CancelAndOrderAgain(order, $"{room.Id} lacks {missing.Item} and nobody is making it", "reorder")) is not null)
            {
                return fault;
            }
        }

        // A room told somebody is making what it lacks, when every job that makes it sits behind a room's
        // first job that waits too: the rooms wait on each other, and only the player can break it. The
        // reading is the kernel's documented one (SomebodyMakes counts a job in another room even when
        // that room is stuck), so this is a finding the measurements review reports, not a false cause
        // the check fails on. So is a promise nobody keeps: a factory whose program has a line for the part and
        // stands idle, because the question over the line is about its own work. The player queues the part at the top,
        // or for what no factory makes cancels the waiting room's first order and orders it again.
        var moving = RoomsThatWillMove();
        foreach (var room in State.Vessel.Facilities.Where(f => f.Built && IsRoom(f)))
        {
            if (room.Wait != RoomWait.MissingMaterial || !room.SomebodyIsMakingIt || room.Missing is not { } missing
                || moving.Contains(room.Id))
            {
                _cycleFor.Remove(room.Id);
                continue;
            }

            var ticks = _cycleFor.GetValueOrDefault(room.Id) + 1;
            _cycleFor[room.Id] = ticks;
            if (ticks < CycleTicks)
            {
                continue;
            }

            _cycleFor.Clear();
            if (firsts.TryGetValue(room.Id, out var first) && first.Order is { } order)
            {
                if (PartRecipe(missing.Item) is not null)
                {
                    if (++_reorders > MostReorders)
                    {
                        return $"more than {MostReorders} parts queued and new orders; the last because {room.Id} was promised {missing.Item}";
                    }

                    Count("parts (promised)", order.Id);
                    if ((fault = QueueParts(room, missing, 0)) is not null)
                    {
                        return fault;
                    }
                }
                else if ((fault = CancelAndOrderAgain(order, $"{room.Id} lacks {missing.Item}, told somebody is making it, and every maker waits behind a room's first job that waits too", "cycle")) is not null)
                {
                    return fault;
                }
            }

            break;
        }

        // A room told the reactors are making something else first. While the open orders take more metal than
        // storage can hold the need for it never ends, and a program that asks for metal first never comes to
        // Technical Materials. The player reads that on the screen and nothing else here, so a session that
        // finishes by it also shows that the sentence is enough to get out by.
        foreach (var room in State.Vessel.Facilities.Where(f => f.Built && IsRoom(f)))
        {
            if (room.Wait != RoomWait.MissingMaterial || room.Missing?.Item != DefaultVessel.TechnicalMaterials)
            {
                _behindFor.Remove(room.Id);
                continue;
            }

            // Not started again when it is told something else for a moment: a lone reactor between two batches of
            // metal is making nothing.
            if (_engine.Snapshot.Executor(room.Id)?.Room?.Help is not { Kind: HelpKind.Behind, Facilities: var named })
            {
                continue;
            }

            var ticks = _behindFor.GetValueOrDefault(room.Id) + 1;
            _behindFor[room.Id] = ticks;
            if (ticks < CycleTicks)
            {
                continue;
            }

            _behindFor.Clear();
            if ((fault = MakeTechnicalFirst(named[0], room.Id)) is not null)
            {
                return fault;
            }

            break;
        }

        // Reactors waiting on the extractor for more than it gathers in a long while: the player mines, as
        // the plan's warning said to, and they turn to the mined material by themselves.
        foreach (var room in State.Vessel.Facilities.Where(f => f.Built && IsReactor(f) && f.Wait == RoomWait.MissingMaterial))
        {
            var mined = ReadingOf(room).AnyOf.Where(IsMined).ToList();
            if (mined.Count > 0 && RecipesOf(room).Select(r => r.Output.Item).Distinct().Sum(i => Math.Max(0, StillToMake(i, room.Id))) > PassiveBacklogLimit)
            {
                if ((fault = Supply(mined[0], MinedDeposit)) is not null)
                {
                    return fault;
                }

                break;
            }
        }

        // An order whose goods are made and free in storage, with nothing on its way, for a slot that is bare
        // (finding 6 of the measurements review): the player prepares the space. Nothing else is done for
        // an order that cannot be sent; one that never finishes is a failure.
        foreach (var order in State.Orders.Ranked.ToList())
        {
            if (!CannotBeSent(order))
            {
                _unsendableFor.Remove(order.Id);
                continue;
            }

            var ticks = _unsendableFor.GetValueOrDefault(order.Id) + 1;
            _unsendableFor[order.Id] = ticks;
            if (ticks < UnsendableTicks)
            {
                continue;
            }

            _unsendableFor.Remove(order.Id);

            // A bare slot's supply line is laid only when its space is prepared, and an order for it is
            // accepted before then (finding 6): the player prepares the space.
            if (BareSlotOf(order) is { } bare)
            {
                _actions.Add($"t{State.Clock.Tick} remedy: order #{order.Id} waits on {bare.Id}, which is bare");
                if (Do(new PrepareSpace(bare.Id), out fault))
                {
                    Count("prepare", order.Id);
                }

                if (fault is not null)
                {
                    return fault;
                }
            }
        }

        // An order with no job left that waits for stock: the free stock no task asks for, for a storage order,
        // stock free to send for a slot's. Mined material is supplied, passively made material comes by
        // itself, and anything else nobody is making is cancelled and ordered again.
        foreach (var order in State.Orders.Ranked.ToList())
        {
            if (!WaitsForStock(order, out var short_))
            {
                _starvedFor.Remove(order.Id);
                continue;
            }

            var ticks = _starvedFor.GetValueOrDefault(order.Id) + 1;
            _starvedFor[order.Id] = ticks;
            if (ticks < 5)
            {
                continue;
            }

            _starvedFor.Remove(order.Id);
            var item = order.Goal.Item;
            if (IsMined(item))
            {
                fault = Supply(item, short_);
            }
            else if (!MadePassively(item) && !SomebodyMakes(null, item))
            {
                fault = CancelAndOrderAgain(order, $"order #{order.Id} waits for {short_} of {item} and nobody is making it", "reorder (stock gone)");
            }

            if (fault is not null)
            {
                return fault;
            }
        }

        return null;
    }

    /// <summary>Gives a reactor <see cref="TechnicalFirst"/>, written the first time.</summary>
    private string? MakeTechnicalFirst(ExecutorId reactor, ExecutorId waiting)
    {
        _actions.Add($"t{State.Clock.Tick} remedy: {waiting} waits for Technical Materials and is told {reactor} makes something else first");
        return PutOn(reactor, "Technical first", IsOptimized ? new[] { TechnicalFirst[0], LoadDustOnlyWhenFull } : TechnicalFirst, "program");
    }

    /// <summary>
    /// Puts every built reactor, one built while finishing included, on <see cref="OptimizedReactor"/>, once: a later remedy
    /// may have good reason to give it another.
    /// </summary>
    private string? OptimizeReactors()
    {
        foreach (var reactor in State.Vessel.Facilities.Where(f => f.Built && IsReactor(f)).Select(f => f.Id).ToList())
        {
            if (_optimized.Add(reactor) && PutOn(reactor, "Optimized", OptimizedReactor, "program (optimized)") is { } fault)
            {
                return fault;
            }
        }

        return null;
    }

    /// <summary>Puts a reactor on a program of the player's, written the first time, and counts it under <paramref name="remedy"/>.</summary>
    private string? PutOn(ExecutorId reactor, string name, IReadOnlyList<ProgramRule> rules, string remedy)
    {
        if (State.Programs.Written.All(p => p.Label != name)
            && (!Do(new AddProgram(FacilityType.MatterReactor, name, rules), out var fault) || fault is not null))
        {
            return fault;
        }

        if (Do(new SetRoomProgram(reactor, State.Programs.Written.Single(p => p.Label == name).Id), out fault))
        {
            Count(remedy);
        }

        return fault;
    }

    /// <summary>
    /// Whether an order has no job left and waits for stock it is short of, and how much: for a storage
    /// order its goal less the free stock no task asks for, for a slot's its undelivered goal when nothing of it is free. A
    /// stock order of what a reactor makes is done when its runs are home, whatever storage then holds.
    /// </summary>
    private bool WaitsForStock(Order order, out long short_)
    {
        short_ = 0;
        if (order.Held || order.Jobs.Any(j => State.Tasks.Task(j) is { IsFinished: false }))
        {
            return false;
        }

        var item = order.Goal.Item;
        if (MadeByReactors(item))
        {
            return false;
        }

        if (order.Destination is null && order.AssemblyTarget is null && !Catalog.Item(item)!.Bot)
        {
            short_ = order.Goal.Quantity - NobodyAsksFor(item);
            return short_ > 0;
        }

        if (Catalog.Item(item)!.Bot)
        {
            return false;
        }

        var carried = Hauls(HaulPurpose.Delivery).Where(h => h.ForOrder == order.Id).Sum(h => (h.Transfer.Quantity ?? 0) - h.MovedQuantity);
        short_ = order.Goal.Quantity - order.Delivered - carried;
        return short_ > 0 && FreeInHold(item) == 0;
    }

    /// <summary>Supplies mined material, as a mission would bring it: at least a trip's worth, as much as storage takes.</summary>
    private string? Supply(ItemId item, long quantity)
    {
        // Too little room for what is lacking: make room by ejecting something else first, never the
        // material being supplied, or a sliver supplied and then ejected again would go round for ever.
        var room = _engine.Room(Hold, item);
        if (room < quantity || room <= 0)
        {
            if (Eject(out var fault, except: item))
            {
                Count("eject");
            }

            return fault;
        }

        var amount = Math.Min(Math.Max(quantity, MinedDeposit), room);

        var stock = State.Vessel.Storages.First(s => s.Id == Hold).Stock;
        var at = stock.FindIndex(s => s.Item == item);
        if (at < 0)
        {
            stock.Add(new StoredItem(item, amount));
        }
        else
        {
            stock[at] = stock[at] with { Amount = stock[at].Amount + amount };
        }

        _ledger.Rebase();
        _said.Clear(); // goods put in storage by hand could be read as arriving (ruling R30)
        _actions.Add($"t{State.Clock.Tick} supplied {amount} of {item}");
        Count("supply");
        return null;
    }

    /// <summary>
    /// The rooms that will move without the player: every room not waiting for material, one whose missing material a
    /// passive source makes or the player mines (supplying it is a remedy), and, until nothing changes, one whose missing
    /// material another room that will move has in work or would come to, a factory only once it is done with what it is on:
    /// a free one that meant to would have begun. Those are the two <see cref="SomebodyMakes"/> asks by: counting every line of every program here, the player took an idle third factory for help and never broke
    /// a ring of two (issue #116). A room on <c>MissingMaterial</c> outside the set waits on rooms that wait on it, or on
    /// rooms that do.
    /// </summary>
    private HashSet<ExecutorId> RoomsThatWillMove()
    {
        var rooms = State.Vessel.Facilities.Where(f => f.Built && IsRoom(f)).ToList();
        var moving = rooms.Where(r => r.Wait != RoomWait.MissingMaterial || r.Missing is null
                || MadePassively(r.Missing.Value.Item) || IsMined(r.Missing.Value.Item))
            .ToHashSet();
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var room in rooms.Where(r => !moving.Contains(r)))
            {
                var item = room.Missing!.Value.Item;
                changed |= (OnItsWayToStorage(item)
                    || moving.Any(m => HasInWork(m, room, item) || ((IsReactor(m) || m.Batch is not null) && AnswersTheNeed(m, room, item)))) && moving.Add(room);
            }
        }

        return moving.Select(r => r.Id).ToHashSet();
    }

    /// <summary>The bare slot a slot order sends to, if its slot is bare.</summary>
    private FacilityInstance? BareSlotOf(Order order) =>
        _storage.DestinationOf(order) is { } to
            ? State.Vessel.Facilities.FirstOrDefault(f => f.LocalStorage == to && !f.Built && f.Space.State == SpaceState.Bare)
            : null;

    /// <summary>
    /// Whether a slot order's goods are all made and free in storage, nothing of it is on its way, and its
    /// slot has no room for them.
    /// </summary>
    private bool CannotBeSent(Order order)
    {
        if (order.Held || _storage.DestinationOf(order) is not { } to || to == Hold
            || Catalog.Item(order.Goal.Item)!.Bot
            || order.Jobs.Any(id => State.Tasks.Task(id) is { IsFinished: false })
            || Hauls(HaulPurpose.Delivery).Any(h => h.ForOrder == order.Id))
        {
            return false;
        }

        return FreeInHold(order.Goal.Item) > 0 && (BareSlotOf(order) is not null || _storage.RoomToSend(to, order.Goal.Item, Array.Empty<ItemAmount>()) == 0);
    }

    /// <summary>
    /// Whether something waits on full storage: a line into the hold or a passive source stopped for room
    /// (finding 2), a room reading it, an unload or a return that cannot load for room at home, or a hold
    /// full to the permille.
    /// </summary>
    private bool StorageIsFull() =>
        State.Tasks.All.Any(t => !t.IsFinished && t.Script.Action is Transfer { To: var to } && to == Hold && t.LastReason == PostponeReason.DestinationFull)
        || State.Vessel.Facilities.Any(f => f.Built && f.BlockReason == PostponeReason.DestinationFull)
        || State.Vessel.Facilities.Any(f => f.Built && f.Wait == RoomWait.StorageFull)
        || Hauls(HaulPurpose.Unload).Any(h => h.LastReason == PostponeReason.DestinationFull)
        || State.Missions.Missions.Any(m => m.Phase == MissionPhase.Unloading)
        || _storage.FillPermille(Hold) >= StorageArchetype.FullHold;

    /// <summary>
    /// Ejects a portion of something in storage, chosen as a person would: the raw materials first (Matter
    /// Mix, then void dust, then metal), which a trip or the extractor brings back; then Scrap; then a good no
    /// unfinished order counts on (its goal, or an input of a job it still has to run) and no program keeps in storage;
    /// then any good. What a program keeps it makes again: thrown out first, a written program's bulkheads took the metal
    /// the last order waited for, over and over, beside ten units nobody wanted (Stocked seed 1849, issue #116).
    /// Never what a waiting room is missing: ejecting the void dust a reactor waits on, as the extractor
    /// brings it, went round for ever (Unfinished seed 10). A counted good goes five pieces at a time.
    /// </summary>
    private bool Eject(out string? fault, ItemId? except = null)
    {
        fault = null;
        var waitedFor = State.Vessel.Facilities.Where(f => f.Built && f.Wait == RoomWait.MissingMaterial && f.Missing is not null)
            .Select(f => f.Missing!.Value.Item).ToHashSet();
        var countedOn = new HashSet<ItemId>();
        foreach (var order in State.Orders.Ranked)
        {
            countedOn.Add(order.Goal.Item);
            foreach (var id in order.Jobs)
            {
                if (State.Tasks.Task(id) is { IsFinished: false } job)
                {
                    foreach (var input in RecipeOf(job).Inputs)
                    {
                        countedOn.Add(input.Item);
                    }
                }
            }
        }

        foreach (var room in State.Vessel.Facilities.Where(f => f.Built && IsRoom(f)))
        {
            countedOn.UnionWith(ProgramPath.All(ProgramOf(room).Rules).Select(s => s.Step).OfType<SetJob>()
                .Where(j => j.Size.Kind != SizeKind.UpToNeed).Select(j => j.Product));
        }

        var goods = Catalog.Items.Where(i => !i.Bot).Select(i => i.Id).ToList();
        var choices = RawMaterials
            .Concat(Catalog.Scrap is { } scrap ? new[] { scrap } : Array.Empty<ItemId>())
            .Concat(goods.Where(i => !countedOn.Contains(i)))
            .Concat(goods)
            .Distinct()
            .Where(i => i != except && !waitedFor.Contains(i));
        foreach (var item in choices)
        {
            var free = FreeInHold(item);
            if (free > 0)
            {
                var portion = Math.Min(free, Catalog.Item(item)!.Unit == ItemUnit.Count ? CountedEjectPortion : EjectPortion);
                return Do(new EjectStock(item, portion), out fault, new Dictionary<ItemId, long> { [item] = -portion });
            }
        }

        return false;
    }

    /// <summary>
    /// Cancels an order and orders it again (<see cref="RequestAgain"/>), planned from what storage holds
    /// now, counting it under <paramref name="remedy"/>. A recycling is not cancelled while its Scrap is
    /// still coming, and is ordered again without its recipe when none is (<c>reorder (other recipe)</c>);
    /// only an order for what nothing aboard makes is not ordered again (<c>dropped (nothing makes it)</c>);
    /// a new plan refused fails the session with the refusal, because giving up on it in silence would
    /// hide a refusal a player meets (ruling R19).
    /// </summary>
    private string? CancelAndOrderAgain(Order order, string why, string remedy)
    {
        // Ruling R19, 1: an order placed on a recipe whose input nothing aboard makes (a recycling, on
        // Scrap) is not cancelled while some of that input is still coming: Scrap a cancel left in a room,
        // or on its way home. The player waits for it.
        if (UnmadeInput(order) is { } input && Coming(input) > 0)
        {
            if (_waitedOn.Add(order.Id))
            {
                _actions.Add($"t{State.Clock.Tick} waits: {why}, and {Coming(input)} of {input} is on its way");
            }

            return null;
        }

        if (++_reorders > MostReorders)
        {
            return $"more than {MostReorders} cancels and new orders; the last because {why}";
        }

        _actions.Add($"t{State.Clock.Tick} remedy: {why}");
        if (!Cancel(order, out var fault))
        {
            return fault ?? $"the cancel of #{order.Id} was refused";
        }

        if (fault is not null)
        {
            return fault;
        }

        if (RequestAgain(order) is not { } request)
        {
            Count(remedy, order.Id);
            return null;
        }

        // A new plan refused is not given up on: the session fails with the refusal's reason, so a
        // refusal a player would meet is reported, not excused.
        var plan = _engine.PlanOrder(request);
        var goal = request.Goal;
        if (plan.Refusal is { } refusal)
        {
            return $"order #{order.Id} was cancelled to be ordered again ({remedy}: {why}), and its new plan, {request.Goal} to {request.Destination?.ToString() ?? "storage"}, was refused: {refusal}";
        }

        // Ruling R19, 3: only an order whose goal nothing aboard makes (Scrap itself, finding 5) is
        // dropped; there is nothing to order again.
        if (request is { Design: null, Refit: null } && NothingMakes(goal.Item) && NobodyAsksFor(goal.Item) < goal.Quantity)
        {
            _actions.Add($"t{State.Clock.Tick} not ordered again: nothing aboard makes {goal.Item}");
            Count(remedy, order.Id);
            Count("dropped (nothing makes it)", order.Id);
            return null;
        }

        // Ruling R19, 2: an order whose recipe is short of what nothing aboard makes, with none of it
        // coming (above), is ordered again without the recipe, an ordinary plan, keeping its rooms where
        // the new plan can use them. It must then finish like any order.
        var counted = remedy;
        if (request.Recipe is not null && plan.Takes.Any(t => t.Lacked > 0 && NothingMakes(t.Item)))
        {
            request = request with { Recipe = null };
            plan = _engine.PlanOrder(request);
            if (plan.Refusal is { } other)
            {
                return $"order #{order.Id} was cancelled to be ordered again ({remedy}: {why}) without its recipe, and its new plan, {request.Goal} to {request.Destination?.ToString() ?? "storage"}, was refused: {other}";
            }

            counted = "reorder (other recipe)";
        }

        Count(counted, order.Id);
        Do(new PlaceOrder(plan), out fault);
        return fault;
    }

    /// <summary>Whether nothing aboard makes an item: not mined, not made passively, and no recipe's output (Scrap).</summary>
    private bool NothingMakes(ItemId item) =>
        !IsMined(item) && !MadePassively(item) && !Catalog.Schematics.All.Any(s => s.Output.Item == item);

    /// <summary>The first input nothing aboard makes of the recipe an order was placed with, or null.</summary>
    private ItemId? UnmadeInput(Order order) =>
        _requests.TryGetValue(order.Id, out var asked) && asked.Recipe is { } recipe
            ? Catalog.Schematics.Get(recipe).Inputs.Select(i => (ItemId?)i.Item).FirstOrDefault(i => NothingMakes(i!.Value))
            : null;

    /// <summary>
    /// How much of an item is on its way to storage without the player: Scrap a cancel left waiting in a
    /// room, and what returns home still carry, unloaded or aboard.
    /// </summary>
    private long Coming(ItemId item) =>
        (item == Catalog.Scrap ? State.Vessel.Facilities.Sum(f => f.PendingScrap) : 0)
        + Hauls(HaulPurpose.Return).Where(h => h.Transfer.Item == item).Sum(h => (h.Transfer.Quantity ?? 0) - h.MovedQuantity);

    /// <summary>
    /// What a cancelled order is ordered again as: the same goal for a storage order, the same refit unless its bot has it
    /// already, the same design for a bot not made yet, and for a slot's what is not delivered or on its way, no more than
    /// the slot is still owed; null when nothing is left to order.
    /// </summary>
    private OrderRequest? RequestAgain(Order order)
    {
        var goal = order.Goal;
        if (_requests.GetValueOrDefault(order.Id) is { Refit: { } wanted } refit)
        {
            return State.Bots.Bots.Any(b => b.Id == wanted.Bot && b.Build == wanted.To) ? null : refit;
        }

        if (_requests.GetValueOrDefault(order.Id) is { Design: not null } bot)
        {
            // A bot made, on its way or waiting to be put down, lands in the hangar after the cancel too, so it is not
            // ordered again: the second would be refused for want of the place the first one has.
            var job = State.Tasks.Task(order.Jobs.Single());
            return job is null || job.LotsDone > 0 || job.RunAwaitingDeposit ? null : bot;
        }

        if (order.Destination is not null || order.AssemblyTarget is not null)
        {
            var carried = Hauls(HaulPurpose.Delivery).Where(h => h.ForOrder == order.Id).Sum(h => (h.Transfer.Quantity ?? 0) - h.MovedQuantity);
            var left = goal.Quantity - order.Delivered - carried;
            if (State.Vessel.Preparation is { } preparation && preparation.Material == goal.Item && order.AssemblyTarget is { } slot)
            {
                left = Math.Min(left, _engine.Owed(slot) + (order.IsFinished ? 0 : goal.Quantity - order.Delivered - carried));
            }

            goal = goal with { Quantity = left };
        }

        // The recipe and rooms the order was placed with are kept, so the order placed again is the one
        // cancelled, planned from what storage holds now.
        var asked = _requests.GetValueOrDefault(order.Id);
        return goal.Quantity > 0 ? new OrderRequest(goal, order.Destination, order.AssemblyTarget, asked?.Recipe, asked?.Rooms) : null;
    }

    // ------------------------------------------------------------------------------------------------
    // What a failure prints.
    // ------------------------------------------------------------------------------------------------

    private string Describe()
    {
        var text = new StringBuilder();
        foreach (var room in State.Vessel.Facilities.Where(f => f.Built && IsRoom(f)))
        {
            text.AppendLine($"  room {room.Id}: {room.Wait} missing {room.Missing?.ToString() ?? "-"} somebody {room.SomebodyIsMakingIt}"
                + $" batch {(room.Batch is { } b ? $"job {b.Job} {b.StartedLots}/{b.Lots}" : "-")} scrap {room.PendingScrap}"
                + $" current {room.Current?.ToString() ?? "-"} changeover {room.SwitchOverRemaining} program {room.Program}"
                + $" holds [{string.Join(", ", State.Vessel.Storages.First(s => s.Id == room.LocalStorage).Stock.Where(s => s.Amount > 0).Select(s => $"{s.Item} {s.Amount}"))}]");
        }

        foreach (var order in State.Orders.Ranked)
        {
            text.AppendLine($"  order #{order.Id} {order.Goal} to {order.Destination?.ToString() ?? "storage"} held {order.Held} delivered {order.Delivered} jobs ["
                + string.Join(", ", order.Jobs.Select(j => State.Tasks.Task(j) is { } t ? $"{t.Id} {RecipeOf(t).Id}@{t.ExecutorId} {t.LotsDone}/{t.Lots}{(t.IsFinished ? " done" : "")}" : $"{j} gone")) + "]");
        }

        foreach (var haul in State.Tasks.All.Where(t => t.Purpose != HaulPurpose.None && !t.IsFinished))
        {
            text.AppendLine($"  haul {haul.Id} {haul.Purpose} {haul.Transfer.Item} {haul.Transfer.From}->{haul.Transfer.To} {haul.LoadedQuantity}/{haul.MovedQuantity}/{haul.Transfer.Quantity} on {haul.ExecutorId} last {haul.LastReason} room there {_storage.RoomForHaul(haul.Transfer.To, haul.Transfer.Item)}");
        }

        foreach (var slot in State.Vessel.Facilities.Where(f => !f.Built || f.Space.State != SpaceState.Ready))
        {
            var buffer = State.Vessel.Storages.First(st => st.Id == slot.LocalStorage);
            text.AppendLine($"  slot {slot.Id}: built {slot.Built} space {slot.Space.State} owed {_engine.Owed(slot.Id)}"
                + $" buffer [{string.Join(", ", buffer.Stock.Where(st => st.Amount > 0).Select(st => $"{st.Item} {st.Amount}"))}]");
        }

        text.Append($"  hold [{string.Join(", ", State.Vessel.Storages.First(s => s.Id == Hold).Stock.Where(s => s.Amount > 0).Select(s => $"{s.Item} {s.Amount}"))}] fill {_storage.FillPermille(Hold)}");
        return text.ToString();
    }
}
