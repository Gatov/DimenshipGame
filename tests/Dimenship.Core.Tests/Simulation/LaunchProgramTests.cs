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
/// flies, what a launch refuses, and that a trip keeps its programs whatever happens to them after. A trip saved mid-run is
/// <see cref="FieldSeedTests"/>'s.
/// </summary>
public class LaunchProgramTests
{
    [Test]
    public void ALaunch_WithNoPrograms_FliesWhatItsBotsKeep_InEveryBay()
    {
        var engine = Builder().Engine();

        Assert.That(engine.Execute(Launches.Of(engine, Pad, Rift, 2)), Is.InstanceOf<CommandAccepted>());

        var mission = engine.State.Missions.Missions.Single();
        Assert.That(mission.Crew.Select(p => p.Id.Value), Is.EqualTo(new[] { "nearest_rock", "nearest_rock" }));
        Assert.That(UntilDelivered(engine), Is.EqualTo(Trip(FirstWorkOfTwo)));
        Assert.That(engine.Available(PadHold, MatterMix), Is.EqualTo(8_000_000));
    }


    [Test]
    public void TwoBotsThatSpreadOut_LandSooner()
    {
        var engine = Builder().Engine();
        Roster.Keep(engine, Write(engine, "Spread Out", SpreadOut));

        Assert.That(engine.Execute(Launches.Of(engine, Pad, Rift, 2)), Is.InstanceOf<CommandAccepted>());

        Assert.That(UntilDelivered(engine), Is.EqualTo(Trip(FirstWorkSpreadOut)));
    }

    /// <summary>
    /// Changed is all it can be: the bots that fly a program keep it until they are home, so it cannot be deleted under them
    /// (<see cref="BotProgramKeptTests"/>).
    /// </summary>
    [Test]
    public void AProgramChanged_AfterTheLaunch_ChangesNothingInFlight()
    {
        SimulationEngine Launched()
        {
            var engine = Builder().Engine();
            Roster.Keep(engine, Write(engine, "Spread Out", SpreadOut));
            Assert.That(engine.Execute(Launches.Of(engine, Pad, Rift, 2)), Is.InstanceOf<CommandAccepted>());
            return engine;
        }

        var edited = Launched();
        var twin = Launched();
        var program = edited.State.Missions.Missions.Single().Crew[0].Id;
        edited.Advance(SimulationEngine.LaunchPreparationTicks + Transit + 5);
        twin.Advance(SimulationEngine.LaunchPreparationTicks + Transit + 5);

        // Its Find rule taken away: the bots away fly what they took.
        Assert.That(edited.Execute(new ChangeProgram(program, SpreadOut.Take(1).ToList())), Is.InstanceOf<CommandAccepted>());

        Assert.That(UntilDelivered(edited), Is.EqualTo(UntilDelivered(twin)));
        Assert.That(edited.Available(PadHold, MatterMix), Is.EqualTo(8_000_000));
    }


    [Test]
    public void SetNewBotProgram_IsRefused_ForAPurposeWithNoPrograms_AnUnknownOne_AndAProgramForAFacility()
    {
        var engine = Shipped.Engine();

        string? Refusal(string purpose, string program) =>
            (engine.Execute(new SetNewBotProgram(new PurposeId(purpose), new ProgramId(program))) as CommandRefused)?.Reason;

        Assert.That(Refusal("evidence", "nearest_rock"), Is.EqualTo("No program is for story missions."));
        Assert.That(Refusal("hauler", "nearest_rock"), Is.EqualTo("There is no purpose 'hauler'."), "a frame is no purpose");
        Assert.That(Refusal("mining", "basic"), Is.EqualTo("'Basic' is no program for mining rocks."));
        Assert.That(engine.Snapshot.NewBotPrograms.Keys, Is.EqualTo(new[] { Mining, new PurposeId("combat") }));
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

        Assert.That(engine.Execute(Launches.Of(engine, Pad, Rift, 1, new[] { 2 })), Is.InstanceOf<CommandAccepted>());

        Assert.That(engine.State.Missions.Missions.Single().Bays, Is.EqualTo(new[] { 2 }));
        var saved = WorldSave.Read(WorldSave.Write(catalog, engine.State), catalog, new[] { builder.Scenario() });
        Assert.That(saved.Errors.Select(e => e.ToString()), Is.Empty);
        foreach (var flown in new[] { engine, new SimulationEngine(catalog, saved.State!) })
        {
            Assert.That(flown.Snapshot.Missions.Single().Bays, Is.EqualTo(new[] { 2 }));
            UntilDelivered(flown);
            Assert.That(flown.Snapshot.Missions.Single().Run!.Bays, Is.EqualTo(new[] { 2 }));
        }
    }

    [Test]
    public void ALaunch_NamingNoBays_FillsThemInOrder()
    {
        var engine = Builder().Engine();

        Assert.That(engine.Execute(Launches.Of(engine, Pad, Rift, 2)), Is.InstanceOf<CommandAccepted>());

        Assert.That(engine.State.Missions.Missions.Single().Bays, Is.EqualTo(new[] { 1, 2 }));
        var bots = new[] { new BotId(1), new BotId(2) };
        var launch = new LaunchExpedition(Pad, Rift, bots);
        Assert.That(launch, Is.EqualTo(new LaunchExpedition(Pad, Rift, bots.ToList(), new[] { 1, 2 })),
            "naming the bays in order is the launch that names none");
        Assert.That(launch.GetHashCode(), Is.EqualTo(new LaunchExpedition(Pad, Rift, bots.ToList(), new[] { 1, 2 }).GetHashCode()));
        Assert.That(launch, Is.Not.EqualTo(new LaunchExpedition(Pad, Rift, new[] { bots[1], bots[0] })), "who sits in which bay is part of it");
        Assert.That(launch.ToString(), Does.Contain("Bots = [1, 2], Bays = [1, 2]"));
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

        var result = engine.Execute(Launches.Of(engine, Pad, Rift, bots, bays));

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
        engine.Execute(Launches.Of(engine, Pad, Rift, 2));
        var written = WorldSave.Write(catalog, engine.State);
        var bays = System.Text.RegularExpressions.Regex.Replace(written, "\"bays\": \\[\\s*1,\\s*2\\s*\\]", "\"bays\": [2, 1]");
        Assert.That(bays, Is.Not.EqualTo(written), "the save writes the bays");

        var result = WorldSave.Read(bays, catalog, new[] { builder.Scenario() });

        Assert.That(result.Errors.Select(e => e.Path), Does.Contain("missions.missions[0].bays"));
    }

    [Test]
    public void ANewBotProgram_NamingALostProgram_IsDrift()
    {
        var builder = Builder();
        var catalog = builder.Catalog();
        var engine = builder.Engine();
        engine.Execute(new SetNewBotProgram(Mining, Write(engine, "Spread Out", SpreadOut)));
        var written = WorldSave.Write(catalog, engine.State).Replace("\"program\": \"user:1\"", "\"program\": \"user:7\"");

        var result = WorldSave.Read(written, catalog, new[] { builder.Scenario() });

        Assert.That(result.Errors.Select(e => e.Path), Does.Contain("newBotPrograms[0].program"));
    }

    [Test]
    public void ANewBotProgram_ForAPurposeTheCatalogLost_IsDrift()
    {
        var builder = Builder();
        var catalog = builder.Catalog();
        var engine = builder.Engine();
        engine.Execute(new SetNewBotProgram(Mining, Write(engine, "Spread Out", SpreadOut)));
        var written = WorldSave.Write(catalog, engine.State).Replace("\"purpose\": \"mining\"", "\"purpose\": \"hauler\"");

        var result = WorldSave.Read(written, catalog, new[] { builder.Scenario() });

        Assert.That(result.Errors.Select(e => e.Path), Is.EqualTo(new[] { "newBotPrograms[0].purpose" }));
    }
}
