using Dimenship.Core.Content;

namespace Dimenship;

/// <summary>
/// What the start screen asked the shell to open, carried across <c>ChangeSceneToFile</c>, which
/// frees every node of the scene that called it. Process-lifetime, like <see cref="ShellContent"/>,
/// and never saved: it is the player's last press, not part of any world.
/// <para>
/// The shell reads <see cref="Playing"/> to start the game and takes <see cref="TakeIntro"/> once
/// to decide whether to open the scenario's intro. Taking it is what makes the intro a thing a new
/// game shows once: returning to the shell some other way never shows it again. Campaign's door
/// records a new game of the campaign scenario, which has no intro, so a Campaign never opens one
/// over its own intro plate. The shell has no load of a save yet; when it does, a load is recorded here
/// too, and never leaves an intro to take.
/// </para>
/// </summary>
public static class ShellLaunch
{
    private static bool _introPending;
    private static Scenario? _requested;

    /// <summary>
    /// The scenario being played: the start screen's, or the default vessel when the shell scene is run on
    /// its own from the editor, with no start screen in front of it. Read by <c>SimulationDriver</c> to
    /// start the world and by <c>ShellRoot</c> to fill its <c>ShellContext</c>, so the two are always of one
    /// scenario, and everything drawn asks the context. MAKE once read the default vessel's and offered
    /// recipes a Campaign has not unlocked.
    /// </summary>
    public static Scenario Playing => _requested ?? ShellContent.DefaultVessel;

    /// <summary>The start screen's press: a new game of <paramref name="scenario"/>.</summary>
    public static void NewGame(Scenario scenario)
    {
        _requested = scenario;
        _introPending = scenario.Intro is not null;
    }

    /// <summary>True once per new game whose scenario has an intro, and false every time after.</summary>
    public static bool TakeIntro()
    {
        var pending = _introPending;
        _introPending = false;
        return pending;
    }
}
