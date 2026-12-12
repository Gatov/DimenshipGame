namespace Dimenship.ShellModel.Demo;

/// <summary>
/// What the rehearsal's autopilot sees of the demo in one frame, and nothing it could act on: the
/// beat on screen, whether the director has finished, and which glass is up. It is read, never
/// written, because a rehearsal that steered the demo through this record would be measuring its
/// own steering and not the path a presenter takes. <see cref="Revealing"/> is true while a
/// briefing or plate is still rising, tracing or flickering in, and <see cref="TripShown"/> while
/// a craft under way is animated: both are time the game spends and the presenter cannot hurry.
/// </summary>
public sealed record DemoGlance(string BeatId, bool Finished, bool Briefing, bool Plate, bool Revealing, bool TripShown)
{
    /// <summary>
    /// A panel or plate is fully shown and the presenter is the one it waits on. Counting a
    /// half-revealed panel here would blame the presenter for a pane the game was still drawing.
    /// </summary>
    public bool AwaitsPresenter => (Briefing || Plate) && !Revealing;
}

/// <summary>
/// How long the autopilot takes over each kind of human step, in frame milliseconds. A rehearsal at
/// zero reading time would report a demo no one can present, so the pace is a stated, named
/// assumption that is printed at the head of every report beside the numbers it shaped.
/// </summary>
public sealed record PresenterPace(int ReadBriefingMs, int ReadPlateMs, int ReadDebriefMs, int ActionMs)
{
    /// <summary>A presenter who knows the demo and reads each panel once, without hurrying.</summary>
    public static readonly PresenterPace Calm = new(6_000, 5_000, 10_000, 800);
}
