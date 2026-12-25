using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Simulation.FieldVessel;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The program a bot keeps (bots are individuals spec, Decision 3): what a new one starts on, giving one another, that a
/// launch flies what its bots keep, and that no bot is ever left keeping a program that is gone.
/// </summary>
public class BotProgramKeptTests
{
    private static readonly ProgramId NearestRock = new("nearest_rock");
    private static readonly BotId First = new(1);
    private static readonly BotId Second = new(2);

    private static ProgramId? Kept(SimulationEngine engine, BotId bot) => engine.State.Bots.Find(bot)!.Program;

    private static void Accept(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    private static void AssertRefused(SimulationEngine engine, Command command, string reason)
    {
        var before = WorldSave.Write(engine.Catalog, engine.State);
        var result = engine.Execute(command);
        Assert.That((result as CommandRefused)?.Reason, Is.EqualTo(reason));
        Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(before), "a refusal changes nothing");
    }

    [Test]
    public void ANewBot_StartsOnTheProgramSetForNewBotsOfItsKind()
    {
        var engine = BotRosterTests.Vessel(home: 1_000, made: (Miner, 1_000)).Engine();
        var spread = Write(engine, "Spread Out", SpreadOut);
        Accept(engine, new SetNewBotProgram(Miner, spread));

        engine.Advance(20);

        Assert.That(Kept(engine, Second), Is.EqualTo(spread));
    }

    [Test]
    public void SettingTheNewBotsProgram_ChangesNoBotAlreadyAboard()
    {
        var engine = Builder().Engine();

        Accept(engine, new SetNewBotProgram(Miner, Write(engine, "Spread Out", SpreadOut)));

        Assert.That(engine.Snapshot.Bots.Select(b => b.Program), Is.All.EqualTo(NearestRock));
    }

    [Test]
    public void ABotInTheHangar_IsGivenAnotherProgram_AtOnce()
    {
        var engine = Builder().Engine();
        var spread = Write(engine, "Spread Out", SpreadOut);

        Accept(engine, new SetBotProgram(First, spread));

        Assert.That(engine.Snapshot.Bots.Select(b => b.Program), Is.EqualTo(new[] { spread, NearestRock }));
    }

    /// <summary>
    /// The owner, 2026-12-25: a bot that is away keeps what it left with until it is home. It is away from the launch on,
    /// while its craft prepares on the pad too, and its brother in the hangar is not.
    /// </summary>
    [TestCase(1)]
    [TestCase(SimulationEngine.LaunchPreparationTicks + 1)]
    public void ABotThatIsAway_CannotBeGivenAnotherProgram_AndTheRefusalNamesIt(long ticks)
    {
        var engine = Builder().Engine();
        var spread = Write(engine, "Spread Out", SpreadOut);
        Accept(engine, new LaunchExpedition(Pad, Rift, 1));
        engine.Advance(ticks);

        AssertRefused(engine, new SetBotProgram(First, spread), "E4-B3 is not in the hangar.");
        Accept(engine, new SetBotProgram(Second, spread));

        UntilDelivered(engine);
        Accept(engine, new SetBotProgram(First, spread));
    }

    [Test]
    public void ATripUnderWay_FliesTheProgramItLeftWith_AndAProgramGivenAtHome_FliesOnTheNextTrip()
    {
        var engine = Builder().Engine();
        var twin = Builder().Engine();
        var spread = Write(engine, "Spread Out", SpreadOut);
        var own = Write(engine, "Its Own", engine.Catalog.Program(NearestRock)!.Rules);
        Accept(engine, new SetBotProgram(First, own));
        Accept(engine, new LaunchExpedition(Pad, Rift, 1));
        Accept(twin, new LaunchExpedition(Pad, Rift, 1));
        engine.Advance(1);
        twin.Advance(1);

        Accept(engine, new ChangeProgram(own, Array.Empty<ProgramRule>()));

        Assert.That(UntilDelivered(engine), Is.EqualTo(UntilDelivered(twin)), "the trip away is the one that left");
        Accept(engine, new SetBotProgram(First, spread));
        Accept(engine, new LaunchExpedition(Pad, Rift, 1));
        Assert.That(engine.State.Missions.Missions[1].Crew.Single().Id, Is.EqualTo(spread));
    }

    [Test]
    public void ALaunchNamingNoPrograms_FliesEachBotsOwnProgram()
    {
        var engine = Builder().Engine();
        var spread = Write(engine, "Spread Out", SpreadOut);
        Accept(engine, new SetBotProgram(Second, spread));

        Accept(engine, new LaunchExpedition(Pad, Rift, 2));

        Assert.That(engine.State.Missions.Missions.Single().Crew.Select(p => p.Id), Is.EqualTo(new[] { NearestRock, spread }));
    }

    [Test]
    public void AProgramABotKeeps_CannotBeDeleted_AndTheRefusalNamesTheBot()
    {
        var engine = Builder().Engine();
        var spread = Write(engine, "Spread Out", SpreadOut);
        Accept(engine, new SetBotProgram(Second, spread));
        Accept(engine, new SetNewBotProgram(Miner, spread));

        AssertRefused(engine, new DeleteProgram(spread), "'Spread Out' is kept by E8-T0.");
        Assert.That(engine.Snapshot.NewBotPrograms[Miner], Is.EqualTo(spread), "and new bots still start on it");

        // Away as at home: the copy it flies is its trip's, and what it keeps is its own.
        Accept(engine, new LaunchExpedition(Pad, Rift, 2));
        AssertRefused(engine, new DeleteProgram(spread), "'Spread Out' is kept by E8-T0.");
        UntilDelivered(engine);

        Accept(engine, new SetBotProgram(Second, NearestRock));
        Accept(engine, new DeleteProgram(spread));
    }

    [Test]
    public void DeletingTheNewBotsProgram_ClearsThatSetting()
    {
        var engine = Builder().Engine();
        var spread = Write(engine, "Spread Out", SpreadOut);
        Accept(engine, new SetNewBotProgram(Miner, spread));

        Accept(engine, new DeleteProgram(spread));

        Assert.That(engine.State.NewBotPrograms, Is.Empty);
        Assert.That(engine.Snapshot.NewBotPrograms[Miner], Is.EqualTo(NearestRock));
    }

    [Test]
    public void SetBotProgram_IsRefused_ForAnUnknownBot_AProgramForAnotherKind_AndAnUnknownProgram()
    {
        var engine = Builder().Engine();

        AssertRefused(engine, new SetBotProgram(new BotId(9), NearestRock), "There is no bot 9.");
        AssertRefused(engine, new SetBotProgram(First, new ProgramId("basic")), "'Basic' is no program for an extraction_bot.");
        AssertRefused(engine, new SetBotProgram(First, new ProgramId("user:7")), "There is no program 'user:7'.");
    }

    [Test]
    public void ABotOfAKindWithNoPrograms_TakesNone()
    {
        var state = Shipped.State();
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.EvidenceBot, 1);
        var engine = new SimulationEngine(Shipped.Catalog, state);

        AssertRefused(engine, new SetBotProgram(First, NearestRock), "'Nearest Rock' is no program for an Evidence Bot.");
    }

    [Test]
    public void EditingAProgram_ChangesItForEveryBotThatKeepsIt_FromItsNextLaunch()
    {
        var engine = Builder().Engine();
        var spread = Write(engine, "Spread Out", SpreadOut);
        Accept(engine, new SetBotProgram(First, spread));
        Accept(engine, new SetBotProgram(Second, spread));
        Accept(engine, new LaunchExpedition(Pad, Rift, 2));

        var edited = SpreadOut.Take(1).ToList();
        Accept(engine, new ChangeProgram(spread, edited));

        Assert.That(engine.State.Missions.Missions[0].Crew.Select(p => p.Rules.Count), Is.All.EqualTo(2), "the trip away keeps its copies");
        engine.CancelExpedition(engine.State.Missions.Missions[0].Id);
        Accept(engine, new LaunchExpedition(Pad, Rift, 2));
        Assert.That(engine.State.Missions.Missions[1].Crew.Select(p => p.Rules.Count), Is.All.EqualTo(1));
    }
}
