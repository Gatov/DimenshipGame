using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// Room for a run's output in a facility's own buffer, on the shipped vessel
/// (<c>docs/superpowers/specs/2026-12-16-co-input-room-design.md</c>). The kernel's room rule is
/// pinned on made-up items in <see cref="StorageMathTests"/>; these say what it does to the real
/// chain.
/// </summary>
public class CoInputRoomTests
{
    [Test]
    public void AssembleFrames_StartsInAFactoryBufferFullOfModules()
    {
        // Fifty modules and the twenty-five frames they become take the same volume, so the run
        // leaves a full buffer exactly as full. Subtracting the inputs' floored volume and then
        // asking for frames by the leftover answered twenty-four, and a factory whose feed had
        // filled its buffer with modules waited for room that the run itself was about to free.
        var state = Shipped.State();
        var buffer = state.Vessel.Storages.Single(s => s.Id == DefaultVessel.FactoryABuffer);
        buffer.Stock.Clear();
        buffer.Stock.Add(new StoredItem(DefaultVessel.Module, 3_000));
        var engine = new SimulationEngine(Shipped.Catalog, state);
        Assert.That(engine.FillPermille(DefaultVessel.FactoryABuffer), Is.EqualTo(1_000), "fixture: a full buffer");

        var queued = (CommandAccepted)engine.Execute(new QueueTask(
            new TaskScript(Array.Empty<Condition>(), new Produce(DefaultVessel.AssembleFrames, 1)),
            DefaultVessel.FactoryA));
        var task = state.Tasks.Task(queued.Tasks.Single())!;
        var switchOver = Shipped.Catalog.Facility(new FacilityArchetypeId("factory"))!.SwitchOverTicks;

        for (var tick = 0; tick <= switchOver + 2 && task.FirstStartedAtTick is null; tick++)
        {
            engine.Advance(1);
            Assert.That(engine.FillPermille(DefaultVessel.FactoryABuffer), Is.LessThanOrEqualTo(1_000));
        }

        Assert.That(task.FirstStartedAtTick, Is.Not.Null, "the run never started in a full buffer");
        Assert.That(engine.FillPermille(DefaultVessel.FactoryABuffer), Is.LessThanOrEqualTo(1_000));
    }
}
