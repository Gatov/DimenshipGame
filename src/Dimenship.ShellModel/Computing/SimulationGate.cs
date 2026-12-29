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

    /// <summary>
    /// Whether the kernel holds a simulation open that the player no longer has: its setup is not up, and its trip is not
    /// playing, on screen or behind another panel of the console. <b>This is the one reason a simulation is closed</b>, whichever way the
    /// player left it. A command sent from each way out instead would be forgotten in the next one added, and the micro-cores would
    /// stay taken with nothing on screen to give them back. A save made with one open is closed by it too, since which trip it was is
    /// not saved.
    /// </summary>
    public static bool IsForgotten(WorldSnapshot snapshot, bool setupOpen, bool playing)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Computer is { SimulationOpen: true } && !setupOpen && !playing;
    }
}
