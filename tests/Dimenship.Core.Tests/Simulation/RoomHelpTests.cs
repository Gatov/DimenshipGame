using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Programs;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// What help a waiting room or order can expect, over the shipped vessel's state and with no engine. Every facility is
/// built, storage is empty, and each room runs its shipped program: a test writes the waits, batches and hauls it is about.
/// </summary>
public class RoomHelpTests
{
    private static readonly IReadOnlyDictionary<ExecutorId, RoomReading> NothingCalled = new Dictionary<ExecutorId, RoomReading>();

    private WorldState _state = null!;
    private Collaborators _world = null!;

    [SetUp]
    public void AnEmptyHull()
    {
        _state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.ReadyHull.WithHoldStock(Array.Empty<ItemAmount>()));
        foreach (var facility in _state.Vessel.Facilities)
        {
            facility.Built = true;
        }

        _world = Collaborators.Over(Shipped.Catalog, _state);
    }

    private FacilityInstance Room(ExecutorId id) => _state.Vessel.Facilities.Single(f => f.Id == id);

    /// <summary>A room's reading as a line of text, because two readings holding equal lists are not equal.</summary>
    private string? Help(ExecutorId room, IReadOnlyDictionary<ExecutorId, RoomReading>? readings = null) =>
        _world.Help().OfRooms(readings ?? NothingCalled).GetValueOrDefault(room) is { } help ? Text(help) : null;

    private string OfOrder(ItemId item) => Text(_world.Help().OfOrder(item));

    private static string Text(HelpReading help) =>
        $"{help.Kind} [{string.Join(", ", help.Facilities)}] [{string.Join(", ", help.Items)}]";

    private static string Says(HelpKind kind, params ExecutorId[] facilities) => Text(new(kind, facilities, Array.Empty<ItemId>()));

    private static string Says(HelpKind kind, ExecutorId facility, params ItemId[] items) => Text(new(kind, new[] { facility }, items));

    private void Lacks(ExecutorId room, ItemId item, bool coming = true)
    {
        Room(room).Wait = RoomWait.MissingMaterial;
        Room(room).Missing = new ItemAmount(item, 1_000);
        Room(room).SomebodyIsMakingIt = coming;
    }

    private TaskInstance Task(TaskAction action, ExecutorId executor, HaulPurpose purpose = HaulPurpose.None)
    {
        var task = new TaskInstance
        {
            Id = _state.Tasks.Mint(), Script = new TaskScript(action), ExecutorId = executor, EnqueuedAtTick = 0, Purpose = purpose,
        };
        _state.Tasks.Add(task);
        return task;
    }

    /// <summary>An order with one job of two runs, in this room.</summary>
    private TaskInstance Ordered(ExecutorId room, SchematicId recipe, bool held = false, OrderState state = OrderState.Active)
    {
        var job = Task(new Produce(recipe, 2), room);
        _state.Orders.Place(new Order
        {
            Id = _state.Orders.Mint(), Goal = Shipped.Catalog.Schematics.Get(recipe).Output, PlacedAtTick = 0, Jobs = new[] { job.Id },
            Held = held, State = state,
        });
        return job;
    }

    /// <summary>A batch no order owns.</summary>
    private void Makes(ExecutorId room, SchematicId recipe) => Batch(room, Task(new Produce(recipe, 1), room));

    private void Batch(ExecutorId room, TaskInstance job) => Room(room).Batch = new Batch { Job = job.Id, Kits = 1 };

    private void GoesHome(ItemId item, HaulPurpose purpose = HaulPurpose.Return) =>
        Task(new Transfer(item, 1_000, Room(FactoryC).LocalStorage, _state.Vessel.Hold), FactoryC, purpose);

    private void FillStorage() => _state.Vessel.Storages.Single(s => s.Id == _state.Vessel.Hold).Stock.Add(
        new StoredItem(MatterMix, _world.Storage.Room(_state.Vessel.Hold, MatterMix)));

    /// <summary>Basic Metals on Reactor Alpha and Components on Factory Alpha, each lacking what the other's job makes.</summary>
    private void ALoopOfTwo()
    {
        Ordered(ReactorA, SeparateBasic);
        Ordered(FactoryA, PressComponents);
        Lacks(ReactorA, Component);
        Lacks(FactoryA, BasicMetals);
    }

    // ---- Who has a reading ------------------------------------------------------------------------

    [Test]
    public void OnlyARoomThatLacksMaterial_HasHelpRead()
    {
        Room(FactoryA).Wait = RoomWait.StorageFull;
        Lacks(FactoryB, Component);

        Assert.That(_world.Help().OfRooms(NothingCalled).Keys, Is.EqualTo(new[] { FactoryB }));
    }

    [Test]
    public void AReactorThatWillCallNow_LacksNothing()
    {
        Lacks(ReactorA, Hydrogen);
        var called = new Dictionary<ExecutorId, RoomReading> { [ReactorA] = new(Decision(), RoomWait.WaitingForDelivery) };

        Assert.That(Help(ReactorA), Is.Not.Null, "fixture");
        Assert.That(Help(ReactorA, called), Is.Null);
    }

    // ---- A room that looked for several sources ---------------------------------------------------

    private static RoomDecision Decision(params ItemId[] unmet) => new(
        null, null, 0, null, Array.Empty<ProgramTask>(), unmet.Select(i => new ItemAmount(i, 1_000)).ToList(), CallRefusal.CannotCall);

    [Test]
    public void ARoomThatLookedForSeveralSources_IsAnsweredForAnyOfThem()
    {
        var looked = new Dictionary<ExecutorId, RoomReading> { [ReactorA] = new(Decision(MatterMix, Hydrogen), null) };
        Lacks(ReactorA, MatterMix, coming: false);
        Assert.That(Help(ReactorA, looked), Is.EqualTo(Says(HelpKind.Nobody)));

        Lacks(ReactorA, MatterMix);
        Assert.That(Help(ReactorA, looked), Is.EqualTo(Says(HelpKind.BeingMade)));

        GoesHome(Hydrogen);
        Assert.That(Help(ReactorA, looked), Is.EqualTo(Says(HelpKind.OnTheWay)), "the second of them");

        FillStorage();
        Assert.That(Help(ReactorA, looked), Is.EqualTo(Says(HelpKind.StorageFull)), "and it cannot land");
    }

    // ---- A factory whose own program will get to it ------------------------------------------------

    [Test]
    public void ABusyFactoryWhoseProgramWillMakeIt_IsNamed()
    {
        Lacks(FactoryA, Component);
        Room(FactoryA).Standing.Add(new ProgramTask(AssembleModules, 1));
        _state.Programs.Write(new FacilityProgram(new("user:1"), "Answers needs", FacilityType.Factory, SpecPrograms.AnswersNeeds));
        Room(FactoryB).Program = new ProgramId("user:1");
        Makes(FactoryB, AssembleFrames);

        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.WillMake, FactoryB)));

        GoesHome(Component);
        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.OnTheWay)), "unless some is coming already");
    }

    // ---- No help coming ---------------------------------------------------------------------------

    [Test]
    public void WithNoHelpComing_TheReactorsSayWhy_OrNobodyMakesIt()
    {
        Lacks(FactoryA, TechnicalMaterials, coming: false);
        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.Nobody)));

        Room(ReactorA).Wait = RoomWait.RecipeLocked;
        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.Locked, ReactorA)));

        Lacks(ReactorB, MatterMix, coming: false);
        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.Lacking, ReactorB, MatterMix)), "one that lacks material comes first");

        Lacks(FactoryA, Component, coming: false);
        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.Nobody)), "no reactor has a line for it");
    }

    // ---- Nothing in work --------------------------------------------------------------------------

    [TestCase(HaulPurpose.Return, HelpKind.OnTheWay)]
    [TestCase(HaulPurpose.Unload, HelpKind.OnTheWay)]
    [TestCase(HaulPurpose.None, HelpKind.BeingMade)]
    public void GoodsGoingHome_AreOnTheWay_AndAStandingTransferIsNotThat(HaulPurpose purpose, HelpKind kind)
    {
        Lacks(FactoryA, Component);
        GoesHome(Component, purpose);

        Assert.That(Help(FactoryA), Is.EqualTo(Says(kind)));
    }

    [Test]
    public void GoodsGoingHome_ToAFullStorage_SayStorageIsFull()
    {
        Lacks(FactoryA, Component);
        GoesHome(Component);
        FillStorage();

        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.StorageFull)));
    }

    [Test]
    public void AnUnfinishedRunOfACancelledOrder_ReadsBeingMade_NotOnTheWay()
    {
        Lacks(FactoryA, Component);
        Ordered(FactoryC, PressComponents, state: OrderState.Cancelled).RunActive = true;

        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.BeingMade)));
    }

    [Test]
    public void AJobInTheWaitingRoomItself_IsNotInWork_BecauseItIsBehindTheOneThatWaits()
    {
        Lacks(FactoryA, Component);
        Ordered(FactoryA, PressComponents);
        GoesHome(Component);

        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.OnTheWay)));
    }

    /// <summary>A factory's run for a held order is that order's, and a reactor's goods are anybody's.</summary>
    [Test]
    public void AReactorsBatchOfAHeldOrder_IsInWork_BesideGoodsGoingHome()
    {
        Lacks(FactoryA, TechnicalMaterials);
        Batch(ReactorA, Ordered(ReactorA, SeparateTechnical, held: true));
        GoesHome(TechnicalMaterials);
        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.BeingMade)));

        Lacks(FactoryA, Component);
        Batch(FactoryC, Ordered(FactoryC, PressComponents, held: true));
        GoesHome(Component);
        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.OnTheWay)));
    }

    // ---- What the reactors say --------------------------------------------------------------------

    [Test]
    public void WhatTheReactorsDoFirst_IsSaid_WhenNoneIsMakingIt()
    {
        Lacks(FactoryA, TechnicalMaterials);
        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.BeingMade)), "nothing explains it");

        Lacks(ReactorA, MatterMix);
        Lacks(ReactorB, Hydrogen);
        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.Lacking, ReactorA, MatterMix, Hydrogen)));

        Makes(ReactorB, SeparateBasic);
        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.Behind, ReactorB, BasicMetals)));

        Room(ReactorA).Wait = Room(ReactorB).Wait = RoomWait.StorageFull;
        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.StorageFull)));

        Makes(ReactorA, SeparateTechnical);
        Room(ReactorA).Wait = RoomWait.None;
        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.BeingMade)));
    }

    [Test]
    public void AnOrdersJobWaitingItsTurnInAReactor_ReadsWhatTheReactorMakesFirst()
    {
        Lacks(FactoryA, TechnicalMaterials);
        Ordered(ReactorA, SeparateTechnical);
        Makes(ReactorA, SeparateBasic);

        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.Behind, ReactorA, BasicMetals)));

        GoesHome(TechnicalMaterials);
        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.BeingMade)), "some is coming, and more is to be made");
    }

    // ---- Loops ------------------------------------------------------------------------------------

    [Test]
    public void TwoRoomsWaitingOnEachOther_AreALoop_TheWaitingOneLast()
    {
        ALoopOfTwo();

        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.Loop, FactoryA, ReactorA)));
        Assert.That(Help(FactoryA), Is.EqualTo(Says(HelpKind.Loop, ReactorA, FactoryA)));
    }

    [Test]
    public void ThreeRoomsWaitingInACircle_AreNamedInTheOrderTheRoomReachesThem()
    {
        Ordered(ReactorA, SeparateBasic);
        Ordered(FactoryA, PressComponents);
        Ordered(FactoryB, AssembleModules);
        Lacks(ReactorA, Component);
        Lacks(FactoryA, Module);
        Lacks(FactoryB, BasicMetals);

        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.Loop, FactoryA, FactoryB, ReactorA)));
        Assert.That(Help(FactoryB), Is.EqualTo(Says(HelpKind.Loop, ReactorA, FactoryA, FactoryB)));
    }

    /// <summary>Nothing the room behind it does could free it, so the loop is what the player must break.</summary>
    [Test]
    public void ARoomBehindALoop_IsToldTheLoop_AndIsNotOnIt()
    {
        ALoopOfTwo();
        Lacks(FactoryB, Component);

        Assert.That(Help(FactoryB), Is.EqualTo(Says(HelpKind.Loop, FactoryA, ReactorA)));
        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.Loop, FactoryA, ReactorA)));
    }

    /// <summary>
    /// Factory Alpha's Basic Metals are made by both reactors, so its loop reaches the other, which never reaches back.
    /// </summary>
    [Test]
    public void TwoSeparateLoops_AreNeverNamedAsOne()
    {
        ALoopOfTwo();
        Ordered(ReactorB, SeparateBasic);
        Ordered(ReactorB, SeparateTechnical);
        Ordered(FactoryB, AssembleModules);
        Lacks(ReactorB, Module);
        Lacks(FactoryB, TechnicalMaterials);

        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.Loop, FactoryA, ReactorA)));
        Assert.That(Help(ReactorB), Is.EqualTo(Says(HelpKind.Loop, FactoryB, ReactorB)));
    }

    [Test]
    public void AMakerThatWorks_ARunInHand_OrGoodsGoingHome_BreakALoop()
    {
        ALoopOfTwo();
        Room(FactoryA).Wait = RoomWait.None;
        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.BeingMade)), "the maker works");

        Lacks(FactoryA, BasicMetals);
        var run = Ordered(FactoryC, PressComponents, state: OrderState.Cancelled);
        run.RunActive = true;
        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.BeingMade)), "a run in hand, of whatever order");

        run.RunActive = false;
        Task(new Produce(PressComponents, null), FactoryC).RunActive = true;
        Assert.That(Help(ReactorA), Does.StartWith("Loop"), "a run nobody ordered is no help, and only the other broke it");
        GoesHome(Component);
        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.BeingMade)), "goods going home");
    }

    /// <summary>
    /// The words named such a room as a maker, and so as part of a loop that breaking would not end: its program never
    /// begins the order's job, and the player is told that where the order is listed.
    /// </summary>
    [Test]
    public void ARoomWhoseProgramTakesNoOrderedWork_IsNoMaker_AndOnNoLoop()
    {
        ALoopOfTwo();
        Room(FactoryA).Program = new ProgramId("user:1");
        _state.Programs.Write(new FacilityProgram(new("user:1"), "Nothing", FacilityType.Factory, Array.Empty<ProgramRule>()));

        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.BeingMade)));
        Assert.That(OfOrder(Component), Is.EqualTo(Says(HelpKind.Nobody)));
    }

    // ---- Makers stopped by a full storage ---------------------------------------------------------

    [Test]
    public void StorageIsFull_IsSaid_OnlyWhenNoMakerCanWork()
    {
        Lacks(ReactorA, Component);
        Ordered(FactoryA, PressComponents);
        Ordered(FactoryB, PressComponents);
        Room(FactoryA).Wait = RoomWait.StorageFull;
        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.BeingMade)), "one can work");

        Room(FactoryB).Wait = RoomWait.StorageFull;
        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.StorageFull)));

        GoesHome(Component);
        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.BeingMade)), "some can land");

        FillStorage();
        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.StorageFull)), "and now cannot");
    }

    [Test]
    public void AGatheredMaterial_IsBeingMade_UntilItsSourceHasNowhereToPutIt()
    {
        Lacks(ReactorA, Hydrogen);
        var extractor = _world.Orders().PassiveSources(Hydrogen).Single();
        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.BeingMade)));

        extractor.BlockReason = PostponeReason.DestinationFull;
        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.StorageFull)), "its own buffer is full");

        extractor.BlockReason = null;
        FillStorage();
        Assert.That(Help(ReactorA), Is.EqualTo(Says(HelpKind.StorageFull)), "storage is");
    }

    // ---- An order waiting on its delivery ---------------------------------------------------------

    [Test]
    public void AnOrdersGoods_AreNobodys_OnTheWay_OrBeingMade_AndNeverMore()
    {
        Assert.That(OfOrder(Component), Is.EqualTo(Says(HelpKind.Nobody)));

        GoesHome(Component);
        FillStorage();
        Assert.That(OfOrder(Component), Is.EqualTo(Says(HelpKind.OnTheWay)), "storage full or not");

        Ordered(FactoryA, PressComponents);
        Assert.That(OfOrder(Component), Is.EqualTo(Says(HelpKind.BeingMade)));
        Assert.That(OfOrder(Hydrogen), Is.EqualTo(Says(HelpKind.BeingMade)), "gathered");
    }

    [Test]
    public void AHeldOrdersJob_IsNoHelp()
    {
        Ordered(FactoryA, PressComponents, held: true);

        Assert.That(OfOrder(Component), Is.EqualTo(Says(HelpKind.Nobody)));
    }
}
