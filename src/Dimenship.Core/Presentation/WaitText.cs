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
    /// <summary>
    /// What a room waits for on the computer (<see cref="LacksCores"/>). With enough free the figures would read as a fault, so a
    /// room behind another says that; and the first in line, which starts as time runs, says no more than that it waits.
    /// </summary>
    private static string ForCores(CoreWait wait, ComputerReading computer)
    {
        if (wait.Needs > wait.Free)
        {
            return LacksCores(wait.Needs, wait.Free, computer);
        }

        var waiting = RoomWaitTable.Of(RoomWait.NoCores).Words;
        return wait.AnotherIsFirst ? $"{waiting}: ANOTHER FACILITY IS FIRST" : waiting;
    }

    /// <summary>
    /// What a room, or the computer's scan, lacks of the computer: <c>WAITING FOR MICRO-CORES: NEEDS 4, 2.1 FREE</c>, with what an open
    /// simulation uses, because closing it is the one way to have them sooner.
    /// </summary>
    public static string LacksCores(long needs, long free, ComputerReading computer)
    {
        var simulation = computer.SimulationOpen ? $" · A SIMULATION USES {CoreText.Figure(computer.Simulation)}" : string.Empty;
        return $"{RoomWaitTable.Of(RoomWait.NoCores).Words}: NEEDS {CoreText.Figure(needs)}, {CoreText.Reading(free)} FREE{simulation}";
    }

    /// <summary>A room's wait other than for material, which is <see cref="Lacking"/>'s to word.</summary>
    private static string Plain(RoomState room, WorldSnapshot snapshot, ContentCatalog catalog)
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
            RoomWait.RecipeLocked when room.Recipe is { } recipe =>
                $"{JobRecipe.Label(catalog, recipe).ToUpperInvariant()} IS NOT UNLOCKED YET",
            RoomWait.NoCores when room.ForCores is { } wait && snapshot.Computer is { } computer => ForCores(wait, computer),
            _ => RoomWaitTable.Of(room.Wait).Words,
        };
    }

    /// <summary>
    /// A share of a room's time as TIME names it. A category a room's wait counts under is named as the
    /// wait line names that wait (<c>STORAGE FULL</c>, <c>WAITING FOR DELIVERY</c>), so the two readings beside
    /// each other in the inspector never name one thing two ways. One that counts two waits names both.
    /// </summary>
    public static string Time(UtilizationCategory category) => category switch
    {
        UtilizationCategory.Working => "WORKING",
        UtilizationCategory.Idle => "IDLE",
        UtilizationCategory.WaitingForDelivery => "WAITING FOR DELIVERY",
        UtilizationCategory.MissingMaterial => "MISSING MATERIAL",
        UtilizationCategory.StorageFull => "STORAGE FULL",
        UtilizationCategory.Throttled => "NO POWER OR MICRO-CORES",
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

        return new WaitReading(Plain(state, snapshot, catalog), RoomWaitTable.Of(state.Wait).Subject switch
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
            HelpKind.Nobody => new(needs + Nobody(catalog, item, quantity), Mined(catalog, item.Id) ? WaitSubject.LaunchPad : null),
            HelpKind.BeingMade => new($"{needs} · BEING MADE", null),
            HelpKind.OnTheWay => new($"{needs} · ON THE WAY", null),
            HelpKind.StorageFull => new($"{needs} · STORAGE IS FULL", MainHold(snapshot)),
            HelpKind.Loop => new($"{needs} · {Join(help.Facilities.Select(Label).ToList())} ARE WAITING ON EACH OTHER", facility),
            HelpKind.WillMake => new($"{needs} · {Label(help.Facilities[0])} WILL MAKE {it}", facility),
            HelpKind.Behind => new($"{needs} · REACTORS ARE MAKING {Names(catalog, help.Items)} FIRST", facility),
            HelpKind.Lacking => new(needs + ReactorsNeed(catalog, help.Items), facility),
            HelpKind.Locked => new($"{needs} · REACTORS ARE STOPPED BY A LOCKED RECIPE", facility),
            _ => throw new ArgumentOutOfRangeException(nameof(help), help.Kind, "A kind of help with no words."),
        };

        string Label(ExecutorId id) => snapshot.LabelOf(id).ToUpperInvariant();
    }

    /// <summary>What follows an amount nobody will bring. A room and an order's plan share it, so one shortage is never said two ways.</summary>
    private static string Nobody(ContentCatalog catalog, ItemDefinition item, long quantity) =>
        Mined(catalog, item.Id) ? ": MINING ONLY"
        : NothingMakes(catalog, item.Id) ? $" · NOTHING ABOARD MAKES {Pronoun(item, quantity)}"
        : $" · NOBODY IS MAKING {Pronoun(item, quantity)}";

    private static string ReactorsNeed(ContentCatalog catalog, IReadOnlyList<ItemId> sources) =>
        $" · REACTORS NEED {Names(catalog, sources, "OR")}";

    private static WaitSubject? MainHold(WorldSnapshot snapshot) =>
        snapshot.Hold is { } hold ? WaitSubject.OfStorage(hold) : null;

    /// <summary>
    /// How to get a factory going that waits for a part nobody makes, or null (tasks book their material spec, Decision 4):
    /// <c>QUEUE COMPONENTS ABOVE THIS, OR RUN A PROGRAM THAT MAKES IT</c>. A starting program stops there on purpose, and
    /// the wait line alone says what is wrong and not that both ways out are the player's. Null for what no factory
    /// makes by an unlocked recipe: rock is mined, and metal is a reactor's. A recipe only asked for by name does not count,
    /// or a vessel out of rock would be told to queue metal it has no scrap for. A facility whose program takes no queued
    /// work is told of the program alone, since nothing queued in it would ever begin.
    /// </summary>
    public static string? WayOut(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId room)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        return snapshot.Executor(room)?.Room is { Wait: RoomWait.MissingMaterial, Missing: { } missing, Help.Kind: HelpKind.Nobody }
            && catalog.Item(missing.Item) is { } item
            && catalog.Schematics.ForOutput(item.Id).Any(r =>
                !r.ByRequestOnly && r.RequiredFacilityType == FacilityType.Factory && snapshot.UnlockedRecipes.Contains(r.Id))
                ? TakesNoOrderedWork(snapshot, room) is null
                    ? $"QUEUE {Plural(item)} ABOVE THIS, OR RUN A PROGRAM THAT MAKES IT"
                    : "RUN A PROGRAM THAT MAKES IT"
                : null;
    }

    /// <summary>
    /// <c>FACTORY BETA'S PROGRAM TAKES NO QUEUED WORK</c>, or null when it takes some: the order list's reason for an
    /// order waiting on it, and the plan's warning before one is placed there.
    /// </summary>
    public static string? TakesNoOrderedWork(WorldSnapshot snapshot, ExecutorId room)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Executor(room) is { Program: { } runs } facility
            && snapshot.Program(runs) is { TakesOrderedWork: false }
                ? $"{facility.Label.ToUpperInvariant()}'S PROGRAM TAKES NO QUEUED WORK"
                : null;
    }

    /// <summary>
    /// What a plan warns of before approval, in this order: a room whose program would never begin its job; void dust the
    /// passive source has still to gather, and how long that takes; and storage it would overfill (Decision 5). Warnings never
    /// stop approval: the plan's <see cref="OrderPlan.Refusal"/> does, and is shown in its own words.
    /// What it lacks is no part of this: each ingredient has a line of its own (<see cref="Takes"/>).
    /// </summary>
    public static IReadOnlyList<string> Warnings(OrderPlan plan, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(plan);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);

        var warnings = new List<string>();
        if (plan.Job is { } job && TakesNoOrderedWork(snapshot, job.Room) is { } never)
        {
            warnings.Add(never);
        }

        foreach (var lacked in plan.Takes)
        {
            if (lacked is not { Lacked: > 0 and var shortfall } || catalog.Item(lacked.Item) is not { } item
                || PassiveMakers(snapshot, catalog, lacked.Item).Count == 0)
            {
                continue;
            }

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

    /// <summary>What a task asks for and has not been handed, <c>NEEDS 16 COMPONENTS</c>: its row in a queue says no more than this.</summary>
    public static string Needs(ItemAmount lacked, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return $"NEEDS {(catalog.Item(lacked.Item) is { } item ? Amount(item, lacked.Quantity) : lacked.Item.Value.ToUpperInvariant())}";
    }

    /// <summary>
    /// Where one ingredient of a plan comes from, beside its amount (tasks book their material spec, Decision 8):
    /// <c>IN STORAGE</c> when unbooked stock covers it, or what is lacked and whether anybody makes it,
    /// <c>NEEDS 4 COMPONENTS · NOBODY IS MAKING THEM</c>, or what the reactors that would make it need, in the words the room will wait in. None of it stops the approval.
    /// </summary>
    public static string Takes(Ingredient ingredient, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(ingredient);
        ArgumentNullException.ThrowIfNull(catalog);
        if (ingredient.Lacked <= 0 || catalog.Item(ingredient.Item) is not { } item)
        {
            return "IN STORAGE";
        }

        return Needs(new ItemAmount(item.Id, ingredient.Lacked), catalog)
            + (ingredient.BeingMade ? " · BEING MADE"
                : ingredient.ReactorsNeed.Count > 0 ? ReactorsNeed(catalog, ingredient.ReactorsNeed)
                : Nobody(catalog, item, ingredient.Lacked));
    }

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
        executor is { Type: FacilityType.MatterReactor, Room: { Lots: > 0, Recipe: { } recipe } }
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
    /// How long the passive sources making the item take to gather <paramref name="quantity"/>, from
    /// their own rate: a full run's output over its ticks. Null when no rate can be read.
    /// </summary>
    private static long? TicksToGather(WorldSnapshot snapshot, ContentCatalog catalog, ItemId item, long quantity)
    {
        var perTickNumerator = 0L;
        var perTickDenominator = 1L;
        foreach (var source in PassiveMakers(snapshot, catalog, item))
        {
            var schematic = catalog.Schematics.Get(source.Configured!.Value);
            if (source.Run is not { } run)
            {
                continue;
            }

            var shape = run.Of(schematic);
            var runTicks = shape.TicksOf(shape.FullRun);

            // Rates summed as fractions over a common denominator: integers only.
            perTickNumerator = perTickNumerator * runTicks + shape.FullRun * schematic.Output.Quantity * perTickDenominator;
            perTickDenominator *= runTicks;
        }

        return perTickNumerator <= 0 ? null : IntMath.CeilDiv(quantity * perTickDenominator, perTickNumerator);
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
        catalog.Strata.Any(site => site.Brings.Any(y => y.Item == item));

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
