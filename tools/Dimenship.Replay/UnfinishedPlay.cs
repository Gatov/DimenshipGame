using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Replay;

/// <summary>
/// A way of playing the unfinished vessel through
/// (<c>docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md</c>, "How we know it works"), by
/// the room programs (<c>docs/superpowers/specs/2026-12-16-room-programs-design.md</c>): build the
/// first pad, make a miner, fly it, bring the cargo home, and prepare and build the script's
/// <see cref="ReplayScript.BuildOrder"/> one slot at a time. Two are measured, and they differ only
/// in <paramref name="restTicks"/>: <i>attentive</i> relaunches the craft as soon as its hold is
/// unloaded, and <i>relaxed</i> waits ten minutes between trips.
/// <para>
/// These are the policy's moves and not scripted commands because none of them has a tick an author
/// could write down: "as soon as the craft is unloaded" depends on everything before it, so a script
/// that tried would measure its author's guesses and not the prices. Each tick, it does whatever
/// applies of these, in this order, each through <see cref="ControllerContext.Execute"/> or
/// <see cref="ControllerContext.Order"/> and so each counted as an intervention:
/// </para>
/// <list type="number">
/// <item>Pad 1 unbuilt with no order for its unit under way: order it built.</item>
/// <item>Fewer miners than wanted, none being made: order one. One is wanted until the hold has
/// <see cref="SecondMinerAt"/> of the mined material free, and two from then on. With no miner, no
/// mined material and no metals, the order plans on the reactor's synthesis from hydrogen by itself
/// (<c>2026-12-16-kilogram-economy-design.md</c>, Decision 5).</item>
/// <item>A delivered trip's cargo in the pad's hold: UNLOAD it (Decision 7, the player's press).</item>
/// <item>The pad idle, and its hold empty for <paramref name="restTicks"/> since it emptied: launch
/// with as many free miners as the site and two allow.</item>
/// <item>Once Pad 1 is built, the first facility of the build order not yet built: prepare its space
/// when bare, order everything its space still owes in one order (the projection offers the whole
/// remainder, and nothing while an order still sends it), and order its construction once the space
/// is ready.</item>
/// <item>A room or the pad says the hold is full: eject <see cref="EjectAtOnce"/> of the mined
/// material, or all of it that is free if less (<see cref="MakeRoom"/>).</item>
/// <item>A room has waited <see cref="PatienceTicks"/> for something nobody is making that mining
/// does not bring: cancel its order (<see cref="Unblock"/>), which the steps above order again from
/// what storage now holds.</item>
/// </list>
/// <para>
/// The last two are what a sensible person does about the rules' two visible ways to stop (Decisions
/// 5 and 6): the kernel never helps, and these are written here, in the player's own code, so a run
/// that needed them says so in its controller commands. Material only mining brings is waited for,
/// because the policy is flying miners for it.
/// </para>
/// <para>
/// A third is read off the plan before it is placed, and only while Pad 1 is unbuilt
/// (<see cref="OrderUnlessItWaitsForNothing"/>): a plan for Pad 1 or a miner that lacks the mined
/// material would wait for a trip no pad can fly, so the player orders the metal it needs by the
/// recipe that does not take the mined material, and orders the goal once that metal is in storage.
/// It is what a player whose metals went elsewhere does on reading the plan, and what the kernel's
/// own fallback does only when no miner is anywhere (<c>2026-12-16-kilogram-economy-design.md</c>,
/// Decision 5): a miner being made, but starved of the same metal, counts as one.
/// </para>
/// <para>
/// It names no shipped id, so it plays any vessel laid out the same way, and finds each thing by
/// rule. Pad 1 is the scenario's first mission dock in declaration order, which is also the dock
/// whose hangar <see cref="RecipeOrder"/> delivers bots to. The site is the catalog's first mining
/// site, the miner is the bot it requires, and the mined material is its yield. With no build order
/// the policy decides nothing at all, so naming it on any other script reproduces the queue-order
/// report.
/// </para>
/// <para>
/// Every move goes through a projection the shell's own buttons read
/// (<see cref="ConstructionOrder"/>, <see cref="RecipeOrder"/>, <see cref="PadCargo"/>,
/// <see cref="PadMissions"/>, <see cref="SpacePreparation"/>), or a room's own reading, so what it
/// measures is what a player pressing those buttons at the same moments would get. Everything it
/// iterates is a list in declaration or snapshot order, and nothing it reads is a clock, as
/// <see cref="IController"/> requires.
/// </para>
/// </summary>
public sealed class UnfinishedPlay(string name, long restTicks) : IController
{
    /// <summary>The relaxed player's ten operational minutes between an unloaded hold and the next trip.</summary>
    public const long RelaxedRestTicks = 10 * Units.TicksPerMinute;

    /// <summary>
    /// Ten units of the mined material free in the hold, from which a second miner is wanted for
    /// good: the spec's "until a second is affordable". A fixed number and not one derived from the
    /// recipes, because it is part of the way of playing being measured, and the two ways must stay
    /// comparable when a recipe is retuned.
    /// </summary>
    public const long SecondMinerAt = 10 * Units.MilliPerUnit;

    /// <summary>
    /// What one eject throws out when storage is full: 10,000 kg of the mined material (room programs
    /// plan, Task 9), about one trip's cargo, so a full hold has room again for the next trip and for
    /// every room's goods going home.
    /// </summary>
    public const long EjectAtOnce = 10_000 * Units.MilliPerUnit;

    /// <summary>
    /// How long a room must say it lacks what nobody is making before the player cancels its order: a
    /// game minute. Long enough that a reading of a tick or two, while goods change hands, is not
    /// acted on; short beside the hours a slot takes, so a run is not measuring the player's patience.
    /// </summary>
    public const long PatienceTicks = Units.TicksPerMinute;

    /// <summary>The most miners one trip carries, as the spec's "then two" says.</summary>
    private const int MostMiners = 2;

    private Rules? _rules;
    private bool _wantTwo;
    private bool _holding;
    private long? _emptiedAt;
    private readonly Dictionary<ExecutorId, (TaskId Job, ItemId Item, long Since)> _waiting = new();

    public string Name => name;

    public void Decide(ControllerContext context)
    {
        if (context.BuildOrder.Count == 0)
        {
            return;
        }

        var rules = _rules ??= Rules.Find(context);

        BuildPad(context, rules);
        MakeMiners(context, rules);
        Unload(context, rules);
        Launch(context, rules);
        BuildNext(context, rules);
        MakeRoom(context, rules);
        Unblock(context, rules);
    }

    /// <summary>Step 1: the first pad, from the opening hold.</summary>
    private static void BuildPad(ControllerContext context, Rules rules) => Build(context, rules, rules.Pad.Id);

    /// <summary>Step 2: one miner, then two once the hold can spare the material for the second.</summary>
    private void MakeMiners(ControllerContext context, Rules rules)
    {
        _wantTwo |= context.FreeInHold(rules.Mined) >= SecondMinerAt;
        var wanted = _wantTwo ? 2 : 1;
        if (Miners(context, rules) >= wanted || RecipeOrder.UnderWay(context.Snapshot, rules.Miner))
        {
            return;
        }

        var order = rules.MinerOrder.Request;
        OrderUnlessItWaitsForNothing(context, rules, order.Goal, order.Destination, assemble: null);
    }

    /// <summary>
    /// Orders <paramref name="goal"/>, unless Pad 1 is unbuilt and the plan would lack the mined
    /// material, which then nothing could fetch. In that case the plan is not placed. The first of its
    /// jobs that takes the mined material is made by another recipe instead, one that does not take it
    /// (on the shipped vessel, Basic Metals synthesised from hydrogen), as an order of that job's output
    /// for the hold; and nothing more while that order is under way. Once the metal is in storage the
    /// goal plans from it and is placed. Reading the plan changes nothing and is no intervention. Each
    /// tick the goal is held back is reported, with why (<see cref="ControllerContext.NotOrdered"/>):
    /// before Task 12 it returned in silence, and a vessel with no other recipe stopped building with
    /// nothing in the report to say so.
    /// </summary>
    private static void OrderUnlessItWaitsForNothing(
        ControllerContext context, Rules rules, ItemAmount goal, StorageId? destination, ExecutorId? assemble)
    {
        if (!context.Snapshot.Executors.Single(e => e.Id == rules.Pad.Id).Built)
        {
            var plan = context.Plan(goal, destination, assemble);
            if (plan.Refusal is null && plan.Shortages.Any(s => s.Item == rules.Mined))
            {
                foreach (var job in plan.Jobs)
                {
                    var schematic = context.Catalog.Schematics.Get(job.Schematic);
                    if (schematic.Inputs.All(i => i.Item != rules.Mined))
                    {
                        continue;
                    }

                    var made = schematic.Output.Item;
                    var other = context.Catalog.Schematics.All.FirstOrDefault(s =>
                        s.Output.Item == made && s.Inputs.All(i => i.Item != rules.Mined));
                    if (other is null)
                    {
                        context.NotOrdered(goal, $"it lacks {rules.Mined}, and nothing makes {made} without it");
                    }
                    else
                    {
                        context.NotOrdered(goal, $"it waits for {made} ordered by another recipe");
                        if (!RecipeOrder.UnderWay(context.Snapshot, made))
                        {
                            context.Order(
                                new ItemAmount(made, (long)job.Runs * schematic.Output.Quantity), recipe: other.Id);
                        }
                    }

                    return;
                }
            }
        }

        context.Order(goal, destination, assemble: assemble);
    }

    /// <summary>
    /// Step 3: what a trip brought home, to the main hold, by UNLOAD. Only once a trip has been
    /// delivered: until the pad is built its hold is the buffer its construction unit is delivered
    /// into, and unloading it would carry the unit away and leave the pad unbuilt for good.
    /// </summary>
    private static void Unload(ControllerContext context, Rules rules)
    {
        if (PadMissions.For(context.Snapshot, rules.Pad.Id).LastFinished is not { Phase: MissionPhase.Delivered })
        {
            return;
        }

        if (PadCargo.UnloadCommand(context.Snapshot, rules.Pad.Id) is { } unload)
        {
            context.Execute(unload);
        }
    }

    /// <summary>
    /// Step 4: the next trip. The rest is counted from the tick the pad's hold was last seen to
    /// empty; a pad whose hold has never held a trip's cargo has nothing to rest from, so the first
    /// trip of either way of playing leaves as soon as the pad and a miner are ready.
    /// </summary>
    private void Launch(ControllerContext context, Rules rules)
    {
        var snapshot = context.Snapshot;
        if (!snapshot.Executors.Single(e => e.Id == rules.Pad.Id).Built)
        {
            return;
        }

        var cargo = snapshot.Storages.Single(s => s.Id == rules.Pad.LocalStorage).Items.Any(i => i.Amount > 0);
        if (cargo)
        {
            _holding = true;
            return;
        }

        if (_holding)
        {
            _holding = false;
            _emptiedAt = context.Now;
        }

        if (_emptiedAt is { } emptied && context.Now - emptied < restTicks
            || PadMissions.For(snapshot, rules.Pad.Id).UnderWay is not null)
        {
            return;
        }

        var free = snapshot.Storages.Single(s => s.Id == rules.Hangar).Items
            .Where(i => i.Id == rules.Miner)
            .Sum(i => i.Amount - i.Held) / Units.MilliPerUnit;
        var bots = (int)Math.Min(Math.Min(MostMiners, rules.Site.BotLimit), free);
        if (bots > 0)
        {
            context.Execute(new LaunchExpedition(rules.Pad.Id, rules.Site.Id, bots));
        }
    }

    /// <summary>
    /// Step 5: the first slot of the build order not yet built, and only that one, so the next space
    /// is started when the last facility is built, as the spec's two players do. Nothing is started
    /// before Pad 1 is built: Pad 1 is a facility, so it is the last one built before the first space,
    /// and preparing first spent the opening metals' factory time on bulkheads while the pad's unit
    /// waited. Preparing is the shell's one press: the command, then the order for what the space owes,
    /// read again from the fresh snapshot the command left.
    /// </summary>
    private static void BuildNext(ControllerContext context, Rules rules)
    {
        if (!context.Snapshot.Executors.Single(e => e.Id == rules.Pad.Id).Built)
        {
            return;
        }

        var slot = context.BuildOrder.FirstOrDefault(f => !context.Snapshot.Executors.Single(e => e.Id == f).Built);
        if (slot == default)
        {
            return;
        }

        if (Space(context, slot)?.State == SpaceState.Bare)
        {
            context.Execute(new PrepareSpace(slot));
        }

        if (Space(context, slot) is { Remainder: { } remainder })
        {
            context.Order(remainder.Goal, remainder.Destination);
        }

        if (Space(context, slot) is { State: SpaceState.Ready })
        {
            Build(context, rules, slot);
        }
    }

    /// <summary>
    /// Step 6: storage is full, so make room the way that always works (room programs spec, Decision 5):
    /// eject <see cref="EjectAtOnce"/> of the mined material, or all of it that is free if less. The
    /// mined material because it is what mining fills the hold with and what the policy can always
    /// fetch more of. Full is what the rooms and the pad say, and only of the hold: a room reading
    /// <see cref="RoomWait.StorageFull"/> with goods on their way out of it to the hold, or an unload off
    /// the pad's hold waiting for room in storage. A room full because its bot cannot go home to a full
    /// hangar is left alone, because throwing Matter Mix out of the hold makes no room in a hangar.
    /// Nothing else is thrown out, and nothing is ejected while there is none of it free.
    /// </summary>
    private static void MakeRoom(ControllerContext context, Rules rules)
    {
        var snapshot = context.Snapshot;
        var roomFull = snapshot.Executors.Any(e => e.Built && e.Room is { Wait: RoomWait.StorageFull }
            && snapshot.Tasks.Any(t => t.State != TaskState.Complete
                && t.Action is Transfer { From: var from, To: var to }
                && from == e.LocalStorage && to == context.Hold));
        var padFull = snapshot.Tasks.Any(t => t.State != TaskState.Complete
            && t.LastReason == PostponeReason.DestinationFull
            && t.Action is Transfer { From: var from, To: var to }
            && from == rules.Pad.LocalStorage && to == context.Hold);
        if (!roomFull && !padFull)
        {
            return;
        }

        var amount = Math.Min(EjectAtOnce, context.FreeInHold(rules.Mined));
        if (amount > 0)
        {
            context.Execute(new EjectStock(rules.Mined, amount));
        }
    }

    /// <summary>
    /// Step 7: double-booking, answered as the spec answers it (Decision 6): cancel and order again.
    /// Two orders may count on the same free stock, and the first room to call takes it; the other
    /// room then says what it lacks and that nobody is making it. Once a room has said so of the same
    /// job and the same item for <see cref="PatienceTicks"/>, the player cancels the order the job
    /// belongs to, and steps 1, 2 and 5 order what is still wanted again, planned from storage as it
    /// now stands. The mined material is never a reason: nothing aboard makes it, the policy's trips
    /// bring it, and an order waiting for it is waiting for the next trip.
    /// </summary>
    private void Unblock(ControllerContext context, Rules rules)
    {
        var snapshot = context.Snapshot;
        foreach (var executor in snapshot.Executors)
        {
            if (executor is not { Built: true, Room: { Wait: RoomWait.MissingMaterial, Job: { } job, Missing: { } missing, SomebodyIsMakingIt: false } }
                || missing.Item == rules.Mined)
            {
                _waiting.Remove(executor.Id);
                continue;
            }

            if (!_waiting.TryGetValue(executor.Id, out var seen) || seen.Job != job || seen.Item != missing.Item)
            {
                _waiting[executor.Id] = (job, missing.Item, context.Now);
                continue;
            }

            if (context.Now - seen.Since < PatienceTicks
                || snapshot.Orders.FirstOrDefault(o => o.State == OrderState.Active && o.Jobs.Any(j => j.Id == job)) is not { } order)
            {
                continue;
            }

            _waiting.Remove(executor.Id);
            context.Execute(new CancelOrder(order.Id));
            snapshot = context.Snapshot;
        }
    }

    private static SpacePreparation? Space(ControllerContext context, ExecutorId slot) =>
        SpacePreparation.For(context.Snapshot, slot, context.Hold);

    /// <summary>
    /// Orders <paramref name="slot"/> built, as BUILD does, unless it is built or an order for its
    /// unit is still under way into it.
    /// </summary>
    private static void Build(ControllerContext context, Rules rules, ExecutorId slot)
    {
        var snapshot = context.Snapshot;
        var executor = snapshot.Executors.Single(e => e.Id == slot);
        var authored = context.Scenario.Facilities.Single(f => f.Id == slot);
        if (executor.Built
            || context.Catalog.Facility(authored.Archetype) is not { } archetype
            || ConstructionOrder.For(archetype, slot, executor.LocalStorage) is not { } order
            || snapshot.Orders.Any(o => o.State == OrderState.Active
                && o.Goal.Item == order.Goal.Item && (o.AssemblyTarget == slot || o.Destination == order.Destination)))
        {
            return;
        }

        OrderUnlessItWaitsForNothing(context, rules, order.Goal, order.Destination, order.Slot);
    }

    /// <summary>
    /// Miners aboard: in the hangar, or crewing a trip still under way. One being made is not
    /// counted here, because step 2 asks after it separately.
    /// </summary>
    private static long Miners(ControllerContext context, Rules rules)
    {
        var snapshot = context.Snapshot;
        var home = snapshot.Storages.Single(s => s.Id == rules.Hangar).Items
            .Where(i => i.Id == rules.Miner)
            .Sum(i => i.Amount);
        var away = snapshot.Missions
            .Where(m => MissionPhases.IsUnderWay(m.Phase))
            .SelectMany(m => m.Manifest)
            .Where(a => a.Item == rules.Miner)
            .Sum(a => a.Quantity);
        return (home + away) / Units.MilliPerUnit;
    }

    /// <summary>
    /// What the policy reads off the content, found once by rule. Throws when the vessel has no
    /// dock, mining site or miner recipe, because a policy that silently did nothing there would
    /// report a vessel that never finished, which is a different finding.
    /// </summary>
    private sealed record Rules(
        ScenarioFacility Pad, StorageId Hangar, StratumDefinition Site, ItemId Miner, ItemId Mined,
        RecipeOrder MinerOrder)
    {
        public static Rules Find(ControllerContext context)
        {
            var catalog = context.Catalog;
            var scenario = context.Scenario;
            var pad = scenario.Facilities.FirstOrDefault(f =>
                    catalog.Facility(f.Archetype)?.Type == FacilityType.MissionDock)
                ?? throw new InvalidOperationException($"Scenario '{scenario.Id}' has no mission dock to play from.");
            var site = catalog.Strata.FirstOrDefault(s => s.Kind == MissionKind.Mining)
                ?? throw new InvalidOperationException("The catalog has no mining site to send a miner to.");
            if (site.Requires is not [var miner, ..] || site.Yields is not [var mined, ..])
            {
                throw new InvalidOperationException($"Mining site '{site.Id}' requires no bot or yields nothing.");
            }

            var order = RecipeOrder.For(catalog, scenario, miner.Item)
                ?? throw new InvalidOperationException($"No one recipe makes '{miner.Item}'.");
            var hangar = pad.Hangar
                ?? throw new InvalidOperationException($"Dock '{pad.Id}' names no hangar.");

            return new Rules(pad, hangar, site, miner.Item, mined.Item, order);
        }
    }
}
