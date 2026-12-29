using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// What one facility uses of the computer: its own share, and its program's. Two figures and not their sum, because a player
/// who trims a program looks for what that saved.
/// </summary>
public readonly record struct CoreShare(long Facility, long Program)
{
    public long Total => Facility + Program;
}

/// <summary>
/// The computer as it stands: what it has, what is in use and by what, and what it draws for that. Every amount of micro-cores
/// is in thousandths of one.
/// </summary>
/// <param name="Facilities">What the facilities use, their programs not counted.</param>
/// <param name="Programs">What the programs they run use.</param>
/// <param name="Simulation">What the open simulation uses, and 0 while none is.</param>
/// <param name="SimulationNeeds">What has to be free to open one.</param>
/// <param name="ResearchNeeds">What has to be free for a scan to work.</param>
/// <param name="PowerDraw">
/// What it draws at this use. The next tick pays it, so straight after a command it is ahead of the vessel's last draw.
/// </param>
public sealed record ComputerReading(
    ComputerId Model,
    long Capacity,
    long Facilities,
    long Programs,
    long Simulation,
    bool SimulationOpen,
    long SimulationNeeds,
    long ResearchNeeds,
    long PowerDraw)
{
    /// <summary>
    /// What the last tick charged for it, as a facility's and a line's draw is. A list of who draws takes this and not
    /// <see cref="PowerDraw"/>, or it would not add up to the vessel's draw after a command or a start.
    /// </summary>
    public long PowerDrawLastTick { get; init; }

    /// <summary>The scan under way, or null while none is.</summary>
    public ScanReading? Scan { get; init; }

    /// <summary>What the scan uses now, and 0 while it stands still or none is under way.</summary>
    public long Research { get; init; }

    /// <summary>May be more than <see cref="Capacity"/>: one room may always work, whatever else is in use.</summary>
    public long InUse => Facilities + Programs + Simulation + Research;

    /// <summary>
    /// What a room or a simulation could have, which is what the scan uses too, since the scan gives way to both. Counted against them, a
    /// scan would hold up a factory, and a sentence would tell the player to free what is already theirs. Never below nothing, so that a
    /// sentence cannot offer a negative amount.
    /// </summary>
    public long Free => Math.Max(0, Spare);

    /// <summary>
    /// What everything but the scan leaves, below nothing while a room works over the capacity. Whether a room may start, and whether the
    /// scan may work, compare with this and never with <see cref="Capacity"/> less <see cref="InUse"/>.
    /// </summary>
    internal long Spare => Capacity - (Facilities + Programs + Simulation);
}

/// <summary>
/// The scan under way: the ticks of work done, how many it takes, and whether it works on the next tick or stands still for want of
/// micro-cores.
/// </summary>
public sealed record ScanReading(long Done, long WorkTicks, bool Runs);

/// <summary>
/// What a room waits for on the computer: what its batch needs, what is free, and whether another room is before it in the
/// line. The last is said by the kernel, because enough may be free and the room still have to wait, or start on the next
/// tick, and the two figures alone look the same for both.
/// </summary>
public sealed record CoreWait(long Needs, long Free, bool AnotherIsFirst);

/// <summary>
/// The one sum of what is in use on the vessel's computer
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 3), asked by the tick, the snapshot, the line of
/// rooms and the commands alike. Worked out from the state each time and never stored, so nothing has to be given back by a
/// hold, a cancel or a changed program, and none can forget to.
/// </summary>
internal sealed class CoreUse(ContentCatalog catalog, WorldState state, Resolver resolve)
{
    /// <summary>The vessel's computer, or null for a vessel with none, where every other answer here is nothing.</summary>
    public ComputerDefinition? Computer => state.Vessel.Computer is { } computer ? catalog.Computer(computer.Model) : null;

    /// <summary>
    /// Whether a facility is at work, as the computer counts it. A room is from its batch's first run until the last is put
    /// down, the ticks between two runs included: counted run by run, the room declared first would take its micro-cores back
    /// every time, and the ones behind it would never start. A source no one commands always is, because the way back
    /// from any loss depends on it, and a pad never is.
    /// </summary>
    public bool IsWorking(FacilityInstance facility) =>
        facility.Built
        && (resolve.IsRoom(facility)
            ? facility.Batch is { StartedLots: > 0 }
            : resolve.Archetype(facility).Type != FacilityType.MissionDock);

    /// <summary>What a facility uses now. Nothing for an unbuilt one, and nothing on a vessel with no computer.</summary>
    public CoreShare Of(FacilityInstance facility)
    {
        if (!facility.Built || Computer is not { } computer)
        {
            return default;
        }

        var archetype = resolve.Archetype(facility);
        var steps = state.ProgramOf(catalog, facility) is { } program ? ProgramPath.Steps(program) : 0;
        return new CoreShare(
            archetype.CoresStanding + (IsWorking(facility) ? archetype.CoresWorking : 0),
            computer.PerProgramStep * steps);
    }

    /// <summary>
    /// Who starts next: of the built rooms whose batch has asked for micro-cores and not started, the one that has waited
    /// longest, and the one declared first of those that began on one tick. Null while nobody waits. Declaration order alone
    /// could leave the last factory waiting for ever.
    /// </summary>
    public FacilityInstance? FirstInLine()
    {
        FacilityInstance? first = null;
        long since = 0;
        foreach (var facility in state.Vessel.Facilities)
        {
            if (facility is { Built: true, Batch: { StartedLots: 0, AskedAtTick: { } asked } } && (first is null || asked < since))
            {
                (first, since) = (facility, asked);
            }
        }

        return first;
    }

    /// <summary>What a room that waits is waiting for, or null on a vessel with no computer.</summary>
    public CoreWait? WaitOf(FacilityInstance room) =>
        Read() is { } reading ? new CoreWait(resolve.Archetype(room).CoresWorking, reading.Free, FirstInLine() is { } first && first != room) : null;

    /// <summary>The computer as it stands, or null on a vessel with none.</summary>
    public ComputerReading? Read()
    {
        if (Computer is not { } computer)
        {
            return null;
        }

        long facilities = 0;
        long programs = 0;
        foreach (var facility in state.Vessel.Facilities)
        {
            var share = Of(facility);
            facilities += share.Facility;
            programs += share.Program;
        }

        var open = state.Vessel.Computer!.SimulationOpen;
        var others = new ComputerReading(
            computer.Id, computer.Capacity, facilities, programs, open ? computer.Simulation : 0, open, computer.Simulation, computer.Research,
            PowerDraw: 0)
        {
            PowerDrawLastTick = state.Vessel.Computer.PowerDrawLastTick,
        };

        // Last, since a scan works only with what everybody else leaves.
        var scan = state.Vessel.Computer.ScanDone is { } done
            ? new ScanReading(done, computer.Scan.WorkTicks, Runs: computer.Research <= others.Spare)
            : null;
        var reading = others with { Scan = scan, Research = scan is { Runs: true } ? computer.Research : 0 };
        return reading with { PowerDraw = computer.DrawAt(reading.InUse) };
    }
}
