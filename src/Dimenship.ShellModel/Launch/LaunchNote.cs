namespace Dimenship.ShellModel.Launch;

/// <summary>What the line beside CANCEL is about, by which the launch holoscreen chooses how to draw it.</summary>
public enum LaunchNoteKind
{
    /// <summary>What the confirming press will do: a reminder.</summary>
    Consequence,

    /// <summary>What the bot aboard carries (<see cref="ILaunchSetup.MissionNote"/>).</summary>
    Mission,

    /// <summary>Why the chosen site is closed.</summary>
    Held,
}

/// <summary>
/// The one line beside CANCEL on the launch holoscreen. A site can close while the screen is open over it
/// (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>, Decision 10), and the line then gives the lock's reason before anything
/// else: left at what the launch would do, it would promise that the bots leave beside a button that is off, and the site's own entry has room for
/// only part of the sentence.
/// </summary>
public sealed record LaunchNote(string Text, LaunchNoteKind Kind)
{
    /// <summary>The line as <paramref name="setup"/> stands: why its site is closed, else its mission's note, else what the press will do.</summary>
    public static LaunchNote Of(ILaunchSetup setup)
    {
        ArgumentNullException.ThrowIfNull(setup);
        return setup.SiteLock(setup.Site.Id) is { } closed ? new LaunchNote(closed.Reason, LaunchNoteKind.Held)
            : setup.MissionNote is { } mission ? new LaunchNote(mission, LaunchNoteKind.Mission)
            : new LaunchNote(setup.Words.Consequence(setup.Crew), LaunchNoteKind.Consequence);
    }
}
