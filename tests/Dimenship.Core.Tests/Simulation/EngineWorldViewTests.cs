using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// <see cref="EngineWorldView"/> and the <see cref="AmendView"/> decorator over it, on their own.
/// The planner's tests reach the view through an engine; these pin the two rules the view itself
/// owns: an unbuilt executor is invisible, and the hold's supply is free stock only.
/// </summary>
public class EngineWorldViewTests
{
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly ItemId Alloy = WorldBuilder.Alloy;
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId Buffer = new("buffer");
    private static readonly SchematicId Smelt = new("smelt");

    [Test]
    public void AnUnbuiltFacilityOrLine_IsLeftOut_AndAPassiveSourceIsListedFlagged()
    {
        var view = Collaborators.Over(new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold)
            .Storage(Buffer)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor, inputs: new ItemAmount(Ore, 1))
            .Producer(new ExecutorId("built"), FacilityType.MatterReactor, null)
            .Producer(new ExecutorId("unbuilt"), FacilityType.MatterReactor, null, builtAtStart: false)
            .Producer(new ExecutorId("passive"), FacilityType.Extractor, null, commandable: false)
            .Transport(new ExecutorId("line"), Hold, Buffer, 10)
            .Transport(new ExecutorId("unbuilt_line"), Buffer, Hold, 10, builtAtStart: false)).View();

        Assert.That(view.Facilities.Select(f => f.Id.Value), Is.EqualTo(new[] { "built", "passive" }));
        Assert.That(view.Facilities.Single(f => f.Id.Value == "passive").Commandable, Is.False);
        Assert.That(view.TransportLines.Select(l => l.Id.Value), Is.EqualTo(new[] { "line" }));
    }

    [Test]
    public void TheHoldsSupply_IsFreeStock_AndAnAmendViewAddsOnlyItsOwnPlansHolding()
    {
        var world = Collaborators.Over(new WorldBuilder()
            .Item(Ore)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100)));
        var amended = new PlanId(1);
        world.State.Claims.Change(amended, Hold, Ore, 30);
        world.State.Claims.Change(new PlanId(2), Hold, Ore, 20);

        var view = world.View();

        Assert.That(view.InHold(Ore), Is.EqualTo(50));
        Assert.That(new AmendView(view, world.State.Claims, amended).InHold(Ore), Is.EqualTo(80));
    }

    [Test]
    public void AViewAfterACut_ReadsTheCutRunCounts_AndLeavesTheStateAlone()
    {
        // A standing order occupies its facility. Cut to the runs it has started, which is none, it
        // stops occupying it, and that is the load an amend must plan against before it cuts.
        var refinery = new ExecutorId("refinery");
        var world = Collaborators.Over(new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor, inputs: new ItemAmount(Ore, 1))
            .Producer(refinery, FacilityType.MatterReactor, Smelt)
            .Task(Smelt, null, refinery));
        var standing = world.State.Vessel.Facilities.Single().Queue.Single();
        var view = world.View();

        var cut = view.AfterCut(new Dictionary<TaskId, TaskAction> { [standing] = new Produce(Smelt, 0) });

        Assert.That(view.Facilities.Single().Occupied, Is.True);
        Assert.That(cut.Facilities.Single().Occupied, Is.False);
        Assert.That(cut.Facilities.Single().QueuedTicks, Is.Zero);
        Assert.That(world.State.Tasks.Task(standing)!.Produce.Runs, Is.Null, "the view changed the task");
    }

    private static readonly ItemId Miner = new("miner");
    private static readonly ItemId Courier = new("courier");
    private static readonly StorageId FactoryBuffer = new("factory_buffer");
    private static readonly StorageId Hangar = new("hangar");
    private static readonly StorageId PadHold = new("pad_hold");
    private static readonly ExecutorId Factory = new("factory");
    private static readonly ExecutorId Pad = new("pad");
    private static readonly ExecutorId HangarLine = new("factory_hangar");
    private static readonly SchematicId MakeMiner = new("make_miner");
    private static readonly StratumId Rift = new("rift");

    /// <summary>
    /// A factory that makes two bots, a pad naming the hangar, the factory's line to it, and two
    /// sites: the rift, whose yield takes a miner, and a corridor, which takes a courier and yields
    /// nothing. So a courier is a bot and not a miner. <paramref name="hangarStock"/> and
    /// <paramref name="bufferStock"/> open the hangar and the factory's buffer with what they hold.
    /// </summary>
    private static WorldBuilder MiningVessel(
        ItemAmount[]? hangarStock = null, ItemAmount[]? bufferStock = null, bool minerBeingMade = false)
    {
        var builder = new WorldBuilder()
            .Item(Ore)
            .Item(Miner, bot: true)
            .Item(Courier, bot: true)
            .Storage(Hold)
            .Storage(FactoryBuffer, StorageArchetype.FullHold, bufferStock ?? Array.Empty<ItemAmount>())
            .Storage(Hangar, StorageArchetype.FullHold, hangarStock ?? Array.Empty<ItemAmount>())
            .Storage(PadHold)
            .Schematic(MakeMiner, new ItemAmount(Miner, 1_000), FacilityType.Factory, inputs: new ItemAmount(Ore, 10))
            .Schematic(new SchematicId("make_courier"), new ItemAmount(Courier, 1_000), FacilityType.Factory,
                inputs: new ItemAmount(Ore, 10))
            .Producer(Factory, FacilityType.Factory, null, storage: FactoryBuffer)
            .Producer(Pad, FacilityType.MissionDock, null, storage: PadHold, craftHold: 1_000, hangar: Hangar)
            .Transport(HangarLine, FactoryBuffer, Hangar, throughputPerTick: 1_000)
            .Stratum(Rift, MissionKind.Mining, new[] { new ItemAmount(Miner, 1_000) }, new[] { new ItemAmount(Ore, 1_000) },
                transitTicks: 10, workTicks: 10)
            .Stratum(new StratumId("corridor"), MissionKind.Investigation, new[] { new ItemAmount(Courier, 1_000) },
                Array.Empty<ItemAmount>(), transitTicks: 10, workTicks: 10);
        if (minerBeingMade)
        {
            builder.Task(MakeMiner, 1, Factory);
        }

        return builder;
    }

    [Test]
    public void CanMine_IsFalse_WithNoMinerAnywhere()
    {
        Assert.That(Collaborators.Over(MiningVessel()).View().CanMine, Is.False);
    }

    [Test]
    public void CanMine_IsFalse_WithOnlyABotNoYieldingSiteTakes()
    {
        var view = Collaborators.Over(MiningVessel(hangarStock: new[] { new ItemAmount(Courier, 1_000) })).View();

        Assert.That(view.CanMine, Is.False, "a courier is a bot, but no site with a yield takes one");
    }

    [Test]
    public void CanMine_IsTrue_WithAMinerInAHangar()
    {
        var view = Collaborators.Over(MiningVessel(hangarStock: new[] { new ItemAmount(Miner, 1_000) })).View();

        Assert.That(view.CanMine, Is.True);
    }

    [Test]
    public void CanMine_IsTrue_WithAMinerInAFactoryBuffer()
    {
        var view = Collaborators.Over(MiningVessel(bufferStock: new[] { new ItemAmount(Miner, 1_000) })).View();

        Assert.That(view.CanMine, Is.True);
    }

    [Test]
    public void CanMine_IsTrue_WithAMinerOnABelt()
    {
        var world = Collaborators.Over(MiningVessel());
        var line = world.State.Vessel.Transports.Single(t => t.Id == HangarLine);
        line.Belt[0] = new BeltSlot { Task = new TaskId(1), Item = Miner, Quantity = 1_000 };

        Assert.That(world.View().CanMine, Is.True);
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
        world.State.Missions.Missions.Add(mission);

        Assert.That(world.View().CanMine, Is.True);

        mission.Phase = MissionPhase.Delivered;
        Assert.That(world.View().CanMine, Is.False, "a finished trip's manifest is history, not a miner");
    }

    [Test]
    public void CanMine_IsTrue_WithAMinerBeingMade()
    {
        var view = Collaborators.Over(MiningVessel(minerBeingMade: true)).View();

        Assert.That(view.CanMine, Is.True);
    }

    [Test]
    public void CanMine_IsTheInnerViews_ThroughAnAmendView()
    {
        var world = Collaborators.Over(MiningVessel(hangarStock: new[] { new ItemAmount(Miner, 1_000) }));

        Assert.That(new AmendView(world.View(), world.State.Claims, new PlanId(1)).CanMine, Is.True);
    }
}
