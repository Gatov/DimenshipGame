using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// <see cref="EngineOrderWorld"/>'s answers that the planner's tests reach only through a fake
/// (<see cref="FakeOrderWorld"/>), read over a real state. <see cref="EngineOrderWorld.CanMine"/>
/// decides whether Basic Metals are planned from Matter Mix or from void dust (kilogram economy spec,
/// Decision 5), so a miner it could not see would send an order the long way round, and one it saw
/// where there is none would plan on Matter Mix no trip will bring. These moved here from the old
/// planner's world view when it was deleted (room programs plan, Task 12).
/// </summary>
public class EngineOrderWorldTests
{
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly ItemId Miner = new("miner");
    private static readonly ItemId Courier = new("courier");
    private static readonly PurposeId Mining = new("mining");
    private static readonly PurposeId Errands = new("errands");
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId FactoryBuffer = new("factory_buffer");
    private static readonly StorageId Hangar = new("hangar");
    private static readonly StorageId PadHold = new("pad_hold");
    private static readonly ExecutorId Factory = new("factory");
    private static readonly ExecutorId Pad = new("pad");
    private static readonly ExecutorId HangarLine = new("factory_hangar");
    private static readonly SchematicId MakeMiner = new("make_miner");
    private static readonly StratumId Rift = new("rift");

    /// <summary>
    /// A factory that makes two bots, fed from a hold of ore, a pad naming the hangar, the factory's
    /// line to it, and two sites: the rift, whose yield takes a miner, and a corridor, which takes a
    /// courier and yields nothing. So a courier is a bot and not a miner.
    /// </summary>
    private static WorldBuilder MiningVessel(ItemAmount[]? hangarStock = null, ItemAmount[]? bufferStock = null) =>
        new WorldBuilder()
            .Item(Ore)
            .Worker(Miner, purpose: Mining)
            .Worker(Courier, purpose: Errands)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100))
            .Storage(FactoryBuffer, StorageArchetype.FullHold, bufferStock ?? Array.Empty<ItemAmount>())
            .Storage(Hangar, StorageArchetype.FullHold, hangarStock ?? Array.Empty<ItemAmount>())
            .Storage(PadHold)
            .Schematic(MakeMiner, new ItemAmount(Miner, 1_000), FacilityType.Factory, inputs: new ItemAmount(Ore, 10))
            .Schematic(new SchematicId("make_courier"), new ItemAmount(Courier, 1_000), FacilityType.Factory,
                inputs: new ItemAmount(Ore, 10))
            .Producer(Factory, FacilityType.Factory, null, storage: FactoryBuffer)
            .Producer(Pad, FacilityType.MissionDock, null, storage: PadHold, craftHold: 1_000, hangar: Hangar)
            .Transport(new ExecutorId("factory_feed"), Hold, FactoryBuffer, throughputPerTick: 1_000)
            .Transport(HangarLine, FactoryBuffer, Hangar, throughputPerTick: 1_000)
            .Stratum(Rift, MissionKind.Mining, Mining, new[] { new ItemAmount(Ore, 1_000) },
                transitTicks: 10, workTicks: 10)
            .Stratum(new StratumId("corridor"), MissionKind.Investigation, Errands,
                Array.Empty<ItemAmount>(), transitTicks: 10, workTicks: 10);

    private static bool CanMine(WorldBuilder world) => Collaborators.Over(world).Orders().CanMine;

    [Test]
    public void CanMine_IsFalse_WithNoMinerAnywhere()
    {
        Assert.That(CanMine(MiningVessel()), Is.False);
    }

    [Test]
    public void CanMine_IsFalse_WithOnlyABotNoYieldingSiteTakes()
    {
        Assert.That(CanMine(MiningVessel(hangarStock: new[] { new ItemAmount(Courier, 1_000) })), Is.False,
            "a courier is a bot, but no site with a yield takes one");
    }

    [Test]
    public void CanMine_IsTrue_WithAMinerInAHangar()
    {
        Assert.That(CanMine(MiningVessel(hangarStock: new[] { new ItemAmount(Miner, 1_000) })), Is.True);
    }

    [Test]
    public void CanMine_IsTrue_WithAMinerInAFactoryBuffer()
    {
        Assert.That(CanMine(MiningVessel(bufferStock: new[] { new ItemAmount(Miner, 1_000) })), Is.True);
    }

    [Test]
    public void CanMine_IsTrue_WithAMinerOnABelt()
    {
        var world = Collaborators.Over(MiningVessel());
        var line = world.State.Vessel.Transports.Single(t => t.Id == HangarLine);
        line.Belt[0] = new BeltSlot { Task = new TaskId(1), Item = Miner, Quantity = 1_000 };

        Assert.That(world.Orders().CanMine, Is.True);
    }

    [Test]
    public void CanMine_IsTrue_WithAMinerAwayOnATripUnderWay_AndFalseOnceTheTripIsOver()
    {
        var world = Collaborators.Over(MiningVessel());
        var mission = new Mission
        {
            Id = new MissionId(1),
            Target = Rift,
            Kind = MissionKind.Mining,
            Dock = Pad,
            DepartedAtTick = 0,
            Destination = PadHold,
            Phase = MissionPhase.Outbound,
        };
        mission.Manifest.Add(new ItemAmount(Miner, 1_000));
        var away = Roster.Put(world.State, world.Catalog, Hangar, world.Catalog.Purpose(Mining)!.BasicSets[0]);
        world.State.Vessel.Storages.Single(s => s.Id == Hangar).Stock.Clear();
        (away.Hangar, away.Mission) = (null, mission.Id);
        world.State.Missions.Missions.Add(mission);

        Assert.That(world.Orders().CanMine, Is.True);

        mission.Phase = MissionPhase.Delivered;
        world.State.Bots.Bots.Remove(away);
        Assert.That(world.Orders().CanMine, Is.False, "a finished trip's manifest is history, not a miner");
    }

    [Test]
    public void CanMine_IsTrue_WithAMinerStillToBeMadeByAnOrder_AndFalseOnceItIsCancelled()
    {
        var builder = MiningVessel();
        var engine = builder.Engine();
        var order = engine.PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(Miner, 1_000))));
        Assert.That(order.Jobs.Select(j => engine.State.Tasks.Task(j)!.Produce.Schematic), Is.EqualTo(new[] { MakeMiner }),
            "fixture: the order makes the miner");

        Assert.That(Collaborators.Over(builder.Catalog(), engine.State).Orders().CanMine, Is.True);

        Assert.That(engine.Execute(new CancelOrder(order.Id)), Is.InstanceOf<CommandAccepted>());
        Assert.That(Collaborators.Over(builder.Catalog(), engine.State).Orders().CanMine, Is.False,
            "a cancelled job with nothing in hand makes no miner");
    }
}
