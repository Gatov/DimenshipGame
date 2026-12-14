namespace Dimenship.Ui;

/// <summary>
/// The start screen's notes to the shell about the director: that the next shell to open is a
/// Campaign (the director's beats, which the code still calls the demo), and whether this process
/// is presenting it. The start screen and the shell are separate scenes, and
/// <c>ChangeSceneToFile</c> frees the first before the second is built, so nothing an instance
/// holds can carry either across. A static field outlives the scene change, which is why it is the
/// carrier and not a node property or a parameter.
/// <para>
/// <see cref="TakeRequest"/> reads and clears in one step (D10: the director, beat list and texts
/// run only from the start screen's Campaign entry). A flag that stayed set would make every later
/// shell a Campaign, so Free play after one would play the beats over the player's own vessel.
/// Reading clears it, so a request is spent by the one shell that asked for it, and a shell that
/// never asks (Free play) never sees one.
/// </para>
/// <para>
/// <see cref="Presenting"/> is the other way round: set once by the start screen and never cleared,
/// because a presentation is the life of the process, as a rehearsal is. It is what the meeting
/// laptop starts with (<c>--presenter</c>, or <c>--rehearse</c>, whose autopilot presses F8), and
/// it gives a Campaign shell the presenter's kit and a layout of its own
/// (<c>docs/superpowers/specs/2026-12-14-start-screen-design.md</c>, Decision 2). Without it a
/// Campaign is a player's game: no F5 to F8, which would let a player jump the story's beats, and
/// the player's own layout, read and saved as Free play's is.
/// </para>
/// </summary>
public static class DemoSession
{
    private static bool _requested;

    /// <summary>
    /// Whether this process was started to present: true after <see cref="BeginPresenting"/>, which
    /// the start screen calls before any shell reads it.
    /// </summary>
    public static bool Presenting { get; private set; }

    /// <summary>Marks the next shell to open as a Campaign.</summary>
    public static void Request() => _requested = true;

    /// <summary>Whether the shell now opening is a Campaign. Clears the request as it reads it.</summary>
    public static bool TakeRequest()
    {
        var requested = _requested;
        _requested = false;
        return requested;
    }

    /// <summary>Marks the process as a presentation. Called once, by the start screen.</summary>
    public static void BeginPresenting() => Presenting = true;
}
