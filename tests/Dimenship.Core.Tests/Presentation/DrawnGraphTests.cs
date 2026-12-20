using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// What the base graph draws of the shipped vessel (unfinished vessel spec, Decision 8): every
/// line and clamp once its hull is ready, and before that only what a ready space can carry,
/// plus the one line a space being prepared is fed by.
/// </summary>
public class DrawnGraphTests
{
    private static readonly ExecutorId ReactorB = new("reactor_b");
    private static readonly ExecutorId DockA = new("dock_a");
    private static readonly ExecutorId DockB = new("dock_b");

    [Test]
    public void TheVessel_OpensWithEightLines()
    {
        var engine = Shipped.Engine();

        var lines = DrawnGraph.Lines(engine.Snapshot);

        // Six lines of the working vessel, plus Pad 1's two. Reactor Alpha's two treatment lines made
        // ten until they went with the hardening of blanks.
        Assert.That(lines, Has.Count.EqualTo(8));
        Assert.That(lines.Select(l => l.Value), Does.Not.Contain("reactor_b_feed"));
        Assert.That(lines.Select(l => l.Value), Does.Not.Contain("factory_link_ab"),
            "an interconnect ends at a bare slot, so it is not drawn whether or not it is built");
    }

    [Test]
    public void PreparingASpace_DrawsItsSupplyLine_AndNothingElse()
    {
        var engine = Shipped.Engine();
        var before = DrawnGraph.Lines(engine.Snapshot);

        Assert.That(engine.Execute(new PrepareSpace(ReactorB)), Is.InstanceOf<CommandAccepted>());
        var after = DrawnGraph.Lines(engine.Snapshot);

        Assert.That(after, Has.Count.EqualTo(9));
        Assert.That(after.Except(before).Select(l => l.Value), Is.EqualTo(new[] { "reactor_b_feed" }));
    }

    [Test]
    public void ASpaceMadeReady_DrawsTheLinesThatReachIt()
    {
        var engine = Shipped.Engine();
        engine.Execute(new PrepareSpace(ReactorB));
        var slot = engine.State.Vessel.Facilities.Single(f => f.Id == ReactorB);

        slot.Space.State = SpaceState.Ready;
        foreach (var line in engine.State.Vessel.Transports.Where(
                     t => t.From == slot.LocalStorage || t.To == slot.LocalStorage))
        {
            line.Built = true;
        }

        engine.Advance(1);
        var drawn = DrawnGraph.Lines(engine.Snapshot);

        Assert.That(drawn.Count, Is.GreaterThan(9), "the reactor's other lines are drawn once it is ready");
        Assert.That(drawn.Select(l => l.Value), Does.Contain("reactor_b_feed"));
    }

    [Test]
    public void AReadyHull_DrawsEveryLine()
    {
        var engine = Shipped.ReadyEngine();

        var lines = DrawnGraph.Lines(engine.Snapshot);

        Assert.That(lines, Is.EquivalentTo(engine.Snapshot.Transports.Select(t => t.Id)));
        Assert.That(engine.Snapshot.Transports.Any(t => !t.Built), Is.True,
            "fixture: the vessel has unbuilt lines, and they are drawn all the same");
    }

    [Test]
    public void AClamp_IsDrawnOnlyWhenItsDocksSpaceIsReady()
    {
        var engine = Shipped.Engine();
        var snapshot = engine.Snapshot;

        Assert.That(DrawnGraph.Clamp(snapshot.Executors.Single(e => e.Id == DockA)), Is.True);
        Assert.That(DrawnGraph.Clamp(snapshot.Executors.Single(e => e.Id == DockB)), Is.False, "bare");

        engine.Execute(new PrepareSpace(DockB));

        Assert.That(DrawnGraph.Clamp(engine.Snapshot.Executors.Single(e => e.Id == DockB)), Is.False,
            "preparing is not ready, and a clamp holds a craft on hull that is not there yet");
    }
}
