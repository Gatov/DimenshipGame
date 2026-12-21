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
/// A field trip flown by the programs its bots launched with (mining bot programs spec, Decision 7): what each bay
/// flies, what a launch refuses, that a trip keeps its programs whatever happens to them after, and that a save taken
/// mid-run finishes as one never taken.
/// </summary>
public class LaunchProgramTests
{
    [Test]
    public void ALaunch_WithNoPrograms_FliesTheLaunchProgram_InEveryBay()
    {
        var engine = Builder().Engine();

        Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift, 2)), Is.InstanceOf<CommandAccepted>());

        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Crew.Select(p => p.Id.Value), Is.EqualTo(new[] { "nearest_rock", "nearest_rock" }));
        Assert.That(UntilDelivered(engine), Is.EqualTo(Trip(103)));
        Assert.That(engine.Available(PadHold, MatterMix), Is.EqualTo(8_000_000));
    }

    [Test]
    public void ALaunch_WithAProgramForAnotherType_IsRefused_AndChangesNothing()
    {
        var engine = Builder().Engine();
        var before = WorldSave.Write(engine.Catalog, engine.State);

        var result = engine.Execute(new LaunchExpedition(Pad, Rift, 1, new[] { new ProgramId("basic") }));

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo("'Basic' is no program for an extraction_bot."));
        Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(before));
    }

    [Test]
    public void ALaunch_WithAProgramCountThatIsNotTheCrew_IsRefused()
    {
        var engine = Builder().Engine();

        var result = engine.Execute(new LaunchExpedition(Pad, Rift, 2, new[] { new ProgramId("nearest_rock") }));

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(engine.State.Missions.Missions, Is.Empty);
    }

    [Test]
    public void TwoBotsThatSpreadOut_LandSooner()
    {
        var engine = Builder().Engine();
        var spread = Write(engine, "Spread Out", SpreadOut);

        Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift, 2, new[] { spread, spread })), Is.InstanceOf<CommandAccepted>());

        Assert.That(UntilDelivered(engine), Is.EqualTo(Trip(86)));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AProgramChangedOrDeleted_AfterTheLaunch_ChangesNothingInFlight(bool delete)
    {
        SimulationEngine Launched()
        {
            var engine = Builder().Engine();
            var spread = Write(engine, "Spread Out", SpreadOut);
            Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift, 2, new[] { spread, spread })), Is.InstanceOf<CommandAccepted>());
            return engine;
        }

        var edited = Launched();
        var twin = Launched();
        var program = edited.State.Missions.Missions.Single().Crew[0].Id;
        edited.Advance(SimulationEngine.LaunchPreparationTicks + Transit + 5);
        twin.Advance(SimulationEngine.LaunchPreparationTicks + Transit + 5);

        // Its TARGET rule taken away, or the program gone: the bots away fly what they took.
        Command change = delete ? new DeleteProgram(program) : new ChangeProgram(program, SpreadOut.Take(1).ToList());
        Assert.That(edited.Execute(change), Is.InstanceOf<CommandAccepted>());

        Assert.That(UntilDelivered(edited), Is.EqualTo(UntilDelivered(twin)));
        Assert.That(edited.Available(PadHold, MatterMix), Is.EqualTo(8_000_000));
    }

    [Test]
    public void SetLaunchProgram_ChoosesWhatABayStartsOn()
    {
        var engine = Builder().Engine();
        var spread = Write(engine, "Spread Out", SpreadOut);

        Assert.That(engine.Snapshot.LaunchPrograms[Miner], Is.EqualTo(new ProgramId("nearest_rock")));
        Assert.That(engine.Execute(new SetLaunchProgram(Miner, spread)), Is.InstanceOf<CommandAccepted>());
        Assert.That(engine.Snapshot.LaunchPrograms[Miner], Is.EqualTo(spread));

        engine.Execute(new LaunchExpedition(Pad, Rift, 2));
        Assert.That(engine.State.Missions.Missions.Single().Crew.Select(p => p.Id), Is.EqualTo(new[] { spread, spread }));
    }

    [Test]
    public void DeletingTheLaunchProgram_SendsTheNextBayBackToTheBuiltIn()
    {
        var engine = Builder().Engine();
        var spread = Write(engine, "Spread Out", SpreadOut);
        engine.Execute(new SetLaunchProgram(Miner, spread));

        Assert.That(engine.Execute(new DeleteProgram(spread)), Is.InstanceOf<CommandAccepted>());

        Assert.That(engine.Snapshot.LaunchPrograms[Miner], Is.EqualTo(new ProgramId("nearest_rock")));
    }

    [Test]
    public void SetLaunchProgram_IsRefused_ForTheEvidenceBot_AndForAnItemThatIsNoBot()
    {
        var engine = Shipped.Engine();

        Assert.That(engine.Execute(new SetLaunchProgram(DefaultVessel.EvidenceBot, new ProgramId("nearest_rock"))),
            Is.InstanceOf<CommandRefused>());
        Assert.That(engine.Execute(new SetLaunchProgram(DefaultVessel.MatterMix, new ProgramId("nearest_rock"))),
            Is.InstanceOf<CommandRefused>());
        Assert.That(engine.Snapshot.LaunchPrograms.Keys, Is.EqualTo(new[] { DefaultVessel.ExtractionBot }));
    }

    [Test]
    public void ALaunchToTheEvidenceSite_TakesNoPrograms()
    {
        var engine = Shipped.Engine();

        var result = engine.Execute(new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.NativeDayBehind, 1,
            new[] { new ProgramId("nearest_rock") }));

        Assert.That(result, Is.InstanceOf<CommandRefused>());
    }

    [Test]
    public void AWorld_SavedMidRun_FinishesAsOneNeverSaved()
    {
        var builder = Builder();
        var catalog = builder.Catalog();

        SimulationEngine Launched()
        {
            var engine = builder.Engine();
            Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift, 2)), Is.InstanceOf<CommandAccepted>());

            // Ten ticks into the work, while bay 2 waits at Rock 1 for bay 1.
            engine.Advance(SimulationEngine.LaunchPreparationTicks + Transit + 10);
            return engine;
        }

        var straight = Launched();
        var saved = WorldSave.Read(WorldSave.Write(catalog, Launched().State), catalog, new[] { builder.Scenario() });
        Assert.That(saved.Errors.Select(e => e.ToString()), Is.Empty);
        var resumed = new SimulationEngine(catalog, saved.State!);

        straight.Advance(200);
        resumed.Advance(200);

        Assert.That(resumed.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(WorldSave.Write(catalog, resumed.State), Is.EqualTo(WorldSave.Write(catalog, straight.State)));
    }

    /// <summary>
    /// A launch names the bay each bot flies from, so a craft whose bay 1 was left empty sends its bot from bay 2, and the
    /// run, its report and a save all keep bay 2: the launch screen and the report never number one bot two ways.
    /// </summary>
    [Test]
    public void ALaunch_FromBay2_FliesFromBay2_ThroughASave()
    {
        var builder = Builder();
        var catalog = builder.Catalog();
        var engine = builder.Engine();

        Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift, 1, null, new[] { 2 })), Is.InstanceOf<CommandAccepted>());

        Assert.That(engine.State.Missions.Missions.Single().Bays, Is.EqualTo(new[] { 2 }));
        Assert.That(engine.Snapshot.Missions.Single().Run!.Bays, Is.EqualTo(new[] { 2 }));
        var saved = WorldSave.Read(WorldSave.Write(catalog, engine.State), catalog, new[] { builder.Scenario() });
        Assert.That(saved.Errors.Select(e => e.ToString()), Is.Empty);
        Assert.That(new SimulationEngine(catalog, saved.State!).Snapshot.Missions.Single().Run!.Bays, Is.EqualTo(new[] { 2 }));
    }

    [Test]
    public void ALaunch_NamingNoBays_FillsThemInOrder()
    {
        var engine = Builder().Engine();

        Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift, 2)), Is.InstanceOf<CommandAccepted>());

        Assert.That(engine.State.Missions.Missions.Single().Bays, Is.EqualTo(new[] { 1, 2 }));
        Assert.That(new LaunchExpedition(Pad, Rift, 2), Is.EqualTo(new LaunchExpedition(Pad, Rift, 2, null, new[] { 1, 2 })),
            "naming the bays in order is the launch that names none");
    }

    [TestCase(2, new[] { 1 }, "2 bots go to rift, and 1 bays were named for them.")]
    [TestCase(2, new[] { 2, 1 }, "Bays 2, 1 are not in bay order.")]
    [TestCase(2, new[] { 1, 1 }, "Bays 1, 1 are not in bay order.")]
    [TestCase(1, new[] { 3 }, "'pad' sends bots from bays 1 to 2, not bay 3.")]
    [TestCase(1, new[] { 0 }, "'pad' sends bots from bays 1 to 2, not bay 0.")]
    public void ALaunch_NamingBaysItCannotFly_IsRefused_AndChangesNothing(int bots, int[] bays, string reason)
    {
        var engine = Builder().Engine();
        var before = WorldSave.Write(engine.Catalog, engine.State);

        var result = engine.Execute(new LaunchExpedition(Pad, Rift, bots, null, bays));

        Assert.That(result, Is.InstanceOf<CommandRefused>());
        Assert.That(((CommandRefused)result).Reason, Is.EqualTo(reason));
        Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(before));
    }

    [Test]
    public void ASavedTrip_WhoseBaysAreOutOfOrder_IsDrift()
    {
        var builder = Builder();
        var catalog = builder.Catalog();
        var engine = builder.Engine();
        engine.Execute(new LaunchExpedition(Pad, Rift, 2));
        var written = WorldSave.Write(catalog, engine.State);
        var bays = System.Text.RegularExpressions.Regex.Replace(written, "\"bays\": \\[\\s*1,\\s*2\\s*\\]", "\"bays\": [2, 1]");
        Assert.That(bays, Is.Not.EqualTo(written), "the save writes the bays");

        var result = WorldSave.Read(bays, catalog, new[] { builder.Scenario() });

        Assert.That(result.Errors.Select(e => e.Path), Does.Contain("missions.missions[0].bays"));
    }

    [Test]
    public void ALaunchProgram_NamingALostProgram_IsDrift()
    {
        var builder = Builder();
        var catalog = builder.Catalog();
        var engine = builder.Engine();
        engine.Execute(new SetLaunchProgram(Miner, Write(engine, "Spread Out", SpreadOut)));
        var written = WorldSave.Write(catalog, engine.State).Replace("\"program\": \"user:1\"", "\"program\": \"user:7\"");

        var result = WorldSave.Read(written, catalog, new[] { builder.Scenario() });

        Assert.That(result.Errors.Select(e => e.Path), Does.Contain("launchPrograms[0].program"));
    }
}
