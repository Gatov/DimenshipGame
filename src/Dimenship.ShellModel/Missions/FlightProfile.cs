using Dimenship.Core.Content;
using Dimenship.Core.Trips;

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
/// The space miner's flight between two places as the stage draws it: how far along it is and which way it points. It turns
/// from what it last faced to its target, burns, flips end over end at the midpoint, burns again to stop, then turns to
/// face what it came for. That is how a craft with one main thruster and nothing to push against travels, and it is what
/// makes the bot read as flying through vacuum rather than driving.
/// </summary>
/// <remarks>
/// <b>The stages and the distance are the kernel's</b> (<see cref="Flight"/>), and this only names what the bot faces in
/// each. It once had shares of a flight and an easing of its own, which looked as well and put the bot up to its own width
/// from where the kernel had it (seeded rock field spec, Decision 4).
/// <para>
/// Both turns belong to the pose, not to the stage. A stage that worked out the flip from the
/// bot's velocity would have to remember the last frame, and a pause, a skipped frame or a jump
/// would then leave it pointing wherever it was; as a function of the moment alone, the same moment
/// is always the same pose.
/// </para>
/// </remarks>
public static class FlightProfile
{
    /// <summary>
    /// How far along its leg the bot is <paramref name="into"/> thousandths of a tick into a flight, in permille and to the
    /// nearest: rounded down, the bot would trail the kernel's by up to half a scene unit on the longest leg, on top of
    /// what its ends are rounded by.
    /// </summary>
    public static int Distance(TimelineEvent fly, long into) =>
        (int)((Flight.Travelled(2_000, fly.End - fly.Start, fly.TurnTicks, into) + 1) / 2);

    /// <summary>
    /// Which way the bot faces <paramref name="into"/> thousandths of a tick into <paramref name="fly"/>:
    /// turning from <paramref name="before"/> (what the bot faced as the flight began, null for a
    /// first flight) toward its destination, then toward its destination while it accelerates,
    /// back toward where it came from while it brakes, and toward the event's
    /// <see cref="TimelineEvent.Face"/> (its destination if none is named) once it has stopped.
    /// The plume is lit while the kernel has it burning or braking, and never in a turn.
    /// </summary>
    public static Facing FacingAt(TimelineEvent fly, long into, string? before = null)
    {
        // A bot that chose the place it stands at goes nowhere, and has no direction to turn to.
        if (fly.From == fly.To)
            return new Facing(fly.Faces, null, 0, Burning: false);

        var (stage, permille) = Flight.StageAt(fly.End - fly.Start, fly.TurnTicks, into);
        return stage switch
        {
            FlightStage.TurnOut when before is not null && before != fly.To => new Facing(fly.To, before, permille, Burning: false),
            FlightStage.TurnOut => new Facing(fly.To, null, 0, Burning: false),
            FlightStage.Burn => new Facing(fly.To, null, 0, Burning: true),
            FlightStage.Flip => new Facing(fly.From, fly.To, permille, Burning: false),
            FlightStage.Brake => new Facing(fly.From, null, 0, Burning: true),
            _ => new Facing(fly.Faces, fly.From, permille, Burning: false),
        };
    }
}
