using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>
/// The orders that load and unload a Launch Pad's hold, drafted from the snapshot and thrown away.
/// The pad's panel and the demo director both press them, and each would otherwise work out what a
/// pad lacks and what it should give back in its own way.
/// <para>
/// Not state, and not kernel commands: a load is an ordinary <see cref="OrderGoal"/>, so the planner
/// makes what the hold lacks and carries the rest through its own rules, and an unload is an
/// ordinary hand-queued transfer on the pad's return line. Nothing here reaches into the engine.
/// An order the kernel refuses is the kernel's to word; these only say what to ask for.
/// </para>
/// <para>
/// <see cref="Unload"/> keeps what the next trip to the same site needs. The demo's seventh beat
/// relaunches the craft straight after it lands, and an unload that cleared the hold of the bot
/// as well would make every relaunch wait on a reload the player never asked for.
/// </para>
/// <para>
/// <see cref="Load"/> and <see cref="Unload"/> net what is already under way, so they are
/// idempotent between presses. A pad's controls keep LOAD and UNLOAD offered while these are
/// non-empty, and the bot an accepted load ordered takes minutes to be made and carried; without
/// the netting, a presenter's second press in that window ordered a second bot, and a second
/// unload queued a second transfer of cargo the first was already moving. <see cref="Shortfall"/>
/// does not net: it answers whether the pad is ready to launch, and a bot still on its belt is
/// not aboard.
/// </para>
/// </summary>
public static class PadCargo
{
    /// <summary>
    /// What the pad's free stock (<c>Amount - Held</c>) lacks of the site's requirements, one entry
    /// per item in the order the site first names it, zeros omitted. Free, not present: a bot held
    /// for another plan cannot be launched (the kernel takes free stock only), so counting it
    /// would tell the player a pad was loaded that the launch would refuse. A site that names an
    /// item twice is read as the sum, as the launch reads it.
    /// <para>
    /// Not netted against what is on its way: this is the launch's question (is the pad ready?),
    /// and a launch takes only what is free in the hold now. <see cref="Load"/> nets it.
    /// </para>
    /// </summary>
    public static IReadOnlyList<ItemAmount> Shortfall(WorldSnapshot snapshot, StratumDefinition site, StorageId padHold)
    {
        var shortfall = new List<ItemAmount>();

        foreach (var need in site.Requires.GroupBy(r => r.Item, (item, amounts) => new ItemAmount(item, amounts.Sum(a => a.Quantity))))
        {
            var lacking = need.Quantity - Free(snapshot, padHold, need.Item);
            if (lacking > 0)
            {
                shortfall.Add(new ItemAmount(need.Item, lacking));
            }
        }

        return shortfall;
    }

    /// <summary>
    /// One order per shortfall item, delivering into the pad's hold. A plan makes what the hold
    /// lacks and carries the rest, through the planner's own rules; no second route to a hold is
    /// invented here.
    /// <para>
    /// Each shortfall less what unfinished transfers have still to deliver into the pad's hold
    /// (requested less moved); an open-ended transfer there covers it all. An order already
    /// placed is not a shortfall to order again, or the press that placed it stays offered and a
    /// second press orders a second bot. Items left at zero or below are omitted.
    /// </para>
    /// </summary>
    public static IReadOnlyList<OrderGoal> Load(WorldSnapshot snapshot, StratumDefinition site, StorageId padHold) =>
        Shortfall(snapshot, site, padHold)
            .Select(s => s with { Quantity = s.Quantity - Incoming(snapshot, padHold, s.Item) })
            .Where(s => s.Quantity > 0)
            .Select(s => new OrderGoal(s, padHold))
            .ToList();

    /// <summary>
    /// One hand-queued transfer per item the hold has free stock of, all of it, to the scenario's
    /// main hold, skipping the items <paramref name="keepFor"/> requires (null keeps nothing). It
    /// runs on the first built scenario route from the pad's hold to the main hold. The route's
    /// built-ness is read from the snapshot, not the scenario, because a line can be built
    /// mid-campaign and an order on one that is not yet built would be refused. With no such
    /// route, or nothing free to move, the list is empty. Free stock only: what a plan holds is
    /// that plan's, and moving it would starve the plan.
    /// <para>
    /// Less what unfinished transfers out of the pad's hold have still to load (requested less
    /// loaded); an open-ended one takes the item off the list. Free stock is still in the hold
    /// until the belt picks it up, so without this a second press queued a second transfer of the
    /// same cargo, which would then sit waiting on stock the first had taken.
    /// </para>
    /// </summary>
    public static IReadOnlyList<QueueTask> Unload(
        WorldSnapshot snapshot, Scenario scenario, StorageId padHold, StratumDefinition? keepFor)
    {
        var route = scenario.Routes.FirstOrDefault(r =>
            r.From == padHold
            && r.To == scenario.Hold
            && snapshot.Transports.Any(t => t.Id == r.Id && t.Built));
        if (route is null)
        {
            return Array.Empty<QueueTask>();
        }

        var kept = keepFor?.Requires.Select(r => r.Item).ToHashSet() ?? new HashSet<ItemId>();
        var hold = snapshot.Storages.FirstOrDefault(s => s.Id == padHold);
        var tasks = new List<QueueTask>();

        foreach (var stock in hold?.Items ?? Array.Empty<ItemStock>())
        {
            var free = stock.Amount - stock.Held - Outgoing(snapshot, padHold, stock.Id);
            if (free > 0 && !kept.Contains(stock.Id))
            {
                var move = new Transfer(stock.Id, free, padHold, scenario.Hold);
                tasks.Add(new QueueTask(new TaskScript(Array.Empty<Condition>(), move), route.Id));
            }
        }

        return tasks;
    }

    /// <summary>
    /// What unfinished transfers of <paramref name="item"/> into <paramref name="storage"/> have
    /// still to deliver. An open-ended transfer is read as covering everything.
    /// </summary>
    private static long Incoming(WorldSnapshot snapshot, StorageId storage, ItemId item) =>
        Remaining(snapshot, item, t => t.To == storage, task => task.MovedQuantity);

    /// <summary>
    /// What unfinished transfers of <paramref name="item"/> out of <paramref name="storage"/>
    /// have still to load. An open-ended transfer is read as taking everything.
    /// </summary>
    private static long Outgoing(WorldSnapshot snapshot, StorageId storage, ItemId item) =>
        Remaining(snapshot, item, t => t.From == storage, task => task.LoadedQuantity);

    private static long Remaining(
        WorldSnapshot snapshot, ItemId item, Func<Transfer, bool> matches, Func<TaskInstanceState, long> done)
    {
        long remaining = 0;
        foreach (var task in snapshot.Tasks)
        {
            if (task.State == TaskState.Complete || task.Action is not Transfer transfer
                || transfer.Item != item || !matches(transfer))
            {
                continue;
            }

            if (transfer.Quantity is not { } quantity)
            {
                return long.MaxValue;
            }

            remaining += Math.Max(0, quantity - done(task));
        }

        return remaining;
    }

    private static long Free(WorldSnapshot snapshot, StorageId storage, ItemId item) =>
        snapshot.Storages.FirstOrDefault(s => s.Id == storage)?.Items.FirstOrDefault(i => i.Id == item) is { } stock
            ? stock.Amount - stock.Held
            : 0;
}
