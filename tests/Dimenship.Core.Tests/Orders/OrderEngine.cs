using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Programs;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// What the room tests do to an engine, written once: place an order the way the shell will (plan,
/// then <see cref="PlaceOrder"/> through <see cref="SimulationEngine.Execute"/>), set a room's program,
/// and run until an order is done. Test support, as <see cref="Shipped"/> is.
/// </summary>
internal static class OrderEngine
{
    public static readonly ItemId Bulkhead = new("bulkhead");
    public static readonly SchematicId AssembleBulkheads = new("assemble_bulkheads");
    public static readonly ProgramId Basic = new("basic");
    public static readonly ProgramId FullLoad = new("full_load");
    public static readonly ProgramId BasicReactor = new("basic_reactor");

    /// <summary>
    /// Plans and places an order for <paramref name="quantity"/> milli-units of <paramref name="item"/>,
    /// asserting the plan is not refused and the command is accepted.
    /// </summary>
    public static Order Order(
        SimulationEngine engine,
        ItemId item,
        long quantity,
        SchematicId? recipe = null,
        ExecutorId? room = null)
    {
        IReadOnlyDictionary<SchematicId, ExecutorId>? rooms = recipe is { } chosen && room is { } picked
            ? new Dictionary<SchematicId, ExecutorId> { [chosen] = picked }
            : null;
        return Place(engine, engine.PlanOrder(new OrderRequest(new ItemAmount(item, quantity), Recipe: recipe, Rooms: rooms)));
    }

    /// <summary>Places a plan and answers its order, asserting neither is refused.</summary>
    public static Order Place(SimulationEngine engine, OrderPlan plan)
    {
        Assert.That(plan.Refusal, Is.Null, "fixture: the plan is refused");
        var result = engine.Execute(new PlaceOrder(plan));
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return engine.State.Orders.Find(((CommandAccepted)result).Order!.Value)!;
    }

    /// <summary>Plays until <paramref name="reached"/>, holding the roster and the vessel's material to their rules after every tick.</summary>
    public static void Until(SimulationEngine engine, Func<bool> reached, Action? eachTick = null)
    {
        var ledger = new MaterialLedger(engine);
        for (var tick = 0; !reached(); tick++)
        {
            Assert.That(tick, Is.LessThan(5_000), $"fixture: never reached; Factory Alpha says {WaitLine(engine, DefaultVessel.FactoryA)}");
            ledger.Advance(1);
            Roster.AssertHolds(engine);
            eachTick?.Invoke();
        }
    }

    /// <summary>A shipped purpose's basic set on a frame, and the program it is to start on, or null to leave that to the vessel.</summary>
    public static BotDesign Design(string purpose, ItemId frame, ProgramId? program = null) => new(Shipped.BasicSet(purpose, frame), program);

    /// <summary>How many more bots may be ordered, as the planner reads it.</summary>
    public static long HangarPlaces(SimulationEngine engine) =>
        Collaborators.Over(engine.Catalog, engine.State).Orders().HangarPlacesLeft;

    /// <summary>What ASSEMBLE asks for a design, planned: refused or not, as the caller expects.</summary>
    public static OrderPlan PlanFor(SimulationEngine engine, BotDesign design, ExecutorId? factory = null)
    {
        var request = BotOrder.New(engine.Snapshot, design);
        return engine.PlanOrder(factory is { } picked
            ? request with { Rooms = new Dictionary<SchematicId, ExecutorId> { [JobRecipe.SetupOf(design.Build.Frame)] = picked } }
            : request);
    }

    /// <summary>Plans and places an order for one bot of a design, asserting neither is refused.</summary>
    public static Order Order(SimulationEngine engine, BotDesign design, ExecutorId? factory = null) =>
        Place(engine, PlanFor(engine, design, factory));

    /// <summary>
    /// Queues by hand, above it, every part a goal lacks that a factory makes, and then the goal, which it answers: an order
    /// plans no parts (tasks book their material spec, Decision 1). What a reactor makes is left to the reactors' programs.
    /// </summary>
    public static Order OrderWithParts(SimulationEngine engine, ItemId item, long quantity, SchematicId? recipe = null)
    {
        foreach (var part in engine.PlanOrder(new OrderRequest(new ItemAmount(item, quantity), Recipe: recipe)).Takes)
        {
            var maker = engine.Catalog.Schematics.ForOutput(part.Item).FirstOrDefault();
            if (part.Lacked > 0 && maker?.RequiredFacilityType == FacilityType.Factory)
            {
                OrderWithParts(engine, part.Item, part.Lacked, maker.Id);
            }
        }

        return Order(engine, item, quantity, recipe);
    }

    /// <summary>
    /// Sets a room's program through the command, asserting it is accepted. With Basic and a batch other than
    /// its own one, the room runs a written copy of Basic with that number (<see cref="OrderedBatch"/>).
    /// </summary>
    public static void Program(SimulationEngine engine, ExecutorId room, ProgramId program, int batch = 1)
    {
        if (program == Basic && batch != 1)
        {
            OrderedBatch(engine, room, batch);
            return;
        }

        var result = engine.Execute(new SetRoomProgram(room, program));
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    /// <summary>Writes a copy of Basic whose queued work goes <paramref name="batches"/> at a time, and runs it in the room.</summary>
    public static ProgramId OrderedBatch(SimulationEngine engine, ExecutorId room, int batches)
    {
        var rules = SpecPrograms.FactoryRules(SpecPrograms.FullRuns(batches));
        return Run(engine, room, $"By {batches} {room}", rules);
    }

    /// <summary>Writes a program of the room's kind and runs it there, answering its id.</summary>
    public static ProgramId Run(SimulationEngine engine, ExecutorId room, string name, params ProgramRule[] rules)
    {
        var type = engine.Catalog.Facility(Room(engine, room).Archetype)!.Type;
        var result = engine.Execute(new AddProgram(type, name, rules));
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        var program = ((CommandAccepted)result).Program!.Value;
        Program(engine, room, program);
        return program;
    }

    /// <summary>Puts stock into the main hold as if it had always been there.</summary>
    public static void Deposit(SimulationEngine engine, ItemId item, long quantity)
    {
        var stock = engine.State.Vessel.Storages.Single(s => s.Id == engine.State.Vessel.Hold).Stock;
        var at = stock.FindIndex(s => s.Item == item);
        if (at < 0)
        {
            stock.Add(new StoredItem(item, quantity));
        }
        else
        {
            stock[at] = stock[at] with { Amount = stock[at].Amount + quantity };
        }
    }

    /// <summary>
    /// Advances one tick at a time until the order is complete, and answers the ticks it took. Fails,
    /// naming where every room stood, when <paramref name="limit"/> ticks pass first.
    /// </summary>
    public static long RunUntilComplete(SimulationEngine engine, OrderId order, long limit)
    {
        var placed = engine.State.Orders.Find(order)!;
        for (var ticks = 1L; ticks <= limit; ticks++)
        {
            engine.Advance(1);
            if (placed.State == OrderState.Complete)
            {
                return ticks;
            }
        }

        Assert.Fail(
            $"order {order} did not complete within {limit} ticks; rooms: "
            + string.Join("; ", engine.Snapshot.Executors.Where(e => e.Room is not null)
                .Select(e => $"{e.Id} {e.Room!.Wait} {e.Room.Missing}")));
        return limit;
    }

    public static FacilityInstance Room(SimulationEngine engine, ExecutorId room) =>
        engine.State.Vessel.Facilities.Single(f => f.Id == room);

    /// <summary>What the screen says a room is waiting for, as the player reads it now.</summary>
    public static string WaitLine(SimulationEngine engine, ExecutorId room) =>
        WaitText.For(engine.Snapshot, engine.Catalog, room);

    public static TaskInstance Job(SimulationEngine engine, Order order, int index = 0) =>
        engine.State.Tasks.Task(order.Jobs[index])!;

    /// <summary>The unfinished hauls of one purpose, in the registry's order.</summary>
    public static IReadOnlyList<TaskInstance> Hauls(SimulationEngine engine, HaulPurpose purpose) =>
        engine.State.Tasks.All.Where(t => t.Purpose == purpose && !t.IsFinished).ToList();

    /// <summary>A shipped vessel whose hold opens with exactly this stock and nothing else.</summary>
    public static SimulationEngine WithHold(params ItemAmount[] stock) =>
        SimulationEngine.NewGame(Shipped.Catalog, Shipped.ReadyHull.WithHoldStock(stock));

    /// <summary>The same, with Reactor Beta built, so two reactors can want one kit.</summary>
    public static SimulationEngine WithReactorBeta(params ItemAmount[] stock)
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.ReadyHull.WithHoldStock(stock));
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.ReactorB).Built = true;
        return new SimulationEngine(Shipped.Catalog, state);
    }

    /// <summary>The same, with Factory Beta built, so two rooms can want one kit by their orders' rank.</summary>
    public static SimulationEngine WithFactoryBeta(params ItemAmount[] stock)
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.ReadyHull.WithHoldStock(stock));
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryB).Built = true;
        return new SimulationEngine(Shipped.Catalog, state);
    }

    /// <summary>Sets factories on a program that makes what is queued and answers no need.</summary>
    public static void TakesQueuedWorkOnly(SimulationEngine engine, params ExecutorId[] factories)
    {
        var program = Run(engine, factories[0], "Queued work only",
            SpecPrograms.Job(SpecPrograms.If(new FactHolds(Fact.HasOrderedWork), new RuleStep[] { new TakeOrderedWork(SpecPrograms.FullRuns(1)) })),
            SpecPrograms.LoadWhatJobNeeds);
        foreach (var factory in factories.Skip(1))
        {
            Program(engine, factory, program);
        }
    }

    /// <summary>
    /// Sets a factory on a program that makes what is queued, so much at a time, and with nothing queued the Components others
    /// need. The starting programs make what is queued and nothing else (tasks book their material spec, Decision 4).
    /// </summary>
    public static ProgramId MakesTheQueueThenComponents(SimulationEngine engine, ExecutorId factory, JobSize queued) =>
        Run(engine, factory, "Queue then parts",
            SpecPrograms.Job(SpecPrograms.If(new FactHolds(Fact.HasNoJob), new RuleStep[]
            {
                SpecPrograms.If(new FactHolds(Fact.HasOrderedWork),
                    new RuleStep[] { new TakeOrderedWork(queued) },
                    new RuleStep[] { SpecPrograms.MakesNeeded(DefaultVessel.Component, 5) }),
            })),
            SpecPrograms.LoadWhatJobNeeds);

    /// <summary>Sets a factory on a program that makes the Components others need and takes nothing queued: a factory given over to one thing.</summary>
    public static void MakesNeededComponents(SimulationEngine engine, ExecutorId factory) =>
        Run(engine, factory, "Parts only",
            SpecPrograms.Job(SpecPrograms.If(
                SpecPrograms.Needed(DefaultVessel.Component),
                new RuleStep[] { new SetJob(DefaultVessel.Component, SpecPrograms.UpToNeed(5)) })),
            SpecPrograms.LoadWhatJobNeeds);

    /// <summary>Both factories built, with metals to spare and no component aboard: a module waits for nothing else.</summary>
    public static SimulationEngine FactoriesShortOfComponents() =>
        WithFactoryBeta(
            new ItemAmount(DefaultVessel.BasicMetals, 5_000_000), new ItemAmount(DefaultVessel.TechnicalMaterials, 500_000));

    public static long InHold(SimulationEngine engine, ItemId item) =>
        engine.Available(engine.State.Vessel.Hold, item);
}
