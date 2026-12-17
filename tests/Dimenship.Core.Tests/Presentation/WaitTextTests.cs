using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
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

    private static RoomState Room(RoomWait wait, ItemAmount? missing = null, bool somebody = false, long scrap = 0) =>
        new(Basic, 1, wait, missing, somebody, null) { PendingScrap = scrap };

    private static string Plain(RoomState room) => WaitText.For(room, Shipped.Catalog);

    [TestCase(RoomWait.WaitingForDelivery, "WAITING FOR DELIVERY")]
    [TestCase(RoomWait.StorageFull, "STORAGE FULL")]
    [TestCase(RoomWait.ChangingOver, "CHANGING OVER")]
    [TestCase(RoomWait.OrdersHeld, "ORDERS HELD")]
    [TestCase(RoomWait.NoOrders, "NO ORDERS")]
    [TestCase(RoomWait.NoPower, "NO POWER")]
    [TestCase(RoomWait.GoodsLeaving, "FINISHED GOODS ARE LEAVING")]
    [TestCase(RoomWait.None, "WORKING")]
    public void EachWait_ReadsInThePlayersWords(RoomWait wait, string text)
    {
        Assert.That(Plain(Room(wait)), Is.EqualTo(text));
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

        Assert.That(WaitText.For(snapshot, Shipped.Catalog, DefaultVessel.ReactorA), Is.EqualTo("NEEDS 100 kg HYDROGEN · BEING MADE"),
            "fixture: with room in storage the extractor is making it");
        Assert.That(WaitText.For(WithFullHold(snapshot), Shipped.Catalog, DefaultVessel.ReactorA),
            Is.EqualTo("NEEDS 100 kg HYDROGEN · STORAGE IS FULL"));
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

    // ---- A plan's warnings ----------------------------------------------------------------------

    [Test]
    public void APlanShortOfMinedMaterial_SaysOnlyMiningBringsIt()
    {
        var plan = Plan(new ItemAmount(DefaultVessel.MatterMix, 1_200_000),
            shortages: new[] { new Shortage(DefaultVessel.MatterMix, 1_200_000) });

        Assert.That(WaitText.Warnings(plan, Shipped.Engine().Snapshot, Shipped.Catalog),
            Is.EqualTo(new[] { "NEEDS 1,200 kg MATTER MIX: MINING ONLY" }));
    }

    [Test]
    public void APlanShortOfScrap_SaysNothingAboardMakesIt_NotMiningOnly()
    {
        var plan = Plan(new ItemAmount(Scrap, 80_000), shortages: new[] { new Shortage(Scrap, 80_000) });

        Assert.That(WaitText.Warnings(plan, Shipped.Engine().Snapshot, Shipped.Catalog),
            Is.EqualTo(new[] { "NOTHING ABOARD MAKES SCRAP" }));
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
        // Random play's finding 3: planning leaves hydrogen to the extractor, neither job nor shortage,
        // so a huge order read as covered. The extractor makes 20 kg a minute: 210,000 kg is 175 hours.
        var engine = Shipped.Engine();
        engine.Advance(1);
        var plan = Plan(new ItemAmount(DefaultVessel.Hydrogen, 210_000_000));

        Assert.That(WaitText.Warnings(plan, engine.Snapshot, Shipped.Catalog),
            Is.EqualTo(new[] { "NEEDS 210,000 kg HYDROGEN · ABOUT 175 HOURS TO GATHER" }));

        var small = Plan(new ItemAmount(DefaultVessel.Hydrogen, 100_000));
        Assert.That(WaitText.Warnings(small, engine.Snapshot, Shipped.Catalog),
            Is.EqualTo(new[] { "NEEDS 100 kg HYDROGEN · ABOUT 5 MINUTES TO GATHER" }), "minutes below two hours");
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
            Is.EqualTo(new[] { "NEEDS 1,200 kg HYDROGEN · ABOUT 60 MINUTES TO GATHER" }));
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

    internal static WorldSnapshot WithRooms(WorldSnapshot snapshot, params (ExecutorId Id, RoomState Room)[] rooms) =>
        snapshot with
        {
            Executors = snapshot.Executors
                .Select(e => rooms.FirstOrDefault(r => r.Id == e.Id) is { Room: { } room } ? e with { Room = room } : e)
                .ToList(),
        };

    private static WorldSnapshot WithFullHold(WorldSnapshot snapshot) =>
        snapshot with
        {
            Storages = snapshot.Storages
                .Select(s => s.Id == DefaultVessel.ResourceStorage ? s with { FillPermille = 1_000 } : s)
                .ToList(),
        };

    private static TaskInstanceState Haul(ItemId item, long quantity, StorageId from, StorageId to) =>
        new(new TaskId(9_999), DefaultVessel.FactoryAReturn, new Transfer(item, quantity, from, to), TaskState.Running,
            null, null, 0, MovedQuantity: 0, LoadedQuantity: quantity, 0, 0, null, Priority.Normal, false, null, null);
}
