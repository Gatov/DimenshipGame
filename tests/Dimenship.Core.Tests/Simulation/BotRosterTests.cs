using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The roster of bots (bots are individuals spec, Decision 1): a bot is enrolled when a whole one stands in a hangar, a
/// launch and its landing move the roster with the stock, and the two never disagree. The vessel is a pad with two bays, a
/// hangar, and a dock whose buffer sends bots up a line at half a bot a tick, as the shipped Hangar Line does.
/// </summary>
public class BotRosterTests
{
    private static readonly ItemId Miner = FieldVessel.Miner;
    private static readonly ItemId Watcher = new("watcher");
    private static readonly StorageId Hangar = FieldVessel.Hangar;
    private static readonly StorageId Works = new("works");
    private static readonly StorageId Annex = new("annex");
    private static readonly StratumId Archive = new("archive");
    private static readonly ProgramId Nearest = new("nearest_rock");

    /// <summary>
    /// <see cref="FieldVessel"/> with <paramref name="home"/> miners in the hangar, and the bots of <paramref name="made"/>
    /// standing in the works, each kind on a line of its own to the hangar.
    /// </summary>
    internal static WorldBuilder Vessel(long home = 0, long throughput = 500, params (ItemId Kind, long Amount)[] made)
    {
        var builder = FieldVessel.Builder(home)
            .Worker(Watcher)
            .Storage(Works, StorageArchetype.FullHold, made.Select(m => new ItemAmount(m.Kind, m.Amount)).ToArray())
            // Not a room: a room would send the bots home itself, and the hauls here are the scenario's.
            .Producer(new ExecutorId("factory"), FacilityType.Factory, null, storage: Works, commandable: false)
            .Stratum(Archive, MissionKind.Investigation, WorldBuilder.Work, Array.Empty<ItemAmount>(), 20, 30);
        foreach (var (kind, amount) in made)
        {
            var line = new ExecutorId($"{kind.Value}_line");
            builder.Transport(line, Works, Hangar, throughput, lengthTicks: 3).Transfer(kind, amount, Works, Hangar, line);
        }

        return builder;
    }

    private static IEnumerable<(string Kind, long Serial)> Named(SimulationEngine engine) =>
        engine.State.Bots.Bots.Select(b => (b.Kind.Value, b.Serial));

    private static void AdvanceUntil(SimulationEngine engine, Func<bool> done)
    {
        for (var i = 0; i < 500; i++)
        {
            if (done())
            {
                return;
            }

            engine.Advance(1);
        }

        Assert.Fail("it never happened");
    }

    [Test]
    public void ABotReachingTheHangar_IsEnrolled_WithASerialAndTheKindsProgram()
    {
        var engine = Vessel(made: (Miner, 1_000)).Engine();
        Assert.That(engine.State.Bots.Bots, Is.Empty, "in the works a bot is unnamed stock");

        AdvanceUntil(engine, () => engine.Available(Hangar, Miner) == 1_000);

        var bot = engine.State.Bots.Bots.Single();
        Assert.Multiple(() =>
        {
            Assert.That(bot.Kind, Is.EqualTo(Miner));
            Assert.That(bot.Serial, Is.EqualTo(1));
            Assert.That(bot.Hangar, Is.EqualTo(Hangar));
            Assert.That(bot.Mission, Is.Null);
            Assert.That(bot.Program, Is.EqualTo(Nearest));
        });
    }

    [Test]
    public void HalfABotOnTheLine_IsNotEnrolled_UntilItIsWhole()
    {
        var engine = Vessel(made: (Miner, 1_000)).Engine();

        AdvanceUntil(engine, () => engine.Available(Hangar, Miner) == 500);
        Assert.That(engine.State.Bots.Bots, Is.Empty, "half a bot stands there");

        engine.Advance(1);
        Assert.That(engine.Available(Hangar, Miner), Is.EqualTo(1_000), "fixture");
        Assert.That(engine.State.Bots.Bots, Has.Count.EqualTo(1), "enrolled the tick it is whole");
    }

    [Test]
    public void TwoBotsReachingTheHangarOnOneTick_GetTwoSerials()
    {
        // Two miners aboard one slot, and a watcher on a line of its own beside them: the miners are the catalog's first bot.
        var engine = Vessel(throughput: 2_000, made: new[] { (Miner, 2_000L), (Watcher, 1_000L) }).Engine();

        AdvanceUntil(engine, () => engine.Available(Hangar, Miner) > 0);

        Assert.That(engine.Available(Hangar, Miner), Is.EqualTo(2_000), "fixture: both on one tick");
        Assert.That(Named(engine), Is.EqualTo(new[] { ("hauler", 1L), ("hauler", 2L), ("watcher", 1L) }));
        Assert.That(engine.State.Bots.Bots.Select(b => b.Id.Value), Is.EqualTo(new[] { 1L, 2L, 3L }));
    }

    [Test]
    public void AWorldSeededWithBotsInAHangar_HasItsRoster_BeforeAnyTick()
    {
        var engine = Vessel(home: 2_500).Engine();

        Assert.That(Named(engine), Is.EqualTo(new[] { ("hauler", 1L), ("hauler", 2L) }), "the half is no bot yet");
        Assert.That(engine.State.Bots.Bots.Select(b => b.Program), Is.All.EqualTo(Nearest));
        Assert.That(engine.Snapshot.RecentEvents, Is.Empty, "they were always aboard");
    }

    /// <summary>A frame in the hangar that no order made is a fault, and is not named as a bot with no fittings, which would hide it.</summary>
    [Test]
    public void AUnitNobodyIsOwed_StopsTheTickThatFindsIt()
    {
        var engine = Vessel().Engine();
        engine.State.Vessel.Storages.Single(s => s.Id == Hangar).Stock.Add(new StoredItem(Miner, 1_000));

        Assert.That(() => engine.Advance(1), Throws.InvalidOperationException.With.Message.Contains("that no order made"));
        Assert.That(engine.State.Bots.Bots, Is.Empty);
    }

    [Test]
    public void TwoHangars_EnrolInTheVesselsOrder()
    {
        var engine = Vessel(home: 1_000)
            .Storage(new StorageId("pad_b_hold"))
            .Storage(Annex, StorageArchetype.FullHold, new ItemAmount(Miner, 1_000))
            .Producer(new ExecutorId("pad_b"), FacilityType.MissionDock, null, storage: new StorageId("pad_b_hold"), hangar: Annex)
            .Engine();

        Assert.That(engine.State.Bots.Bots.Select(b => (b.Serial, b.Hangar)), Is.EqualTo(new (long, StorageId?)[] { (1, Hangar), (2, Annex) }));
    }

    [Test]
    public void ALaunch_TakesTheFirstFreeBotsOfTheKind_InRosterOrder_AndTheMissionNamesThem()
    {
        var engine = Vessel(home: 3_000).Engine();
        Launches.Send(engine, FieldVessel.Pad, FieldVessel.Rift, 2);

        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Bots.Select(b => b.Value), Is.EqualTo(new[] { 1L, 2L }));
        Assert.That(
            engine.State.Bots.Bots.Select(b => (b.Serial, b.Hangar, b.Mission)),
            Is.EqualTo(new (long, StorageId?, MissionId?)[] { (1, null, mission.Id), (2, null, mission.Id), (3, Hangar, null) }));
        Assert.That(engine.Snapshot.Missions.Single().Bots, Is.EqualTo(mission.Bots));
        Roster.AssertHolds(engine);
    }

    [Test]
    public void ALanding_BringsTheSameBotsHome()
    {
        var engine = Vessel(home: 2_000).Engine();
        Launches.Send(engine, FieldVessel.Pad, FieldVessel.Rift, 2);
        FieldVessel.UntilDelivered(engine);

        Assert.That(engine.State.Bots.Bots.Select(b => (b.Serial, b.Hangar, b.Mission)),
            Is.EqualTo(new (long, StorageId?, MissionId?)[] { (1, Hangar, null), (2, Hangar, null) }));
        Assert.That(engine.State.Missions.Missions.Single().Bots, Has.Count.EqualTo(2), "a finished trip still says who flew");
        Assert.That(engine.State.Bots.NextBotId, Is.EqualTo(2), "nobody was enrolled twice");
        Roster.AssertHolds(engine);
    }

    [Test]
    public void ACancelWhilePreparing_PutsTheSameBotsBack_WithTheirNamesAndPrograms()
    {
        var engine = Vessel(home: 2_000).Engine();
        var before = engine.Snapshot.Bots;
        var mission = Launches.Send(engine, FieldVessel.Pad, FieldVessel.Rift, 1);
        engine.Advance(3);

        engine.CancelExpedition(mission);
        engine.Advance(1);

        Assert.That(engine.Snapshot.Bots, Is.EqualTo(before));
        Roster.AssertHolds(engine);
    }

    [Test]
    public void AfterEveryTick_TheRostersBotsInAHangar_AreTheWholeBotsOfItsStock()
    {
        // Two miners and a watcher come up the line while the miner at home flies, is called back and flies again.
        var engine = Vessel(home: 1_000, made: new[] { (Miner, 2_000L), (Watcher, 1_000L) }).Engine();
        for (var tick = 0; tick < 700; tick++)
        {
            switch (tick)
            {
                case 1:
                    Launches.Send(engine, FieldVessel.Pad, FieldVessel.Rift, 1);
                    break;
                case 4:
                    engine.CancelExpedition(engine.State.Missions.Missions[^1].Id);
                    break;
                case 5:
                    Launches.Send(engine, FieldVessel.Pad, FieldVessel.Rift, 1);
                    break;
                case 400:
                    Assert.That(engine.State.Missions.Missions[^1].Phase, Is.EqualTo(MissionPhase.Delivered), "fixture");
                    Launches.Send(engine, FieldVessel.Pad, Archive, 1);
                    break;
            }

            Roster.AssertHolds(engine);
            engine.Advance(1);
        }

        Assert.That(Named(engine), Is.EquivalentTo(new[] { ("hauler", 1L), ("hauler", 2L), ("hauler", 3L), ("watcher", 1L) }));
    }

    [Test]
    public void AKindNoProgramIsFor_IsEnrolled_KeepingNone()
    {
        var engine = Vessel(made: (Watcher, 1_000)).Engine();
        AdvanceUntil(engine, () => engine.State.Bots.Bots.Count > 0);

        var reading = engine.Snapshot.Bots.Single();
        Assert.That(reading.Program, Is.Null);
        Assert.That(reading.Name, Is.EqualTo("WW-K8"));
    }

    [Test]
    public void AnEnrolment_IsAnEvent_NamingTheBot()
    {
        var engine = Vessel(made: (Miner, 1_000)).Engine();
        AdvanceUntil(engine, () => engine.State.Bots.Bots.Count > 0);
        engine.Advance(5);

        var enrolled = engine.Snapshot.RecentEvents.Single(e => e.Code == EventCode.BotEnrolled);
        Assert.That(enrolled.Category, Is.EqualTo(EventCategory.Logistics));
        Assert.That(enrolled.Subject, Is.EqualTo("1"), "the bot's id: the player may rename it");
        Assert.That(Enum.GetValues<EventCode>()[^4..],
            Is.EqualTo(new[] { EventCode.BotEnrolled, EventCode.ExpeditionLost, EventCode.SiteFound, EventCode.LocationObsolete }), "appended, never inserted");
    }

    [Test]
    public void TheSnapshot_ListsTheBots_InRosterOrder_ByName()
    {
        var engine = Vessel(home: 2_000).Engine();
        Launches.Send(engine, FieldVessel.Pad, FieldVessel.Rift, 1);

        Assert.That(engine.Snapshot.Bots, Is.EqualTo(new[]
        {
            new BotState(new BotId(1), FieldVessel.MinerBuild, 1, "HM-K8", Nearest, null, engine.State.Missions.Missions.Single().Id, FieldVessel.Mining),
            new BotState(new BotId(2), FieldVessel.MinerBuild, 2, "HM-B3", Nearest, Hangar, null, FieldVessel.Mining),
        }));
    }
}
