using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The shell's words and colours for why work is not happening. Each surface held its own copy of
/// <see cref="Describe"/> until U3: the node card, the inspector and the Operations view of the time, three tables that
/// had already fallen behind the enum together. One table means a reason added to the kernel is
/// named once, and named the same on every surface that shows it.
/// </summary>
public static class Conditions
{
    /// <summary>
    /// A reason in words (UX-09). These were the enum names in screaming snake case
    /// (<c>MISSING_INPUT</c>, <c>MATERIAL_CLAIMED</c>), which read as internal identifiers at the
    /// one moment a player is trying to understand why their factory stopped. The words are the
    /// player's: a safety lock is an order on hold.
    /// </summary>
    public static string Describe(PostponeReason? reason) => reason switch
    {
        PostponeReason.InsufficientInputMaterial => "MISSING INPUT",
        PostponeReason.InsufficientSourceMaterial => "NOTHING TO PICK UP AT THE SOURCE",
        PostponeReason.DestinationFull => "DESTINATION FULL",
        PostponeReason.InsufficientEnergy => "NOT ENOUGH POWER",
        PostponeReason.OutputRouteUnavailable => "NO LINE FOR ITS OUTPUT",
        PostponeReason.SafetyLock => "ORDER ON HOLD",
        PostponeReason.PrerequisiteMissing => "PREREQUISITE MISSING",
        PostponeReason.RouteUnsafe => "ROUTE UNSAFE",
        PostponeReason.InsufficientFuel => "NOT ENOUGH FUEL",
        PostponeReason.ComputeDeferred => "WAITING FOR COMPUTE",
        _ => "UNKNOWN",
    };

    /// <summary>
    /// The colour of a tone, and the one place that chooses it: a facility's standing, its WAIT line, an order's status, a
    /// task row and a log line all take theirs from here. What a reading asks of the player is decided
    /// with its words, in the projection (<see cref="Tone"/>), and never by a view.
    /// </summary>
    public static Color Colour(Tone tone) => tone switch
    {
        Tone.Good => ShellPalette.StateOk,
        Tone.Attention => ShellPalette.StateWarn,
        Tone.Fault => ShellPalette.StateFault,
        Tone.Quiet => ShellPalette.TextDim,
        _ => ShellPalette.TextPrimary,
    };

    /// <summary>
    /// The colour a postponement with this reason takes wherever it is shown alone, on a task row
    /// or a log line: the colour <see cref="Standing(ExecutorCondition)"/> gives a facility in the standing that reason
    /// puts it in (UX-06). Every surface once chose its own, and the
    /// log and the inspector's task rows chose red, so a task one tick short of ore read as a fault
    /// beside a card that correctly said waiting. No reason is ordinary text: there is nothing to
    /// colour.
    /// </summary>
    public static Color Colour(PostponeReason? reason) => Colour(Tones.Of(reason));

    /// <summary>
    /// The word for a postponement shown as a state, on an unbuilt slot's construction line: BLOCKED
    /// only for output that cannot be put down, HELD for an order on hold, and WAITING for anything
    /// else, by the same <see cref="UtilizationWindow.CategoryOf"/> reading as <see cref="Tones.Of"/>.
    /// The line once said BLOCKED for every postponement, so a Launch Pad whose unit was simply not
    /// made yet read BLOCKED — MISSING INPUT, and a playtester took it for a mistake of theirs.
    /// </summary>
    public static string Verb(PostponeReason? reason) => Category(reason) switch
    {
        UtilizationCategory.StorageFull => "BLOCKED",
        UtilizationCategory.Held => "HELD",
        _ => "WAITING",
    };

    /// <summary>The standing a postponement with this reason puts work in, read once for
    /// <see cref="Verb"/> and <see cref="Explain(ConstructionProgress)"/>.</summary>
    private static UtilizationCategory Category(PostponeReason? reason) =>
        UtilizationWindow.CategoryOf(ExecutorStatus.AllQueuedTasksBlocked, reason);

    /// <summary>
    /// A sentence saying what a facility's standing means and whether the player need do anything,
    /// for the card's tooltip. The headline is one or two words, and two of them (Changeover,
    /// Throttled) are words a newcomer has no way to learn from the screen alone; a playtest found
    /// Changeover read as an unexplained delay. Empty for a standing that explains itself.
    /// <para>
    /// No live reading goes in it. Godot does not redraw a tooltip already showing when its text
    /// changes, so a count put here stood frozen on screen while the headline under it counted down,
    /// and stayed up after the changeover had ended. The headline carries the count.
    /// </para>
    /// </summary>
    public static string Explain(ExecutorCondition condition) => condition.Standing switch
    {
        ExecutorStanding.Waiting when condition.Cause is { } cause =>
            $"Waiting: {cause.ToLowerInvariant()}. Not a fault: it carries on by itself when that changes.",
        ExecutorStanding.ChangingOver =>
            "Changeover: re-tooling for a different schematic; the headline counts the ticks left. "
            + "Nothing is made meanwhile, and every switch between schematics costs this time again.",
        ExecutorStanding.Waiting =>
            $"Waiting: it has work, but {Describe(condition.Reason).ToLowerInvariant()}. "
            + "Not a fault: it carries on by itself when that changes.",
        ExecutorStanding.Throttled =>
            "Throttled: the vessel has not enough power for it to run at full rate.",
        ExecutorStanding.Held =>
            "Held: its order is on hold. Release the order in its queue to carry on.",
        ExecutorStanding.Blocked =>
            "Blocked: it has finished output it cannot put down. Make room where the output goes.",
        ExecutorStanding.ProgramStuck when condition.Cause is { } cause =>
            $"Stopped by its program: {cause.ToLowerInvariant()}. It does not carry on by itself: open its program and change it.",
        _ => string.Empty,
    };

    /// <summary>
    /// The tooltip for an unbuilt slot's construction line, which names a phase only: building is
    /// one order whose unit is made elsewhere and carried here, and nothing on the card says so.
    /// </summary>
    public static string Explain(ConstructionProgress progress) => progress.Phase switch
    {
        ConstructionPhase.Unplanned => "Not built. Select it and press BUILD in the inspector.",
        ConstructionPhase.Queued or ConstructionPhase.ProducingUnit =>
            "Its construction unit is being made in a factory. The slot builds itself once the unit arrives.",
        ConstructionPhase.InTransit => "Its construction unit is on its way here.",
        ConstructionPhase.Blocked => Category(progress.BlockedReason)
            is UtilizationCategory.StorageFull or UtilizationCategory.Held
            ? $"{Verb(progress.BlockedReason)}: {Describe(progress.BlockedReason).ToLowerInvariant()}."
            : $"Waiting: {Describe(progress.BlockedReason).ToLowerInvariant()}. Not a fault: "
              + "the unit is still being made or carried, and the slot builds itself when it arrives.",
        ConstructionPhase.Complete => "The unit has arrived; the slot is being commissioned.",
        ConstructionPhase.Waiting =>
            "No construction unit is in storage to send here now. The line says whether one is coming; "
            + "when nobody is making one, cancel the order and press BUILD again.",
        ConstructionPhase.Held => "Its order is held. Release the order here to build this slot.",
        _ => string.Empty,
    };

    /// <summary>
    /// A production facility's standing (U3) as a word, the colour of its <see cref="ExecutorCondition.Tone"/> and a status glyph. Only
    /// <see cref="ExecutorStanding.Blocked"/> takes the fault colour: a factory waiting for input
    /// it has asked for is not broken, and painting it the colour of one that is teaches the player
    /// to stop reading the colour. The waiting colour follows the same rule: it is for what may need the
    /// player (a missing material, no power, a program that leaves its room standing), and a step of the
    /// work that ends by itself reads as ordinary text.
    /// </summary>
    /// <para>
    /// A room on its program carries its wait in the player's words (<see cref="ExecutorCondition.Cause"/>,
    /// which is the inspector's WAIT line word for word), and that is the reading here: no postponement
    /// reason says a kit is on its line, and the nearest one told a room waiting for its delivery that it
    /// was missing input (task 11 addendum, items 12 and 13).
    /// </para>
    public static (string Text, Color Color, StageIcon Icon) Standing(ExecutorCondition condition)
    {
        var text = condition.Standing switch
        {
            ExecutorStanding.Working => "Production",
            ExecutorStanding.ChangingOver => $"Changeover · {condition.ChangeoverTicksRemaining}T",
            ExecutorStanding.Unbuilt => "Not built",
            ExecutorStanding.Idle => "Idle",
            _ when condition.Cause is { } cause => cause,
            ExecutorStanding.Waiting => $"Waiting — {Describe(condition.Reason)}",
            ExecutorStanding.Throttled => $"Throttled — {Describe(condition.Reason)}",
            ExecutorStanding.Held => $"Held — {Describe(condition.Reason)}",
            ExecutorStanding.Blocked => $"Blocked — {Describe(condition.Reason)}",
            ExecutorStanding.ProgramStuck => "Stopped by its program",
            _ => "Idle",
        };

        // The icon from the one table (StageIcons), not chosen here beside the words: the card and the
        // inspector draw it too, and a second choice here is how a held facility once drew the idle glyph.
        return (text, Colour(condition.Tone), StageIcons.For(condition.Standing));
    }

    /// <summary>
    /// <see cref="Standing(ExecutorCondition)"/>, except that a Launch Pad whose craft is under way
    /// (<paramref name="underWay"/>, <see cref="PadMissions"/>'s) says so: a pad runs no tasks, so
    /// its condition reads Idle for the whole trip, and "Idle" beside a mission line reading WORKING
    /// told the player the pad was doing nothing while its craft was at the site. Preparing and
    /// unloading are the two phases the pad itself is busy in, so they name themselves; the rest is
    /// the craft away. The card and the inspector both read it, so they cannot word the pad apart.
    /// </summary>
    public static (string Text, Color Color, StageIcon Icon) Standing(ExecutorCondition condition, MissionState? underWay) =>
        underWay is null
            ? Standing(condition)
            : (underWay.Phase switch
            {
                MissionPhase.Preparing => "Preparing launch",
                MissionPhase.Unloading => "Unloading",
                _ => "Craft away",
            }, Colour(Tone.Good), new StageIcon("status", "active"));

    /// <summary>
    /// The setup line: what the facility is set up for, and while a changeover runs, what it is
    /// loading. <c>Configured</c> holds until the changeover completes, so the arrow is what tells
    /// the player the old setup is on its way out.
    /// </summary>
    public static string Setup(ExecutorCondition condition)
    {
        var current = condition.Setup is { } setup ? Labels.Recipe(setup) : "UNCONFIGURED";
        return condition.SwitchingTo is { } next ? $"{current} → {Labels.Recipe(next)}" : current;
    }
}
