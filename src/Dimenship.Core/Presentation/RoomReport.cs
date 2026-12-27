using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// What a facility is doing now, or waits to load for, whoever it is for. <paramref name="Order"/> is null for a
/// job its own program chose, which is no order's and in no other list: a factory pressing parts another lacked
/// would show no reason for being at work. <paramref name="Made"/> of <paramref name="Asked"/> is finished, both in milli-units of
/// the product. <paramref name="Asked"/> is 0 while no source is chosen, since how much a full run makes depends on it.
/// </summary>
public sealed record RoomJobNow(ItemId Product, long Made, long Asked, OrderId? Order, bool Waiting);

/// <summary>
/// One thing still needed that this kind of facility makes, as its inspector lists it (reactor program spec,
/// Decisions 2 and 6; facility programs spec, Decision 5): how much storage lacks, how much of that is being made
/// or on its way, and how many orders and how many facilities wait for it.
/// <para>
/// <paramref name="Behind"/> is what the reactors are making while none of this is coming, which is how a
/// player sees that the order of a program's lines is what decides. Without it a list saying 35 kg needed and
/// none coming reads as a reactor that forgot.
/// </para>
/// </summary>
public sealed record RoomNeedRow(ItemId Item, long Needed, long Coming, int Orders, int Facilities, ItemId? Behind);

/// <summary>
/// One task in a facility's queue (tasks book their material spec, Decision 7). <paramref name="Order"/> is null for one its
/// program made, which <paramref name="ByProgram"/> marks: the player cannot move or cancel it, so it has no buttons.
/// <paramref name="InHand"/> is the task the facility's batch is for, and <paramref name="Lacks"/> the first input it asks for
/// and has not been handed. <paramref name="Made"/> of <paramref name="Asked"/> is made, in milli-units of the product. <paramref name="Work"/> is the job itself, for what it takes and makes (<see cref="JobRecipe.Of"/>).
/// </summary>
public sealed record QueueRow(
    OrderId? Order, SchematicId Recipe, long Asked, long Made, bool ByProgram, bool InHand, ItemAmount? Lacks, TaskAction Work);

/// <summary>
/// A room as its inspector shows it (room programs spec, "What the player sees" and Decisions 2, 10
/// and 11): the program's name and the text it runs, printed from the program's own tree;
/// the job it is on; why it waits, in words; and how its recent time went. The tasks it has are its
/// queue, which is <see cref="Queue"/>'s.
/// <para>
/// Projected from the snapshot and thrown away, as every inspector reading is, so the inspector and
/// any other screen cannot read one room two ways. Every part of it is the kernel's own answer worded:
/// the program text is <see cref="RuleText.Lines"/>, the wait is <see cref="WaitText"/>, and the time is
/// the room's utilization window.
/// </para>
/// <para>
/// <see cref="Time"/> is whole percents of the ticks measured, by category, the categories with no ticks
/// left out, and always summing to exactly 100 when anything was measured: each share is rounded down
/// and the points left over go to the largest remainders, ties to the category declared first. Rounding
/// each share alone can show 99 or 101, which reads as time unaccounted for.
/// </para>
/// </summary>
public sealed record RoomReport(
    string Program,
    IReadOnlyList<ProgramLine> ProgramLines,
    string Wait,
    IReadOnlyList<(UtilizationCategory Category, int Percent)> Time)
{
    /// <summary>The job it is on or waits to load for, or null when its program has come to none.</summary>
    public RoomJobNow? Job { get; init; }

    /// <summary>What is needed that its kind makes, the same for every facility of the kind since they share it.</summary>
    public IReadOnlyList<RoomNeedRow> Needs { get; init; } = Array.Empty<RoomNeedRow>();

    /// <summary>
    /// What <see cref="Wait"/> is about, which the inspector offers a button to (issue #80, UX-05), or null. Read with
    /// the words in one <see cref="WaitText.Reading"/>, so the button never goes somewhere the sentence does not name.
    /// </summary>
    public WaitSubject? WaitSubject { get; init; }

    /// <summary>The index in <see cref="ProgramLines"/> of the line that set <see cref="Job"/>, or null with no job.</summary>
    public int? CurrentLine { get; init; }

    /// <summary>The room's report, or null for an executor that is not a room or not in the snapshot.</summary>
    public static RoomReport? For(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId room)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);

        var executor = snapshot.Executor(room);
        if (executor?.Room is not { } state)
        {
            return null;
        }

        var program = snapshot.Program(state.Program);
        var lines = program is null ? Array.Empty<ProgramLine>() : RuleText.Lines(program, catalog);
        var job = JobNow(snapshot, catalog, executor.Archetype, program, state);
        var wait = WaitText.Reading(snapshot, catalog, room);
        return new RoomReport(
            program?.Label ?? state.Program.Value,
            lines,
            wait.Text,
            Shares(executor.Utilization))
        {
            WaitSubject = wait.Subject,
            Needs = NeedsOf(snapshot, catalog, executor.Type),
            Job = job,
            CurrentLine = program is null || job is null ? null
                : RuleText.LineOfJob(program, lines, job.Order is null ? job.Product : null),
        };
    }

    /// <summary>
    /// A facility's tasks in the order they get material: the orders with work here by rank, and each task its program made
    /// just above the first one that takes what it makes, or last when none here does. A batch a program chose is a task too,
    /// until it is done. Empty for a facility that is no room.
    /// </summary>
    public static IReadOnlyList<QueueRow> Queue(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId room)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        if (snapshot.Executor(room)?.Room is not { } state)
        {
            return Array.Empty<QueueRow>();
        }

        ItemAmount? Lacks(SchematicId recipe, OrderId? order) =>
            snapshot.Lacked.FirstOrDefault(l => l.Room == room && l.Recipe == recipe && l.Order == order) is { } lacked
                ? new ItemAmount(lacked.Item, lacked.Amount)
                : null;

        var rows = OrderList.Unfinished(snapshot)
            .SelectMany(o => o.Jobs
                .Where(j => j.Room == room && j.Made < j.Lots)
                .Select(j => Row(o.Id, j.Schematic, j.Lots, j.Made, state.Lots > 0 && state.Job == j.Id, Lacks(j.Schematic, o.Id), j.Work)))
            .ToList();

        var made = state.Standing
            .Select(t => Row(null, t.Recipe, t.Lots, 0, inHand: false, Lacks(t.Recipe, null), new Produce(t.Recipe, t.Lots)))
            .ToList();
        if (state is { Lots: > 0, Recipe: { } running, Job: { } job } && snapshot.Owning(job) is null)
        {
            made.Insert(0, Row(null, running, state.Lots, state.Made, inHand: true, null, new Produce(running, state.Lots)));
        }

        // The tasks that something listed takes go in first, since each may be what another is for: Components for Modules
        // for a Frame. What is then left is for nothing here.
        while (made.Count > 0)
        {
            var next = Math.Max(0, made.FindIndex(m => TakenAt(m) >= 0));
            var row = made[next];
            made.RemoveAt(next);
            var at = TakenAt(row);
            rows.Insert(at < 0 ? rows.Count : at, row);
        }

        return rows;

        QueueRow Row(OrderId? order, SchematicId recipe, int lots, int made, bool inHand, ItemAmount? lacks, TaskAction work)
        {
            var lot = JobRecipe.Of(catalog, work).Output.Quantity;
            return new QueueRow(order, recipe, lots * lot, made * lot, ByProgram: order is null, inHand, lacks, work);
        }

        int TakenAt(QueueRow maker)
        {
            var product = JobRecipe.Of(catalog, maker.Work).Output.Item;
            return rows.FindIndex(r => JobRecipe.Of(catalog, r.Work).Inputs.Any(i => i.Item == product));
        }
    }

    /// <summary>
    /// The job of the facility's batch; with none, the one it could not load for, which for queued work is as
    /// much as its program's line would take of what is left.
    /// </summary>
    private static RoomJobNow? JobNow(
        WorldSnapshot snapshot, ContentCatalog catalog, FacilityArchetypeId machine, FacilityProgram? program, RoomState state)
    {
        if (state.Product is not { } product)
        {
            return null;
        }

        var order = state.Job is { } id ? snapshot.Owning(id) : null;
        var ordered = order?.Jobs.First(j => j.Id == state.Job);
        var lot = ordered is not null ? JobRecipe.Of(catalog, ordered.Work).Output.Quantity
            : state.Recipe is { } running && catalog.Schematics.TryGet(running, out var recipeInHand) ? recipeInHand.Output.Quantity : 0;
        if (state.Lots > 0)
        {
            return new RoomJobNow(product, state.Made * lot, state.Lots * lot, order?.Id, Waiting: false);
        }

        var asked = state.Standing.FirstOrDefault(t => t.Recipe == state.Recipe)?.Lots ?? 0;
        if (ordered is { } job && job.Made < job.Lots && program is not null
            && JobRecipe.Of(catalog, job.Work) is var recipe && catalog.Facility(machine)?.Run?.Of(recipe) is { } shape
            && ProgramPath.All(program.Rules).Select(s => s.Step).OfType<TakeOrderedWork>().FirstOrDefault() is { } take)
        {
            asked = take.Size.Lots(recipe, shape, 0, job.Lots - job.Made);
        }

        return new RoomJobNow(product, 0, asked * lot, order?.Id, Waiting: true);
    }

    /// <summary>
    /// What is needed (<see cref="WorldSnapshot.Needs"/>) of what this kind of facility makes, and for a reactor
    /// good none of which is coming, what the first reactor on something else is making instead.
    /// </summary>
    private static IReadOnlyList<RoomNeedRow> NeedsOf(WorldSnapshot snapshot, ContentCatalog catalog, FacilityType type)
    {
        var making = type == FacilityType.MatterReactor
            ? snapshot.Executors.Select(e => WaitText.Making(e, catalog)).OfType<ItemId>().ToList()
            : new List<ItemId>();
        return snapshot.Needs
            .Where(n => catalog.Schematics.ForOutput(n.Item).Any(s => !s.ByRequestOnly && s.RequiredFacilityType == type))
            .Select(n => new RoomNeedRow(n.Item, n.Needed, n.Coming, n.Orders, n.Facilities,
                n.Coming == 0 && making.Count > 0 ? making[0] : null))
            .ToList();
    }

    /// <summary>
    /// How many unfinished jobs unfinished orders have in a facility, a held order's too, since it keeps its rank and
    /// the room comes back to it on release. The facility's card shows it, and what they are is its queue
    /// (<see cref="OrderList.At"/>). None for a facility that is no room.
    /// </summary>
    public static int OrderedFor(WorldSnapshot snapshot, ExecutorState executor)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(executor);
        return executor.Room is null
            ? 0
            : snapshot.Orders
                .Where(o => o.State == OrderState.Active && o.Place >= 0)
                .Sum(o => o.Jobs.Count(j => j.Room == executor.Id && j.Made < j.Lots));
    }

    private static IReadOnlyList<(UtilizationCategory Category, int Percent)> Shares(UtilizationReading reading)
    {
        var ticks = new (UtilizationCategory Category, long Ticks)[]
        {
            (UtilizationCategory.Working, reading.Working),
            (UtilizationCategory.Idle, reading.Idle),
            (UtilizationCategory.WaitingForDelivery, reading.WaitingForDelivery),
            (UtilizationCategory.MissingMaterial, reading.MissingMaterial),
            (UtilizationCategory.StorageFull, reading.StorageFull),
            (UtilizationCategory.Throttled, reading.Throttled),
            (UtilizationCategory.SwitchingOver, reading.SwitchingOver),
            (UtilizationCategory.Held, reading.Held),
        };

        if (reading.Measured <= 0)
        {
            return Array.Empty<(UtilizationCategory, int)>();
        }

        var shares = ticks
            .Where(t => t.Ticks > 0)
            .Select((t, index) => (t.Category, Index: index, Percent: t.Ticks * 100 / reading.Measured, Remainder: t.Ticks * 100 % reading.Measured))
            .ToList();
        var left = 100 - shares.Sum(s => s.Percent);
        foreach (var share in shares.OrderByDescending(s => s.Remainder).ThenBy(s => s.Index).Take((int)Math.Max(0, left)).ToList())
        {
            var at = shares.IndexOf(share);
            shares[at] = share with { Percent = share.Percent + 1 };
        }

        return shares.Select(s => (s.Category, (int)s.Percent)).ToList();
    }
}
