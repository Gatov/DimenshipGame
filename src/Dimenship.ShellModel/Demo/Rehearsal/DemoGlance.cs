namespace Dimenship.ShellModel.Demo;

/// <summary>
/// What the rehearsal's autopilot sees of the demo in one frame, and nothing it could act on: the
/// beat on screen, whether the director has finished, and which glass is up. It is read, never
/// written, because a rehearsal that steered the demo through this record would be measuring its
/// own steering and not the path a presenter takes. <see cref="Revealing"/> is true while a
/// briefing or plate is still rising, tracing or flickering in, and <see cref="TripShown"/> while
/// a craft under way is animated: both are time the game spends and the presenter cannot hurry.
/// </summary>
/// <remarks>
/// <see cref="TickedMask"/> is the beat's checklist, bit <c>i</c> set once objective <c>i</c> has ticked: an integer and not
/// a list so two glances of one frame compare equal, which the log's still-screen count relies on. A wait run at ×5 needs it,
/// where F8 did not: the steps of <c>prepare</c> run in one beat, and a LAUNCH pressed before its second bot was whole
/// found no bot to put in bay 2.
/// </remarks>
public sealed record DemoGlance(string BeatId, bool Finished, bool Briefing, bool Plate, bool Revealing, bool TripShown, int TickedMask = 0)
{
    /// <summary>Whether objective <paramref name="index"/> of the beat on screen has ticked.</summary>
    public bool Ticked(int index) => index is >= 0 and < 31 && (TickedMask & (1 << index)) != 0;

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
/// <remarks>
/// <see cref="WatchesWaits"/> is the one thing a pace changes besides its pauses: a presenter presses F8 through a
/// wait, because the audience has seen the vessel work and the minutes are theirs to talk over, but a recording has
/// nobody talking, and a wait jumped over in it reads as a cut. So a pace that watches its waits runs them at
/// ×5 (<c>MissionPace.DemoSpeed</c>) and sees them through. <see cref="Speaks"/> is the other: the presenter's words
/// (<see cref="PresenterLines"/>) are said as subtitles, and a press waits until the line before it has been said.
/// </remarks>
public sealed record PresenterPace(int ReadBriefingMs, int ReadPlateMs, int ActionMs, bool WatchesWaits = false, bool Speaks = false)
{
    /// <summary>A presenter who knows the demo and reads each panel once, without hurrying.</summary>
    public static readonly PresenterPace Calm = new(6_000, 5_000, 800);

    /// <summary>
    /// A recording for someone who has never seen the demo and has no presenter beside the video: every briefing
    /// stands long enough to read twice, and every step of a lesson long enough to read the checklist's hint before
    /// the hands take it. Chosen by <see cref="RehearsalArguments.PaceSwitch"/>, never by default, because the beats'
    /// targets are a presenter's and a run at this pace reports them over, which a rehearsal must not be made to. It
    /// watches its waits at ×5 rather than pressing F8 through them.
    /// </summary>
    public static readonly PresenterPace Video = new(14_000, 10_000, 2_000, WatchesWaits: true);

    /// <summary>
    /// The demo as it is presented, words and all, for the video the presenter learns it from: time to say each line and to read what it is about, and F8
    /// where a presenter presses it. Its three numbers are set so that the run ends just under ten minutes, which is slower than most beats' targets allow, so its
    /// report names beats as over theirs and only its total is held to.
    /// </summary>
    public static readonly PresenterPace Talk = new(11_000, 8_000, 2_400, Speaks: true);
}
