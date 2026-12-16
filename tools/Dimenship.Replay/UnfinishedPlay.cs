using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Replay;

/// <summary>
/// A way of playing the unfinished vessel through
/// (<c>docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md</c>, "How we know it works"):
/// build the first pad, make a miner, fly it, bring the cargo home, and prepare and build the
/// script's <see cref="ReplayScript.BuildOrder"/> one slot at a time. Two are measured, and they
/// differ only in <paramref name="restTicks"/>: <i>attentive</i> relaunches the craft as soon as its
/// hold is unloaded, and <i>relaxed</i> waits ten minutes between trips.
/// <para>
/// These are the policy's moves and not scripted commands because none of them has a tick an author
/// could write down: "as soon as the craft is unloaded" depends on everything before it, so a script
/// that tried would measure its author's guesses and not the prices. Each tick, it does whatever
/// applies of six things, in this order, each through <see cref="ControllerContext.Execute"/> or
/// <see cref="ControllerContext.Order"/> and so each counted as an intervention:
/// </para>
/// <list type="number">
/// <item>Pad 1 unbuilt with no build under way: order it built.</item>
/// <item>No miner anywhere, and the hold has neither the mined material nor free metals for a miner:
/// commit the reactor's EMERGENCY SYNTHESIS.</item>
/// <item>Fewer miners than wanted, none being made: order one. One is wanted until the hold has
/// <see cref="SecondMinerAt"/> of the mined material free, and two from then on.</item>
/// <item>A delivered trip's cargo in the pad's hold: unload it to the main hold.</item>
/// <item>The pad idle, and its hold empty for <paramref name="restTicks"/> since it emptied: launch
/// with as many free miners as the site and two allow.</item>
/// <item>Once Pad 1 is built, the first facility of the build order not yet built: prepare its space
/// when bare, order everything its space still owes in one order (the projection offers the whole
/// remainder, and nothing while a plan covers it), and order its construction once the space is
/// ready.</item>
/// </list>
/// <para>
/// It names no shipped id, so it plays any vessel laid out the same way, and finds each thing by
/// rule, as <see cref="EmergencySynthesis"/> finds its recipe. Pad 1 is the scenario's first mission
/// dock in declaration order, which is also the dock whose hangar <see cref="RecipeOrder"/> delivers
/// bots to. The site is the catalog's first mining site, the miner is the bot it requires, the mined
/// material is its yield, and "metals for a miner" is the miner's recipe's inputs. With no build
/// order the policy decides nothing at all, so naming it on any other script reproduces the
/// queue-order report.
/// </para>
/// <para>
/// Every move goes through a projection the shell's own buttons read
/// (<see cref="ConstructionOrder"/>, <see cref="RecipeOrder"/>, <see cref="PadCargo"/>,
/// <see cref="PadMissions"/>, <see cref="SpacePreparation"/>, <see cref="EmergencySynthesis"/>), so
/// what it measures is what a player pressing those buttons at the same moments would get.
/// Everything it iterates is a list in declaration or snapshot order, and nothing it reads is a
/// clock, as <see cref="IController"/> requires.
/// </para>
/// </summary>
public sealed class UnfinishedPlay(string name, long restTicks) : IController
{
    /// <summary>The relaxed player's ten operational minutes between an unloaded hold and the next trip.</summary>
    public const long RelaxedRestTicks = 10 * Units.TicksPerMinute;

    /// <summary>
    /// Ten units of the mined material free in the hold, from which a second miner is wanted for
    /// good: the spec's "until a second is affordable". On the shipped vessel ten units of Matter Mix
    /// separate into exactly a miner's two units of Basic Metals, so the second is ordered once the
    /// hold could pay for it outright. A fixed number and not one derived from the recipes, because
    /// it is part of the way of playing being measured, and the two ways must stay comparable when
    /// a recipe is retuned.
    /// </summary>
    public const long SecondMinerAt = 10 * Units.MilliPerUnit;

    /// <summary>The most miners one trip carries, as the spec's "then two" says.</summary>
    private const int MostMiners = 2;

    private Rules? _rules;
    private bool _wantTwo;
    private bool _holding;
    private long? _emptiedAt;

    public string Name => name;

    public void Decide(ControllerContext context)
    {
        if (context.BuildOrder.Count == 0)
        {
            return;
        }

        var rules = _rules ??= Rules.Find(context);

        BuildPad(context, rules);
        Synthesize(context, rules);
        MakeMiners(context, rules);
        Unload(context, rules);
        Launch(context, rules);
        BuildNext(context, rules);
    }

    /// <summary>Step 1: the first pad, from the opening hold.</summary>
    private static void BuildPad(ControllerContext context, Rules rules) => Build(context, rules.Pad.Id);

    /// <summary>
    /// Step 2: the way back from misspent metals. A miner being made counts as one, because its
    /// order holds the metals it was made from, and reading those as missing would synthesize a
    /// second miner's worth the moment the first was ordered.
    /// </summary>
    private static void Synthesize(ControllerContext context, Rules rules)
    {
        if (Miners(context, rules) > 0
            || RecipeOrder.UnderWay(context.Snapshot, rules.Miner)
            || context.FreeInHold(rules.Mined) > 0
            || rules.MinerRecipe.Inputs.All(i => context.FreeInHold(i.Item) >= i.Quantity))
        {
            return;
        }

        foreach (var reactor in context.Snapshot.Executors)
        {
            if (reactor.Type == FacilityType.MatterReactor && reactor.Built
                && EmergencySynthesis.For(context.Catalog, context.Scenario, context.Snapshot, reactor.Id) is
                    { Order: { } order })
            {
                context.Execute(order);
                return;
            }
        }
    }

    /// <summary>Step 3: one miner, then two once the hold can spare the material for the second.</summary>
    private void MakeMiners(ControllerContext context, Rules rules)
    {
        _wantTwo |= context.FreeInHold(rules.Mined) >= SecondMinerAt;
        var wanted = _wantTwo ? 2 : 1;
        if (Miners(context, rules) >= wanted || RecipeOrder.UnderWay(context.Snapshot, rules.Miner))
        {
            return;
        }

        var order = rules.MinerOrder.Order;
        context.Order(order.Goal, order.Destination);
    }

    /// <summary>
    /// Step 4: what a trip brought home, to the main hold. Idempotent between ticks. Only once a trip
    /// has been delivered: until the pad is built its hold is the buffer its construction unit is
    /// delivered into, half at a time down the supply line, and the first half is free stock, which
    /// an unload would carry straight back to the hold and leave the pad unbuilt for good.
    /// </summary>
    private static void Unload(ControllerContext context, Rules rules)
    {
        if (PadMissions.For(context.Snapshot, rules.Pad.Id).LastFinished is not { Phase: MissionPhase.Delivered })
        {
            return;
        }

        foreach (var task in PadCargo.Unload(context.Snapshot, context.Scenario, rules.Pad.LocalStorage))
        {
            context.Execute(task);
        }
    }

    /// <summary>
    /// Step 5: the next trip. The rest is counted from the tick the pad's hold was last seen to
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
    /// Step 6: the first slot of the build order not yet built, and only that one, so the next space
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
            Build(context, slot);
        }
    }

    private static SpacePreparation? Space(ControllerContext context, ExecutorId slot) =>
        SpacePreparation.For(context.Snapshot, slot, context.Hold);

    /// <summary>
    /// Orders <paramref name="slot"/> built, as BUILD does, unless it is built or an order for its
    /// unit is still under way: an active plan delivering the unit into its buffer.
    /// </summary>
    private static void Build(ControllerContext context, ExecutorId slot)
    {
        var snapshot = context.Snapshot;
        var executor = snapshot.Executors.Single(e => e.Id == slot);
        var authored = context.Scenario.Facilities.Single(f => f.Id == slot);
        if (executor.Built
            || context.Catalog.Facility(authored.Archetype) is not { } archetype
            || ConstructionOrder.For(archetype, slot, executor.LocalStorage) is not { } order
            || snapshot.Plans.Any(p => p.State == PlanState.Active
                && p.Destination == order.Destination && p.Goal.Item == order.Goal.Item))
        {
            return;
        }

        context.Order(order.Goal, order.Destination, assemble: order.Slot);
    }

    /// <summary>
    /// Miners aboard: in the hangar, or crewing a trip still under way. One being made is not
    /// counted here, because step 3 asks after it separately.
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
        public Core.Production.SchematicDefinition MinerRecipe => MinerOrder.Recipe;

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
