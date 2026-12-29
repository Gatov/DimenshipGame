using System.Reflection;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.State;

/// <summary>
/// The rules that keep state from becoming a second rulebook, asserted rather than remembered.
/// Each of them fails quietly if left to discipline, and each is expensive to undo once a save
/// format has shipped carrying the mistake.
/// </summary>
public class WorldStateTests
{
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly ItemId Alloy = WorldBuilder.Alloy;
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly SchematicId Smelt = new("smelt");
    private static readonly ExecutorId Refinery = new("refinery");

    [Test]
    public void NoStateType_HoldsAContentRecord()
    {
        // State stores ids and deltas, never definitions. A label or a work rate copied onto an
        // instance means a change in content never reaches an existing save — and the copy is
        // authoritative from that moment on, which is the whole failure.
        //
        // Ids are the exception: they are how state refers to content at all. A bot's build is the other, by name: which
        // fitting is in which socket is what this world did with its bot, and the type lives with the content only because
        // a basic set is written in it too. ABuild_HoldsIdsAndNamesOnly keeps it from ever carrying a definition in.
        var content = typeof(ContentCatalog).Assembly.GetTypes()
            .Where(t => t.Namespace == "Dimenship.Core.Content" && !IsId(t) && !BuildTypes.Contains(t))
            .ToHashSet();

        var offenders = new List<string>();

        // The whole subtree, not just the root namespace: the save DTOs sit under State/Save and
        // are exactly where a content record would be most tempting and most damaging.
        foreach (var type in typeof(WorldState).Assembly.GetTypes()
            .Where(t => t.Namespace?.StartsWith("Dimenship.Core.State", StringComparison.Ordinal) == true))
        {
            foreach (var property in type.GetProperties(
                BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
            {
                foreach (var named in Unwrap(property.PropertyType))
                {
                    if (content.Contains(named))
                    {
                        offenders.Add($"{type.Name}.{property.Name} is a {named.Name}");
                    }
                }
            }
        }

        Assert.That(offenders, Is.Empty);
    }

    private static readonly Type[] BuildTypes = { typeof(BotBuild), typeof(SocketFitting) };

    /// <summary>What lets a build through the guard above: it says which parts, by id and socket name, and nothing a part is.</summary>
    [Test]
    public void ABuild_HoldsIdsAndNamesOnly()
    {
        var held = BuildTypes
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            .Select(p => (Name: $"{p.DeclaringType!.Name}.{p.Name}", p.PropertyType))
            .ToList();

        Assert.That(held, Is.EquivalentTo(new[]
        {
            ("BotBuild.Frame", typeof(ItemId)),
            ("BotBuild.Sockets", typeof(IReadOnlyList<SocketFitting>)),
            ("SocketFitting.Socket", typeof(string)),
            ("SocketFitting.Fitting", typeof(FittingId?)),
            ("SocketFitting.Broken", typeof(bool)),
        }));
    }

    [Test]
    public void ARenamedArchetype_ChangesWhatTheSnapshotShows()
    {
        // The catalog is the rulebook and the state is this world, so a label lives in exactly one
        // of them. Rebalancing or retitling a machine in content has to reach a campaign already
        // in progress.
        var builder = new WorldBuilder()
            .Item(Ore)
            .Storage(Hold)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor)
            .Producer(Refinery, FacilityType.MatterReactor, Smelt);

        var state = builder.State();
        var original = builder.Catalog();
        var renamed = original with
        {
            Facilities = original.Facilities
                .Select(f => f with { Label = "Refinery Mk. II" })
                .ToList(),
        };

        Assert.That(
            new SimulationEngine(original, state).Snapshot.Executors.Single().Label,
            Is.EqualTo("refinery"));
        Assert.That(
            new SimulationEngine(renamed, state).Snapshot.Executors.Single().Label,
            Is.EqualTo("Refinery Mk. II"));
    }

    [Test]
    public void AFacilityThePlayerRenamed_KeepsItsOwnName()
    {
        // The other half of the same rule: an override is a delta the player made, and content
        // moving underneath it must not overwrite what they chose.
        var builder = new WorldBuilder()
            .Item(Ore)
            .Storage(Hold)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor)
            .Producer(Refinery, FacilityType.MatterReactor, Smelt);

        var state = builder.State();
        state.Vessel.Facilities.Single().NameOverride = "Old Faithful";

        Assert.That(
            new SimulationEngine(builder.Catalog(), state).Snapshot.Executors.Single().Label,
            Is.EqualTo("Old Faithful"));
    }

    [Test]
    public void AnUpgradedMachine_ChangesExecutionWithoutTouchingTheSchematic()
    {
        // A machine's run is its archetype's and is read at the point of use, so a faster one reaches a world already
        // seeded, and the schematic and the task in flight are never rewritten. The refinery is a passive
        // source on a standing order, the one facility that runs without an order.
        var builder = new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 1_000))
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 1))
            .Producer(Refinery, FacilityType.MatterReactor, Smelt, runTicks: 4, commandable: false);

        var plain = builder.Engine();
        plain.Advance(8);

        var catalog = builder.Catalog();
        var machine = catalog.Facilities.Single();
        var upgraded = catalog with { Facilities = new[] { machine with { Run = machine.Run!.Value with { Ticks = 2 } } } };
        var faster = new SimulationEngine(upgraded, builder.State());
        faster.Advance(8);

        Assert.That(plain.Available(Hold, Alloy), Is.EqualTo(2), "four ticks a run");
        Assert.That(faster.Available(Hold, Alloy), Is.EqualTo(4), "half the ticks, twice the runs");
        Assert.That(
            faster.Catalog.Schematics.Get(Smelt),
            Is.SameAs(catalog.Schematics.Get(Smelt)),
            "the schematic was rewritten to express an upgrade");
    }

    [Test]
    public void AFinishedTask_LeavesItsExecutorsQueue()
    {
        // The registry keeps its body inside the retired window so the console still has something
        // to say about it, but the queue is what the executor evaluates every tick and a finished
        // task has no business in it. A scenario's standing haul of a stated quantity is the task that
        // finishes off a queue now: a passive source's standing order never finishes, and a room's
        // jobs and hauls are in no queue.
        var buffer = new StorageId("buffer");
        var line = new ExecutorId("line");
        var engine = new WorldBuilder()
            .Item(Ore)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, 100))
            .Storage(buffer)
            .Transport(line, Hold, buffer, throughputPerTick: 10)
            .Transfer(Ore, 20, Hold, buffer, line)
            .Engine();

        engine.Advance(100);

        var transport = engine.State.Vessel.Transports.Single();

        Assert.That(transport.Queue, Is.Empty);
        Assert.That(engine.State.Tasks.Retired, Has.Count.EqualTo(1));
        Assert.That(
            engine.State.Tasks.All.Single(t => t.IsTransfer).State,
            Is.EqualTo(TaskState.Complete),
            "the body is still readable inside the window");
    }

    [Test]
    public void TheRootCauseOrder_IsDeclaredOnce_AndPicksTheStrongestReason()
    {
        // "Root cause" is the highest-priority explanation among several true ones, and two panels
        // disagreeing about why a factory is stalled is the small lie the base graph refuses.
        var reasons = new[]
        {
            PostponeReason.InsufficientSourceMaterial,
            PostponeReason.SafetyLock,
            PostponeReason.InsufficientEnergy,
        };

        Assert.That(PostponeReasons.RootCause(reasons), Is.EqualTo(PostponeReason.SafetyLock));
        Assert.That(PostponeReasons.RootCause(Array.Empty<PostponeReason>()), Is.Null);
        Assert.That(
            PostponeReasons.Priority(PostponeReason.SafetyLock),
            Is.LessThan(PostponeReasons.Priority(PostponeReason.InsufficientSourceMaterial)));
    }

    private static bool IsId(Type type) => type.IsValueType && type.Name.EndsWith("Id");

    /// <summary>Every named type a property's type mentions, including the ones inside a list.</summary>
    private static IEnumerable<Type> Unwrap(Type type)
    {
        yield return type;

        if (type.IsGenericType)
        {
            foreach (var argument in type.GetGenericArguments())
            {
                foreach (var inner in Unwrap(argument))
                {
                    yield return inner;
                }
            }
        }
    }
}
