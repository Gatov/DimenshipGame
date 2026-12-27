using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// A new bot is one order for a design (bot equipment spec, Decision 8): one job in one factory, which books, waits and is
/// cancelled as any job is, and whose unit becomes the bot it was made for once it stands whole in the hangar.
/// </summary>
public class DesignOrderTests
{
    private static readonly BotBuild BareHauler = BotBuilds.Empty(Shipped.Catalog, Hauler);
    private static readonly PurposeId Mining = new("mining");
    private static readonly ProgramId NearestRock = new("nearest_rock");

    /// <summary>Two factories, each with its line to the hangar, as preparing Factory Beta's space builds it.</summary>
    private static SimulationEngine Vessel(long metal = 5_000_000)
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, metal), new ItemAmount(TechnicalMaterials, 500_000));
        engine.State.Vessel.Transports.Single(line => line.Id == FactoryBHangar).Built = true;
        return engine;
    }

    private static ProgramId Written(SimulationEngine engine, string name)
    {
        var result = engine.Execute(new AddProgram(ProgramFor.OfPurpose(Mining), name, FieldVessel.SpreadOut));
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return ((CommandAccepted)result).Program!.Value;
    }

    private static void Accept(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    private static void Until(SimulationEngine engine, Func<bool> reached)
    {
        for (var tick = 0; !reached(); tick++)
        {
            Assert.That(tick, Is.LessThan(5_000), $"fixture: never reached; Factory Alpha says {WaitLine(engine, FactoryA)}");
            engine.Advance(1);
        }
    }

    /// <summary>The figures of the two bot recipes the designs replaced, read off them the day they went.</summary>
    [Test]
    public void TheTwoDesignsTheDemoBuilds_TakeTheMaterialTimeAndPowerTheirRecipesDid()
    {
        var miner = JobRecipe.Of(Shipped.Catalog, new Assemble(Design("mining", Hauler)));
        Assert.That(miner.Inputs, Is.EqualTo(new[] { new ItemAmount(BasicMetals, 300_000) }));
        Assert.That((miner.Energy.Value, new MachineRun(8, 2_400).Of(miner).TicksOf(1), miner.RequiredFacilityType), Is.EqualTo((4_800L, 16L, FacilityType.Factory)));

        var camera = JobRecipe.Of(Shipped.Catalog, new Assemble(Design("evidence", Surveyor)));
        Assert.That(camera.Inputs, Is.EqualTo(new[] { new ItemAmount(BasicMetals, 65_000), new ItemAmount(TechnicalMaterials, 35_000) }));
        Assert.That((camera.Energy.Value, new MachineRun(8, 2_400).Of(camera).TicksOf(1), camera.RequiredFacilityType), Is.EqualTo((7_200L, 24L, FacilityType.Factory)));
    }

    [Test]
    public void ADesign_IsMadeInOneFactory_AndItsBotEnrolledWithThatBuildAndProgram()
    {
        var engine = Vessel();
        var spread = Written(engine, "Spread Out");

        // Neither the frame's usual work nor its usual set: a Surveyor that mines, flying what the player wrote.
        var design = Design("mining", Surveyor, spread);
        var order = Order(engine, design, FactoryB);

        var job = Job(engine, order);
        Assert.That((order.Jobs.Count, job.Job, job.ExecutorId), Is.EqualTo((1, (TaskAction)new Assemble(design), FactoryB)));
        Assert.That((order.Goal, order.Destination), Is.EqualTo((new ItemAmount(Surveyor, 1_000), (StorageId?)Hangar)));

        RunUntilComplete(engine, order.Id, 5_000);

        var bot = engine.State.Bots.Bots.Single();
        Assert.That((bot.Build, bot.Program, bot.Hangar, bot.Name), Is.EqualTo((design.Build, (ProgramId?)spread, (StorageId?)Hangar, "SM-K8")));
        Assert.That(engine.Available(Hangar, Surveyor), Is.EqualTo(1_000));
        Assert.That(engine.State.Bots.Homebound, Is.Empty, "nobody is owed a bot any more");
        Assert.That(engine.State.Journal.Events.Count(e => e.Code == EventCode.BotEnrolled), Is.EqualTo(1));
    }

    [Test]
    public void ItBooksItsMaterial_AsAnyTaskDoes()
    {
        var engine = Vessel(metal: 400_000);
        var first = Order(engine, Design("mining", Hauler));

        var metal = PlanFor(engine, Design("mining", Hauler)).Takes.Single();
        Assert.That((metal.Item, metal.Asked, metal.InStorage), Is.EqualTo((BasicMetals, 300_000L, 100_000L)), "the first has booked its 300 kg");

        var second = Order(engine, Design("mining", Hauler));
        var setup = JobRecipe.SetupOf(Hauler);
        Assert.That(engine.Snapshot.Booked.Where(b => b.Item == BasicMetals).Select(b => (b.Amount, b.Recipe, b.Order)),
            Is.EqualTo(new[] { (300_000L, setup, (OrderId?)first.Id), (100_000L, setup, (OrderId?)second.Id) }));
        Assert.That(engine.Snapshot.Lacked.Where(l => l.Item == BasicMetals).Select(l => (l.Amount, l.Order)),
            Is.EqualTo(new[] { (200_000L, (OrderId?)second.Id) }));
    }

    [Test]
    public void ItIsRefused_OverItsVolume_WithAFittingInTheWrongSocket_AndWithTheHangarFull()
    {
        var engine = Vessel();
        var laser = new FittingId("mining_laser_mk1");
        var tooLarge = Shipped.BasicSet("mining", Surveyor)
            .With("thruster", new FittingId("heavy_thruster")).With("power", new FittingId("endurance_cell"));

        AssertRefused(engine, new BotDesign(tooLarge, null), "A Surveyor has 1,200 kg of space, and these fittings take 1,250 kg.");
        AssertRefused(engine, new BotDesign(BareHauler.With("power", laser), null), "Mining Laser Mk1 does not go in a power socket.");

        // Planned while there was a place, and placed when there was none.
        var stale = PlanFor(engine, new BotDesign(BareHauler, null));
        Roster.Put(engine.State, engine.Catalog, Hangar, Hauler, 6);
        AssertRefused(engine, new BotDesign(BareHauler, null), OrderPlanner.NoHangarPlace);
        Assert.That((engine.Execute(new PlaceOrder(stale)) as CommandRefused)?.Reason, Is.EqualTo(OrderPlanner.NoHangarPlace));
        Assert.That(engine.State.Orders.Ranked, Is.Empty);
    }

    /// <summary>The plan is refused in these words, and placing a plan somebody wrote without the refusal is refused in them too.</summary>
    private static void AssertRefused(SimulationEngine engine, BotDesign design, string reason)
    {
        var plan = PlanFor(engine, design);
        Assert.That(plan.Refusal, Is.EqualTo(reason));

        var job = PlanFor(engine, new BotDesign(BotBuilds.Empty(engine.Catalog, design.Build.Frame), null)).Job;
        var forged = plan with { Job = job, Refusal = null };
        Assert.That((engine.Execute(new PlaceOrder(forged)) as CommandRefused)?.Reason, Is.EqualTo(reason));
    }

    /// <summary>The bot lands in the hangar and nowhere else, so an order that sent it on would wait for it for good.</summary>
    [Test]
    public void ADesignSentAnywhereButTheHangar_IsRefused_InPlanningAndInPlacing()
    {
        const string reason = "A bot can be sent to the hangar only.";
        var engine = Vessel();
        var plan = engine.PlanOrder(BotOrder.New(engine.Snapshot, Design("mining", Hauler)));
        Assert.That(plan.Refusal, Is.Null, "fixture");
        foreach (var elsewhere in new[] { plan.Request with { Destination = DockAHold }, plan.Request with { AssemblyTarget = DockA } })
        {
            Assert.That(engine.PlanOrder(elsewhere).Refusal, Is.EqualTo(reason));
            var placed = engine.Execute(new PlaceOrder(plan with { Request = elsewhere }));
            Assert.That((placed as CommandRefused)?.Reason, Is.EqualTo(reason));
        }

        Assert.That(engine.State.Orders.All, Is.Empty);
    }

    /// <summary>Whether a bot can do its work is the player's business until a launch, so nothing here stops one that cannot.</summary>
    [Test]
    public void ADesignThatCannotWork_IsAccepted()
    {
        var engine = Vessel();
        var noPower = BareHauler.With("tool", new FittingId("mining_laser_mk1"));

        Order(engine, new BotDesign(BareHauler, NearestRock));
        Order(engine, new BotDesign(noPower, null));
        Until(engine, () => engine.State.Bots.Bots.Count == 2);

        Assert.That(engine.State.Bots.Bots.Select(b => (b.Name, b.Program)),
            Is.EquivalentTo(new[] { ("H-K8", (ProgramId?)null), ("HM-K8", NearestRock) }), "a bare frame has nothing to run a program with");
    }

    [Test]
    public void TwoHaulerDesigns_ChangeNothingOver_AndASurveyorAfterThem_Does()
    {
        var engine = Vessel();
        var orders = new[] { Design("mining", Hauler), new BotDesign(BareHauler, null), Design("evidence", Surveyor) }
            .Select(design => Order(engine, design, FactoryA)).ToList();

        var changedFor = new List<TaskId>();
        Until(engine, () =>
        {
            if (Room(engine, FactoryA).SwitchTarget is { } target && !changedFor.Contains(target))
            {
                changedFor.Add(target);
            }

            return orders.All(o => o.IsFinished);
        });

        Assert.That(changedFor, Is.EqualTo(new[] { orders[0].Jobs[0], orders[2].Jobs[0] }));
    }

    /// <summary>
    /// Two units of one frame are the same stock, so only the order their runs finished in says which bot the first of them
    /// is. Both are on the way at once here, or each would find its own entry the only one.
    /// </summary>
    [Test]
    public void TwoDesignsOfOneFrame_AreEnrolled_InTheOrderTheyWereFinished()
    {
        var engine = Vessel();
        var slow = Design("mining", Hauler, NearestRock);
        var quick = new BotDesign(slow.Build.With("thruster", new FittingId("compact_thruster")), Written(engine, "Spread Out"));
        Order(engine, slow, FactoryA);
        Order(engine, quick, FactoryB);

        Until(engine, () => engine.State.Bots.Homebound.Count == 2 || engine.State.Bots.Bots.Count > 0);
        Assert.That(engine.State.Bots.Homebound.Select(h => h.Design), Is.EqualTo(new[] { quick, slow }),
            "fixture: both on the way, and the one ordered last made first");

        Until(engine, () => engine.State.Bots.Bots.Count == 2);

        Assert.That(engine.State.Bots.Bots.Select(b => new BotDesign(b.Build, b.Program)), Is.EqualTo(new[] { quick, slow }));
    }

    [Test]
    public void ADesignWhoseProgramWasDeleted_OrIsForAnotherPurpose_StartsOnTheNewBotsProgram()
    {
        var engine = Vessel();
        var gone = Written(engine, "Soon Gone");
        var chosen = Written(engine, "For New Bots");
        Accept(engine, new SetNewBotProgram(Mining, chosen));

        Order(engine, Design("mining", Hauler, gone));
        Order(engine, Design("mining", Surveyor, Basic));
        Order(engine, Design("evidence", Hauler, NearestRock));
        Accept(engine, new DeleteProgram(gone));
        Until(engine, () => engine.State.Bots.Bots.Count == 3);

        Assert.That(engine.State.Bots.Bots.Select(b => (b.Name, b.Program)),
            Is.EquivalentTo(new[] { ("HM-K8", (ProgramId?)chosen), ("SM-K8", chosen), ("HE-K8", null) }));
    }

    [Test]
    public void ACancelOnceTheUnitIsMade_StillEnrolsTheBotItWasMadeFor()
    {
        var engine = Vessel();
        var design = Design("evidence", Hauler);
        var order = Order(engine, design);
        Until(engine, () => Job(engine, order).IsFinished);
        Assert.That(engine.State.Bots.Homebound, Is.EqualTo(new[] { new Homebound(Hangar, Hauler, design, null) }));

        Accept(engine, new CancelOrder(order.Id));
        Until(engine, () => engine.State.Bots.Bots.Count == 1);

        Assert.That(engine.State.Bots.Bots.Single().Build, Is.EqualTo(design.Build));
        Assert.That(engine.State.Bots.Homebound, Is.Empty);
        Assert.That(InHold(engine, Shipped.Catalog.Scrap!.Value), Is.Zero);
    }

    [Test]
    public void ACancelledDesign_IsScrappedAsAnyRunIs_AndNamesNoBot()
    {
        var engine = Vessel(metal: 300_000);
        var order = Order(engine, Design("mining", Hauler));
        Until(engine, () => Job(engine, order).RunActive);

        Accept(engine, new CancelOrder(order.Id));
        engine.Advance(500);

        Assert.That(InHold(engine, Shipped.Catalog.Scrap!.Value), Is.EqualTo(300_000));
        Assert.That((engine.State.Bots.Bots.Count, engine.State.Bots.Homebound.Count, engine.Available(Hangar, Hauler)), Is.EqualTo((0, 0, 0L)));
    }

    /// <summary>
    /// The sixth bot's place is taken from its order on: while it is made, in its factory, in halves on the line, and after a
    /// cancel that came too late to stop it.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public void ABotMadeAndNotYetHome_KeepsItsHangarPlace(bool cancelled)
    {
        var engine = Vessel();
        Roster.Put(engine.State, engine.Catalog, Hangar, Surveyor, 5);
        var order = Order(engine, Design("mining", Hauler));

        while (engine.State.Bots.Bots.Count < 6)
        {
            Assert.That(PlanFor(engine, Design("mining", Hauler)).Refusal, Is.EqualTo(OrderPlanner.NoHangarPlace), $"tick {engine.State.Clock.Tick}");
            if (cancelled && !order.IsFinished && Job(engine, order).IsFinished)
            {
                Accept(engine, new CancelOrder(order.Id));
            }

            engine.Advance(1);
        }

        Assert.That(PlanFor(engine, Design("mining", Hauler)).Refusal, Is.EqualTo(OrderPlanner.NoHangarPlace));
    }

    [Test]
    public void ASaveAtAnyTickOfTheOrder_PlaysOnToTheSameBytes()
    {
        static SimulationEngine Ordered()
        {
            var engine = Vessel();
            Order(engine, Design("mining", Surveyor, Written(engine, "Spread Out")), FactoryA);
            Order(engine, Design("mining", Hauler), FactoryA);
            return engine;
        }

        var straight = Ordered();
        Until(straight, () => straight.State.Orders.Ranked.Count == 0);
        var end = straight.State.Clock.Tick;
        var expected = WorldSave.Write(straight.Catalog, straight.State);

        var played = Ordered();
        for (var tick = 0L; tick < end; tick++)
        {
            var read = WorldSave.Read(WorldSave.Write(played.Catalog, played.State), Shipped.Catalog, Shipped.ReadyScenarios);
            Assert.That(read.Errors, Is.Empty, $"at tick {tick}");
            var loaded = new SimulationEngine(Shipped.Catalog, read.State!);
            loaded.Advance(end - tick);
            Assert.That(WorldSave.Write(loaded.Catalog, loaded.State), Is.EqualTo(expected), $"saved at tick {tick}");
            played.Advance(1);
        }
    }

    /// <summary>No recipe makes a bot, so an order for one that says no design would be ranked and waited on for good.</summary>
    [Test]
    public void ABotAskedForWithNoDesign_IsRefused()
    {
        var engine = Vessel();
        Assert.That(engine.PlanOrder(new OrderRequest(new ItemAmount(Hauler, 1_000))).Refusal, Is.EqualTo("A bot is built from a design."));

        var design = Design("mining", Hauler);
        Assert.That(engine.PlanOrder(BotOrder.New(engine.Snapshot, design) with { Goal = new ItemAmount(Hauler, 2_000) }).Refusal,
            Is.EqualTo("An order for a design builds one bot."));
        Assert.That(engine.PlanOrder(BotOrder.New(engine.Snapshot, design) with { Goal = new ItemAmount(Surveyor, 1_000) }).Refusal,
            Is.EqualTo("An order for a design builds one bot."));
    }
}
