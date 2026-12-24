namespace Dimenship.Shell;

/// <summary>
/// What the bot's eye turns to. East and west are the corridor's and not the nose's, so a bot turning round does not
/// swing its eye. Members are appended, never inserted.
/// </summary>
public enum GazeAt { East, Below, West, Door, Cleaner }

/// <summary>A gaze that starts at a permille of the work and lasts until the next.</summary>
public sealed record Gaze(GazeAt At, int Start);

/// <summary>
/// Where the bot's eye points. It turns at its own pace and never snaps, because the eye is the one thing that tells
/// the viewer which of the lights is the bot, and a dot that jumped would be lost.
/// </summary>
/// <remarks>
/// A turn blends from what the gazes before it answer <b>now</b>, and not from where the eye was when the turn began. So
/// a moving target is followed with no jump, and a gaze that starts before the last turn has ended takes over smoothly.
/// </remarks>
public static class HoverEye
{
    /// <summary>How long a turn takes, at the trip's nominal length.</summary>
    public const int TurnMs = 900;

    private static readonly double Level = double.DegreesToRadians(20);

    /// <summary>
    /// The eye's angle in radians: 0 east, half a turn west, and always through the lower half, because the dome hangs
    /// down. With no <paramref name="cleaner"/> a gaze at her is one at the door.
    /// </summary>
    public static double At(
        IReadOnlyList<Gaze> gazes, double permille, (double X, double Y) lens, (double X, double Y) door, (double X, double Y)? cleaner)
    {
        ArgumentNullException.ThrowIfNull(gazes);
        double? angle = null;
        foreach (var gaze in gazes)
        {
            if (angle is not null && gaze.Start > permille)
            {
                break;
            }

            var own = Angle(gaze.At, lens, door, cleaner);
            var turned = (permille - gaze.Start) * HoverFlight.NominalWorkMs / 1000 / TurnMs;
            angle = angle is { } before ? before + ((own - before) * HoverFlight.Ease(turned)) : own;
        }

        return angle ?? Math.PI / 2;
    }

    private static double Angle(GazeAt at, (double X, double Y) lens, (double X, double Y) door, (double X, double Y)? cleaner) => at switch
    {
        GazeAt.East => Level,
        GazeAt.West => Math.PI - Level,
        GazeAt.Door => Toward(lens, door),
        GazeAt.Cleaner => Toward(lens, cleaner ?? door),
        _ => Math.PI / 2,
    };

    private static double Toward((double X, double Y) from, (double X, double Y) to) =>
        Math.Clamp(Math.Atan2(Math.Max(0, to.Y - from.Y), to.X - from.X), 0, Math.PI);
}
