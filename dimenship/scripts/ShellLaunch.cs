using Dimenship.Core.Content;

namespace Dimenship;

/// <summary>
/// What the start screen asked the shell to open, carried across <c>ChangeSceneToFile</c>, which
/// frees every node of the scene that called it. Process-lifetime, like <see cref="ShellContent"/>,
/// and never saved: it is the player's last press, not part of any world.
/// <para>
/// The shell reads <see cref="Scenario"/> to start the game and takes <see cref="TakeIntro"/> once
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

    /// <summary>
    /// The scenario to start, or null for the default vessel: the shell scene run on its own from
    /// the editor has no start screen in front of it.
    /// </summary>
    public static Scenario? Scenario { get; private set; }

    /// <summary>
    /// The scenario being played: <see cref="Scenario"/>, or the default vessel without one. Read once, by
    /// <c>ShellRoot</c> to fill its <c>ShellContext</c>, and everything drawn asks the context. MAKE once read the
    /// default vessel's and offered recipes a Campaign has not unlocked.
    /// </summary>
    public static Scenario Playing => Scenario ?? ShellContent.DefaultVessel;

    /// <summary>The start screen's press: a new game of <paramref name="scenario"/>.</summary>
    public static void NewGame(Scenario scenario)
    {
        Scenario = scenario;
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
