namespace Dimenship.Shell;

/// <summary>The evidence trip's actors at one moment: the bot, where its eye points in radians, and the cleaner, or null when she is not in the corridor.</summary>
public readonly record struct CovertReading(HoverPose Bot, double Eye, WalkPose? Cleaner);

/// <summary>
/// The one place the bot, its eye and the cleaner are read together, so the eye follows the cleaner that is drawn and a
/// test of the shipped trip reads what the stage draws.
/// </summary>
public static class CovertActors
{
    /// <summary>How high above her feet the eye looks at her, and above the threshold at the door she comes out of.</summary>
    private const double LookHeight = 60;

    /// <summary>How far the viewfinder reaches either side of the middle of the lab's door, and ahead of the cleaner and behind her, in scene units.</summary>
    public const int DoorReach = 70, AheadOfHer = 100, BehindHer = 26;

    /// <summary>How long the viewfinder takes to swing from the door to her, in permille of the work.</summary>
    public const double FrameSwing = 22;

    /// <summary>How long the view takes to widen from the bot to the door, in permille of the work: three seconds, and over before she comes out.</summary>
    private const double Widens = 75;

    /// <summary>The clear wall kept past the bot and past the viewfinder.</summary>
    private const double Clear = 16;

    /// <summary>
    /// The stretch of the scene a viewer has to see at <paramref name="permille"/>, along x: the bot, and from the start of
    /// the recording until she has gone, what it films. Null outside that, when the bot alone is followed. It is not held
    /// after she has gone, though the viewfinder goes back to the door, because the bot is about to fly the other way.
    /// <para>
    /// A function of the moment like everything here, so the view widens at one pace whatever the frame rate, and a jump
    /// into the middle of the trip finds it wide.
    /// </para>
    /// </summary>
    public static (int From, int To)? InView(IReadOnlyList<HoverLeg> flight, IReadOnlyList<WalkLeg> walk, double recordingStarts, double permille)
    {
        ArgumentNullException.ThrowIfNull(walk);
        if (walk.Count == 0 || permille < recordingStarts || permille >= walk[^1].End)
        {
            return null;
        }

        var bot = HoverFlight.At(flight, permille).X;
        var her = CleanerGait.At(walk, Math.Max(permille, walk[0].Start))?.X ?? walk[0].From.X;
        var on = Smooth((permille - walk[0].Start) / FrameSwing);
        var from = double.Lerp(walk[0].From.X - DoorReach, her - AheadOfHer, on);
        var to = double.Lerp(walk[0].From.X + DoorReach, her + BehindHer, on);
        var wide = Smooth((permille - recordingStarts) / Widens);

        const double half = DomeShape.Width / 2d;
        return ((int)Math.Floor(Math.Min(bot - half, double.Lerp(bot, from, wide)) - Clear),
            (int)Math.Ceiling(Math.Max(bot + half, double.Lerp(bot, to, wide)) + Clear));
    }

    private static double Smooth(double u) => Math.Clamp(u, 0, 1) is var t ? t * t * (3 - (2 * t)) : 0;

    /// <summary>
    /// Everyone at <paramref name="permille"/> of the work. The eye's target stands at the walk's ends before it starts
    /// and after it is over: she is at the door until she comes out of it, and an eye whose target vanished as she left
    /// would jump back to that door on the frame she went.
    /// </summary>
    public static CovertReading At(IReadOnlyList<HoverLeg> flight, IReadOnlyList<WalkLeg> walk, IReadOnlyList<Gaze> gazes, double permille)
    {
        ArgumentNullException.ThrowIfNull(walk);
        var bot = HoverFlight.At(flight, permille);
        if (walk.Count == 0)
        {
            return new CovertReading(bot, HoverEye.At(gazes, permille, (bot.X, bot.Y), (bot.X, bot.Y + 1), null), null);
        }

        var door = walk[0].From;
        var exit = walk[^1].To;
        var cleaner = CleanerGait.At(walk, permille);
        var her = cleaner is { } walking ? walking.X : permille < walk[0].Start ? door.X : exit.X;
        var eye = HoverEye.At(gazes, permille, (bot.X, bot.Y), (door.X, door.Y - LookHeight), (her, door.Y - LookHeight));
        return new CovertReading(bot, eye, cleaner);
    }
}
