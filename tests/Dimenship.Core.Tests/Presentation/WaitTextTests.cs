using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Orders;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// A room's wait and a plan's warnings in the player's words (room programs spec, Decisions 1, 5, 6
/// and 11). Most cases word a reading the kernel already made, so they are fed that reading directly;
/// the ones that look further than the room are fed a shipped vessel's snapshot with the vessel around
/// the room written into it, because the situations they name (two rooms waiting on each other, a full
/// storage stopping the only maker) are the ones random play found and cannot be reached on purpose
/// in a few ticks.
/// </summary>
public class WaitTextTests
{
    private static readonly ProgramId Basic = new("basic");
    private static readonly ItemId Scrap = new("scrap");
    private static readonly ItemId Bulkhead = new("bulkhead");

    internal static RoomState Room(RoomWait wait, ItemAmount? missing = null, bool somebody = false, long scrap = 0) =>
        new(Basic, wait, missing, somebody, null) { PendingScrap = scrap };

    private static string Plain(RoomState room) => WaitText.For(room, Shipped.Catalog);

    [TestCase(RoomWait.WaitingForDelivery, "WAITING FOR DELIVERY")]
    [TestCase(RoomWait.StorageFull, "STORAGE FULL")]
    [TestCase(RoomWait.ChangingOver, "CHANGING OVER")]
    [TestCase(RoomWait.OrdersHeld, "ORDERS HELD")]
    [TestCase(RoomWait.NoOrders, "NOTHING TO DO")]
    [TestCase(RoomWait.NothingNeeded, "NOTHING NEEDED")]
    [TestCase(RoomWait.NoLoadRule, "NO RULE LOADS THIS JOB")]
    [TestCase(RoomWait.NoOrderedWorkRule, "NO RULE TAKES ORDERED WORK")]
    [TestCase(RoomWait.SourceNotNamed, "NAME A SOURCE TO LOAD")]
    [TestCase(RoomWait.NoPower, "NO POWER")]
    [TestCase(RoomWait.GoodsLeaving, "FINISHED GOODS ARE LEAVING")]
    [TestCase(RoomWait.None, "WORKING")]
    public void EachWait_ReadsInThePlayersWords(RoomWait wait, string text)
    {
        Assert.That(Plain(Room(wait)), Is.EqualTo(text));
    }

    [TestCase(RoomWait.NoPower)]
    [TestCase(RoomWait.WaitingForDelivery)]
    [TestCase(RoomWait.StorageFull)]
    [TestCase(RoomWait.ChangingOver)]
    [TestCase(RoomWait.None)]
    public void ATimeShare_IsNamedAsTheWaitLineNamesTheWaitItCounts(RoomWait wait)
    {
        // Fix round 1, item 8: TIME read SHORT OF POWER beside a wait line reading NO POWER.
        Assert.That(WaitText.Time(UtilizationWindow.CategoryOf(wait)), Is.EqualTo(Plain(Room(wait))));
    }

    [Test]
    public void ARoomShortOfComponents_NobodyIsMaking_SaysSo()
    {
        var room = Room(RoomWait.MissingMaterial, new ItemAmount(DefaultVessel.Component, 2_000));

        Assert.That(Plain(room), Is.EqualTo("NEEDS 2 COMPONENTS · NOBODY IS MAKING THEM"));
        Assert.That(Plain(room with { Missing = new ItemAmount(DefaultVessel.Component, 1_000) }),
            Is.EqualTo("NEEDS 1 COMPONENT · NOBODY IS MAKING IT"));
    }

    [Test]
    public void ARoomShortOfComponents_ThatAreBeingMade_SaysSo()
    {
        var room = Room(RoomWait.MissingMaterial, new ItemAmount(DefaultVessel.Component, 2_000), somebody: true);

        Assert.That(Plain(room), Is.EqualTo("NEEDS 2 COMPONENTS · BEING MADE"));
    }

    [Test]
    public void ARoomShortOfScrap_IsToldNothingAboardMakesIt()
    {
        // Random play's finding 5: Scrap is left by a cancel and made by no recipe and no site.
        var room = Room(RoomWait.MissingMaterial, new ItemAmount(Scrap, 80_000));

        Assert.That(Plain(room), Is.EqualTo("NEEDS 80 kg SCRAP · NOTHING ABOARD MAKES IT"));
    }

    [Test]
    public void ARoomShortOfAMinedMaterial_NobodyIsBringing_IsToldOnlyMiningBringsIt_AsTheComposerSays()
    {
        // Fix round 1, item 5 (R27): the room and the composer say one thing about Matter Mix.
        var room = Room(RoomWait.MissingMaterial, new ItemAmount(DefaultVessel.MatterMix, 250_000));

        Assert.That(Plain(room), Is.EqualTo("NEEDS 250 kg MATTER MIX: MINING ONLY"));
    }

    [Test]
    public void ARoomShortOfAMinedMaterial_ThatIsOnTheWay_IsStillToldItIsOnTheWay()
    {
        var snapshot = WithRooms(Shipped.Engine().Snapshot,
            (DefaultVessel.FactoryB, Short(DefaultVessel.MatterMix, 250_000)));
        var travelling = snapshot with
        {
            Tasks = snapshot.Tasks.Append(Haul(DefaultVessel.MatterMix, 500_000, DefaultVessel.FactoryABuffer, DefaultVessel.ResourceStorage)).ToList(),
        };

        Assert.That(WaitText.For(travelling, Shipped.Catalog, DefaultVessel.FactoryB), Is.EqualTo("NEEDS 250 kg MATTER MIX · ON THE WAY"));
    }

    [Test]
    public void ARoomPuttingDownScrap_SaysItIsClearingScrap_UnlessStorageIsFull()
    {
        Assert.That(Plain(Room(RoomWait.GoodsLeaving, scrap: 820_000)), Is.EqualTo("CLEARING SCRAP"));
        Assert.That(Plain(Room(RoomWait.StorageFull, scrap: 820_000)), Is.EqualTo("STORAGE FULL"),
            "storage full is the cause the player must act on");
    }

    // ---- Readings the snapshot sharpens ---------------------------------------------------------

    [Test]
    public void TwoRoomsWaitingOnEachOther_AreNamed()
    {
        // Random play's finding 1, written into a snapshot: the reactor waits on Components only the
        // factory's job makes, and the factory waits on Basic Metals only the reactor's job makes.
        var snapshot = WithRooms(Shipped.Engine().Snapshot,
            (DefaultVessel.ReactorA, Room(RoomWait.MissingMaterial, new ItemAmount(DefaultVessel.Component, 2_000), somebody: true)),
            (DefaultVessel.FactoryA, Room(RoomWait.MissingMaterial, new ItemAmount(DefaultVessel.BasicMetals, 800_000), somebody: true)))
            with
            {
                Orders = new[]
                {
                    Order(1, 0, Bulkhead,
                        Job(1, DefaultVessel.SeparateBasic, DefaultVessel.ReactorA),
                        Job(2, DefaultVessel.PressComponents, DefaultVessel.FactoryA)),
                },
            };

        Assert.That(WaitText.For(snapshot, Shipped.Catalog, DefaultVessel.ReactorA),
            Is.EqualTo("NEEDS 2 COMPONENTS · FACTORY ALPHA AND MATTER REACTOR ALPHA ARE WAITING ON EACH OTHER"));
    }

    [Test]
    public void ARoomWaitingOnAWorkingMaker_IsNotInALoop()
    {
        var snapshot = WithRooms(Shipped.Engine().Snapshot,
            (DefaultVessel.ReactorA, Room(RoomWait.MissingMaterial, new ItemAmount(DefaultVessel.Component, 2_000), somebody: true)),
            (DefaultVessel.FactoryA, Room(RoomWait.None)))
            with
            {
                Orders = new[] { Order(1, 0, Bulkhead, Job(2, DefaultVessel.PressComponents, DefaultVessel.FactoryA)) },
            };

        Assert.That(WaitText.For(snapshot, Shipped.Catalog, DefaultVessel.ReactorA), Is.EqualTo("NEEDS 2 COMPONENTS · BEING MADE"));
    }

    [Test]
    public void ARoomShortOfHydrogen_WhoseOnlyMakerIsStoppedByAFullStorage_SaysStorageIsFull()
    {
        // Random play's finding 2: the extractor is the only maker, and the hold it fills is full.
        var engine = Shipped.Engine();
        engine.Advance(1);
        var snapshot = WithRooms(engine.Snapshot,
            (DefaultVessel.ReactorA, Room(RoomWait.MissingMaterial, new ItemAmount(DefaultVessel.Hydrogen, 100_000), somebody: true)));

        Assert.That(WaitText.For(snapshot, Shipped.Catalog, DefaultVessel.ReactorA), Is.EqualTo("NEEDS 100 kg VOID DUST · BEING MADE"),
            "fixture: with room in storage the extractor is making it");
        Assert.That(WaitText.For(WithFullHold(snapshot), Shipped.Catalog, DefaultVessel.ReactorA),
            Is.EqualTo("NEEDS 100 kg VOID DUST · STORAGE IS FULL"));
    }

    [Test]
    public void ARoomShortOfGoodsAlreadyTravellingHome_IsToldTheyAreOnTheWay()
    {
        // The kernel counts goods on their way to storage as help coming (random play's finding 8); with
        // nothing still making them, BEING MADE would be loose, so the snapshot's own haul is read.
        var snapshot = WithRooms(Shipped.Engine().Snapshot,
            (DefaultVessel.FactoryB, Room(RoomWait.MissingMaterial, new ItemAmount(DefaultVessel.Component, 2_000), somebody: true)));
        var travelling = snapshot with
        {
            Tasks = snapshot.Tasks.Append(Haul(DefaultVessel.Component, 4_000, DefaultVessel.FactoryABuffer, DefaultVessel.ResourceStorage)).ToList(),
        };

        Assert.That(WaitText.For(travelling, Shipped.Catalog, DefaultVessel.FactoryB), Is.EqualTo("NEEDS 2 COMPONENTS · ON THE WAY"));
    }

    [Test]
    public void ThreeRoomsWaitingInACircle_AreNamed_InTheOrderTheRoomReachesThem_ItselfLast()
    {
        // The reactor waits on Components the first factory makes, which waits on Robot Modules the
        // second makes, which waits on Basic Metals the reactor makes.
        var snapshot = WithJobs(WithRooms(Shipped.Engine().Snapshot,
                (DefaultVessel.ReactorA, Short(DefaultVessel.Component, 2_000)),
                (DefaultVessel.FactoryA, Short(DefaultVessel.Module, 4_000)),
                (DefaultVessel.FactoryB, Short(DefaultVessel.BasicMetals, 800_000))),
            Job(1, DefaultVessel.SeparateBasic, DefaultVessel.ReactorA),
            Job(2, DefaultVessel.PressComponents, DefaultVessel.FactoryA),
            Job(3, DefaultVessel.AssembleModules, DefaultVessel.FactoryB));

        Assert.That(Text(snapshot, DefaultVessel.ReactorA),
            Is.EqualTo("NEEDS 2 COMPONENTS · FACTORY ALPHA, FACTORY BETA AND MATTER REACTOR ALPHA ARE WAITING ON EACH OTHER"));
        Assert.That(Text(snapshot, DefaultVessel.FactoryB),
            Is.EqualTo("NEEDS 800 kg BASIC METALS · MATTER REACTOR ALPHA, FACTORY ALPHA AND FACTORY BETA ARE WAITING ON EACH OTHER"));
    }

    [Test]
    public void ARoomWaitingBehindALoop_NamesTheLoop_AndNotItself()
    {
        // Factory Beta waits on Components; Factory Alpha makes them and waits on the reactor, which
        // waits on Factory Alpha. Factory Beta is behind the loop and not in it, so nothing it does
        // could free it: the loop is what the player must break.
        var snapshot = WithJobs(WithRooms(Shipped.Engine().Snapshot,
                (DefaultVessel.ReactorA, Short(DefaultVessel.Component, 2_000)),
                (DefaultVessel.FactoryA, Short(DefaultVessel.BasicMetals, 800_000)),
                (DefaultVessel.FactoryB, Short(DefaultVessel.Component, 2_000))),
            Job(1, DefaultVessel.SeparateBasic, DefaultVessel.ReactorA),
            Job(2, DefaultVessel.PressComponents, DefaultVessel.FactoryA));

        Assert.That(Text(snapshot, DefaultVessel.FactoryB),
            Is.EqualTo("NEEDS 2 COMPONENTS · FACTORY ALPHA AND MATTER REACTOR ALPHA ARE WAITING ON EACH OTHER"));
        Assert.That(Text(snapshot, DefaultVessel.ReactorA),
            Is.EqualTo("NEEDS 2 COMPONENTS · FACTORY ALPHA AND MATTER REACTOR ALPHA ARE WAITING ON EACH OTHER"),
            "a room behind the loop is never named as part of it");
    }

    [Test]
    public void TwoSeparateLoops_AreNeverNamedAsOne()
    {
        // Loop one: Reactor Alpha and Factory Alpha. Loop two: Reactor Beta and Factory Beta. Factory
        // Alpha's Basic Metals are made by both reactors, so loop one reaches loop two; loop two
        // never reaches back.
        var snapshot = WithJobs(WithRooms(Shipped.Engine().Snapshot,
                (DefaultVessel.ReactorA, Short(DefaultVessel.Component, 2_000)),
                (DefaultVessel.FactoryA, Short(DefaultVessel.BasicMetals, 800_000)),
                (DefaultVessel.ReactorB, Short(DefaultVessel.Module, 4_000)),
                (DefaultVessel.FactoryB, Short(DefaultVessel.TechnicalMaterials, 1_000))),
            Job(1, DefaultVessel.SeparateBasic, DefaultVessel.ReactorA),
            Job(2, DefaultVessel.PressComponents, DefaultVessel.FactoryA),
            Job(3, DefaultVessel.SeparateBasic, DefaultVessel.ReactorB),
            Job(4, DefaultVessel.SeparateTechnical, DefaultVessel.ReactorB),
            Job(5, DefaultVessel.AssembleModules, DefaultVessel.FactoryB));

        Assert.That(Text(snapshot, DefaultVessel.ReactorA),
            Is.EqualTo("NEEDS 2 COMPONENTS · FACTORY ALPHA AND MATTER REACTOR ALPHA ARE WAITING ON EACH OTHER"));
        Assert.That(Text(snapshot, DefaultVessel.ReactorB),
            Is.EqualTo("NEEDS 4 ROBOT MODULES · FACTORY BETA AND MATTER REACTOR BETA ARE WAITING ON EACH OTHER"));
    }

    [Test]
    public void ARunInHand_OfWhateverOrder_BreaksALoopReading_AndReadsBeingMade()
    {
        // The kernel counts a run in hand as help coming whatever its order (OnItsWayToStorage): the
        // two rooms are not stuck on each other while Factory Gamma presses Components.
        var loop = WithJobs(WithRooms(Shipped.Engine().Snapshot,
                (DefaultVessel.ReactorA, Short(DefaultVessel.Component, 2_000)),
                (DefaultVessel.FactoryA, Short(DefaultVessel.BasicMetals, 800_000))),
            Job(1, DefaultVessel.SeparateBasic, DefaultVessel.ReactorA),
            Job(2, DefaultVessel.PressComponents, DefaultVessel.FactoryA));

        var pressing = WithRunInHand(loop, DefaultVessel.FactoryC, DefaultVessel.Component, 4_000);

        Assert.That(Text(pressing, DefaultVessel.ReactorA), Is.EqualTo("NEEDS 2 COMPONENTS · BEING MADE"));
    }

    [Test]
    public void ARunInHand_OfNoOrdersJob_IsNotHelp_AndTheLoopStillReads()
    {
        // The kernel's OnItsWayToStorage counts a run in hand only when it is a job of an order (held,
        // cancelled or not): a run nobody ordered is no help the kernel knows of, so it must not break a
        // loop reading the kernel would still be stuck on.
        var loop = WithJobs(WithRooms(Shipped.Engine().Snapshot,
                (DefaultVessel.ReactorA, Short(DefaultVessel.Component, 2_000)),
                (DefaultVessel.FactoryA, Short(DefaultVessel.BasicMetals, 800_000))),
            Job(1, DefaultVessel.SeparateBasic, DefaultVessel.ReactorA),
            Job(2, DefaultVessel.PressComponents, DefaultVessel.FactoryA));
        var stuck = Text(loop, DefaultVessel.ReactorA);
        Assert.That(stuck, Does.Contain("WAITING ON EACH OTHER"), "fixture: the two rooms read as a loop");

        var nobodys = loop with
        {
            Executors = loop.Executors
                .Select(e => e.Id == DefaultVessel.FactoryC
                    ? e with { RunOutput = new ItemAmount(DefaultVessel.Component, 4_000), CurrentTask = new TaskId(77) }
                    : e)
                .ToList(),
        };

        Assert.That(Text(nobodys, DefaultVessel.ReactorA), Is.EqualTo(stuck));
    }

    [Test]
    public void ARunInHand_WithNobodyElseMakingIt_ReadsBeingMade_NotOnTheWay()
    {
        var snapshot = WithRunInHand(
            WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.ReactorA, Short(DefaultVessel.Component, 2_000))),
            DefaultVessel.FactoryC, DefaultVessel.Component, 4_000);

        Assert.That(Text(snapshot, DefaultVessel.ReactorA), Is.EqualTo("NEEDS 2 COMPONENTS · BEING MADE"));
    }

    [Test]
    public void OnlyAReturnOrAnUnload_IsOnTheWay_NotAnyTransferIntoStorage()
    {
        var waiting = WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryB, Short(DefaultVessel.Component, 2_000)));
        WorldSnapshot With(HaulPurpose purpose) => waiting with
        {
            Tasks = waiting.Tasks
                .Append(Haul(DefaultVessel.Component, 4_000, DefaultVessel.FactoryABuffer, DefaultVessel.ResourceStorage, purpose))
                .ToList(),
        };

        Assert.That(Text(With(HaulPurpose.Return), DefaultVessel.FactoryB), Is.EqualTo("NEEDS 2 COMPONENTS · ON THE WAY"));
        Assert.That(Text(With(HaulPurpose.Unload), DefaultVessel.FactoryB), Is.EqualTo("NEEDS 2 COMPONENTS · ON THE WAY"));
        Assert.That(Text(With(HaulPurpose.None), DefaultVessel.FactoryB), Is.EqualTo("NEEDS 2 COMPONENTS · BEING MADE"),
            "a standing transfer is not goods made and going home");
    }

    [Test]
    public void GoodsOnTheWay_BesideARoomMakingMore_ReadBeingMade()
    {
        var waiting = WithJobs(WithRooms(Shipped.Engine().Snapshot,
                (DefaultVessel.FactoryB, Short(DefaultVessel.Component, 2_000)),
                (DefaultVessel.FactoryA, Room(RoomWait.None))),
            Job(2, DefaultVessel.PressComponents, DefaultVessel.FactoryA));
        var both = waiting with
        {
            Tasks = waiting.Tasks.Append(Haul(DefaultVessel.Component, 4_000, DefaultVessel.FactoryABuffer, DefaultVessel.ResourceStorage)).ToList(),
        };

        Assert.That(Text(both, DefaultVessel.FactoryB), Is.EqualTo("NEEDS 2 COMPONENTS · BEING MADE"));
    }

    [Test]
    public void StorageIsFull_IsNotSaid_WhileOneMakerCanWork()
    {
        var engine = Shipped.Engine();
        var waiting = WithJobs(WithFullHold(WithRooms(engine.Snapshot,
                (DefaultVessel.ReactorA, Short(DefaultVessel.Component, 2_000)),
                (DefaultVessel.FactoryA, Room(RoomWait.StorageFull)),
                (DefaultVessel.FactoryB, Room(RoomWait.None)))),
            Job(2, DefaultVessel.PressComponents, DefaultVessel.FactoryA),
            Job(3, DefaultVessel.PressComponents, DefaultVessel.FactoryB));

        Assert.That(Text(waiting, DefaultVessel.ReactorA), Is.EqualTo("NEEDS 2 COMPONENTS · BEING MADE"));
        Assert.That(Text(WithRooms(waiting, (DefaultVessel.FactoryB, Room(RoomWait.StorageFull))), DefaultVessel.ReactorA),
            Is.EqualTo("NEEDS 2 COMPONENTS · STORAGE IS FULL"), "and said once neither can");
    }

    [Test]
    public void TwoExtractors_GatherTwiceAsFast()
    {
        var engine = Shipped.Engine();
        engine.Advance(1);
        var snapshot = engine.Snapshot;
        var extractor = snapshot.Executors.Single(e => e.Id == DefaultVessel.Extractor01);
        var two = snapshot with
        {
            Executors = snapshot.Executors.Append(extractor with { Id = new ExecutorId("extractor_02") }).ToList(),
        };
        var plan = Plan(new ItemAmount(DefaultVessel.Hydrogen, 210_000_000));

        Assert.That(WaitText.Warnings(plan, two, Shipped.Catalog),
            Is.EqualTo(new[] { "NEEDS 210,000 kg VOID DUST · ABOUT 88 HOURS TO GATHER" }), "87.5 hours, rounded");
    }

    // ---- A reactor, and the factories waiting for it (reactor program spec, Decision 6) ----------
    // Each world here is one the engine reached: which of these is true turns on what the reactor's
    // program came to, which a room written by hand would only repeat back.

    private const long Kg = 1_000;

    private static string After1(SimulationEngine engine, ExecutorId room)
    {
        engine.Advance(1);
        return Text(engine.Snapshot, room);
    }

    /// <summary>An evidence bot first, with its metal in storage, and a bulkhead under it whose metal is not.</summary>
    internal static SimulationEngine TechnicalMaterialsBehindMetal()
    {
        var engine = OrderEngine.WithHold(
            new ItemAmount(DefaultVessel.BasicMetals, 65 * Kg), new ItemAmount(DefaultVessel.Component, 4_000),
            new ItemAmount(DefaultVessel.MatterMix, 20_000 * Kg));
        OrderEngine.Order(engine, DefaultVessel.EvidenceBot, 1_000);
        OrderEngine.Order(engine, Bulkhead, 1_000);
        engine.Advance(1);
        return engine;
    }

    [Test]
    public void AFactoryShortOfMetal_AReactorIsMaking_SaysSo()
    {
        var engine = OrderEngine.WithHold(
            new ItemAmount(DefaultVessel.BasicMetals, 500 * Kg), new ItemAmount(DefaultVessel.Component, 4_000),
            new ItemAmount(DefaultVessel.MatterMix, 10_000 * Kg));
        OrderEngine.Order(engine, Bulkhead, 1_000);

        Assert.That(After1(engine, DefaultVessel.FactoryA), Is.EqualTo("NEEDS 300 kg BASIC METALS · BEING MADE"));
    }

    [Test]
    public void AFactoryShortOfWhatAReactorWillGetTo_SaysWhatComesFirst()
    {
        Assert.That(Text(TechnicalMaterialsBehindMetal().Snapshot, DefaultVessel.FactoryA),
            Is.EqualTo("NEEDS 35 kg TECHNICAL MATERIALS · REACTORS ARE MAKING BASIC METALS FIRST"));
    }

    [Test]
    public void AFactoryShortOfWhatNoReactorCanMakeNow_SaysWhatTheReactorsNeed()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.BasicMetals, 65 * Kg));
        OrderEngine.Order(engine, DefaultVessel.EvidenceBot, 1_000);

        Assert.That(After1(engine, DefaultVessel.FactoryA), Is.EqualTo("NEEDS 35 kg TECHNICAL MATERIALS · REACTORS NEED MATTER MIX"));
        Assert.That(Text(engine.Snapshot, DefaultVessel.ReactorA), Is.EqualTo("NEEDS 250 kg MATTER MIX: MINING ONLY"));
    }

    /// <summary>
    /// The extractor's void dust lands after the reactors were asked, so for one tick the wait is older than the
    /// storage it speaks of. It read <c>NEEDS 250 kg MATTER MIX · BEING MADE</c>, which nothing aboard does, once
    /// in every gathering, and for as long as a game paused there stayed paused.
    /// </summary>
    [Test]
    public void AReactorWhoseHydrogenJustLanded_NeverSaysMatterMixIsBeingMade()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.Component, 4_000));
        OrderEngine.Order(engine, Bulkhead, 1_000);
        var said = new List<string>();

        for (var tick = 0; tick < 1_300; tick++)
        {
            engine.Advance(1);
            if (Text(engine.Snapshot, DefaultVessel.ReactorA) is { } text && said.LastOrDefault() != text)
            {
                said.Add(text);
            }
        }

        Assert.That(said, Has.Some.EqualTo("NEEDS MATTER MIX OR VOID DUST"));
        Assert.That(said, Has.None.Contains("250 kg MATTER MIX"), string.Join("\n", said));
        TestContext.Out.WriteLine(string.Join("\n", said));
    }

    [Test]
    public void AReactorWithNeitherSource_NamesBoth_AndSoDoesTheFactoryWaitingForIt()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.Component, 4_000));
        OrderEngine.Order(engine, Bulkhead, 1_000);

        Assert.That(After1(engine, DefaultVessel.ReactorA), Is.EqualTo("NEEDS MATTER MIX OR VOID DUST"));
        Assert.That(Text(engine.Snapshot, DefaultVessel.FactoryA),
            Is.EqualTo("NEEDS 800 kg BASIC METALS · REACTORS NEED MATTER MIX OR VOID DUST"));
        Assert.That(Text(WithFullHold(engine.Snapshot), DefaultVessel.ReactorA),
            Is.EqualTo("NEEDS MATTER MIX OR VOID DUST · STORAGE IS FULL"), "the extractor has nowhere to put any (finding 2)");
    }

    [Test]
    public void AReactorWhoseRecipeIsLocked_NamesIt_AndTheFactoryIsToldItStopsThem()
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.ReadyHull.WithHoldStock(new[]
        {
            new ItemAmount(DefaultVessel.Component, 4_000), new ItemAmount(DefaultVessel.MatterMix, 10_000 * Kg),
        }));
        state.Progress.UnlockedSchematics.Remove(DefaultVessel.SeparateBasic);
        var engine = new SimulationEngine(Shipped.Catalog, state);
        OrderEngine.Order(engine, Bulkhead, 1_000);

        Assert.That(After1(engine, DefaultVessel.ReactorA), Is.EqualTo("BASIC METALS FROM MATTER MIX IS NOT UNLOCKED YET"));
        Assert.That(Text(engine.Snapshot, DefaultVessel.FactoryA),
            Is.EqualTo("NEEDS 800 kg BASIC METALS · REACTORS ARE STOPPED BY A LOCKED RECIPE"));
    }

    [Test]
    public void AReactorWithNothingToDo_SaysNothingIsNeeded()
    {
        Assert.That(After1(Shipped.Engine(), DefaultVessel.ReactorA), Is.EqualTo("NOTHING NEEDED"));
    }

    /// <summary>
    /// From the first batch to the bulkhead's own kit, the factory is told of help every tick: the moment
    /// between a reactor's batches, or with the metal on its way home, is not nobody making it.
    /// </summary>
    [Test]
    public void AFactoryWaitingForTwoLoadsOfMetal_IsNeverToldNobodyIsMakingIt()
    {
        var engine = OrderEngine.WithHold(
            new ItemAmount(DefaultVessel.Component, 8_000), new ItemAmount(DefaultVessel.MatterMix, 20_000 * Kg));
        OrderEngine.Program(engine, DefaultVessel.FactoryA, OrderEngine.Basic, 2);
        OrderEngine.Order(engine, Bulkhead, 2_000);

        var said = new HashSet<string>();
        for (var tick = 0; tick < 1_000 && OrderEngine.Room(engine, DefaultVessel.FactoryA).Batch is null; tick++)
        {
            var text = After1(engine, DefaultVessel.FactoryA);
            if (text.StartsWith("NEEDS", StringComparison.Ordinal))
            {
                said.Add(text[(text.LastIndexOf('·') + 2)..]);
            }
        }

        Assert.That(said, Is.SubsetOf(new[] { "BEING MADE", "ON THE WAY" }));
        Assert.That(said, Does.Contain("BEING MADE"));
    }

    // ---- A factory waiting for a job its own program chose (facility programs spec, Decision 10) ----

    [Test]
    public void AFactoryShortOfParts_NoProgramHasALineFor_SaysNobodyIsMakingThem()
    {
        var engine = OrderEngine.WithFactoryBeta(new ItemAmount(DefaultVessel.BasicMetals, 20_000 * Kg));
        OrderEngine.Run(engine, DefaultVessel.FactoryA, "Nothing");
        FacilityProgramPlayTests.BetaStocksBulkheads(engine, below: 10_000);

        Assert.That(After1(engine, DefaultVessel.FactoryB), Is.EqualTo("NEEDS 8 COMPONENTS · NOBODY IS MAKING THEM"));
    }

    [Test]
    public void AFactoryShortOfParts_AnotherFactoryIsPressing_SaysTheyAreBeingMade()
    {
        var engine = OrderEngine.WithFactoryBeta(new ItemAmount(DefaultVessel.BasicMetals, 20_000 * Kg));
        FacilityProgramPlayTests.BetaStocksBulkheads(engine, below: 10_000);

        Assert.That(After1(engine, DefaultVessel.FactoryB), Is.EqualTo("NEEDS 8 COMPONENTS · BEING MADE"));
        Assert.That(OrderEngine.Room(engine, DefaultVessel.FactoryA).Batch, Is.Not.Null, "fixture: Factory Alpha has called for them");
    }

    [Test]
    public void AFactoryShortOfParts_ABusyFactoryWillMake_NamesThatFactory()
    {
        var engine = OrderEngine.WithFactoryBeta(
            new ItemAmount(DefaultVessel.BasicMetals, 20_000 * Kg), new ItemAmount(DefaultVessel.TechnicalMaterials, 35 * Kg));
        OrderEngine.Order(engine, DefaultVessel.EvidenceBot, 1_000, new SchematicId("assemble_evidence_bot"), DefaultVessel.FactoryA);
        engine.Advance(1);
        FacilityProgramPlayTests.BetaStocksBulkheads(engine, below: 10_000);

        Assert.That(After1(engine, DefaultVessel.FactoryB), Is.EqualTo("NEEDS 8 COMPONENTS · FACTORY ALPHA WILL MAKE THEM"));
    }

    // ---- A plan's raw materials -------------------------------------------------------------------

    private static string Raw(RawNeed raw, params RawNeed[] beside) =>
        WaitText.Raw(raw, Plan(new ItemAmount(Bulkhead, 1_000)) with { Raws = beside.Append(raw).ToList() }, Shipped.Catalog);

    [Test]
    public void ARawMaterial_SaysWhatStorageHas_AndWhereTheRestComesFrom()
    {
        var metal = new RawNeed(DefaultVessel.BasicMetals, 8_240 * Kg, 2_000 * Kg, RawSource.Reactors);
        Assert.That(Raw(metal), Is.EqualTo("IN STORAGE 2,000 kg · REACTORS MUST MAKE 6,240 kg"));
        Assert.That(Raw(new RawNeed(DefaultVessel.MatterMix, 31_250 * Kg, 12_000 * Kg, RawSource.MineOrWait), metal),
            Is.EqualTo("IN STORAGE 12,000 kg · MINE MORE, OR WAIT ON VOID DUST"));
        Assert.That(Raw(new RawNeed(DefaultVessel.MatterMix, 7_000 * Kg, 500 * Kg, RawSource.MineOnly)),
            Is.EqualTo("IN STORAGE 500 kg · MINING ONLY"));
        Assert.That(Raw(metal with { InStorage = 0 }), Is.EqualTo("NONE IN STORAGE · REACTORS MUST MAKE 8,240 kg"));
        Assert.That(Raw(new RawNeed(DefaultVessel.BasicMetals, 80 * Kg, 80 * Kg, RawSource.InStorage)), Is.EqualTo("IN STORAGE"));
    }

    // ---- A plan's warnings ----------------------------------------------------------------------

    [Test]
    public void APlanShortOfMinedMaterial_SaysOnlyMiningBringsIt()
    {
        var plan = Plan(new ItemAmount(DefaultVessel.MatterMix, 1_200_000),
            shortages: new[] { new Shortage(DefaultVessel.MatterMix, 1_200_000) });

        Assert.That(WaitText.Warnings(plan, Shipped.Engine().Snapshot, Shipped.Catalog),
            Is.EqualTo(new[] { "NEEDS 1,200 kg MATTER MIX: MINING ONLY" }));
    }

    /// <summary>A plan's raw materials have a section of their own, worded by <see cref="WaitText.Raw"/>; said twice, the two would be read as two shortages.</summary>
    [Test]
    public void APlansRawMaterials_AreNotRepeatedInItsWarnings()
    {
        var plan = Plan(new ItemAmount(Bulkhead, 5_000)) with
        {
            Raws = new[]
            {
                new RawNeed(DefaultVessel.BasicMetals, 4_000_000, 150_000, RawSource.Reactors),
                new RawNeed(DefaultVessel.MatterMix, 20_750_000, 1_500_000, RawSource.MineOrWait),
            },
        };

        Assert.That(WaitText.Warnings(plan, Shipped.Engine().Snapshot, Shipped.Catalog), Is.Empty);
    }

    [Test]
    public void APlanShortOfScrap_SaysNothingAboardMakesIt_NotMiningOnly()
    {
        var plan = Plan(new ItemAmount(Scrap, 80_000), shortages: new[] { new Shortage(Scrap, 80_000) });

        Assert.That(WaitText.Warnings(plan, Shipped.Engine().Snapshot, Shipped.Catalog),
            Is.EqualTo(new[] { "NOTHING ABOARD MAKES SCRAP" }));
    }

    [Test]
    public void APlanShortOfAnItemARecipeMakes_SaysNobodyIsMakingIt_NotThatNothingAboardDoes()
    {
        // The same test as the room's: a recipe in the catalog makes components (pressing), so they can be
        // made aboard; nothing is making them for this plan. The name once said the recipe was locked,
        // which the fixture never made it (final fix wave, item 7).
        var plan = Plan(new ItemAmount(DefaultVessel.Module, 1_000), shortages: new[] { new Shortage(DefaultVessel.Component, 2_000) });

        Assert.That(WaitText.Warnings(plan, Shipped.Engine().Snapshot, Shipped.Catalog),
            Is.EqualTo(new[] { "NEEDS 2 COMPONENTS · NOBODY IS MAKING THEM" }));
    }

    [Test]
    public void APlanUsingStockAnotherOrderCountsOn_NamesThatOrder()
    {
        var snapshot = Shipped.Engine().Snapshot with { Orders = new[] { Order(7, 0, Bulkhead) } };
        var plan = Plan(new ItemAmount(DefaultVessel.Module, 1_000),
            uses: new[] { new StockUse(DefaultVessel.Component, 2_000, new[] { new OrderId(7) }) });

        Assert.That(WaitText.Warnings(plan, snapshot, Shipped.Catalog),
            Is.EqualTo(new[] { "USES 2 COMPONENTS FROM STORAGE · BULKHEADS #1 NEEDS THEM TOO" }));
    }

    [Test]
    public void APlanThatWouldOverfillStorage_SaysSo()
    {
        var plan = Plan(new ItemAmount(DefaultVessel.Component, 1_000)) with { WillOverfillStorage = true };

        Assert.That(WaitText.Warnings(plan, Shipped.Engine().Snapshot, Shipped.Catalog), Is.EqualTo(new[] { "WILL OVERFILL STORAGE" }));
    }

    [Test]
    public void APlanOnMoreHydrogenThanIsFree_SaysHowLongTheExtractorTakesToGatherIt()
    {
        // Random play's finding 3: planning leaves void dust to the extractor, neither job nor shortage,
        // so a huge order read as covered. The extractor makes 20 kg a minute: 210,000 kg is 175 hours.
        var engine = Shipped.Engine();
        engine.Advance(1);
        var plan = Plan(new ItemAmount(DefaultVessel.Hydrogen, 210_000_000));

        Assert.That(WaitText.Warnings(plan, engine.Snapshot, Shipped.Catalog),
            Is.EqualTo(new[] { "NEEDS 210,000 kg VOID DUST · ABOUT 175 HOURS TO GATHER" }));

        var small = Plan(new ItemAmount(DefaultVessel.Hydrogen, 100_000));
        Assert.That(WaitText.Warnings(small, engine.Snapshot, Shipped.Catalog),
            Is.EqualTo(new[] { "NEEDS 100 kg VOID DUST · ABOUT 5 MINUTES TO GATHER" }), "minutes below two hours");
    }

    [Test]
    public void APlanPlannedByTheEngineOnHydrogen_WarnsOfTheShortfallOnly()
    {
        // The same reading on a real plan: what storage has free is used, the rest is the extractor's.
        var engine = Shipped.Engine();
        engine.Advance(1);
        var free = engine.Free(DefaultVessel.ResourceStorage, DefaultVessel.Hydrogen);
        var plan = engine.PlanOrder(new OrderRequest(new ItemAmount(DefaultVessel.Hydrogen, free + 1_200_000)));

        Assert.That(WaitText.Warnings(plan, engine.Snapshot, Shipped.Catalog),
            Is.EqualTo(new[] { "NEEDS 1,200 kg VOID DUST · ABOUT 60 MINUTES TO GATHER" }));
    }

    // ---- What a wait names (issue #80, UX-05) ----------------------------------------------------
    // The subject is what the sentence's last clause is about, so a button can take the player there.

    private static WaitSubject? Subject(WorldSnapshot snapshot, ExecutorId room) =>
        WaitText.Reading(snapshot, Shipped.Catalog, room).Subject;

    [Test]
    public void AFullStorage_NamesTheMainHold()
    {
        var snapshot = WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryA, Room(RoomWait.StorageFull)));

        Assert.That(WaitText.Reading(snapshot, Shipped.Catalog, DefaultVessel.FactoryA),
            Is.EqualTo(new WaitReading("STORAGE FULL", WaitSubject.OfStorage(DefaultVessel.ResourceStorage))));
    }

    [Test]
    public void AFullStorage_InAVesselWithNoHold_NamesNothing()
    {
        var snapshot = WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryA, Room(RoomWait.StorageFull))) with { Hold = null };

        Assert.That(Subject(snapshot, DefaultVessel.FactoryA), Is.Null);
    }

    [Test]
    public void AMakerStoppedByAFullStorage_NamesTheMainHold()
    {
        var engine = Shipped.Engine();
        engine.Advance(1);
        var snapshot = WithFullHold(WithRooms(engine.Snapshot,
            (DefaultVessel.ReactorA, Room(RoomWait.MissingMaterial, new ItemAmount(DefaultVessel.Hydrogen, 100_000), somebody: true))));

        Assert.That(Text(snapshot, DefaultVessel.ReactorA), Is.EqualTo("NEEDS 100 kg VOID DUST · STORAGE IS FULL"), "fixture");
        Assert.That(Subject(snapshot, DefaultVessel.ReactorA), Is.EqualTo(WaitSubject.OfStorage(DefaultVessel.ResourceStorage)));
    }

    [Test]
    public void HeldOrders_NameTheOrderList()
    {
        var snapshot = WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryA, Room(RoomWait.OrdersHeld)));

        Assert.That(Subject(snapshot, DefaultVessel.FactoryA), Is.EqualTo(WaitSubject.Orders));
    }

    [Test]
    public void AMinedMaterialNobodyBrings_NamesTheLaunchPad()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.BasicMetals, 65 * Kg));
        OrderEngine.Order(engine, DefaultVessel.EvidenceBot, 1_000);
        engine.Advance(1);

        Assert.That(Text(engine.Snapshot, DefaultVessel.ReactorA), Is.EqualTo("NEEDS 250 kg MATTER MIX: MINING ONLY"), "fixture");
        Assert.That(Subject(engine.Snapshot, DefaultVessel.ReactorA), Is.EqualTo(WaitSubject.LaunchPad));
    }

    [Test]
    public void ABusyFactoryThatWillMakeTheParts_IsNamed()
    {
        var engine = OrderEngine.WithFactoryBeta(
            new ItemAmount(DefaultVessel.BasicMetals, 20_000 * Kg), new ItemAmount(DefaultVessel.TechnicalMaterials, 35 * Kg));
        OrderEngine.Order(engine, DefaultVessel.EvidenceBot, 1_000, new SchematicId("assemble_evidence_bot"), DefaultVessel.FactoryA);
        engine.Advance(1);
        FacilityProgramPlayTests.BetaStocksBulkheads(engine, below: 10_000);
        engine.Advance(1);

        Assert.That(Text(engine.Snapshot, DefaultVessel.FactoryB), Is.EqualTo("NEEDS 8 COMPONENTS · FACTORY ALPHA WILL MAKE THEM"), "fixture");
        Assert.That(Subject(engine.Snapshot, DefaultVessel.FactoryB), Is.EqualTo(WaitSubject.OfFacility(DefaultVessel.FactoryA)));
    }

    [Test]
    public void TwoRoomsWaitingOnEachOther_EachNamesTheOther()
    {
        var snapshot = WithRooms(Shipped.Engine().Snapshot,
            (DefaultVessel.ReactorA, Room(RoomWait.MissingMaterial, new ItemAmount(DefaultVessel.Component, 2_000), somebody: true)),
            (DefaultVessel.FactoryA, Room(RoomWait.MissingMaterial, new ItemAmount(DefaultVessel.BasicMetals, 800_000), somebody: true)))
            with
            {
                Orders = new[]
                {
                    Order(1, 0, Bulkhead,
                        Job(1, DefaultVessel.SeparateBasic, DefaultVessel.ReactorA),
                        Job(2, DefaultVessel.PressComponents, DefaultVessel.FactoryA)),
                },
            };

        Assert.That(Subject(snapshot, DefaultVessel.ReactorA), Is.EqualTo(WaitSubject.OfFacility(DefaultVessel.FactoryA)));
        Assert.That(Subject(snapshot, DefaultVessel.FactoryA), Is.EqualTo(WaitSubject.OfFacility(DefaultVessel.ReactorA)));
    }

    [Test]
    public void ReactorsMakingSomethingFirst_NameAReactorWithABatch()
    {
        var snapshot = TechnicalMaterialsBehindMetal().Snapshot;
        var named = Subject(snapshot, DefaultVessel.FactoryA)!;
        var reactor = snapshot.Executors.Single(e => e.Id == named.Facility);

        Assert.That(named.Kind, Is.EqualTo(WaitSubjectKind.Facility));
        Assert.That(reactor.Type, Is.EqualTo(FacilityType.MatterReactor));
        Assert.That(reactor.Room!.Kits, Is.GreaterThan(0));
    }

    [Test]
    public void ReactorsNeedingASource_NameAReactorThatWaitsForIt()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.BasicMetals, 65 * Kg));
        OrderEngine.Order(engine, DefaultVessel.EvidenceBot, 1_000);
        engine.Advance(1);
        var named = Subject(engine.Snapshot, DefaultVessel.FactoryA)!;
        var reactor = engine.Snapshot.Executors.Single(e => e.Id == named.Facility);

        Assert.That(Text(engine.Snapshot, DefaultVessel.FactoryA), Is.EqualTo("NEEDS 35 kg TECHNICAL MATERIALS · REACTORS NEED MATTER MIX"), "fixture");
        Assert.That(reactor.Type, Is.EqualTo(FacilityType.MatterReactor));
        Assert.That(reactor.Room!.Wait, Is.EqualTo(RoomWait.MissingMaterial));
    }

    [Test]
    public void ARoomsReport_CarriesWhatItsWaitNames()
    {
        var snapshot = WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryA, Room(RoomWait.StorageFull)));
        var report = RoomReport.For(snapshot, Shipped.Catalog, DefaultVessel.FactoryA)!;

        Assert.That(report.Wait, Is.EqualTo("STORAGE FULL"));
        Assert.That(report.WaitSubject, Is.EqualTo(WaitSubject.OfStorage(DefaultVessel.ResourceStorage)));
    }

    [TestCase(RoomWait.NoLoadRule)]
    [TestCase(RoomWait.SourceNotNamed)]
    [TestCase(RoomWait.NoOrderedWorkRule)]
    [TestCase(RoomWait.NoPower)]
    [TestCase(RoomWait.WaitingForDelivery)]
    [TestCase(RoomWait.ChangingOver)]
    [TestCase(RoomWait.None)]
    public void AWaitOnlyItsProgramCanEnd_OrAnyOtherWait_NamesNothing(RoomWait wait)
    {
        var snapshot = WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryA, Room(wait)));

        Assert.That(Subject(snapshot, DefaultVessel.FactoryA), Is.Null);
    }

    // ---- Support --------------------------------------------------------------------------------

    private static OrderPlan Plan(
        ItemAmount goal, IReadOnlyList<Shortage>? shortages = null, IReadOnlyList<StockUse>? uses = null) =>
        new(new OrderRequest(goal), Array.Empty<PlannedJob>(), shortages ?? Array.Empty<Shortage>(),
            uses ?? Array.Empty<StockUse>(), WillOverfillStorage: false, EstimatedTicks: 0, Refusal: null);

    internal static OrderReading Order(long id, int place, ItemId item, params JobState[] jobs) =>
        new(new OrderId(id), new ItemAmount(item, 1_000), null, null, place, OrderState.Active, false, 0, jobs);

    internal static JobState Job(long id, SchematicId schematic, ExecutorId room, int runs = 2, int made = 0) =>
        new(new TaskId(id), schematic, room, runs, made);

    /// <summary>The snapshot with these rooms' readings, each on the program it ran: a reactor's lines are what its readers look for.</summary>
    internal static WorldSnapshot WithRooms(WorldSnapshot snapshot, params (ExecutorId Id, RoomState Room)[] rooms) =>
        snapshot with
        {
            Executors = snapshot.Executors
                .Select(e => rooms.FirstOrDefault(r => r.Id == e.Id) is { Room: { } room } ? e with { Room = room with { Program = e.Room!.Program } } : e)
                .ToList(),
        };

    private static WorldSnapshot WithFullHold(WorldSnapshot snapshot) =>
        snapshot with
        {
            Storages = snapshot.Storages
                .Select(s => s.Id == DefaultVessel.ResourceStorage ? s with { FillPermille = 1_000 } : s)
                .ToList(),
        };

    private static TaskInstanceState Haul(
        ItemId item, long quantity, StorageId from, StorageId to, HaulPurpose purpose = HaulPurpose.Return) =>
        new(new TaskId(9_999), DefaultVessel.FactoryAReturn, new Transfer(item, quantity, from, to), TaskState.Running,
            null, null, 0, MovedQuantity: 0, LoadedQuantity: quantity, 0, 0, null)
        {
            Purpose = purpose,
        };

    private static RoomState Short(ItemId item, long quantity) =>
        Room(RoomWait.MissingMaterial, new ItemAmount(item, quantity), somebody: true);

    private static WorldSnapshot WithJobs(WorldSnapshot snapshot, params JobState[] jobs) =>
        snapshot with { Orders = new[] { Order(1, 0, Bulkhead, jobs) } };

    /// <summary>
    /// A run in hand in <paramref name="room"/>, of a job of a cancelled order: help the kernel counts
    /// whatever its order, but only an order's.
    /// </summary>
    private static WorldSnapshot WithRunInHand(WorldSnapshot snapshot, ExecutorId room, ItemId item, long quantity)
    {
        var job = new TaskId(88);
        var cancelled = Order(9, 0, item, new JobState(job, DefaultVessel.PressComponents, room, 1, 0))
            with { State = OrderState.Cancelled };
        return snapshot with
        {
            Executors = snapshot.Executors
                .Select(e => e.Id == room ? e with { RunOutput = new ItemAmount(item, quantity), CurrentTask = job } : e)
                .ToList(),
            Orders = snapshot.Orders.Append(cancelled).ToList(),
        };
    }

    private static string Text(WorldSnapshot snapshot, ExecutorId room) => WaitText.For(snapshot, Shipped.Catalog, room);
}
