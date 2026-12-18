using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Production;

/// <summary>
/// What a run draws. A room and a facility that is not a room charge a run by one rule
/// (<c>RunCharge</c>, <c>PowerRefused</c>, <c>Work</c>), so these tests run it on a facility that is not
/// a room (<c>commandable: false</c>) working its standing order, which starts a run every time the last
/// one ends and so counts runs exactly; a room runs only what an order asks for. A room's changeover
/// drawing its standing power and nothing else is <c>RoomTests</c>'.
/// </summary>
public class EnergyTests
{
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly ItemId Alloy = WorldBuilder.Alloy;
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly SchematicId Smelt = new("smelt");
    private static readonly ExecutorId Reactor = new("reactor");

    private static WorldBuilder Smelter(
        long effort,
        long energy,
        long workRate,
        long standingDraw = 0,
        long capacity = 1_000_000) =>
        new WorldBuilder()
            .Energy(capacity)
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 10_000))
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                effort: effort, energy: energy, inputs: new ItemAmount(Ore, 10))
            .Producer(
                Reactor, FacilityType.MatterReactor, Smelt,
                workRate: workRate, standingDraw: standingDraw, commandable: false);

    /// <summary>Total draw across <paramref name="ticks"/> ticks, one tick at a time.</summary>
    private static long DrawOver(SimulationEngine engine, int ticks)
    {
        var total = 0L;
        for (var i = 0; i < ticks; i++)
        {
            engine.Advance(1);
            total += engine.Snapshot.Energy.Draw;
        }

        return total;
    }

    [Test]
    public void AnIdleExecutor_DrawsExactlyItsStandingPower()
    {
        var engine = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor, energy: 5_000)
            .Producer(Reactor, FacilityType.MatterReactor, Smelt, standingDraw: 250)
            .Engine();

        engine.Advance(1);

        Assert.That(engine.Snapshot.Energy.Draw, Is.EqualTo(250));
        Assert.That(engine.Snapshot.Executors[0].PowerDraw, Is.EqualTo(250));
        Assert.That(engine.Snapshot.Executors[0].Status, Is.EqualTo(ExecutorStatus.NoTasksQueued));
    }

    [TestCase(100L, 100L, 1, TestName = "EnergyPerRun_effort_equals_rate")]
    [TestCase(250L, 100L, 3, TestName = "EnergyPerRun_effort_not_divisible_by_rate")]
    [TestCase(300L, 100L, 3, TestName = "EnergyPerRun_effort_divisible_by_rate")]
    [TestCase(90L, 7L, 13, TestName = "EnergyPerRun_awkward_ratio")]
    public void ACompletedRun_ChargesExactlyTheSchematicsEnergy(long effort, long workRate, int ticks)
    {
        // Whatever the effort-to-work-rate ratio, and however the proportional charge rounds on
        // the way, the total over a finished run is the schematic's energy to the unit. The
        // remainder settles on the final tick because that tick's cumulative work is the whole
        // effort — no special case, and no drift over thousands of runs.
        const long energyPerRun = 1_234;
        var engine = Smelter(effort, energyPerRun, workRate).Engine();

        var total = DrawOver(engine, ticks);

        Assert.That(engine.Available(Hold, Alloy), Is.EqualTo(1), "the run did finish");
        Assert.That(total, Is.EqualTo(energyPerRun));
    }

    [Test]
    public void ManyRuns_DoNotAccumulateRoundingError()
    {
        const long energyPerRun = 1_234;
        const int runs = 50;
        var engine = Smelter(effort: 250, energy: energyPerRun, workRate: 100).Engine();

        var total = DrawOver(engine, runs * 3);

        Assert.That(engine.Available(Hold, Alloy), Is.EqualTo(runs));
        Assert.That(total, Is.EqualTo(energyPerRun * runs));
    }

    [Test]
    public void APartlyDoneRun_HasChargedOnlyForTheWorkDone()
    {
        // 1,000 energy over 400 effort at 100 per tick: after one tick a quarter of the work is
        // done, so a quarter of the energy is spent — not all of it up front, and not none.
        var engine = Smelter(effort: 400, energy: 1_000, workRate: 100).Engine();

        engine.Advance(1);
        Assert.That(engine.Snapshot.Energy.Draw, Is.EqualTo(250));

        engine.Advance(1);
        Assert.That(engine.Snapshot.Energy.Draw, Is.EqualTo(250));
        Assert.That(engine.Available(Hold, Alloy), Is.EqualTo(0), "still mid-run");
    }

    [Test]
    public void AProductionChargeThatWouldExceedCapacity_IsRefusedAndTheRunHolds()
    {
        // The run is already under way and its inputs are spent, so voiding it would destroy
        // them. It postpones and picks up exactly where it stopped when power frees up.
        var hog = new ExecutorId("hog");
        var mine = new SchematicId("mine");

        var engine = new WorldBuilder()
            .Energy(10_000)
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 1_000))
            // Listed first, so it claims power first.
            .Schematic(mine, new ItemAmount(Ore, 1), FacilityType.Extractor, effort: 200, energy: 18_000)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                effort: 200, energy: 4_000, inputs: new ItemAmount(Ore, 10))
            .Producer(hog, FacilityType.Extractor, mine, commandable: false)
            .Producer(Reactor, FacilityType.MatterReactor, Smelt, commandable: false)
            .Engine();

        engine.Advance(1);

        var refinery = engine.Snapshot.Executors.Single(e => e.Id == Reactor);
        Assert.That(refinery.BlockReason, Is.EqualTo(PostponeReason.InsufficientEnergy));
        Assert.That(engine.Snapshot.Energy.StarvedTicks, Is.EqualTo(1));
        Assert.That(engine.Available(Hold, Ore), Is.EqualTo(990), "its inputs were taken and are not lost");

        var task = engine.Snapshot.Tasks.Where(t => t.Action is Produce).Single(t => t.Executor == Reactor);
        Assert.That(task.State, Is.EqualTo(TaskState.Postponed));

        // Once there is power for both, the refinery completes the run it held.
        engine.State.Vessel.Energy.Capacity = 20_000;
        engine.Advance(2);
        Assert.That(engine.Available(Hold, Alloy), Is.EqualTo(1));
    }

    [Test]
    public void DrawNeverExceedsCapacity_OverALongRun()
    {
        var engine = Shipped.Engine();

        for (var i = 0; i < 500; i++)
        {
            engine.Advance(1);
            Assert.That(
                engine.Snapshot.Energy.Draw,
                Is.LessThanOrEqualTo(engine.Snapshot.Energy.Capacity));
        }
    }
}
