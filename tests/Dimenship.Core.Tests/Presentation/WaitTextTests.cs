using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Orders;
using Dimenship.Core.Tests.Programs;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// A room's wait and a plan's warnings in the player's words (room programs spec, Decisions 1, 5, 6 and 11). The words
/// only word what the kernel read, so most cases hand them a reading, written into a shipped vessel's snapshot; the
/// ones that play an engine check that a reading reaches its sentence.
/// </summary>
public class WaitTextTests
{
    private static readonly ProgramId Basic = new("basic");
    private static readonly ItemId Scrap = new("scrap");
    private static readonly ItemId Bulkhead = new("bulkhead");

    internal static RoomState Room(RoomWait wait, ItemAmount? missing = null, long scrap = 0) =>
        new(Basic, wait, missing, false, null) { PendingScrap = scrap };

    private static string Plain(RoomState room) =>
        Text(WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryA, room)), DefaultVessel.FactoryA);

    [TestCase(RoomWait.WaitingForDelivery, "WAITING FOR DELIVERY")]
    [TestCase(RoomWait.StorageFull, "STORAGE FULL")]
    [TestCase(RoomWait.ChangingOver, "CHANGING OVER")]
    [TestCase(RoomWait.OrdersHeld, "ORDERS HELD")]
    [TestCase(RoomWait.NoOrders, "NOTHING TO DO")]
    [TestCase(RoomWait.NothingNeeded, "NOTHING NEEDED")]
    [TestCase(RoomWait.NoLoadRule, "NO RULE LOADS THIS JOB")]
    [TestCase(RoomWait.NoOrderedWorkRule, "NO RULE TAKES QUEUED WORK")]
    [TestCase(RoomWait.SourceNotNamed, "NAME A SOURCE TO LOAD")]
    [TestCase(RoomWait.NoPower, "NO POWER")]
    [TestCase(RoomWait.NoCores, "WAITING FOR MICRO-CORES")]
    [TestCase(RoomWait.GoodsLeaving, "FINISHED GOODS ARE LEAVING")]
    [TestCase(RoomWait.None, "WORKING")]
    public void EachWait_ReadsInThePlayersWords(RoomWait wait, string text)
    {
        Assert.That(Plain(Room(wait)), Is.EqualTo(text));
    }

    [TestCase(RoomWait.WaitingForDelivery)]
    [TestCase(RoomWait.StorageFull)]
    [TestCase(RoomWait.ChangingOver)]
    [TestCase(RoomWait.None)]
    public void ATimeShare_IsNamedAsTheWaitLineNamesTheWaitItCounts(RoomWait wait)
    {
        // Fix round 1, item 8: TIME read SHORT OF POWER beside a wait line reading NO POWER.
        Assert.That(WaitText.Time(UtilizationWindow.CategoryOf(wait)), Is.EqualTo(Plain(Room(wait))));
    }

    /// <summary>One share counts two waits, so it names both, each as its wait line does.</summary>
    [TestCase(RoomWait.NoPower, "NO POWER")]
    [TestCase(RoomWait.NoCores, "MICRO-CORES")]
    public void TheThrottledShare_NamesBothWaitsItCounts(RoomWait wait, string name)
    {
        Assert.That(WaitText.Time(UtilizationWindow.CategoryOf(wait)), Is.EqualTo("NO POWER OR MICRO-CORES"));
        Assert.That(Plain(Room(wait)), Does.Contain(name));
        Assert.That("NO POWER OR MICRO-CORES", Does.Contain(name));
    }

    [Test]
    public void ARoomPuttingDownScrap_SaysItIsClearingScrap_UnlessStorageIsFull()
    {
        Assert.That(Plain(Room(RoomWait.GoodsLeaving, scrap: 820_000)), Is.EqualTo("CLEARING SCRAP"));
        Assert.That(Plain(Room(RoomWait.StorageFull, scrap: 820_000)), Is.EqualTo("STORAGE FULL"),
            "storage full is the cause the player must act on");
    }

    // ---- What a room lacks, and the help it can expect ------------------------------------------
    // Which help is coming is RoomHelp's to say, and RoomHelpTests'. These word one it has said.

    private static RoomState Short(ItemId item, long quantity, HelpKind kind, params ExecutorId[] facilities) =>
        Room(RoomWait.MissingMaterial, new ItemAmount(item, quantity)) with { Help = new(kind, facilities, Array.Empty<ItemId>()) };

    private static RoomState ShortOfComponents(HelpKind kind, params ExecutorId[] facilities) =>
        Short(DefaultVessel.Component, 2_000, kind, facilities);

    private static IEnumerable<TestCaseData> EveryKindOfHelp()
    {
        static TestCaseData Case(RoomState room, string text, WaitSubject? about = null) => new TestCaseData(room, text, about).SetArgDisplayNames(text);
        static RoomState Reactors(HelpKind kind, params ItemId[] items) =>
            ShortOfComponents(kind) with { Help = new(kind, new[] { DefaultVessel.ReactorA }, items) };
        var alpha = WaitSubject.OfFacility(DefaultVessel.FactoryA);
        var reactor = WaitSubject.OfFacility(DefaultVessel.ReactorA);

        yield return Case(ShortOfComponents(HelpKind.Nobody), "NEEDS 2 COMPONENTS · NOBODY IS MAKING THEM");
        yield return Case(Short(DefaultVessel.Component, 1_000, HelpKind.Nobody), "NEEDS 1 COMPONENT · NOBODY IS MAKING IT");
        // Scrap is left by a cancel and made by no recipe and no site.
        yield return Case(Short(Scrap, 80_000, HelpKind.Nobody), "NEEDS 80 kg SCRAP · NOTHING ABOARD MAKES IT");
        // As the composer words it, and only while none is coming.
        yield return Case(Short(DefaultVessel.MatterMix, 250_000, HelpKind.Nobody), "NEEDS 250 kg MATTER MIX: MINING ONLY", WaitSubject.LaunchPad);
        yield return Case(Short(DefaultVessel.MatterMix, 250_000, HelpKind.OnTheWay), "NEEDS 250 kg MATTER MIX · ON THE WAY");
        yield return Case(ShortOfComponents(HelpKind.BeingMade), "NEEDS 2 COMPONENTS · BEING MADE");
        yield return Case(ShortOfComponents(HelpKind.OnTheWay), "NEEDS 2 COMPONENTS · ON THE WAY");
        yield return Case(ShortOfComponents(HelpKind.StorageFull), "NEEDS 2 COMPONENTS · STORAGE IS FULL",
            WaitSubject.OfStorage(DefaultVessel.ResourceStorage));
        // Read of Factory Beta: a loop it is behind, and one it is on, which names it last and is never about it.
        yield return Case(ShortOfComponents(HelpKind.Loop, DefaultVessel.FactoryA, DefaultVessel.ReactorA),
            "NEEDS 2 COMPONENTS · FACTORY ALPHA AND MATTER REACTOR ALPHA ARE WAITING ON EACH OTHER", alpha);
        yield return Case(ShortOfComponents(HelpKind.Loop, DefaultVessel.ReactorA, DefaultVessel.FactoryA, DefaultVessel.FactoryB),
            "NEEDS 2 COMPONENTS · MATTER REACTOR ALPHA, FACTORY ALPHA AND FACTORY BETA ARE WAITING ON EACH OTHER", reactor);
        yield return Case(ShortOfComponents(HelpKind.WillMake, DefaultVessel.FactoryA), "NEEDS 2 COMPONENTS · FACTORY ALPHA WILL MAKE THEM", alpha);
        yield return Case(Reactors(HelpKind.Behind, DefaultVessel.BasicMetals, DefaultVessel.TechnicalMaterials),
            "NEEDS 2 COMPONENTS · REACTORS ARE MAKING BASIC METALS AND TECHNICAL MATERIALS FIRST", reactor);
        yield return Case(Reactors(HelpKind.Lacking, DefaultVessel.MatterMix, DefaultVessel.Hydrogen),
            "NEEDS 2 COMPONENTS · REACTORS NEED MATTER MIX OR VOID DUST", reactor);
        yield return Case(Reactors(HelpKind.Locked), "NEEDS 2 COMPONENTS · REACTORS ARE STOPPED BY A LOCKED RECIPE", reactor);

        RoomState AnyOf(HelpKind kind) => ShortOfComponents(kind) with { AnyOf = new[] { DefaultVessel.MatterMix, DefaultVessel.Hydrogen } };
        yield return Case(AnyOf(HelpKind.Nobody), "NEEDS MATTER MIX OR VOID DUST");
        yield return Case(AnyOf(HelpKind.BeingMade), "NEEDS MATTER MIX OR VOID DUST");
        yield return Case(AnyOf(HelpKind.OnTheWay), "NEEDS MATTER MIX OR VOID DUST · ON THE WAY");
        yield return Case(AnyOf(HelpKind.StorageFull), "NEEDS MATTER MIX OR VOID DUST · STORAGE IS FULL",
            WaitSubject.OfStorage(DefaultVessel.ResourceStorage));
    }

    [TestCaseSource(nameof(EveryKindOfHelp))]
    public void WhatARoomLacks_IsNamedWithItsHelp_AndWhatTheSentenceIsAbout(RoomState room, string text, WaitSubject? about)
    {
        var snapshot = WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryB, room));

        Assert.That(WaitText.Reading(snapshot, Shipped.Catalog, DefaultVessel.FactoryB), Is.EqualTo(new WaitReading(text, about)));
    }

    [Test]
    public void NoKindOfHelp_IsLeftWithoutWords()
    {
        Assert.That(EveryKindOfHelp().Select(c => ((RoomState)c.Arguments[0]!).Help!.Kind).Distinct(), Is.EquivalentTo(Enum.GetValues<HelpKind>()));
    }

    // ---- A plan's warnings ------------------------------------------------------------------------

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
        var plan = Plan(new ItemAmount(DefaultVessel.Hydrogen, 210_000_000), new Ingredient(DefaultVessel.Hydrogen, 210_000_000, 0, true));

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
        OrderEngine.Order(engine, OrderEngine.Design("evidence", DefaultVessel.Surveyor));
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
        OrderEngine.Order(engine, OrderEngine.Design("evidence", DefaultVessel.Surveyor));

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
        OrderEngine.MakesNeededComponents(engine, DefaultVessel.FactoryA);
        FacilityProgramPlayTests.BetaStocksBulkheads(engine, below: 10_000);

        Assert.That(After1(engine, DefaultVessel.FactoryB), Is.EqualTo("NEEDS 8 COMPONENTS · BEING MADE"));
        Assert.That(OrderEngine.Room(engine, DefaultVessel.FactoryA).Batch, Is.Not.Null, "fixture: Factory Alpha has called for them");
    }

    [Test]
    public void AFactoryShortOfParts_ABusyFactoryWillMake_NamesThatFactory()
    {
        var engine = OrderEngine.WithFactoryBeta(
            new ItemAmount(DefaultVessel.BasicMetals, 20_000 * Kg), new ItemAmount(DefaultVessel.TechnicalMaterials, 35 * Kg));
        OrderEngine.MakesTheQueueThenComponents(engine, DefaultVessel.FactoryA, SpecPrograms.FullRuns(1));
        OrderEngine.Order(engine, OrderEngine.Design("evidence", DefaultVessel.Surveyor), DefaultVessel.FactoryA);
        engine.Advance(1);
        FacilityProgramPlayTests.BetaStocksBulkheads(engine, below: 10_000);

        Assert.That(After1(engine, DefaultVessel.FactoryB), Is.EqualTo("NEEDS 8 COMPONENTS · FACTORY ALPHA WILL MAKE THEM"));
    }

    // ---- The way out -----------------------------------------------------------------------------

    private static string? WayOut(SimulationEngine engine, ExecutorId room) => WaitText.WayOut(engine.Snapshot, Shipped.Catalog, room);

    /// <summary>The stop a starting program makes has two ways out, and the screen names both (tasks book their material spec, Decision 4).</summary>
    [Test]
    public void AFactoryStoppedForPartsNobodyMakes_IsToldTheTwoWaysOut()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.BasicMetals, 2_000 * Kg));
        OrderEngine.Order(engine, Bulkhead, 1_000);
        engine.Advance(1);

        Assert.That(WayOut(engine, DefaultVessel.FactoryA), Is.EqualTo("QUEUE COMPONENTS ABOVE THIS, OR RUN A PROGRAM THAT MAKES IT"));
        Assert.That(WayOut(engine, DefaultVessel.ReactorA), Is.Null, "it waits for nothing");
    }

    [Test]
    public void AShortageAFactoryCannotEnd_HasNoWayOutHere()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.Component, 4_000));
        OrderEngine.Order(engine, Bulkhead, 1_000);
        engine.Advance(1);

        Assert.That(OrderEngine.Room(engine, DefaultVessel.ReactorA).Wait, Is.EqualTo(RoomWait.MissingMaterial), "fixture: it lacks Matter Mix");
        Assert.That(WayOut(engine, DefaultVessel.ReactorA), Is.Null);
        Assert.That(WayOut(engine, DefaultVessel.FactoryA), Is.Null, "a reactor makes metal, and no factory does");
    }

    [Test]
    public void PartsSomebodyIsMaking_NeedNoWayOut()
    {
        var engine = OrderEngine.WithFactoryBeta(new ItemAmount(DefaultVessel.BasicMetals, 2_000 * Kg));
        OrderEngine.MakesNeededComponents(engine, DefaultVessel.FactoryB);
        OrderEngine.Order(engine, Bulkhead, 1_000, OrderEngine.AssembleBulkheads, DefaultVessel.FactoryA);
        engine.Advance(1);

        Assert.That(OrderEngine.Room(engine, DefaultVessel.FactoryA).Wait, Is.EqualTo(RoomWait.MissingMaterial), "fixture");
        Assert.That(WayOut(engine, DefaultVessel.FactoryA), Is.Null);
    }

    // ---- What a plan takes ----------------------------------------------------------------------

    private static string Takes(ItemId item, long asked, long inStorage, bool made = false) =>
        WaitText.Takes(new Ingredient(item, asked, inStorage, made), Shipped.Catalog);

    [Test]
    public void AnIngredient_SaysItIsInStorage_OrWhatIsLackedAndWhoMakesIt()
    {
        Assert.That(Takes(DefaultVessel.BasicMetals, 1_600 * Kg, 1_600 * Kg), Is.EqualTo("IN STORAGE"));
        Assert.That(Takes(DefaultVessel.BasicMetals, 1_600 * Kg, 500 * Kg, made: true), Is.EqualTo("NEEDS 1,100 kg BASIC METALS · BEING MADE"));
        Assert.That(Takes(DefaultVessel.Component, 8_000, 0), Is.EqualTo("NEEDS 8 COMPONENTS · NOBODY IS MAKING THEM"));
    }

    [Test]
    public void WhatNothingAboardMakes_SaysMiningOnly_OrThatNothingDoes()
    {
        Assert.That(Takes(DefaultVessel.MatterMix, 7_000 * Kg, 500 * Kg), Is.EqualTo("NEEDS 6,500 kg MATTER MIX: MINING ONLY"));
        Assert.That(Takes(Scrap, 80 * Kg, 0), Is.EqualTo("NEEDS 80 kg SCRAP · NOTHING ABOARD MAKES IT"));
    }

    // ---- A plan's warnings ----------------------------------------------------------------------

    /// <summary>Each ingredient has a line of its own (<see cref="WaitText.Takes"/>); said twice, the two would be read as two shortages.</summary>
    [Test]
    public void WhatAPlanLacks_IsNotRepeatedInItsWarnings()
    {
        var plan = Plan(new ItemAmount(Bulkhead, 5_000), new Ingredient(DefaultVessel.Component, 20_000, 0, false));

        Assert.That(WaitText.Warnings(plan, Shipped.Engine().Snapshot, Shipped.Catalog), Is.Empty);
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
        var plan = Plan(new ItemAmount(DefaultVessel.Hydrogen, 210_000_000), new Ingredient(DefaultVessel.Hydrogen, 210_000_000, 0, true));

        Assert.That(WaitText.Warnings(plan, engine.Snapshot, Shipped.Catalog),
            Is.EqualTo(new[] { "NEEDS 210,000 kg VOID DUST · ABOUT 175 HOURS TO GATHER" }));

        var small = Plan(new ItemAmount(DefaultVessel.Hydrogen, 100_000), new Ingredient(DefaultVessel.Hydrogen, 100_000, 0, true));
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
    public void HeldOrders_NameTheOrderList()
    {
        var snapshot = WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryA, Room(RoomWait.OrdersHeld)));

        Assert.That(Subject(snapshot, DefaultVessel.FactoryA), Is.EqualTo(WaitSubject.Orders));
    }

    [Test]
    public void AMinedMaterialNobodyBrings_NamesTheLaunchPad()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.BasicMetals, 65 * Kg));
        OrderEngine.Order(engine, OrderEngine.Design("evidence", DefaultVessel.Surveyor));
        engine.Advance(1);

        Assert.That(Text(engine.Snapshot, DefaultVessel.ReactorA), Is.EqualTo("NEEDS 250 kg MATTER MIX: MINING ONLY"), "fixture");
        Assert.That(Subject(engine.Snapshot, DefaultVessel.ReactorA), Is.EqualTo(WaitSubject.LaunchPad));
    }

    [Test]
    public void ABusyFactoryThatWillMakeTheParts_IsNamed()
    {
        var engine = OrderEngine.WithFactoryBeta(
            new ItemAmount(DefaultVessel.BasicMetals, 20_000 * Kg), new ItemAmount(DefaultVessel.TechnicalMaterials, 35 * Kg));
        OrderEngine.MakesTheQueueThenComponents(engine, DefaultVessel.FactoryA, SpecPrograms.FullRuns(1));
        OrderEngine.Order(engine, OrderEngine.Design("evidence", DefaultVessel.Surveyor), DefaultVessel.FactoryA);
        engine.Advance(1);
        FacilityProgramPlayTests.BetaStocksBulkheads(engine, below: 10_000);
        engine.Advance(1);

        Assert.That(Text(engine.Snapshot, DefaultVessel.FactoryB), Is.EqualTo("NEEDS 8 COMPONENTS · FACTORY ALPHA WILL MAKE THEM"), "fixture");
        Assert.That(Subject(engine.Snapshot, DefaultVessel.FactoryB), Is.EqualTo(WaitSubject.OfFacility(DefaultVessel.FactoryA)));
    }

    [Test]
    public void ReactorsMakingSomethingFirst_NameAReactorWithABatch()
    {
        var snapshot = TechnicalMaterialsBehindMetal().Snapshot;
        var named = Subject(snapshot, DefaultVessel.FactoryA)!;
        var reactor = snapshot.Executors.Single(e => e.Id == named.Facility);

        Assert.That(named.Kind, Is.EqualTo(WaitSubjectKind.Facility));
        Assert.That(reactor.Type, Is.EqualTo(FacilityType.MatterReactor));
        Assert.That(reactor.Room!.Lots, Is.GreaterThan(0));
    }

    [Test]
    public void ReactorsNeedingASource_NameAReactorThatWaitsForIt()
    {
        var engine = OrderEngine.WithHold(new ItemAmount(DefaultVessel.BasicMetals, 65 * Kg));
        OrderEngine.Order(engine, OrderEngine.Design("evidence", DefaultVessel.Surveyor));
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
    [TestCase(RoomWait.NoCores)]
    [TestCase(RoomWait.WaitingForDelivery)]
    [TestCase(RoomWait.ChangingOver)]
    [TestCase(RoomWait.None)]
    public void AWaitOnlyItsProgramCanEnd_OrAnyOtherWait_NamesNothing(RoomWait wait)
    {
        var snapshot = WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryA, Room(wait)));

        Assert.That(Subject(snapshot, DefaultVessel.FactoryA), Is.Null);
    }

    // ---- Support --------------------------------------------------------------------------------

    private static OrderPlan Plan(ItemAmount goal, params Ingredient[] takes) =>
        new(new OrderRequest(goal), null, takes, WillOverfillStorage: false, EstimatedTicks: 0, Refusal: null);

    private static OrderReading Order(long id, int place, ItemId item) =>
        new(new OrderId(id), new ItemAmount(item, 1_000), null, null, place, OrderState.Active, false, 0, Array.Empty<JobState>());

    /// <summary>The snapshot with these rooms' readings, each on the program it ran: a reactor's lines are what its readers look for.</summary>
    internal static WorldSnapshot WithRooms(WorldSnapshot snapshot, params (ExecutorId Id, RoomState Room)[] rooms) =>
        snapshot with
        {
            Executors = snapshot.Executors
                .Select(e => rooms.FirstOrDefault(r => r.Id == e.Id) is { Room: { } room } ? e with { Room = room with { Program = e.Room!.Program } } : e)
                .ToList(),
        };

    private static string Text(WorldSnapshot snapshot, ExecutorId room) => WaitText.For(snapshot, Shipped.Catalog, room);
}
