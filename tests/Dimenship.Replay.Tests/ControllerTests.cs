using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Replay.Tests;

/// <summary>
/// The policy hook and the reference controllers (E2). A controller acts only through the door the
/// player uses, so what is pinned here is that the door counts what passes through it, that the
/// baseline is still the baseline, and that each policy does the one thing that distinguishes it.
/// </summary>
public class ControllerTests
{
    private static readonly ContentLoadResult Content =
        new JsonContentSource(new DirectoryContentFileSystem(Path.Combine(AppContext.BaseDirectory, "content")))
            .Load();

    private static ContentCatalog Catalog =>
        Content.Catalog
        ?? throw new InvalidOperationException(
            "the shipped content does not load:\n" + string.Join("\n", Content.Errors));

    private static ReplayScript Script(string json)
    {
        var result = ReplayScript.Parse(json, Catalog, Content.Scenarios);
        Assert.That(result.Errors, Is.Empty, "the fixture script does not parse");
        return result.Script!;
    }

    private static ReplayScript Shipped(string file) =>
        Script(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scripts", file)));

    private static ReplayResult Run(ReplayScript script, IController? controller = null) =>
        Replay.Run(Catalog, Content.Scenarios.Single(s => s.Id == script.Scenario), script, controller);

    private static ReplayScript OneDemand(string item, long quantity, long endTick, string? destination = null) =>
        Script($$"""
            {
              "scenario": "default_vessel",
              "endTick": {{endTick}},
              "demands": [ { "id": "parts", "tick": 0, "item": "{{item}}", "quantity": {{quantity}}{{(destination is null ? "" : $", \"destination\": \"{destination}\"")}} } ]
            }
            """);

    /// <summary>Orders once at tick 0, and tries to hold an order that does not exist.</summary>
    private sealed class OrderOnce : IController
    {
        public string Name => "order once";

        public void Decide(ControllerContext context)
        {
            if (context.Now != 0)
            {
                return;
            }

            context.Order(new ItemAmount(new ItemId("component"), 1000));
            context.Execute(new HoldOrder(new OrderId(999)));
        }
    }

    /// <summary>
    /// Once Reactor Beta is built, orders Technical Materials, of which the hold has none, with their
    /// separation picked for the given room (<see cref="OrderRequest.Rooms"/>). Unpicked, the planner
    /// gives the job to the first able room, so separation on the other can only be the pick's doing.
    /// </summary>
    private sealed class AssignOnce(string facility) : IController
    {
        public string Name => "assign once";

        public bool Ordered { get; private set; }

        public OrderId? Order { get; private set; }

        public void Decide(ControllerContext context)
        {
            if (Ordered || !context.Snapshot.Executors.Single(e => e.Id == new ExecutorId("reactor_b")).Built)
            {
                return;
            }

            Ordered = true;
            Order = context.Order(
                new ItemAmount(new ItemId("technical_materials"), 400),
                assign: new[] { new ScriptedAssignment(new SchematicId("separate_technical"), new ExecutorId(facility)) });
        }
    }

    /// <summary>Reactor Beta built on a stocked hold: its unit is 8,000 kg of metal and the opening
    /// has 6,200.</summary>
    private static ReplayScript BuildReactorBeta() =>
        Script("""
            {
              "scenario": "default_vessel",
              "readyHull": true,
              "endTick": 900,
              "stock": [ { "item": "matter_mix", "quantity": 100000000 }, { "item": "basic_metals", "quantity": 40000000 } ],
              "demands": [ { "id": "build_reactor_b", "tick": 0, "item": "matter_reactor_construction_unit",
                             "quantity": 1000, "assemble": "reactor_b" } ]
            }
            """);

    private static long Working(ReplayResult result, string facility) =>
        result.FacilityTime.Single(f => f.Facility == new ExecutorId(facility))
            .TicksByCategory[(int)UtilizationCategory.Working];

    [TestCase("reactor_a", "reactor_b")]
    [TestCase("reactor_b", "reactor_a")]
    public void AControllersOrder_CanPickARoom_AndAPickThatMovesAJobCountsAsAnIntervention(string picked, string other)
    {
        // Picking the room the planner would have chosen moves nothing and counts nothing; picking
        // the other moves the job, and counts once. Which one the planner chooses is its business, so
        // the test asks both ways round and finds which was the move.
        var pick = new AssignOnce(picked);
        var result = Run(BuildReactorBeta(), pick);

        Assert.That(pick.Ordered, Is.True, "fixture: Reactor Beta was never built");
        Assert.That(pick.Order, Is.Not.Null);
        Assert.That(Working(result, picked), Is.GreaterThan(0), "the separation was not where it was picked");
        Assert.That(Working(result, other), Is.Zero, "the separation was split, or ran where it was not picked");
        Assert.That(result.Interventions, Is.EqualTo(2 + result.Assignments), "the build, the order, and a move if it was one");
    }

    [Test]
    public void APickTheRoomsCannotHonour_IsRefusedByPlanning_AndCountsForNothing()
    {
        // A factory cannot separate. The picker would not offer it, and planning refuses the order
        // that names it, so the order changed nothing.
        var pick = new AssignOnce("factory_a");
        var result = Run(BuildReactorBeta(), pick);

        Assert.That(pick.Ordered, Is.True, "fixture: Reactor Beta was never built");
        Assert.That(pick.Order, Is.Null);
        Assert.That(result.ControllerOrders.Single().PlacedAtTick, Is.Null);
        Assert.That(result.ControllerOrders.Single().Refusal, Is.Not.Empty);
        Assert.That((result.Interventions, result.Assignments), Is.EqualTo((1, 0)));
    }

    /// <summary>
    /// Orders components at tick 0 and, from tick 1, reads the hold's free metal as a policy does,
    /// beside the same number worked out from the hauls: present less what every unfinished call or
    /// delivery out of the hold has still to load.
    /// </summary>
    private sealed class ReadsFreeMetal : IController
    {
        public string Name => "reads free metal";

        public List<(long Read, long Expected, long SetAside)> Readings { get; } = new();

        public void Decide(ControllerContext context)
        {
            var metal = new ItemId("basic_metals");
            if (context.Now == 0)
            {
                context.Order(new ItemAmount(new ItemId("component"), 16_000));
                return;
            }

            var snapshot = context.Snapshot;
            var hold = snapshot.Hold!.Value;
            var setAside = snapshot.Tasks
                .Where(t => t.State != TaskState.Complete && t.Purpose is HaulPurpose.Call or HaulPurpose.Delivery
                    && t.Action is Transfer { Quantity: not null } transfer && transfer.From == hold && transfer.Item == metal)
                .Sum(t => ((Transfer)t.Action).Quantity!.Value - t.LoadedQuantity);
            var present = snapshot.Storages.Single(s => s.Id == hold).Items.Single(i => i.Id == metal).Amount;
            Readings.Add((context.FreeInHold(metal), present - setAside, setAside));
        }
    }

    [Test]
    public void FreeInHold_SubtractsWhatRoomsHaveSetAside_Once()
    {
        // The snapshot's held stock counts what calls and deliveries have set aside (Task 10), and
        // FreeInHold took it off a second time, so replenishment ordered for stock the hold had.
        var reader = new ReadsFreeMetal();
        Run(OneDemand("component", 1_000, 40), reader);

        Assert.That(reader.Readings.Any(r => r.SetAside > 0), Is.True, "fixture: no call ever set metal aside");
        Assert.That(reader.Readings.Select(r => r.Read), Is.EqualTo(reader.Readings.Select(r => r.Expected)));
    }

    [Test]
    public void QueueOrder_IsTheRunWithNoController_ByteForByte()
    {
        var script = Shipped("smoke.json");

        Assert.That(
            ReplayReport.Format(Run(script, new QueueOrder())), Is.EqualTo(ReplayReport.Format(Run(script))));
    }

    [TestCaseSource(typeof(Policies), nameof(Policies.Names))]
    public void EveryPolicy_RunTwice_GivesByteIdenticalReports(string policy)
    {
        var script = Shipped("e1-b-urgent.json");

        var first = ReplayReport.Format(Run(script, Policies.Create(policy)));
        var second = ReplayReport.Format(Run(script, Policies.Create(policy)));

        Assert.That(second, Is.EqualTo(first));
    }

    [Test]
    public void EveryPolicyName_CreatesAController_AndNoOtherNameDoes()
    {
        Assert.That(Policies.Names.Select(Policies.Create), Has.All.Not.Null);
        Assert.That(Policies.Create("fifo"), Is.Null);
    }

    [Test]
    public void AControllersOrder_IsPlacedLikeADemand_AndARefusedCommandCountsForNothing()
    {
        var result = Run(OneDemand("component", 1000, 400), new OrderOnce());

        var order = result.ControllerOrders.Single();
        Assert.That(order.Demand.Id, Is.EqualTo("component#1"));
        Assert.That(order.PlacedAtTick, Is.EqualTo(0));
        Assert.That(order.ReadyAtTick, Is.Not.Null, "the order should be made like any demand");
        Assert.That(result.ControllerCommands.Single(), Is.EqualTo(new ControllerCommands("HoldOrder", 0, 1)));
        Assert.That(result.Interventions, Is.EqualTo(2), "the scripted demand and the order; not the refusal");
        Assert.That(ReplayReport.Format(result), Does.Contain("- Policy: order once"));
    }

    [Test]
    public void SimpleReplenishment_OrdersAgainAtEveryReading_WhileItsFirstOrderIsStillBeingMade()
    {
        // Forty frames outlast two readings, and a reading counts only what is in the hold free, so
        // it orders again while its first order is still being made. Ten no longer do: seven of them
        // are home by the second reading, which then orders only the three still missing.
        const long reading = SimpleReplenishment.ReadingTicks;
        var result = Run(OneDemand("robot_frame", 40_000, 2 * reading), new SimpleReplenishment());

        Assert.That(
            result.ControllerOrders.Select(o => (o.Demand.Tick, o.Demand.Goal.Quantity)),
            Is.EqualTo(new[] { (0L, 40_000L), (reading, 40_000L), (2 * reading, 40_000L) }));
        Assert.That(
            result.ControllerOrders[0].ReadyAtTick ?? long.MaxValue, Is.GreaterThan(2 * reading),
            "the first order should still be in production at the last reading");
    }

    [TestCase("e1-a-sustained.json", "queue-order")]
    [TestCase("e1-a-sustained.json", "replenishment")]
    [TestCase("e1-c-held-out.json", "queue-order")]
    [Ignore("Plays the old rules until Task 9 of docs/superpowers/plans/2026-12-25-tasks-book-their-material.md")]
    public void EveryScriptedDemandOfTheExperiment_IsDelivered(string file, string policy)
    {
        // The improved controller went with priority levels and the old plans (room programs plan,
        // Task 9); its two comparisons measured contention a bulkhead's one factory run took away.
        var result = Run(Shipped(file), Policies.Create(policy));

        Assert.That(result.Demands.Where(d => d.ReadyAtTick is null).Select(d => d.Demand.Id), Is.Empty);
    }

    [Test]
    [Ignore("Plays the old rules until Task 9 of docs/superpowers/plans/2026-12-25-tasks-book-their-material.md")]
    public void AStockOrder_WaitsBehindEveryNeed_WhileAPolicyKeepsOrdering()
    {
        // Reactor program spec, Decision 5: a reactor makes ordered stock only when nothing is needed.
        // Replenishment orders modules and bulkheads again at every reading, so metal is always needed
        // and the upgrade's Technical Materials, ordered for storage at tick 0, are never reached.
        // Everything else the script asks for is delivered.
        var result = Run(Shipped("e1-b-urgent.json"), Policies.Create("replenishment"));

        Assert.That(
            result.Demands.Where(d => d.ReadyAtTick is null).Select(d => d.Demand.Id),
            Is.EqualTo(new[] { "upgrade_technical" }));
    }

    [TestCase("e1-b-urgent.json", "queue-order", "upgrade_modules")]
    [TestCase("e1-c-held-out.json", "replenishment", "robot_frame#2")]
    [Ignore("Plays the old rules until Task 9 of docs/superpowers/plans/2026-12-25-tasks-book-their-material.md")]
    public void ADoubleBookedOrder_WaitsForWhatNobodyIsMaking_UnderAPolicyThatNeverCancels(
        string file, string policy, string blocked)
    {
        // Room programs spec, Decision 6: storage belongs to everyone, and the first room to call
        // gets it. In B the expedition's bulkheads, ordered at tick 300, call the components the
        // upgrade's own pressing has put in storage for its modules; in C the policy's first frame
        // restock loses the components it counted on to another order the same way. The plan said so before it was placed, the room says nobody is
        // making what it lacks, and the remedy is the player's: cancel and order again. Neither
        // policy does, which is what these two runs measure. Every room behind the blocked job waits
        // its turn, because a room never skips its first job.
        var result = Run(Shipped(file), Policies.Create(policy));

        Assert.That(
            result.Unfinished.Where(u => u.Demand == blocked).Select(u => u.State),
            Has.Some.Match("^MissingMaterial: component [0-9]+, nobody is making it$"),
            ReplayReport.Format(result));
    }
}
