using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Orders;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// A vessel of factories that press one alloy out of one ore, each from a buffer of its own a tick away from the hold, for the
/// tests of the computer's micro-cores. A factory uses 1 standing, 4 while it works and 0.25 for the five steps of Basic, so
/// 1.25 idle and 5.25 at work. A run makes one alloy, takes ten ticks and draws 100 a tick.
/// </summary>
internal static class CoreVessel
{
    public static readonly ItemId Ore = WorldBuilder.Ore;
    public static readonly ItemId Alloy = WorldBuilder.Alloy;
    public static readonly StorageId Hold = WorldBuilder.Hold;
    public static readonly SchematicId Press = new("press");
    public static readonly ExecutorId A = Factory(0);
    public static readonly ExecutorId B = Factory(1);
    public static readonly ExecutorId C = Factory(2);
    public const long RunTicks = 10;
    public const long Idle = 1_250;
    public const long Working = 5_250;

    public static ExecutorId Factory(int index) => new($"factory_{(char)('a' + index)}");

    /// <summary>The factories and no computer; a test adds the one it is about.</summary>
    public static WorldBuilder Of(int factories) => WhereEachUses(Enumerable.Repeat(4_000L, factories).ToArray());

    /// <summary>The same, a factory for each of these working shares.</summary>
    public static WorldBuilder WhereEachUses(params long[] working)
    {
        var world = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 500_000))
            .Schematic(Press, new ItemAmount(Alloy, 1_000), FacilityType.Factory, energy: 1_000, inputs: new ItemAmount(Ore, 1_000));
        for (var i = 0; i < working.Length; i++)
        {
            var id = Factory(i);
            var buffer = new StorageId($"{id}_buffer");
            world.Storage(buffer)
                .Producer(id, FacilityType.Factory, Press, runTicks: RunTicks, storage: buffer, coresStanding: 1_000, coresWorking: working[i])
                .Transport(new ExecutorId($"{id}_feed"), Hold, buffer, 1_000_000)
                .Transport(new ExecutorId($"{id}_out"), buffer, Hold, 1_000_000);
        }

        return world;
    }

    /// <summary>Orders so many runs of the alloy in one factory.</summary>
    public static Order Ordered(SimulationEngine engine, ExecutorId factory, int runs) =>
        OrderEngine.Order(engine, Alloy, runs * 1_000, Press, factory);

    public static FacilityInstance Room(SimulationEngine engine, ExecutorId id) =>
        engine.State.Vessel.Facilities.Single(f => f.Id == id);

    /// <summary>Whether a run is in progress in a factory.</summary>
    public static bool Runs(SimulationEngine engine, ExecutorId id) => Room(engine, id).Current is not null;

    /// <summary>Plays a tick at a time until a condition holds, and answers how many ticks that took.</summary>
    public static int Until(SimulationEngine engine, Func<bool> reached, int within = 200)
    {
        var ticks = 0;
        for (; !reached(); ticks++)
        {
            Assert.That(ticks, Is.LessThan(within), "fixture: never reached");
            engine.Advance(1);
        }

        return ticks;
    }
}
