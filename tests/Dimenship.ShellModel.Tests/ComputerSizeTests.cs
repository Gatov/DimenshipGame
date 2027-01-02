using Dimenship.Core.Simulation;
using Dimenship.Core.State.Save;
using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The first computer against the vessel the demo leaves
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 8). Its capacity is no figure to get right once: a
/// facility, a program or a simulation that changes in content moves what it should be, and this says to what.
/// </summary>
public class ComputerSizeTests
{
    [Test]
    public void TheFirstComputer_IsSizedByItsRule()
    {
        var world = WorldSave.Read(DemoCheckpointsTests.Recorded()[^1].World, Vessel.Catalog, new[] { Vessel.Campaign });
        var snapshot = new SimulationEngine(Vessel.Catalog, world.State!).Snapshot;
        var computer = Vessel.Catalog.Computer(snapshot.Computer!.Model)!;

        // Every facility at work at once, whether or not play does that, so a demo played another way still fits.
        var all = snapshot.Executors.Where(e => e.Built).Sum(e =>
        {
            var kind = Vessel.Catalog.Facility(e.Archetype)!;
            return kind.CoresStanding + kind.CoresWorking + e.Cores!.Value.Program;
        });

        var larger = Math.Max(computer.Simulation, computer.Research);
        var least = ((all + larger) * 11 + 9) / 10;
        var most = Math.Min(((all + larger) * 11 + 10_000 - 1) / 10, all + computer.Simulation + computer.Research - 1);
        Assert.That(computer.Capacity, Is.InRange(least, most),
            $"The demo's facilities use {all} at work together, and a simulation or research {larger} beside them. With a tenth to spare, "
            + $"and not enough for both, '{computer.Id}' may have a capacity from {least} to {most} in computers.json.");
    }

    /// <summary>
    /// The demo runs on one computer with nothing spent on it but its own work, so a wait there is a beat that takes longer than it
    /// was planned to. Its last beat opens at the tick <c>TheDemo_PlaysThrough_WithNoCheckpointsTickMoved</c> has.
    /// </summary>
    [Test]
    public void NoBeatOfTheDemo_WaitsForCores()
    {
        var waited = new List<string>();
        var last = 0L;

        DemoPlaythrough.Run(new Vessel(Vessel.Campaign).Engine, Vessel.Catalog, PublisherDemo.CreateDirector(),
            entered => last = entered.Engine.Snapshot.Tick,
            (director, seen) => waited.AddRange(seen.Snapshot.Executors
                .Where(e => e.Room?.Wait == RoomWait.NoCores)
                .Select(e => $"{director.Current.Id}: {e.Id} at tick {seen.Snapshot.Tick}")));

        Assert.That(waited, Is.Empty);
        Assert.That(last, Is.EqualTo(2_755));
    }
}
