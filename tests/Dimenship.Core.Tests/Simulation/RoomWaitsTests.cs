using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The one reading of a room's wait (one reading of a room's wait spec, Decision 1), over the shipped vessel's state and
/// with no engine: a world that needed one would mean the reading takes something from the tick it is not told.
/// </summary>
public class RoomWaitsTests
{
    private static readonly RoomTurn Stood = new RoomTurn.Stepped(RoomDid.Stood);

    private WorldState _state = null!;
    private Collaborators _world = null!;

    [SetUp]
    public void AnEmptyHull()
    {
        _state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.ReadyHull.WithHoldStock(Array.Empty<ItemAmount>()));
        _world = Collaborators.Over(Shipped.Catalog, _state);
    }

    private FacilityInstance Alpha => Room(FactoryA);

    private FacilityInstance Room(ExecutorId id) => _state.Vessel.Facilities.Single(f => f.Id == id);

    private RoomWait Reads(FacilityInstance room, RoomTurn turn) => _world.Waits().Of(room, turn).Wait;

    private static RoomDecision Decided(CallRefusal refusal, SchematicId? recipe = null, ItemAmount? missing = null) => new(
        null, recipe is { } id ? Shipped.Catalog.Schematics.Get(id) : null, refusal == CallRefusal.None ? 1 : 0, null,
        null, Array.Empty<ItemAmount>(), refusal, missing);

    private static RoomTurn Refused(CallRefusal refusal, RoomList.First first = default, ItemAmount? missing = null) =>
        new RoomTurn.Asked(Decided(refusal, missing: missing), first);

    private static RoomTurn Called(SchematicId recipe) => new RoomTurn.Asked(Decided(CallRefusal.None, recipe), default);

    private TaskInstance Task(TaskAction action, ExecutorId executor, HaulPurpose purpose = HaulPurpose.None, TaskId? forJob = null)
    {
        var task = new TaskInstance
        {
            Id = _state.Tasks.Mint(), Script = new TaskScript(action), ExecutorId = executor, EnqueuedAtTick = 0,
            Purpose = purpose, ForJob = forJob,
        };
        _state.Tasks.Add(task);
        return task;
    }

    /// <summary>Components fill Factory Alpha, all told to go home.</summary>
    private void FillAlphaWithGoodsLeaving() => GoodsLeaveAlpha(_world.Storage.Room(Alpha.LocalStorage, Component));

    private void GoodsLeaveAlpha(long quantity)
    {
        var buffer = Alpha.LocalStorage;
        Stock(buffer, Component, quantity);
        var home = _world.Orders().LineBetween(buffer, _state.Vessel.Hold)!;
        Task(new Transfer(Component, quantity, buffer, _state.Vessel.Hold), home.Id, HaulPurpose.Return);
    }

    private void FillStorage() => Stock(_state.Vessel.Hold, MatterMix, _world.Storage.Room(_state.Vessel.Hold, MatterMix));

    private void Stock(StorageId storage, ItemId item, long quantity) =>
        _state.Vessel.Storages.Single(s => s.Id == storage).Stock.Add(new StoredItem(item, quantity));

    /// <summary>A batch for Factory Alpha, one kit of it called and none loaded.</summary>
    private TaskInstance AlphaCallsAKit()
    {
        var job = Task(new Produce(PressComponents, 1), FactoryA);
        Alpha.Batch = new Batch { Job = job.Id, Kits = 1 };
        var line = _world.Orders().LineBetween(_state.Vessel.Hold, Alpha.LocalStorage)!;
        Task(new Transfer(BasicMetals, 80_000, _state.Vessel.Hold, Alpha.LocalStorage), line.Id, HaulPurpose.Call, job.Id);
        return job;
    }

    [TestCase(nameof(RoomDid.Worked), RoomWait.None)]
    [TestCase(nameof(RoomDid.HadNoPower), RoomWait.NoPower)]
    [TestCase(nameof(RoomDid.HeldItsOutput), RoomWait.StorageFull)]
    [TestCase(nameof(RoomDid.Retooled), RoomWait.ChangingOver)]
    [TestCase(nameof(RoomDid.PutScrapDown), RoomWait.GoodsLeaving)]
    public void ARoomThatDidSomething_ReadsWhatItDid(string did, RoomWait wait) =>
        Assert.That(Reads(Alpha, new RoomTurn.Stepped(Enum.Parse<RoomDid>(did))), Is.EqualTo(wait));

    [Test]
    public void EveryStep_HasAReading() =>
        Assert.That(Enum.GetValues<RoomDid>().Select(did => Reads(Alpha, new RoomTurn.Stepped(did))), Has.All.Matches<RoomWait>(Enum.IsDefined));

    [Test]
    public void ACalledRoom_WaitsForItsKit_OrChangesOver()
    {
        Assert.That(Reads(Alpha, Called(PressComponents)), Is.EqualTo(RoomWait.WaitingForDelivery), "set up for nothing");

        Alpha.Configured = AssembleModules;
        Assert.That(Reads(Alpha, Called(PressComponents)), Is.EqualTo(RoomWait.ChangingOver), "set up for another recipe");

        // Half re-tooled for components: a call for them takes the changeover over, and one for modules gives it up.
        Alpha.SwitchOverRemaining = 10;
        Alpha.SwitchTarget = Task(new Produce(PressComponents, 1), FactoryA).Id;
        Assert.That(
            (Reads(Alpha, Called(PressComponents)), Reads(Alpha, Called(AssembleModules))),
            Is.EqualTo((RoomWait.ChangingOver, RoomWait.WaitingForDelivery)));
    }

    [TestCase(nameof(CallRefusal.Locked), RoomWait.RecipeLocked)]
    [TestCase(nameof(CallRefusal.NoLoadRule), RoomWait.NoLoadRule)]
    [TestCase(nameof(CallRefusal.SourceNotNamed), RoomWait.SourceNotNamed)]
    [TestCase(nameof(CallRefusal.CannotCall), RoomWait.GoodsLeaving)]
    public void ARefusedRoom_ReadsTheRefusal(string refusal, RoomWait wait) =>
        Assert.That(Reads(Alpha, Refused(Enum.Parse<CallRefusal>(refusal))), Is.EqualTo(wait));

    [Test]
    public void ARoomShortOfMaterial_SaysWhatAndHowMuch_AndWhetherAnyIsComing()
    {
        var short32 = new ItemAmount(Component, 32_000);
        Assert.That(
            _world.Waits().Of(Alpha, Refused(CallRefusal.CannotCall, missing: short32)),
            Is.EqualTo(new RoomSays(RoomWait.MissingMaterial, short32, HelpComing: false)));

        var job = Task(new Produce(PressComponents, 1), FactoryB);
        Room(FactoryB).Batch = new Batch { Job = job.Id, Kits = 1 };
        Assert.That(
            _world.Waits().Of(Alpha, Refused(CallRefusal.CannotCall, missing: short32)),
            Is.EqualTo(new RoomSays(RoomWait.MissingMaterial, short32, HelpComing: true)));
    }

    [Test]
    public void ARoomWithNothingToDo_SaysWhy()
    {
        var nothing = CallRefusal.NothingToDo;
        var job = Task(new Produce(PressComponents, 1), FactoryA);
        Assert.That(
            (Reads(Alpha, Refused(nothing)), Reads(Room(ReactorA), Refused(nothing)), Reads(Alpha, Refused(nothing, new(null, null, OnlyHeld: true)))),
            Is.EqualTo((RoomWait.NoOrders, RoomWait.NothingNeeded, RoomWait.OrdersHeld)));

        Alpha.Program = Shipped.Catalog.Programs.First(p => !p.TakesOrderedWork).Id;
        Assert.That(Reads(Alpha, Refused(nothing, new(job, null, false))), Is.EqualTo(RoomWait.NoOrderedWorkRule));
    }

    [Test]
    public void GoodsThatCannotGoHome_AreStorageFull_AndOnesThatCan_AreLeaving()
    {
        FillAlphaWithGoodsLeaving();
        Alpha.Wait = RoomWait.GoodsLeaving;
        Assert.That(Readings(), Is.EqualTo((RoomWait.NoOrders, RoomWait.GoodsLeaving, RoomWait.GoodsLeaving)));

        FillStorage();
        Assert.That(Readings(), Is.EqualTo((RoomWait.StorageFull, RoomWait.StorageFull, RoomWait.StorageFull)));

        (RoomWait, RoomWait, RoomWait) Readings() =>
            (Reads(Alpha, Refused(CallRefusal.NothingToDo)), Reads(Alpha, Refused(CallRefusal.CannotCall)), Reads(Alpha, Stood));
    }

    /// <summary>Each fact is added over the ones below it, so each line is read before the lines after it.</summary>
    [Test]
    public void ARoomThatStood_ReadsItsChangeover_ThenItsScrap_ThenItsRun_ThenItsBatch()
    {
        var job = AlphaCallsAKit();
        Assert.That(Reads(Alpha, Stood), Is.EqualTo(RoomWait.WaitingForDelivery), "a batch");

        Alpha.Current = job.Id;
        job.RunActive = true;
        Alpha.Wait = RoomWait.NoPower;
        Assert.That(Reads(Alpha, Stood), Is.EqualTo(RoomWait.NoPower), "a run in hand keeps what the tick said");

        Alpha.PendingScrap = 1;
        Assert.That(Reads(Alpha, Stood), Is.EqualTo(RoomWait.GoodsLeaving), "Scrap waiting");

        Alpha.SwitchOverRemaining = 1;
        Assert.That(Reads(Alpha, Stood), Is.EqualTo(RoomWait.ChangingOver), "a changeover under way");
    }

    [Test]
    public void ABatch_IsStoppedByStorage_OnlyWhenItsKitCannotLoad_AndItsGoodsCannotLeave()
    {
        AlphaCallsAKit();
        GoodsLeaveAlpha(1_000);
        FillStorage();
        Assert.That(Reads(Alpha, Stood), Is.EqualTo(RoomWait.WaitingForDelivery), "goods are stuck, and the kit has room beside them");

        FillAlphaWithGoodsLeaving();
        Assert.That(Reads(Alpha, Stood), Is.EqualTo(RoomWait.StorageFull), "neither can move");

        _state.Vessel.Storages.Single(s => s.Id == _state.Vessel.Hold).Stock.Clear();
        Assert.That(Reads(Alpha, Stood), Is.EqualTo(RoomWait.WaitingForDelivery), "the goods can leave, and make it room");
    }

    /// <summary>What it lacks included. A wait on something else than goods leaving stands, though they cannot.</summary>
    [Test]
    public void AnEmptyRoomThatStood_KeepsWhatItSaid_EvenWhileItsGoodsCannotLeave()
    {
        FillAlphaWithGoodsLeaving();
        FillStorage();
        Alpha.Wait = RoomWait.MissingMaterial;
        Alpha.Missing = new ItemAmount(Component, 4_000);
        Alpha.SomebodyIsMakingIt = true;

        Assert.That(
            _world.Waits().Of(Alpha, Stood),
            Is.EqualTo(new RoomSays(RoomWait.MissingMaterial, new ItemAmount(Component, 4_000), HelpComing: true)));
    }
}
