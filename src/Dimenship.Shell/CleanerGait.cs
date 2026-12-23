namespace Dimenship.Shell;

/// <summary>One stretch of the cleaner's walk, in scene units and permille of the work; the same place twice is a stop.</summary>
public sealed record WalkLeg((int X, int Y) From, (int X, int Y) To, int Start, int End);

/// <summary>A leg's two angles in radians from straight down, positive toward where she walks.</summary>
public readonly record struct LimbPose(double Upper, double Lower);

/// <summary>
/// The cleaner at one moment: the point on the floor under her hips, her two legs, her arm and how far the cart's wheels
/// have turned, in radians.
/// </summary>
public readonly record struct WalkPose(double X, double Y, LimbPose Near, LimbPose Far, double Arm, double Wheel);

/// <summary>
/// How the cleaner walks: on two jointed legs whose standing foot stays where it was put. She was one fixed picture that
/// slid, and under a bot that flies with weight that would be the worst thing left on screen (evidence bot spec,
/// Decision 5).
/// </summary>
/// <remarks>
/// A foot stands for <see cref="StandShare"/> of its cycle, and while it stands it goes back under her exactly as far as
/// she goes on. The stride is stretched so each stretch of her walk is a whole number of half strides, which is what puts
/// both feet flat under her at every stop.
/// </remarks>
public static class CleanerGait
{
    public const double Stride = 44, UpperLeg = 21, LowerLeg = 21, HipHeight = 39, WheelRadius = 4;

    private const double StandShare = 0.6, StandMiddle = 0.3, Lift = 5, RampShare = 0.12;

    /// <summary>Her pose at <paramref name="permille"/> of the work, or null while she is not in the corridor.</summary>
    public static WalkPose? At(IReadOnlyList<WalkLeg> legs, double permille)
    {
        ArgumentNullException.ThrowIfNull(legs);
        var before = 0d;
        foreach (var leg in legs)
        {
            double span = leg.To.X - leg.From.X;
            var distance = Math.Abs(span);
            if (permille < leg.Start)
            {
                return null;
            }

            if (permille >= leg.End)
            {
                before += distance;
                continue;
            }

            var u = (permille - leg.Start) / (leg.End - leg.Start);
            if (distance == 0)
            {
                // One look at the cart's handle and back, over the middle of the stop.
                var reach = Math.Clamp((u - 0.2) / 0.6, 0, 1);
                return Pose(leg.From.X, leg.From.Y, 0, Stride, 0, Math.Sin(Math.PI * reach) * 0.35, before / WheelRadius);
            }

            var (share, pace) = Along(u);
            var gone = distance * share;
            var stride = 2 * distance / Math.Max(1, Math.Round(2 * distance / Stride));
            return Pose(
                leg.From.X + (Math.Sign(span) * gone), leg.From.Y,
                gone, stride, Math.Min(1, 4 * pace), 0, (before + gone) / WheelRadius);
        }

        return null;
    }

    /// <summary>
    /// Where a foot is in scene units, worked out from the pose alone, so a test measures the foot that is drawn.
    /// <paramref name="direction"/> is 1 for a walk east and -1 for one west.
    /// </summary>
    public static (double X, double Y) Foot(WalkPose pose, LimbPose leg, int direction) => (
        pose.X + (direction * ((UpperLeg * Math.Sin(leg.Upper)) + (LowerLeg * Math.Sin(leg.Lower)))),
        pose.Y - HipHeight + (UpperLeg * Math.Cos(leg.Upper)) + (LowerLeg * Math.Cos(leg.Lower)));

    private static WalkPose Pose(double x, double y, double gone, double stride, double lift, double arm, double wheel) => new(
        x, y, Leg(gone, stride, 0, lift), Leg(gone, stride, 0.5, lift), arm, wheel);

    /// <summary>
    /// The share of a stretch covered at <paramref name="u"/> of its time and the pace there, against her cruising pace: a
    /// ramp up, an even walk and a ramp down.
    /// </summary>
    private static (double Share, double Pace) Along(double u)
    {
        const double cruise = 1 / (1 - RampShare);
        if (u < RampShare)
        {
            return (cruise * u * u / (2 * RampShare), u / RampShare);
        }

        if (u > 1 - RampShare)
        {
            var left = 1 - u;
            return (1 - (cruise * left * left / (2 * RampShare)), left / RampShare);
        }

        return (cruise * (u - (RampShare / 2)), 1);
    }

    private static LimbPose Leg(double gone, double stride, double offset, double lift)
    {
        var phase = ((gone / stride) + StandMiddle + offset) % 1;
        double ahead, up;
        if (phase < StandShare)
        {
            ahead = (StandMiddle - phase) * stride;
            up = 0;
        }
        else
        {
            var swing = (phase - StandShare) / (1 - StandShare);
            ahead = ((HoverFlight.Ease(swing) * StandShare) - StandMiddle) * stride;
            up = Lift * lift * Math.Sin(Math.PI * swing);
        }

        return Reach(ahead, HipHeight - up);
    }

    /// <summary>The two angles that put a foot <paramref name="ahead"/> of the hip and <paramref name="down"/> below it, the knee forward.</summary>
    private static LimbPose Reach(double ahead, double down)
    {
        var length = Math.Min(Math.Sqrt((ahead * ahead) + (down * down)), UpperLeg + LowerLeg - 0.001);
        var toward = Math.Atan2(ahead, down);
        var hip = Math.Acos(((UpperLeg * UpperLeg) + (length * length) - (LowerLeg * LowerLeg)) / (2 * UpperLeg * length));
        var upper = toward + hip;
        var kneeX = UpperLeg * Math.Sin(upper);
        var kneeY = UpperLeg * Math.Cos(upper);
        return new LimbPose(upper, Math.Atan2((length * Math.Sin(toward)) - kneeX, (length * Math.Cos(toward)) - kneeY));
    }
}
