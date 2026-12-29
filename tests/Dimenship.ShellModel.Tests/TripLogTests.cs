using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class TripLogTests
{
    private static readonly ExecutorId DockA = new("dock_a");

    private static SimEvent Latest(WorldSnapshot snapshot, EventCode code) =>
        snapshot.RecentEvents.Last(e => e.Code == code);

    [Test]
    public void ANewVessel_HasNoTrips()
    {
        Assert.That(TripLog.Of(new Vessel().Engine.Snapshot, Vessel.Catalog), Is.Empty);
    }

    [Test]
    public void ATripAway_IsWatched_AndOnceHome_IsReplayed()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        var mission = vessel.Engine.Snapshot.Missions.Single();

        Assert.That(TripLog.Of(vessel.Engine.Snapshot, Vessel.Catalog), Is.EqualTo(new[]
        {
            new TripRow(mission.Id, mission.DepartedAtTick, "Launch Pad 1 to the Shallow Rift, away", TripLink.Watch, Simulate: false),
        }));

        Missions.AdvanceUntilAllHome(vessel.Engine);

        Assert.That(TripLog.Of(vessel.Engine.Snapshot, Vessel.Catalog), Is.EqualTo(new[]
        {
            new TripRow(mission.Id, mission.DepartedAtTick, "Launch Pad 1 to the Shallow Rift, home", TripLink.Replay, Simulate: true),
        }));
    }

    [Test]
    public void ACraftCalledBack_IsListed_WithNothingToOpen()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        var id = vessel.Engine.Snapshot.Missions.Single().Id;
        Assert.That(vessel.Engine.Execute(new CancelExpedition(id)), Is.Not.InstanceOf<CommandRefused>());

        var row = TripLog.Of(vessel.Engine.Snapshot, Vessel.Catalog).Single();

        Assert.That(row.Sentence, Is.EqualTo("Launch Pad 1 to the Shallow Rift, cancelled"));
        Assert.That(row.Link, Is.EqualTo(TripLink.None));
    }

    [Test]
    public void ATripsLanding_OpensIt_AndNoOtherEventDoes_ItsLaunchIncluded()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        var id = vessel.Engine.Snapshot.Missions.Single().Id;

        Missions.AdvanceUntilAllHome(vessel.Engine);
        var snapshot = vessel.Engine.Snapshot;

        Assert.That(TripLog.LinkOf(Latest(snapshot, EventCode.ExpeditionReturned), snapshot, Vessel.Catalog), Is.EqualTo((id, TripLink.Replay)));
        Assert.That(snapshot.RecentEvents
            .Where(e => e.Code != EventCode.ExpeditionReturned)
            .Select(e => TripLog.LinkOf(e, snapshot, Vessel.Catalog)), Is.All.Null);
    }

    [Test]
    public void ATripTheJournalHasForgotten_IsStillListed_AndStillReplays()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        Missions.AdvanceUntilAllHome(vessel.Engine);

        // Pushed out by hand: hours of routine runs would do it, and take the test hours of ticks.
        for (var i = 0; i < JournalLedger.Capacity; i++)
        {
            vessel.Engine.State.Journal.Emit(new SimEvent(0, EventCategory.Production, EventCode.RunStarted, "x", SimEvent.NoData));
        }

        vessel.Tick();
        var snapshot = vessel.Engine.Snapshot;
        Assert.That(snapshot.RecentEvents.Any(e => e.Subject == DockA.Value && e.Code == EventCode.ExpeditionLaunched), Is.False);

        var row = TripLog.Of(snapshot, Vessel.Catalog).Single();
        Assert.That(row.Link, Is.EqualTo(TripLink.Replay));

        var mission = snapshot.Missions.Single(m => m.Id == row.Id);
        Assert.That(new MissionReplay(mission, Vessel.Catalog.Stratum(mission.Site)!).Mission.Run, Is.Not.Null);
    }

    /// <summary>A trip's line offers a simulation exactly when its field is on offer (trip simulation spec, Decisions 4 and 11).</summary>
    [Test]
    public void ATripHomeFromAField_CanBeSimulated()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        Missions.AdvanceUntilAllHome(vessel.Engine);
        var snapshot = vessel.Engine.Snapshot;

        Assert.That(TripLog.CanSimulate(snapshot.Missions.Single(), snapshot, Vessel.Catalog), Is.True);
        Assert.That(TripLog.Of(snapshot, Vessel.Catalog).Single().Simulate, Is.True);
        Assert.That(PastFields.Of(snapshot, Vessel.Catalog).Select(f => f.Trip.Id), Is.EqualTo(new[] { snapshot.Missions.Single().Id }),
            "the same trips the setup lists");
    }

    [Test]
    public void ATripAway_ACancelledOne_AndTheCorridors_Cannot()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        var away = vessel.Engine.Snapshot.Missions.Single();

        Assert.That(TripLog.CanSimulate(away, vessel.Engine.Snapshot, Vessel.Catalog), Is.False, "a trip still away would tell how it ends");
        Assert.That(TripLog.Of(vessel.Engine.Snapshot, Vessel.Catalog).Single().Simulate, Is.False);

        Assert.That(vessel.Engine.Execute(new CancelExpedition(away.Id)), Is.Not.InstanceOf<CommandRefused>());
        Assert.That(TripLog.CanSimulate(vessel.Engine.Snapshot.Missions.Single(), vessel.Engine.Snapshot, Vessel.Catalog), Is.False, "a trip called back met no field");

        var corridor = new Vessel();
        corridor.LaunchToTheDayBehind();
        Missions.AdvanceUntilAllHome(corridor.Engine);
        var home = corridor.Engine.Snapshot.Missions.Single();

        Assert.That(home.Phase, Is.EqualTo(MissionPhase.Delivered), "fixture");
        Assert.That(TripLog.CanSimulate(home, corridor.Engine.Snapshot, Vessel.Catalog), Is.False, "a timed site has no field");
        Assert.That(TripLog.Of(corridor.Engine.Snapshot, Vessel.Catalog).Single().Simulate, Is.False);
    }

    /// <summary>The line keeps its place and says the computer is busy, and never the figures, which change every few ticks.</summary>
    [Test]
    public void WhileTheComputerIsBusy_ALineThatOffersASimulation_SaysSo()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        Assert.That(BusyRow(vessel, 23_000), Is.EqualTo((false, false)), "a trip still away offers none, busy or not");

        Missions.AdvanceUntilAllHome(vessel.Engine);

        Assert.That(BusyRow(vessel, 23_000), Is.EqualTo((true, true)));
        Assert.That(BusyRow(vessel, 15_000), Is.EqualTo((true, false)));
        Assert.That(BusyRow(vessel, 23_000, open: true), Is.EqualTo((true, false)), "the next one takes the open one's place");
        Assert.That(SimulationWords.Busy, Is.EqualTo("SIMULATE · COMPUTER BUSY"));
    }

    private static (bool Offered, bool Busy) BusyRow(Vessel vessel, long inUse, bool open = false)
    {
        var row = TripLog.Of(Computers.With(inUse, open, vessel.Engine.Snapshot), Vessel.Catalog).Single();
        return (row.Simulate, row.SimulateBusy);
    }

    /// <summary>A vessel may have no computer, and then no trip offers what nothing aboard could work out (micro-cores spec, Decision 2).</summary>
    [Test]
    public void WithNoComputer_NoTripOffersASimulation()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        Missions.AdvanceUntilAllHome(vessel.Engine);
        var snapshot = vessel.Engine.Snapshot with { Computer = null };

        Assert.That(TripLog.CanSimulate(snapshot.Missions.Single(), snapshot, Vessel.Catalog), Is.False);
        Assert.That(TripLog.Of(snapshot, Vessel.Catalog).Single().Simulate, Is.False);
    }
}
