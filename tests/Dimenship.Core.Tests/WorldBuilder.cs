using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Programs;
using Dimenship.Core.Trips;

namespace Dimenship.Core.Tests;

/// <summary>
/// Builds a catalog and a scenario for a test without spelling out the parts the test does not
/// care about. Declaration order is preserved throughout, because that order is the simulation's
/// determinism contract and a builder that reordered anything would hide it.
/// <para>
/// Each executor gets an archetype of its own, named for it. A test that says "a refinery working
/// at 100 a tick" means that machine, and sharing one archetype between two would make them quietly
/// interdependent — change one number and the other moves.
/// </para>
/// <para>
/// Nothing here goes through the JSON loader. Its rules — id patterns, placements, unique cells —
/// are the loader's business and are tested against the loader; a test about postponement should
/// not have to author a grid.
/// </para>
/// </summary>
internal sealed class WorldBuilder
{
    public static readonly ItemId Ore = new("ore");
    public static readonly ItemId Alloy = new("alloy");
    public static readonly ItemId Chip = new("chip");
    public static readonly StorageId Hold = new("hold");

    private readonly List<ItemDefinition> _items = new();
    private readonly HashSet<ItemId> _unitsChosen = new();
    private readonly HashSet<ItemId> _constructionUnits = new();
    private readonly List<SchematicDefinition> _schematics = new();
    private readonly List<SchematicId> _unlocked = new();
    private readonly List<StorageArchetype> _storageArchetypes = new();
    private readonly List<FacilityArchetype> _facilityArchetypes = new();
    private readonly List<TransportArchetype> _transportArchetypes = new();
    private readonly List<PowerSinkDefinition> _sinks = new();
    private readonly List<StratumDefinition> _strata = new();
    private readonly List<FittingDefinition> _fittings = new();
    private readonly List<PurposeDefinition> _purposes = new();
    private readonly List<FacilityProgram> _swarmPrograms = new();
    private readonly List<FacilityProgram> _ownPrograms = new();

    /// <summary>The kinds of target, <c>rock</c> with its <c>load</c> as shipped, so a field test needs no kinds of its own.</summary>
    private readonly List<TargetKind> _targetKinds = new()
    {
        new TargetKind(new TargetKindId("rock"), "Rock",
            new[] { new TargetProperty("load", "load", PropertyType.Number, "kg", Array.Empty<string>()) }),
    };

    private readonly List<ScenarioStorage> _storages = new();
    private readonly List<ScenarioFacility> _facilities = new();
    private readonly List<ScenarioRoute> _routes = new();
    private readonly List<PowerSinkId> _vesselSinks = new();
    private readonly List<ScenarioTransfer> _transfers = new();

    /// <summary>What a machine's run delivers until its recipes are all known, which is when the catalog is built.</summary>
    private const long DearestRecipe = -1;

    private ItemId? _scrap;
    private long _energyCapacity = 1_000_000;
    private int _cell;
    private bool _storyLocks;
    private readonly HashSet<string> _toFind = new();
    private ComputerDefinition? _computer;
    private ScenarioUnfinished? _unfinished;

    /// <summary>
    /// Opens the named facilities as bare hull, paid for in <paramref name="material"/> at the
    /// listed prices; <paramref name="linesLeftUnbuilt"/> are the lines preparation never builds.
    /// </summary>
    public WorldBuilder Unfinished(
        ItemId material, long[] prices, BareSlot[] slots, params ExecutorId[] linesLeftUnbuilt)
    {
        _unfinished = new ScenarioUnfinished(material, prices, linesLeftUnbuilt, slots);
        return this;
    }

    /// <summary>Turns the scenario's story locks on, so a site with an <c>unlock</c> waits for its flag.</summary>
    public WorldBuilder StoryLocks()
    {
        _storyLocks = true;
        return this;
    }

    /// <summary>The tactics and the kinds' properties of these ids have to be found, as a <c>find</c> in content says it.</summary>
    public WorldBuilder ToFind(params string[] ids)
    {
        _toFind.UnionWith(ids);
        return this;
    }

    /// <summary>What a cancel turns a run into. With none, a run being made is finished instead.</summary>
    public WorldBuilder Scrap(ItemId item)
    {
        _scrap = item;
        return Item(item);
    }

    public WorldBuilder Energy(long capacity)
    {
        _energyCapacity = capacity;
        return this;
    }

    /// <summary>The vessel's computer. With none, which is what a world has unless a test says otherwise, no micro-core is counted.</summary>
    public WorldBuilder Computer(
        long capacity, long powerDraw = 0, long powerPerCore = 0, long perProgramStep = 0, long simulation = 1000, long research = 1000,
        long scanTicks = 600, string? scanUnlock = null)
    {
        _computer = new ComputerDefinition(
            new ComputerId("computer"), "Computer", capacity, powerDraw, powerPerCore, perProgramStep, simulation, research,
            new ComputerScan(scanTicks, scanUnlock));
        return this;
    }

    public WorldBuilder Item(
        ItemId id, long holdCapacity = 1_000_000, bool bot = false, ItemUnit? unit = null,
        FrameDefinition? frame = null, string? label = null)
    {
        // Kilograms, as the shipped materials are, except what is counted: a bot, and an item some
        // facility names as its construction unit (settled in Catalog(), since the facility is added
        // after its item). A test whose item is counted for another reason, such as the preparation
        // bulkhead, passes the unit.
        if (unit is not null)
        {
            _unitsChosen.Add(id);
        }

        // Every bot has a frame, as the loader requires, so a test that says nothing of one still has a bot that can be fitted.
        _items.Add(new ItemDefinition(
            id, label ?? id.Value, holdCapacity, unit ?? (bot ? ItemUnit.Count : ItemUnit.Kilogram), bot,
            Frame: bot ? frame ?? Frame(char.ToUpperInvariant(id.Value[0])) : null));
        return this;
    }

    /// <summary>What a bot of <see cref="Worker"/>'s is for where a test does not care: no program is for it, and it targets nothing.</summary>
    public static readonly PurposeId Work = new("work");

    /// <summary>
    /// A bot a timed site can take: one with a tool for <paramref name="purpose"/>, which is declared with the basic set that
    /// makes it so. A site takes bots by what their tool is for, so a test of a launch needs a bot that has one.
    /// </summary>
    public WorldBuilder Worker(ItemId id, long holdCapacity = 1_000_000, PurposeId? purpose = null)
    {
        var work = purpose ?? Work;
        var tool = new FittingId($"{id.Value}_tool");
        Item(id, holdCapacity, bot: true);
        Fitting(Tool(tool, work));
        return Purpose(new PurposeDefinition(
            work, work.Value, char.ToUpperInvariant(work.Value[0]), Array.Empty<TargetKindId>(),
            new[] { BotBuilds.Empty(id, _items[^1].Frame!).With("tool", tool) }));
    }

    /// <summary>
    /// A bot that works a rock field and can do exactly these numbers, with the fittings that make it so and a basic set of the
    /// one <c>mining</c> purpose, so that one enrolled is fitted (<see cref="MinerBuild"/>). A trip's numbers are worked out
    /// from parts, and a test that wants a round one should not have to author the sum.
    /// </summary>
    public WorldBuilder Miner(
        ItemId id, long carries, long cutsPerTick, long acceleration, long turnTicks, long holdCapacity = 1_000_000)
    {
        var rock = new[] { new TargetKindId("rock") };
        var purpose = new PurposeId("mining");
        Flier(id, purpose, carries, cutsPerTick, acceleration, turnTicks, holdCapacity);

        var at = _purposes.FindIndex(p => p.Id == purpose);
        if (at < 0)
        {
            return Purpose(new PurposeDefinition(purpose, "Mining", 'M', rock, new[] { MinerBuild(id) }));
        }

        _purposes[at] = _purposes[at] with { BasicSets = _purposes[at].BasicSets.Append(MinerBuild(id)).ToList() };
        return this;
    }

    private void Flier(
        ItemId id, PurposeId purpose, long carries, long cutsPerTick, long acceleration, long turnTicks,
        long holdCapacity = 1_000_000, WeaponPart? weapon = null, long? strength = null)
    {
        // Two fittings of a kilogram each in the space the load leaves, and three kilograms in all for the force to move.
        Item(id, holdCapacity, bot: true,
            frame: Frame(char.ToUpperInvariant(id.Value[0]), volume: carries + 2_000, mass: 1_000));
        Fitting(Tool(LaserOf(id), purpose) with { Tool = new ToolPart(purpose, cutsPerTick, weapon), Strength = strength });
        Fitting(Thruster(ThrusterOf(id), force: acceleration * 3, turnTicks) with { Strength = strength });
    }

    /// <summary>What a bot of <see cref="Miner"/>'s is fitted with.</summary>
    public static BotBuild MinerBuild(ItemId id) => BotBuilds.Empty(id, Frame('A')).With("tool", LaserOf(id)).With("thruster", ThrusterOf(id));

    /// <summary>
    /// A bot for a field with a swarm: a miner's numbers and a gun for a laser, of the purpose <c>combat</c>, which targets
    /// rocks and scrap too, so that one bot can be asked to do all three. One that <paramref name="carries"/> nothing has no
    /// hold at all. Its gun and its thruster each take <paramref name="strength"/>.
    /// </summary>
    public WorldBuilder Fighter(
        ItemId id, long acceleration, WeaponPart weapon, long strength, long carries = 0, long cutsPerTick = 0)
    {
        var purpose = new PurposeId("combat");
        Flier(id, purpose, carries, cutsPerTick, acceleration, turnTicks: 1, weapon: weapon, strength: strength);
        return Purpose(new PurposeDefinition(
            purpose, "Fighting", 'F', new[] { new TargetKindId("enemy"), new TargetKindId("rock"), new TargetKindId("scrap") },
            new[] { MinerBuild(id) }) { Tactics = Tactics.Select(t => t.Id).ToList() });
    }

    /// <summary>The kernel's four ways of flying a fight, by the ids the shipped catalog has for them. Every built catalog has them.</summary>
    public static readonly TacticDefinition[] Tactics =
    {
        new(new TacticId("head_on"), "head on", Maneuver.HeadOn, Range: new RangeLimits(50, 120)),
        new(new TacticId("circle"), "circle", Maneuver.Circle, Range: new RangeLimits(50, 120)),
        new(new TacticId("break_distance"), "break distance", Maneuver.BreakDistance), new(new TacticId("retreat"), "retreat", Maneuver.Retreat),
    };

    /// <summary>A program beside the shipped ones, for a purpose none of those is for: a bot keeps one from the start.</summary>
    public WorldBuilder Program(FacilityProgram program)
    {
        _ownPrograms.Add(program);
        return this;
    }

    /// <summary>A program for a swarm to run, in the list the player reads nothing of.</summary>
    public WorldBuilder SwarmProgram(FacilityProgram program)
    {
        _swarmPrograms.Add(program);
        return this;
    }

    private static FittingId LaserOf(ItemId id) => new($"{id.Value}_laser");

    private static FittingId ThrusterOf(ItemId id) => new($"{id.Value}_thruster");

    /// <summary>
    /// A frame with the shipped frames' five sockets, which costs nothing unless a test says otherwise. Volume and mass are
    /// the Hauler's, so shipped-sized fittings go in it.
    /// </summary>
    public static FrameDefinition Frame(
        char letter, long volume = 2_400_000, long mass = 1_400_000, long power = 0, long energy = 0,
        params ItemAmount[] cost) =>
        new(letter, volume, mass, power, cost, new EnergyAmount(energy), new[]
        {
            new SocketDefinition("tool", SocketKind.Tool),
            new SocketDefinition("thruster", SocketKind.Thruster),
            new SocketDefinition("power", SocketKind.Power),
            new SocketDefinition("sensor", SocketKind.Sensor),
            new SocketDefinition("defense", SocketKind.Defense),
        });

    /// <summary>A tool that draws nothing and costs nothing unless a test says otherwise.</summary>
    public static FittingDefinition Tool(
        FittingId id, PurposeId purpose, long cutsPerTick = 0, long volume = 1000, long mass = 1000, long power = 0,
        params ItemAmount[] cost) =>
        Fitted(id, SocketKind.Tool, volume, mass, power, cost) with { Tool = new ToolPart(purpose, cutsPerTick) };

    public static FittingDefinition Thruster(
        FittingId id, long force, long turnTicks = 1, long volume = 1000, long mass = 1000, long power = 0,
        params ItemAmount[] cost) =>
        Fitted(id, SocketKind.Thruster, volume, mass, power, cost) with { Thruster = new ThrusterPart(force, turnTicks) };

    public static FittingDefinition Core(
        FittingId id, long power, long volume = 1000, long mass = 1000, params ItemAmount[] cost) =>
        Fitted(id, SocketKind.Power, volume, mass, power, cost);

    /// <summary>
    /// Armour that weighs nothing and takes no room, so that a bot with it flies and carries as one without and only the
    /// damage differs.
    /// </summary>
    public static FittingDefinition Armour(FittingId id, long strength) =>
        Fitted(id, SocketKind.Defense, 0, 0, 0, Array.Empty<ItemAmount>()) with { Strength = strength };

    private static FittingDefinition Fitted(FittingId id, SocketKind kind, long volume, long mass, long power, ItemAmount[] cost) =>
        new(id, id.Value, kind, volume, mass, power, cost, new EnergyAmount(0), null, null);

    public WorldBuilder Fitting(FittingDefinition fitting)
    {
        _fittings.Add(fitting);
        return this;
    }

    public WorldBuilder Purpose(PurposeDefinition purpose)
    {
        _purposes.Add(purpose);
        return this;
    }

    /// <summary>Another kind of target beside the shipped <c>rock</c>, for a test of a property rocks do not carry.</summary>
    public WorldBuilder TargetKind(TargetKind kind)
    {
        _targetKinds.Add(kind);
        return this;
    }

    public WorldBuilder Storage(
        StorageId id, long capacityPermille = StorageArchetype.FullHold, params ItemAmount[] initial)
    {
        var archetype = new StorageArchetypeId($"{id.Value}_kind");
        _storageArchetypes.Add(new StorageArchetype(archetype, id.Value, capacityPermille));
        _storages.Add(new ScenarioStorage(id, archetype, null, initial, Cell()));
        return this;
    }

    public WorldBuilder Schematic(
        SchematicId id,
        ItemAmount output,
        FacilityType facility,
        long energy = 0,
        bool unlocked = true,
        bool byRequestOnly = false,
        params ItemAmount[] inputs)
    {
        _schematics.Add(new SchematicDefinition
        {
            Id = id,
            Output = output,
            Inputs = inputs,
            Energy = new EnergyAmount(energy),
            RequiredFacilityType = facility,
            ByRequestOnly = byRequestOnly,
        });

        if (unlocked)
        {
            _unlocked.Add(id);
        }

        return this;
    }

    /// <summary>
    /// A machine. A run takes a tick unless a test says otherwise, and delivers what its dearest recipe takes, so that a test
    /// about something else has runs of one lot and of the length it wrote. A test about how much a run makes gives
    /// <paramref name="runEnergy"/>.
    /// </summary>
    public WorldBuilder Producer(
        ExecutorId id,
        FacilityType type,
        SchematicId? initialSchematic,
        long runTicks = 1,
        long? runEnergy = null,
        long standingDraw = 0,
        long switchOverTicks = 0,
        StorageId? storage = null,
        bool commandable = true,
        bool builtAtStart = true,
        ItemId? constructionUnit = null,
        string purpose = "Test facility.",
        long? craftHold = null,
        StorageId? hangar = null,
        int? craftBays = null,
        long coresStanding = 0,
        long coresWorking = 0)
    {
        var archetype = new FacilityArchetypeId($"{id.Value}_kind");
        if (constructionUnit is { } built)
        {
            _constructionUnits.Add(built);
        }

        _facilityArchetypes.Add(new FacilityArchetype(
            archetype, id.Value, type, type == FacilityType.MissionDock ? null : new MachineRun(runTicks, runEnergy ?? DearestRecipe), standingDraw, switchOverTicks,
            BufferPermille: StorageArchetype.FullHold, commandable, constructionUnit, purpose, craftHold,
            // A dock authors its bays, as the loader requires, so a test-built one is no exception.
            craftBays ?? (type == FacilityType.MissionDock ? 2 : null))
        {
            CoresStanding = coresStanding,
            CoresWorking = coresWorking,
        });

        _facilities.Add(new ScenarioFacility(
            id, archetype, null, storage ?? Hold, initialSchematic, builtAtStart, Cell())
        {
            Hangar = hangar,
        });

        return this;
    }

    public WorldBuilder Transport(
        ExecutorId id,
        StorageId from,
        StorageId to,
        long throughputPerTick,
        long standingDraw = 0,
        bool builtAtStart = true,
        long lengthTicks = 1)
    {
        var archetype = new TransportArchetypeId($"{id.Value}_kind");
        _transportArchetypes.Add(new TransportArchetype(
            archetype, id.Value, throughputPerTick, standingDraw));

        // One tick long unless a test says otherwise: the shortest belt there is, so a test about
        // something other than travel time pays for one tick of it and no more.
        _routes.Add(new ScenarioRoute(id, archetype, null, from, to, lengthTicks, builtAtStart));
        return this;
    }

    public WorldBuilder Transfer(
        ItemId item, long? quantity, StorageId from, StorageId to, ExecutorId executor)
    {
        _transfers.Add(new ScenarioTransfer(item, quantity, from, to, executor));
        return this;
    }

    public WorldBuilder Sink(string id, long draw)
    {
        var sink = new PowerSinkId(id);
        _sinks.Add(new PowerSinkDefinition(sink, id, draw));
        _vesselSinks.Add(sink);
        return this;
    }

    /// <summary>
    /// A site an expedition can go to. Energy and hazard are zero: the kernel reads neither
    /// (<see cref="StratumDefinition"/> says why), so a test that set them would be asserting nothing.
    /// It takes bots of <paramref name="purpose"/>, or none where that is null. The bot limit is one unless a test says
    /// otherwise, as step A's one-bot launch was.
    /// </summary>
    public WorldBuilder Stratum(
        StratumId id, MissionKind kind, PurposeId? purpose,
        IReadOnlyList<ItemAmount> yields, long transitTicks, long workTicks, int botLimit = 1, string? unlock = null)
    {
        _strata.Add(new StratumDefinition(
            id, id.Value, kind, purpose, yields, transitTicks, workTicks, 0, 0, botLimit, Unlock: unlock));
        return this;
    }

    /// <summary>A rock field site (seeded rock field spec, Decision 2): its yield is the least a field of it holds.</summary>
    public WorldBuilder Stratum(
        StratumId id, MissionKind kind, PurposeId? purpose,
        ItemId yield, long transitTicks, FieldRules field, int botLimit = 1)
    {
        _strata.Add(new StratumDefinition(
            id, id.Value, kind, purpose, new[] { new ItemAmount(yield, field.LeastTotal) }, transitTicks, null, 0, 0, botLimit, Field: field));
        return this;
    }

    /// <summary>
    /// Makes a site already declared one a scan has to find, good for <paramref name="goodForTicks"/> once it is. After
    /// <see cref="Stratum(StratumId, MissionKind, PurposeId?, IReadOnlyList{ItemAmount}, long, long, int, string?)"/>, so that every
    /// kind of site may be found and neither of its two forms takes another parameter.
    /// </summary>
    public WorldBuilder Found(StratumId site, long goodForTicks, StratumId? after = null)
    {
        var at = _strata.FindIndex(s => s.Id == site);
        _strata[at] = _strata[at] with { Scan = new SiteScan(goodForTicks, after) };
        return this;
    }

    /// <summary>Unlocks a schematic the builder did not declare, to exercise the world's check.</summary>
    public WorldBuilder Unlock(SchematicId schematic)
    {
        _unlocked.Add(schematic);
        return this;
    }

    private long Dearest(FacilityType type) =>
        Math.Max(1, _schematics.Where(s => s.RequiredFacilityType == type).Select(s => s.Energy.Value).DefaultIfEmpty().Max());

    public ContentCatalog Catalog() =>
        new(
            "test",
            new SchematicCatalog(_schematics),
            _items.Select(item => _constructionUnits.Contains(item.Id) && !_unitsChosen.Contains(item.Id)
                ? item with { Unit = ItemUnit.Count }
                : item).ToList(),
            _storageArchetypes,
            _facilityArchetypes.Select(f => f.Run is { Energy: DearestRecipe } run ? f with { Run = run with { Energy = Dearest(f.Type) } } : f).ToList(),
            _transportArchetypes,
            _sinks,
            Array.Empty<ReactorArchetype>(),
            _strata,
            Programs().Concat(_ownPrograms).ToList())
        {
            TargetKinds = _targetKinds
                .Select(k => k with { Properties = k.Properties.Select(p => _toFind.Contains(p.Id) ? p with { ToFind = true } : p).ToList() }).ToList(),
            Tactics = Tactics.Select(t => t with { ToFind = _toFind.Contains(t.Id.Value) }).ToList(),
            Fittings = _fittings,
            Purposes = _purposes,
            SwarmPrograms = _swarmPrograms,
            Computers = _computer is null ? Array.Empty<ComputerDefinition>() : new[] { _computer },
            Scrap = _scrap,
        };

    /// <summary>
    /// The shipped programs: every facility starts on the first of its kind, so a built world needs them as a
    /// loaded one does. The factory's and the pad's are the design's own (<see cref="SpecPrograms"/>). The
    /// reactor's names items, and a built world has its own, so it is the same program over them: queued work, then for each
    /// item a reactor makes, in declaration order, what is needed of it, loaded from the first of its
    /// recipes' inputs that storage covers.
    /// <c>FacilityProgramTests.TheTestBuilder_CarriesTheShippedPrograms</c> holds them to the file.
    /// </summary>
    private IReadOnlyList<FacilityProgram> Programs()
    {
        var recipes = _schematics.Where(s => s.RequiredFacilityType == FacilityType.MatterReactor && !s.ByRequestOnly).ToList();
        var needs = recipes.Select(r => r.Output.Item).Distinct().Reverse().Aggregate(
            (Branch?)null,
            (after, item) => SpecPrograms.If(
                SpecPrograms.Needed(item), new RuleStep[] { new SetJob(item, SpecPrograms.UpToNeed(10)) }, after is null ? null : new RuleStep[] { after }));
        var job = SpecPrograms.If(
            new FactHolds(Fact.HasOrderedWork), new RuleStep[] { new TakeOrderedWork(SpecPrograms.FullRuns(10)) },
            needs is null ? null : new RuleStep[] { needs });
        Branch? source = null;
        foreach (var item in recipes.Where(r => r.Inputs.Count > 0).Select(r => r.Inputs[0].Item).Distinct().Reverse())
        {
            source = SpecPrograms.If(
                new StockCovers(item, 1), new RuleStep[] { new LoadJob(item) }, source is null ? null : new RuleStep[] { source });
        }

        return new[]
        {
            SpecPrograms.Basic,
            SpecPrograms.FullLoad,
            SpecPrograms.BasicReactor with
            {
                Rules = new[]
                {
                    SpecPrograms.Job(SpecPrograms.If(new FactHolds(Fact.HasNoJob), new RuleStep[] { job })),
                    SpecPrograms.Load(SpecPrograms.If(new FactHolds(Fact.JobNeedsMaterial), new RuleStep[]
                    {
                        SpecPrograms.If(
                            new FactHolds(Fact.JobIsOrderedWork), new RuleStep[] { new LoadJob(null) },
                            source is null ? null : new RuleStep[] { source }),
                    })),
                },
            },
            SpecPrograms.Empty,
            SpecPrograms.NearestRock,
        };
    }

    public Scenario Scenario() =>
        new(
            "test",
            "Test Vessel",
            _energyCapacity,
            _storages.Count > 0 ? _storages[0].Id : Hold,
            _storages.Select(s => s with { Initial = s.Initial.Select(i => i with { Quantity = i.Quantity - WholeBots(s, i) * 1_000 })
                .Where(i => i.Quantity > 0).ToList() }).ToList(),
            _facilities,
            _routes,
            new NodePlacement(-1, 0, "P"),
            _vesselSinks,
            _unlocked,
            _transfers)
        {
            StoryLocks = _storyLocks,
            Unfinished = _unfinished,
            Computing = _computer is null ? null : new ScenarioComputing(new NodePlacement(-2, 0, "C"), _computer.Id),
            Bots = _storages.SelectMany(s => s.Initial.SelectMany(i =>
                Enumerable.Repeat(i.Item, (int)WholeBots(s, i)).Select(kind => new ScenarioBot(s.Id, Simulation.Roster.Usual(Catalog(), kind))))).ToList(),
        };

    /// <summary>
    /// The whole bots a storage opens with where it is a hangar, which a scenario names one by one: a test gives the hangar
    /// two bots as stock, and it is their builds that are filled in here (<see cref="Simulation.Roster.Usual"/>). The part of a bot
    /// over whole ones stays stock, a unit half put down.
    /// </summary>
    private long WholeBots(ScenarioStorage storage, ItemAmount held) =>
        _facilities.Any(f => f.Hangar == storage.Id) && _items.Any(i => i.Bot && i.Id == held.Item) ? held.Quantity / 1_000 : 0;

    /// <summary>
    /// The world as the seeder opens it, and nothing written onto it afterwards: a built passive
    /// source (<c>commandable: false</c>) set up for a recipe works it as its standing order, and a
    /// line carries the hauls the scenario authors. Writing other work onto a queue was how the old
    /// executor's tests chose among tasks, and it went with that executor (ruling R31, Task 12 fix round 1).
    /// </summary>
    /// <remarks>
    /// Bots standing elsewhere than a hangar, which no scenario can open with, are units a run has just made: each is given
    /// the design it would have come with, or its landing would find nobody to be.
    /// </remarks>
    public WorldState State()
    {
        var catalog = Catalog();
        var state = ScenarioSeeder.Seed(catalog, Scenario());
        var hangar = _facilities.Select(f => f.Hangar).FirstOrDefault(h => h is not null);
        foreach (var made in state.Vessel.Storages.SelectMany(s => s.Stock).Where(s => hangar is not null && catalog.Item(s.Item) is { Bot: true })
            .GroupBy(s => s.Item))
        {
            var home = state.Bots.Bots.Count(b => b.Kind == made.Key);
            for (var i = 0; i < made.Sum(s => s.Amount) / 1_000 - home; i++)
            {
                state.Bots.Homebound.Add(new Homebound(hangar!.Value, made.Key, new BotDesign(Simulation.Roster.Usual(catalog, made.Key), null), null));
            }
        }

        return state;
    }

    public SimulationEngine Engine() => new(Catalog(), State());

    /// <summary>A cell per node, on one row. No test here asserts a layout.</summary>
    private NodePlacement Cell() => new(_cell++, 0, string.Empty);
}
