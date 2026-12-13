using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// Launch holoscreen spec Decision 2: a bot is accepted by a hangar and by the buffer of a facility
/// whose type works it, and nowhere else, and a hangar takes bots only. Refused at <c>Enqueue</c>,
/// as a misplaced workpiece is, and never at the belt head.
/// </summary>
public class BotAcceptanceTests
{
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly ItemId Bot = new("bot");
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId FactoryBuffer = new("factory_buffer");
    private static readonly StorageId ReactorBuffer = new("reactor_buffer");
    private static readonly StorageId Hangar = new("hangar");
    private static readonly StorageId PadHold = new("pad_hold");
    private static readonly ExecutorId Factory = new("factory");
    private static readonly ExecutorId Reactor = new("reactor");
    private static readonly ExecutorId Pad = new("pad");
    private static readonly ExecutorId FactoryReturn = new("factory_return");
    private static readonly ExecutorId HangarToPad = new("hangar_to_pad");
    private static readonly SchematicId MakeBot = new("make_bot");

    /// <summary>
    /// A factory that makes a bot from ore, a reactor that works nothing of the bot's, and a pad
    /// naming the hangar. Every buffer is on the hold-star, the factory has a line to the hangar,
    /// and the hangar a line to the pad.
    /// </summary>
    private static WorldBuilder Vessel(bool botIsBot = true) =>
        new WorldBuilder()
            .Item(Ore)
            .Item(Bot, bot: botIsBot)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100_000))
            .Storage(FactoryBuffer)
            .Storage(ReactorBuffer)
            .Storage(Hangar)
            .Storage(PadHold)
            .Schematic(MakeBot, new ItemAmount(Bot, 1_000), FacilityType.Factory, inputs: new ItemAmount(Ore, 10_000))
            .Producer(Factory, FacilityType.Factory, MakeBot, storage: FactoryBuffer)
            .Producer(Reactor, FacilityType.MatterReactor, null, storage: ReactorBuffer)
            .Producer(Pad, FacilityType.MissionDock, null, storage: PadHold, craftHold: 1_000, hangar: Hangar)
            .Transport(new ExecutorId("feed"), Hold, FactoryBuffer, throughputPerTick: 10_000)
            .Transport(FactoryReturn, FactoryBuffer, Hold, throughputPerTick: 10_000)
            .Transport(new ExecutorId("factory_hangar"), FactoryBuffer, Hangar, throughputPerTick: 10_000)
            .Transport(HangarToPad, Hangar, PadHold, throughputPerTick: 10_000);

    private static TaskScript Move(ItemId item, long quantity, StorageId from, StorageId to) =>
        new(Array.Empty<Condition>(), new Transfer(item, quantity, from, to));

    [Test]
    public void ABot_IsAcceptedByAHangar_AndByTheBufferOfAFacilityTypeThatWorksIt_AndNowhereElse()
    {
        var engine = Vessel().Engine();

        Assert.That(engine.Acceptance.Accepts(Hangar, Bot), Is.True, "the hangar is where a bot waits");
        Assert.That(engine.Acceptance.Accepts(FactoryBuffer, Bot), Is.True, "a factory schematic makes it");
        Assert.That(engine.Acceptance.Accepts(Hold, Bot), Is.False, "the main hold is no hangar");
        Assert.That(engine.Acceptance.Accepts(PadHold, Bot), Is.False, "a pad crews from its hangar, not its hold");
        Assert.That(engine.Acceptance.Accepts(ReactorBuffer, Bot), Is.False, "no reactor schematic works it");
    }

    [Test]
    public void AHangar_TakesBotsOnly()
    {
        var engine = Vessel().Engine();

        Assert.That(engine.Acceptance.Accepts(Hangar, Ore), Is.False);
        Assert.That(engine.Acceptance.IsHangar(Hangar), Is.True);
        Assert.That(engine.Acceptance.IsHangar(PadHold), Is.False);
    }

    [Test]
    public void WithNoBotInTheCatalog_EveryOrdinaryItemIsAcceptedWhereItWas()
    {
        var engine = Vessel(botIsBot: false).Engine();

        foreach (var storage in engine.State.Vessel.Storages)
        {
            foreach (var item in engine.Catalog.Items)
            {
                Assert.That(
                    engine.Acceptance.Accepts(storage.Id, item.Id), Is.EqualTo(storage.Id != Hangar),
                    $"{item.Id} at {storage.Id}");
            }
        }
    }

    [Test]
    public void ATransferOfABotIntoTheMainHold_IsRefusedAtEnqueue_NamingTheHangar()
    {
        var engine = Vessel().Engine();

        var refusal = Assert.Throws<ArgumentException>(
            () => engine.Enqueue(Move(Bot, 1_000, FactoryBuffer, Hold), FactoryReturn));

        Assert.That(refusal!.Message, Does.Contain("hangar"));
    }

    [Test]
    public void ATransferOfABotIntoAPadsHold_IsRefusedAtEnqueue()
    {
        var engine = Vessel().Engine();

        var refusal = Assert.Throws<ArgumentException>(
            () => engine.Enqueue(Move(Bot, 1_000, Hangar, PadHold), HangarToPad));

        Assert.That(refusal!.Message, Does.Contain("hangar"));
    }

    [Test]
    public void AnOrdinaryItemIntoTheHangar_IsRefusedAtEnqueue_WithTheBotSentence()
    {
        var engine = Vessel().Engine();

        var refusal = Assert.Throws<ArgumentException>(
            () => engine.Enqueue(Move(Ore, 1_000, FactoryBuffer, Hangar), new ExecutorId("factory_hangar")));

        Assert.That(refusal!.Message, Does.Contain("hangar"));
    }
}
