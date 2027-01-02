using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The content the game ships, loaded once for the whole test run — which is also how the game
/// loads it: once per process, immutable, shared by every world opened during that run.
/// <para>
/// A test that wants the default vessel asks here rather than constructing one, because there is
/// no longer anywhere to construct one from. That is the point of the stage: the vessel is content.
/// </para>
/// </summary>
internal static class Shipped
{
    private static readonly ContentLoadResult Result =
        new JsonContentSource(new DirectoryContentFileSystem(Path.Combine(AppContext.BaseDirectory, "content"))).Load();

    public static ContentCatalog Catalog =>
        Result.Catalog
        ?? throw new InvalidOperationException(
            "the shipped content does not load:\n" + string.Join("\n", Result.Errors));

    /// <summary>A shipped purpose's basic set on a frame.</summary>
    public static BotBuild BasicSet(string purpose, ItemId frame) =>
        Catalog.Purpose(new PurposeId(purpose))!.BasicSets.Single(s => s.Frame == frame);

    /// <summary>What the demo builds on a frame: a hauler for mining, and a surveyor for evidence. A test's shorthand and no rule.</summary>
    public static BotBuild BasicSet(ItemId kind) => BasicSet(kind.Value == "hauler" ? "mining" : "evidence", kind);

    /// <summary>
    /// The shipped catalog with every fitting for any frame, and every purpose's set for both. For a rule that no bot's frame may decide: as
    /// shipped the laser and the guns are never on a Surveyor nor the camera on a Hauler, so a kernel that read the frame would answer right
    /// by luck.
    /// </summary>
    public static ContentCatalog AnyFrame => AnyFrames.Value;

    private static readonly Lazy<ContentCatalog> AnyFrames = new(() =>
    {
        var hauler = new ItemId("hauler");
        var surveyor = new ItemId("surveyor");
        var miner = BotBuilds.Empty(Catalog, surveyor).With("tool", new FittingId("mining_laser_mk1"))
            .With("thruster", new FittingId("compact_thruster")).With("power", new FittingId("power_core_mk1"));
        var fighter = miner.With("tool", new FittingId("pulse_gun_mk1")).With("defense", new FittingId("armour_plate_mk1"));
        var camera = (BasicSet("evidence", surveyor) with { Frame = hauler }).With("power", new FittingId("power_core_mk1"));
        return Catalog with
        {
            Fittings = Catalog.Fittings.Select(f => f with { Size = null }).ToList(),
            Purposes = Catalog.Purposes.Select(p => p.Id.Value switch
            {
                "mining" => p with { BasicSets = p.BasicSets.Append(miner).ToList() },
                "evidence" => p with { BasicSets = p.BasicSets.Append(camera).ToList() },
                "combat" => p with { BasicSets = p.BasicSets.Append(fighter).ToList() },
                _ => p,
            }).ToList(),
        };
    });

    /// <summary>The stocked vessel over <see cref="AnyFrame"/>.</summary>
    public static SimulationEngine AnyFrameEngine() => new(AnyFrame, StockedEngine().State);

    public static Scenario DefaultVessel
    {
        get
        {
            _ = Catalog;
            return Result.Scenarios.Single(s => s.Id == "default_vessel");
        }
    }

    /// <summary>
    /// The default vessel with every slot's space ready (<see cref="Scenario.WithReadyHull"/>), for a test
    /// about two factories, two reactors or two pads, which would otherwise first have to play the hours
    /// of bulkheads that open the second one.
    /// </summary>
    public static Scenario ReadyHull => DefaultVessel.WithReadyHull();

    /// <summary>
    /// <see cref="ReadyHull"/> with a hold stocked for a test that needs material in bulk: 100,000 kg of
    /// matter mix and 40,000 kg of basic metals. The shipped vessel opens with a few tonnes, as a
    /// vessel left in an emergency would, so a test that plans and runs a campaign asks for this
    /// rather than hoping the opening hold is enough. It names no hold: <see cref="Scenario.WithHoldStock"/>
    /// finds the scenario's own.
    /// </summary>
    public static Scenario StockedVessel =>
        ReadyHull.WithHoldStock(new[]
        {
            new ItemAmount(new ItemId("matter_mix"), 100_000_000),
            new ItemAmount(new ItemId("basic_metals"), 40_000_000),
        });

    /// <summary>Every shipped scenario, in manifest order.</summary>
    public static IReadOnlyList<Scenario> Scenarios
    {
        get
        {
            _ = Catalog;
            return Result.Scenarios;
        }
    }

    /// <summary>
    /// <see cref="Scenarios"/> with <see cref="ReadyHull"/> in the default vessel's place, for reading a
    /// save of a game played on it: a save is held to its scenario's bare slots, and one that has none
    /// would be refused as drift against the vessel that ships.
    /// </summary>
    public static IReadOnlyList<Scenario> ReadyScenarios =>
        Scenarios.Select(s => s.Id == DefaultVessel.Id ? ReadyHull : s).ToList();

    /// <summary>A fresh campaign on the shipped vessel.</summary>
    public static SimulationEngine Engine() => SimulationEngine.NewGame(Catalog, DefaultVessel);

    /// <summary>A fresh campaign on <see cref="ReadyHull"/>, opening stock and all.</summary>
    public static SimulationEngine ReadyEngine() => SimulationEngine.NewGame(Catalog, ReadyHull);

    /// <summary>A fresh campaign on <see cref="StockedVessel"/>.</summary>
    public static SimulationEngine StockedEngine() => SimulationEngine.NewGame(Catalog, StockedVessel);

    /// <summary>A fresh world, for tests that want the state rather than the engine over it.</summary>
    public static WorldState State() => ScenarioSeeder.Seed(Catalog, DefaultVessel);

    /// <summary>A fresh world on <see cref="ReadyHull"/>.</summary>
    public static WorldState ReadyState() => ScenarioSeeder.Seed(Catalog, ReadyHull);
}
