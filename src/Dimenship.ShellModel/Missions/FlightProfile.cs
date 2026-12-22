using Dimenship.Shell;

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

    /// <summary>
    /// How long a turn takes when the flight's length is known, in milli-ticks: two ticks, 0.4 s at the demo's ×5.
    /// </summary>
    /// <remarks>
    /// The three windows above are shares of a flight, which made a turn as long as its flight allowed: a hop between
    /// two rocks of the Rift is about six ticks, so its 6% was 70 ms at ×5, two frames of a recording, and the miner
    /// snapped round in three or four steps (the owner, 2026-12-22), while a long flight's flip dragged. A turn now
    /// takes the same time on every flight, worked out from the flight's length by <see cref="Windows"/>, and is a pure
    /// function of progress still, so a pause or a jump draws the same pose. The share-of-a-flight constants stay
    /// for a flight whose length is not known, and as the least a window may be.
    /// </remarks>
    public const long TurnMilliTicks = 2_000;

    /// <summary>
    /// The most of a flight a departing or arriving turn may take, in permille, and the flip the same in all: on a
    /// short hop a turn of <see cref="TurnMilliTicks"/> would leave no flight, so it is cut to this.
    /// </summary>
    public const int MostTurnPermille = 250;

    /// <summary>
    /// The departing turn's end, the flip's start and end, and the arriving turn's start, in permille of a flight
    /// <paramref name="flightMilliTicks"/> long; the share-of-a-flight constants when the length is not known (0).
    /// Each turn is <see cref="TurnMilliTicks"/> of the flight, never less than the old share nor more than
    /// <see cref="MostTurnPermille"/>, and the flip stays centred on the midpoint, where the burn changes ends.
    /// </summary>
    public static (int DepartEnd, int FlipStart, int FlipEnd, int ArriveStart) Windows(long flightMilliTicks)
    {
        if (flightMilliTicks <= 0)
            return (DepartTurnEnd, FlipStart, FlipEnd, ArriveTurnStart);

        var turn = (int)Math.Clamp(TurnMilliTicks * 1000 / flightMilliTicks, DepartTurnEnd, MostTurnPermille);
        return (turn, 500 - (turn / 2), 500 + (turn / 2), 1000 - turn);
    }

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
    /// <para>
    /// <paramref name="flightMilliTicks"/> is the flight's length, which sets how much of it each turn takes
    /// (<see cref="Windows"/>); 0 keeps the share-of-a-flight windows.
    /// </para>
    public static Facing FacingAt(TimelineEvent fly, int p, string? before = null, long flightMilliTicks = 0)
    {
        var (departEnd, flipStart, flipEnd, arriveStart) = Windows(flightMilliTicks);
        if (p < departEnd && before is not null && before != fly.To)
            return new Facing(fly.To, before, Turn(p, 0, departEnd), Burning: false);
        if (p < flipStart)
            return new Facing(fly.To, null, 0, Burning: true);
        if (p < flipEnd)
            return new Facing(fly.From, fly.To, Turn(p, flipStart, flipEnd), Burning: false);
        if (p < arriveStart)
            return new Facing(fly.From, null, 0, Burning: true);
        return new Facing(fly.Faces, fly.From, Turn(p, arriveStart, 1000), Burning: false);
    }

    private static int Turn(int p, int start, int end) => Math.Min(1000, ShellMath.Permille(p - start, end - start));
}
