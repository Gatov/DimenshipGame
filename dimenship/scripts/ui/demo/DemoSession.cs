namespace Dimenship.Ui;

/// <summary>
/// The start screen's one-way note to the shell that the next shell to open is the demo. The start
/// screen and the shell are separate scenes, and <c>ChangeSceneToFile</c> frees the first before
/// the second is built, so nothing an instance holds can carry the request across. A static field
/// outlives the scene change, which is why it is the carrier and not a node property or a
/// parameter.
/// <para>
/// <see cref="TakeRequest"/> reads and clears in one step (D10: the director, beat list and texts
/// run only from the DEMO entry). A flag that stayed set would make every later shell a demo, so
/// NEW CAMPAIGN after a demo would play the beats over the player's own campaign. Reading clears
/// it, so a request is spent by the one shell that asked for it, and a shell that never asks (PLAY)
/// never sees one.
/// </para>
/// </summary>
public static class DemoSession
{
    private static bool _requested;

    /// <summary>Marks the next shell to open as the demo.</summary>
    public static void Request() => _requested = true;

    /// <summary>Whether the shell now opening is the demo. Clears the request as it reads it.</summary>
    public static bool TakeRequest()
    {
        var requested = _requested;
        _requested = false;
        return requested;
    }
}
