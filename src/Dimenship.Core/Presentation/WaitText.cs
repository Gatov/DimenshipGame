using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// A room's wait and an order plan's warnings in the player's words (room programs spec, Decisions 1,
/// 5, 6 and 11): <c>WAITING FOR DELIVERY</c>, <c>NEEDS 2 COMPONENTS · NOBODY IS MAKING THEM</c>,
/// <c>WILL OVERFILL STORAGE</c>. Projected from the snapshot and the catalog and thrown away, like
/// <see cref="WaitCause"/>, which words the old rules' waits the same way.
/// <para>
/// <b>Readings, never rules.</b> The kernel names why a room waits (<see cref="RoomWait"/>, with what is
/// missing and whether help is coming); everything here only words that answer, and where the snapshot
/// can say more (the help is goods already on their way, two rooms wait on each other, the only makers
/// are stopped by a full storage) it says that instead. Nothing a room does depends on these words, so a
/// reading that grew a rule of its own would be a cause the player reads and the kernel never acts on.
/// Where the snapshot cannot support a sharper reading, the plain one stands: a guess shown as a cause
/// is the lie Decision 6 exists to prevent.
/// </para>
/// <para>
/// One place for every sentence, because the room inspector, the order composer and the replay all
/// show them, and a second copy of a sentence in a view is a sentence that drifts.
/// </para>
/// </summary>
public static class WaitText
{
    /// <summary>
    /// A room's wait from its own reading alone: what the kernel named, and nothing worked out from the
    /// rest of the vessel. <see cref="For(WorldSnapshot, ContentCatalog, ExecutorId)"/> is the fuller
    /// reading a screen shows; this is what it falls back to.
    /// </summary>
    public static string For(RoomState room, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(room);
        ArgumentNullException.ThrowIfNull(catalog);

        // Scrap a cancel left is put down before the room does anything else, and goods leaving is
        // what the room then reads; the player is told the cause they set off. A full storage is still
        // named as such, because that is the one the player must act on.
        if (room.PendingScrap > 0 && room.Wait == RoomWait.GoodsLeaving)
        {
            return "CLEARING SCRAP";
        }

        return room.Wait switch
        {
            RoomWait.None => "WORKING",
            RoomWait.NoOrders => "NO ORDERS",
            RoomWait.OrdersHeld => "ORDERS HELD",
            RoomWait.WaitingForDelivery => "WAITING FOR DELIVERY",
            RoomWait.ChangingOver => "CHANGING OVER",
            RoomWait.MissingMaterial => Missing(room, catalog, help: null),
            RoomWait.StorageFull => "STORAGE FULL",
            RoomWait.NoPower => "NO POWER",
            RoomWait.GoodsLeaving => "FINISHED GOODS ARE LEAVING",
            _ => throw new ArgumentOutOfRangeException(nameof(room), room.Wait, "A room wait with no words."),
        };
    }

    /// <summary>
    /// A room's wait as a screen shows it: <see cref="For(RoomState, ContentCatalog)"/>, sharpened by what
    /// the snapshot shows of the rest of the vessel when the room lacks material. Throws for an executor
    /// the snapshot does not have; answers the plain reading's <c>NO ORDERS</c> for one that is not a room.
    /// </summary>
    public static string For(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId room)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        var executor = snapshot.Executors.FirstOrDefault(e => e.Id == room)
            ?? throw new KeyNotFoundException($"No executor '{room}' in this snapshot.");
        if (executor.Room is not { } state)
        {
            return "NO ORDERS";
        }

        return state is { Wait: RoomWait.MissingMaterial, Missing: not null }
            ? Missing(state, catalog, Help(snapshot, catalog, executor))
            : For(state, catalog);
    }

    /// <summary>
    /// What a plan warns of before approval, in this order: material only mining brings, or nothing
    /// aboard makes (Decision 1); stock other unfinished orders also count on (Decision 6); hydrogen the
    /// passive source has still to gather; and storage it would overfill (Decision 5). Warnings never
    /// stop approval: the plan's <see cref="OrderPlan.Refusal"/> does, and is shown in its own words.
    /// </summary>
    public static IReadOnlyList<string> Warnings(OrderPlan plan, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);

        var warnings = new List<string>();
        foreach (var shortage in plan.Shortages)
        {
            if (catalog.Item(shortage.Item) is not { } item)
            {
                continue;
            }

            warnings.Add(Mined(catalog, shortage.Item)
                ? $"NEEDS {Amount(item, shortage.Quantity)}: MINING ONLY"
                : $"NOTHING ABOARD MAKES {Upper(item)}");
        }

        foreach (var use in plan.Uses)
        {
            if (use.AlsoCountedOnBy.Count == 0 || catalog.Item(use.Item) is not { } item)
            {
                continue;
            }

            var others = use.AlsoCountedOnBy.Select(id => OrderList.NameOf(snapshot, catalog, id)).ToList();
            var verb = others.Count == 1 ? "NEEDS" : "NEED";
            warnings.Add($"USES {Amount(item, use.Quantity)} FROM STORAGE · {Join(others)} {verb} {Pronoun(item, use.Quantity)} TOO");
        }

        foreach (var (item, shortfall) in PassiveShortfalls(plan, snapshot, catalog))
        {
            var gather = TicksToGather(snapshot, catalog, item.Id, shortfall);
            warnings.Add(gather is { } ticks
                ? $"NEEDS {Amount(item, shortfall)} · ABOUT {Duration(ticks)} TO GATHER"
                : $"NEEDS {Amount(item, shortfall)} · STILL TO BE GATHERED");
        }

        if (plan.WillOverfillStorage)
        {
            warnings.Add("WILL OVERFILL STORAGE");
        }

        return warnings;
    }

    // ---- The missing-material reading -----------------------------------------------------------

    /// <summary>What the snapshot shows of the help a room waiting on an item can expect.</summary>
    private enum HelpKind
    {
        /// <summary>A job is making it, a passive source gathers it, or the snapshot cannot tell more.</summary>
        BeingMade,

        /// <summary>Nothing is making it; some already made is on its way to storage.</summary>
        OnTheWay,

        /// <summary>Its makers are rooms that each wait, in the end, on one of the others.</summary>
        Loop,

        /// <summary>Every maker is stopped by a full storage.</summary>
        StorageFull,
    }

    private sealed record HelpReading(HelpKind Kind, IReadOnlyList<string> Rooms);

    private static string Missing(RoomState room, ContentCatalog catalog, HelpReading? help)
    {
        if (room.Missing is not { } missing || catalog.Item(missing.Item) is not { } item)
        {
            return "WAITING FOR MATERIAL";
        }

        var needs = $"NEEDS {Amount(item, missing.Quantity)}";
        if (!room.SomebodyIsMakingIt)
        {
            return NothingMakes(catalog, missing.Item)
                ? $"{needs} · NOTHING ABOARD MAKES {Pronoun(item, missing.Quantity)}"
                : $"{needs} · NOBODY IS MAKING {Pronoun(item, missing.Quantity)}";
        }

        return help?.Kind switch
        {
            HelpKind.OnTheWay => $"{needs} · ON THE WAY",
            HelpKind.Loop => $"{needs} · {Join(help.Rooms)} ARE WAITING ON EACH OTHER",
            HelpKind.StorageFull => $"{needs} · STORAGE IS FULL",
            _ => $"{needs} · BEING MADE",
        };
    }

    /// <summary>
    /// What the snapshot shows of the help the kernel says is coming for a waiting room. Read only when
    /// the kernel says some is: when it says none, nothing here could make it come.
    /// </summary>
    private static HelpReading? Help(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorState waiting)
    {
        if (waiting.Room is not { SomebodyIsMakingIt: true, Missing: { } missing })
        {
            return null;
        }

        var item = missing.Item;
        var makers = RoomsMaking(snapshot, catalog, item, waiting.Id);
        var passive = PassiveMakers(snapshot, catalog, item);
        var onTheWay = OnItsWay(snapshot, catalog, item);

        if (makers.Count == 0 && passive.Count == 0)
        {
            return onTheWay ? new HelpReading(HelpKind.OnTheWay, Array.Empty<string>()) : null;
        }

        if (passive.Count == 0 && !onTheWay && Loop(snapshot, catalog, waiting) is { Count: > 0 } loop)
        {
            return new HelpReading(HelpKind.Loop, loop);
        }

        var holdFull = HoldIsFull(snapshot);
        if ((!onTheWay || holdFull)
            && makers.All(m => m.Room?.Wait == RoomWait.StorageFull)
            && passive.All(p => holdFull || p.BlockReason == PostponeReason.DestinationFull))
        {
            return new HelpReading(HelpKind.StorageFull, Array.Empty<string>());
        }

        return new HelpReading(HelpKind.BeingMade, Array.Empty<string>());
    }

    /// <summary>
    /// The rooms other than <paramref name="except"/> with a job of an unfinished order not held that
    /// still has a run to make <paramref name="item"/>, in declaration order: the jobs the kernel counts
    /// as help coming. A job in the waiting room itself sits behind the job that waits.
    /// </summary>
    private static IReadOnlyList<ExecutorState> RoomsMaking(
        WorldSnapshot snapshot, ContentCatalog catalog, ItemId item, ExecutorId except)
    {
        var rooms = new HashSet<ExecutorId>();
        foreach (var order in snapshot.Orders)
        {
            if (order.State != OrderState.Active || order.Held)
            {
                continue;
            }

            foreach (var job in order.Jobs)
            {
                if (job.Room != except && job.Made < job.Runs
                    && catalog.Schematics.TryGet(job.Schematic, out var schematic) && schematic.Output.Item == item)
                {
                    rooms.Add(job.Room);
                }
            }
        }

        return snapshot.Executors.Where(e => rooms.Contains(e.Id)).ToList();
    }

    /// <summary>
    /// Built facilities that run no program and are set up for a recipe making the item, in declaration
    /// order: the hydrogen extractor, which gathers by itself (the kernel's <c>IsMadePassively</c>).
    /// </summary>
    private static IReadOnlyList<ExecutorState> PassiveMakers(WorldSnapshot snapshot, ContentCatalog catalog, ItemId item) =>
        snapshot.Executors.Where(e => e is { Built: true, Room: null, Configured: { } configured }
                && e.Type != FacilityType.MissionDock
                && catalog.Schematics.TryGet(configured, out var schematic) && schematic.Output.Item == item)
            .ToList();

    /// <summary>
    /// Whether the snapshot shows some of the item already made and travelling to storage: Scrap a
    /// cancel left in a room, or an unfinished transfer into the main storage not yet fully landed (a
    /// room's return or a pad's unloading). The kernel's own reading counts a run in hand as well, which
    /// here is still being made.
    /// </summary>
    private static bool OnItsWay(WorldSnapshot snapshot, ContentCatalog catalog, ItemId item)
    {
        if (item == catalog.Scrap && snapshot.Executors.Any(e => e.Room is { PendingScrap: > 0 }))
        {
            return true;
        }

        return snapshot.Hold is { } hold && snapshot.Tasks.Any(t => t.State != TaskState.Complete
            && t.Action is Transfer { Quantity: { } quantity } transfer
            && transfer.Item == item && transfer.To == hold && t.MovedQuantity < quantity);
    }

    private static bool HoldIsFull(WorldSnapshot snapshot) =>
        snapshot.Hold is { } hold
        && snapshot.Storages.FirstOrDefault(s => s.Id == hold) is { FillPermille: >= StorageArchetype.FullHold };

    /// <summary>
    /// The rooms of a true loop the waiting room is in, by label, or none. A room is
    /// in one when it lacks material, nothing travelling or passive brings it, and every room with a job
    /// making it is itself in the loop: the largest such set, found by striking out, until none is left
    /// to strike, any room one of whose makers is not in it. What is left waits only on itself.
    /// </summary>
    private static IReadOnlyList<string> Loop(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorState waiting)
    {
        var makersOf = new Dictionary<ExecutorId, IReadOnlyList<ExecutorState>>();
        foreach (var executor in snapshot.Executors)
        {
            if (executor.Room is { Wait: RoomWait.MissingMaterial, SomebodyIsMakingIt: true, Missing: { } missing }
                && PassiveMakers(snapshot, catalog, missing.Item).Count == 0
                && !OnItsWay(snapshot, catalog, missing.Item))
            {
                makersOf[executor.Id] = RoomsMaking(snapshot, catalog, missing.Item, executor.Id);
            }
        }

        var loop = makersOf.Where(m => m.Value.Count > 0).Select(m => m.Key).ToHashSet();
        bool struck;
        do
        {
            struck = loop.RemoveWhere(id => makersOf[id].Any(maker => !loop.Contains(maker.Id))) > 0;
        }
        while (struck);

        if (!loop.Contains(waiting.Id))
        {
            return Array.Empty<string>();
        }

        // The rooms the waiting room waits on, through the loop, and itself.
        var reached = new HashSet<ExecutorId> { waiting.Id };
        var frontier = new Stack<ExecutorId>(reached);
        while (frontier.Count > 0)
        {
            foreach (var maker in makersOf[frontier.Pop()])
            {
                if (reached.Add(maker.Id))
                {
                    frontier.Push(maker.Id);
                }
            }
        }

        // The rooms it waits on first, in declaration order, and the waiting room last: the sentence is
        // about the rooms the player is not looking at.
        return snapshot.Executors.Where(e => reached.Contains(e.Id) && e.Id != waiting.Id)
            .Append(waiting)
            .Select(e => e.Label.ToUpperInvariant())
            .ToList();
    }

    // ---- Planning's passive shortfall -----------------------------------------------------------

    /// <summary>
    /// Each passively made item the plan needs beyond what storage has free, in the order the plan
    /// first uses it. Planning leaves such an item neither a job nor a shortage, since it comes by
    /// itself, so a plan on hydrogen the extractor has yet to gather read as covered.
    /// </summary>
    private static IEnumerable<(ItemDefinition Item, long Shortfall)> PassiveShortfalls(
        OrderPlan plan, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        var need = new Dictionary<ItemId, long>();
        var order = new List<ItemId>();
        void Add(ItemId item, long quantity)
        {
            if (PassiveMakers(snapshot, catalog, item).Count == 0)
            {
                return;
            }

            if (!need.ContainsKey(item))
            {
                order.Add(item);
                need[item] = 0;
            }

            need[item] += quantity;
        }

        if (plan.Request.Recipe is null && plan.Jobs.All(j =>
                !catalog.Schematics.TryGet(j.Schematic, out var made) || made.Output.Item != plan.Request.Goal.Item))
        {
            Add(plan.Request.Goal.Item, plan.Request.Goal.Quantity);
        }

        foreach (var job in plan.Jobs)
        {
            if (catalog.Schematics.TryGet(job.Schematic, out var schematic))
            {
                foreach (var input in schematic.Inputs)
                {
                    Add(input.Item, input.Quantity * job.Runs);
                }
            }
        }

        foreach (var item in order)
        {
            var used = plan.Uses.Where(u => u.Item == item).Sum(u => u.Quantity);
            var shortfall = need[item] - used;
            if (shortfall > 0 && catalog.Item(item) is { } definition)
            {
                yield return (definition, shortfall);
            }
        }
    }

    /// <summary>
    /// How long the passive sources making the item take to gather <paramref name="quantity"/>, from
    /// their own rate: one run's output over one run's ticks, read off the run in progress, or off the
    /// catalog when none is. Null when no rate can be read.
    /// </summary>
    private static long? TicksToGather(WorldSnapshot snapshot, ContentCatalog catalog, ItemId item, long quantity)
    {
        var perTickNumerator = 0L;
        var perTickDenominator = 1L;
        foreach (var source in PassiveMakers(snapshot, catalog, item))
        {
            var schematic = catalog.Schematics.Get(source.Configured!.Value);
            var runTicks = source.RunTicksTotal > 0 ? source.RunTicksTotal : CatalogRunTicks(catalog, schematic);
            if (runTicks <= 0)
            {
                continue;
            }

            // Rates summed as fractions over a common denominator: integers only.
            perTickNumerator = perTickNumerator * runTicks + schematic.Output.Quantity * perTickDenominator;
            perTickDenominator *= runTicks;
        }

        return perTickNumerator <= 0 ? null : IntMath.CeilDiv(quantity * perTickDenominator, perTickNumerator);
    }

    private static long CatalogRunTicks(ContentCatalog catalog, SchematicDefinition schematic)
    {
        var archetype = catalog.Facilities.FirstOrDefault(f => !f.Commandable && f.Type == schematic.RequiredFacilityType);
        return archetype is null || archetype.WorkRatePerTick <= 0
            ? 0
            : IntMath.CeilDiv(schematic.EffortPerRun.Value, archetype.WorkRatePerTick);
    }

    /// <summary>About how long, in the largest unit that reads well: minutes below two hours, hours from there.</summary>
    private static string Duration(long ticks)
    {
        var minutes = (ticks + Units.TicksPerMinute / 2) / Units.TicksPerMinute;
        if (ticks < 2 * Units.TicksPerHour)
        {
            minutes = Math.Max(1, minutes);
            return minutes == 1 ? "1 MINUTE" : $"{minutes.ToString("N0", CultureInfo.InvariantCulture)} MINUTES";
        }

        var hours = (ticks + Units.TicksPerHour / 2) / Units.TicksPerHour;
        return $"{hours.ToString("N0", CultureInfo.InvariantCulture)} HOURS";
    }

    // ---- Words ----------------------------------------------------------------------------------

    /// <summary>Whether some site's yield brings the item: material only mining fetches.</summary>
    private static bool Mined(ContentCatalog catalog, ItemId item) =>
        catalog.Strata.Any(site => site.Yields.Any(y => y.Item == item));

    /// <summary>
    /// Whether nothing aboard can bring the item at all: no recipe makes it and no site yields it.
    /// Scrap, which only a cancel leaves (random play's finding 5).
    /// </summary>
    private static bool NothingMakes(ContentCatalog catalog, ItemId item) =>
        catalog.Schematics.ForOutput(item).Count == 0 && !Mined(catalog, item);

    /// <summary>
    /// An amount in the player's words: <c>1,200 kg MATTER MIX</c> for a weighed item, <c>2 COMPONENTS</c>
    /// and <c>1 COMPONENT</c> for a counted one, its digits from <see cref="ItemQuantity.Short"/>.
    /// </summary>
    internal static string Amount(ItemDefinition item, long milliUnits)
    {
        var quantity = ItemQuantity.Short(item, milliUnits);
        if (item.Unit == ItemUnit.Kilogram)
        {
            return $"{quantity} {Upper(item)}";
        }

        return $"{quantity.Replace("×", string.Empty, StringComparison.Ordinal)} {(milliUnits == Units.MilliPerUnit ? Upper(item) : Plural(item))}";
    }

    /// <summary>The item's label in capitals, for the player's sentences.</summary>
    internal static string Upper(ItemDefinition item) => item.Label.ToUpperInvariant();

    /// <summary>A counted item's label for more than one, in capitals: <c>BULKHEADS</c>, <c>ROBOT MODULES</c>.</summary>
    internal static string Plural(ItemDefinition item) =>
        item.Unit == ItemUnit.Kilogram ? Upper(item) : Upper(item) + "S";

    /// <summary><c>IT</c> for a weighed amount or one piece, <c>THEM</c> for several pieces.</summary>
    private static string Pronoun(ItemDefinition item, long milliUnits) =>
        item.Unit == ItemUnit.Kilogram || milliUnits <= Units.MilliPerUnit ? "IT" : "THEM";

    /// <summary><c>A</c>, <c>A AND B</c>, <c>A, B AND C</c>.</summary>
    private static string Join(IReadOnlyList<string> names) => names.Count switch
    {
        0 => string.Empty,
        1 => names[0],
        _ => string.Join(", ", names.Take(names.Count - 1)) + " AND " + names[^1],
    };
}
