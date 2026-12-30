namespace Dimenship.Shell;

/// <summary>The evidence trip's actors at one moment: the bot, where its eye points in radians, and the cleaner, or null when she is not in the corridor.</summary>
public readonly record struct CovertReading(HoverPose Bot, double Eye, WalkPose? Cleaner);

/// <summary>The viewfinder's edges in scene units.</summary>
public readonly record struct SceneFrame(double Left, double Top, double Right, double Bottom)
{
    public static SceneFrame Lerp(SceneFrame a, SceneFrame b, double share) => new(
        double.Lerp(a.Left, b.Left, share), double.Lerp(a.Top, b.Top, share),
        double.Lerp(a.Right, b.Right, share), double.Lerp(a.Bottom, b.Bottom, share));
}

/// <summary>
/// The one place the bot, its eye and the cleaner are read together, so the eye follows the cleaner that is drawn and a
/// test of the shipped trip reads what the stage draws.
/// </summary>
public static class CovertActors
{
    /// <summary>How high above her feet the eye looks at her, and above the threshold at the door she comes out of.</summary>
    private const double LookHeight = 60;

    /// <summary>How far the viewfinder reaches either side of the middle of a door, the stairwell's or the lab's, and ahead of the cleaner and behind her, in scene units.</summary>
    public const int DoorReach = 70, AheadOfHer = 100, BehindHer = 26;

    /// <summary>How long the viewfinder takes to swing from one subject to the next, in permille of the work.</summary>
    private const double FrameSwing = 22;

    /// <summary>How long the view takes to widen from the bot to the door, in permille of the work: two and a half seconds, and over before she comes out.</summary>
    private const double Widens = 60;

    /// <summary>The clear wall kept past the bot and past the viewfinder.</summary>
    private const double Clear = 16;

    /// <summary>
    /// The stretch of the scene a viewer has to see at <paramref name="permille"/>, along x: the bot, and from the start of
    /// the recording until she has gone, what it films. Null outside that, when the bot alone is followed. It is not held
    /// after she has gone: the door she wedged is in view already, and the bot is about to fly past it.
    /// <para>
    /// A function of the moment like everything here, so the view widens at one pace whatever the frame rate, and a jump
    /// into the middle of the trip finds it wide.
    /// </para>
    /// </summary>
    /// <param name="bot">Where the bot is at that moment, along x. Read off the pose that is drawn, or a feed would fly the bot twice a frame.</param>
    public static (int From, int To)? InView(
        double bot, IReadOnlyList<WalkLeg> walk, DoorErrand errand, double recordingStarts, double permille)
    {
        ArgumentNullException.ThrowIfNull(walk);
        if (walk.Count == 0 || permille < recordingStarts || permille >= walk[^1].End)
        {
            return null;
        }

        var filmed = Viewfinder(walk, errand, permille);
        var wide = ShellMath.Smooth((permille - recordingStarts) / Widens);

        const double half = DomeShape.Width / 2d;
        return ((int)Math.Floor(Math.Min(bot - half, double.Lerp(bot, filmed.Left, wide)) - Clear),
            (int)Math.Ceiling(Math.Max(bot + half, double.Lerp(bot, filmed.Right, wide)) + Clear));
    }

    /// <summary>
    /// What the recording frames at <paramref name="permille"/>: the lab's door until she comes out of it, her and her cart
    /// while she is there, and the door she wedged once she has gone. The camera holds this and the stage draws it, from
    /// here, because two copies retimed apart would film one stretch and bracket another.
    /// </summary>
    public static SceneFrame Viewfinder(IReadOnlyList<WalkLeg> walk, DoorErrand errand, double permille)
    {
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(errand);
        var (door, floor) = walk[0].From;
        var her = Middle(walk, errand, permille);
        var held = new SceneFrame(her - AheadOfHer, floor - 98, her + BehindHer, floor + 12);
        var framed = SceneFrame.Lerp(OnDoor(door), held, ShellMath.Smooth((permille - walk[0].Start) / FrameSwing));
        return SceneFrame.Lerp(framed, OnDoor(errand.Middle), ShellMath.Smooth((permille - walk[^1].End) / FrameSwing));

        SceneFrame OnDoor(double middle) => new(middle - DoorReach, floor - 138, middle + DoorReach, floor - 8);
    }

    /// <summary>Where along x the viewfinder holds her: between her and her cart, so both are in it while she is away from it.</summary>
    /// <remarks>
    /// It goes no further west than the frame that stands on the stairwell door. She goes on past the jamb behind the wall,
    /// and a frame that went with her filmed blank wall and swung back to the door once she had gone.
    /// </remarks>
    public static double Middle(IReadOnlyList<WalkLeg> walk, DoorErrand errand, double permille)
    {
        ArgumentNullException.ThrowIfNull(errand);
        var her = CleanerErrand.Her(walk, permille);
        var cart = errand.Pushes(permille) ? her : CleanerErrand.Her(walk, errand.LetsGo);
        return Math.Max((her.X + cart.X) / 2, errand.Middle - DoorReach + AheadOfHer);
    }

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
