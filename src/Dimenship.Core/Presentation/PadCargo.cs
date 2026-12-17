using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>
/// The order that unloads a Launch Pad's hold, drafted from the snapshot and thrown away. The
/// pad's panel and the demo's playthrough both press it, and each would otherwise work out what a
/// pad should give back in its own way.
/// <para>
/// Not state, and not a kernel command: an unload is an ordinary hand-queued transfer on the pad's
/// return line. Nothing here reaches into the engine. An order the kernel refuses is the kernel's
/// to word; this only says what to ask for.
/// </para>
/// <para>
/// There is no load any more, and nothing is kept back (launch holoscreen spec Decision 12). A
/// launch crews its craft from the hangar, so a pad has nothing to be loaded with, and a pad's hold
/// never holds a bot, so there is no bot for the next trip to keep. The keep rule this once had
/// kept the site's bot on the pad so a relaunch did not wait on a reload.
/// </para>
/// <para>
/// <see cref="Unload"/> nets what is already under way, so it is idempotent between presses. A
/// pad's controls keep UNLOAD TO HOLD offered while it is non-empty, and the belt takes many
/// ticks to load the cargo; without the netting, a second unload queued a second transfer of
/// cargo the first was already moving.
/// </para>
/// </summary>
public static class PadCargo
{
    /// <summary>
    /// One hand-queued transfer per item the hold has free stock of, all of it, to the scenario's
    /// main hold. It runs on the first built scenario route from the pad's hold to the main hold.
    /// The route's built-ness is read from the snapshot, not the scenario, because a line can be
    /// built mid-campaign and an order on one that is not yet built would be refused. With no such
    /// route, or nothing free to move, the list is empty. Free stock only: what a plan holds is
    /// that plan's, and moving it would starve the plan.
    /// <para>
    /// Less what unfinished transfers out of the pad's hold have still to load (requested less
    /// loaded); an open-ended one takes the item off the list. Free stock is still in the hold
    /// until the belt picks it up, so without this a second press queued a second transfer of the
    /// same cargo, which would then sit waiting on stock the first had taken.
    /// </para>
    /// </summary>
    public static IReadOnlyList<QueueTask> Unload(WorldSnapshot snapshot, Scenario scenario, StorageId padHold)
    {
        var route = scenario.Routes.FirstOrDefault(r =>
            r.From == padHold
            && r.To == scenario.Hold
            && snapshot.Transports.Any(t => t.Id == r.Id && t.Built));
        if (route is null)
        {
            return Array.Empty<QueueTask>();
        }

        var hold = snapshot.Storages.FirstOrDefault(s => s.Id == padHold);
        var tasks = new List<QueueTask>();

        foreach (var stock in hold?.Items ?? Array.Empty<ItemStock>())
        {
            var free = stock.Amount - stock.Held - Outgoing(snapshot, padHold, stock.Id);
            if (free > 0)
            {
                var move = new Transfer(stock.Id, free, padHold, scenario.Hold);
                tasks.Add(new QueueTask(new TaskScript(Array.Empty<Condition>(), move), route.Id));
            }
        }

        return tasks;
    }

    /// <summary>
    /// The room programs' UNLOAD for a pad (room programs spec, Decision 7: the player's press), or null
    /// when it would be refused or do nothing: a pad not built, a hold with nothing free in it, or an
    /// unload still under way, which the kernel refuses (<see cref="SimulationEngine.UnloadPad"/>). Free
    /// stock only, as <see cref="Unload"/> reads it. Beside <see cref="Unload"/>, which queues the old
    /// rules' hand transfers, until the shell's pad panel presses this one (room programs plan, Task 10).
    /// <para>
    /// Any unfinished transfer out of the pad's hold counts as an unload under way: in a world of orders
    /// nothing else hauls out of a pad's hold, and in a world of plans an unload queued by hand is one.
    /// Without the check a caller pressing on every tick would collect a refusal on every tick.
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

    /// <summary>
    /// What unfinished transfers of <paramref name="item"/> out of <paramref name="storage"/>
    /// have still to load. An open-ended transfer is read as taking everything.
    /// </summary>
    private static long Outgoing(WorldSnapshot snapshot, StorageId storage, ItemId item)
    {
        long remaining = 0;
        foreach (var task in snapshot.Tasks)
        {
            if (task.State == TaskState.Complete || task.Action is not Transfer transfer
                || transfer.Item != item || transfer.From != storage)
            {
                continue;
            }

            if (transfer.Quantity is not { } quantity)
            {
                return long.MaxValue;
            }

            remaining += Math.Max(0, quantity - task.LoadedQuantity);
        }

        return remaining;
    }
}
