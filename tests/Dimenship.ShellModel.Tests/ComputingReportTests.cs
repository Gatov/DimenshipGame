using Dimenship.ShellModel.Computing;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// What the Central Computing card and its panel say, on the shipped vessel
/// (<c>docs/superpowers/specs/2026-12-26-central-computing-card-design.md</c>, Decisions 4 to 7).
/// </summary>
public class ComputingReportTests
{
    private static ComputingReport Report => ComputingReport.For(Vessel.Scenario)!;

    [Test]
    public void TheShippedComputer_ReadsItsTwoFigures()
    {
        Assert.That(
            (Report.Compute, Report.ComputeUnit, Report.Power, Report.PowerUnit),
            Is.EqualTo(("64", "PFLOPS", "0.5", "MW")));
        Assert.That(Report.CardCompute, Is.EqualTo("64 PFLOPS"));
        Assert.That(Report.CardPower, Is.EqualTo("POWER 0.5 MW"));
    }

    /// <summary>A figure under one whole unit keeps its fraction, and one with none drops its zeros.</summary>
    [TestCase(500, "0.5")]
    [TestCase(1, "0.001")]
    [TestCase(64000, "64")]
    [TestCase(1250, "1.25")]
    public void AFigure_ReadsWithoutTrailingZeros_AndNeverAsNothing(long milli, string reads)
    {
        var scenario = Vessel.Scenario with { Computing = Vessel.Scenario.Computing! with { Compute = milli, PowerDraw = milli } };
        var report = ComputingReport.For(scenario)!;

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
        Assert.That(ComputingReport.For(Vessel.Scenario with { Computing = null }), Is.Null);
    }

    [Test]
    public void TheServices_AreSimulationThenResearch_InTheSpecsWords()
    {
        Assert.That(Report.Services, Is.SameAs(ComputingServices.All));
        Assert.That(
            ComputingServices.All.Select(s => (s.Label, s.Icon, s.Does, s.Command)),
            Is.EqualTo(new[]
            {
                ("Simulation", new StageIcon("status", "active"),
                    "Fly a copy of your crew over a field a past trip found. Nothing aboard changes.", "SIMULATE"),
                ("Research", new StageIcon("control", "search"), "Nothing to research yet.", "RESEARCH"),
            }));
    }

    /// <summary>
    /// A service marked installed has a live button, so it is marked in the change that gives the button something to do:
    /// that change wires the press in the inspector's section and takes its service out of this test.
    /// </summary>
    [Test]
    public void NoServiceIsInstalled_UntilItsCommandExists()
    {
        foreach (var service in ComputingServices.All)
        {
            Assert.That(service.Installed, Is.False, service.Label);
            Assert.That(service.State, Is.EqualTo("NOT INSTALLED"), service.Label);
            Assert.That(service.CardLine, Is.EqualTo($"{service.Label.ToUpperInvariant()} · NOT INSTALLED"));
        }

        Assert.That(ComputingService.NotInstalledTip, Is.EqualTo("Not installed yet."));
    }

    [Test]
    public void AnInstalledService_ReadsReady()
    {
        var simulation = ComputingServices.All[0] with { Installed = true };

        Assert.That(simulation.State, Is.EqualTo("READY"));
        Assert.That(simulation.CardLine, Is.EqualTo("SIMULATION · READY"));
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
