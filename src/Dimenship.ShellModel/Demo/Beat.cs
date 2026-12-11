using Dimenship.Core.Simulation;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// One thing the player is asked to do, and the reading of the world that says it is done. The
/// predicate takes the snapshot and nothing else, so an objective ticks itself from what the
/// kernel reports and never from a button the player presses to say so. A checklist the player
/// ticks by hand is a checklist that can disagree with the vessel, and one that lies about
/// progress is worse than none.
/// </summary>
public sealed record Objective(string Text, Func<WorldSnapshot, bool> Done);

/// <summary>
/// How a beat is spent. A <see cref="Plate"/> is read and acknowledged, with nothing to do. A
/// <see cref="Directive"/> asks something of the vessel and is tracked until its objectives are
/// done.
/// </summary>
public enum BeatKind { Plate, Directive }

/// <summary>
/// One step of a guided sequence: what the screen says and what it asks. Everything the player
/// reads is authored data, and the director never inspects the words, so a rewrite of the text
/// cannot change how the sequence runs. <see cref="Hint"/> is held back until asked for, and
/// <see cref="ArtNote"/> is a note to whoever draws the plate, not text the player sees. Both are
/// optional and say so by being null rather than empty.
/// </summary>
public sealed record Beat(
    string Id,
    BeatKind Kind,
    string Kicker,
    string Title,
    IReadOnlyList<string> Body,
    IReadOnlyList<Objective> Objectives,
    string? Hint,
    string? ArtNote);
