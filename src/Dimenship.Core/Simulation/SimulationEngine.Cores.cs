using Dimenship.Core.Presentation;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The computer's part in play (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decisions 4 and 6): which
/// room may start its batch, and the simulation the player opens and closes. What is in use, and who is first, is
/// <see cref="CoreUse"/>'s to say.
/// </summary>
public sealed partial class SimulationEngine
{
    /// <summary>
    /// Whether a room with all its batch's first run takes may start it now. It asks once a tick until it may, from the tick
    /// written on the batch, and nobody passes the first in line: a small batch that did would keep a large one waiting for as
    /// long as small ones come.
    /// <para>
    /// <b>What has started is never stopped</b>, so a batch's later runs are not asked about. <b>One room may always work</b>:
    /// with none at work the first in line starts whatever is in use, and the computer reads over 100%. Without that, a long
    /// program or an open simulation could stop all production, and nothing on the screen would lead the player to it.
    /// </para>
    /// <para>
    /// <b>A scan never makes a room wait</b>: what it uses is asked for as if it were free (<see cref="ComputerReading.Spare"/>), and the scan
    /// stands still from the next tick where its share no longer fits.
    /// </para>
    /// </summary>
    private bool MayStart(FacilityInstance room, Batch batch)
    {
        if (batch.StartedLots > 0 || _cores.Read() is not { } computer)
        {
            return true;
        }

        batch.AskedAtTick ??= State.Clock.Tick;
        return _cores.FirstInLine() == room
            && (Archetype(room).CoresWorking <= computer.Spare
                || !State.Vessel.Facilities.Any(f => IsRoom(f) && _cores.IsWorking(f)));
    }

    /// <summary>Opens a simulation (<see cref="Simulation.OpenSimulation"/>): one fact in the state, which <see cref="CoreUse"/> counts.</summary>
    internal void OpenSimulation()
    {
        if (_cores.Read() is not { } computer)
        {
            throw new ArgumentException("This vessel has no computer.");
        }

        if (computer.SimulationOpen)
        {
            throw new ArgumentException("A simulation is already open.");
        }

        if (computer.SimulationNeeds > computer.Free)
        {
            throw new ArgumentException(
                $"A simulation needs {CoreText.Figure(computer.SimulationNeeds)} micro-cores and {CoreText.Reading(computer.Free)} are free.");
        }

        State.Vessel.Computer!.SimulationOpen = true;
        Snapshot = AfterCommand();
    }

    /// <summary>Closes it (<see cref="Simulation.CloseSimulation"/>).</summary>
    internal void CloseSimulation()
    {
        if (State.Vessel.Computer is not { SimulationOpen: true } computer)
        {
            throw new ArgumentException("No simulation is open.");
        }

        computer.SimulationOpen = false;
        Snapshot = AfterCommand();
    }
}
