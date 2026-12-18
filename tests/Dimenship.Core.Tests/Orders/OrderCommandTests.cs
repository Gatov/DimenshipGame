using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// Orders in the world (room programs spec, Decisions 1 to 3 and 10): placed from a plan, ranked in
/// one strict list, never moved, and every room on a program with a batch size. These hold what the
/// world keeps, and what a refusal leaves alone; the rooms' work on an order is in <c>RoomTests</c>.
/// </summary>
public class OrderCommandTests
{
    private static readonly ProgramId Basic = new("basic");
    private static readonly ProgramId FullLoad = new("full_load");

    /// <summary>A press run of 16 Components on Factory Alpha, asked for by recipe so storage never covers it.</summary>
    private static OrderRequest Press(int runs = 1) =>
        new(new ItemAmount(Component, 16_000L * runs), Recipe: PressComponents);

    private static Order Place(SimulationEngine engine, OrderRequest request)
    {
        var plan = engine.PlanOrder(request);
        Assert.That(plan.Refusal, Is.Null, "fixture: the plan is refused");
        var result = engine.Execute(new PlaceOrder(plan));
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return engine.State.Orders.Find(((CommandAccepted)result).Order!.Value)!;
    }

    private static OrderId[] Ranked(SimulationEngine engine) => engine.State.Orders.Ranked.Select(o => o.Id).ToArray();

    [Test]
    public void APlacedOrder_KeepsItsRecipe_WhenStorageChangesUnderIt()
    {
        // Moved from the old RecipeChoiceTests.ACommittedOrder_NeverChangesItsRecipe (Task 12): the
        // recipe is chosen when the order is planned, and placing records it; nothing replans it later.
        var engine = Shipped.Engine();
        var goal = new ItemAmount(BasicMetals, 50_000);
        var placed = Place(engine, new OrderRequest(goal));
        Assert.That(Recipes(engine, placed), Is.EqualTo(new[] { SeparateBasic }), "fixture: Matter Mix pays for it");

        // Nothing has been called before the first tick, so all of it is free.
        var mix = engine.Available(ResourceStorage, MatterMix);
        Assert.That(engine.Execute(new EjectStock(MatterMix, mix)), Is.TypeOf<CommandAccepted>());
        Assert.That(engine.PlanOrder(new OrderRequest(goal)).Jobs.Select(j => j.Schematic),
            Does.Not.Contain(SeparateBasic), "fixture: a fresh plan would choose another recipe now");

        engine.Advance(5);

        Assert.That(Recipes(engine, placed), Is.EqualTo(new[] { SeparateBasic }));
    }

    private static SchematicId[] Recipes(SimulationEngine engine, Order order) =>
        order.Jobs.Select(j => engine.State.Tasks.Task(j)!.Produce!.Schematic).ToArray();

    [Test]
    public void ANewOrder_JoinsAtTheBottom()
    {
        var engine = Shipped.Engine();
        engine.Advance(5);

        var first = Place(engine, Press());
        var second = Place(engine, Press(2));
        var third = Place(engine, Press(3));

        Assert.That(Ranked(engine), Is.EqualTo(new[] { first.Id, second.Id, third.Id }));
        Assert.That(engine.State.Orders.All, Is.EqualTo(new[] { first, second, third }));
        Assert.That(third.State, Is.EqualTo(OrderState.Active));
        Assert.That(third.PlacedAtTick, Is.EqualTo(5));
        Assert.That(third.Goal, Is.EqualTo(new ItemAmount(Component, 48_000)));

        var job = engine.State.Tasks.Task(third.Jobs.Single())!;
        Assert.That(job.Produce, Is.EqualTo(new Produce(PressComponents, 3)));
        Assert.That(job.ExecutorId, Is.EqualTo(FactoryA));
        Assert.That(engine.State.Orders.Owning(job.Id), Is.SameAs(third));

        // A room runs its program and never reads a queue, so a job is in none, before it runs and
        // while it runs (RoomTests).
        Assert.That(engine.State.Vessel.Facilities.SelectMany(f => f.Queue), Does.Not.Contain(job.Id));
        engine.Advance(50);
        Assert.That(engine.State.Vessel.Facilities.SelectMany(f => f.Queue), Does.Not.Contain(job.Id));
    }

    [Test]
    public void AnUnfinishedOrdersFinishedJob_IsNeverForgotten()
    {
        var engine = Shipped.Engine();
        var first = Place(engine, Press());
        var firstJob = engine.State.Tasks.Task(first.Jobs.Single())!;
        firstJob.State = TaskState.Complete;

        // 600 other orders finish, each with its job, and 600 ordinary tasks finish through the
        // registry's retired window: more than the window (512) and the book's finished orders (128)
        // each hold. A job never enters the window, so none of it reaches the first order's job.
        var others = new List<Order>();
        for (var i = 0; i < 600; i++)
        {
            var other = Place(engine, Press());
            engine.State.Tasks.Task(other.Jobs.Single())!.State = TaskState.Complete;
            engine.FinishOrder(other, OrderState.Complete);
            others.Add(other);

            var ordinary = new TaskInstance
            {
                Id = engine.State.Tasks.Mint(),
                Script = new TaskScript(new Produce(PressComponents, 1)),
                ExecutorId = FactoryA,
                EnqueuedAtTick = 0,
                State = TaskState.Complete,
            };
            engine.State.Tasks.Add(ordinary);
            engine.State.Tasks.Retire(ordinary.Id);
        }

        Assert.That(engine.State.Tasks.Retired, Has.Count.EqualTo(TaskRegistry.RetiredCapacity), "fixture: the window rolled");

        Assert.That(engine.State.Tasks.Task(firstJob.Id), Is.SameAs(firstJob), "the unfinished order's job was forgotten");
        Assert.That(engine.State.Orders.Owning(firstJob.Id), Is.SameAs(first));
        Assert.That(
            engine.State.Orders.All.Count(o => o.IsFinished), Is.EqualTo(OrderBook.FinishedCapacity),
            "the book keeps a bounded number of finished orders");
        Assert.That(engine.State.Tasks.Task(others[0].Jobs.Single()), Is.Null, "a dropped order's job is forgotten with it");
        Assert.That(engine.State.Tasks.Task(others[^1].Jobs.Single()), Is.Not.Null, "a kept order's job is kept with it");
    }

    [Test]
    public void RankOrder_MovesOneOrder_AndKeepsTheRestInPlace()
    {
        var engine = Shipped.Engine();
        var a = Place(engine, Press()).Id;
        var b = Place(engine, Press()).Id;
        var c = Place(engine, Press()).Id;
        var d = Place(engine, Press()).Id;

        var top = engine.Execute(new RankOrder(c, 0));
        Assert.That(top, Is.TypeOf<CommandAccepted>());
        Assert.That(((CommandAccepted)top).Order, Is.EqualTo(c));
        Assert.That(Ranked(engine), Is.EqualTo(new[] { c, a, b, d }));

        engine.Execute(new RankOrder(c, 3));
        Assert.That(Ranked(engine), Is.EqualTo(new[] { a, b, d, c }));

        engine.Execute(new RankOrder(a, 1));
        Assert.That(Ranked(engine), Is.EqualTo(new[] { b, a, d, c }));

        foreach (var refused in new[] { new RankOrder(a, 4), new RankOrder(a, -1), new RankOrder(new OrderId(99), 0) })
        {
            var snapshot = engine.Snapshot;
            Assert.That(engine.Execute(refused), Is.TypeOf<CommandRefused>(), refused.ToString());
            Assert.That(Ranked(engine), Is.EqualTo(new[] { b, a, d, c }));
            Assert.That(engine.Snapshot, Is.SameAs(snapshot));
        }

        // The placing order is not the rank and is never moved by it.
        Assert.That(engine.State.Orders.All.Select(o => o.Id), Is.EqualTo(new[] { a, b, c, d }));
    }

    [Test]
    public void PlacingAPlanWithARefusal_IsRefused_AndChangesNothing()
    {
        var engine = Shipped.Engine();
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(Component, 16_000), Recipe: new SchematicId("no_such")));
        Assert.That(plan.Refusal, Is.Not.Null, "fixture: the plan is not refused");
        var written = Core.State.Save.WorldSave.Write(engine.Catalog, engine.State);
        var snapshot = engine.Snapshot;

        var result = engine.Execute(new PlaceOrder(plan));

        Assert.That(result, Is.TypeOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo(plan.Refusal));
        Assert.That(engine.State.Orders.All, Is.Empty);
        Assert.That(Core.State.Save.WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(written));
        Assert.That(engine.Snapshot, Is.SameAs(snapshot));
    }

    [Test]
    public void PlacingAJobInAnUnbuiltRoom_IsRefused()
    {
        // A plan a few ticks old, or one the player picked a room for, is checked against the world now.
        var engine = Shipped.Engine();
        var request = Press();
        var stale = new OrderPlan(
            request, new[] { new PlannedJob(PressComponents, 1, FactoryB, 8) },
            Array.Empty<Shortage>(), Array.Empty<StockUse>(), false, 8, null);
        var written = Core.State.Save.WorldSave.Write(engine.Catalog, engine.State);

        var result = engine.Execute(new PlaceOrder(stale));

        Assert.That(result, Is.TypeOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo("Factory Beta is not built."));
        Assert.That(Core.State.Save.WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(written));
    }

    [Test]
    public void PlacingAJobInARoomOfAnotherKind_IsRefused_InThePlayersWords()
    {
        // The composer shows a placing refusal as the kernel words it (ruling R26): room and recipe by label.
        var engine = Shipped.Engine();
        var request = Press();
        var wrongRoom = new OrderPlan(
            request, new[] { new PlannedJob(PressComponents, 1, ReactorA, 8) },
            Array.Empty<Shortage>(), Array.Empty<StockUse>(), false, 8, null);

        var result = engine.Execute(new PlaceOrder(wrongRoom));

        Assert.That(result, Is.TypeOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo("Matter Reactor Alpha cannot run Component from Basic Metals."));
    }

    [Test]
    public void APlanMadeBeforeAnotherBotOrder_IsRefused_WhenTheHangarHasNoPlaceLeft()
    {
        // Six places. A plan for six bots, then one bot placed: the six no longer fit, and the hangar
        // is read again at placing rather than trusted from the plan.
        var engine = Shipped.Engine();
        var six = engine.PlanOrder(new OrderRequest(new ItemAmount(ExtractionBot, 6_000)));
        Assert.That(six.Refusal, Is.Null, "fixture: six bots fit an empty hangar");
        Place(engine, new OrderRequest(new ItemAmount(ExtractionBot, 1_000)));

        var result = engine.Execute(new PlaceOrder(six));

        Assert.That(result, Is.TypeOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo(OrderPlanner.NoHangarPlace));
        Assert.That(engine.State.Orders.All, Has.Count.EqualTo(1));
        Assert.That(engine.PlanOrder(new OrderRequest(new ItemAmount(ExtractionBot, 5_000))).Refusal, Is.Null);
    }

    [Test]
    public void AnOrderStorageAlreadyCovers_IsCompleteAtOnce()
    {
        // Components, which a factory makes. What a reactor makes is a stock order, made in full whatever
        // storage holds (ReactorTests.AStockOrder_MakesItsFullAmount_WhateverStorageHolds).
        var engine = OrderEngine.WithHold(new ItemAmount(Component, 2_000));

        var order = Place(engine, new OrderRequest(new ItemAmount(Component, 1_000)));

        Assert.That(order.Jobs, Is.Empty);
        Assert.That(order.State, Is.EqualTo(OrderState.Complete));
        Assert.That(engine.State.Orders.Ranked, Is.Empty);
        Assert.That(engine.State.Orders.All, Is.EqualTo(new[] { order }));
    }

    [Test]
    public void AnOrderStorageDoesNotCover_StaysActive_EvenWithNoJob()
    {
        // No recipe makes Matter Mix and the extractor makes hydrogen by itself, so neither order has
        // a job. The hold has 1,500 kg of Matter Mix and less hydrogen than asked: both are waiting on
        // storage, not finished, and stay in the rank until it covers them.
        var engine = Shipped.Engine();
        var held = engine.State.Vessel.Storages.Single(s => s.Id == ResourceStorage).Stock;
        Assert.That(held.Where(s => s.Item == Hydrogen).Sum(s => s.Amount), Is.LessThan(1_000_000), "fixture: the hold has 1,000 kg of hydrogen");

        var mix = Place(engine, new OrderRequest(new ItemAmount(MatterMix, 5_000_000)));
        var hydrogen = Place(engine, new OrderRequest(new ItemAmount(Hydrogen, 1_000_000)));

        Assert.That((mix.Jobs, hydrogen.Jobs), Is.EqualTo((Array.Empty<TaskId>(), Array.Empty<TaskId>())), "fixture: neither order has a job");
        Assert.That((mix.State, hydrogen.State), Is.EqualTo((OrderState.Active, OrderState.Active)));
        Assert.That(Ranked(engine), Is.EqualTo(new[] { mix.Id, hydrogen.Id }));
    }

    [Test]
    public void EveryFacility_StartsOnTheFirstProgramOfItsKind_WithABatchOfOne()
    {
        var engine = Shipped.Engine();

        Assert.That(
            engine.State.Vessel.Facilities.Select(f => (f.Id, Program: f.Program?.Value)),
            Is.EquivalentTo(engine.Snapshot.Executors.Select(e => (e.Id, Program: e.Type switch
            {
                FacilityType.Factory => "basic",
                FacilityType.MatterReactor => "basic_reactor",
                FacilityType.MissionDock => "empty",
                _ => null,
            }))));
        Assert.That(
            engine.State.Vessel.Facilities.Select(f => (f.BatchRuns, f.Batch, f.PendingScrap)),
            Is.All.EqualTo((1, (Batch?)null, 0L)));
        Assert.That(
            engine.Snapshot.Executors.Select(e => e.Program),
            Is.EqualTo(engine.State.Vessel.Facilities.Select(f => f.Program)), "the snapshot says the same");
    }

    [Test]
    public void AFacility_TakesAProgramOfItsOwnKindOnly()
    {
        var engine = Shipped.Engine();
        var factory = engine.State.Vessel.Facilities.Single(f => f.Id == FactoryA);

        Assert.That(engine.Execute(new SetRoomProgram(FactoryA, FullLoad, 10)), Is.TypeOf<CommandAccepted>());
        Assert.That((factory.Program, factory.BatchRuns), Is.EqualTo(((ProgramId?)FullLoad, 10)));
        Assert.That(engine.Execute(new SetRoomProgram(DockA, new ProgramId("empty"), 1)), Is.TypeOf<CommandAccepted>());

        var before = engine.Snapshot;
        string Refusal(ExecutorId facility, string program) =>
            ((CommandRefused)engine.Execute(new SetRoomProgram(facility, new ProgramId(program), 2))).Reason;

        Assert.That(Refusal(ReactorA, "full_load"), Is.EqualTo("Full Load is for a factory, not for Matter Reactor Alpha."));
        Assert.That(Refusal(FactoryA, "basic_reactor"), Is.EqualTo("Basic Reactor is for a reactor, not for Factory Alpha."));
        Assert.That(Refusal(FactoryA, "empty"), Is.EqualTo("Empty is for a launch pad, not for Factory Alpha."));
        Assert.That(Refusal(Extractor01, "basic"), Is.EqualTo("'extractor_01' runs no program."));
        Assert.That(Refusal(FactoryA, "skip"), Is.EqualTo("There is no program 'skip'."));
        Assert.That(engine.Snapshot, Is.SameAs(before), "a refusal changes nothing");
        Assert.That((factory.Program, factory.BatchRuns), Is.EqualTo(((ProgramId?)FullLoad, 10)));
    }

    /// <summary>
    /// Planning is a reading: a world with orders under way is planned against twice, and its save is
    /// the same bytes after as before, and the two plans are the same plan.
    /// </summary>
    [Test]
    public void PlanningAnOrder_ChangesNothing_AndPlanningItTwice_GivesTheSamePlan()
    {
        var engine = Shipped.StockedEngine();
        Place(engine, new OrderRequest(new ItemAmount(OrderEngine.Bulkhead, 2_000)));
        Place(engine, Press(2));
        engine.Advance(40);
        var written = Core.State.Save.WorldSave.Write(engine.Catalog, engine.State);
        var snapshot = engine.Snapshot;
        var request = new OrderRequest(new ItemAmount(OrderEngine.Bulkhead, 3_000));

        var first = engine.PlanOrder(request);
        var second = engine.PlanOrder(request);

        Assert.That(Core.State.Save.WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(written));
        Assert.That(engine.Snapshot, Is.SameAs(snapshot));
        Assert.That(first.Jobs, Is.Not.Empty, "fixture: the plan makes something");
        Assert.That(
            (second.Jobs, second.Shortages, second.Uses.Select(u => (u.Item, u.Quantity, string.Join(",", u.AlsoCountedOnBy))),
                second.WillOverfillStorage, second.EstimatedTicks, second.Refusal),
            Is.EqualTo((first.Jobs, first.Shortages, first.Uses.Select(u => (u.Item, u.Quantity, string.Join(",", u.AlsoCountedOnBy))),
                first.WillOverfillStorage, first.EstimatedTicks, first.Refusal)));
    }

    /// <summary>
    /// A second order is planned on the free stock the first's call left: a kit and a half of Matter
    /// Mix, one kit called, and the second refining is short the half it lacks.
    /// </summary>
    [Test]
    public void ASecondOrder_PlansOnWhatTheFirstsCallLeftFree()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(MatterMix, 375_000));
        Place(engine, new OrderRequest(new ItemAmount(BasicMetals, 50_000), Recipe: SeparateBasic));
        engine.Advance(1);
        Assert.That(engine.Free(ResourceStorage, MatterMix), Is.EqualTo(125_000), "fixture: one kit is called");

        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(BasicMetals, 50_000), Recipe: SeparateBasic));

        Assert.That(plan.Shortages, Is.EqualTo(new[] { new Shortage(MatterMix, 125_000) }));
        Assert.That(plan.Uses.Select(u => (u.Item, u.Quantity)), Is.EqualTo(new[] { (MatterMix, 125_000L) }));
    }

    /// <summary>
    /// Stock outside the main storage is not supply: Basic Metals put by hand in Factory Alpha's room
    /// are not counted, and a press still needs all its metal from the reactors.
    /// </summary>
    [Test]
    public void StockInARoom_IsNotSupply()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(MatterMix, 1_000_000));
        engine.State.Vessel.Storages.Single(s => s.Id == FactoryABuffer).Stock.Add(new StoredItem(BasicMetals, 80_000));

        var plan = engine.PlanOrder(Press());

        Assert.That(plan.Jobs.Select(j => (j.Schematic, j.Runs)), Is.EqualTo(new[] { (PressComponents, 1) }));
        Assert.That(plan.Raws.Single(r => r.Item == BasicMetals), Is.EqualTo(new RawNeed(BasicMetals, 80_000, 0, RawSource.Reactors)));
        Assert.That(plan.Uses.Select(u => u.Item), Does.Not.Contain(BasicMetals));
    }

    /// <summary>
    /// A line is a way into a room only in its own direction: with Reactor Alpha's feed unbuilt and its
    /// return still built, the refining goes to Reactor Beta, though Alpha is declared first.
    /// </summary>
    [Test]
    public void ALineRunningTheOtherWay_IsNoWayIntoARoom()
    {
        var engine = OrderEngine.WithReactorBeta(new ItemAmount(MatterMix, 1_000_000));
        Assert.That(engine.PlanOrder(new OrderRequest(new ItemAmount(BasicMetals, 50_000), Recipe: SeparateBasic)).Jobs.Single().Room,
            Is.EqualTo(ReactorA), "fixture: with both lines built, Alpha takes it");
        engine.State.Vessel.Transports.Single(t => t.Id == ReactorAFeed).Built = false;
        Assert.That(engine.State.Vessel.Transports.Single(t => t.Id == ReactorAReturn).Built, Is.True, "fixture");

        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(BasicMetals, 50_000), Recipe: SeparateBasic));

        Assert.That(plan.Jobs.Single().Room, Is.EqualTo(ReactorB));
    }

    /// <summary>A plan whose recipe was locked after it was made is refused at placing, in the player's words.</summary>
    [Test]
    public void PlacingAJobOfALockedRecipe_IsRefused_AndChangesNothing()
    {
        var engine = Shipped.Engine();
        var plan = engine.PlanOrder(Press());
        Assert.That(plan.Refusal, Is.Null, "fixture");
        engine.State.Progress.UnlockedSchematics.Remove(PressComponents);
        var written = Core.State.Save.WorldSave.Write(engine.Catalog, engine.State);

        var result = engine.Execute(new PlaceOrder(plan));

        Assert.That(result, Is.TypeOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo("Component from Basic Metals is not unlocked."));
        Assert.That(Core.State.Save.WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(written));
    }

    [TestCase(0)]
    [TestCase(100)]
    public void ABatchOutsideOneTo99_IsRefused(int batch)
    {
        var engine = Shipped.Engine();
        var snapshot = engine.Snapshot;

        var result = engine.Execute(new SetRoomProgram(FactoryA, FullLoad, batch));

        Assert.That(result, Is.TypeOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo($"A batch is 1 to 99 runs, not {batch}."));
        var factory = engine.State.Vessel.Facilities.Single(f => f.Id == FactoryA);
        Assert.That((factory.Program, factory.BatchRuns), Is.EqualTo(((ProgramId?)Basic, 1)));
        Assert.That(engine.Snapshot, Is.SameAs(snapshot));
    }
}
