using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// A room's wait and an order plan's warnings in the player's words (room programs spec, Decisions 1,
/// 5, 6 and 11): <c>WAITING FOR DELIVERY</c>, <c>NEEDS 2 COMPONENTS · NOBODY IS MAKING THEM</c>,
/// <c>WILL OVERFILL STORAGE</c>. Projected from the snapshot and the catalog and thrown away, as the
/// old rules' wait causes were until they went (room programs plan, Task 12).
/// <para>
/// <b>Readings, never rules.</b> The kernel names why a room waits (<see cref="RoomWait"/>) and, when it lacks material,
/// what help it can expect (<see cref="HelpReading"/>); everything here only words that answer. A second copy of who
/// makes what, worked out from the snapshot, named rooms the kernel knew to be no help.
/// </para>
/// <para>
/// One place for every sentence, because the room inspector, the forms that plan an order and the replay all
/// show them, and a second copy of a sentence in a view is a sentence that drifts.
/// </para>
/// </summary>
public static class WaitText
{
    /// <summary>A room's wait other than for material, which is <see cref="Lacking"/>'s to word.</summary>
    private static string Plain(RoomState room, ContentCatalog catalog)
    {
        // Scrap a cancel left is put down before the room does anything else, and goods leaving is
        // what the room then reads; the player is told the cause they set off. A full storage is still
        // named as such, because that is the one the player must act on.
        if (room.PendingScrap > 0 && room.Wait == RoomWait.GoodsLeaving)
        {
            return "CLEARING SCRAP";
        }

        return room.Wait switch
        {
            RoomWait.RecipeLocked when room.Recipe is { } recipe && catalog.Schematics.TryGet(recipe, out var locked) =>
                $"{RecipeWords.Of(locked, item => catalog.Item(item)?.Label ?? item.Value).ToUpperInvariant()} IS NOT UNLOCKED YET",
            _ => RoomWaitTable.Of(room.Wait).Words,
        };
    }

    /// <summary>
    /// A share of a room's time as TIME names it. A category a room's wait counts under is named as the
    /// wait line names that wait (<c>NO POWER</c>, <c>WAITING FOR DELIVERY</c>), so the two readings beside
    /// each other in the inspector never name one thing two ways: TIME once read <c>SHORT OF POWER</c> under
    /// a wait reading <c>NO POWER</c> (task 11 fix round 1, item 8; the plan's copy is <c>NO POWER</c>).
    /// </summary>
    public static string Time(UtilizationCategory category) => category switch
    {
        UtilizationCategory.Working => "WORKING",
        UtilizationCategory.Idle => "IDLE",
        UtilizationCategory.WaitingForDelivery => "WAITING FOR DELIVERY",
        UtilizationCategory.MissingMaterial => "MISSING MATERIAL",
        UtilizationCategory.StorageFull => "STORAGE FULL",
        UtilizationCategory.Throttled => "NO POWER",
        UtilizationCategory.SwitchingOver => "CHANGING OVER",
        UtilizationCategory.Held => "HELD",
        // Visibly unworded rather than blank, or a throw out of a screen's render.
        _ => $"UNWORDED ({category.ToString().ToUpperInvariant()})",
    };

    /// <summary>
    /// A room's wait as a screen shows it. Throws for an executor the snapshot does not have; answers
    /// <c>NOTHING TO DO</c> for one that is not a room.
    /// It is <see cref="Reading"/>'s words.
    /// </summary>
    public static string For(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId room) =>
        Reading(snapshot, catalog, room).Text;

    /// <summary>
    /// A room's wait as <see cref="For(WorldSnapshot, ContentCatalog, ExecutorId)"/> words it, with the thing its
    /// sentence is about (<see cref="WaitSubject"/>), chosen by the branch that chose the words so the two cannot
    /// disagree: a full storage names the main hold, held orders the order list, a mined material nobody brings a
    /// launch pad, and a maker, a loop or the reactors the facility the sentence names first.
    /// </summary>
    public static WaitReading Reading(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId room)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        var executor = snapshot.Executor(room)
            ?? throw new KeyNotFoundException($"No executor '{room}' in this snapshot.");
        if (executor.Room is not { } state)
        {
            return new WaitReading(RoomWaitTable.Of(RoomWait.NoOrders).Words, null);
        }

        if (state is { Missing: { } missing, Help: { } help } && catalog.Item(missing.Item) is { } item)
        {
            return Lacking(snapshot, catalog, executor.Id, state, item, missing.Quantity, help);
        }

        return new WaitReading(Plain(state, catalog), RoomWaitTable.Of(state.Wait).Subject switch
        {
            null => null,
            WaitSubjectKind.Storage => MainHold(snapshot),
            WaitSubjectKind.Orders => WaitSubject.Orders,
            var kind => throw new InvalidOperationException($"The wait '{state.Wait}' alone cannot say which {kind} it is about."),
        });
    }

    /// <summary>
    /// What a room lacks, and the help it can expect. One whose program looked for several sources names them all and
    /// gives no amount, since any would do: naming the first alone sent the player to mine while the extractor was
    /// already bringing the second.
    /// </summary>
    private static WaitReading Lacking(
        WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId room, RoomState state, ItemDefinition item, long quantity, HelpReading help)
    {
        var several = state.AnyOf.Count > 1;
        var needs = several ? $"NEEDS {Names(catalog, state.AnyOf, "OR")}" : $"NEEDS {Amount(item, quantity)}";
        var it = Pronoun(item, quantity);
        var facility = help.Facilities.Where(f => f != room).Select(WaitSubject.OfFacility).FirstOrDefault();
        return help.Kind switch
        {
            HelpKind.Nobody or HelpKind.BeingMade when several => new(needs, null),
            // Worded as an order plan's warning is (Warnings, below), so the room and the plan never say one shortage
            // two ways.
            HelpKind.Nobody when Mined(catalog, item.Id) => new($"{needs}: MINING ONLY", WaitSubject.LaunchPad),
            HelpKind.Nobody when NothingMakes(catalog, item.Id) => new($"{needs} · NOTHING ABOARD MAKES {it}", null),
            HelpKind.Nobody => new($"{needs} · NOBODY IS MAKING {it}", null),
            HelpKind.BeingMade => new($"{needs} · BEING MADE", null),
            HelpKind.OnTheWay => new($"{needs} · ON THE WAY", null),
            HelpKind.StorageFull => new($"{needs} · STORAGE IS FULL", MainHold(snapshot)),
            HelpKind.Loop => new($"{needs} · {Join(help.Facilities.Select(Label).ToList())} ARE WAITING ON EACH OTHER", facility),
            HelpKind.WillMake => new($"{needs} · {Label(help.Facilities[0])} WILL MAKE {it}", facility),
            HelpKind.Behind => new($"{needs} · REACTORS ARE MAKING {Names(catalog, help.Items)} FIRST", facility),
            HelpKind.Lacking => new($"{needs} · REACTORS NEED {Names(catalog, help.Items, "OR")}", facility),
            HelpKind.Locked => new($"{needs} · REACTORS ARE STOPPED BY A LOCKED RECIPE", facility),
            _ => throw new ArgumentOutOfRangeException(nameof(help), help.Kind, "A kind of help with no words."),
        };

        string Label(ExecutorId id) => snapshot.LabelOf(id).ToUpperInvariant();
    }

    private static WaitSubject? MainHold(WorldSnapshot snapshot) =>
        snapshot.Hold is { } hold ? WaitSubject.OfStorage(hold) : null;

    /// <summary>
    /// <c>FACTORY BETA'S PROGRAM TAKES NO ORDERED WORK</c>, or null when it takes some: the order list's reason for an
    /// order waiting on it, and the plan's warning before one is placed there.
    /// </summary>
    public static string? TakesNoOrderedWork(WorldSnapshot snapshot, ExecutorId room)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Executor(room) is { Program: { } runs } facility
            && snapshot.Program(runs) is { TakesOrderedWork: false }
                ? $"{facility.Label.ToUpperInvariant()}'S PROGRAM TAKES NO ORDERED WORK"
                : null;
    }

    /// <summary>
    /// What a plan warns of before approval, in this order: material only mining brings, or nothing
    /// aboard makes (Decision 1); a room whose program would never begin its job; stock other unfinished orders also count on (Decision 6); void dust the
    /// passive source has still to gather; and storage it would overfill (Decision 5). Warnings never
    /// stop approval: the plan's <see cref="OrderPlan.Refusal"/> does, and is shown in its own words.
    /// Its raw materials are no part of this: each has a line of its own (<see cref="Raw"/>).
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

            // The room's own test (Missing): NOTHING ABOARD MAKES only when no recipe in the catalog
            // makes it, locked or not; an item a locked recipe makes can be made once it is opened.
            warnings.Add(Mined(catalog, shortage.Item) ? $"NEEDS {Amount(item, shortage.Quantity)}: MINING ONLY"
                : NothingMakes(catalog, shortage.Item) ? $"NOTHING ABOARD MAKES {Upper(item)}"
                : $"NEEDS {Amount(item, shortage.Quantity)} · NOBODY IS MAKING {Pronoun(item, shortage.Quantity)}");
        }

        foreach (var room in plan.Jobs.Select(j => j.Room).Distinct())
        {
            if (TakesNoOrderedWork(snapshot, room) is { } never)
            {
                warnings.Add(never);
            }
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

    /// <summary>
    /// Where one raw material of a plan comes from, beside its amount (reactor program spec, Decision 1):
    /// <c>IN STORAGE</c> when storage covers it, or what storage has and then what brings the rest,
    /// <c>REACTORS MUST MAKE 6,240 kg</c>, <c>MINE MORE, OR WAIT ON VOID DUST</c> or <c>MINING ONLY</c>.
    /// It tells the player before approval whether to mine, and none of it stops the approval.
    /// </summary>
    public static string Raw(RawNeed raw, OrderPlan plan, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(raw);
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(catalog);

        string Short(long quantity) => catalog.Item(raw.Item) is { } item ? ItemQuantity.Short(item, quantity) : $"{quantity}";
        if (raw.Source == RawSource.InStorage)
        {
            return "IN STORAGE";
        }

        var stored = raw.InStorage > 0 ? $"IN STORAGE {Short(raw.InStorage)}" : "NONE IN STORAGE";
        return $"{stored} · " + raw.Source switch
        {
            RawSource.Reactors => $"REACTORS MUST MAKE {Short(raw.Needed - raw.InStorage)}",
            RawSource.MineOrWait => $"MINE MORE, OR WAIT ON {Gathered(plan, catalog)}",
            RawSource.MineOnly => "MINING ONLY",
            _ => throw new ArgumentOutOfRangeException(nameof(raw), raw.Source, "A raw material's source with no words."),
        };
    }

    /// <summary>What the reactors can make the plan's raw materials from with nothing mined: <c>VOID DUST</c>.</summary>
    private static string Gathered(OrderPlan plan, ContentCatalog catalog) =>
        Join(plan.Raws.Where(r => r.Source == RawSource.Reactors)
            .SelectMany(r => RecipeSupply.GatheredInputs(r.Item, catalog.Schematics))
            .Distinct()
            .Select(i => Name(catalog, i))
            .ToList());

    /// <summary>
    /// An order sending goods to a slot whose jobs are made and whose goods are not in storage for it
    /// (final fix wave, item 1): <c>WAITING: NONE IN STORAGE · NOBODY IS MAKING THEM</c> (IT for a weighed
    /// amount or one piece still to arrive), or with <c>ON THE WAY</c> or <c>BEING MADE</c>. It only words the kernel's
    /// answer (<see cref="OrderReading.Help"/>); nothing is repaired, and the order still waits.
    /// </summary>
    public static string Undelivered(OrderReading order, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(catalog);
        return "WAITING: NONE IN STORAGE · " + order.Help?.Kind switch
        {
            HelpKind.OnTheWay => "ON THE WAY",
            HelpKind.BeingMade => "BEING MADE",
            HelpKind.Nobody =>
                $"NOBODY IS MAKING {(catalog.Item(order.Goal.Item) is { } item ? Pronoun(item, order.Goal.Quantity - order.Delivered) : "IT")}",
            var kind => throw new ArgumentOutOfRangeException(nameof(order), kind, "An order's help with no words."),
        };
    }

    /// <summary>What a reactor's batch makes, or null for one with no batch and for anything else.</summary>
    internal static ItemId? Making(ExecutorState executor, ContentCatalog catalog) =>
        executor is { Type: FacilityType.MatterReactor, Room: { Kits: > 0, Recipe: { } recipe } }
        && catalog.Schematics.TryGet(recipe, out var schematic)
            ? schematic.Output.Item
            : null;

    // ---- Planning's passive shortfall -----------------------------------------------------------

    /// <summary>
    /// Built facilities that run no program and are set up for a recipe making the item, in declaration
    /// order: the dust collector, which gathers by itself (the kernel's <c>IsMadePassively</c>).
    /// </summary>
    private static IReadOnlyList<ExecutorState> PassiveMakers(WorldSnapshot snapshot, ContentCatalog catalog, ItemId item) =>
        snapshot.Executors.Where(e => e is { Built: true, Room: null, Configured: { } configured }
                && e.Type != FacilityType.MissionDock
                && catalog.Schematics.TryGet(configured, out var schematic) && schematic.Output.Item == item)
            .ToList();

    /// <summary>
    /// Each passively made item the plan needs beyond what storage has free, in the order the plan
    /// first uses it. Planning leaves such an item neither a job nor a shortage, since it comes by
    /// itself, so a plan on void dust the extractor has yet to gather read as covered.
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

    /// <summary>An item's name in capitals by its id, or the id itself for one the catalog has lost.</summary>
    private static string Name(ContentCatalog catalog, ItemId item) =>
        catalog.Item(item) is { } definition ? Upper(definition) : item.Value.ToUpperInvariant();

    private static string Names(ContentCatalog catalog, IEnumerable<ItemId> items, string last = "AND") =>
        Join(items.Select(i => Name(catalog, i)).ToList(), last);

    /// <summary><c>A</c>, <c>A AND B</c>, <c>A, B AND C</c>, or with <c>OR</c> where any one would do.</summary>
    private static string Join(IReadOnlyList<string> names, string last = "AND") => names.Count switch
    {
        0 => string.Empty,
        1 => names[0],
        _ => string.Join(", ", names.Take(names.Count - 1)) + $" {last} " + names[^1],
    };
}
