using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// <see cref="SnapshotBuilder"/> on its own. It is handed the catalog, the state and the other
/// collaborators, and the one figure the state does not carry, each item's change over the last
/// tick, as an argument, beside the engine's reading of orders sending goods to a slot, none here.
/// These pin that it needs nothing more.
/// </summary>
public class SnapshotBuilderTests
{
    private static readonly IReadOnlyDictionary<ExecutorId, RoomReading> NoRooms = new Dictionary<ExecutorId, RoomReading>();

    private static readonly IReadOnlyDictionary<ExecutorId, HelpReading> NoHelp = new Dictionary<ExecutorId, HelpReading>();

    private static readonly IReadOnlyDictionary<OrderId, (bool Delivering, HelpReading? Help)> NoDeliveries =
        new Dictionary<OrderId, (bool, HelpReading?)>();

    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId Annex = new("annex");
    private static readonly ItemId Bot = new("bot");
    private static readonly StorageId PadHold = new("pad_hold");
    private static readonly StorageId PadHangar = new("hangar");
    private static readonly ExecutorId Pad = new("pad");
    private static readonly StratumId Rift = new("rift");

    private static WorldBuilder Vessel() =>
        new WorldBuilder()
            .Item(Ore, holdCapacity: 1_000)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100))
            .Storage(Annex, StorageArchetype.FullHold / 2);

    [Test]
    public void TheNetRate_IsTheFigureItIsHanded_AndTheAmountIsTheStatesAsItIsNow()
    {
        var world = Collaborators.Over(Vessel());
        var builder = world.Snapshots();

        var before = builder.Build(new Dictionary<ItemId, long> { [Ore] = 7 }, NoDeliveries, NoRooms, NoHelp);
        world.Storage.Deposit(Annex, Ore, 50);
        var after = builder.Build(new Dictionary<ItemId, long> { [Ore] = 0 }, NoDeliveries, NoRooms, NoHelp);

        Assert.That(before.Resources.Single().Amount, Is.EqualTo(100));
        Assert.That(before.Resources.Single().NetRatePerTick, Is.EqualTo(7));
        Assert.That(after.Resources.Single().Amount, Is.EqualTo(150));
        Assert.That(after.Storages.Single(s => s.Id == Annex).FillPermille, Is.EqualTo(100));
    }

    /// <summary>
    /// An id outlives what it names: a selection, an event or a saved view. A lookup that threw would crash the
    /// shell on the frame that found out, so each answers null, and a line is never answered as a facility
    /// although the two share an id type.
    /// </summary>
    [Test]
    public void ALookup_AnswersTheOneWithThatId_AndNullForOneTheSnapshotDoesNotCarry()
    {
        var snapshot = Content.Shipped.Engine().Snapshot;

        Assert.Multiple(() =>
        {
            Assert.That(snapshot.Executors.Select(e => snapshot.Executor(e.Id)), Is.EqualTo(snapshot.Executors));
            Assert.That(snapshot.Storages.Select(s => snapshot.Storage(s.Id)), Is.EqualTo(snapshot.Storages));
            Assert.That(snapshot.Transports.Select(t => snapshot.Transport(t.Id)), Is.EqualTo(snapshot.Transports));
            Assert.That(snapshot.Transports.Select(t => snapshot.Executor(t.Id)), Is.All.Null, "a line is no facility");

            Assert.That(snapshot.Executor(new ExecutorId("gone")), Is.Null);
            Assert.That(snapshot.Storage(new StorageId("gone")), Is.Null);
            Assert.That(snapshot.Transport(new ExecutorId("gone")), Is.Null);
            Assert.That(snapshot.Order(new OrderId(999)), Is.Null);
            Assert.That(snapshot.LabelOf(new ExecutorId("gone")), Is.EqualTo("gone"));
        });
    }

    [Test]
    public void AnItemsCapacity_IsSummedOverEveryStorage_ThroughEachStoragesArchetype()
    {
        var snapshot = Collaborators.Over(Vessel()).Snapshots().Build(new Dictionary<ItemId, long> { [Ore] = 0 }, NoDeliveries, NoRooms, NoHelp);

        Assert.That(snapshot.Resources.Single().Capacity, Is.EqualTo(1_500));
    }
    [Test]
    public void TheSnapshot_ListsEveryMission_InLedgerOrder_WithItsPhase()
    {
        var engine = PadVessel().Engine();
        Assert.That(engine.Snapshot.Missions, Is.Empty);

        engine.Execute(new LaunchExpedition(Pad, Rift));
        var recorded = engine.State.Missions.Missions.Single();
        var preparing = engine.Snapshot.Missions.Single();

        Assert.That(preparing, Is.EqualTo(new MissionState(
            recorded.Id, Rift, Pad, MissionKind.Mining, MissionPhase.Preparing, recorded.DepartedAtTick,
            recorded.ArrivesAtTick, preparing.Manifest, PadHold,
            SiteWork.Of(engine.Catalog.Stratum(Rift)!, null, 1), null, preparing.Crew)));
        Assert.That(preparing.Manifest, Is.EqualTo(new[] { new ItemAmount(Bot, 1_000) }));
        Assert.That(preparing.Crew, Is.Empty, "a site whose bots run no program flies no crew programs");

        engine.Advance(SimulationEngine.LaunchPreparationTicks + 4);

        Assert.That(engine.Snapshot.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered),
            "a delivered mission stays on the snapshot, which is how the shell reads it came home");
        Assert.That(preparing.Phase, Is.EqualTo(MissionPhase.Preparing), "a snapshot is never mutated");
    }

    [Test]
    public void AMissionsPhaseEnd_IsItsArrivalTick_WhileTimed_AndNullOnceDelivered()
    {
        var engine = PadVessel().Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift));
        var recorded = engine.State.Missions.Missions.Single();
        var seen = new List<MissionPhase>();

        while (recorded.Phase != MissionPhase.Delivered)
        {
            var shown = engine.Snapshot.Missions.Single();
            Assert.That(shown.PhaseEndsAtTick, Is.EqualTo(recorded.ArrivesAtTick), $"{shown.Phase}");
            if (!seen.Contains(shown.Phase))
            {
                seen.Add(shown.Phase);
            }

            engine.Advance(1);
        }

        Assert.That(seen, Is.EqualTo(new[]
        {
            MissionPhase.Preparing, MissionPhase.Outbound, MissionPhase.Working, MissionPhase.Inbound,
        }));
        Assert.That(engine.Snapshot.Missions.Single().PhaseEndsAtTick, Is.Null, "a finished mission has no phase to end");
    }

    [Test]
    public void TheSnapshot_NamesEachPadsHangar_AndNoOtherFacilitysOne()
    {
        var snapshot = Content.Shipped.Engine().Snapshot;

        var docks = new[] { Content.DefaultVessel.DockA, Content.DefaultVessel.DockB };
        Assert.That(
            snapshot.Executors.Where(e => docks.Contains(e.Id)).Select(e => e.Hangar),
            Is.EqualTo(new StorageId?[] { Content.DefaultVessel.Hangar, Content.DefaultVessel.Hangar }));
        Assert.That(
            snapshot.Executors.Where(e => !docks.Contains(e.Id)).Select(e => e.Hangar),
            Is.All.Null);
    }

    /// <summary>The ordinary vessel with a built pad, one bot on it, and a site one tick out and two at work.</summary>
    /// <summary>A pad crewed from a hangar holding one bot, the only place a launch takes one from.</summary>
    private static WorldBuilder PadVessel() =>
        Vessel()
            .Item(Bot, holdCapacity: 1_000_000, bot: true)
            .Storage(PadHold)
            .Storage(PadHangar, StorageArchetype.FullHold, new ItemAmount(Bot, 1_000))
            .Producer(Pad, FacilityType.MissionDock, null, storage: PadHold, hangar: PadHangar)
            .Stratum(Rift, MissionKind.Mining, new[] { new ItemAmount(Bot, 1_000) },
                new[] { new ItemAmount(Ore, 5) }, transitTicks: 1, workTicks: 2);
}
