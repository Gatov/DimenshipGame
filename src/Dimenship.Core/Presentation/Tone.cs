using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Presentation;

/// <summary>
/// What a reading asks of the player, which is what its colour says. A projection decides it here, beside the words it
/// chose for the same reason, and the shell has one table from a tone to a colour (<c>Conditions.Colour</c>).
/// <para>
/// Each surface once picked its own colour from the words or the state it had. The inspector's WAIT line was
/// amber for an idle room its STATUS line drew grey, and the order list was amber over a changeover both of them called
/// routine. It is an enum and not a colour because the kernel knows no colours, and so that which wait is a warning is
/// tested rather than looked for on screen.
/// </para>
/// </summary>
public enum Tone
{
    /// <summary>Nothing going on, and nothing wrong with that: idle, or not built.</summary>
    Quiet,

    /// <summary>Ordinary: a step of the work that ends by itself, or a stop the player chose.</summary>
    Routine,

    /// <summary>Working.</summary>
    Good,

    /// <summary>Stopped on something that may need the player: a material, power, a program.</summary>
    Attention,

    /// <summary>Output that cannot be put down, and nothing else.</summary>
    Fault,
}

/// <summary>The tone of a postponement, for a surface that has the reason and no facility: a task row or a log line.</summary>
public static class Tones
{
    /// <summary>
    /// Read through <see cref="UtilizationWindow.CategoryOf(ExecutorStatus, PostponeReason?)"/> as
    /// <see cref="ExecutorCondition"/> reads it, so a task and the facility it stops have one tone. No reason is
    /// <see cref="Tone.Routine"/>: there is nothing to point at.
    /// </summary>
    public static Tone Of(PostponeReason? reason) =>
        reason is null
            ? Tone.Routine
            : UtilizationWindow.CategoryOf(ExecutorStatus.AllQueuedTasksBlocked, reason) switch
            {
                UtilizationCategory.StorageFull => Tone.Fault,
                UtilizationCategory.MissingMaterial or UtilizationCategory.Throttled => Tone.Attention,
                _ => Tone.Routine,
            };
}
