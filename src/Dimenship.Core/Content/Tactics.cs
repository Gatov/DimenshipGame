namespace Dimenship.Core.Content;

/// <summary>
/// The ways the kernel has of flying a bot in a fight (fighter programs spec, Decisions 16 and 18). A tactic of content names one, so
/// what a program may say is a catalog edit and what it does is written once, here in code. Appended to, never reordered.
/// </summary>
public enum Maneuver
{
    /// <summary>
    /// Closes to the weapon's best range and holds it, with no push across the line to the target. What a bot flies while its program
    /// has set nothing (Decision 17), which is why it is first.
    /// </summary>
    HeadOn,

    /// <summary>Flies round the target at the weapon's best range.</summary>
    Circle,

    /// <summary>Pushes straight away from the target for as long as it is said, and keeps it.</summary>
    BreakDistance,

    /// <summary>Flies to the craft and stays there: once aboard, the bot's program is off to the end of the trip.</summary>
    Retreat,
}

/// <summary>
/// A tactic a program may set (<c>catalog/tactics.json</c>; fighter programs spec, Decision 19): the word the player reads and the
/// <see cref="Content.Maneuver"/> it stands for. It has no number of its own: how near and how long is the program's to say, in the
/// question above it. An id of content and not the enum, so that a tactic can later be found, as a program can.
/// </summary>
/// <param name="ToFind">Whether a vessel has to find it before a program of the player's may set it (<c>find</c> in the file; Decision 20).</param>
public sealed record TacticDefinition(TacticId Id, string Label, Maneuver Maneuver, bool ToFind = false);
