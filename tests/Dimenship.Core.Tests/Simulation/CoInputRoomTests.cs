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

        // And it finishes: a run that starts has to be able to put its output down, and the buffer
        // is never over full by even one rounding unit, which a permille reading cannot see.
        // Fits of nothing asks exactly that: the occupancy is within FullVolume.
        var world = Collaborators.Over(Shipped.Catalog, state);
        for (var tick = 0; tick < 100 && !task.IsFinished; tick++)
        {
            engine.Advance(1);
            Assert.That(task.RunAwaitingDeposit, Is.False, "the run consumed its inputs and could not deposit");
            Assert.That(
                world.Storage.Fits(DefaultVessel.FactoryABuffer, Array.Empty<ItemAmount>()), Is.True,
                "the buffer is over full");
        }

        Assert.That(task.IsFinished, Is.True, "the run never completed");
        Assert.That(engine.Available(DefaultVessel.FactoryABuffer, DefaultVessel.RobotFrame), Is.EqualTo(25));
    }

    [Test]
    public void ABoundaryRun_StartsAndCompletes_WhenItsOutputFitsOnlyAsOneFlooredHolding()
    {
        // The buffer is full of ore, the run takes a third of it and makes one thing that is a
        // third of the buffer's volume, rounded: the occupancy after the run is exactly full, so
        // the run starts. Asking the deposit for the output's room the old way, a ceiling of the
        // output's volume against the floor of what is free, said no, and a run that had spent
        // its inputs sat awaiting deposit for good.
        var ore = new ItemId("m");
        var thing = new ItemId("x");
        var run = new SchematicId("m_to_x");
        var smelter = new ExecutorId("smelter");
        var buffer = new StorageId("smelter_buffer");
        var engine = new WorldBuilder()
            .Energy(100_000)
            .Item(ore, holdCapacity: 1_000_000_000)
            .Item(thing, holdCapacity: 3)
            .Storage(WorldBuilder.Hold)
            .Storage(buffer, StorageArchetype.FullHold, new ItemAmount(ore, 1_000_000_000))
            .Schematic(run, new ItemAmount(thing, 1), FacilityType.MatterReactor, inputs: new ItemAmount(ore, 333_333_333))
            .Producer(smelter, FacilityType.MatterReactor, run, storage: buffer)
            .Engine();

        var queued = (CommandAccepted)engine.Execute(new QueueTask(
            new TaskScript(Array.Empty<Condition>(), new Produce(run, 1)), smelter));
        var task = engine.State.Tasks.Task(queued.Tasks.Single())!;

        for (var tick = 0; tick < 20 && !task.IsFinished; tick++)
        {
            engine.Advance(1);
            Assert.That(task.RunAwaitingDeposit, Is.False, "the run consumed its inputs and could not deposit");
        }

        Assert.That(task.IsFinished, Is.True, "the run never completed");
        Assert.That(engine.Available(buffer, thing), Is.EqualTo(1));
    }
}
