using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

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

    private readonly List<ScenarioStorage> _storages = new();
    private readonly List<ScenarioFacility> _facilities = new();
    private readonly List<ScenarioRoute> _routes = new();
    private readonly List<PowerSinkId> _vesselSinks = new();
    private readonly List<ScenarioTransfer> _transfers = new();
    private readonly List<(SchematicId Schematic, int? Runs, ExecutorId Executor)> _queued = new();

    private long _energyCapacity = 1_000_000;
    private int _cell;
    private bool _storyLocks;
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

    public WorldBuilder Energy(long capacity)
    {
        _energyCapacity = capacity;
        return this;
    }

    public WorldBuilder Item(
        ItemId id, long holdCapacity = 1_000_000, bool bot = false, ItemUnit? unit = null)
    {
        // Kilograms, as the shipped materials are, except what is counted: a bot, and an item some
        // facility names as its construction unit (settled in Catalog(), since the facility is added
        // after its item). A test whose item is counted for another reason, such as the preparation
        // bulkhead, passes the unit.
        if (unit is not null)
        {
            _unitsChosen.Add(id);
        }

        _items.Add(new ItemDefinition(
            id, id.Value, holdCapacity, unit ?? (bot ? ItemUnit.Count : ItemUnit.Kilogram), bot));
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
        long effort = 100,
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
            EffortPerRun = new WorkAmount(effort),
            EnergyPerRun = new EnergyAmount(energy),
            RequiredFacilityType = facility,
            ByRequestOnly = byRequestOnly,
        });

        if (unlocked)
        {
            _unlocked.Add(id);
        }

        return this;
    }

    public WorldBuilder Producer(
        ExecutorId id,
        FacilityType type,
        SchematicId? initialSchematic,
        long workRate = 100,
        long standingDraw = 0,
        long switchOverTicks = 0,
        StorageId? storage = null,
        bool commandable = true,
        bool builtAtStart = true,
        ItemId? constructionUnit = null,
        string purpose = "Test facility.",
        long? craftHold = null,
        StorageId? hangar = null,
        int? craftBays = null)
    {
        var archetype = new FacilityArchetypeId($"{id.Value}_kind");
        if (constructionUnit is { } built)
        {
            _constructionUnits.Add(built);
        }

        _facilityArchetypes.Add(new FacilityArchetype(
            archetype, id.Value, type, workRate, standingDraw, switchOverTicks,
            BufferPermille: StorageArchetype.FullHold, commandable, constructionUnit, purpose, craftHold,
            // A dock authors its bays, as the loader requires, so a test-built one is no exception.
            craftBays ?? (type == FacilityType.MissionDock ? 2 : null)));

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
    /// The bot limit is one unless a test says otherwise, as step A's one-bot launch was.
    /// </summary>
    public WorldBuilder Stratum(
        StratumId id, MissionKind kind, IReadOnlyList<ItemAmount> requires,
        IReadOnlyList<ItemAmount> yields, long transitTicks, long workTicks, int botLimit = 1, string? unlock = null)
    {
        _strata.Add(new StratumDefinition(
            id, id.Value, kind, requires, yields, transitTicks, workTicks, 0, 0, botLimit, Unlock: unlock));
        return this;
    }

    /// <summary>A sortie site: its work is as many sorties of <paramref name="sortie"/> as carry its one yield.</summary>
    public WorldBuilder Stratum(
        StratumId id, MissionKind kind, IReadOnlyList<ItemAmount> requires,
        ItemAmount yield, long transitTicks, SortiePlan sortie, int botLimit = 1)
    {
        _strata.Add(new StratumDefinition(id, id.Value, kind, requires, new[] { yield }, transitTicks, null, 0, 0, botLimit, sortie));
        return this;
    }

    /// <summary>Unlocks a schematic the builder did not declare, to exercise the world's check.</summary>
    public WorldBuilder Unlock(SchematicId schematic)
    {
        _unlocked.Add(schematic);
        return this;
    }

    /// <summary>
    /// Production written onto a facility's queue once the world is seeded, as the seeder writes a
    /// passive source's standing order. A scenario authors no task since the old plans went (room
    /// programs plan, Task 12), and a room never reads its queue, so this is for the tests of a
    /// facility that is not a room (<c>commandable: false</c>): its run, its power, its changeover.
    /// </summary>
    public WorldBuilder Queued(SchematicId schematic, int? runs, ExecutorId executor)
    {
        _queued.Add((schematic, runs, executor));
        return this;
    }

    public ContentCatalog Catalog() =>
        new(
            "test",
            new SchematicCatalog(_schematics),
            _items.Select(item => _constructionUnits.Contains(item.Id) && !_unitsChosen.Contains(item.Id)
                ? item with { Unit = ItemUnit.Count }
                : item).ToList(),
            _storageArchetypes,
            _facilityArchetypes,
            _transportArchetypes,
            _sinks,
            Array.Empty<ReactorArchetype>(),
            _strata,
            Programs);

    /// <summary>
    /// The two shipped room programs, Basic first, built step for step as <c>programs.json</c> authors
    /// them: every room starts on the first, so a built world needs them as a loaded one does.
    /// <c>RoomProgramTests.TheTestBuilder_CarriesTheShippedPrograms_StepForStep</c> holds them to the file.
    /// </summary>
    private static readonly IReadOnlyList<RoomProgram> Programs = new[]
    {
        new RoomProgram(new ProgramId("basic"), "Basic", new ProgramStep[]
        {
            new WhenStep(ProgramReading.RoomIsEmpty, new ProgramStep[] { new GetBatchStep() }),
        }),
        new RoomProgram(new ProgramId("full_load"), "Full Load", new ProgramStep[]
        {
            new WhenStep(ProgramReading.RoomIsEmpty, new ProgramStep[]
            {
                new IfStep(
                    ProgramReading.TotalNeededFitsRoom,
                    new ProgramStep[] { new GetTotalNeededStep() },
                    new ProgramStep[] { new GetBatchStep() }),
            }),
        }),
    };

    public Scenario Scenario() =>
        new(
            "test",
            "Test Vessel",
            _energyCapacity,
            _storages.Count > 0 ? _storages[0].Id : Hold,
            _storages,
            _facilities,
            _routes,
            new NodePlacement(-1, 0, "P"),
            _vesselSinks,
            _unlocked,
            _transfers)
        {
            StoryLocks = _storyLocks,
            Unfinished = _unfinished,
        };

    public WorldState State()
    {
        var state = ScenarioSeeder.Seed(Catalog(), Scenario());
        foreach (var (schematic, runs, executor) in _queued)
        {
            var task = new TaskInstance
            {
                Id = state.Tasks.Mint(),
                Script = new TaskScript(new Produce(schematic, runs)),
                ExecutorId = executor,
                EnqueuedAtTick = state.Clock.Tick,
            };
            state.Tasks.Add(task);
            state.Vessel.Facilities.Single(f => f.Id == executor).Queue.Add(task.Id);
        }

        return state;
    }

    public SimulationEngine Engine() => new(Catalog(), State());

    /// <summary>A cell per node, on one row. No test here asserts a layout.</summary>
    private NodePlacement Cell() => new(_cell++, 0, string.Empty);
}
