using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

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
/// One thing every order together needs the reactors to make, as a reactor's inspector lists it (reactor
/// program spec, Decisions 2 and 6): how much storage lacks, how much of that is being made or on its way,
/// and the orders that take it.
/// <para>
/// <paramref name="Behind"/> is what the reactors are making while none of this is coming, which is how a
/// player sees that the order of a program's lines is what decides. Without it a list saying 35 kg needed and
/// none coming reads as a reactor that forgot.
/// </para>
/// </summary>
public sealed record RoomNeedRow(ItemId Item, long Needed, long Coming, int Orders, ItemId? Behind);

/// <summary>
/// A room as its inspector shows it (room programs spec, "What the player sees" and Decisions 2, 10
/// and 11): the program's name and the text it runs, printed from the program's own tree with the
/// room's batch size; the batch size; why it waits, in words; how its recent time went; and its jobs in
/// the order it will work them, the current one marked.
/// <para>
/// Projected from the snapshot and thrown away, as every inspector reading is, so the inspector and
/// any other screen cannot read one room two ways. Every part of it is the kernel's own answer worded:
/// the program text is <see cref="ProgramText.Lines"/>, the wait is <see cref="WaitText"/>, the time is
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
    int Batch,
    string Wait,
    IReadOnlyList<(UtilizationCategory Category, int Percent)> Time,
    IReadOnlyList<RoomJobRow> Jobs)
{
    /// <summary>
    /// The programs for the room's kind in declaration order, each worded at the room's batch, the room's
    /// own marked current. CHANGE once printed every program at batch 1 beside a room set to 4, so the text
    /// the player chose by was not the text the room would run (task 11 fix round 1, item 7). A property
    /// beside the positional list, so a report built by hand needs none.
    /// </summary>
    public IReadOnlyList<ProgramChoice> Choices { get; init; } = Array.Empty<ProgramChoice>();

    /// <summary>What every order together needs made, the same for every reactor since they share it; empty for a factory.</summary>
    public IReadOnlyList<RoomNeedRow> Needs { get; init; } = Array.Empty<RoomNeedRow>();

    /// <summary>What the program's words promise beyond what they say (<see cref="ProgramText.Notes"/>).</summary>
    public IReadOnlyList<string> Notes { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Whether the program calls the room's own batch (<see cref="ProgramText.UsesRoomBatch"/>). Where it does
    /// not, the batch setting is not shown: a control that changes nothing teaches the player to distrust the rest.
    /// </summary>
    public bool UsesBatch { get; init; }

    /// <summary>The index in <see cref="ProgramLines"/> of the <c>make</c> a reactor's batch is for, or null with no batch.</summary>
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

        var program = catalog.Program(state.Program);
        return new RoomReport(
            program?.Label ?? state.Program.Value,
            program is null ? Array.Empty<string>() : ProgramText.Lines(program, state.Batch, catalog),
            state.Batch,
            WaitText.For(snapshot, catalog, room),
            Shares(executor.Utilization),
            JobsOf(snapshot, room, state))
        {
            Choices = catalog.Programs
                .Where(p => p.For == executor.Type)
                .Select(p => new ProgramChoice(p.Id, p.Label, ProgramText.Lines(p, state.Batch, catalog), p.Id == state.Program))
                .ToList(),
            Notes = program is null ? Array.Empty<string>() : ProgramText.Notes(program),
            UsesBatch = program is not null && ProgramText.UsesRoomBatch(program),
            Needs = executor.Type == FacilityType.MatterReactor ? NeedsOf(snapshot, catalog) : Array.Empty<RoomNeedRow>(),
            CurrentLine = program is not null && executor.Type == FacilityType.MatterReactor && state is { Kits: > 0, Recipe: { } recipe }
                ? ProgramText.LineOfMake(program, catalog,
                    snapshot.Orders.Any(o => o.Jobs.Any(j => j.Id == state.Job)) ? null : recipe)
                : null,
        };
    }

    /// <summary>
    /// What every order needs the reactors to make (<see cref="WorldSnapshot.Needs"/>), and for one none of
    /// which is coming, what the first reactor on something else is making instead.
    /// </summary>
    private static IReadOnlyList<RoomNeedRow> NeedsOf(WorldSnapshot snapshot, ContentCatalog catalog)
    {
        var making = snapshot.Executors.Select(e => WaitText.Making(e, catalog)).OfType<ItemId>().ToList();
        return snapshot.Needs
            .Select(n => new RoomNeedRow(n.Item, n.Needed, n.Coming, n.Orders,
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
