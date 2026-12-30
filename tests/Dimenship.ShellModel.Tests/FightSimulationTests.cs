using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Simulation;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// A fight's simulation from its setup to its replay (<c>2026-12-29-fighter-programs-worth-writing-design.md</c>, Decision 6), at the shipped ship wreck and on the
/// fight made for the tests. Nothing here says which crew does better: only that the player reads it.
/// </summary>
[TestFixture]
public sealed class FightSimulationTests
{
    /// <summary>A crew home from the made skirmish, and its setup as the log's SIMULATE opens it.</summary>
    private static (SimulationEngine Engine, SimulationComposer Setup) Open(params BotBuild[] bots)
    {
        var (engine, field) = SimulatedFightsTests.Home(bots);
        return (engine, new SimulationComposer(ShippedFight.Catalog, engine.Snapshot, new SimulationSetup(), field.Trip.Id));
    }

    [Test]
    public void AFightsSetup_SaysHowManyOfTheTwentyWereWon_BesideTheCrewAsFlown()
    {
        var (_, setup) = Open(ShippedFight.Fighter, ShippedFight.Fighter);
        var fights = setup.Trip!.Fights!;

        Assert.That(setup.Readout, Is.EqualTo(new SimulationReadout(
            "FIGHTS WON", $"{fights.Totals.Won} OF 20", $"AS FLOWN {fights.Flown.Won}",
            SimulationWords.FightLine(2, fights.Totals, fights.Flown), BesideTicks: null, Timed: false)));
        Assert.That(setup.SiteRocks, Is.EqualTo(SimulationWords.DronesMet(setup.Field.Drones)));
        Assert.That(setup.Words.Headline, Is.EqualTo(SimulationWords.HeadlineOfAFight));
        Assert.That(setup.Words.Consequence(2), Is.EqualTo(SimulationWords.NothingIsSentToFight));
        Assert.That(setup.Ready, Is.True);
    }

    /// <summary>
    /// A bot home from a fight is often not whole. Copied broken, its program would be blamed for its gun, and the crew that changed nothing would read
    /// as another than the crew as flown.
    /// </summary>
    [Test]
    public void ABrokenBotsCopy_FliesWhole()
    {
        var (engine, setup) = Open(ShippedFight.Fighter, ShippedFight.Fighter);
        foreach (var bot in engine.State.Bots.Bots)
        {
            bot.Build = bot.Build.WithBroken("tool");
        }

        engine.Advance(1);
        setup.Refresh(engine.Snapshot);

        Assert.That(engine.Snapshot.Bots.All(b => b.Build.IsBroken()), Is.True, "fixture");
        Assert.That(setup.Trip!.Fights!.Totals, Is.EqualTo(setup.Trip.Fights.Flown));
        Assert.That(setup.Trip.Mission.Builds.Any(b => b.IsBroken()), Is.False);
        Assert.That(setup.Bays.Where(b => b.Bot is not null).Select(b => b.Note), Is.All.Null);
        Assert.That(setup.Stock.Select(b => b.Lack), Is.All.Null);
    }

    /// <summary>What the player came for: one program against another over the same twenty, at the site that ships.</summary>
    [Test]
    public void AnotherProgram_ChangesTheTwenty_AndNotTheCrewAsFlown()
    {
        var engine = HomeFromTheShipWreck();
        var trip = engine.Snapshot.Missions.Single();
        var setup = new SimulationComposer(Vessel.Catalog, engine.Snapshot, new SimulationSetup(), trip.Id);
        var before = setup.Trip!.Fights!;

        var cloned = (CommandAccepted)engine.Execute(new AddProgram(Fights.ToTheEnd.For, Fights.ToTheEnd.Label, Fights.ToTheEnd.Rules));
        setup.Refresh(engine.Snapshot);
        Assert.That(setup.Trip.Fights, Is.SameAs(before), "a program nobody flies changes nothing");
        Assert.That(setup.ChooseProgram(trip.Bays[0], cloned.Program!.Value), Is.Null);
        var after = setup.Trip.Fights!;

        Assert.That(after.Flown, Is.EqualTo(before.Flown));
        Assert.That(after.Trips.Select(t => t.Run), Is.Not.EqualTo(before.Trips.Select(t => t.Run)));
        Assert.That(after.Words, Is.EqualTo(SimulationWords.Totals(after.Totals, after.Flown)));
        Assert.That(setup.Gifts.Single().Command.Program, Is.EqualTo(cloned.Program));
    }

    [Test]
    public void WithNobodyAboard_NoFightIsCounted()
    {
        var (_, setup) = Open(ShippedFight.Fighter);
        setup.Fill(1, null);

        Assert.That(setup.Readout, Is.EqualTo(new SimulationReadout(
            "FIGHTS WON", "– OF 20", Beside: null, SimulationWords.NoBotAboard, BesideTicks: null, Timed: false)));
        Assert.That(setup.Ready, Is.False);
    }

    /// <summary>Twenty fights have twenty lengths, so the bar says what a launch's does: when the craft calls its bots back.</summary>
    [Test]
    public void TheWorkOfAFight_IsItsLimit_AsAtALaunch()
    {
        var (engine, setup) = Open(ShippedFight.Fighter);
        var launch = new LaunchComposer(ShippedFight.Catalog, engine.Snapshot, DefaultVessel.DockA);
        launch.ChooseSite(ShippedFight.Skirmish);

        Assert.That(launch.Site.Id, Is.EqualTo(ShippedFight.Skirmish), "fixture");
        Assert.That(setup.Estimate, Is.EqualTo(launch.Estimate));
        Assert.That(setup.Estimate.ByLimit, Is.True);
    }

    /// <summary>A mining trip's setup reads as it did.</summary>
    [Test]
    public void AMiningTripsReadout_IsTheTripAndTheTripAsFlown()
    {
        var vessel = new Vessel();
        Missions.HomeFromTheRift(vessel);
        var setup = new SimulationComposer(Vessel.Catalog, vessel.Engine.Snapshot, new SimulationSetup());

        var flown = SimulationWords.AsFlown(setup.Field.FlownTicks);
        Assert.That(setup.Readout, Is.EqualTo(new SimulationReadout(
            "THIS FIELD", TripClock.Text(setup.Trip!.Ticks), flown, setup.Line!, setup.Field.FlownTicks, Timed: true)));

        foreach (var bay in setup.Bays.Where(b => b.Open))
        {
            setup.Fill(bay.Number, null);
        }

        Assert.That(setup.Readout, Is.EqualTo(new SimulationReadout("THIS FIELD", "–:––", flown, SimulationWords.NoBotAboard, BesideTicks: null, Timed: false)));
        Assert.That(setup.Words.Headline, Is.EqualTo(SimulationWords.Headline));
        Assert.That(setup.Words.Consequence(1), Is.EqualTo(SimulationWords.NothingIsSent));
    }

    /// <summary>No bot set up for one kind of work can fly the other, so the field picked is opened as its trip flew it and not empty.</summary>
    [Test]
    public void FromAFightsFieldToARockField_TheCrewIsTheOneThatFlewIt_AndBack()
    {
        var engine = ShippedFight.WithABadDayAhead(ShippedFight.Fighter, ShippedFight.Miner);
        var (fighter, miner) = (new BotId(1), new BotId(2));
        var fight = ShippedFight.Send(engine, ShippedFight.Skirmish, fighter);
        Missions.AdvanceUntilAllHome(engine);
        var rocks = ShippedFight.Send(engine, DefaultVessel.ShallowRift, miner);
        Missions.AdvanceUntilAllHome(engine);
        var setup = new SimulationComposer(ShippedFight.Catalog, engine.Snapshot, new SimulationSetup(), fight.Id);
        Assert.That(setup.Fields.Select(f => f.Trip.Id), Is.EqualTo(new[] { rocks.Id, fight.Id }), "fixture: both are on offer");

        Assert.That(setup.ChooseField(rocks.Id), Is.True);
        Assert.That((setup.Bays[0].Bot, setup.Trip!.Fights, setup.Kind), Is.EqualTo(((BotId?)miner, (SimulatedFights?)null, MissionKind.Mining)));
        Assert.That(setup.Readout.Caption, Is.EqualTo(SimulationWords.ThisField));

        Assert.That(setup.ChooseField(fight.Id), Is.True);
        Assert.That(setup.Bays[0].Bot, Is.EqualTo(fighter));
        Assert.That(setup.Trip!.Fights!.Trips, Has.Count.EqualTo(20));
    }

    /// <summary>The setup is read on every snapshot, and twenty fights flown on each would be felt.</summary>
    [Test]
    public void TheTwenty_AreFlownOnce_UntilWhatDecidesThemChanges()
    {
        var (engine, setup) = Open(ShippedFight.Fighter, ShippedFight.Fighter);
        var fights = setup.Trip!.Fights;

        engine.Advance(3);
        setup.Refresh(engine.Snapshot);
        Assert.That(setup.Trip.Fights, Is.SameAs(fights));

        setup.Fill(2, null);
        Assert.That(setup.Trip.Fights, Is.Not.SameAs(fights));
    }

    /// <summary>A number drawn from the world for a simulation would change the next real trip.</summary>
    [Test]
    public void AnyNumberOfFights_LeaveTheSaveAsItWas()
    {
        var (engine, setup) = Open(ShippedFight.Fighter, ShippedFight.Fighter);
        var before = Saved(engine);

        _ = setup.Trip;
        setup.Fill(2, null);
        _ = setup.Trip!.Fights!.Totals;
        _ = new SimulationComposer(ShippedFight.Catalog, engine.Snapshot, new SimulationSetup()).Trip;

        Assert.That(Saved(engine), Is.EqualTo(before));
    }

    private static (WorldSnapshot Snapshot, SimulatedFights Fights, MissionMonitorModel Model) Playing()
    {
        var (engine, setup) = Open(ShippedFight.Fighter, ShippedFight.Fighter);
        var model = new MissionMonitorModel(LaunchPads.Of(engine.Snapshot));
        model.OpenSimulation(setup.Trip!, engine.Snapshot, ShippedFight.Catalog);
        return (engine.Snapshot, setup.Trip!.Fights!, model);
    }

    [Test]
    public void AnotherOfTheTwenty_PlaysFromItsLaunch_WithItsOwnLanesAndReasons_AtTheSpeedChosen()
    {
        var (snapshot, fights, model) = Playing();
        var first = model.Replay!;
        first.NextSpeed();
        first.SeekTick(20);
        model.PickLane(1);
        var speed = first.Speed;

        model.WatchFight(4, snapshot, ShippedFight.Catalog);

        var fifth = fights.Trips[4];
        Assert.That(model.Simulation, Is.SameAs(fifth));
        Assert.That(model.Replay, Is.Not.SameAs(first));
        Assert.That((model.Replay!.TicksFromLaunch, model.Replay.Speed, model.Replay.Playing), Is.EqualTo((0L, speed, true)));
        Assert.That(model.Replay.Mission.FieldSeed, Is.EqualTo(fifth.Seed));
        Assert.That(model.Lanes!.Report[0].Text, Is.EqualTo(fifth.Compared));
        Assert.That(model.Lanes.All, Has.Count.EqualTo(2 + fifth.Run.Drones.Count));
        Assert.That(model.Reasons, Is.Not.Null, "traced over its own swarm, or the run would not be the one handed in");
        Assert.That(model.PickedLane, Is.Null, "a lane of the last fight may be nobody's here");
    }

    /// <summary>The demo asks which simulations were run, and one run is one however many of its fights are watched.</summary>
    [Test]
    public void WatchingAnother_IsNoSecondSimulation()
    {
        var (snapshot, fights, model) = Playing();

        model.WatchFight(1, snapshot, ShippedFight.Catalog);
        model.WatchFight(0, snapshot, ShippedFight.Catalog);

        Assert.That(model.Simulated, Is.EqualTo(new[] { fights.Trips[0] }));
    }

    [Test]
    public void WatchFight_DoesNothing_OutsideTheTwenty_OrOverAnotherReplay()
    {
        var (snapshot, _, model) = Playing();
        var playing = model.Replay;
        foreach (var swarm in new[] { -1, 0, 20 })
        {
            model.WatchFight(swarm, snapshot, ShippedFight.Catalog);
            Assert.That(model.Replay, Is.SameAs(playing), $"{swarm}: the one playing is not begun again either");
        }

        // The site that ships, since the made one has no scene to replay a trip on.
        var shipped = HomeFromTheShipWreck().Snapshot;
        var over = new MissionMonitorModel(LaunchPads.Of(shipped));
        over.Open(shipped.Missions.Single(), Vessel.Catalog, shipped);
        var real = over.Replay;
        Assert.That(real, Is.Not.Null, "fixture");
        over.WatchFight(3, shipped, Vessel.Catalog);
        Assert.That((over.Replay, over.Simulation), Is.EqualTo((real, (SimulatedTrip?)null)));
    }

    private static string Saved(SimulationEngine engine) => WorldSave.Write(ShippedFight.Catalog, engine.State);

    /// <summary>One shipped fighter on its own program home from the shipped fight, on the first of the world's fields it comes home from.</summary>
    private static SimulationEngine HomeFromTheShipWreck()
    {
        for (var draws = 0; draws < 20; draws++)
        {
            var engine = AftermathTests.AtTheShipWreck(draws, toTheEnd: false);
            if (engine.Snapshot.Missions.Single().Phase == MissionPhase.Delivered)
            {
                return engine;
            }
        }

        throw new AssertionException("fixture: nobody came home in twenty fights");
    }
}
