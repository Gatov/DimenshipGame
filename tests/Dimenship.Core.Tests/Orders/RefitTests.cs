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
/// A refit is one order, and the bot travels for it (bot equipment spec, Decision 9): set aside from the order, on the line
/// with its material once a factory loads the job, changed when the run ends, and in its hangar again when a whole unit
/// stands there.
/// </summary>
public class RefitTests
{
    private static readonly PurposeId Mining = new("mining");
    private static readonly BotBuild Miner = Shipped.BasicSet("mining", Hauler);

    /// <summary>Two parts of the miner changed at once: a smaller thruster and a larger core.</summary>
    private static readonly BotBuild Quick = Miner
        .With("thruster", new FittingId("compact_thruster")).With("power", new FittingId("power_core_mk2"));

    /// <summary>Two factories, each with its two lines to the hangar, as preparing Factory Beta's space builds them.</summary>
    private static SimulationEngine Vessel(long metal = 5_000_000)
    {
        var engine = WithFactoryBeta(new ItemAmount(BasicMetals, metal), new ItemAmount(TechnicalMaterials, 500_000));
        foreach (var line in engine.State.Vessel.Transports.Where(line => line.Id == FactoryBHangar || line.Id == HangarFactoryB))
        {
            line.Built = true;
        }

        engine.State.Vessel.Facilities.Single(f => f.Id == DockA).Built = true;
        return engine;
    }

    private static Bot Put(SimulationEngine engine, BotBuild build) => Roster.Put(engine.State, engine.Catalog, Hangar, build);

    private static OrderPlan PlanRefit(SimulationEngine engine, BotId bot, BotBuild to, ExecutorId? factory = null)
    {
        var request = BotOrder.Refit(engine.Snapshot, bot, to);
        return engine.PlanOrder(factory is { } picked
            ? request with { Rooms = new Dictionary<SchematicId, ExecutorId> { [JobRecipe.SetupOf(to.Frame)] = picked } }
            : request);
    }

    private static Order Refitted(SimulationEngine engine, Bot bot, BotBuild to, ExecutorId? factory = null)
    {
        var plan = PlanRefit(engine, bot.Id, to, factory);
        Assert.That(plan.Refusal, Is.Null, "fixture: the plan is refused");
        var result = engine.Execute(new PlaceOrder(plan));
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return engine.State.Orders.Find(((CommandAccepted)result).Order!.Value)!;
    }

    private static CommandResult Launch(SimulationEngine engine, Bot bot) =>
        engine.Execute(new LaunchExpedition(DockA, ShallowRift, new[] { bot.Id }));

    private static void AssertRefusal(CommandResult result, string reason) =>
        Assert.That((result as CommandRefused)?.Reason, Is.EqualTo(reason));

    private static void Accept(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    private static ProgramId Written(SimulationEngine engine, string name)
    {
        var result = engine.Execute(new AddProgram(ProgramFor.OfPurpose(Mining), name, FieldVessel.SpreadOut));
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return ((CommandAccepted)result).Program!.Value;
    }

    /// <summary>Plays until <paramref name="reached"/>, holding the roster and the vessel's material to their rules after every tick.</summary>
    private static void Until(SimulationEngine engine, Func<bool> reached, Action? eachTick = null)
    {
        var ledger = new MaterialLedger(engine);
        for (var tick = 0; !reached(); tick++)
        {
            Assert.That(tick, Is.LessThan(5_000), $"fixture: never reached; Factory Alpha says {WaitLine(engine, FactoryA)}");
            ledger.Advance(1);
            Roster.AssertHolds(engine);
            eachTick?.Invoke();
        }
    }

    [Test]
    public void ARefitOfTwoChanges_IsOneJob_AndTheBotComesHomeWithBoth()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var order = Refitted(engine, bot, Quick, FactoryB);

        var job = Job(engine, order);
        Assert.That((order.Jobs.Count, job.Job, job.ExecutorId), Is.EqualTo((1, (TaskAction)new Refit(bot.Id, Miner, Quick), FactoryB)));
        Assert.That((order.Goal, order.Destination), Is.EqualTo((new ItemAmount(Hauler, 1_000), (StorageId?)Hangar)));

        Until(engine, () => job.IsFinished);
        Assert.That((bot.Build, bot.Factory), Is.EqualTo((Quick, (ExecutorId?)FactoryB)), "changed at once and whole, and still to come home");

        Until(engine, () => order.IsFinished);
        Assert.That((bot.Build, bot.Hangar, bot.Factory, bot.Mission), Is.EqualTo((Quick, (StorageId?)Hangar, (ExecutorId?)null, (MissionId?)null)));
        Assert.That((order.State, engine.Available(Hangar, Hauler)), Is.EqualTo((OrderState.Complete, 1_000L)));
        Assert.That((engine.State.Bots.Bots.Count, engine.State.Bots.Homebound.Count), Is.EqualTo((1, 0)));
        Assert.That(engine.State.Journal.Events.Count(e => e.Code == EventCode.BotEnrolled), Is.Zero, "it was on the roster already");
        Assert.That(Launch(engine, bot), Is.TypeOf<CommandAccepted>());
    }

    [Test]
    public void ItTakesTheMaterialOfWhatGoesIn_AndWhatComesOutLeavesAsScrap_ByItsMaterialsWeight()
    {
        var engine = Vessel(metal: 100_000);
        var bot = Put(engine, Miner);

        // A compact thruster is 30 kg of metal and a core Mk2 40 kg and 8 kg of the rare; the laser stays where it is.
        Assert.That(PlanRefit(engine, bot.Id, Quick).Takes, Is.EqualTo(new[]
        {
            new Ingredient(BasicMetals, 70_000, 70_000, false), new Ingredient(TechnicalMaterials, 8_000, 8_000, false),
        }));

        var order = Refitted(engine, bot, Quick);
        Until(engine, () => order.IsFinished && engine.State.Vessel.Facilities.All(f => f.PendingScrap == 0)
            && engine.State.Tasks.All.All(t => t.IsFinished || t.Purpose != HaulPurpose.Return));

        // Out came a standard thruster of 50 kg and a core Mk1 of 30 kg.
        Assert.That((InHold(engine, BasicMetals), InHold(engine, TechnicalMaterials), InHold(engine, Shipped.Catalog.Scrap!.Value)),
            Is.EqualTo((30_000L, 492_000L, 80_000L)));
    }

    /// <summary>What a reactor told to recycle says it lacks, and whether some is coming.</summary>
    private static (RoomWait, ItemId?, bool) Recycler(SimulationEngine engine) =>
        (Room(engine, ReactorA).Wait, Room(engine, ReactorA).Missing?.Item, Room(engine, ReactorA).SomebodyIsMakingIt);

    /// <summary>
    /// A refit leaves Scrap beside its bot, and once the bot has left the hangar the refit can be neither held nor cancelled, so
    /// the Scrap is sure to come. Said not to be, a reactor short of it would send the player to find some that needs nothing.
    /// While the bot is still in the hangar a cancel may yet end it, and a refit on hold brings nothing.
    /// </summary>
    [Test]
    public void FromTheBotsLeavingForARefitThatTakesAPartOut_ARoomShortOfScrap_SaysSomeIsComing()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var recycling = Order(engine, BasicMetals, 72_000, new SchematicId("recycle_scrap"), ReactorA);
        engine.Advance(1);
        Assert.That(Recycler(engine), Is.EqualTo((RoomWait.MissingMaterial, engine.Catalog.Scrap, false)), "fixture: there is none and nobody makes any");

        var order = Refitted(engine, bot, Quick);
        Accept(engine, new HoldOrder(order.Id));
        engine.Advance(1);
        Assert.That(Recycler(engine).Item3, Is.False, "the bot is in its hangar");
        Accept(engine, new ReleaseOrder(order.Id));
        Until(engine, () => bot.Factory is not null);
        engine.Advance(1);
        Assert.That(Job(engine, order).RunActive, Is.False, "fixture: the bot is still on its way");

        var asked = 0;
        Until(engine, () => recycling.IsFinished, () =>
        {
            if (Recycler(engine) is (RoomWait.MissingMaterial, _, var coming))
            {
                Assert.That(coming, Is.True, $"at tick {engine.State.Clock.Tick}");
                asked++;
            }
        });
        Assert.That(asked, Is.GreaterThan(1), "fixture: it waited the while");
    }

    /// <summary>A part may cost nothing, and then nothing is left of it.</summary>
    [Test]
    public void ARefitWhosePartTakenOutCostNothing_PromisesNoScrap_AndLeavesNone()
    {
        var catalog = Shipped.Catalog with
        {
            Fittings = Shipped.Catalog.Fittings.Select(f => f.Id.Value == "standard_thruster" ? f with { Cost = Array.Empty<ItemAmount>() } : f).ToList(),
        };
        var engine = new SimulationEngine(catalog, Vessel().State);
        var bot = Put(engine, Miner);
        Order(engine, BasicMetals, 72_000, new SchematicId("recycle_scrap"), ReactorA);
        var order = Refitted(engine, bot, Miner.With("thruster", new FittingId("heavy_thruster")));

        Until(engine, () => order.IsFinished, () =>
            Assert.That(Recycler(engine), Is.EqualTo((RoomWait.MissingMaterial, engine.Catalog.Scrap, false)), $"at tick {engine.State.Clock.Tick}"));

        Assert.That(InHold(engine, catalog.Scrap!.Value), Is.Zero);
    }

    [Test]
    public void ARefitThatOnlyTakesAPartOut_TakesAFactorysRun_AndComesHome()
    {
        var engine = Vessel(metal: 0);
        var bot = Put(engine, Miner);
        var order = Refitted(engine, bot, Miner.With("tool", null));
        var job = Job(engine, order);

        Until(engine, () => job.IsFinished);
        Assert.That(job.CompletedAtTick, Is.EqualTo(job.FirstStartedAtTick + 7), "eight ticks, however little is done in them");

        Until(engine, () => order.IsFinished);
        Assert.That((bot.Build.Sockets.Single(s => s.Socket == "tool").Fitting, bot.Program, bot.Hangar),
            Is.EqualTo(((FittingId?)null, (ProgramId?)null, (StorageId?)Hangar)));
    }

    /// <summary>With no metal aboard the factory cannot load, and the bot waits for it in its hangar, however long that is.</summary>
    [Test]
    public void FromTheOrder_TheBotCannotBeLaunched_AndItsProgramCanStillBeChanged()
    {
        var engine = Vessel(metal: 0);
        var bot = Put(engine, Miner);
        var other = Put(engine, Miner);
        var spread = Written(engine, "Spread Out");
        var order = Refitted(engine, bot, Quick);

        Assert.That(engine.Snapshot.Bots.Select(b => b.RefitOrder), Is.EqualTo(new OrderId?[] { order.Id, null }));
        Assert.That(HangarBots.Free(engine.Snapshot, Hangar, Mining).Select(b => b.Id), Is.EqualTo(new[] { other.Id }));
        AssertRefusal(Launch(engine, bot), "HM-K8 is waiting for its refit.");
        Until(engine, () => engine.State.Clock.Tick >= 100);
        Assert.That((bot.Hangar, bot.Factory), Is.EqualTo(((StorageId?)Hangar, (ExecutorId?)null)));
        AssertRefusal(Launch(engine, bot), "HM-K8 is waiting for its refit.");

        Accept(engine, new SetBotProgram(bot.Id, spread));
        Assert.That(bot.Program, Is.EqualTo(spread));

        Accept(engine, new CancelOrder(order.Id));
        Assert.That(engine.Snapshot.Bots[0].RefitOrder, Is.Null);
        Assert.That(Launch(engine, bot), Is.TypeOf<CommandAccepted>(), "nothing is left of a refit called off before the load");
    }

    [Test]
    public void FromTheLoad_ItIsInNoHangar_KeepsItsPlace_AndIsRefusedAsABotOnATripIs()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var spread = Written(engine, "Spread Out");
        var order = Refitted(engine, bot, Quick, FactoryA);
        Assert.That(HangarPlaces(engine), Is.EqualTo(5));

        engine.Advance(1);
        Assert.That(bot.Factory, Is.EqualTo(FactoryA), "the factory had nothing else to do, so it loads at once");

        Until(engine, () => bot.Hangar is not null, () =>
        {
            Assert.That(HangarPlaces(engine), Is.EqualTo(5));
            if (bot.Hangar is not null)
            {
                return;
            }

            Assert.That((bot.Mission, bot.Factory), Is.EqualTo(((MissionId?)null, (ExecutorId?)FactoryA)));
            Assert.That((engine.Snapshot.Bots[0].Factory, engine.Snapshot.Bots[0].RefitOrder), Is.EqualTo(((ExecutorId?)FactoryA, (OrderId?)order.Id)));
            AssertRefusal(Launch(engine, bot), "HM-K8 is not in the hangar.");
            AssertRefusal(engine.Execute(new SetBotProgram(bot.Id, spread)), "HM-K8 is not in the hangar.");
            Assert.That(PlanRefit(engine, bot.Id, Miner.With("tool", null)).Refusal, Is.EqualTo("HM-K8 is not in the hangar."));
        });
    }

    [Test]
    public void ACancelBeforeTheLoad_FreesTheBotAtOnce_AndCostsNothing()
    {
        var engine = Vessel(metal: 100_000);
        var bot = Put(engine, Miner);
        var order = Refitted(engine, bot, Quick);

        Accept(engine, new CancelOrder(order.Id));

        Assert.That((order.State, engine.Snapshot.Bots[0].RefitOrder), Is.EqualTo((OrderState.Cancelled, (OrderId?)null)));
        Assert.That(Launch(engine, bot), Is.TypeOf<CommandAccepted>(), "on the same tick");
        Until(engine, () => bot.Hangar is not null);
        Assert.That((bot.Build, InHold(engine, BasicMetals), InHold(engine, Shipped.Catalog.Scrap!.Value)), Is.EqualTo((Miner, 100_000L, 0L)));
    }

    [Test]
    public void AHeldRefit_KeepsItsBotSetAside_BooksNoMaterial_AndIsNotLoaded()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var order = Refitted(engine, bot, Quick);
        Assert.That(engine.Snapshot.Booked.Any(b => b.Order == order.Id), "fixture: it books its material until it is held");

        Accept(engine, new HoldOrder(order.Id));

        Assert.That(engine.Snapshot.Booked.Where(b => b.Order == order.Id), Is.Empty);
        Until(engine, () => engine.State.Clock.Tick >= 100, () =>
        {
            Assert.That((bot.Hangar, bot.Factory), Is.EqualTo(((StorageId?)Hangar, (ExecutorId?)null)));
            Assert.That((engine.Snapshot.Bots[0].RefitOrder, engine.Snapshot.Order(order.Id)!.BotAway), Is.EqualTo(((OrderId?)order.Id, (BotId?)null)));
        });
        AssertRefusal(Launch(engine, bot), "HM-K8 is waiting for its refit.");
        Assert.That(PlanRefit(engine, bot.Id, Miner.With("tool", null)).Refusal, Is.EqualTo("HM-K8 already has a refit ordered."));
    }

    [Test]
    public void AHeldRefit_IsLoaded_OnceReleased_AndCanBeCancelledInstead()
    {
        var engine = Vessel();
        var bots = new[] { Put(engine, Miner), Put(engine, Miner) };
        var orders = bots.Select(bot => Refitted(engine, bot, Quick)).ToArray();
        foreach (var order in orders)
        {
            Accept(engine, new HoldOrder(order.Id));
        }

        Until(engine, () => engine.State.Clock.Tick >= 20);
        Accept(engine, new CancelOrder(orders[1].Id));
        Assert.That(Launch(engine, bots[1]), Is.TypeOf<CommandAccepted>(), "cancelling is how the player has the bot back");

        Accept(engine, new ReleaseOrder(orders[0].Id));
        engine.Advance(1);
        Assert.That(bots[0].Factory, Is.Not.Null);
        Until(engine, () => orders[0].IsFinished);
        Assert.That((orders[0].State, bots[0].Build, bots[0].Hangar), Is.EqualTo((OrderState.Complete, Quick, (StorageId?)Hangar)));
    }

    /// <summary>
    /// A hold or a cancel let through while the bot is away would let the job go and leave the bot at a factory that has no
    /// further business with it, with nobody to send it home.
    /// </summary>
    [Test]
    public void OnceTheBotHasLeft_HoldAndCancelAreRefused_ByItsName_AndChangeNothing()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var order = Refitted(engine, bot, Quick, FactoryA);
        var job = Job(engine, order);
        Assert.That(engine.Snapshot.Order(order.Id)!.BotAway, Is.Null, "it has not left yet");

        var stages = new HashSet<string>();
        Until(engine, () => bot.Hangar is not null && order.IsFinished, () =>
        {
            Assert.That(engine.Snapshot.Order(order.Id)!.BotAway, Is.EqualTo(bot.Hangar is null ? bot.Id : (BotId?)null));
            if (bot.Hangar is not null)
            {
                return;
            }

            stages.Add(job.IsFinished ? "on the way back" : job.RunActive ? "in the run" : "on the way out");
            var (before, snapshot) = (WorldSave.Write(engine.Catalog, engine.State), engine.Snapshot);
            AssertRefusal(engine.Execute(new HoldOrder(order.Id)), "HM-K8 has left for its refit, which can no longer be held.");
            AssertRefusal(engine.Execute(new CancelOrder(order.Id)), "HM-K8 has left for its refit, which can no longer be cancelled.");
            Assert.That(engine.Snapshot, Is.SameAs(snapshot));
            Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(before));
        });

        Assert.That(stages, Is.EquivalentTo(new[] { "on the way out", "in the run", "on the way back" }));
        Assert.That((order.State, bot.Build), Is.EqualTo((OrderState.Complete, Quick)));
    }

    /// <summary>
    /// Its own refit is over when a bot is home on another's unit, though the order waits for its own. Sent to a second refit,
    /// it is away for that one alone: the first stays the player's to hold, and a world that holds it is no drift.
    /// </summary>
    [Test]
    public void AnEarlierRefitOfTheSameBot_WaitingForItsUnit_CanStillBeHeld_AndSaved()
    {
        var (engine, bot, first) = HomeOnAnothersUnit(longer: 20);
        var second = Refitted(engine, bot, Miner, FactoryA);
        Until(engine, () => bot.Factory is not null);

        Assert.That(new[] { first, second }.Select(o => engine.Snapshot.Order(o.Id)!.BotAway), Is.EqualTo(new BotId?[] { null, bot.Id }));
        Accept(engine, new HoldOrder(first.Id));
        AssertRefusal(engine.Execute(new HoldOrder(second.Id)), "HM-K8 has left for its refit, which can no longer be held.");

        Assert.That(WorldSave.Read(WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, Shipped.ReadyScenarios).Errors, Is.Empty);
        Until(engine, () => engine.State.Orders.Ranked.Count == 0);
        Assert.That((bot.Hangar, bot.Build), Is.EqualTo(((StorageId?)Hangar, Miner)));
    }

    [Test]
    public void ARefitWithNoPowerForItsRun_WaitsAtTheFactory_AndFinishesWhenThereIsSome()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var order = Refitted(engine, bot, Quick, FactoryA);
        var job = Job(engine, order);
        Until(engine, () => job.RunActive);
        var power = engine.State.Vessel.Energy.Capacity;
        engine.State.Vessel.Energy.Capacity = 0;

        var until = engine.State.Clock.Tick + 200;
        Until(engine, () => engine.State.Clock.Tick >= until, () =>
            Assert.That((bot.Factory, job.RunActive, bot.Build), Is.EqualTo(((ExecutorId?)FactoryA, true, Miner))));
        Assert.That(WaitLine(engine, FactoryA), Is.EqualTo("NO POWER"));
        AssertRefusal(engine.Execute(new CancelOrder(order.Id)), "HM-K8 has left for its refit, which can no longer be cancelled.");

        engine.State.Vessel.Energy.Capacity = power;
        Until(engine, () => order.IsFinished);
        Assert.That((bot.Hangar, bot.Build), Is.EqualTo(((StorageId?)Hangar, Quick)));
    }

    [Test]
    public void ANewBotsOrder_IsHeldAndCancelledAsBefore()
    {
        var engine = Vessel(metal: 600_000);
        var order = Order(engine, Design("mining", Hauler), FactoryA);
        Until(engine, () => Job(engine, order).RunActive);

        Assert.That(engine.Snapshot.Order(order.Id)!.BotAway, Is.Null);
        Accept(engine, new HoldOrder(order.Id));
        Accept(engine, new ReleaseOrder(order.Id));
        Accept(engine, new CancelOrder(order.Id));

        Assert.That((order.State, Room(engine, FactoryA).PendingScrap), Is.EqualTo((OrderState.Cancelled, 300_000L)));
    }

    [Test]
    public void ItIsRefused_AwayFromTheHangar_WithARefitOrdered_WithNothingToChange_OverItsVolume_AndWithNoLineBothWays()
    {
        var engine = Vessel(metal: 0);
        var away = Put(engine, Miner);
        var ordered = Put(engine, Miner);
        var small = Put(engine, Shipped.BasicSet("mining", Surveyor));
        Assert.That(Launch(engine, away), Is.TypeOf<CommandAccepted>());
        Refitted(engine, ordered, Quick);

        var tooLarge = small.Build.With("thruster", new FittingId("heavy_thruster")).With("power", new FittingId("endurance_cell"));
        AssertRefused(engine, away.Id, Quick, "HM-K8 is not in the hangar.");
        AssertRefused(engine, ordered.Id, Miner.With("tool", null), "HM-B3 already has a refit ordered.");
        AssertRefused(engine, small.Id, small.Build, "SM-K8 is already built so.");
        AssertRefused(engine, small.Id, tooLarge, "A Surveyor has 1,200 kg of space, and these fittings take 1,250 kg.");
        AssertRefused(engine, small.Id, small.Build.With("power", new FittingId("compact_thruster")), "Compact Thruster does not go in a power socket.");
        AssertRefused(engine, new BotId(99), Quick, "There is no bot 99.");

        // Each factory with one of its two lines: Alpha can take the bot and not send it back, Beta the other way about.
        var bare = small.Build.With("tool", null);
        Line(engine, FactoryAHangar).Built = false;
        Line(engine, HangarFactoryB).Built = false;
        AssertRefused(engine, small.Id, bare, "No factory can be reached from the hangar and send a bot back.");
        Assert.That(PlanRefit(engine, small.Id, bare, FactoryB).Refusal, Is.EqualTo("Factory Beta cannot refit a bot."));
        Assert.That(engine.State.Orders.Ranked, Has.Count.EqualTo(1));
    }

    /// <summary>
    /// No unit of a bot ever lands anywhere but in its hangar, so an order that waited for one elsewhere would stay for good.
    /// Storage is the one other place it may name, which is where an order that names none goes.
    /// </summary>
    [Test]
    public void ARefitSentAnywhereButTheHangar_IsRefused_InPlanningAndInPlacing()
    {
        const string reason = "A bot can be sent to the hangar only.";
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var plan = PlanRefit(engine, bot.Id, Quick);
        foreach (var elsewhere in new[]
        {
            plan.Request with { Destination = DockAHold }, plan.Request with { AssemblyTarget = DockA },
            plan.Request with { Destination = ResourceStorage, AssemblyTarget = DockA },
        })
        {
            Assert.That(engine.PlanOrder(elsewhere).Refusal, Is.EqualTo(reason));
            AssertRefusal(engine.Execute(new PlaceOrder(plan with { Request = elsewhere })), reason);
        }

        Accept(engine, new PlaceOrder(engine.PlanOrder(plan.Request with { Destination = ResourceStorage })));
        Until(engine, () => engine.State.Orders.Ranked.Count == 0);
        Assert.That((bot.Hangar, bot.Build), Is.EqualTo(((StorageId?)Hangar, Quick)));
    }

    /// <summary>
    /// What comes out leaves as heavy as what it was made of, and a part made of pieces is not as many kilograms as it has
    /// pieces. No shipped fitting costs any, so this one does.
    /// </summary>
    [Test]
    public void APartMadeOfPieces_LeavesAsScrap_ByWhatThePiecesWeigh()
    {
        var pieces = new ItemAmount(Component, 3_000);
        var catalog = Shipped.Catalog with
        {
            Fittings = Shipped.Catalog.Fittings.Select(f => f.Id.Value == "standard_thruster" ? f with { Cost = new[] { pieces } } : f).ToList(),
        };
        var engine = new SimulationEngine(catalog, Vessel(metal: 0).State);
        var bot = Put(engine, Miner);
        var order = Refitted(engine, bot, Miner.With("thruster", null));

        Until(engine, () => order.IsFinished && engine.State.Vessel.Facilities.All(f => f.PendingScrap == 0)
            && engine.State.Tasks.All.All(t => t.IsFinished || t.Purpose != HaulPurpose.Return));

        Assert.That(catalog.Item(Component)!.WeightOf(pieces.Quantity), Is.EqualTo(15_000), "fixture: a Component weighs 5 kg");
        Assert.That(InHold(engine, catalog.Scrap!.Value), Is.EqualTo(15_000));
    }

    /// <summary>
    /// The bot of a refit takes its place in the factory with the material, though it is no input. Not counted, a load would be
    /// called that leaves no room for the bot put down again.
    /// </summary>
    [Test]
    public void AFactoryWithRoomForOneMoreBot_HasNoRoomForARefit()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var recipe = JobRecipe.Of(engine.Catalog, new Refit(bot.Id, Miner, Miner.With("tool", null)));
        var room = Room(engine, FactoryA);
        var storages = Collaborators.Over(engine.Catalog, engine.State).Storage;
        bool Fits(ItemId? frame) => RoomFit.Fits(storages, room, recipe, new RunShape(recipe.Energy.Value, 8, 2_400), 1, Array.Empty<ItemAmount>(), frame);

        var stock = engine.State.Vessel.Storages.Single(s => s.Id == room.LocalStorage).Stock;
        var places = storages.CapacityOf(room.LocalStorage, Hauler);
        stock.Add(new StoredItem(Hauler, places - 1_000));
        Assert.That((Fits(null), Fits(Hauler)), Is.EqualTo((true, false)), "one place");

        stock[^1] = new StoredItem(Hauler, places - 2_000);
        Assert.That(Fits(Hauler), Is.True, "two places");
    }

    /// <summary>
    /// A room asked later in the same tick finds the bot on its way into the first one's factory, and storage no poorer for it,
    /// since the bot comes out of the hangar.
    /// </summary>
    [Test]
    public void ARefitCalledFor_BindsItsBotToTheFactory_AndTakesNoneFromStorage()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var order = Refitted(engine, bot, Quick, FactoryA);
        var (room, job) = (Room(engine, FactoryA), Job(engine, order));
        var tally = new CallTally();

        tally.Call(room, new RoomDecision(
            Hauler, JobRecipe.Of(engine.Catalog, job.Job), 1, job, Array.Empty<ProgramTask>(), Array.Empty<ItemAmount>(), CallRefusal.None));

        Assert.That(tally.BoundFor(room.LocalStorage), Is.EquivalentTo(new[]
        {
            new ItemAmount(BasicMetals, 70_000), new ItemAmount(TechnicalMaterials, 8_000), new ItemAmount(Hauler, 1_000),
        }));
        Assert.That((tally.Taken(BasicMetals), tally.Taken(Hauler)), Is.EqualTo((70_000L, 0L)));
    }

    private static TransportInstance Line(SimulationEngine engine, ExecutorId id) => engine.State.Vessel.Transports.Single(t => t.Id == id);

    /// <summary>The plan is refused in these words, and placing a plan somebody wrote without the refusal is refused in them too.</summary>
    private static void AssertRefused(SimulationEngine engine, BotId bot, BotBuild to, string reason)
    {
        var plan = PlanRefit(engine, bot, to);
        Assert.That(plan.Refusal, Is.EqualTo(reason));

        var forged = plan with
        {
            Job = new PlannedJob(JobRecipe.SetupOf(to.Frame), 1, FactoryA, 100), From = engine.State.Bots.Find(bot)?.Build, Refusal = null,
        };
        AssertRefusal(engine.Execute(new PlaceOrder(forged)), reason);
    }

    [Test]
    public void ARefitNamingAnotherFrame_IsRefused()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);

        AssertRefused(engine, bot.Id, Shipped.BasicSet("mining", Surveyor), "A bot's frame cannot be changed.");
        Assert.That(() => bot.Build = Shipped.BasicSet("mining", Surveyor), Throws.InvalidOperationException, "nor by anything that writes a bot's build");
        Assert.That(bot.Build, Is.EqualTo(Miner));
    }

    /// <summary>
    /// The material was counted from what the bot had when the plan was made, so a plan for a bot refitted since would take
    /// the wrong material and scrap the wrong parts.
    /// </summary>
    [Test]
    public void APlanForABotRefittedSince_IsRefused()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var stale = PlanRefit(engine, bot.Id, Quick);
        var order = Refitted(engine, bot, Miner.With("tool", null));
        Until(engine, () => order.IsFinished);

        AssertRefusal(engine.Execute(new PlaceOrder(stale)), "HM-K8 has been refitted since this was planned.");
    }

    [Test]
    public void ARefitsGoal_IsOneUnitOfItsBotsFrame()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var plan = PlanRefit(engine, bot.Id, Quick);
        var two = plan.Request with { Goal = new ItemAmount(Hauler, 2_000) };

        Assert.That(engine.PlanOrder(two).Refusal, Is.EqualTo(OrderPlanner.OneRefitOnly));
        AssertRefusal(engine.Execute(new PlaceOrder(plan with { Request = two })), OrderPlanner.OneRefitOnly);
    }

    [TestCase(false)]
    [TestCase(true)]
    public void ARefitAndANewBotOfOneFrame_ShareTheSetup(bool refitFirst)
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var orders = refitFirst
            ? new[] { Refitted(engine, bot, Quick, FactoryA), Order(engine, Design("evidence", Hauler), FactoryA) }
            : new[] { Order(engine, Design("evidence", Hauler), FactoryA), Refitted(engine, bot, Quick, FactoryA) };

        var changedFor = new List<TaskId>();
        Until(engine, () => orders.All(o => o.IsFinished), () =>
        {
            if (Room(engine, FactoryA).SwitchTarget is { } target && !changedFor.Contains(target))
            {
                changedFor.Add(target);
            }
        });

        Assert.That(changedFor, Is.EqualTo(new[] { orders[0].Jobs[0] }));
    }

    /// <summary>
    /// The refit is done at Factory Alpha a moment before a new bot is made at Beta, whose line home is shorter, so the new
    /// bot's unit is the first to land. It is one unit of a frame like any other, and the oldest entry is the refitted bot's.
    /// </summary>
    [Test]
    public void ARefittedBotAndANewOne_LandingInTheOtherOrder_KeepTheirOwnNamesAndBuilds()
    {
        var (engine, bot, refit) = HomeOnAnothersUnit();
        Assert.That((bot.Hangar, bot.Name, bot.Build), Is.EqualTo(((StorageId?)Hangar, "HM-K8", Miner.With("tool", null))));
        Assert.That(engine.Snapshot.Bots.Single().RefitOrder, Is.Null, "it is home, whatever its order still waits for");

        Until(engine, () => refit.IsFinished);
        Assert.That(engine.State.Bots.Bots.Select(b => (b.Name, b.Build)),
            Is.EqualTo(new[] { ("HM-K8", Miner.With("tool", null)), ("HE-K8", Shipped.BasicSet("evidence", Hauler)) }));
    }

    /// <summary>
    /// A bot home on another's unit is free while its own order waits, so it may be sent to a second refit, and then has two
    /// orders unfinished. The one it is away for is the second, though the first is ranked above it.
    /// </summary>
    [Test]
    public void ABotSentToASecondRefit_WhileItsFirstOrderWaits_IsAwayForTheSecond()
    {
        var (engine, bot, first) = HomeOnAnothersUnit(longer: 20);
        var second = Refitted(engine, bot, Miner, FactoryA);
        Assert.That(engine.Snapshot.Bots[0].RefitOrder, Is.EqualTo(second.Id));

        Until(engine, () => bot.Factory is not null);
        Assert.That(first.IsFinished, Is.False, "fixture: its first unit is still on the line");
        Assert.That(engine.Snapshot.Bots[0].RefitOrder, Is.EqualTo(second.Id));

        Until(engine, () => engine.State.Orders.Ranked.Count == 0);
        Assert.That((bot.Hangar, bot.Build, engine.State.Bots.Bots.Count), Is.EqualTo(((StorageId?)Hangar, Miner, 2)));
    }

    /// <summary>
    /// A bot refitted at Factory Alpha and home on the unit of a new one made at Beta, with its own still on Alpha's line, which
    /// is a tick longer as shipped and <paramref name="longer"/> more here.
    /// </summary>
    private static (SimulationEngine Engine, Bot Bot, Order Refit) HomeOnAnothersUnit(int longer = 0)
    {
        for (var wait = 0; wait < 200; wait++)
        {
            var engine = Vessel();
            Line(engine, FactoryAHangar).Belt.AddRange(new BeltSlot?[longer]);
            Line(engine, FactoryAHangar).LengthTicks += longer;
            var bot = Put(engine, Miner);
            var made = Order(engine, Design("evidence", Hauler), FactoryB);
            Until(engine, () => engine.State.Clock.Tick >= wait);
            var refit = Refitted(engine, bot, Miner.With("tool", null), FactoryA);
            Until(engine, () => made.Delivered > 0 || refit.Delivered > 0);
            if (engine.State.Bots.Homebound is not [{ Bot: not null }, { Design: not null }] || made.Delivered == 0)
            {
                continue;
            }

            Until(engine, () => made.Delivered == 1_000);
            Assert.That(refit.IsFinished, Is.False, "fixture: the refitted bot's own unit is still on its line");
            return (engine, bot, refit);
        }

        throw new AssertionException("fixture: the two never landed in the other order");
    }

    [Test]
    public void ABotWhoseToolChangedPurpose_TakesThatPurposesProgram_AndOneWhoseDidNot_KeepsItsOwn()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var own = Written(engine, "Its Own");
        var forNew = Written(engine, "For New Bots");
        Accept(engine, new SetBotProgram(bot.Id, own));
        Accept(engine, new SetNewBotProgram(Mining, forNew));

        var programs = new List<ProgramId?>();
        foreach (var to in new[] { Quick, Quick.With("tool", new FittingId("high_res_evidence_camera")), Quick })
        {
            var order = Refitted(engine, bot, to);
            Until(engine, () => order.IsFinished);
            programs.Add(bot.Program);
        }

        Assert.That(programs, Is.EqualTo(new ProgramId?[] { own, null, forNew }), "another thruster, then a camera, then the laser again");
    }

    [Test]
    public void ARefit_NeverRenamesABot()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var order = Refitted(engine, bot, Miner.With("tool", new FittingId("high_res_evidence_camera")));
        Until(engine, () => order.IsFinished);

        Assert.That((bot.Id, bot.Name, bot.Letters, bot.Serial), Is.EqualTo((new BotId(1), "HM-K8", "HM", 1L)));
        Assert.That(engine.Snapshot.Bots.Single().Purpose, Is.EqualTo(new PurposeId("evidence")));
    }

    /// <summary>
    /// On one tick half a bot leaves the hangar and half of another lands, and what stands there is a unit's worth of stock.
    /// Counted as a bot it would be enrolled on a half that is still on its line, and the save would hold one bot too few.
    /// </summary>
    [Test]
    public void HalfABotLeaving_AndHalfABotArriving_AreNotOne()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        Order(engine, Design("evidence", Hauler), FactoryB);
        Until(engine, () => Line(engine, FactoryBHangar).Belt[0] is not null);
        Refitted(engine, bot, Miner.With("tool", null), FactoryA);

        engine.Advance(1);

        Assert.That((engine.Available(Hangar, Hauler), engine.Free(Hangar, Hauler)), Is.EqualTo((1_000L, 500L)), "fixture: half gone, half landed");
        Assert.That((engine.State.Bots.Bots.Count, bot.Hangar, engine.State.Bots.Homebound.Count), Is.EqualTo((1, (StorageId?)null, 1)));
        Assert.That(WorldSave.Read(WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, Shipped.ReadyScenarios).Errors, Is.Empty);

        Until(engine, () => engine.State.Orders.Ranked.Count == 0);
        Assert.That(engine.State.Bots.Bots.Select(b => (b.Name, b.Hangar)), Is.EqualTo(new[] { ("HM-K8", (StorageId?)Hangar), ("HE-K8", Hangar) }));
    }

    [Test]
    public void WithTheHangarFull_ABotAtTheFactoryStillHasItsPlace_AndANewBotIsRefused()
    {
        var engine = Vessel();
        var bots = Enumerable.Range(0, 6).Select(_ => Put(engine, Miner)).ToList();
        var order = Refitted(engine, bots[2], Quick);

        Until(engine, () => order.IsFinished, () =>
            Assert.That(PlanFor(engine, Design("mining", Hauler)).Refusal, Is.EqualTo(OrderPlanner.NoHangarPlace)));

        Assert.That((bots[2].Hangar, engine.Available(Hangar, Hauler)), Is.EqualTo(((StorageId?)Hangar, 6_000L)));
    }

    [Test]
    public void ASaveAtEveryTickOfARefit_PlaysOnToTheSameBytes()
    {
        static SimulationEngine Ordered()
        {
            var engine = Vessel();
            var bot = Put(engine, Miner);
            Refitted(engine, bot, Quick, FactoryA);
            Order(engine, Design("mining", Hauler), FactoryB);
            return engine;
        }

        var straight = Ordered();
        Until(straight, () => straight.State.Orders.Ranked.Count == 0);
        straight.Advance(20);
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

    [Test]
    public void ATripFlownBeforeTheRefit_ReadsTheSameAfterIt()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        Assert.That(Launch(engine, bot), Is.TypeOf<CommandAccepted>());
        Until(engine, () => bot.Hangar is not null);
        var before = Trip(engine);

        var order = Refitted(engine, bot, Quick);
        Until(engine, () => order.IsFinished);
        Assert.That(bot.Build, Is.EqualTo(Quick), "fixture");

        // Read by an engine that has worked nothing out yet, as after a load: the one that flew it answers out of what it kept.
        Assert.That(Trip(new SimulationEngine(engine.Catalog, engine.State)), Is.EqualTo(before));

        static string Trip(SimulationEngine read)
        {
            var mission = read.Snapshot.Missions.Single();
            return System.Text.Json.JsonSerializer.Serialize(new { mission.Builds, mission.Run });
        }
    }

    /// <summary>A factory in the middle of a refit has the bot, and the inspector's sums say so: no unit of it is lost or doubled.</summary>
    [Test]
    public void WhileItIsWorkedOn_TheBotIsMaterialInTheRun()
    {
        var engine = Vessel();
        var bot = Put(engine, Miner);
        var order = Refitted(engine, bot, Quick);
        Until(engine, () => Job(engine, order).RunActive);

        Assert.That(engine.Snapshot.InProcess.Single(i => i.Id == Hauler).InRuns, Is.EqualTo(1_000));
        Assert.That(engine.State.Vessel.Storages.Sum(s => engine.Available(s.Id, Hauler)), Is.Zero);
    }
}
