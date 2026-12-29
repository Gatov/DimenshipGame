using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The name a bot is given as it is enrolled and keeps (bots are individuals spec, Decision 2), and the one the player gives
/// it instead. What a name may be is <c>BotDesignationTests</c>'; here is who gets which, and that nobody loses theirs.
/// </summary>
public class BotNameTests
{
    private static readonly BotId First = new(1);
    private static readonly BotId Second = new(2);

    private static IReadOnlyList<string> Names(SimulationEngine engine)
    {
        engine.Advance(1);
        return engine.Snapshot.Bots.Select(b => b.Name).ToList();
    }

    private static void Put(SimulationEngine engine, ItemId kind) => Roster.Put(engine.State, engine.Catalog, DefaultVessel.Hangar, kind, 1);

    private static void Rename(SimulationEngine engine, BotId bot, string name)
    {
        var result = engine.Execute(new RenameBot(bot, name));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    private static void Put(SimulationEngine engine, ItemId frame, string? purpose) =>
        Roster.Put(engine.State, engine.Catalog, DefaultVessel.Hangar, purpose is null
            ? BotBuilds.Empty(engine.Catalog, frame)
            : engine.Catalog.Purpose(new PurposeId(purpose))!.BasicSets.Single(s => s.Frame == frame));

    [Test]
    public void AName_TakesTheFramesLetterAndTheFirstToolsPurposes_AndTheFramesAloneWithNoTool()
    {
        var engine = Shipped.StockedEngine();
        Put(engine, DefaultVessel.Hauler, "mining");
        Put(engine, DefaultVessel.Surveyor, "evidence");
        Put(engine, DefaultVessel.Surveyor, "mining");
        Put(engine, DefaultVessel.Hauler, null);

        Assert.That(Names(engine), Is.EqualTo(new[] { "HM-K8", "SE-K8", "SM-K8", "H-K8" }));
    }

    /// <summary>One count for a frame would have its second bot start at B3, and one for a purpose would give two frames' bots one serial.</summary>
    [Test]
    public void EachPairOfLetters_CountsItsOwnBots()
    {
        var engine = Shipped.StockedEngine();
        foreach (var (frame, purpose) in new[]
                 {
                     (DefaultVessel.Hauler, "mining"), (DefaultVessel.Hauler, "evidence"), (DefaultVessel.Hauler, "mining"),
                     (DefaultVessel.Surveyor, "mining"), (DefaultVessel.Hauler, null), (DefaultVessel.Hauler, (string?)null),
                 })
        {
            Put(engine, frame, purpose);
        }

        Assert.That(Names(engine), Is.EqualTo(new[] { "HM-K8", "HE-K8", "HM-B3", "SM-K8", "H-K8", "H-B3" }));
        Assert.That(engine.Snapshot.Bots.Select(b => b.Serial), Is.EqualTo(new long[] { 1, 1, 2, 1, 1, 2 }));
        Assert.That(engine.State.Bots.NextSerial, Is.EquivalentTo(new Dictionary<string, long> { ["HM"] = 2, ["HE"] = 1, ["SM"] = 1, ["H"] = 2 }));
    }

    [Test]
    public void ABotsName_IsKeptAcrossASaveAndALoad()
    {
        var engine = Shipped.StockedEngine();
        Put(engine, DefaultVessel.Hauler);
        Put(engine, DefaultVessel.Hauler);
        Rename(engine, Second, "Kitty");

        var loaded = WorldSave.Read(WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, Shipped.ReadyScenarios);

        Assert.That(loaded.Errors, Is.Empty);
        Assert.That(Names(new SimulationEngine(engine.Catalog, loaded.State!)), Is.EqualTo(new[] { "HM-K8", "Kitty" }));
    }

    [Test]
    public void RenameBot_GivesTheBotThePlayersName_Tidied_EvenWhileItIsAway()
    {
        var engine = FieldVessel.Builder().Engine();
        Launches.Send(engine, FieldVessel.Pad, FieldVessel.Rift);

        Rename(engine, First, "  Kitty  ");

        var bot = engine.Snapshot.Bots[0];
        Assert.That((bot.Name, bot.Hangar, bot.Mission is not null), Is.EqualTo(("Kitty", (StorageId?)null, true)));
    }

    /// <summary>Its own name in other capitals is no other bot's, so the player may mend it.</summary>
    [Test]
    public void RenameBot_TakesTheNameTheBotHas()
    {
        var engine = FieldVessel.Builder().Engine();
        Rename(engine, First, "kitty");
        var before = WorldSave.Write(engine.Catalog, engine.State);

        Rename(engine, First, "kitty");
        Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(before));

        Rename(engine, First, "Kitty");
        Assert.That(engine.Snapshot.Bots[0].Name, Is.EqualTo("Kitty"));
    }

    [TestCase("  ", "A bot's name cannot be empty.")]
    [TestCase("Seventeen letters", "A bot's name is 16 characters at most.")]
    [TestCase("Kitty!", "A bot's name takes letters, digits, spaces and hyphens.")]
    [TestCase(" KITTY", "'Kitty' is another bot's name.")]
    public void RenameBot_IsRefused_ForAnEmptyName_ALongOne_AStrangeCharacter_AndAnotherBotsName(string name, string reason)
    {
        var engine = FieldVessel.Builder().Engine();
        Rename(engine, Second, "Kitty");
        var before = WorldSave.Write(engine.Catalog, engine.State);

        Assert.That((engine.Execute(new RenameBot(First, name)) as CommandRefused)?.Reason, Is.EqualTo(reason));
        Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(before), "a refusal changes nothing");
    }

    [Test]
    public void RenameBot_IsRefused_ForAnUnknownBot() =>
        Assert.That(
            (FieldVessel.Builder().Engine().Execute(new RenameBot(new BotId(9), "Kitty")) as CommandRefused)?.Reason,
            Is.EqualTo("There is no bot 9."));

    [Test]
    public void ANewBot_PassesOverANameThePlayerGaveAnotherBot()
    {
        var engine = Shipped.StockedEngine();
        Put(engine, DefaultVessel.Hauler);
        Rename(engine, First, "hm-b3");

        Put(engine, DefaultVessel.Hauler);

        Assert.That(Names(engine), Is.EqualTo(new[] { "hm-b3", "HM-Q2" }));
    }

    [Test]
    public void ARenamedBot_IsCalledSo_InARefusalAndInATripsReport()
    {
        var engine = FieldVessel.Builder().Engine();
        Rename(engine, First, "Kitty");
        Launches.Send(engine, FieldVessel.Pad, FieldVessel.Rift, 2);

        Assert.That(
            (engine.Execute(new SetBotProgram(First, new ProgramId("nearest_rock"))) as CommandRefused)?.Reason,
            Is.EqualTo("Kitty is not in the hangar."));

        engine.Advance(FieldVessel.Trip(FieldVessel.FirstWorkOfTwo));
        var mission = engine.Snapshot.Missions.Single();
        var crew = CrewNames.Of(mission, engine.Snapshot);
        Assert.That(mission.Run!.Report.Select(note => RunNote.Text(note, crew)), Has.Some.Contains("Kitty AND HM-B3 SPLIT ROCK"));
    }
}
