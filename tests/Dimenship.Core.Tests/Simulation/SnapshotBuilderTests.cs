using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Orders;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;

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

        engine.Execute(Launches.Of(engine, Pad, Rift));
        var recorded = engine.State.Missions.Missions.Single();
        var preparing = engine.Snapshot.Missions.Single();

        Assert.That(preparing, Is.EqualTo(new MissionState(
            recorded.Id, Rift, Pad, MissionKind.Mining, MissionPhase.Preparing, recorded.DepartedAtTick,
            recorded.ArrivesAtTick, preparing.Manifest, preparing.Bays, PadHold,
            SiteWork.Of(engine.Catalog.Stratum(Rift)!, null), null, preparing.Crew) { Bots = preparing.Bots, Builds = preparing.Builds }));
        Assert.That(preparing.Bots, Is.EqualTo(recorded.Bots).And.Count.EqualTo(1));
        Assert.That(preparing.Builds, Is.EqualTo(recorded.Builds).And.Count.EqualTo(1));
        Assert.That(preparing.Manifest, Is.EqualTo(new[] { new ItemAmount(Bot, 1_000) }));
        Assert.That(preparing.Bays, Is.EqualTo(new[] { 1 }));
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
        engine.Execute(Launches.Of(engine, Pad, Rift));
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

    /// <summary>
    /// The field is unseen until the craft arrives (seeded rock field spec, Decision 9): two worlds that differ in their
    /// seed alone make one launch, and nothing on the snapshot tells them apart at any tick before the work, the seed
    /// itself left out. Were a length, a run, an event or a reserved room to say it, a player could cancel and launch
    /// until the field was a rich one.
    /// </summary>
    [Test]
    public void TwoLaunchesThatDifferOnlyInSeed_LookAlikeUntilArrival()
    {
        var (one, other) = (Launched(seed: 1), Launched(seed: 2));
        Assert.That(one.Snapshot.Missions.Single().FieldSeed, Is.Not.EqualTo(other.Snapshot.Missions.Single().FieldSeed), "fixture");

        for (var tick = 0; tick < SimulationEngine.LaunchPreparationTicks + FieldVessel.Transit; tick++)
        {
            var mission = one.Snapshot.Missions.Single();
            Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Preparing).Or.EqualTo(MissionPhase.Outbound), "fixture");
            Assert.That((mission.Work, mission.Run), Is.EqualTo(((SiteWork?)null, (FieldRun?)null)), $"at tick {tick}");
            Assert.That(Shown(one), Is.EqualTo(Shown(other)), $"at tick {tick}");
            one.Advance(1);
            other.Advance(1);
        }

        Assert.That(one.Snapshot.Missions.Single().Phase, Is.EqualTo(MissionPhase.Working), "the craft is there");
        Assert.That(one.Snapshot.Missions.Single().Run!.Rocks, Is.EqualTo(FieldVessel.Field.Grow(one.Snapshot.Missions.Single().FieldSeed!.Value)));
        Assert.That(one.Snapshot.Missions.Single().Work!.WorkTicks, Is.EqualTo(one.Snapshot.Missions.Single().Run!.WorkTicks));
        Assert.That(Shown(one), Is.Not.EqualTo(Shown(other)), "and each has seen its own field");
    }

    /// <summary>A trip called back never saw its field, and says so for as long as the ledger keeps it.</summary>
    [Test]
    public void ATripCalledBack_NeverShowsItsField()
    {
        var (one, other) = (Launched(seed: 1), Launched(seed: 2));

        foreach (var engine in new[] { one, other })
        {
            engine.Advance(3);
            Assert.That(engine.Execute(new CancelExpedition(engine.Snapshot.Missions.Single().Id)), Is.InstanceOf<CommandAccepted>());
        }

        Assert.That(Shown(one), Is.EqualTo(Shown(other)), "as it is cancelled");
        one.Advance(500);
        other.Advance(500);
        var cancelled = one.Snapshot.Missions.Single();
        Assert.That((cancelled.Phase, cancelled.Work, cancelled.Run), Is.EqualTo((MissionPhase.Cancelled, (SiteWork?)null, (FieldRun?)null)));
        Assert.That(Shown(one), Is.EqualTo(Shown(other)), "and long after");
    }

    /// <summary>A site with nothing to find is known before anyone goes, called back or not: its work is never withheld.</summary>
    [Test]
    public void ATimedSitesWork_IsKnownFromTheLaunch()
    {
        var engine = PadVessel().Engine();
        engine.Execute(Launches.Of(engine, Pad, Rift));
        Assert.That(engine.Snapshot.Missions.Single().Work, Is.EqualTo(SiteWork.Of(engine.Catalog.Stratum(Rift)!, null)));

        engine.Execute(new CancelExpedition(engine.Snapshot.Missions.Single().Id));
        Assert.That(engine.Snapshot.Missions.Single().Work, Is.Not.Null);
    }

    /// <summary>The launch chose the bay and not the field, so it is told while the run is not.</summary>
    [Test]
    public void TheBaysACrewStandsIn_AreKnownFromTheLaunch()
    {
        var engine = FieldVessel.Builder().Engine();
        engine.Execute(Launches.Of(engine, FieldVessel.Pad, FieldVessel.Rift, 1, new[] { 2 }));

        Assert.That(engine.Snapshot.Missions.Single().Run, Is.Null);
        Assert.That(engine.Snapshot.Missions.Single().Bays, Is.EqualTo(new[] { 2 }));
    }

    /// <summary>Two bots just launched to the Rift, in a world of its own seed.</summary>
    private static SimulationEngine Launched(ulong seed)
    {
        var builder = FieldVessel.Builder();
        var catalog = builder.Catalog();
        var engine = new SimulationEngine(catalog, ScenarioSeeder.Seed(catalog, builder.Scenario(), seed));
        Assert.That(engine.Execute(Launches.Of(engine, FieldVessel.Pad, FieldVessel.Rift, 2)), Is.InstanceOf<CommandAccepted>());
        return engine;
    }

    /// <summary>
    /// Everything the snapshot shows, as text, the missions' seeds left out. Read by reflection and not member by member,
    /// so a reading added to the snapshot later is compared without anyone remembering to.
    /// </summary>
    private static string Shown(SimulationEngine engine)
    {
        var text = new System.Text.StringBuilder();
        Write(engine.Snapshot);
        return text.ToString();

        void Write(object? value)
        {
            switch (value)
            {
                case null:
                    text.Append("null");
                    break;
                case string or bool or Enum or IFormattable:
                    text.Append(value);
                    break;
                case System.Collections.IEnumerable list:
                    text.Append('[');
                    foreach (var entry in list)
                    {
                        Write(entry);
                        text.Append(", ");
                    }

                    text.Append(']');
                    break;
                default:
                    text.Append(value.GetType().Name).Append('{');
                    foreach (var member in value.GetType().GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                                 .Where(p => p.GetIndexParameters().Length == 0
                                     && !(value is MissionState && p.Name == nameof(MissionState.FieldSeed))))
                    {
                        text.Append(member.Name).Append('=');
                        Write(member.GetValue(value));
                        text.Append(", ");
                    }

                    text.Append('}').AppendLine();
                    break;
            }
        }
    }

    /// <summary>What each task was handed and what it lacks, in the order they were served, and nothing for one that has it all or got none.</summary>
    [Test]
    public void TheSnapshot_SaysWhatEachTaskHolds_AndLacks()
    {
        var engine = OrderEngine.WithFactoryBeta(new ItemAmount(BasicMetals, 100_000));
        OrderEngine.Program(engine, FactoryB, OrderEngine.Run(engine, FactoryA, "Nothing"));
        var first = OrderEngine.Order(engine, Component, 16_000, PressComponents, FactoryA);
        var second = OrderEngine.Order(engine, Component, 16_000, PressComponents, FactoryB);

        Assert.That(engine.Snapshot.Booked, Is.EqualTo(new[]
        {
            new BookedReading(BasicMetals, 80_000, FactoryA, PressComponents, first.Id),
            new BookedReading(BasicMetals, 20_000, FactoryB, PressComponents, second.Id),
        }));
        Assert.That(engine.Snapshot.Lacked, Is.EqualTo(new[] { new LackedReading(BasicMetals, 60_000, FactoryB, PressComponents, second.Id) }));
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
