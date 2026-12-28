using Dimenship.Core.Simulation;
using Dimenship.Core.State.Save;
using NUnit.Framework;
using static Dimenship.Core.Tests.Simulation.CoreVessel;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The two commands that keep part of the computer busy with a simulation and free it again
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 6).
/// </summary>
public class SimulationCommandTests
{
    /// <summary>Three factories, 3.75 in use while idle, on a computer that draws 300 and 20 for each micro-core in use.</summary>
    private static SimulationEngine Vessel(long capacity) =>
        CoreVessel.Of(3).Computer(capacity, powerDraw: 300, powerPerCore: 20, perProgramStep: 50, simulation: 8_000).Engine();

    private static void Accepted(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    private static void Refused(SimulationEngine engine, Command command, string reason)
    {
        var before = WorldSave.Write(engine.Catalog, engine.State);
        var snapshot = engine.Snapshot;

        Assert.That((engine.Execute(command) as CommandRefused)?.Reason, Is.EqualTo(reason));
        Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(before));
        Assert.That(engine.Snapshot, Is.SameAs(snapshot));
    }

    [Test]
    public void OpeningASimulation_TakesItsCoresAtOnce()
    {
        var engine = Vessel(12_000);
        engine.Advance(1);
        Assert.That(engine.Snapshot.Energy.Draw, Is.EqualTo(375), "fixture");

        Accepted(engine, new OpenSimulation());

        var read = engine.Snapshot.Computer!;
        Assert.That((read.SimulationOpen, read.Simulation, read.InUse, read.PowerDraw), Is.EqualTo((true, 8_000L, 11_750L, 535L)), "while paused");
        engine.Advance(1);
        Assert.That(engine.Snapshot.Energy.Draw, Is.EqualTo(535));
    }

    [Test]
    public void ASimulation_TakesExactlyWhatIsFree_AndNoMore()
    {
        Accepted(Vessel(11_750), new OpenSimulation());
        Refused(Vessel(11_749), new OpenSimulation(), "A simulation needs 8 micro-cores and 7.9 are free.");
    }

    [Test]
    public void OpeningOne_WhileARoomHasItsCores_IsRefused_AndSaysWhatIsFree()
    {
        var engine = Vessel(12_000);
        Ordered(engine, A, 1);
        Until(engine, () => Runs(engine, A));

        Refused(engine, new OpenSimulation(), "A simulation needs 8 micro-cores and 4.2 are free.");
    }

    [Test]
    public void ACommandThatMakesNoSense_IsRefused()
    {
        var bare = CoreVessel.Of(1).Engine();
        Refused(bare, new OpenSimulation(), "This vessel has no computer.");
        Refused(bare, new CloseSimulation(), "No simulation is open.");

        var engine = Vessel(40_000);
        Refused(engine, new CloseSimulation(), "No simulation is open.");
        Accepted(engine, new OpenSimulation());
        Refused(engine, new OpenSimulation(), "A simulation is already open.");
    }

    /// <summary>Beside a twin with none open, the two worlds differ in that one fact and in the power it draws.</summary>
    [Test]
    public void AnOpenSimulation_TakesNoGameTime()
    {
        var engine = Vessel(40_000);
        var twin = Vessel(40_000);
        foreach (var world in new[] { engine, twin })
        {
            Ordered(world, A, 5);
        }

        Accepted(engine, new OpenSimulation());
        engine.Advance(1_000);
        twin.Advance(1_000);

        Assert.That(engine.Snapshot.Energy.Draw, Is.EqualTo(twin.Snapshot.Energy.Draw + 160));
        engine.State.Vessel.Energy.DrawLastTick -= 160;
        engine.State.Vessel.Computer!.PowerDrawLastTick -= 160;
        Accepted(engine, new CloseSimulation());
        Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(WorldSave.Write(twin.Catalog, twin.State)));
    }

    [Test]
    public void ClosingASimulation_LetsTheNextInLineStart()
    {
        var engine = Vessel(16_000);
        Accepted(engine, new OpenSimulation());
        Ordered(engine, A, 1);
        Ordered(engine, B, 1);
        Until(engine, () => Runs(engine, A));
        Assert.That(Room(engine, B).Wait, Is.EqualTo(RoomWait.NoCores), "fixture");

        Accepted(engine, new CloseSimulation());

        Assert.That(engine.Snapshot.Computer!.SimulationOpen, Is.False);
        engine.Advance(1);
        Assert.That((Runs(engine, A), Runs(engine, B)), Is.EqualTo((true, true)), "beside the one still at work");
    }
}
