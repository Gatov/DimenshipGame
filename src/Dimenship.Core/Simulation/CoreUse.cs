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
/// <param name="ResearchNeeds">What research will need (#142).</param>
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
    /// <summary>May be more than <see cref="Capacity"/>: one room may always work, whatever else is in use.</summary>
    public long InUse => Facilities + Programs + Simulation;

    /// <summary>Never below nothing, so that a sentence cannot offer a negative amount.</summary>
    public long Free => Math.Max(0, Capacity - InUse);
}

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
        var simulation = open ? computer.Simulation : 0;
        return new ComputerReading(
            computer.Id, computer.Capacity, facilities, programs, simulation, open, computer.Simulation, computer.Research,
            computer.DrawAt(facilities + programs + simulation));
    }
}
