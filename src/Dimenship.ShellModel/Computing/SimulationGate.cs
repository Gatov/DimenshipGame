using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Computing;

/// <summary>
/// Whether SIMULATE can be pressed now (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 6): the one
/// answer behind the computer's button, a replay's and the log's link, so that no two of them can disagree. A simulation does not wait
/// in line for its micro-cores and stops no production: the player makes the room, and until then every button is off and says
/// why.
/// </summary>
public static class SimulationGate
{
    /// <summary>
    /// Why no simulation can be opened, or null when one can. <b>An open one never holds another</b>: the next one takes its place and
    /// its micro-cores, and no command is sent for that, so what is free does not matter. It says nothing of a trip having a
    /// field to fly, which is <see cref="PastFields"/>', nor of a vessel with no computer, which offers no simulation to hold.
    /// </summary>
    public static ServiceHold? Hold(WorldSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Computer is { SimulationOpen: false } computer && computer.SimulationNeeds > computer.Free
            ? SimulationWords.NoCoresFree(computer.SimulationNeeds, computer.Free)
            : null;
    }
}
