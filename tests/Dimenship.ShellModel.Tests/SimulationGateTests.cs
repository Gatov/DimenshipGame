using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Computing;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// Whether SIMULATE can be pressed, which every button that opens a simulation asks
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 6).
/// </summary>
public class SimulationGateTests
{
    [Test]
    public void WhileItsCoresAreNotFree_ItIsHeld_AndSaysWhatHelps()
    {
        Assert.That(SimulationGate.Hold(Computers.With(inUse: 19_850)), Is.EqualTo(new ServiceHold(
            "NEEDS 8, 3.1 FREE",
            "NEEDS 8 MICRO-CORES, 3.1 FREE. HOLD AN ORDER TO FREE SOME.")));
    }

    [Test]
    public void ItNeedsExactlyItsCores_AndNoMore()
    {
        Assert.That(SimulationGate.Hold(Computers.With(inUse: 15_000)), Is.Null);
        Assert.That(SimulationGate.Hold(Computers.With(inUse: 15_001))?.State, Is.EqualTo("NEEDS 8, 7.9 FREE"));
    }

    /// <summary>A computer more than full has nothing free, and a sentence may not offer less than nothing.</summary>
    [Test]
    public void OverItsCapacity_NothingIsFree()
    {
        Assert.That(SimulationGate.Hold(Computers.With(inUse: 24_000))?.State, Is.EqualTo("NEEDS 8, 0.0 FREE"));
    }

    /// <summary>The open one's micro-cores are the next one's to use: another trip's SIMULATE and CHANGE CREW take its place.</summary>
    [Test]
    public void AnOpenSimulation_NeverHoldsAnother()
    {
        Assert.That(SimulationGate.Hold(Computers.With(inUse: 23_000, open: true)), Is.Null);
    }

    /// <summary>A vessel with no computer is offered no simulation at all, so there is nothing to hold.</summary>
    [Test]
    public void WithNoComputer_ThereIsNothingToHold()
    {
        Assert.That(SimulationGate.Hold(new Vessel().Engine.Snapshot with { Computer = null }), Is.Null);
    }

    /// <summary>
    /// A button that can be pressed does something: the kernel takes what the gate lets through. That the kernel refuses at the same
    /// amount the gate holds at (<see cref="ItNeedsExactlyItsCores_AndNoMore"/>) is the kernel's own test.
    /// </summary>
    [Test]
    public void WhatTheGateLetsThrough_TheKernelAccepts()
    {
        var vessel = new Vessel();
        Assert.That(SimulationGate.Hold(vessel.Engine.Snapshot), Is.Null, "a new vessel's computer is nearly idle");
        Assert.That(vessel.Engine.Execute(new OpenSimulation()), Is.InstanceOf<CommandAccepted>());
        Assert.That(SimulationGate.Hold(vessel.Engine.Snapshot), Is.Null, "while one is open");
    }

    /// <summary>
    /// The kernel keeps an open simulation's micro-cores until it is told, so the shell tells it once nothing of one is left:
    /// its setup closed, its trip closed or another feed shown in its place, or a save made with one open.
    /// </summary>
    [Test]
    public void ASimulationNobodyShows_IsForgotten()
    {
        var open = Computers.With(inUse: 12_000, open: true);
        Assert.That(SimulationGate.IsForgotten(open, setupOpen: false, playing: false), Is.True);
        Assert.That(SimulationGate.IsForgotten(open, setupOpen: true, playing: false), Is.False, "being set up");
        Assert.That(SimulationGate.IsForgotten(open, setupOpen: false, playing: true), Is.False, "its trip on screen, or behind another panel");
        Assert.That(SimulationGate.IsForgotten(open, setupOpen: true, playing: true), Is.False, "its crew being changed");

        Assert.That(SimulationGate.IsForgotten(Computers.With(inUse: 4_000), setupOpen: false, playing: false), Is.False, "none is open");
        Assert.That(SimulationGate.IsForgotten(open with { Computer = null }, setupOpen: false, playing: false), Is.False, "no computer");
    }
}
