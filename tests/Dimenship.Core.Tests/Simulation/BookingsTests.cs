using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Orders;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// Who gets which stock (tasks book their material spec, Decision 2). A press run of sixteen Components takes 80 kg of
/// Basic Metals and a bulkhead 800 kg and four Components.
/// </summary>
public class BookingsTests
{
    private const long Kg = 1_000;
    private const long PressRun = 16_000;

    private static Bookings Over(SimulationEngine engine) => Collaborators.Over(engine.Catalog, engine.State).Bookings();

    private static long Handed(TaskBooking booking, ItemId item) => booking.Handed.Single(h => h.Item == item).Quantity;

    private static IReadOnlyList<(SchematicId Recipe, bool ByProgram)> InTurn(IReadOnlyList<TaskBooking> tasks) =>
        tasks.Select(b => (b.Recipe.Id, b.ByProgram)).ToList();

    [Test]
    public void StockGoesToTheTopOrderFirst()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 100 * Kg));
        var a = Order(engine, Component, PressRun);
        var b = Order(engine, Component, PressRun);

        var handout = Over(engine).Walk();
        var walk = handout.Tasks;

        Assert.That(walk.Select(t => (t.Order!.Id, Handed(t, BasicMetals), t.Lacks(BasicMetals), t.RunsCovered)),
            Is.EqualTo(new[] { (a.Id, 80 * Kg, 0L, 1L), (b.Id, 20 * Kg, 60 * Kg, 0L) }));
        Assert.That((handout.Lacked(BasicMetals), handout.Unbooked(BasicMetals)), Is.EqualTo((60 * Kg, 0L)));
        Assert.That(walk[1].Lacks(TechnicalMaterials), Is.Zero, "an item it does not take");
    }

    [Test]
    public void AnOrderMovedUp_TakesTheStockOfThoseBelow()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 100 * Kg));
        var a = Order(engine, Component, PressRun);
        var b = Order(engine, Component, PressRun);

        engine.Execute(new RankOrder(b.Id, 0));

        Assert.That(Over(engine).Walk().Tasks.Select(t => (t.Order!.Id, Handed(t, BasicMetals))),
            Is.EqualTo(new[] { (b.Id, 80 * Kg), (a.Id, 20 * Kg) }));
    }

    [Test]
    public void AHeldOrder_BooksNothing()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 100 * Kg));
        var a = Order(engine, Component, PressRun);
        var b = Order(engine, Component, PressRun);

        engine.Execute(new HoldOrder(a.Id));

        var handout = Over(engine).Walk();
        Assert.That(handout.Tasks.Select(t => (t.Order!.Id, Handed(t, BasicMetals))), Is.EqualTo(new[] { (b.Id, 80 * Kg) }));
        Assert.That(handout.Unbooked(BasicMetals), Is.EqualTo(20 * Kg));
    }

    /// <summary>
    /// What a room has called for is out of storage's free stock, so asking for it again would need it twice; decided and
    /// not made yet, it is in the tally.
    /// </summary>
    [Test]
    public void ACalledRun_AsksForNothing_DecidedOrMade()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 160 * Kg));
        var order = Order(engine, Component, 3 * PressRun);
        var recipe = Shipped.Catalog.Schematics.Get(PressComponents);
        var tally = new CallTally();
        tally.Call(Room(engine, FactoryA), new RoomDecision(
            Component, recipe, 1, Job(engine, order), Array.Empty<ProgramTask>(), Array.Empty<ItemAmount>(), CallRefusal.None));

        var decided = Over(engine).Walk(tally).Tasks.Single();
        Assert.That((decided.Runs, Handed(decided, BasicMetals)), Is.EqualTo((2L, 80 * Kg)), "decided");

        engine.Advance(1);
        Assert.That(Room(engine, FactoryA).Batch!.Kits, Is.EqualTo(1), "fixture");
        var made = Over(engine).Walk().Tasks.Single();
        Assert.That((made.Runs, Handed(made, BasicMetals)), Is.EqualTo((2L, 80 * Kg)), "made");
    }

    /// <summary>A vessel with metal for one bulkhead and one press run, no Components, and one bulkhead ordered.</summary>
    private static SimulationEngine ABulkheadShortOfComponents()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 880 * Kg));
        OnlyBulkheads(engine, 1_000);
        return engine;
    }

    /// <summary>An order whose one job is its bulkheads.</summary>
    private static Order OnlyBulkheads(SimulationEngine engine, long quantity)
    {
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(Bulkhead, quantity)));
        return engine.PlaceOrder(plan with { Jobs = plan.Jobs.Where(j => j.Schematic == AssembleBulkheads).ToList() });
    }

    [Test]
    public void AStandingTask_ComesJustBeforeTheFirstTaskThatLacksItsProduct()
    {
        var engine = ABulkheadShortOfComponents();
        Room(engine, FactoryA).Standing.Add(new ProgramTask(PressComponents, 1));

        var walk = Over(engine).Walk().Tasks;

        Assert.That(InTurn(walk), Is.EqualTo(new[] { (PressComponents, true), (AssembleBulkheads, false) }));
        Assert.That(walk.Select(t => Handed(t, BasicMetals)), Is.EqualTo(new[] { 80 * Kg, 800 * Kg }));
        Assert.That(walk[1].Lacks(Component), Is.EqualTo(4_000));
    }

    [Test]
    public void AMakerOfAMaker_ComesBeforeIt()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 80 * Kg), new ItemAmount(TechnicalMaterials, 1 * Kg));
        Room(engine, FactoryA).Standing.AddRange(new[]
        {
            new ProgramTask(AssembleFrames, 1), new ProgramTask(AssembleModules, 1), new ProgramTask(PressComponents, 1),
        });

        Assert.That(InTurn(Over(engine).Walk().Tasks).Select(t => t.Recipe), Is.EqualTo(new[] { PressComponents, AssembleModules, AssembleFrames }));
    }

    /// <summary>
    /// The Components' maker takes 80 kg of what the bulkhead would have had, which leaves the bulkhead lacking metal it did
    /// not lack before. A maker of that metal comes before the bulkhead too, though it was not wanted when first looked for.
    /// </summary>
    [Test]
    public void AShortageAMakerCauses_BringsItsOwnMakerForward()
    {
        var plate = new ItemId("plate");
        var world = new WorldBuilder().Item(WorldBuilder.Ore).Item(WorldBuilder.Alloy).Item(WorldBuilder.Chip).Item(plate)
            .Storage(WorldBuilder.Hold, initial: new[] { new ItemAmount(WorldBuilder.Alloy, 10), new ItemAmount(WorldBuilder.Ore, 100) })
            .Schematic(new("alloy_run"), new(WorldBuilder.Alloy, 10), FacilityType.Factory, inputs: new ItemAmount(WorldBuilder.Ore, 5))
            .Schematic(new("chip_run"), new(WorldBuilder.Chip, 1), FacilityType.Factory, inputs: new ItemAmount(WorldBuilder.Alloy, 4))
            .Schematic(new("plate_run"), new(plate, 1), FacilityType.Factory,
                inputs: new[] { new ItemAmount(WorldBuilder.Alloy, 10), new ItemAmount(WorldBuilder.Chip, 1) })
            .Producer(new("maker"), FacilityType.Factory, null);
        var over = Collaborators.Over(world);
        over.State.Vessel.Facilities.Single().Standing.AddRange(new[]
        {
            new ProgramTask(new("plate_run"), 1), new ProgramTask(new("chip_run"), 1), new ProgramTask(new("alloy_run"), 1),
        });

        Assert.That(over.Bookings().Walk().Tasks.Select(t => t.Recipe.Id.Value), Is.EqualTo(new[] { "chip_run", "alloy_run", "plate_run" }));
    }

    [Test]
    public void AStandingTaskNobodyLacks_ComesAfterEveryOrder()
    {
        var engine = WithHold(new ItemAmount(BasicMetals, 1_000 * Kg), new ItemAmount(Component, 8_000));
        Order(engine, Component, PressRun);
        Order(engine, Component, PressRun);
        Room(engine, FactoryA).Standing.Add(new ProgramTask(AssembleBulkheads, 2));

        var walk = Over(engine).Walk().Tasks;

        Assert.That(InTurn(walk), Is.EqualTo(new[] { (PressComponents, false), (PressComponents, false), (AssembleBulkheads, true) }));
        Assert.That(Handed(walk[2], BasicMetals), Is.EqualTo(840 * Kg));
    }

    [Test]
    public void WhatAProgramHasKeptSoFar_StandsInPlaceOfItsRoomsTasks()
    {
        var engine = ABulkheadShortOfComponents();
        Room(engine, FactoryA).Standing.Add(new ProgramTask(AssembleModules, 5));

        var walk = Over(engine).Walk(standing: (FactoryA, new[] { new ProgramTask(PressComponents, 1) })).Tasks;

        Assert.That(InTurn(walk), Is.EqualTo(new[] { (PressComponents, true), (AssembleBulkheads, false) }));
    }

    [Test]
    public void ARoomAlreadyAsked_HasTheTasksItsProgramCameTo()
    {
        var engine = ABulkheadShortOfComponents();
        Room(engine, FactoryA).Standing.Add(new ProgramTask(AssembleModules, 5));
        var tally = new CallTally();
        Assert.That(tally.StandingOf(FactoryA), Is.Null);
        tally.Call(Room(engine, FactoryA), new RoomDecision(
            null, null, 0, null, new[] { new ProgramTask(PressComponents, 1) }, Array.Empty<ItemAmount>(), CallRefusal.CannotCall));

        Assert.That(InTurn(Over(engine).Walk(tally).Tasks), Is.EqualTo(new[] { (PressComponents, true), (AssembleBulkheads, false) }));
    }

    /// <summary>Ore is made of alloy and alloy of ore, and each lacks the other: the walk must end, with no stock given twice.</summary>
    [Test]
    public void RecipesThatGoRoundInALoop_EndTheWalk()
    {
        var world = new WorldBuilder().Item(WorldBuilder.Ore).Item(WorldBuilder.Alloy)
            .Storage(WorldBuilder.Hold, initial: new[] { new ItemAmount(WorldBuilder.Ore, 7), new ItemAmount(WorldBuilder.Alloy, 3) })
            .Schematic(new("smelt"), new(WorldBuilder.Alloy, 10), FacilityType.Factory, inputs: new ItemAmount(WorldBuilder.Ore, 10))
            .Schematic(new("crush"), new(WorldBuilder.Ore, 10), FacilityType.Factory, inputs: new ItemAmount(WorldBuilder.Alloy, 10))
            .Producer(new("one"), FacilityType.Factory, null)
            .Producer(new("two"), FacilityType.Factory, null);
        var over = Collaborators.Over(world);
        foreach (var facility in over.State.Vessel.Facilities)
        {
            facility.Standing.AddRange(new[] { new ProgramTask(new("smelt"), 1), new ProgramTask(new("crush"), 1) });
        }

        var walk = over.Bookings().Walk().Tasks;

        Assert.That(walk, Has.Count.EqualTo(4), "each task once");
        Assert.That(walk.Where(t => t.Recipe.Id.Value == "smelt").Sum(t => Handed(t, WorldBuilder.Ore)), Is.EqualTo(7));
        Assert.That(walk.Where(t => t.Recipe.Id.Value == "crush").Sum(t => Handed(t, WorldBuilder.Alloy)), Is.EqualTo(3));
    }

    [Test]
    public void AnAmountTooLargeToMultiply_IsCapped_NotWrapped()
    {
        var world = new WorldBuilder().Item(WorldBuilder.Ore).Item(WorldBuilder.Alloy).Storage(WorldBuilder.Hold)
            .Schematic(new("vast"), new(WorldBuilder.Alloy, 1), FacilityType.Factory, inputs: new ItemAmount(WorldBuilder.Ore, long.MaxValue / 2))
            .Producer(new("one"), FacilityType.Factory, null)
            .Producer(new("two"), FacilityType.Factory, null);
        var over = Collaborators.Over(world);
        foreach (var facility in over.State.Vessel.Facilities)
        {
            facility.Standing.Add(new ProgramTask(new("vast"), 99));
        }

        var handout = over.Bookings().Walk();

        Assert.That(handout.Tasks.Select(t => t.Lacks(WorldBuilder.Ore)), Is.EqualTo(new[] { long.MaxValue, long.MaxValue }));
        Assert.That(handout.Lacked(WorldBuilder.Ore), Is.EqualTo(long.MaxValue), "the two together");
    }

    [Test]
    public void TheWalk_ChangesNothing()
    {
        var engine = ABulkheadShortOfComponents();
        Room(engine, FactoryA).Standing.Add(new ProgramTask(PressComponents, 1));
        var before = WorldSave.Write(Shipped.Catalog, engine.State);

        var handout = Over(engine).Walk();
        _ = (handout.Lacked(Component), handout.Unbooked(BasicMetals));

        Assert.That(WorldSave.Write(Shipped.Catalog, engine.State), Is.EqualTo(before));
    }
}
