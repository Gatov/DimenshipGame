using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.State;

/// <summary>
/// What a new campaign on the shipped vessel starts as.
/// <para>
/// These replace the fidelity tests that compared the content tree to a hand-written
/// <c>CreateDefault()</c>. That comparison had a job while both existed; now the content is the
/// vessel, and what is worth asserting is that seeding it produces the world it describes.
/// </para>
/// </summary>
public class ScenarioSeederTests
{
    [Test]
    public void EveryAuthoredSlot_BecomesAnInstance_InDeclarationOrder()
    {
        var scenario = Shipped.DefaultVessel;
        var state = Shipped.State();

        Assert.That(
            state.Vessel.Storages.Select(s => s.Id).ToList(),
            Is.EqualTo(scenario.Storages.Select(s => s.Id).ToList()));
        Assert.That(
            state.Vessel.Facilities.Select(f => f.Id).ToList(),
            Is.EqualTo(scenario.Facilities.Select(f => f.Id).ToList()));
        Assert.That(
            state.Vessel.Transports.Select(t => t.Id).ToList(),
            Is.EqualTo(scenario.Routes.Select(r => r.Id).ToList()));
        Assert.That(state.Vessel.Sinks, Is.EqualTo(scenario.Sinks));
        Assert.That(state.Vessel.Hold, Is.EqualTo(scenario.Hold));
        Assert.That(state.Vessel.Energy.Capacity, Is.EqualTo(scenario.EnergyCapacity));
    }

    [Test]
    public void TheVesselsComputer_IsTheScenarios_WithNoSimulationOpen()
    {
        var computer = Shipped.State().Vessel.Computer!;

        Assert.That((computer.Model, computer.SimulationOpen), Is.EqualTo((new ComputerId("central_computing_mk1"), false)));
        Assert.That(ScenarioSeeder.Seed(Shipped.Catalog, Shipped.DefaultVessel with { Computing = null }).Vessel.Computer, Is.Null);
    }

    /// <summary>What a campaign's first fights are is content, and nothing but its seed decides them.</summary>
    [Test]
    public void AStartSeed_IsWhatANewGameStartsOn_UnlessTheCallerNamesOne()
    {
        var seeded = Shipped.DefaultVessel with { StartSeed = 91 };
        string Streams(Scenario scenario, ulong? seed = null) => WorldSave.Write(Shipped.Catalog, ScenarioSeeder.Seed(Shipped.Catalog, scenario, seed));

        Assert.That(Streams(seeded), Is.EqualTo(Streams(Shipped.DefaultVessel, 91)));
        Assert.That(Streams(seeded), Is.Not.EqualTo(Streams(Shipped.DefaultVessel)));
        Assert.That(Streams(Shipped.DefaultVessel), Is.EqualTo(Streams(Shipped.DefaultVessel, ScenarioSeeder.DefaultSeed)));
        Assert.That(Streams(seeded, 5), Is.EqualTo(Streams(Shipped.DefaultVessel, 5)));
        Assert.That(
            WorldSave.Write(Shipped.Catalog, SimulationEngine.NewGame(Shipped.Catalog, seeded).State), Is.EqualTo(Streams(seeded)), "and the game's own door");
    }

    [Test]
    public void OpeningStock_IsCopiedIntoTheInstance_NotReadBackFromContent()
    {
        var state = Shipped.State();
        var hold = state.Vessel.Storages.Single(s => s.Id == DefaultVessel.ResourceStorage);

        Assert.That(
            hold.Stock.Single(s => s.Item == DefaultVessel.MatterMix).Amount,
            Is.EqualTo(1_500_000));
        Assert.That(
            hold.Stock.Single(s => s.Item == DefaultVessel.BasicMetals).Amount,
            Is.EqualTo(6_200_000));
    }

    [Test]
    public void APassiveFacility_GetsAStandingOrderFromItsConfiguration_WithNoAuthoredTask()
    {
        // The extractor's archetype is not commandable, and a scenario queues no task at all. What it
        // produces is what it is configured with, and that configuration is its standing order — the
        // read-only source the GDD describes rather than a job nobody ordered. If the seeder forgot
        // this, the vessel would simply stop extracting.
        var state = Shipped.State();

        var extractor = state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.Extractor01);
        var task = state.Tasks.Task(extractor.Queue.Single())!;

        Assert.That(JobRecipe.SetupOf(task.Job), Is.EqualTo(DefaultVessel.ExtractHydrogen));
        Assert.That(task.Lots, Is.Null, "a standing order has no run count");
    }

    [Test]
    public void EveryOpeningTask_IsAStandingOrder()
    {
        var state = Shipped.State();

        Assert.That(state.Tasks.All.Where(t => t.IsJob).All(t => t.Lots is null), Is.True);
        Assert.That(state.Tasks.All.Where(t => t.IsTransfer).All(t => t.Transfer.Quantity is null), Is.True);
    }

    [Test]
    public void TheUnlockSet_IsTheCampaignsRatherThanTheCatalogs()
    {
        var state = Shipped.State();

        Assert.That(
            state.Progress.UnlockedSchematics,
            Is.EquivalentTo(Shipped.DefaultVessel.UnlockedSchematics));
    }

    [Test]
    public void TheOpeningVessel_HasFiveSlotsUnbuilt()
    {
        var state = Shipped.State();

        Assert.That(
            state.Vessel.Facilities.Count(f => !f.Built), Is.EqualTo(5),
            "Reactor Beta, Factory Beta, Factory Gamma, and Launch Pads 1 and 2 open unbuilt");
        Assert.That(
            state.Vessel.Facilities.Count(f => f.Built),
            Is.EqualTo(state.Vessel.Facilities.Count - 5));
        Assert.That(
            state.Vessel.Facilities.Where(f => f.Built).Select(f => f.Id),
            Is.EquivalentTo(new[]
            {
                DefaultVessel.Extractor01, DefaultVessel.ReactorA, DefaultVessel.FactoryA,
            }));
    }

    [Test]
    public void EveryFacilityBuffer_TakesItsCapacityFromTheFacilityThatWorksIt()
    {
        // BufferPermille is on the facility archetype and the buffer's capacity is on the storage
        // archetype, so the two could drift. A change to one that forgot the other shows up here
        // rather than as a buffer that holds the wrong amount.
        var catalog = Shipped.Catalog;
        var state = Shipped.State();

        foreach (var facility in state.Vessel.Facilities)
        {
            var archetype = catalog.Facility(facility.Archetype)!;
            var buffer = state.Vessel.Storages.Single(s => s.Id == facility.LocalStorage);
            var storage = catalog.Storage(buffer.Archetype)!;

            Assert.That(
                storage.CapacityPermille,
                Is.EqualTo(archetype.BufferPermille),
                $"'{facility.Id}' works a {storage.CapacityPermille} permille buffer, and its "
                + $"archetype says {archetype.BufferPermille}");
        }
    }

    [Test]
    public void AWorld_CarriesNoSaveVersionAndNoContentVersion()
    {
        // They describe the file, not the world. Holding them here as well would be holding two
        // answers to one question, and the day they disagreed nothing could say which was right.
        var names = typeof(WorldState).GetProperties().Select(p => p.Name).ToList();

        Assert.That(names, Does.Not.Contain("SaveVersion"));
        Assert.That(names, Does.Not.Contain("ContentVersion"));
        Assert.That(Shipped.State().ScenarioId, Is.EqualTo("default_vessel"));
    }

    [Test]
    public void TheShippedContent_HasAVersion_NoReactors_AndFourSites()
    {
        Assert.That(Shipped.Catalog.ContentVersion, Is.Not.Empty);
        Assert.That(Shipped.Catalog.Reactors, Is.Empty, "energy is still a constant");
        Assert.That(
            Shipped.Catalog.Strata.Select(s => s.Id.Value), Is.EqualTo(new[] { "shallow_rift", "native_day_behind", "ship_wreck", "lost_freighter" }),
            "the publisher demo's two sites and the two fights', and no more: acquisition beyond them is not a system");
    }

    [Test]
    public void EveryRegistryThatMintsAnId_CarriesItsOwnCounter()
    {
        // A counter that restarts from zero after a load mints an id that is already in use, which
        // is not a crash and not visible until two entities that were never the same are
        // indistinguishable. Stating it over registries is what makes it hold for the fifth as
        // well as for the first.
        var state = Shipped.State();

        Assert.That(
            state.Tasks.NextTaskId,
            Is.EqualTo(state.Tasks.All.Where(t => t.IsJob).Count() + state.Tasks.All.Where(t => t.IsTransfer).Count()));
        Assert.That(state.Missions.NextMissionId, Is.Zero);
        Assert.That(state.Alerts.NextAlertId, Is.Zero);
        Assert.That(state.Programs.NextInstanceId, Is.Zero);
    }

    [Test]
    public void EveryRngDomain_GetsAStreamOfItsOwn()
    {
        // Per domain rather than one global generator, so drawing a mission result cannot shift
        // what a later production tie-break returns.
        var state = Shipped.State();
        var domains = Enum.GetValues<RngDomain>().Length;

        Assert.That(state.Random.Streams, Has.Length.EqualTo(domains));
        Assert.That(state.Random.Streams.Distinct().Count(), Is.EqualTo(domains));
    }

    [Test]
    public void ASaveMadeBeforeADomainWasAppended_ExtendsRatherThanFails()
    {
        var older = new RandomState { Streams = new ulong[] { 7 } };

        var extended = older.Extended(seed: 99);

        Assert.That(extended.Streams, Has.Length.EqualTo(Enum.GetValues<RngDomain>().Length));
        Assert.That(extended.Streams[0], Is.EqualTo(7), "an existing domain keeps its generator");
    }

    [Test]
    public void TheClock_StartsAtTickZero() => Assert.That(Shipped.State().Clock.Tick, Is.Zero);

    private static readonly ItemId Bulkhead = new("bulkhead");
    private static readonly ItemId DockUnit = new("dock_unit");
    private static readonly StorageId Buffer = new("buffer");
    private static readonly StorageId OtherBuffer = new("other_buffer");
    private static readonly ExecutorId Smelter = new("smelter");
    private static readonly ExecutorId Other = new("other");
    private static readonly ExecutorId Supply = new("supply");
    private static readonly ExecutorId SupplyOut = new("supply_out");
    private static readonly ExecutorId Elsewhere = new("elsewhere");

    private static WorldBuilder UnfinishedVessel() =>
        new WorldBuilder()
            .Item(Bulkhead, holdCapacity: 100_000)
            .Item(DockUnit, holdCapacity: 40_000)
            .Storage(WorldBuilder.Hold)
            .Storage(Buffer)
            .Storage(OtherBuffer)
            .Producer(Smelter, FacilityType.MatterReactor, initialSchematic: null,
                storage: Buffer, builtAtStart: false, constructionUnit: DockUnit)
            .Producer(Other, FacilityType.MatterReactor, initialSchematic: null,
                storage: OtherBuffer, builtAtStart: false, constructionUnit: DockUnit);

    [Test]
    public void AFacilityNobodyCalledBare_IsReady()
    {
        var state = Shipped.ReadyState();

        Assert.That(state.Vessel.Preparation, Is.Null);
        foreach (var facility in state.Vessel.Facilities)
        {
            Assert.That(facility.Space.State, Is.EqualTo(SpaceState.Ready), facility.Id.Value);
            Assert.That(facility.Space.SupplyLine, Is.Null, facility.Id.Value);
        }
    }

    [Test]
    public void ALineTouchingABareSlot_StartsUnbuilt()
    {
        var state = UnfinishedVessel()
            .Transport(Supply, WorldBuilder.Hold, Buffer, throughputPerTick: 1_000, builtAtStart: true)
            .Transport(SupplyOut, Buffer, WorldBuilder.Hold, throughputPerTick: 1_000, builtAtStart: true)
            .Transport(Elsewhere, WorldBuilder.Hold, OtherBuffer, throughputPerTick: 1_000, builtAtStart: true)
            .Unfinished(Bulkhead, new long[] { 6_000 }, new[] { new BareSlot(Smelter, Supply, "Gutted.") })
            .State();

        bool BuiltOf(ExecutorId id) => state.Vessel.Transports.Single(t => t.Id == id).Built;

        Assert.That(BuiltOf(Supply), Is.False, "into the bare slot's buffer");
        Assert.That(BuiltOf(SupplyOut), Is.False, "out of the bare slot's buffer");
        Assert.That(BuiltOf(Elsewhere), Is.True, "touches no bare slot, so it keeps its authored value");
    }

    [Test]
    public void TheSeederCopies_TheMaterialThePricesAndEachSupplyLine()
    {
        var scenarioBuilder = UnfinishedVessel()
            .Transport(Supply, WorldBuilder.Hold, Buffer, throughputPerTick: 1_000)
            .Unfinished(
                Bulkhead,
                new long[] { 6_000, 10_000, 16_000, 24_000 },
                new[] { new BareSlot(Smelter, Supply, "Gutted.") },
                Elsewhere);
        var scenario = scenarioBuilder.Scenario();
        var state = scenarioBuilder.State();

        var preparation = state.Vessel.Preparation!;
        Assert.That(preparation.Material, Is.EqualTo(scenario.Unfinished!.Material));
        Assert.That(preparation.Prices, Is.EqualTo(scenario.Unfinished.Prices));
        Assert.That(preparation.LinesLeftUnbuilt, Is.EqualTo(scenario.Unfinished.LinesLeftUnbuilt));
        Assert.That(preparation.Started, Is.Zero);

        var bare = state.Vessel.Facilities.Single(f => f.Id == Smelter);
        Assert.That(bare.Space.State, Is.EqualTo(SpaceState.Bare));
        Assert.That(bare.Space.SupplyLine, Is.EqualTo(Supply));
        Assert.That(bare.Space.Price, Is.Zero);
        Assert.That(bare.Space.Fitted, Is.Zero);
        Assert.That(state.Vessel.Facilities.Single(f => f.Id == Other).Space.State, Is.EqualTo(SpaceState.Ready));
    }
}
