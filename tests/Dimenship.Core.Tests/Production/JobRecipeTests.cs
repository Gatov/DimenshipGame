using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Production;

/// <summary>
/// What any job takes, makes and costs (bot equipment spec, Decisions 8 and 9): the catalog's recipe for a production, and
/// one worked out from the parts for a new bot and for a refit.
/// </summary>
public class JobRecipeTests
{
    private static readonly ItemId Walker = new("walker");
    private static readonly FittingId Drill = new("drill");
    private static readonly FittingId Saw = new("saw");
    private static readonly FittingId Jet = new("jet");
    private static readonly SchematicId Smelt = new("smelt");

    /// <summary>
    /// A frame of ore and alloy, and three fittings. The items and the fittings are declared in another order than the frame's
    /// cost and its sockets have, so an order taken from the catalog would show.
    /// </summary>
    private static readonly ContentCatalog Catalog = new WorldBuilder()
        .Item(WorldBuilder.Chip)
        .Item(WorldBuilder.Alloy)
        .Item(WorldBuilder.Ore)
        .Item(Walker, bot: true, label: "Walker", frame: WorldBuilder.Frame('W', work: 70, energy: 210,
            cost: new[] { new ItemAmount(WorldBuilder.Ore, 100), new ItemAmount(WorldBuilder.Alloy, 40) }))
        .Fitting(WorldBuilder.Thruster(Jet, force: 1, cost: new[] { new ItemAmount(WorldBuilder.Alloy, 5) }) with
        {
            Work = new WorkAmount(20), Energy = new EnergyAmount(60),
        })
        .Fitting(WorldBuilder.Tool(Saw, WorldBuilder.Work, cost: new[] { new ItemAmount(WorldBuilder.Alloy, 9) }) with
        {
            Work = new WorkAmount(11), Energy = new EnergyAmount(33),
        })
        .Fitting(WorldBuilder.Tool(Drill, WorldBuilder.Work,
            cost: new[] { new ItemAmount(WorldBuilder.Chip, 7), new ItemAmount(WorldBuilder.Ore, 3) }) with
        {
            Work = new WorkAmount(30), Energy = new EnergyAmount(0),
        })
        .Schematic(Smelt, new ItemAmount(WorldBuilder.Alloy, 1), FacilityType.MatterReactor, inputs: new ItemAmount(WorldBuilder.Ore, 10))
        .Catalog();

    private static readonly BotBuild Bare = BotBuilds.Empty(Catalog, Walker);
    private static readonly BotBuild Drilling = Bare.With("tool", Drill).With("thruster", Jet);

    private static Refit Refitted(BotBuild from, BotBuild to) => new(new BotId(4), from, to);

    [Test]
    public void ARecipesJob_IsTheCatalogsOwnRecipe()
    {
        Assert.That(JobRecipe.Of(Catalog, new Produce(Smelt, 3)), Is.SameAs(Catalog.Schematics.Get(Smelt)));
        Assert.That(JobRecipe.Label(Catalog, Smelt), Is.EqualTo("alloy from ore"));
        Assert.That(() => JobRecipe.Of(Catalog, new Transfer(WorldBuilder.Ore, 1, WorldBuilder.Hold, WorldBuilder.Hold)),
            Throws.ArgumentException, "a haul makes nothing");
    }

    /// <summary>The inputs are the frame's, then each fitting's in socket order, and an item met again is added where it first stood.</summary>
    [Test]
    public void ADesigns_TakesTheFrameAndEveryFitting_SummedByItem()
    {
        var recipe = JobRecipe.Of(Catalog, new Assemble(new BotDesign(Drilling, null)));

        Assert.That(recipe.Inputs, Is.EqualTo(new[]
        {
            new ItemAmount(WorldBuilder.Ore, 103), new ItemAmount(WorldBuilder.Alloy, 45), new ItemAmount(WorldBuilder.Chip, 7),
        }));
        Assert.That((recipe.EffortPerRun.Value, recipe.EnergyPerRun.Value), Is.EqualTo((120L, 270L)));
        Assert.That((recipe.Output, recipe.RequiredFacilityType), Is.EqualTo((new ItemAmount(Walker, 1_000), FacilityType.Factory)));
        Assert.That(JobRecipe.Bot(new Assemble(new BotDesign(Drilling, null))), Is.Null);
    }

    /// <summary>The numbers the spec's Decision 12 holds the shipped sets to: they cost what the two bot recipes do.</summary>
    [Test]
    public void TheShippedSets_TakeWhatTheirRecipesDo()
    {
        foreach (var (frame, recipe) in new[] { (Hauler, AssembleExtractionBot), (Surveyor, AssembleEvidenceBot) })
        {
            var worked = JobRecipe.Of(Shipped.Catalog, new Assemble(new BotDesign(Shipped.BasicSet(frame), null)));
            var authored = Shipped.Catalog.Schematics.Get(recipe);

            Assert.That(worked.Inputs, Is.EqualTo(authored.Inputs));
            Assert.That(
                (worked.Output, worked.EffortPerRun, worked.EnergyPerRun, worked.RequiredFacilityType),
                Is.EqualTo((authored.Output, authored.EffortPerRun, authored.EnergyPerRun, authored.RequiredFacilityType)));
        }
    }

    [Test]
    public void ARefits_TakesOnlyWhatGoesIn_AndNamesTheBotApartFromItsInputs()
    {
        var refit = Refitted(Drilling, Drilling.With("tool", Saw));
        var recipe = JobRecipe.Of(Catalog, refit);

        Assert.That((JobRecipe.GoingIn(refit), JobRecipe.ComingOut(refit)), Is.EqualTo((new[] { Saw }, new[] { Drill })));
        Assert.That(recipe.Inputs, Is.EqualTo(new[] { new ItemAmount(WorldBuilder.Alloy, 9) }));
        Assert.That((recipe.EffortPerRun.Value, recipe.EnergyPerRun.Value), Is.EqualTo((11L, 33L)), "what comes out is no work");
        Assert.That((recipe.Output, JobRecipe.Bot(refit)), Is.EqualTo((new ItemAmount(Walker, 1_000), (ItemId?)Walker)));
        Assert.That(JobRecipe.Bot(new Produce(Smelt, 1)), Is.Null);
    }

    [Test]
    public void AFittingInBothBuilds_InTheSameSocket_NeitherGoesInNorComesOut()
    {
        var refit = Refitted(Bare.With("thruster", Jet), Drilling);

        Assert.That((JobRecipe.GoingIn(refit), JobRecipe.ComingOut(refit)), Is.EqualTo((new[] { Drill }, Array.Empty<FittingId>())));
        Assert.That(JobRecipe.Of(Catalog, refit).EffortPerRun.Value, Is.EqualTo(30));
    }

    [Test]
    public void ARefitThatOnlyTakesOut_HasNoInputs_AndOneUnitOfWork()
    {
        var refit = Refitted(Drilling, Drilling.With("tool", null));
        var recipe = JobRecipe.Of(Catalog, refit);

        Assert.That((JobRecipe.GoingIn(refit), JobRecipe.ComingOut(refit)), Is.EqualTo((Array.Empty<FittingId>(), new[] { Drill })));
        Assert.That(recipe.Inputs, Is.Empty);
        Assert.That((recipe.EffortPerRun.Value, recipe.EnergyPerRun.Value), Is.EqualTo((1L, 0L)));
    }

    /// <summary>The energy a run draws is worked out by dividing by its work, so the job must come through a factory's step whole.</summary>
    [Test]
    public void AJobOfOneUnitOfWork_TakesAFactoryOneTick()
    {
        var hauler = Shipped.BasicSet(Hauler);
        var (engine, order) = Asked(Refitted(hauler, hauler.With("tool", null)), metal: 0);
        Until(engine, () => Job(engine, order).CompletedRuns == 1);

        Assert.That(Job(engine, order).History.Select(a => a.Outcome),
            Is.EqualTo(new[] { TaskAttemptOutcome.Started, TaskAttemptOutcome.RunCompleted, TaskAttemptOutcome.Completed }));
        Assert.That(Job(engine, order).History.Select(a => a.Tick).Distinct().Count(), Is.EqualTo(1));
    }

    [Test]
    public void ADesignAndARefitOfOneFrame_ShareASetup_AndNoRecipeCanHaveItsId()
    {
        var setup = JobRecipe.SetupOf(Walker);

        Assert.That(setup, Is.EqualTo(new SchematicId("frame:walker")));
        Assert.That(JobRecipe.Of(Catalog, new Assemble(new BotDesign(Drilling, null))).Id, Is.EqualTo(setup));
        Assert.That(JobRecipe.Of(Catalog, Refitted(Bare, Drilling)).Id, Is.EqualTo(setup));
        Assert.That((JobRecipe.FrameOf(setup), JobRecipe.FrameOf(Smelt)), Is.EqualTo(((ItemId?)Walker, (ItemId?)null)));
        Assert.That(JobRecipe.Label(Catalog, setup), Is.EqualTo("Walker"));

        var tree = ContentTree.Valid().Edit(ContentTree.Schematics, "\"id\": \"smelt\"", $"\"id\": \"{setup}\"").Load();
        Assert.That(tree.Errors.Select(e => e.Path), Has.Some.EqualTo("schematics[0].id"));
    }

    // ---- The readers ------------------------------------------------------------------------------

    private static readonly SchematicId HaulerSetup = new("frame:hauler");
    private static readonly ItemAmount HaulersMetal = new(BasicMetals, 300_000);

    /// <summary>
    /// The shipped vessel with one job for Factory Alpha that no command can place yet, written into the book as placing would.
    /// The factory is set up for Components, so the job begins with a changeover.
    /// </summary>
    private static (SimulationEngine Engine, Order Order) Asked(TaskAction job, long metal = 1_000_000)
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, metal));
        Room(engine, FactoryA).Configured = PressComponents;
        var task = new TaskInstance
        {
            Id = engine.State.Tasks.Mint(), Script = new TaskScript(job), ExecutorId = FactoryA, EnqueuedAtTick = 0,
        };
        engine.State.Tasks.Add(task);
        var order = new Order
        {
            Id = engine.State.Orders.Mint(), Goal = new ItemAmount(Hauler, 1_000), Destination = Hangar, PlacedAtTick = 0,
            Jobs = new[] { task.Id },
        };
        engine.State.Orders.Place(order);

        // Any command, for the snapshot it leaves.
        Program(engine, FactoryA, Basic);
        return (engine, order);
    }

    private static (SimulationEngine Engine, Order Order) AskedForAHauler(long metal = 1_000_000) =>
        Asked(new Assemble(new BotDesign(Shipped.BasicSet(Hauler), null)), metal);

    private static (SimulationEngine Engine, Order Order) MakingAHauler()
    {
        var (engine, order) = AskedForAHauler();
        Until(engine, () => Job(engine, order).RunActive);
        return (engine, order);
    }

    private static void Until(SimulationEngine engine, Func<bool> reached)
    {
        for (var tick = 0; !reached(); tick++)
        {
            Assert.That(tick, Is.LessThan(5_000), $"fixture: never reached; Factory Alpha says {WaitLine(engine, FactoryA)}");
            engine.Advance(1);
        }
    }

    private static RoomState Alpha(SimulationEngine engine) => engine.Snapshot.Executor(FactoryA)!.Room!;

    private static readonly Dictionary<string, Action> Readers = new()
    {
        ["Bookings"] = () =>
        {
            var (engine, order) = AskedForAHauler();
            Assert.That(engine.Snapshot.Booked,
                Is.EqualTo(new[] { new BookedReading(HaulersMetal.Item, HaulersMetal.Quantity, FactoryA, HaulerSetup, order.Id) }));
        },
        ["Needs"] = () =>
        {
            var (engine, order) = AskedForAHauler(metal: 0);
            Assert.That(engine.Snapshot.Lacked,
                Is.EqualTo(new[] { new LackedReading(HaulersMetal.Item, HaulersMetal.Quantity, FactoryA, HaulerSetup, order.Id) }));
            Assert.That(engine.Snapshot.Needs.Single(n => n.Item == BasicMetals).Needed, Is.EqualTo(HaulersMetal.Quantity));
        },
        ["RoomCall and RoomFit"] = () =>
        {
            var (engine, order) = AskedForAHauler();
            engine.Advance(1);
            Assert.That((Room(engine, FactoryA).Batch!.Job, Room(engine, FactoryA).Batch!.Kits), Is.EqualTo((order.Jobs[0], 1)));
            Assert.That(Hauls(engine, HaulPurpose.Call).Select(h => new ItemAmount(h.Transfer.Item, h.Transfer.Quantity!.Value)),
                Is.EqualTo(new[] { HaulersMetal }));
        },
        ["RoomWaits and ExecutorCondition"] = () =>
        {
            var (engine, order) = AskedForAHauler();
            engine.Advance(1);
            var changing = ExecutorCondition.For(engine.Snapshot, engine.Catalog, FactoryA);
            Assert.That((changing.Standing, changing.Setup, changing.SwitchingTo),
                Is.EqualTo((ExecutorStanding.ChangingOver, (SchematicId?)PressComponents, (SchematicId?)HaulerSetup)));

            // Let go half way, and a job of the same frame takes the changeover over.
            Assert.That(engine.Execute(new HoldOrder(order.Id)).Accepted);
            engine.Advance(5);
            var left = Room(engine, FactoryA).SwitchOverRemaining;
            Assert.That(engine.Execute(new ReleaseOrder(order.Id)).Accepted);
            engine.Advance(1);
            Assert.That(Room(engine, FactoryA).SwitchOverRemaining, Is.EqualTo(left - 1));

            Until(engine, () => Job(engine, order).RunActive);
            Assert.That(ExecutorCondition.For(engine.Snapshot, FactoryA).Setup, Is.EqualTo((SchematicId?)HaulerSetup));
        },
        ["RoomHelp"] = () =>
        {
            var (engine, _) = MakingAHauler();
            Order(engine, Module, 1_000, AssembleModules, FactoryB);
            engine.Advance(1);
            Assert.That(engine.Snapshot.Executor(FactoryB)!.Room!.Help!.Kind, Is.EqualTo(HelpKind.Nobody), "a factory on a bot makes no Components");
        },
        ["SnapshotBuilder"] = () =>
        {
            var (engine, order) = MakingAHauler();
            var executor = engine.Snapshot.Executor(FactoryA)!;
            Assert.That((Alpha(engine).Recipe, Alpha(engine).Product, executor.RunOutput),
                Is.EqualTo(((SchematicId?)HaulerSetup, (ItemId?)Hauler, (ItemAmount?)new ItemAmount(Hauler, 1_000))));
            var rate = engine.Catalog.Facility(executor.Archetype)!.WorkRatePerTick;
            Assert.That(executor.RunTicksTotal, Is.EqualTo(IntMath.CeilDiv(1_600, rate)));
            Assert.That(executor.RunTicksRemaining, Is.EqualTo(executor.RunTicksTotal - 1));
            Assert.That(engine.Snapshot.InProcess.Single(i => i.Id == BasicMetals).InRuns, Is.EqualTo(HaulersMetal.Quantity));
            Assert.That(engine.Snapshot.Order(order.Id)!.Jobs,
                Is.EqualTo(new[] { new JobState(order.Jobs[0], HaulerSetup, FactoryA, 1, 0, Job(engine, order).Job) }));
        },
        ["StorageMath"] = () =>
        {
            var (engine, _) = MakingAHauler();
            var storage = Collaborators.Over(engine.Catalog, engine.State).Storage;
            Assert.That((storage.Pending(FactoryABuffer, Hauler), storage.StillNeeded(Room(engine, FactoryA), BasicMetals)),
                Is.EqualTo((1_000L, 0L)));
        },
        ["EngineOrderWorld"] = () =>
        {
            var (engine, _) = AskedForAHauler();
            var world = Collaborators.Over(engine.Catalog, engine.State).Orders();
            var empty = Collaborators.Over(engine.Catalog, WithFactoryBeta().State).Orders();
            Assert.That((world.HangarPlacesLeft, world.CanMine, empty.CanMine), Is.EqualTo((empty.HangarPlacesLeft - 1_000, true, false)));
            Assert.That(world.IsUnlocked(HaulerSetup), "a frame is locked by nothing");
        },
        ["SimulationEngine.Production, Rooms and Hauls"] = () =>
        {
            var (engine, order) = MakingAHauler();
            Assert.That(engine.State.Journal.Events.Single(e => e.Code == EventCode.JobStarted).Data["runs"], Is.EqualTo(1));
            var ticks = engine.Snapshot.Executor(FactoryA)!.RunTicksTotal;
            engine.Advance(ticks - 2);
            Assert.That(Job(engine, order).CompletedRuns, Is.EqualTo(0));
            engine.Advance(1);
            Assert.That((Job(engine, order).CompletedRuns, Job(engine, order).IsFinished), Is.EqualTo((1, true)));

            Until(engine, () => order.IsFinished);
            Assert.That((InHold(engine, BasicMetals), engine.Available(Hangar, Hauler)), Is.EqualTo((700_000L, 1_000L)));
        },
        ["SimulationEngine.Orders, a cancel"] = () =>
        {
            var (engine, order) = MakingAHauler();
            Assert.That(OrderList.CancelCost(engine.Snapshot, engine.Catalog, order.Id), Is.Not.Null);
            Assert.That(engine.Execute(new CancelOrder(order.Id)).Accepted);
            Assert.That(Room(engine, FactoryA).PendingScrap, Is.EqualTo(HaulersMetal.Quantity), "a kilogram of metal weighs a kilogram");
        },
        ["WorldSave"] = () =>
        {
            var (engine, order) = MakingAHauler();
            var write = () => WorldSave.Write(engine.Catalog, engine.State);
            Assert.That(write, Throws.TypeOf<NotSupportedException>().With.Message.Contains(nameof(Assemble)),
                "neither job has a saved form yet, and half of one must not be written");

            Job(engine, order).Replace(new TaskScript(Refitted(Shipped.BasicSet(Hauler), BotBuilds.Empty(engine.Catalog, Hauler))));
            Assert.That(write, Throws.TypeOf<NotSupportedException>().With.Message.Contains(nameof(Refit)));
        },
        ["RecipeLoss"] = () =>
            Assert.That(RecipeLoss.Total(new PlannedJob(HaulerSetup, 1, FactoryA, 0), Shipped.Catalog), Is.Null, "a bot is no weighed output"),
        ["RoomReport"] = () =>
        {
            var (engine, order) = AskedForAHauler(metal: 0);
            Run(engine, FactoryA, "Makes parts under it", Programs.SpecPrograms.MakesItsParts);
            Assert.That(RoomReport.Queue(engine.Snapshot, engine.Catalog, FactoryA),
                Is.EqualTo(new[] { new QueueRow(order.Id, HaulerSetup, 1, 0, false, false, HaulersMetal, Job(engine, order).Job) }));
            Assert.That(RoomReport.For(engine.Snapshot, engine.Catalog, FactoryA)!.Job!.Product, Is.EqualTo(Hauler));
        },
        ["WaitText"] = () =>
        {
            var (engine, _) = AskedForAHauler(metal: 0);
            engine.Advance(1);
            Assert.That(WaitLine(engine, FactoryA), Does.StartWith("NEEDS 300 kg BASIC METALS"));
        },
        ["OrderList"] = () =>
        {
            var (engine, _) = MakingAHauler();
            var row = OrderList.For(engine.Snapshot, engine.Catalog).Single();
            Assert.That((row.Status, row.Done, row.Jobs.Single().Schematic, row.Jobs.Single().Runs, row.Jobs.Single().Now),
                Is.EqualTo(("MAKING", 0L, HaulerSetup, 1, true)));

            // To storage an order counts what its job made, which it works out from the job.
            var order = engine.Snapshot.Orders.Single();
            var made = engine.Snapshot with
            {
                Orders = new[] { order with { Goal = new ItemAmount(BasicMetals, 1), Destination = null, Jobs = new[] { order.Jobs[0] with { Made = 1 } } } },
            };
            Assert.That(OrderList.For(made, engine.Catalog).Single().Done, Is.EqualTo(0), "a Hauler is no metal");
        },
    };

    private static IEnumerable<string> ReaderNames => Readers.Keys;

    /// <summary>
    /// One case a reader of what a facility is set up for or of what its job takes. The inspector's are in
    /// <c>InspectorModelTests</c>, and no test reaches the Godot views, which word a setup by <see cref="JobRecipe.Label"/>.
    /// </summary>
    [TestCaseSource(nameof(ReaderNames))]
    public void EveryReaderOfARoomsRecipe_ReadsAFramesSetup(string reader) => Readers[reader]();
}
