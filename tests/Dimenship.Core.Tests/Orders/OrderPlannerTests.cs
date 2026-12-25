using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// Planning an order (tasks book their material spec, Decisions 1 and 8; room programs spec, Decisions 3, 6, 7 and 9;
/// reactor program spec, Decision 5): a request becomes one job, in the room expected to finish it soonest, and what the
/// job takes, each input with what a new order would be handed of it. No part is planned: what is lacked is listed.
/// Every test plans over <see cref="FakeOrderWorld"/> with the shipped recipes, so the numbers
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

    private static (string Schematic, int Runs)? JobOf(OrderPlan plan) =>
        plan.Job is { } job ? (job.Schematic.Value, job.Runs) : null;

    [Test]
    public void AnOrderForBulkheads_IsOneJob_AndPlansNoComponents()
    {
        var plan = OrderPlanner.Plan(World().With(BasicMetals, 2_000_000), new(new(Bulkhead, 2_000)));

        Assert.That(JobOf(plan), Is.EqualTo(("assemble_bulkheads", 2)));
        Assert.That(plan.Job!.Room, Is.EqualTo(FactoryA));
        Assert.That(plan.Takes, Is.EqualTo(new[]
        {
            new Ingredient(BasicMetals, 1_600_000, 1_600_000, false),
            new Ingredient(Component, 8_000, 0, false),
        }));
        Assert.That(plan.Refusal, Is.Null, "a part nobody makes is no refusal");
    }

    [Test]
    public void WhatIsInStorage_IsWhatIsNotBooked()
    {
        var plan = OrderPlanner.Plan(
            World().With(BasicMetals, 2_000_000).Booked(BasicMetals, 1_500_000), new(new(Bulkhead, 2_000)));

        var metal = plan.Takes.Single(t => t.Item == BasicMetals);
        Assert.That((metal.InStorage, metal.Lacked), Is.EqualTo((500_000L, 1_100_000L)));
    }

    [Test]
    public void ALackSomebodyMakes_SaysSo()
    {
        var plan = OrderPlanner.Plan(
            World().With(BasicMetals, 2_000_000).Making(Component).Making(BasicMetals), new(new(Bulkhead, 2_000)));

        Assert.That(plan.Takes.Select(t => (t.Item, t.BeingMade)), Is.EqualTo(new[] { (BasicMetals, false), (Component, true) }),
            "nothing is lacked of the metal, so who makes more is not asked");
    }

    [Test]
    public void WithARoomNamed_TheWholeAmountIsMade_WhateverStorageHolds()
    {
        var plan = OrderPlanner.Plan(
            World().With(Bulkhead, 5_000).With(BasicMetals, 10_000_000).With(Component, 16_000),
            new(new(Bulkhead, 4_000), Rooms: new Dictionary<SchematicId, ExecutorId> { [AssembleBulkheads] = FactoryA }));

        Assert.That(JobOf(plan), Is.EqualTo(("assemble_bulkheads", 4)));
        Assert.That(plan.Takes.Select(t => t.Item), Is.EqualTo(new[] { BasicMetals, Component }));
    }

    [Test]
    public void WithNoRoomNamed_StorageCoversTheGoalFirst()
    {
        var all = OrderPlanner.Plan(World().With(Bulkhead, 5_000), new(new(Bulkhead, 4_000)));
        var some = OrderPlanner.Plan(World().With(Bulkhead, 1_000), new(new(Bulkhead, 4_000)));

        Assert.That(all.Job, Is.Null);
        Assert.That(all.Takes, Is.EqualTo(new[] { new Ingredient(Bulkhead, 4_000, 4_000, false) }), "the goal is what it takes");
        Assert.That((all.EstimatedTicks, all.Refusal), Is.EqualTo((0L, (string?)null)));
        Assert.That(JobOf(some), Is.EqualTo(("assemble_bulkheads", 3)), "the rest is made");
        Assert.That(some.Takes[0], Is.EqualTo(new Ingredient(Bulkhead, 1_000, 1_000, false)));
    }

    [Test]
    public void AGoalAnotherTaskBooked_CoversNothing()
    {
        var all = OrderPlanner.Plan(World().With(Bulkhead, 4_000).Booked(Bulkhead, 4_000), new(new(Bulkhead, 4_000)));
        var some = OrderPlanner.Plan(World().With(Bulkhead, 4_000).Booked(Bulkhead, 3_000), new(new(Bulkhead, 4_000)));

        Assert.That(JobOf(all), Is.EqualTo(("assemble_bulkheads", 4)));
        Assert.That(all.Takes.Select(t => t.Item), Is.EqualTo(new[] { BasicMetals, Component }), "none is said to be in storage");
        Assert.That(JobOf(some), Is.EqualTo(("assemble_bulkheads", 3)), "the one nobody booked is not made again");
        Assert.That(some.Takes[0], Is.EqualTo(new Ingredient(Bulkhead, 1_000, 1_000, false)));
    }

    /// <summary>What BUILD shows: a unit aboard costs nothing, and one set aside for another task costs its metal.</summary>
    [TestCase(0, "mission_dock_construction_unit: IN STORAGE")]
    [TestCase(1_000, "basic_metals: NEEDS 6,000 kg BASIC METALS · NOBODY IS MAKING IT")]
    public void TheQuoteOfABuild_PromisesNoBookedUnit(long booked, string cost)
    {
        var unit = new ItemId("mission_dock_construction_unit");
        var plan = OrderPlanner.Plan(World().With(unit, 1_000).Booked(unit, booked), new(new(unit, 1_000), new("dock_a_hold"), DockA));

        var quote = BuildQuote.For(plan, Shipped.Engine().Snapshot, Shipped.Catalog);

        Assert.That(quote.Takes.Zip(quote.TakesWords, (taken, words) => $"{taken.Item}: {words}"), Is.EqualTo(new[] { cost }));
    }

    [Test]
    public void WhatOnlyMiningBrings_IsLacked_AndThePlanStands()
    {
        var plan = OrderPlanner.Plan(World(), new(new(BasicMetals, 3_280_000)));

        Assert.That(plan.Takes, Is.EqualTo(new[] { new Ingredient(MatterMix, 16_500_000, 0, false) }));
        Assert.That(JobOf(plan), Is.EqualTo(("separate_basic", 66)));
        Assert.That(plan.Refusal, Is.Null);
    }

    [Test]
    public void AVesselThatCannotMine_StocksMetalFromHydrogen()
    {
        // No miner aboard and nothing in storage: 300 kg of metal is 15 synthesis runs of 20 kg, on
        // 1,500 kg of void dust the extractor gathers by itself, so nothing is short.
        var plan = OrderPlanner.Plan(World().CannotMine(), new(new(BasicMetals, 300_000)));

        Assert.That(JobOf(plan), Is.EqualTo(("synthesize_basic", 15)));
        Assert.That(plan.Takes, Is.EqualTo(new[] { new Ingredient(Hydrogen, 1_500_000, 0, true) }));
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

        Assert.That(JobOf(onHydrogen), Is.EqualTo(("synthesize_basic", 2)));
        Assert.That(JobOf(onEither), Is.EqualTo(("separate_basic", 1)));
        Assert.That(JobOf(onNeither), Is.EqualTo(("separate_basic", 1)), "a vessel that can mine takes the first");
    }

    [Test]
    public void Scrap_IsNeverRecycledUnasked()
    {
        var plan = OrderPlanner.Plan(World().With(Scrap, 10_000_000), new(new(BasicMetals, 72_000)));

        Assert.That(JobOf(plan), Is.EqualTo(("separate_basic", 2)));
        Assert.That(plan.Takes, Is.EqualTo(new[] { new Ingredient(MatterMix, 500_000, 0, false) }));
    }

    [Test]
    public void ARequestedRecipe_RunsWhateverStorageHolds()
    {
        var plan = OrderPlanner.Plan(
            World().With(BasicMetals, 5_000_000).With(Scrap, 80_000),
            new(new(BasicMetals, 72_000), Recipe: RecycleScrap));

        Assert.That(JobOf(plan), Is.EqualTo(("recycle_scrap", 1)));
        Assert.That(plan.Job!.Room, Is.EqualTo(ReactorA));
        Assert.That(plan.Takes, Is.EqualTo(new[] { new Ingredient(Scrap, 80_000, 80_000, false) }));
        Assert.That(plan.Refusal, Is.Null);
    }

    [Test]
    public void ARequestedRecipe_ThatDoesNotMakeTheGoal_IsRefused()
    {
        var plan = OrderPlanner.Plan(
            World().With(BasicMetals, 5_000_000), new(new(Component, 16_000), Recipe: RecycleScrap));

        Assert.That(plan.Refusal, Is.EqualTo("Basic Metals from Scrap does not make Component."));
        Assert.That(plan.Job, Is.Null);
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
            Assert.That(listed.Job!.Room, Is.EqualTo(ReactorB), "20 + 16 against 10 + 16");
            Assert.That(listed.Job!.EstimatedTicks, Is.EqualTo(26));
            Assert.That(changeover.Job!.Room, Is.EqualTo(ReactorA), "50 + 16 against 60 + 16");
            Assert.That(changeover.Job!.EstimatedTicks, Is.EqualTo(66));
            Assert.That(slowestLine.Job!.Room, Is.EqualTo(ReactorB), "100 ticks home against 50 + 16");
            Assert.That(slowestLine.Job!.EstimatedTicks, Is.EqualTo(66));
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

        Assert.That(plan.Job!.Room, Is.EqualTo(ReactorA), "50 + 16 against 60 + 16");
        Assert.That(plan.Job!.EstimatedTicks, Is.EqualTo(66));
    }

    [Test]
    public void ATie_GoesToTheFirstDeclaredRoom()
    {
        var request = new OrderRequest(new(BasicMetals, 100_000));

        var alphaFirst = OrderPlanner.Plan(
            new FakeOrderWorld().With(MatterMix, 500_000).Reactor(ReactorA).Reactor(ReactorB), request);
        var betaFirst = OrderPlanner.Plan(
            new FakeOrderWorld().With(MatterMix, 500_000).Reactor(ReactorB).Reactor(ReactorA), request);

        Assert.That(alphaFirst.Job!.Room, Is.EqualTo(ReactorA));
        Assert.That(betaFirst.Job!.Room, Is.EqualTo(ReactorB));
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
            Assert.That(beta.Job!.Room, Is.EqualTo(ReactorB));
            Assert.That(beta.Job!.EstimatedTicks, Is.EqualTo(516));
            Assert.That(beta.Refusal, Is.Null);
            Assert.That(factory.Refusal, Is.EqualTo("Factory Alpha cannot run Basic Metals from Matter Mix."));
            Assert.That(noWayHome.Refusal, Is.EqualTo("reactor_c cannot run Basic Metals from Matter Mix."), "a room the fake names nothing is named by its id");
        });
    }

    /// <summary>The order for a miner on a Hauler, which takes 300 kg of Basic Metals.</summary>
    private static OrderRequest AMiner(BotBuild? build = null) =>
        new(new(Hauler, 1_000), Hangar, Design: new BotDesign(build ?? Shipped.BasicSet(Hauler), null));

    [Test]
    public void ABot_GoesOnlyToAFactoryWithAHangarLine()
    {
        var withLine = OrderPlanner.Plan(
            new FakeOrderWorld().With(BasicMetals, 300_000)
                .Factory(FactoryA)
                .Factory(FactoryB, listed: 500, hangarLine: 500),
            AMiner());
        var withoutLine = OrderPlanner.Plan(
            new FakeOrderWorld().With(BasicMetals, 300_000).Factory(FactoryA),
            AMiner());

        Assert.That(withLine.Job!.Room, Is.EqualTo(FactoryB));
        Assert.That(withLine.Refusal, Is.Null);
        Assert.That(withoutLine.Refusal, Is.EqualTo("No room can build a bot."));
    }

    [Test]
    public void ABot_WithNoPlaceInTheHangar_IsRefused()
    {
        var none = OrderPlanner.Plan(World().With(BasicMetals, 600_000).HangarPlaces(0), AMiner());
        var one = OrderPlanner.Plan(World().With(BasicMetals, 600_000).HangarPlaces(1), AMiner());

        Assert.That(none.Refusal, Is.EqualTo("The hangar has no place for another bot."));
        Assert.That(one.Refusal, Is.Null);
    }

    [Test]
    public void ABot_IsOneRunOfWhatItsPartsTake()
    {
        var plan = OrderPlanner.Plan(World().With(BasicMetals, 200_000), AMiner());

        Assert.That(JobOf(plan), Is.EqualTo(("frame:hauler", 1)));
        Assert.That(plan.Work, Is.EqualTo(new Assemble(new BotDesign(Shipped.BasicSet(Hauler), null))));
        Assert.That(plan.Takes, Is.EqualTo(new[] { new Ingredient(BasicMetals, 300_000, 200_000, false) }));
        Assert.That(plan.Refusal, Is.Null, "metal nobody makes is no refusal");
    }

    private static readonly BotId Seven = new(7);

    /// <summary>The order that takes the laser out of bot 7, which stands in the hangar.</summary>
    private static readonly OrderRequest ARefit =
        new(new(Hauler, 1_000), Hangar, Refit: new BotRefit(Seven, Shipped.BasicSet(Hauler).With("tool", null)));

    private static readonly BotView Home = new("HM-K8", Shipped.BasicSet(Hauler), Hangar, RefitOrdered: false);

    /// <summary>
    /// Factory Alpha is free and can only build bots, Beta is busy and has a line each way, Gamma can be sent one and not send
    /// it back.
    /// </summary>
    [Test]
    public void ARefit_GoesOnlyToAFactoryWithALineEachWay()
    {
        var world = new FakeOrderWorld().Bot(Seven, Home)
            .Factory(FactoryA, hangarLine: 500)
            .Factory(FactoryB, listed: 500, hangarLine: 500).HangarFeeds(FactoryB)
            .Factory(FactoryC).HangarFeeds(FactoryC);

        var plan = OrderPlanner.Plan(world, ARefit);

        Assert.That((plan.Job!.Room, plan.Refusal, plan.From), Is.EqualTo((FactoryB, (string?)null, Home.Build)));
        Assert.That(plan.Work, Is.EqualTo(new Refit(Seven, Home.Build, ARefit.Refit!.To)));
    }

    /// <summary>A refit that only takes a part out carries no material, so the bot's own way there is what one factory is slower by.</summary>
    [Test]
    public void ARefit_GoesToTheFactoryThatWouldFinishItFirst_CountingTheBotsWayThere()
    {
        var plan = OrderPlanner.Plan(
            new FakeOrderWorld().Bot(Seven, Home)
                .Factory(FactoryA, hangarLine: 500).HangarFeeds(FactoryA, rate: 10)
                .Factory(FactoryB, hangarLine: 500).HangarFeeds(FactoryB),
            ARefit);

        Assert.That(plan.Job!.Room, Is.EqualTo(FactoryB));
    }

    [Test]
    public void ABotAlreadyAboard_CoversNoneOfAnOrderForAnother()
    {
        // One aboard is somebody else, so nothing of the goal is taken from stock.
        var plan = OrderPlanner.Plan(World().With(Hauler, 1_000).With(BasicMetals, 300_000), AMiner());

        Assert.That(plan.Job!.Runs, Is.EqualTo(1));
        Assert.That(plan.Takes.Select(t => t.Item), Is.EqualTo(new[] { BasicMetals }));
    }

    [Test]
    public void ABotNobodyDesigned_IsRefused_AndSoIsADesignForAnythingButItsOwnOneUnit()
    {
        string? Refusal(OrderRequest request) => OrderPlanner.Plan(World().With(BasicMetals, 900_000), request).Refusal;

        Assert.Multiple(() =>
        {
            Assert.That(Refusal(new(new(Hauler, 1_000))), Is.EqualTo("A bot is built from a design."));
            Assert.That(Refusal(AMiner() with { Goal = new(Hauler, 2_000) }), Is.EqualTo("An order for a design builds one bot."));
            Assert.That(Refusal(AMiner() with { Goal = new(Surveyor, 1_000) }), Is.EqualTo("An order for a design builds one bot."));
        });
    }

    [Test]
    public void ABotWhoseFittingsDoNotFit_IsRefused_AndOneThatCannotWorkIsPlanned()
    {
        var wrong = Shipped.BasicSet(Hauler).With("tool", new FittingId("standard_thruster"));
        var bare = BotBuilds.Empty(Shipped.Catalog, Hauler);

        Assert.That(OrderPlanner.Plan(World(), AMiner(wrong)).Refusal, Is.EqualTo(BotBuilds.Fault(Shipped.Catalog, wrong)));
        Assert.That(OrderPlanner.Plan(World(), AMiner(bare)).Refusal, Is.Null);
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
        Assert.That(plan.Job, Is.Null);
    }

    [Test]
    public void ARecipeLoop_IsOneJob_BecauseNoPartIsPlanned()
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

        Assert.That(JobOf(plan), Is.EqualTo(("a_from_b", 1)));
        Assert.That(plan.Takes, Is.EqualTo(new[] { new Ingredient(b, 1_000, 0, false) }));
        Assert.That(plan.Refusal, Is.Null);
    }

    /// <summary>A part whose only recipe is locked is lacked like any other, and the plan stands.</summary>
    [Test]
    public void APartWhoseOnlyRecipeIsLocked_IsLacked_AndThePlanStands()
    {
        var plan = OrderPlanner.Plan(World().Locked(PressComponents), new(new(Bulkhead, 1_000)));

        Assert.That(plan.Refusal, Is.Null);
        Assert.That(plan.Takes, Does.Contain(new Ingredient(Component, 4_000, 0, false)));
        Assert.That(JobOf(plan), Is.EqualTo(("assemble_bulkheads", 1)));
    }

    /// <summary>
    /// An order for an item only a by-request recipe makes has, unasked, no job and lacks the item itself, and is
    /// not refused; asked for by name, the recipe runs.
    /// </summary>
    [Test]
    public void AnItemOnlyARecipeByRequestMakes_HasNoJob_UntilTheRecipeIsAskedFor()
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

        Assert.That((unasked.Refusal, unasked.Job), Is.EqualTo(((string?)null, (PlannedJob?)null)));
        Assert.That(unasked.Takes, Is.EqualTo(new[] { new Ingredient(rare, 2_000, 0, false) }));
        Assert.That(JobOf(asked), Is.EqualTo(("rare_from_dust", 2)));
    }

    [Test]
    public void AStockOrder_MakesTheWholeQuantity_WhateverStorageHolds()
    {
        var plan = OrderPlanner.Plan(
            World().With(BasicMetals, 2_000_000).With(MatterMix, 20_000_000), new(new(BasicMetals, 1_000_000)));

        Assert.That(JobOf(plan), Is.EqualTo(("separate_basic", 20)));
        Assert.That(plan.Job!.Room, Is.EqualTo(ReactorA));
        Assert.That(plan.Takes, Is.EqualTo(new[] { new Ingredient(MatterMix, 5_000_000, 5_000_000, false) }));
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
