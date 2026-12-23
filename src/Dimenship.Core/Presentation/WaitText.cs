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
/// <b>Readings, never rules.</b> The kernel names why a room waits (<see cref="RoomWait"/>, with what is
/// missing and whether help is coming); everything here only words that answer, and where the snapshot
/// can say more (the help is goods already on their way, two rooms wait on each other, the only makers
/// are stopped by a full storage) it says that instead. Nothing a room does depends on these words, so a
/// reading that grew a rule of its own would be a cause the player reads and the kernel never acts on.
/// Where the snapshot cannot support a sharper reading, the plain one stands: a guess shown as a cause
/// is the lie Decision 6 exists to prevent.
/// </para>
/// <para>
/// One place for every sentence, because the room inspector, the forms that plan an order and the replay all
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
            RoomWait.MissingMaterial => Missing(room, catalog, help: null),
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
    /// A room's wait as a screen shows it: <see cref="For(RoomState, ContentCatalog)"/>, sharpened by what
    /// the snapshot shows of the rest of the vessel when the room lacks material. Throws for an executor
    /// the snapshot does not have; answers the plain reading's <c>NOTHING TO DO</c> for one that is not a room.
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

        var hold = snapshot.Hold is { } main ? WaitSubject.OfStorage(main) : null;
        if (state is not { Wait: RoomWait.MissingMaterial, Missing: { } missing })
        {
            var subject = RoomWaitTable.Of(state.Wait).Subject switch
            {
                null => null,
                WaitSubjectKind.Storage => hold,
                WaitSubjectKind.Orders => WaitSubject.Orders,
                var kind => throw new InvalidOperationException($"The wait '{state.Wait}' alone cannot say which {kind} it is about."),
            };
            return new WaitReading(For(state, catalog), subject);
        }

        if (state.AnyOf.Count > 1)
        {
            var help = HelpForAnyOf(snapshot, catalog, state);
            return new WaitReading(AnyOf(state, catalog, help), help == HelpKind.StorageFull ? hold : null);
        }

        // The kernel names it only while none is being made or coming, so nothing else here could say more.
        if (state.AnsweredBy is { } answering && catalog.Item(missing.Item) is { } part
            && snapshot.Executor(answering) is { } maker)
        {
            return new WaitReading(
                $"NEEDS {Amount(part, missing.Quantity)} · {maker.Label.ToUpperInvariant()} WILL MAKE {Pronoun(part, missing.Quantity)}",
                WaitSubject.OfFacility(maker.Id));
        }

        if (!state.SomebodyIsMakingIt && Lacking(snapshot, catalog, missing.Item) is { } lacking && catalog.Item(missing.Item) is { } item)
        {
            return new WaitReading($"NEEDS {Amount(item, missing.Quantity)} · {lacking.Text}", WaitSubject.OfFacility(lacking.Reactor));
        }

        var reading = Help(snapshot, catalog, executor);
        var text = Missing(state, catalog, reading);
        if (!state.SomebodyIsMakingIt)
        {
            return new WaitReading(text, Mined(catalog, missing.Item) ? WaitSubject.LaunchPad : null);
        }

        return new WaitReading(text, reading switch
        {
            { Kind: HelpKind.StorageFull } => hold,
            { Subject: { } facility } => WaitSubject.OfFacility(facility),
            _ => null,
        });
    }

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
    /// amount or one piece still to arrive), or with <c>ON THE WAY</c> or <c>BEING MADE</c> when the kernel
    /// says help is coming (<see cref="OrderReading.HelpComing"/>), split as a room's wait is: ON THE WAY
    /// when no room's job and no passive source makes it and goods already made are going home, BEING
    /// MADE otherwise. It only words the kernel's answer; nothing is repaired, and the order still waits.
    /// </summary>
    public static string Undelivered(OrderReading order, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(order);
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);

        const string none = "WAITING: NONE IN STORAGE";
        var item = order.Goal.Item;
        if (!order.HelpComing)
        {
            var left = order.Goal.Quantity - order.Delivered;
            return $"{none} · NOBODY IS MAKING {(catalog.Item(item) is { } definition ? Pronoun(definition, left) : "IT")}";
        }

        var onTheWay = RoomsMaking(snapshot, catalog, item, except: null).Count == 0
            && PassiveMakers(snapshot, catalog, item).Count == 0
            && GoingHome(snapshot, catalog, item);
        return onTheWay ? $"{none} · ON THE WAY" : $"{none} · BEING MADE";
    }

    // ---- The kernel's own reading of help ---------------------------------------------------------
    // Beside the old words until random play has shown the two agree; no screen reads these yet.

    /// <summary>A room's wait as <see cref="Reading"/> words it, taking what help is coming from <see cref="RoomState.Help"/>.</summary>
    internal static WaitReading FromHelp(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId room)
    {
        if (snapshot.Executor(room)?.Room is not { Wait: RoomWait.MissingMaterial, Missing: { } missing, Help: { } help } state
            || catalog.Item(missing.Item) is not { } item)
        {
            return Reading(snapshot, catalog, room);
        }

        // Any of several sources would do, so it names them all and gives no amount: naming the first alone sent the
        // player to mine while the extractor was already bringing the second.
        var several = state.AnyOf.Count > 1;
        var needs = several
            ? $"NEEDS {Join(Names(catalog, state.AnyOf), "OR")}"
            : $"NEEDS {Amount(item, missing.Quantity)}";
        var it = Pronoun(item, missing.Quantity);
        var about = help.Kind == Simulation.HelpKind.Loop ? help.Facilities.Where(f => f != room) : help.Facilities;
        var facility = about.Select(WaitSubject.OfFacility).FirstOrDefault();
        return help.Kind switch
        {
            Simulation.HelpKind.Nobody or Simulation.HelpKind.BeingMade when several => new(needs, null),
            Simulation.HelpKind.Nobody when Mined(catalog, item.Id) => new($"{needs}: MINING ONLY", WaitSubject.LaunchPad),
            Simulation.HelpKind.Nobody when NothingMakes(catalog, item.Id) => new($"{needs} · NOTHING ABOARD MAKES {it}", null),
            Simulation.HelpKind.Nobody => new($"{needs} · NOBODY IS MAKING {it}", null),
            Simulation.HelpKind.BeingMade => new($"{needs} · BEING MADE", null),
            Simulation.HelpKind.OnTheWay => new($"{needs} · ON THE WAY", null),
            Simulation.HelpKind.StorageFull =>
                new($"{needs} · STORAGE IS FULL", snapshot.Hold is { } hold ? WaitSubject.OfStorage(hold) : null),
            Simulation.HelpKind.Loop => new($"{needs} · {Join(Labels(snapshot, help.Facilities))} ARE WAITING ON EACH OTHER", facility),
            Simulation.HelpKind.Behind when help.Items.Count == 0 =>
                new($"{needs} · {Labels(snapshot, help.Facilities)[0]} WILL MAKE {it}", facility),
            Simulation.HelpKind.Behind => new($"{needs} · REACTORS ARE MAKING {Join(Names(catalog, help.Items))} FIRST", facility),
            Simulation.HelpKind.Lacking => new($"{needs} · REACTORS NEED {Join(Names(catalog, help.Items), "OR")}", facility),
            Simulation.HelpKind.Locked => new($"{needs} · REACTORS ARE STOPPED BY A LOCKED RECIPE", facility),
            _ => throw new ArgumentOutOfRangeException(nameof(room), help.Kind, "A kind of help with no words."),
        };
    }

    /// <summary>An undelivered order's wait as <see cref="Undelivered"/> words it, taking what help is coming from <see cref="OrderReading.Help"/>.</summary>
    internal static string FromHelp(OrderReading order, ContentCatalog catalog) => "WAITING: NONE IN STORAGE · " + order.Help?.Kind switch
    {
        Simulation.HelpKind.OnTheWay => "ON THE WAY",
        Simulation.HelpKind.BeingMade => "BEING MADE",
        Simulation.HelpKind.Nobody =>
            $"NOBODY IS MAKING {(catalog.Item(order.Goal.Item) is { } item ? Pronoun(item, order.Goal.Quantity - order.Delivered) : "IT")}",
        var kind => throw new ArgumentOutOfRangeException(nameof(order), kind, "An order's help with no words."),
    };

    private static IReadOnlyList<string> Names(ContentCatalog catalog, IEnumerable<ItemId> items) =>
        items.Select(i => Name(catalog, i)).ToList();

    private static IReadOnlyList<string> Labels(WorldSnapshot snapshot, IEnumerable<ExecutorId> facilities) =>
        facilities.Select(id => snapshot.LabelOf(id).ToUpperInvariant()).ToList();

    // ---- The missing-material reading -----------------------------------------------------------

    /// <summary>What the snapshot shows of the help a room waiting on an item can expect.</summary>
    private enum HelpKind
    {
        /// <summary>A job is making it, a passive source gathers it, or the snapshot cannot tell more.</summary>
        BeingMade,

        /// <summary>Nothing is making it; some already made is on its way home to storage (a return or an unloading).</summary>
        OnTheWay,

        /// <summary>Its makers are rooms that each wait, in the end, on one of the others.</summary>
        Loop,

        /// <summary>Every maker is stopped by a full storage.</summary>
        StorageFull,

        /// <summary>A reactor will come to it once what it is making now is done.</summary>
        Behind,

        /// <summary>The reactors that would make it lack something themselves, which is coming.</summary>
        ReactorsNeed,
    }

    /// <summary>
    /// A reading of help, and the names its sentence needs: the rooms of a loop, or what reactors make first or lack.
    /// <paramref name="Subject"/> is the facility the sentence is about (<see cref="WaitSubject"/>): the first room of
    /// the loop that is not the waiting one, the first reactor busy first, or the first reactor that lacks a source.
    /// </summary>
    private sealed record HelpReading(HelpKind Kind, IReadOnlyList<string> Names, ExecutorId? Subject = null);

    private static string Missing(RoomState room, ContentCatalog catalog, HelpReading? help)
    {
        if (room.AnyOf.Count > 1)
        {
            return AnyOf(room, catalog, null);
        }

        if (room.Missing is not { } missing || catalog.Item(missing.Item) is not { } item)
        {
            return RoomWaitTable.Of(RoomWait.MissingMaterial).Words;
        }

        var needs = $"NEEDS {Amount(item, missing.Quantity)}";
        if (!room.SomebodyIsMakingIt)
        {
            // A mined material reads as an order plan's warning does (Warnings, below), so the room and
            // the plan never word one shortage two ways (fix round 1, item 5). Help coming (ON THE WAY,
            // a loop) is read first, in the branch below, because the kernel says some is.
            return Mined(catalog, missing.Item) ? $"{needs}: MINING ONLY"
                : NothingMakes(catalog, missing.Item)
                ? $"{needs} · NOTHING ABOARD MAKES {Pronoun(item, missing.Quantity)}"
                : $"{needs} · NOBODY IS MAKING {Pronoun(item, missing.Quantity)}";
        }

        return help?.Kind switch
        {
            HelpKind.OnTheWay => $"{needs} · ON THE WAY",
            HelpKind.Loop => $"{needs} · {Join(help.Names)} ARE WAITING ON EACH OTHER",
            HelpKind.StorageFull => $"{needs} · STORAGE IS FULL",
            HelpKind.Behind => $"{needs} · REACTORS ARE MAKING {Join(help.Names)} FIRST",
            HelpKind.ReactorsNeed => $"{needs} · REACTORS NEED {Join(help.Names, "OR")}",
            _ => $"{needs} · BEING MADE",
        };
    }

    /// <summary>
    /// A reactor whose program looked for more than one source and found none: any would do, so it names
    /// them all and gives no amount, <c>NEEDS MATTER MIX OR VOID DUST</c>. Naming the first alone sent the
    /// player to mine while the extractor was already bringing the second.
    /// </summary>
    private static string AnyOf(RoomState room, ContentCatalog catalog, HelpKind? help)
    {
        var needs = $"NEEDS {Join(room.AnyOf.Select(i => Name(catalog, i)).ToList(), "OR")}";
        return help switch
        {
            HelpKind.OnTheWay => $"{needs} · ON THE WAY",
            HelpKind.StorageFull => $"{needs} · STORAGE IS FULL",
            _ => needs,
        };
    }

    /// <summary>
    /// The help on its way for any of the sources: a full storage first, since then none of it can land, and
    /// null when there is nothing more to say than what is needed.
    /// </summary>
    private static HelpKind? HelpForAnyOf(WorldSnapshot snapshot, ContentCatalog catalog, RoomState room) =>
        !room.SomebodyIsMakingIt ? null
        : HoldIsFull(snapshot) ? HelpKind.StorageFull
        : room.AnyOf.Any(i => GoingHome(snapshot, catalog, i)) ? HelpKind.OnTheWay
        : null;

    /// <summary>
    /// The built reactors whose program has a line making the item, in declaration order. A line for a
    /// recipe not unlocked counts here: the kernel says whether help is coming, and this says only whose
    /// reading explains it.
    /// </summary>
    private static IReadOnlyList<ExecutorState> ReactorsFor(WorldSnapshot snapshot, ItemId item) =>
        snapshot.Executors.Where(e => e is { Built: true, Type: FacilityType.MatterReactor, Room: { } room }
                && snapshot.Program(room.Program) is { } program
                && ProgramPath.Any(program.Rules, step => step is SetJob job && job.Product == item))
            .ToList();

    /// <summary>
    /// Whether a room has a batch of the item that counts as help whoever waits, as the kernel counts it: a
    /// reactor's, or a factory's that its own program chose. A factory's batch for an order is that order's.
    /// </summary>
    private static bool IsMaking(WorldSnapshot snapshot, ExecutorState room, ContentCatalog catalog, ItemId item) =>
        Making(room, catalog) == item
        || (room is { Type: FacilityType.Factory, Room: { Kits: > 0, Job: { } job, Product: { } product } } && product == item
            && snapshot.Owning(job) is null);

    /// <summary>What a reactor's batch makes, or null for one with no batch and for anything else.</summary>
    internal static ItemId? Making(ExecutorState executor, ContentCatalog catalog) =>
        executor is { Type: FacilityType.MatterReactor, Room: { Kits: > 0, Recipe: { } recipe } }
        && catalog.Schematics.TryGet(recipe, out var schematic)
            ? schematic.Output.Item
            : null;

    /// <summary>
    /// Why no reactor can make an item now (reactor program spec, Decision 6): what those that would make it
    /// lack, or that a locked recipe stops them; null when no reactor would, which is then nobody making it.
    /// The reactor is the first the sentence speaks of: one that lacks a source, or one whose recipe is locked.
    /// </summary>
    private static (string Text, ExecutorId Reactor)? Lacking(WorldSnapshot snapshot, ContentCatalog catalog, ItemId item)
    {
        var reactors = ReactorsFor(snapshot, item);
        var lacks = ReactorsLack(reactors, catalog);
        if (lacks.Count > 0)
        {
            return ($"REACTORS NEED {Join(lacks, "OR")}", FirstLacking(reactors));
        }

        return reactors.FirstOrDefault(r => r.Room!.Wait == RoomWait.RecipeLocked) is { } locked
            ? ("REACTORS ARE STOPPED BY A LOCKED RECIPE", locked.Id)
            : null;
    }

    /// <summary>The first of <paramref name="reactors"/> waiting for material, which <see cref="ReactorsLack"/> reads first.</summary>
    private static ExecutorId FirstLacking(IEnumerable<ExecutorState> reactors) =>
        reactors.First(r => r.Room is { Wait: RoomWait.MissingMaterial }).Id;

    /// <summary>Every source the reactors waiting for material looked for, once each, in the order they looked.</summary>
    private static IReadOnlyList<string> ReactorsLack(IEnumerable<ExecutorState> reactors, ContentCatalog catalog) =>
        reactors.Where(r => r.Room is { Wait: RoomWait.MissingMaterial })
            .SelectMany(r => r.Room!.AnyOf.Count > 0 ? r.Room.AnyOf
                : r.Room.Missing is { } missing ? new[] { missing.Item } : Array.Empty<ItemId>())
            .Distinct()
            .Select(i => Name(catalog, i))
            .ToList();

    /// <summary>
    /// What explains the wait for an item reactors make when none has a batch for it: storage full, what they
    /// are making first, what they lack, or null when the snapshot cannot tell more.
    /// </summary>
    private static HelpReading? ReactorHelp(WorldSnapshot snapshot, ContentCatalog catalog, ItemId item)
    {
        var reactors = ReactorsFor(snapshot, item);
        if (reactors.Count == 0 || reactors.Any(r => IsMaking(snapshot, r, catalog, item)))
        {
            return null;
        }

        if (reactors.All(r => r.Room!.Wait == RoomWait.StorageFull))
        {
            return new HelpReading(HelpKind.StorageFull, Array.Empty<string>());
        }

        var first = reactors.Select(r => Making(r, catalog)).OfType<ItemId>().Distinct().Select(i => Name(catalog, i)).ToList();
        if (first.Count > 0)
        {
            return new HelpReading(HelpKind.Behind, first, reactors.First(r => Making(r, catalog) is not null).Id);
        }

        var lacks = ReactorsLack(reactors, catalog);
        return lacks.Count > 0 ? new HelpReading(HelpKind.ReactorsNeed, lacks, FirstLacking(reactors)) : null;
    }

    /// <summary>
    /// What the snapshot shows of the help the kernel says is coming for a waiting room. Read only when
    /// the kernel says some is: when it says none, nothing here could make it come.
    /// <para>
    /// Two readings of goods already made are kept apart. <see cref="InHand"/> is the kernel's own
    /// <c>OnItsWayToStorage</c> (Scrap waiting in a room, a return or an unloading not yet landed, a cut
    /// call's cargo going back, a run of an order's job in hand or waiting to be put down, whatever its
    /// order, or a reactor's for a need): any of it means the room is not stuck, so it
    /// rules out the loop reading. <see cref="GoingHome"/> is the narrower ON THE WAY: only goods made and
    /// travelling home (and Scrap waiting to go), never a run still being made, which reads BEING MADE,
    /// and never a standing transfer, which is not goods the vessel made for anyone.
    /// </para>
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
        var goingHome = GoingHome(snapshot, catalog, item);

        if (makers.Count == 0 && passive.Count == 0)
        {
            // Goods that cannot land for a full storage are on no way: a reactor's batch is over once its
            // goods leave, so nothing else would tell the player that storage is what stops them.
            return goingHome
                ? new HelpReading(HoldIsFull(snapshot) ? HelpKind.StorageFull : HelpKind.OnTheWay, Array.Empty<string>())
                : ReactorHelp(snapshot, catalog, item);
        }

        if (passive.Count == 0 && !InHand(snapshot, catalog, item) && Loop(snapshot, catalog, waiting) is { Count: > 0 } loop)
        {
            var labels = loop.Select(id => snapshot.LabelOf(id).ToUpperInvariant()).ToList();
            return new HelpReading(HelpKind.Loop, labels, loop.First(id => id != waiting.Id));
        }

        var holdFull = HoldIsFull(snapshot);
        if ((!goingHome || holdFull)
            && makers.All(m => m.Room?.Wait == RoomWait.StorageFull)
            && passive.All(p => holdFull || p.BlockReason == PostponeReason.DestinationFull))
        {
            return new HelpReading(HelpKind.StorageFull, Array.Empty<string>());
        }

        // A stock order waiting its turn in a reactor is a maker, and the turn comes after the needs.
        return (passive.Count == 0 && !goingHome ? ReactorHelp(snapshot, catalog, item) : null)
            ?? new HelpReading(HelpKind.BeingMade, Array.Empty<string>());
    }

    /// <summary>
    /// The rooms other than <paramref name="except"/> with a job of an unfinished order not held that
    /// still has a run to make <paramref name="item"/>, and those with a batch of it their own program chose, in
    /// declaration order: the work under way the kernel counts as help coming. A job in the waiting room itself sits behind the job that waits; an order waiting
    /// on its delivery passes no room over (<paramref name="except"/> null).
    /// </summary>
    private static IReadOnlyList<ExecutorState> RoomsMaking(
        WorldSnapshot snapshot, ContentCatalog catalog, ItemId item, ExecutorId? except)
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

        return snapshot.Executors
            .Where(e => rooms.Contains(e.Id) || (e.Id != except && IsMaking(snapshot, e, catalog, item)))
            .ToList();
    }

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
    /// Whether some of the item is made and going home to the main storage: Scrap a cancel left in a room,
    /// which goes home as an ordinary return once put down, a room's return or a pad's unloading into
    /// the main storage not yet fully landed, cargo aboard a call cut short that goes back to storage
    /// as it lands (<see cref="TaskInstanceState.GoingHome"/>, Task 12, C), or goods in a room that it
    /// sends home at the end of this tick and no return carries yet (<see cref="RoomState.SendingHome"/>,
    /// fix round 3). A standing transfer the
    /// scenario seeded is not counted: nothing says its goods were made for anyone, and the kernel does
    /// not count it either.
    /// </summary>
    private static bool GoingHome(WorldSnapshot snapshot, ContentCatalog catalog, ItemId item)
    {
        if (item == catalog.Scrap && snapshot.Executors.Any(e => e.Room is { PendingScrap: > 0 }))
        {
            return true;
        }

        if (snapshot.Executors.Any(e => e.Room is { } room && room.SendingHome.Any(g => g.Item == item)))
        {
            return true;
        }

        return snapshot.Hold is { } hold && snapshot.Tasks.Any(t => t.State != TaskState.Complete
            && t.Action is Transfer { Quantity: { } quantity } transfer && transfer.Item == item
            && (t.Purpose is HaulPurpose.Return or HaulPurpose.Unload && transfer.To == hold && t.MovedQuantity < quantity
                || t.GoingHome));
    }

    /// <summary>
    /// The kernel's <c>OnItsWayToStorage</c> read off the snapshot: goods going home
    /// (<see cref="GoingHome"/>), or a run of the item in hand or waiting to be put down that is a job of
    /// an order, whatever that order's state, or a batch a room's own program chose. Help in hand: a room waiting on
    /// it is not stuck. Any other run is not counted, as the kernel does not count it: read as help, it hid a
    /// loop the kernel says nobody will break.
    /// </summary>
    private static bool InHand(WorldSnapshot snapshot, ContentCatalog catalog, ItemId item) =>
        GoingHome(snapshot, catalog, item)
        || snapshot.Executors.Any(e => IsMaking(snapshot, e, catalog, item) || e.RunOutput is { } output && output.Item == item
            && e.CurrentTask is { } task && snapshot.Owning(task) is not null);

    private static bool HoldIsFull(WorldSnapshot snapshot) =>
        snapshot.Hold is { } hold
        && snapshot.Storage(hold) is { FillPermille: >= StorageArchetype.FullHold };

    /// <summary>
    /// The loop the waiting room is stuck on, its rooms in the order the sentence names them, or none. The stuck rooms are those that lack
    /// material with no passive source and no help in hand, and whose every maker is itself stuck: the
    /// largest such set, found by striking out, until none is left to strike, any room one of whose makers
    /// is not in it. A stuck room waits only on stuck rooms, so following its makers always comes to a loop.
    /// <para>
    /// A room on a loop (it can reach itself back through its makers) names its loop, the rooms that reach
    /// it and that it reaches, in the order it reaches them and itself last. A room behind a loop is not
    /// in it and nothing it does could free it, so it names the first loop it reaches and not itself. Only
    /// one loop is ever named: a loop that reaches another, which never reaches back, is a second loop, and
    /// merging them would send the player to break a loop that is not theirs to break.
    /// </para>
    /// </summary>
    private static IReadOnlyList<ExecutorId> Loop(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorState waiting)
    {
        var makersOf = new Dictionary<ExecutorId, IReadOnlyList<ExecutorState>>();
        foreach (var executor in snapshot.Executors)
        {
            if (executor.Room is { Wait: RoomWait.MissingMaterial, SomebodyIsMakingIt: true, Missing: { } missing }
                && PassiveMakers(snapshot, catalog, missing.Item).Count == 0
                && !InHand(snapshot, catalog, missing.Item))
            {
                makersOf[executor.Id] = RoomsMaking(snapshot, catalog, missing.Item, executor.Id);
            }
        }

        var stuck = makersOf.Where(m => m.Value.Count > 0).Select(m => m.Key).ToHashSet();
        bool struck;
        do
        {
            struck = stuck.RemoveWhere(id => makersOf[id].Any(maker => !stuck.Contains(maker.Id))) > 0;
        }
        while (struck);

        if (!stuck.Contains(waiting.Id))
        {
            return Array.Empty<ExecutorId>();
        }

        // Every stuck room the waiting room reaches through its makers, in the order it reaches them:
        // breadth first, each room's makers in declaration order.
        var reach = Reach(makersOf, waiting.Id);
        var onLoop = reach.Contains(waiting.Id);
        var loopOf = onLoop ? waiting.Id : reach.First(id => Reach(makersOf, id).Contains(id));
        var members = Reach(makersOf, loopOf).Where(id => Reach(makersOf, id).Contains(loopOf)).ToHashSet();

        var named = reach.Where(id => id != waiting.Id && members.Contains(id)).ToList();
        if (onLoop)
        {
            named.Add(waiting.Id);
        }

        return named;
    }

    /// <summary>
    /// The rooms <paramref name="from"/> reaches through its makers, breadth first in declaration order,
    /// not counting itself unless a path leads back to it.
    /// </summary>
    private static List<ExecutorId> Reach(IReadOnlyDictionary<ExecutorId, IReadOnlyList<ExecutorState>> makersOf, ExecutorId from)
    {
        var order = new List<ExecutorId>();
        var seen = new HashSet<ExecutorId>();
        var queue = new Queue<ExecutorId>();
        queue.Enqueue(from);
        while (queue.Count > 0)
        {
            foreach (var maker in makersOf[queue.Dequeue()])
            {
                if (seen.Add(maker.Id))
                {
                    order.Add(maker.Id);
                    queue.Enqueue(maker.Id);
                }
            }
        }

        return order;
    }

    // ---- Planning's passive shortfall -----------------------------------------------------------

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

    /// <summary><c>A</c>, <c>A AND B</c>, <c>A, B AND C</c>, or with <c>OR</c> where any one would do.</summary>
    private static string Join(IReadOnlyList<string> names, string last = "AND") => names.Count switch
    {
        0 => string.Empty,
        1 => names[0],
        _ => string.Join(", ", names.Take(names.Count - 1)) + $" {last} " + names[^1],
    };
}
