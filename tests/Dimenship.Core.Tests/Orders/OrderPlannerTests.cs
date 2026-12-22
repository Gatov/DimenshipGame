using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// Planning an order (room programs spec, Decisions 1, 3, 6, 7 and 9; reactor program spec, Decisions 1 and
/// 5): a request becomes one factory job per recipe, makers first, read from storage as it stands, each in
/// the room expected to finish it soonest, with what reactors make listed as raw materials; an order for
/// something a reactor makes is one job in a reactor. Every test plans over <see cref="FakeOrderWorld"/> with the shipped recipes, so the numbers
/// are the shipped economy's: a bulkhead is 800 kg of Basic Metals and four Components, a press run
/// turns 80 kg of metal into 16 Components, and a separation turns 250 kg of Matter Mix into 50 kg of metal.
/// </summary>
public class OrderPlannerTests
{
    private static readonly ItemId Bulkhead = new("bulkhead");
    private static readonly ItemId Scrap = new("scrap");
    private static readonly SchematicId AssembleBulkheads = new("assemble_bulkheads");
    private static readonly SchematicId RecycleScrap = new("recycle_scrap");
    private static readonly ExecutorId ReactorC = new("reactor_c");

    private static FakeOrderWorld World() => FakeOrderWorld.AsTheVesselOpens();

    private static (string Schematic, int Runs)[] JobsOf(OrderPlan plan) =>
        plan.Jobs.Select(j => (j.Schematic.Value, j.Runs)).ToArray();

    private static ExecutorId RoomOf(OrderPlan plan, SchematicId schematic) =>
        plan.Jobs.Single(j => j.Schematic == schematic).Room;

    [Test]
    public void ABulkheadOrder_ListsOneJobPerRecipe_MakersFirst()
    {
        // Empty storage but Matter Mix. 4 bulkheads take 16 components, one press run.
        var plan = OrderPlanner.Plan(World().With(MatterMix, 100_000_000), new(new(Bulkhead, 4_000)));

        Assert.That(JobsOf(plan), Is.EqualTo(new[]
            { ("press_components", 1), ("assemble_bulkheads", 4) }));
        Assert.That(plan.Jobs.Select(j => j.Room), Is.EqualTo(new[] { FactoryA, FactoryA }));
        Assert.That(plan.Shortages, Is.Empty);
        Assert.That(plan.Uses, Is.Empty);
        Assert.That(plan.Refusal, Is.Null);
    }

    [Test]
    public void WhatStorageHas_IsNotMadeAgain()
    {
        // 16 components held: no press job.
        var plan = OrderPlanner.Plan(
            World().With(MatterMix, 100_000_000).With(Component, 16_000), new(new(Bulkhead, 4_000)));

        Assert.That(JobsOf(plan), Is.EqualTo(new[] { ("assemble_bulkheads", 4) }));
        Assert.That(plan.Uses.Select(u => (u.Item, u.Quantity)), Is.EqualTo(new[] { (Component, 16_000L) }));
    }

    [Test]
    public void AnOrderStorageCovers_HasNoJobs()
    {
        var plan = OrderPlanner.Plan(World().With(Bulkhead, 5_000), new(new(Bulkhead, 4_000)));

        Assert.That(plan.Jobs, Is.Empty);
        Assert.That(plan.Shortages, Is.Empty);
        Assert.That(plan.Uses.Select(u => (u.Item, u.Quantity)), Is.EqualTo(new[] { (Bulkhead, 4_000L) }));
        Assert.That(plan.EstimatedTicks, Is.Zero);
        Assert.That(plan.Refusal, Is.Null);
    }

    [Test]
    public void WhatOnlyMiningBrings_IsAShortage_AndThePlanStands()
    {
        var plan = OrderPlanner.Plan(World(), new(new(BasicMetals, 3_280_000)));

        Assert.That(plan.Shortages, Is.EqualTo(new[] { new Shortage(MatterMix, 16_500_000) }));
        Assert.That(JobsOf(plan), Is.EqualTo(new[] { ("separate_basic", 66) }));
        Assert.That(plan.Refusal, Is.Null);
    }

    [Test]
    public void AVesselThatCannotMine_StocksMetalFromHydrogen()
    {
        // No miner aboard and nothing in storage: 300 kg of metal is 15 synthesis runs of 20 kg, on
        // 1,500 kg of void dust the extractor gathers by itself, so nothing is short.
        var plan = OrderPlanner.Plan(World().CannotMine(), new(new(BasicMetals, 300_000)));

        Assert.That(JobsOf(plan), Is.EqualTo(new[] { ("synthesize_basic", 15) }));
        Assert.That(plan.Shortages, Is.Empty);
        Assert.That(plan.Refusal, Is.Null);
    }

    [Test]
    public void TheFirstRecipeStorageCanPayFor_IsChosen()
    {
        // 40 kg of metal: one separation on 250 kg of Matter Mix, or two syntheses on 200 kg of void dust.
        var onHydrogen = OrderPlanner.Plan(World().With(Hydrogen, 200_000), new(new(BasicMetals, 40_000)));
        var onEither = OrderPlanner.Plan(
            World().With(Hydrogen, 200_000).With(MatterMix, 250_000), new(new(BasicMetals, 40_000)));
        var onNeither = OrderPlanner.Plan(World().With(Hydrogen, 100_000), new(new(BasicMetals, 40_000)));

        Assert.That(JobsOf(onHydrogen), Is.EqualTo(new[] { ("synthesize_basic", 2) }));
        Assert.That(JobsOf(onEither), Is.EqualTo(new[] { ("separate_basic", 1) }));
        Assert.That(JobsOf(onNeither), Is.EqualTo(new[] { ("separate_basic", 1) }), "a vessel that can mine takes the first");
    }

    [Test]
    public void Scrap_IsNeverRecycledUnasked()
    {
        var plan = OrderPlanner.Plan(World().With(Scrap, 10_000_000), new(new(BasicMetals, 72_000)));

        Assert.That(JobsOf(plan), Is.EqualTo(new[] { ("separate_basic", 2) }));
        Assert.That(plan.Shortages, Is.EqualTo(new[] { new Shortage(MatterMix, 500_000) }));
        Assert.That(plan.Uses, Is.Empty);
    }

    [Test]
    public void ARequestedRecipe_RunsWhateverStorageHolds()
    {
        var plan = OrderPlanner.Plan(
            World().With(BasicMetals, 5_000_000).With(Scrap, 80_000),
            new(new(BasicMetals, 72_000), Recipe: RecycleScrap));

        Assert.That(JobsOf(plan), Is.EqualTo(new[] { ("recycle_scrap", 1) }));
        Assert.That(RoomOf(plan, RecycleScrap), Is.EqualTo(ReactorA));
        Assert.That(plan.Uses.Select(u => (u.Item, u.Quantity)), Is.EqualTo(new[] { (Scrap, 80_000L) }));
        Assert.That(plan.Shortages, Is.Empty);
        Assert.That(plan.Refusal, Is.Null);
    }

    [Test]
    public void ARequestedRecipe_ThatDoesNotMakeTheGoal_IsRefused()
    {
        var plan = OrderPlanner.Plan(
            World().With(BasicMetals, 5_000_000), new(new(Component, 16_000), Recipe: RecycleScrap));

        Assert.That(plan.Refusal, Is.EqualTo("Basic Metals from Scrap does not make Component."));
        Assert.That(plan.Jobs, Is.Empty);
    }

    [Test]
    public void ARequestedRecipe_ThatIsLockedOrUnknown_IsRefused_InThePlayersWords()
    {
        // The composer shows a refusal as the kernel words it (ruling R26), so no id reaches the player.
        var locked = OrderPlanner.Plan(
            World().With(Scrap, 80_000).Locked(RecycleScrap), new(new(BasicMetals, 72_000), Recipe: RecycleScrap));
        var unknown = OrderPlanner.Plan(
            World(), new(new(BasicMetals, 72_000), Recipe: new SchematicId("no_such")));

        Assert.That(locked.Refusal, Is.EqualTo("Basic Metals from Scrap is not unlocked."));
        Assert.That(unknown.Refusal, Is.EqualTo("There is no such recipe."));
    }

    [Test]
    public void AJob_GoesToTheRoomThatFinishesItSoonest()
    {
        // 100 kg of metal: two 8-tick runs, 500 kg of Matter Mix in at 33 kg a tick (16 ticks) and
        // 100 kg of metal home at 7 kg a tick (15 ticks), so each room's own part is 16 ticks.
        var request = new OrderRequest(new(BasicMetals, 100_000));

        var listed = OrderPlanner.Plan(
            new FakeOrderWorld().With(MatterMix, 500_000)
                .Reactor(ReactorA, listed: 20, last: SeparateBasic)
                .Reactor(ReactorB, listed: 10, last: SeparateBasic),
            request);
        var changeover = OrderPlanner.Plan(
            new FakeOrderWorld().With(MatterMix, 500_000)
                .Reactor(ReactorA, listed: 50, last: SeparateBasic)
                .Reactor(ReactorB, listed: 0, last: SeparateTechnical),
            request);
        var slowestLine = OrderPlanner.Plan(
            new FakeOrderWorld().With(MatterMix, 500_000)
                .Reactor(ReactorA, listed: 0, last: SeparateBasic, home: 1_000)
                .Reactor(ReactorB, listed: 50, last: SeparateBasic),
            request);

        Assert.Multiple(() =>
        {
            Assert.That(listed.Jobs.Single().Room, Is.EqualTo(ReactorB), "20 + 16 against 10 + 16");
            Assert.That(listed.Jobs.Single().EstimatedTicks, Is.EqualTo(26));
            Assert.That(changeover.Jobs.Single().Room, Is.EqualTo(ReactorA), "50 + 16 against 60 + 16");
            Assert.That(changeover.Jobs.Single().EstimatedTicks, Is.EqualTo(66));
            Assert.That(slowestLine.Jobs.Single().Room, Is.EqualTo(ReactorB), "100 ticks home against 50 + 16");
            Assert.That(slowestLine.Jobs.Single().EstimatedTicks, Is.EqualTo(66));
            Assert.That(slowestLine.EstimatedTicks, Is.EqualTo(66));
        });
    }

    [Test]
    public void ARoomNeverSetUp_PaysNoChangeover_InTheEstimate()
    {
        // Moved from the old planner's AFacilityNeverSetUp_PaysNoChangeover_AsInSelection (Task 12): a room
        // that has run nothing starts its first recipe at once, so charging it 60 ticks would send the job
        // to a busier room that only looks sooner.
        var plan = OrderPlanner.Plan(
            new FakeOrderWorld().With(MatterMix, 500_000)
                .Reactor(ReactorA, listed: 50, last: null)
                .Reactor(ReactorB, listed: 0, last: SeparateTechnical),
            new OrderRequest(new(BasicMetals, 100_000)));

        Assert.That(plan.Jobs.Single().Room, Is.EqualTo(ReactorA), "50 + 16 against 60 + 16");
        Assert.That(plan.Jobs.Single().EstimatedTicks, Is.EqualTo(66));
    }

    [Test]
    public void ThisOrdersOwnEarlierJobs_CountAsListed()
    {
        // Four bulkheads and the press run for their Components. The press run is listed first and goes to
        // Factory Alpha; the bulkheads then find Alpha busy and go to Beta.
        var plan = OrderPlanner.Plan(
            new FakeOrderWorld().With(BasicMetals, 10_000_000).Factory(FactoryA).Factory(FactoryB),
            new(new(Bulkhead, 4_000)));

        Assert.That(JobsOf(plan), Is.EqualTo(new[] { ("press_components", 1), ("assemble_bulkheads", 4) }));
        Assert.That(RoomOf(plan, PressComponents), Is.EqualTo(FactoryA));
        Assert.That(RoomOf(plan, AssembleBulkheads), Is.EqualTo(FactoryB));
    }

    [Test]
    public void ATie_GoesToTheFirstDeclaredRoom()
    {
        var request = new OrderRequest(new(BasicMetals, 100_000));

        var alphaFirst = OrderPlanner.Plan(
            new FakeOrderWorld().With(MatterMix, 500_000).Reactor(ReactorA).Reactor(ReactorB), request);
        var betaFirst = OrderPlanner.Plan(
            new FakeOrderWorld().With(MatterMix, 500_000).Reactor(ReactorB).Reactor(ReactorA), request);

        Assert.That(alphaFirst.Jobs.Single().Room, Is.EqualTo(ReactorA));
        Assert.That(betaFirst.Jobs.Single().Room, Is.EqualTo(ReactorB));
    }

    [Test]
    public void ThePlayersRoom_IsUsed_AndARoomThatCannotRunIt_IsRefused()
    {
        FakeOrderWorld Vessel() =>
            new FakeOrderWorld().With(MatterMix, 500_000)
                .Reactor(ReactorA)
                .Reactor(ReactorB, listed: 500)
                .Reactor(ReactorC, home: null)
                .Factory(FactoryA);

        OrderPlan PickedFor(ExecutorId room) => OrderPlanner.Plan(
            Vessel(),
            new(new(BasicMetals, 100_000), Rooms: new Dictionary<SchematicId, ExecutorId> { [SeparateBasic] = room }));

        var beta = PickedFor(ReactorB);
        var factory = PickedFor(FactoryA);
        var noWayHome = PickedFor(ReactorC);

        Assert.Multiple(() =>
        {
            Assert.That(beta.Jobs.Single().Room, Is.EqualTo(ReactorB));
            Assert.That(beta.Jobs.Single().EstimatedTicks, Is.EqualTo(516));
            Assert.That(beta.Refusal, Is.Null);
            Assert.That(factory.Refusal, Is.EqualTo("Factory Alpha cannot run Basic Metals from Matter Mix."));
            Assert.That(noWayHome.Refusal, Is.EqualTo("reactor_c cannot run Basic Metals from Matter Mix."), "a room the fake names nothing is named by its id");
        });
    }

    [Test]
    public void ABot_GoesOnlyToAFactoryWithAHangarLine()
    {
        var withLine = OrderPlanner.Plan(
            new FakeOrderWorld().With(BasicMetals, 300_000)
                .Factory(FactoryA)
                .Factory(FactoryB, listed: 500, hangarLine: 500),
            new(new(ExtractionBot, 1_000)));
        var withoutLine = OrderPlanner.Plan(
            new FakeOrderWorld().With(BasicMetals, 300_000).Factory(FactoryA),
            new(new(ExtractionBot, 1_000)));

        Assert.That(withLine.Jobs.Single().Room, Is.EqualTo(FactoryB));
        Assert.That(withLine.Refusal, Is.Null);
        Assert.That(withoutLine.Refusal, Is.EqualTo("No room can run Extraction Bot from Basic Metals."));
    }

    [Test]
    public void ABot_WithNoPlaceInTheHangar_IsRefused()
    {
        var two = OrderPlanner.Plan(
            World().With(BasicMetals, 600_000).HangarPlaces(1_000), new(new(ExtractionBot, 2_000)));
        var one = OrderPlanner.Plan(
            World().With(BasicMetals, 600_000).HangarPlaces(1_000), new(new(ExtractionBot, 1_000)));

        Assert.That(two.Refusal, Is.EqualTo("The hangar has no place for another bot."));
        Assert.That(one.Refusal, Is.Null);
    }

    [Test]
    public void StockTwoOrdersCountOn_IsNamed_OnlyWhenThereIsNotEnoughForBoth()
    {
        var request = new OrderRequest(new(Bulkhead, 4_000));
        var otherOrder = new OrderId(1);

        var short_ = OrderPlanner.Plan(
            World().With(BasicMetals, 3_200_000).With(Component, 16_000).Counting(Component, otherOrder, 2_000),
            request);
        var enough = OrderPlanner.Plan(
            World().With(BasicMetals, 3_200_000).With(Component, 18_000).Counting(Component, otherOrder, 2_000),
            request);

        Assert.That(short_.Uses.Single(u => u.Item == Component).AlsoCountedOnBy, Is.EqualTo(new[] { otherOrder }));
        Assert.That(short_.Uses.Single(u => u.Item == BasicMetals).AlsoCountedOnBy, Is.Empty);
        Assert.That(enough.Uses.Single(u => u.Item == Component).AlsoCountedOnBy, Is.Empty);
    }

    [Test]
    public void AnOrderThatOverfillsStorage_SaysSo()
    {
        // 400,000 kg of metal (800 permille), 2,000 components (100) and 10,000 kg of Matter Mix (50).
        // 500 bulkheads spend all the metal and components and fill a whole hold by themselves.
        FakeOrderWorld Vessel() =>
            World().With(BasicMetals, 400_000_000).With(Component, 2_000_000).With(MatterMix, 10_000_000);

        var fiveHundred = OrderPlanner.Plan(Vessel(), new(new(Bulkhead, 500_000)));
        var hundred = OrderPlanner.Plan(Vessel(), new(new(Bulkhead, 100_000)));

        Assert.That(fiveHundred.WillOverfillStorage, Is.True, "1,050 permille");
        Assert.That(hundred.WillOverfillStorage, Is.False, "640 + 80 + 50 + 200 = 970 permille");
    }

    [Test]
    public void AGoalDeliveredToASlot_DoesNotStayInStorage()
    {
        // As above, 300 bulkheads: 160,000 kg of metal left (320 permille), 800 components (40) and the
        // Matter Mix (50). Kept in storage the bulkheads add 600 and overfill it; sent to a slot they
        // pass through and leave, and storage ends at 410.
        FakeOrderWorld Vessel() =>
            World().With(BasicMetals, 400_000_000).With(Component, 2_000_000).With(MatterMix, 10_000_000);

        var kept = OrderPlanner.Plan(Vessel(), new(new(Bulkhead, 300_000)));
        var sent = OrderPlanner.Plan(Vessel(), new(new(Bulkhead, 300_000), FactoryBBuffer, FactoryB));

        Assert.That(kept.WillOverfillStorage, Is.True, "1,010 permille");
        Assert.That(sent.WillOverfillStorage, Is.False, "410 permille");
    }

    [TestCase(null)]
    [TestCase("assemble_bulkheads")]
    public void AGoalTooLargeForOneJob_IsRefused_NotTurnedIntoNegativeRuns(string? recipe)
    {
        var plan = OrderPlanner.Plan(
            World(), new(new(Bulkhead, long.MaxValue), Recipe: recipe is null ? null : new SchematicId(recipe)));

        Assert.That(plan.Refusal, Is.EqualTo("Bulkhead from Basic Metals and Component would need more runs than one job can hold."));
        Assert.That(plan.Jobs.Select(j => j.Runs), Is.All.Positive);
    }

    [Test]
    public void ARecipeLoop_IsRefused_RatherThanPlannedForEver()
    {
        var a = new ItemId("a");
        var b = new ItemId("b");
        var loop = new SchematicCatalog(new[]
        {
            Recipe("a_from_b", a, b),
            Recipe("b_from_a", b, a),
        });

        var plan = OrderPlanner.Plan(
            new FakeOrderWorld(loop).Factory(FactoryA), new(new(a, 1_000)));

        Assert.That(plan.Refusal, Is.EqualTo("The recipes that make a go round in a loop."), "an item the catalog lacks is named by its id");
    }

    /// <summary>
    /// An item whose only recipe is locked is planned around and reported short, never refused: the
    /// plan stands, as a shortage of a mined material does, and storage is read for what it has.
    /// </summary>
    [Test]
    public void AnItemWhoseOnlyRecipeIsLocked_IsAShortage_AndThePlanStands()
    {
        var plan = OrderPlanner.Plan(
            World().With(MatterMix, 100_000_000).Locked(PressComponents), new(new(Bulkhead, 1_000)));

        Assert.That(plan.Refusal, Is.Null);
        Assert.That(plan.Shortages, Is.EqualTo(new[] { new Shortage(Component, 4_000) }));
        Assert.That(JobsOf(plan), Is.EqualTo(new[] { ("assemble_bulkheads", 1) }));
    }

    /// <summary>
    /// An item only a by-request recipe makes is, unasked, a shortage of the item itself, as a locked
    /// recipe's is, and not a refusal; asked for by name, the recipe runs.
    /// </summary>
    [Test]
    public void AnItemOnlyARecipeByRequestMakes_IsAShortage_UntilTheRecipeIsAskedFor()
    {
        var rare = new ItemId("rare");
        var dust = new ItemId("dust");
        var schematics = new SchematicCatalog(new[]
        {
            Made("rare_from_dust", new ItemAmount(rare, 1_000), new ItemAmount(dust, 1_000)) with { ByRequestOnly = true },
        });
        FakeOrderWorld World() => new FakeOrderWorld(schematics).Factory(FactoryA).With(dust, 5_000);

        var unasked = OrderPlanner.Plan(World(), new(new(rare, 2_000)));
        var asked = OrderPlanner.Plan(World(), new(new(rare, 2_000), Recipe: new SchematicId("rare_from_dust")));

        Assert.That((unasked.Refusal, unasked.Shortages, unasked.Jobs), Is.EqualTo(((string?)null, new[] { new Shortage(rare, 2_000) }, Array.Empty<PlannedJob>())));
        Assert.That(JobsOf(asked), Is.EqualTo(new[] { ("rare_from_dust", 2) }));
    }

    /// <summary>
    /// An item's whole need is summed before its runs are rounded. A smelt makes five alloy; a kit takes
    /// three and its chip one more, so four alloy is one run, where rounding each user's need apart
    /// would make two.
    /// </summary>
    [Test]
    public void AnItemsWholeNeed_IsSummedBeforeItsRunsAreRounded()
    {
        var kit = new ItemId("kit");
        var chip = new ItemId("chip");
        var alloy = new ItemId("alloy");
        var ore = new ItemId("ore");
        var schematics = new SchematicCatalog(new[]
        {
            Made("make_kit", new ItemAmount(kit, 1_000), new ItemAmount(alloy, 3_000), new ItemAmount(chip, 1_000)),
            Made("make_chip", new ItemAmount(chip, 1_000), new ItemAmount(alloy, 1_000)),
            Made("smelt", new ItemAmount(alloy, 5_000), new ItemAmount(ore, 1_000)),
        });

        var plan = OrderPlanner.Plan(
            new FakeOrderWorld(schematics).Factory(FactoryA).With(ore, 100_000), new(new(kit, 1_000)));

        Assert.That(JobsOf(plan), Is.EqualTo(new[] { ("smelt", 1), ("make_chip", 1), ("make_kit", 1) }));
    }

    /// <summary>
    /// Stock an item visited earlier spends is not counted again when a later item chooses its recipe. A
    /// gear takes the one rock and one metal; metal is made from rock first, else from gas. Users are
    /// visited first, so the gear has taken the rock before the metal chooses, and the metal is made
    /// from gas.
    /// </summary>
    [Test]
    public void StockAnEarlierItemSpends_IsNotCountedAgain_WhenALaterItemChoosesItsRecipe()
    {
        var gear = new ItemId("gear");
        var metal = new ItemId("metal");
        var rock = new ItemId("rock");
        var gas = new ItemId("gas");
        var schematics = new SchematicCatalog(new[]
        {
            Made("make_gear", new ItemAmount(gear, 1_000), new ItemAmount(rock, 1_000), new ItemAmount(metal, 1_000)),
            Made("metal_from_rock", new ItemAmount(metal, 1_000), new ItemAmount(rock, 1_000)),
            Made("metal_from_gas", new ItemAmount(metal, 1_000), new ItemAmount(gas, 1_000)),
        });
        var world = new FakeOrderWorld(schematics).Factory(FactoryA).With(rock, 1_000).With(gas, 1_000);

        var plan = OrderPlanner.Plan(world, new(new(gear, 1_000)));

        Assert.That(JobsOf(plan), Is.EqualTo(new[] { ("metal_from_gas", 1), ("make_gear", 1) }));
        Assert.That(plan.Shortages, Is.Empty);
    }

    /// <summary>
    /// What reactors make is listed and not planned (reactor program spec, Decision 1). Ten bulkheads take
    /// 8,000 kg of metal and three press runs at 80 kg; 6,240 kg is missing, 125 separations at 250 kg.
    /// </summary>
    [Test]
    public void TenBulkheads_PlanFactoryJobsOnly()
    {
        var plan = OrderPlanner.Plan(
            World().With(BasicMetals, 2_000_000).With(MatterMix, 12_000_000), new(new(Bulkhead, 10_000)));

        Assert.That(JobsOf(plan), Is.EqualTo(new[] { ("press_components", 3), ("assemble_bulkheads", 10) }));
        Assert.That(plan.Raws, Is.EqualTo(new[]
        {
            new RawNeed(BasicMetals, 8_240_000, 2_000_000, RawSource.Reactors),
            new RawNeed(MatterMix, 31_250_000, 12_000_000, RawSource.MineOrWait),
        }));
        Assert.That(plan.Shortages, Is.Empty);
        Assert.That(plan.Refusal, Is.Null);
    }

    [Test]
    public void TechnicalMaterials_WithTooLittleMatterMix_AreMiningOnly()
    {
        // An evidence bot: 65 kg of metal, 2 separations, and 35 kg of Technical Materials, 28.
        var plan = OrderPlanner.Plan(World().With(MatterMix, 5_000_000), new(new(EvidenceBot, 1_000)));

        Assert.That(JobsOf(plan), Is.EqualTo(new[] { ("assemble_evidence_bot", 1) }));
        Assert.That(plan.Raws, Is.EquivalentTo(new[]
        {
            new RawNeed(BasicMetals, 65_000, 0, RawSource.Reactors),
            new RawNeed(TechnicalMaterials, 35_000, 0, RawSource.Reactors),
            new RawNeed(MatterMix, 7_500_000, 5_000_000, RawSource.MineOnly),
        }));
        Assert.That(plan.Shortages, Is.Empty);
    }

    [Test]
    public void EnoughInStorage_NeedsNoReactor()
    {
        var plan = OrderPlanner.Plan(
            World().With(BasicMetals, 5_000_000).With(Component, 16_000), new(new(Bulkhead, 4_000)));

        Assert.That(plan.Raws, Is.EqualTo(new[] { new RawNeed(BasicMetals, 3_200_000, 3_200_000, RawSource.InStorage) }));
        Assert.That(plan.Uses.Single(u => u.Item == BasicMetals).Quantity, Is.EqualTo(3_200_000));
    }

    /// <summary>Need counts every order together, so metal two orders count on is made again; parts are not.</summary>
    [Test]
    public void AnotherOrdersCountOnMetal_IsNotNamed_ButOnComponentsItIs()
    {
        var other = new OrderId(1);
        var plan = OrderPlanner.Plan(
            World().With(BasicMetals, 3_200_000).With(Component, 16_000)
                .Counting(BasicMetals, other, 3_200_000).Counting(Component, other, 2_000),
            new(new(Bulkhead, 4_000)));

        Assert.That(plan.Uses.Single(u => u.Item == BasicMetals).AlsoCountedOnBy, Is.Empty);
        Assert.That(plan.Uses.Single(u => u.Item == Component).AlsoCountedOnBy, Is.EqualTo(new[] { other }));
    }

    [Test]
    public void AStockOrder_MakesTheWholeQuantity_WhateverStorageHolds()
    {
        var plan = OrderPlanner.Plan(
            World().With(BasicMetals, 2_000_000).With(MatterMix, 20_000_000), new(new(BasicMetals, 1_000_000)));

        Assert.That(JobsOf(plan), Is.EqualTo(new[] { ("separate_basic", 20) }));
        Assert.That(RoomOf(plan, SeparateBasic), Is.EqualTo(ReactorA));
        Assert.That(plan.Uses.Select(u => (u.Item, u.Quantity)), Is.EqualTo(new[] { (MatterMix, 5_000_000L) }));
        Assert.That(plan.Raws, Is.Empty);
    }

    [Test]
    public void AReactorGood_ToASlot_IsRefused()
    {
        var world = World().With(MatterMix, 20_000_000);
        var toASlot = OrderPlanner.Plan(world, new(new(BasicMetals, 1_000_000), FactoryBBuffer, FactoryB));
        var toStorage = OrderPlanner.Plan(world, new(new(BasicMetals, 1_000_000), FakeOrderWorld.Hold));

        Assert.That(toASlot.Refusal, Is.EqualTo("Basic Metals can be ordered to storage only."));
        Assert.That(toStorage.Refusal, Is.Null);
    }

    private static SchematicDefinition Made(string id, ItemAmount output, params ItemAmount[] inputs) => new()
    {
        Id = new SchematicId(id),
        Output = output,
        Inputs = inputs,
        EffortPerRun = new WorkAmount(800),
        EnergyPerRun = new EnergyAmount(2_400),
        RequiredFacilityType = FacilityType.Factory,
    };

    private static SchematicDefinition Recipe(string id, ItemId output, ItemId input) => new()
    {
        Id = new SchematicId(id),
        Output = new ItemAmount(output, 1_000),
        Inputs = new[] { new ItemAmount(input, 1_000) },
        EffortPerRun = new WorkAmount(800),
        EnergyPerRun = new EnergyAmount(2_400),
        RequiredFacilityType = FacilityType.Factory,
    };
}
