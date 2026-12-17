using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>
/// The press that unloads a Launch Pad's hold, read off the snapshot and thrown away. The pad's panel
/// and the demo's playthrough both press it, and each would otherwise work out for itself whether an
/// unload can go now.
/// <para>
/// There is no load any more, and nothing is kept back (launch holoscreen spec Decision 12). A
/// launch crews its craft from the hangar, so a pad has nothing to be loaded with, and a pad's hold
/// never holds a bot, so there is no bot for the next trip to keep.
/// </para>
/// <para>
/// It drafted the old rules' hand-queued transfers too, one per item, until queueing by hand went
/// with the plans (room programs plan, Task 12); the kernel's <see cref="SimulationEngine.UnloadPad"/>
/// makes the hauls now.
/// </para>
/// </summary>
public static class PadCargo
{
    /// <summary>
    /// The room programs' UNLOAD for a pad (room programs spec, Decision 7: the player's press), or null
    /// when it would be refused or do nothing: a pad not built, a hold with nothing free in it, or an
    /// unload still under way, which the kernel refuses (<see cref="SimulationEngine.UnloadPad"/>). Free
    /// stock only.
    /// <para>
    /// Any unfinished transfer out of the pad's hold counts as an unload under way: nothing else hauls
    /// out of a pad's hold. Without the check a caller pressing on every tick would collect a refusal
    /// on every tick.
    /// </para>
    /// </summary>
    public static UnloadPad? UnloadCommand(WorldSnapshot snapshot, ExecutorId pad)
    {
        var executor = snapshot.Executors.FirstOrDefault(e => e.Id == pad);
        if (executor is not { Built: true })
        {
            return null;
        }

        var hold = executor.LocalStorage;
        if (snapshot.Tasks.Any(t => t.State != TaskState.Complete && t.Action is Transfer { From: var from } && from == hold))
        {
            return null;
        }

        var cargo = snapshot.Storages.FirstOrDefault(s => s.Id == hold)?.Items ?? Array.Empty<ItemStock>();
        return cargo.Any(i => i.Amount - i.Held > 0) ? new UnloadPad(pad) : null;
    }
}
