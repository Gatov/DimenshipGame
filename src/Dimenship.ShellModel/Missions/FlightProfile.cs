namespace Dimenship.ShellModel.Missions;

/// <summary>
/// Which way the bot points, and whether its thruster is lit: the stage turns the glyph to face
/// <see cref="Toward"/>. While <see cref="TurningFrom"/> is set, the bot is part way through a turn
/// and the stage interpolates from the direction of <see cref="TurningFrom"/> to the direction of
/// <see cref="Toward"/> by <see cref="TurnPermille"/>. Places are named, never angles, so the model
/// needs no trigonometry and no float; the stage looks both places up in the scene's sidecar.
/// </summary>
public sealed record Facing(string Toward, string? TurningFrom, int TurnPermille, bool Burning);

/// <summary>
/// The space miner's flight between two places (the space mining bot spec): it turns from what it
/// last faced to its target, points at it and burns, flips end over end at the midpoint, burns again to stop, then turns to face
/// what it came for. That is how a craft with one main thruster and nothing to push against
/// travels, and it is what makes the bot read as flying through vacuum rather than driving.
/// </summary>
/// <remarks>
/// Both turns belong to the pose, not to the stage. A stage that worked out the flip from the
/// bot's velocity would have to remember the last frame, and a pause, a skipped frame or a jump
/// would then leave it pointing wherever it was; as a function of progress alone, the same moment
/// is always the same pose. The distance is two parabolas meeting at the midpoint, constant
/// acceleration then constant deceleration, in integer permille.
/// </remarks>
public static class FlightProfile
{
    /// <summary>The window, in permille of a flight, in which the bot flips to brake.</summary>
    public const int FlipStart = 470, FlipEnd = 530;

    /// <summary>Until here a flight that follows other work turns from what that work faced to its target.</summary>
    public const int DepartTurnEnd = 60;

    /// <summary>From here to the end of a flight the bot, stopped, turns to face what it came for.</summary>
    public const int ArriveTurnStart = 940;

    /// <summary>How far along its leg the bot is at progress <paramref name="p"/>, both in permille.</summary>
    public static int Distance(int p)
    {
        p = Math.Clamp(p, 0, 1000);
        return p < 500
            ? 2 * p * p / 1000
            : 1000 - 2 * (1000 - p) * (1000 - p) / 1000;
    }

    /// <summary>
    /// Which way the bot faces at progress <paramref name="p"/> through <paramref name="fly"/>:
    /// turning from <paramref name="before"/> (what the bot faced as the flight began, null for a
    /// first flight) toward its destination, then toward its destination while it accelerates,
    /// back toward where it came from while it brakes, and toward the event's
    /// <see cref="TimelineEvent.Face"/> (its destination if none is named) once it has stopped.
    /// </summary>
    public static Facing FacingAt(TimelineEvent fly, int p, string? before = null)
    {
        var face = fly.Face ?? fly.To;
        if (p < DepartTurnEnd && before is not null && before != fly.To)
            return new Facing(fly.To, before, Turn(p, 0, DepartTurnEnd), Burning: false);
        if (p < FlipStart)
            return new Facing(fly.To, null, 0, Burning: true);
        if (p < FlipEnd)
            return new Facing(fly.From, fly.To, Turn(p, FlipStart, FlipEnd), Burning: false);
        if (p < ArriveTurnStart)
            return new Facing(fly.From, null, 0, Burning: true);
        return new Facing(face, fly.From, Turn(p, ArriveTurnStart, 1000), Burning: false);
    }

    private static int Turn(int p, int start, int end) => Math.Min(1000, (p - start) * 1000 / (end - start));
}
