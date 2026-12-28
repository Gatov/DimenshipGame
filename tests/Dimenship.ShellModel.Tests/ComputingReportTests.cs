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

    [Test]
    public void TheShippedComputer_ReadsItsTwoFigures()
    {
        Assert.That(
            (Report.Compute, Report.ComputeUnit, Report.Power, Report.PowerUnit),
            Is.EqualTo(("23", "MICRO-CORES", "0.3", "MW")));
        Assert.That(Report.CardCompute, Is.EqualTo("23 MICRO-CORES"));
        Assert.That(Report.CardPower, Is.EqualTo("POWER 0.3 MW"));
    }

    /// <summary>A figure under one whole unit keeps its fraction, and one with none drops its zeros.</summary>
    [TestCase(500, "0.5")]
    [TestCase(1, "0.001")]
    [TestCase(64000, "64")]
    [TestCase(1250, "1.25")]
    public void AFigure_ReadsWithoutTrailingZeros_AndNeverAsNothing(long milli, string reads)
    {
        var catalog = Vessel.Catalog with { Computers = new[] { Vessel.Catalog.Computers.Single() with { Capacity = milli, PowerDraw = milli } } };
        var report = ComputingReport.For(Vessel.Scenario, new Vessel().Engine.Snapshot, catalog)!;

        Assert.That((report.Compute, report.Power), Is.EqualTo((reads, reads)));
    }

    [Test]
    public void ItSaysWhatTheMachineIsFor()
    {
        Assert.That(
            Report.Purpose,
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

    /// <summary>
    /// A service marked installed has a live button, so it is marked in the change that gives the button something to do:
    /// that change wires the press in the inspector's section and takes its service out of this test.
    /// </summary>
    [Test]
    public void Research_IsNotInstalled_UntilItsCommandExists()
    {
        var research = Report.Services.Single(s => s.Label == "Research");

        Assert.That(research.Installed, Is.False);
        Assert.That(research.CanPress, Is.False);
        Assert.That(research.State, Is.EqualTo("NOT INSTALLED"));
        Assert.That(research.CardLine, Is.EqualTo("RESEARCH · NOT INSTALLED"));
        Assert.That(research.Tip, Is.EqualTo("Not installed yet."));
        Assert.That(ComputingService.NotInstalledTip, Is.EqualTo("Not installed yet."));
        Assert.That(ReportOf(WithATripHome()).Services.Single(s => s.Label == "Research"), Is.EqualTo(research), "whatever has flown");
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

    /// <summary>The card and the panel are told the report on every snapshot, so one that has not changed is the same report.</summary>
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
