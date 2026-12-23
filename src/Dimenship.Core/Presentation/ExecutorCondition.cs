using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>What a production facility is doing, in the shell's words (U3).</summary>
public enum ExecutorStanding
{
    /// <summary>Not commissioned. <see cref="ConstructionProgress"/> says where its build stands.</summary>
    Unbuilt,

    /// <summary>Nothing queued.</summary>
    Idle,

    /// <summary>A run is in progress.</summary>
    Working,

    /// <summary>A changeover is loading another setup.</summary>
    ChangingOver,

    /// <summary>Work is queued and its input is not here, or is held for another plan.</summary>
    Waiting,

    /// <summary>Work is queued and energy, fuel or compute is short.</summary>
    Throttled,

    /// <summary>Work is queued and a hold, a gate or a missing prerequisite keeps it from starting.</summary>
    Held,

    /// <summary>Output it cannot put down. The only standing that is a fault.</summary>
    Blocked,

    /// <summary>
    /// A room its own program leaves standing: it came to a job it has no line to load, to a source it does not name,
    /// to a locked recipe, or it takes none of the work orders have for it. Nothing that lands or finishes ends it,
    /// only the player does. It read <see cref="Idle"/>, so the graph showed a room that would never
    /// move again as one with nothing to do. Never <see cref="Blocked"/>, which is output it cannot put down.
    /// </summary>
    ProgramStuck,
}

/// <summary>
/// A production facility's standing, the reason behind it, and its setup, projected from a
/// snapshot and thrown away (U3), like <see cref="ConstructionProgress"/> and
/// <see cref="WaitCause"/>. The executor card and the inspector both read it, so the two cannot
/// name one condition two ways.
/// <para>
/// <b>Blocked means output it cannot put down, and nothing else.</b> That is the rule a transport
/// line already follows, where blocked is cargo at a frozen head. Before this, every facility whose
/// queued work all postponed read "Blocked" in the fault colour, so a factory waiting for ore it
/// had asked for looked the same as one choking on output nobody would take. The categories are
/// <see cref="UtilizationWindow.CategoryOf"/>'s, and not a second mapping, so the utilization
/// window and the card cannot file one stall under two causes.
/// </para>
/// <para>
/// A task that cannot deposit outranks the facility's own reading. The engine reports the root
/// cause by declaration order, which puts a held task's <see cref="PostponeReason.SafetyLock"/>
/// ahead of another task's <see cref="PostponeReason.DestinationFull"/>. That ordering is right for
/// the journal and wrong for the card: the full buffer is the one the player has to act on (K8
/// review, Open).
/// </para>
/// <para>
/// <b>A room stands as its wait says</b> (room programs spec, Decision 11), with orders or without, since
/// every room runs its program: the kernel's <see cref="RoomState.Wait"/> is the one answer,
/// and reading the tasks instead took a job's old postponement, for room it found a tick later, as
/// output the room could not put down while it was only waiting for its next kit.
/// </para>
/// </summary>
/// <param name="Setup">The schematic the facility is set up for, or null if never configured.</param>
/// <param name="SwitchingTo">The setup a changeover in progress is loading.</param>
/// <param name="ChangeoverTicksRemaining">Zero unless a changeover is in progress.</param>
public sealed record ExecutorCondition(
    ExecutorStanding Standing,
    PostponeReason? Reason,
    SchematicId? Setup,
    SchematicId? SwitchingTo,
    long ChangeoverTicksRemaining,
    long ChangeoverTicksTotal)
{
    /// <summary>
    /// A room's wait in the player's words (<see cref="WaitText.For(WorldSnapshot, Content.ContentCatalog, ExecutorId)"/>),
    /// when its standing was read from that wait and is one the player must read a cause for (waiting,
    /// held, throttled, blocked or stuck on its program); null otherwise, and always null from the catalog-free
    /// <see cref="For(WorldSnapshot, ExecutorId)"/>. The card and the inspector show this and not
    /// <see cref="Reason"/>, because no postponement reason says a kit is on its line or finished goods
    /// are leaving, and the nearest one, missing input, is a cause the room does not have.
    /// </summary>
    public string? Cause { get; init; }

    /// <summary>
    /// What this asks of the player, which every surface showing the facility colours by. A kit on its line, finished goods
    /// on their way out and a changeover are <see cref="Tone.Routine"/>, for they end with no one doing anything. They
    /// were drawn as warnings, and since a healthy factory spends a third to a half of its time in them, the
    /// warning colour was on screen most of the time and stopped meaning that anything needed the player. A room short of
    /// material is not one of these even while somebody makes it: its reason says what it lacks.
    /// </summary>
    public Tone Tone => Standing switch
    {
        ExecutorStanding.Unbuilt or ExecutorStanding.Idle => Tone.Quiet,
        ExecutorStanding.Working => Tone.Good,
        ExecutorStanding.ProgramStuck => Tone.Attention,

        // Every other standing is its reason's, and one with none (a kit on its line, a changeover) passes by itself.
        _ => Tones.Of(Reason),
    };

    /// <summary>
    /// <see cref="For(WorldSnapshot, ExecutorId)"/> with a room's <see cref="Cause"/> worded, which needs the
    /// catalog for the items a room lacks.
    /// </summary>
    public static ExecutorCondition For(WorldSnapshot snapshot, Content.ContentCatalog catalog, ExecutorId id)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var condition = For(snapshot, id);
        var readFromWait = snapshot.Executor(id) is { Built: true, Room: not null };
        return readFromWait && condition.Standing is not (ExecutorStanding.Working or ExecutorStanding.Idle or ExecutorStanding.ChangingOver)
            ? condition with { Cause = WaitText.For(snapshot, catalog, id) }
            : condition;
    }

    public static ExecutorCondition For(WorldSnapshot snapshot, ExecutorId id)
    {
        var executor = snapshot.Executor(id)
            ?? throw new ArgumentException($"The snapshot has no facility '{id}'.", nameof(id));

        var (standing, reason) = StandingOf(snapshot, executor);
        var changing = executor.SwitchOverTicksRemaining > 0;

        return new ExecutorCondition(
            standing,
            reason,
            executor.Configured,
            changing ? executor.SwitchingTo : null,
            changing ? executor.SwitchOverTicksRemaining : 0,
            executor.SwitchOverTicksTotal);
    }

    private static (ExecutorStanding, PostponeReason?) StandingOf(WorldSnapshot snapshot, ExecutorState executor)
    {
        if (!executor.Built)
        {
            return (ExecutorStanding.Unbuilt, null);
        }

        if (executor.Room is { } room)
        {
            return room.Wait switch
            {
                RoomWait.None => (ExecutorStanding.Working, null),
                RoomWait.NoOrders or RoomWait.NothingNeeded => (ExecutorStanding.Idle, null),
                RoomWait.RecipeLocked or RoomWait.NoLoadRule or RoomWait.SourceNotNamed or RoomWait.NoOrderedWorkRule =>
                    (ExecutorStanding.ProgramStuck, null),
                RoomWait.ChangingOver => (ExecutorStanding.ChangingOver, null),
                RoomWait.OrdersHeld => (ExecutorStanding.Held, PostponeReason.SafetyLock),
                RoomWait.StorageFull => (ExecutorStanding.Blocked, PostponeReason.DestinationFull),
                RoomWait.NoPower => (ExecutorStanding.Throttled, PostponeReason.InsufficientEnergy),
                RoomWait.MissingMaterial => (ExecutorStanding.Waiting, PostponeReason.InsufficientInputMaterial),

                // A kit on its line, or finished goods on their way out: waiting, for no reason a
                // postponement names. Missing input was the nearest, and it is a cause the room does not have.
                _ => (ExecutorStanding.Waiting, null),
            };
        }

        switch (executor.Status)
        {
            case ExecutorStatus.RunningTask:
                return (ExecutorStanding.Working, null);
            case ExecutorStatus.SwitchingOver:
                return (ExecutorStanding.ChangingOver, null);
            case ExecutorStatus.AllQueuedTasksBlocked:
                break;
            default:
                return (ExecutorStanding.Idle, null);
        }

        foreach (var task in snapshot.Tasks)
        {
            if (task.Executor == executor.Id
                && task is { State: TaskState.Postponed, LastReason: { } taskReason }
                && Category(taskReason) == UtilizationCategory.StorageFull)
            {
                return (ExecutorStanding.Blocked, taskReason);
            }
        }

        if (executor.BlockReason is not { } reason)
        {
            return (ExecutorStanding.Held, null);
        }

        return Category(reason) switch
        {
            UtilizationCategory.MissingMaterial => (ExecutorStanding.Waiting, reason),
            UtilizationCategory.StorageFull => (ExecutorStanding.Blocked, reason),
            UtilizationCategory.Throttled => (ExecutorStanding.Throttled, reason),
            _ => (ExecutorStanding.Held, reason),
        };
    }

    private static UtilizationCategory Category(PostponeReason reason) =>
        UtilizationWindow.CategoryOf(ExecutorStatus.AllQueuedTasksBlocked, reason);
}
