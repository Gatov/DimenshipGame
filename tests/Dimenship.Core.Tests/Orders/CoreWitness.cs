using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// What random play holds the computer's line to
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decisions 3, 4 and 6), worked out from the content and from
/// what the world saves. It never asks <c>CoreUse</c>: a witness that did would agree with whatever that forgot to count.
/// </summary>
internal sealed class CoreWitness
{
    /// <summary>A room's batch as it stood before the tick.</summary>
    private readonly record struct Stood(Batch? Batch, bool Works, long? Asked);

    private readonly Dictionary<ExecutorId, Stood> _before = new();

    /// <summary>How many ticks some room waited in, and in how many of them more than one did.</summary>
    public (int Any, int Several) Waited { get; private set; }

    /// <summary>What the facilities, their programs and an open simulation use, with <paramref name="works"/> to say which rooms are at work.</summary>
    private static long InUse(SimulationEngine engine, ComputerDefinition computer, Func<FacilityInstance, bool> works)
    {
        var state = engine.State;
        var use = state.Vessel.Computer!.SimulationOpen ? computer.Simulation : 0;
        foreach (var facility in state.Vessel.Facilities.Where(f => f.Built))
        {
            var kind = Kind(engine, facility);
            use += kind.CoresStanding
                + (kind.Type == FacilityType.Extractor || works(facility) ? kind.CoresWorking : 0)
                + (facility.Program is { } program
                    ? computer.PerProgramStep * ProgramPath.All(state.ProgramOf(engine.Catalog, program)!.Rules).Count(s => s.Step is not TargetStage)
                    : 0);
        }

        return use;
    }

    /// <summary>
    /// What a scan uses beside <paramref name="others"/>: its whole share where that fits, and nothing where it does not. Only what the computer
    /// reads has it in. Everything else here is judged without it, because a scan gives way to a room and to a simulation.
    /// </summary>
    private static long ScanBeside(SimulationEngine engine, ComputerDefinition computer, long others) =>
        engine.State.Vessel.Computer!.ScanDone is not null && others + computer.Research <= computer.Capacity ? computer.Research : 0;

    private static bool Works(FacilityInstance room) => room.Batch is { StartedLots: > 0 };

    private static bool Waits(FacilityInstance room) => room.Batch is { StartedLots: 0, AskedAtTick: not null };

    private static FacilityArchetype Kind(SimulationEngine engine, FacilityInstance facility) => engine.Catalog.Facility(facility.Archetype)!;

    private static ComputerDefinition? ComputerOf(SimulationEngine engine) =>
        engine.State.Vessel.Computer is { } computer ? engine.Catalog.Computers.Single(c => c.Id == computer.Model) : null;

    /// <summary>Whether a simulation could be opened as the world stands, by the witness's own sum.</summary>
    public static bool MayOpen(SimulationEngine engine) =>
        ComputerOf(engine) is { } computer && !engine.State.Vessel.Computer!.SimulationOpen
        && InUse(engine, computer, Works) + computer.Simulation <= computer.Capacity;

    /// <summary>Why a room that reads <see cref="RoomWait.NoCores"/> could have started, or null when it does have to wait.</summary>
    public static string? FalseWait(SimulationEngine engine, FacilityInstance room)
    {
        if (ComputerOf(engine) is not { } computer || !Waits(room))
        {
            return "its batch asked no computer for anything";
        }

        var rooms = engine.State.Vessel.Facilities;
        var first = rooms.Where(Waits).MinBy(f => (f.Batch!.AskedAtTick, rooms.IndexOf(f)));
        return first != room || InUse(engine, computer, Works) + Kind(engine, room).CoresWorking > computer.Capacity
            ? null
            : "it is first in line and its micro-cores are free";
    }

    /// <summary>Looks at the world before a tick.</summary>
    public void Look(SimulationEngine engine)
    {
        _before.Clear();
        foreach (var room in engine.State.Vessel.Facilities)
        {
            _before[room.Id] = new Stood(room.Batch, Works(room), room.Batch?.AskedAtTick);
        }
    }

    /// <summary>What the tick since <see cref="Look"/> did that the rules do not allow, or null.</summary>
    public string? Judge(SimulationEngine engine)
    {
        if (ComputerOf(engine) is not { } computer)
        {
            return null;
        }

        var now = engine.State.Clock.Tick;
        var rooms = engine.State.Vessel.Facilities;
        var waiting = rooms.Where(Waits).ToList();
        Waited = (Waited.Any + (waiting.Count > 0 ? 1 : 0), Waited.Several + (waiting.Count > 1 ? 1 : 0));

        foreach (var room in waiting)
        {
            var since = BatchBefore(room) is { Asked: { } asked } ? asked : now;
            if (room.Batch!.AskedAtTick != since)
            {
                return $"{room.Id} has asked since tick {since} and its batch says {room.Batch.AskedAtTick}";
            }
        }

        // A batch is let go only as the tick ends, so a room that worked before it still had its micro-cores when the others were asked.
        var started = rooms.Where(r => Works(r) && BatchBefore(r) is not { Works: true }).ToList();
        bool WorkedInIt(FacilityInstance room) => Works(room) || _before[room.Id].Works;
        foreach (var room in started)
        {
            var since = BatchBefore(room)?.Asked ?? now;
            if (waiting.Find(w => (w.Batch!.AskedAtTick!.Value, rooms.IndexOf(w)).CompareTo((since, rooms.IndexOf(room))) < 0) is { } passed)
            {
                return $"{room.Id} started, asking since tick {since}, before {passed.Id}, which waits since {passed.Batch!.AskedAtTick}";
            }
        }

        var most = InUse(engine, computer, WorkedInIt);
        if (started.Count > 0 && most > computer.Capacity && rooms.Count(WorkedInIt) > 1)
        {
            return $"{started[^1].Id} started a batch with {most} of {computer.Capacity} micro-cores in use, beside another at work";
        }

        if (waiting.Find(w => BatchBefore(w) is { Asked: not null }) is { } idle && !rooms.Any(WorkedInIt))
        {
            return $"{idle.Id} waits for micro-cores while no room works";
        }

        var others = InUse(engine, computer, Works);
        var sum = others + ScanBeside(engine, computer, others);
        return engine.Snapshot.Computer?.InUse == sum ? null : $"the computer reads {engine.Snapshot.Computer?.InUse} in use, and it is {sum}";
    }

    /// <summary>A room as it stood before the tick, when it had the batch it has now.</summary>
    private Stood? BatchBefore(FacilityInstance room) =>
        _before[room.Id] is var stood && ReferenceEquals(stood.Batch, room.Batch) ? stood : null;
}
