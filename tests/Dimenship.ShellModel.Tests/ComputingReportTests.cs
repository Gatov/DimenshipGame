using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Simulation;
using Dimenship.ShellModel.Computing;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// What the Central Computing card and its panel say, on the shipped vessel
/// (<c>docs/superpowers/specs/2026-12-26-central-computing-card-design.md</c>, Decisions 4 to 7).
/// </summary>
public class ComputingReportTests
{
    /// <summary>The report of a vessel that has flown nothing yet.</summary>
    private static ComputingReport Report => ReportOf(new Vessel());

    private static ComputingReport ReportOf(Vessel vessel) => ComputingReport.For(Vessel.Scenario, vessel.Engine.Snapshot, Vessel.Catalog)!;

    /// <summary>The shipped vessel with one miner's trip to the Rift under way.</summary>
    private static Vessel WithATripAway()
    {
        var vessel = new Vessel();
        vessel.Commission(new ExecutorId("dock_a"));
        vessel.PutInHangar(Runs.MinerBuild);
        vessel.Engine.Advance(1);
        Launches.Send(vessel.Engine, new ExecutorId("dock_a"), Runs.RiftId);
        return vessel;
    }

    /// <summary>
    /// SIMULATE on the computer opens on the latest field (trip simulation spec, Decision 11), so the report names the
    /// trip that found it, and names none while no trip has come home.
    /// </summary>
    [Test]
    public void TheComputersSimulate_OpensOnTheLatestField()
    {
        Assert.That(Report.Field, Is.Null);

        var vessel = WithATripAway();
        Assert.That(ReportOf(vessel).Field, Is.Null, "a trip still away has found no field the player may fly");

        Missions.AdvanceUntilAllHome(vessel.Engine);
        var first = vessel.Engine.Snapshot.Missions.Single().Id;
        Assert.That(ReportOf(vessel).Field, Is.EqualTo(first));

        Assert.That(vessel.Engine.Execute(new UnloadPad(new ExecutorId("dock_a"))), Is.InstanceOf<CommandAccepted>());
        vessel.Engine.Advance(1_000);
        Launches.Send(vessel.Engine, new ExecutorId("dock_a"), Runs.RiftId);
        Assert.That(ReportOf(vessel).Field, Is.EqualTo(first), "the second trip is away");

        Missions.AdvanceUntilAllHome(vessel.Engine);
        var latest = PastFields.Of(vessel.Engine.Snapshot, Vessel.Catalog)[0].Trip.Id;
        Assert.That(latest, Is.Not.EqualTo(first));
        Assert.That(ReportOf(vessel).Field, Is.EqualTo(latest));
        Assert.That(PastFields.Latest(vessel.Engine.Snapshot, Vessel.Catalog), Is.EqualTo(latest));
    }

    /// <summary>The report of a vessel whose computer is as busy as <see cref="Computers.With"/> is told.</summary>
    private static ComputingReport Busy(long inUse, bool open = false, Vessel? vessel = null) =>
        ComputingReport.For(Vessel.Scenario, Computers.With(inUse, open, vessel?.Engine.Snapshot), Vessel.Catalog)!;

    [Test]
    public void ItSaysHowBusyTheComputerIs_AndWhatThatDraws()
    {
        var report = Busy(12_449);

        Assert.That(ComputingReport.UseCaption, Is.EqualTo("IN USE"));
        Assert.That((report.InUse, report.Capacity, report.CardUse), Is.EqualTo(("12.4", "23", "12.4 / 23")));
        Assert.That((report.Percent, report.IsOver), Is.EqualTo(("54%", false)));
        Assert.That(report.PanelUse, Is.EqualTo("MICRO-CORES · 54%"));
        Assert.That((report.Power, report.CardPower), Is.EqualTo(("0.5", "POWER 0.5 MW")));
    }

    /// <summary>The figures are the kernel's at this moment: a simulation opened while the game is paused shows at once.</summary>
    [Test]
    public void AnOpenedSimulation_ShowsBeforeTheNextTick()
    {
        var vessel = new Vessel();
        var before = vessel.Engine.Snapshot.Computer!;
        Assert.That(vessel.Engine.Execute(new OpenSimulation()), Is.InstanceOf<CommandAccepted>());

        var report = ReportOf(vessel);
        Assert.That(report.InUse, Is.EqualTo(CoreText.Reading(before.InUse + 8_000)));
        Assert.That((report.Simulation, report.SimulationOpen), Is.EqualTo(("8.0", true)));
    }

    [Test]
    public void OverItsCapacity_ItSaysSo()
    {
        var report = Busy(24_000);

        Assert.That((report.CardUse, report.Percent, report.IsOver), Is.EqualTo(("24.0 / 23", "104%", true)));
        Assert.That(Busy(23_000).IsOver, Is.False, "full is not over");
    }

    /// <summary>The colour never says it alone: <c>100%</c> in amber would leave a player who cannot see the amber with a full computer.</summary>
    [Test]
    public void ABarelyOverfullComputer_DoesNotReadAsJustFull()
    {
        Assert.That((Busy(23_050).Percent, Busy(23_050).IsOver), Is.EqualTo(("101%", true)));
        Assert.That((Busy(23_000).Percent, Busy(22_999).Percent), Is.EqualTo(("100%", "99%")));
    }

    /// <summary>
    /// Power is rounded to the nearest, unlike micro-cores: nobody waits on what is left of it here, and rounded down a full computer's 0.76 MW
    /// would read 0.7 beside the Energy Budget's 0.760.
    /// </summary>
    [Test]
    public void ThePowerItDraws_IsRoundedToTheNearestTenth()
    {
        Assert.That(Busy(23_000).Power, Is.EqualTo("0.8"));
        Assert.That(Busy(12_449).Power, Is.EqualTo("0.5"));
    }

    [Test]
    public void ItSaysWhereTheMicroCoresGo()
    {
        var report = Busy(18_850, open: true);

        Assert.That((report.Facilities, report.Programs, report.Simulation, report.SimulationOpen), Is.EqualTo(("10.0", "0.8", "8.0", true)));
        Assert.That((Busy(10_850).Simulation, Busy(10_850).SimulationOpen), Is.EqualTo(("0.0", false)));
    }

    /// <summary>What a service needs is the computer's own figure, so a bigger computer's is said the day it is fitted.</summary>
    [Test]
    public void EachService_SaysWhatItNeeds()
    {
        Assert.That(Report.Services.Select(s => s.Needs), Is.EqualTo(new[] { "NEEDS 8 MICRO-CORES", "NEEDS 6 MICRO-CORES" }));
    }

    [Test]
    public void Simulation_IsHeld_WhileItsCoresAreNotFree()
    {
        var simulation = Busy(19_900, vessel: WithATripHome()).Services[0];

        Assert.That(simulation.CanPress, Is.False);
        Assert.That(simulation.State, Is.EqualTo("NEEDS 8, 3.1 FREE"));
        Assert.That(simulation.Tip, Is.EqualTo("NEEDS 8 MICRO-CORES, 3.1 FREE. HOLD AN ORDER TO FREE SOME."));
        Assert.That(simulation.CardLine, Is.EqualTo("SIMULATION · NEEDS 8, 3.1 FREE"));
    }

    /// <summary>Holding an order would free the micro-cores and still leave nothing to simulate, so the field is asked first.</summary>
    [Test]
    public void BeforeAnyTrip_TheMissingField_IsSaidBeforeTheMicroCores()
    {
        Assert.That(Busy(23_000).Services[0].State, Is.EqualTo("NO FIELD YET"));
    }

    /// <summary>
    /// The trip may be parked behind another panel, so the computer closes a simulation too (micro-cores spec, Decision 6), and
    /// can while nothing else is free.
    /// </summary>
    [Test]
    public void WhileOneIsOpen_ItRuns_AndTheButtonClosesIt()
    {
        foreach (var vessel in new[] { WithATripHome(), new Vessel() })
        {
            var simulation = Busy(23_000, open: true, vessel).Services[0];

            Assert.That((simulation.State, simulation.Command, simulation.CanPress), Is.EqualTo(("RUNNING", "CLOSE SIMULATION", true)));
            Assert.That(simulation.Tip, Is.Null);
            Assert.That(simulation.CardLine, Is.EqualTo("SIMULATION · RUNNING"));
        }

        Assert.That(ReportOf(WithATripHome()).Services[0].Command, Is.EqualTo("SIMULATE"));
    }

    [Test]
    public void AVesselWithNoComputer_HasNoReport()
    {
        Assert.That(ComputingReport.For(Vessel.Scenario, new Vessel().Engine.Snapshot with { Computer = null }, Vessel.Catalog), Is.Null);
    }

    [Test]
    public void ItSaysWhatTheMachineIsFor()
    {
        Assert.That(
            ComputingReport.Purpose,
            Is.EqualTo("Does the vessel's heavy calculation: simulations of a trip, and research when there is some."));
    }

    [Test]
    public void AScenarioWithNoComputer_HasNoReport()
    {
        Assert.That(ComputingReport.For(Vessel.Scenario with { Computing = null }, new Vessel().Engine.Snapshot, Vessel.Catalog), Is.Null);
    }

    [Test]
    public void TheServices_AreSimulationThenResearch_InTheSpecsWords()
    {
        Assert.That(Report.Services.Select(s => s.Label), Is.EqualTo(ComputingServices.All.Select(s => s.Label)));
        Assert.That(
            ComputingServices.All.Select(s => (s.Label, s.Icon, s.Does, s.Command)),
            Is.EqualTo(new[]
            {
                ("Simulation", new StageIcon("status", "active"),
                    "Fly virtual copies of your bots over a field a past trip found. Nothing aboard changes.", "SIMULATE"),
                ("Research", new StageIcon("control", "search"), "Nothing to research yet.", "RESEARCH"),
            }));
    }

    private static ComputingService Research(WorldSnapshot snapshot, ContentCatalog? catalog = null) =>
        ComputingReport.For(Vessel.Scenario, snapshot, catalog ?? Vessel.Catalog)!.Researching;

    /// <summary>
    /// A campaign that has not come to its first scan shows the service as it always did, so that no screen of the publisher's demo changes.
    /// </summary>
    [Test]
    public void Research_IsNotInstalled_UntilTheStoryOpensTheScan()
    {
        var vessel = new Vessel(Vessel.Campaign);
        var report = ReportOf(vessel);
        var research = report.Researching;

        Assert.That(research.Installed, Is.False);
        Assert.That(research.CanPress, Is.False);
        Assert.That(research.State, Is.EqualTo("NOT INSTALLED"));
        Assert.That(research.CardLine, Is.EqualTo("RESEARCH · NOT INSTALLED"));
        Assert.That(research.Tip, Is.EqualTo("Not installed yet."));
        Assert.That(ComputingService.NotInstalledTip, Is.EqualTo("Not installed yet."));
        Assert.That((research.Does, research.Command, research.Needs), Is.EqualTo(("Nothing to research yet.", "RESEARCH", "NEEDS 6 MICRO-CORES")));
        Assert.That((research.Progress, research.Find, research.FindState), Is.EqualTo(("", "", "")));
        Assert.That(report.ResearchShown, Is.False);

        Assert.That(vessel.Engine.Execute(new RecordStoryFlag("recon")), Is.InstanceOf<CommandAccepted>());

        Assert.That(ReportOf(vessel).Researching.State, Is.EqualTo("READY"));
        Assert.That(ReportOf(vessel).ResearchShown, Is.True);
    }

    /// <summary>A press would be refused for good, so the service is not there rather than ready.</summary>
    [Test]
    public void Research_IsNotInstalled_WhereNoSiteHasToBeFound()
    {
        var nothingToFind = Vessel.Catalog with { Strata = Vessel.Catalog.Strata.Where(s => s.Scan is null).ToList() };

        Assert.That(Research(new Vessel().Engine.Snapshot, nothingToFind).State, Is.EqualTo("NOT INSTALLED"));
    }

    [Test]
    public void Research_IsReady_WhereTheScanIsOpen()
    {
        var research = Report.Researching;

        Assert.That((research.State, research.CanPress, research.Tip), Is.EqualTo(("READY", true, (string?)null)));
        Assert.That((research.Command, research.CardLine), Is.EqualTo(("SCAN FOR SITES", "RESEARCH · READY")));
        Assert.That(research.Does, Is.EqualTo("Searches the news of a faster stratum for a ship that was lost."));
        Assert.That((research.Progress, research.Find, research.FindState), Is.EqualTo(("", "", "")));
        Assert.That((Report.Research, Report.ResearchShown), Is.EqualTo(("0.0", true)));
    }

    /// <summary>A scan may be started on a full computer and then waits by itself, so what is free never turns its button off.</summary>
    [Test]
    public void Research_IsReady_WhileNoCoresAreFree()
    {
        Assert.That(Research(Computers.With(23_000)).CanPress, Is.True);
    }

    [Test]
    public void AScanThatWorks_SaysHowFarItIs_AndHowLongItTakesYet()
    {
        var research = Research(Computers.With(12_000, scan: new ScanReading(258, 600, Runs: true)));

        Assert.That((research.State, research.CardLine), Is.EqualTo(("SCANNING 43%", "RESEARCH · SCANNING 43%")));
        Assert.That((research.Command, research.CanPress, research.Tip), Is.EqualTo(("SCAN FOR SITES", false, "One scan runs at a time.")));
        Assert.That(research.Progress, Is.EqualTo("5:42 LEFT"));
    }

    /// <summary>
    /// The length of a scan is content, so a save may hold more work than one takes today. Such a scan ends on its next tick of work, and
    /// <c>116%</c> with less than no time left would say it had broken.
    /// </summary>
    [Test]
    public void AScanWithMoreWorkDoneThanItTakes_HasOneTickLeft()
    {
        var research = Research(Computers.With(12_000, scan: new ScanReading(700, 600, Runs: true)));

        Assert.That((research.State, research.Progress), Is.EqualTo(("SCANNING 99%", "0:01 LEFT")));
    }

    [TestCase(false, "WAITING FOR MICRO-CORES: NEEDS 6, 2.1 FREE. HOLD AN ORDER TO FREE SOME.")]
    [TestCase(true, "WAITING FOR MICRO-CORES: NEEDS 6, 2.1 FREE · A SIMULATION USES 8")]
    public void AScanThatStandsStill_SaysWhatItWaitsFor_AndWhatWouldFreeSome(bool simulation, string progress)
    {
        var research = Research(Computers.With(20_900, simulation, scan: new ScanReading(258, 600, Runs: false)));

        Assert.That((research.State, research.CardLine), Is.EqualTo(("WAITING", "RESEARCH · WAITING")));
        Assert.That((research.CanPress, research.Tip), Is.EqualTo((false, "One scan runs at a time.")));
        Assert.That(research.Progress, Is.EqualTo(progress));
    }

    /// <summary>
    /// A scan at work and an open simulation keep the computer busy alike, so they are drawn alike, though only the one can be pressed. A
    /// service drawn faint is one the vessel does not have, and <c>SCANNING 43%</c> is not that.
    /// </summary>
    [Test]
    public void AServiceAtWork_IsLit_AsOneThatCanBePressedIs()
    {
        var scanning = Research(Computers.With(12_000, scan: new ScanReading(258, 600, Runs: true)));
        var simulating = ComputingReport.For(Vessel.Scenario, Computers.With(12_000, open: true), Vessel.Catalog)!.Simulating;

        Assert.That((scanning.CanPress, scanning.IsLit), Is.EqualTo((false, true)));
        Assert.That(simulating.IsLit, Is.True);
        Assert.That(Report.Researching.IsLit, Is.True, "ready");

        var waiting = Research(Computers.With(20_900, scan: new ScanReading(258, 600, Runs: false)));
        Assert.That(waiting.IsLit, Is.False, "a scan that stands still is not at work");
        Assert.That(Report.Simulating.IsLit, Is.False, "held for a field");
        Assert.That(ReportOf(new Vessel(Vessel.Campaign)).Researching.IsLit, Is.False, "not installed");
    }

    /// <summary>The snapshot with a location at the Ship Wreck of this standing, good for 2:50:00 yet.</summary>
    private static WorldSnapshot Found(LocationStanding standing, WorldSnapshot? on = null)
    {
        var snapshot = on ?? new Vessel().Engine.Snapshot;
        return snapshot with { Location = new LocationReading(Fights.ShipWreck, snapshot.Tick - 4_200, snapshot.Tick + 10_200, standing) };
    }

    [TestCase(LocationStanding.Good, "EXPIRES IN 2:50:00")]
    [TestCase(LocationStanding.Taken, "A CRAFT IS ON ITS WAY")]
    [TestCase(LocationStanding.Used, "COORDINATES USED")]
    [TestCase(LocationStanding.Obsolete, "COORDINATES OBSOLETE")]
    public void ALocation_IsNamed_AndSaysWhatItIsWorth(LocationStanding standing, string words)
    {
        var research = Research(Found(standing));

        Assert.That((research.Find, research.FindState), Is.EqualTo(("SHIP WRECK · COMBAT · 2 TO 4 DRONES", words)));
        Assert.That((research.State, research.CanPress), Is.EqualTo(("READY", true)), "another scan may be started while one is held");
    }

    /// <summary>Starting a scan does not take the old location away, so both are shown: a craft may still be launched at the one while the other is looked for.</summary>
    [Test]
    public void AScanUnderWay_KeepsTheLocationHeldOnThePanel()
    {
        var research = Research(Found(LocationStanding.Good, Computers.With(12_000, scan: new ScanReading(258, 600, Runs: true))));

        Assert.That((research.Progress, research.FindState), Is.EqualTo(("5:42 LEFT", "EXPIRES IN 2:50:00")));
    }

    /// <summary>
    /// The kernel's own scan, start to find: what the panel's rows say adds up to IN USE while it works, or the player would look for the micro-cores the
    /// rows leave out.
    /// </summary>
    [Test]
    public void APlayedScan_TakesItsShareOfInUse_AndEndsInAFind()
    {
        var vessel = new Vessel();
        Assert.That(vessel.Engine.Execute(new StartScan()), Is.InstanceOf<CommandAccepted>());
        vessel.Engine.Advance(258);

        var report = ReportOf(vessel);
        Assert.That(report.Researching.State, Is.EqualTo("SCANNING 43%"));
        Assert.That((report.Research, report.ScanWorks), Is.EqualTo(("6.0", true)));
        var reading = vessel.Engine.Snapshot.Computer!;
        Assert.That(reading.Facilities + reading.Programs + reading.Simulation + reading.Research, Is.EqualTo(reading.InUse));
        Assert.That(ReportOf(vessel), Is.EqualTo(report), "a panel told the same report again leaves its buttons alone");

        vessel.Engine.Advance(342);

        Assert.That(ReportOf(vessel).Researching.State, Is.EqualTo("READY"));
        Assert.That(ReportOf(vessel).Researching.FindState, Is.EqualTo("EXPIRES IN 4:00:00"));
        Assert.That(ReportOf(vessel).Research, Is.EqualTo("0.0"));
        Assert.That(ReportOf(vessel), Is.EqualTo(ReportOf(vessel)));
    }

    /// <summary>
    /// Until a trip has come home from a rock field there is nothing to simulate (trip simulation spec, Decision 11): the
    /// service is installed and its button is disabled with the reason, since no control may be pressed to no effect.
    /// </summary>
    [Test]
    public void Simulation_IsHeld_UntilATripIsHomeFromAField()
    {
        foreach (var vessel in new[] { new Vessel(), WithATripAway() })
        {
            var simulation = ReportOf(vessel).Services[0];

            Assert.That(simulation.Label, Is.EqualTo("Simulation"));
            Assert.That(simulation.Installed, Is.True);
            Assert.That(simulation.CanPress, Is.False);
            Assert.That(simulation.State, Is.EqualTo("NO FIELD YET"));
            Assert.That(simulation.Hold, Is.EqualTo(new ServiceHold("NO FIELD YET", "Fly a trip to a rock field first.")));
            Assert.That(simulation.Tip, Is.EqualTo("Fly a trip to a rock field first."));
            Assert.That(simulation.CardLine, Is.EqualTo("SIMULATION · NO FIELD YET"));
        }
    }

    [Test]
    public void Simulation_IsReady_OnceOneIs()
    {
        var simulation = ReportOf(WithATripHome()).Services[0];

        Assert.That(simulation.Installed, Is.True);
        Assert.That(simulation.Hold, Is.Null);
        Assert.That(simulation.CanPress, Is.True);
        Assert.That(simulation.State, Is.EqualTo("READY"));
        Assert.That(simulation.Tip, Is.Null);
        Assert.That(simulation.CardLine, Is.EqualTo("SIMULATION · READY"));
    }

    /// <summary>
    /// The card and the panel are told the report on every snapshot, so one that has not changed is the same report, by what its
    /// services hold: their words are made on each read, and two lists of the same words are still two lists.
    /// </summary>
    [Test]
    public void TheReport_IsTheSameWhileNothingChanges()
    {
        var vessel = WithATripAway();
        var before = ReportOf(vessel);

        Assert.That(ReportOf(vessel), Is.EqualTo(before));

        Missions.AdvanceUntilAllHome(vessel.Engine);

        Assert.That(ReportOf(vessel), Is.Not.EqualTo(before));
        Assert.That(ReportOf(vessel), Is.EqualTo(ReportOf(vessel)));
    }

    private static Vessel WithATripHome()
    {
        var vessel = WithATripAway();
        Missions.AdvanceUntilAllHome(vessel.Engine);
        return vessel;
    }

    [Test]
    public void AnInstalledService_ReadsReady()
    {
        var research = ComputingServices.All[1] with { Installed = true };

        Assert.That(research.State, Is.EqualTo("READY"));
        Assert.That(research.CanPress, Is.True);
        Assert.That(research.CardLine, Is.EqualTo("RESEARCH · READY"));
    }

    /// <summary>A name with no file is drawn as an empty square, which reads as a design choice and is a typo.</summary>
    [Test]
    public void EveryIcon_IsAShippedFile()
    {
        foreach (var icon in ComputingServices.All.Select(s => s.Icon).Append(ComputingServices.Icon))
        {
            var file = Path.Combine(AppContext.BaseDirectory, "assets", "icons", icon.Domain, icon.Name + ".svg");
            Assert.That(File.Exists(file), Is.True, $"{icon.Domain}/{icon.Name}.svg is shipped under assets/icons");
        }
    }
}
