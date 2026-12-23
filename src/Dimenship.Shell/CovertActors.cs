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
