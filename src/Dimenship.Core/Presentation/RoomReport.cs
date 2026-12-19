using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// What a facility is doing now, or waits to load for, whoever it is for. <paramref name="Order"/> is null for a
/// job its own program chose, which is no order's and in no other list: a factory pressing parts another lacked
/// would show no reason for being at work. <paramref name="Made"/> of <paramref name="Batches"/> are finished;
/// <paramref name="Batches"/> is 0 while no source is chosen, since what a batch makes depends on it.
/// </summary>
public sealed record RoomJobNow(ItemId Product, int Made, int Batches, OrderId? Order, bool Waiting);

/// <summary>
/// One job on a room's list: the order it is for and that order's place in the rank (0 the top), its
/// recipe, the runs made of its runs, whether the room is on it now, and whether its order is held.
/// </summary>
public sealed record RoomJobRow(OrderId Order, int Place, SchematicId Schematic, int Made, int Runs, bool Now, bool Held);

/// <summary>
/// A program the room could be given, as CHANGE lists it: its name, the text it would run at the room's
/// batch, and whether it is the one the room is on.
/// </summary>
public sealed record ProgramChoice(ProgramId Id, string Label, IReadOnlyList<string> Lines, bool Current);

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
/// A room as its inspector shows it (room programs spec, "What the player sees" and Decisions 2, 10
/// and 11): the program's name and the text it runs, printed from the program's own tree;
/// the job it is on; why it waits, in words; how its recent time went; and the work orders have for it, in
/// the order it would take it, the current one marked.
/// <para>
/// Projected from the snapshot and thrown away, as every inspector reading is, so the inspector and
/// any other screen cannot read one room two ways. Every part of it is the kernel's own answer worded:
/// the program text is <see cref="RuleText.Lines"/>, the wait is <see cref="WaitText"/>, the time is
/// the room's utilization window, and the job list is the rank the room reads (Decision 2). A view that
/// worked out which job comes next for itself would one day show a room on a job it is not on.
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
    IReadOnlyList<string> ProgramLines,
    string Wait,
    IReadOnlyList<(UtilizationCategory Category, int Percent)> Time,
    IReadOnlyList<RoomJobRow> Ordered)
{
    /// <summary>
    /// The programs for the room's kind, the shipped ones and then the player's, the room's
    /// own marked current. A property beside the positional list, so a report built by hand needs none.
    /// </summary>
    public IReadOnlyList<ProgramChoice> Choices { get; init; } = Array.Empty<ProgramChoice>();

    /// <summary>The job it is on or waits to load for, or null when its program has come to none.</summary>
    public RoomJobNow? Job { get; init; }

    /// <summary>What is needed that its kind makes, the same for every facility of the kind since they share it.</summary>
    public IReadOnlyList<RoomNeedRow> Needs { get; init; } = Array.Empty<RoomNeedRow>();

    /// <summary>The index in <see cref="ProgramLines"/> of the line that set <see cref="Job"/>, or null with no job.</summary>
    public int? CurrentLine { get; init; }

    /// <summary>The room's report, or null for an executor that is not a room or not in the snapshot.</summary>
    public static RoomReport? For(WorldSnapshot snapshot, ContentCatalog catalog, ExecutorId room)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);

        var executor = snapshot.Executors.FirstOrDefault(e => e.Id == room);
        if (executor?.Room is not { } state)
        {
            return null;
        }

        var program = snapshot.Program(state.Program);
        var ordered = JobsOf(snapshot, room, state);
        var job = JobNow(snapshot, program, state, ordered);
        return new RoomReport(
            program?.Label ?? state.Program.Value,
            program is null ? Array.Empty<string>() : Lines(program, catalog),
            WaitText.For(snapshot, catalog, room),
            Shares(executor.Utilization),
            ordered)
        {
            Choices = snapshot.Programs
                .Where(p => p.For == executor.Type)
                .Select(p => new ProgramChoice(p.Id, p.Label, Lines(p, catalog), p.Id == state.Program))
                .ToList(),
            Needs = NeedsOf(snapshot, catalog, executor.Type),
            Job = job,
            CurrentLine = program is null || job is null ? null
                : RuleText.LineOfJob(program, catalog, job.Order is null ? job.Product : null),
        };
    }

    private static IReadOnlyList<string> Lines(FacilityProgram program, ContentCatalog catalog) =>
        RuleText.Lines(program, catalog).Select(line => line.Text).ToList();

    /// <summary>
    /// The job of the facility's batch; with none, the one it could not load for, which for ordered work is as many
    /// batches as its program's line would take of the runs left.
    /// </summary>
    private static RoomJobNow? JobNow(WorldSnapshot snapshot, FacilityProgram? program, RoomState state, IReadOnlyList<RoomJobRow> ordered)
    {
        if (state.Product is not { } product)
        {
            return null;
        }

        var order = state.Job is { } id ? snapshot.Orders.FirstOrDefault(o => o.Jobs.Any(j => j.Id == id))?.Id : null;
        if (state.Kits > 0)
        {
            return new RoomJobNow(product, state.Made, state.Kits, order, Waiting: false);
        }

        var batches = state.Waiting?.Batches ?? 0;
        if (order is not null && ordered.FirstOrDefault(j => j.Now) is { } row && program is not null
            && ProgramPath.All(program.Rules).Select(s => s.Step).OfType<TakeOrderedWork>().FirstOrDefault() is { } take)
        {
            var left = row.Runs - row.Made;
            batches = take.Size.Kind == SizeKind.All ? left : Math.Min(take.Size.Batches, left);
        }

        return new RoomJobNow(product, 0, batches, order, Waiting: true);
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
            .Where(n => catalog.Schematics.All.Any(s => s.Output.Item == n.Item && !s.ByRequestOnly && s.RequiredFacilityType == type))
            .Select(n => new RoomNeedRow(n.Item, n.Needed, n.Coming, n.Orders, n.Facilities,
                n.Coming == 0 && making.Count > 0 ? making[0] : null))
            .ToList();
    }

    /// <summary>
    /// The room's unfinished jobs of unfinished orders, by their order's rank, then their place in the
    /// order: the list the room works down (Decision 2). Held orders' jobs are listed and marked, since
    /// they keep their rank and the room comes back to them on release.
    /// </summary>
    private static IReadOnlyList<RoomJobRow> JobsOf(WorldSnapshot snapshot, ExecutorId room, RoomState state)
    {
        var rows = new List<RoomJobRow>();
        foreach (var order in snapshot.Orders.Where(o => o.State == OrderState.Active && o.Place >= 0).OrderBy(o => o.Place))
        {
            foreach (var job in order.Jobs)
            {
                if (job.Room == room && job.Made < job.Runs)
                {
                    rows.Add(new RoomJobRow(order.Id, order.Place, job.Schematic, job.Made, job.Runs, state.Job == job.Id, order.Held));
                }
            }
        }

        return rows;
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
