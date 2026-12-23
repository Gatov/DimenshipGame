namespace Dimenship.Shell;

/// <summary>What a hovering bot is doing on one leg of its flight. Members are appended, never inserted.</summary>
public enum HoverAct { Fly, Look, Rise, Grip, Cling, Drop }

/// <summary>
/// One leg of a hovering bot's flight: what it does, between which two points in scene units, over which
/// permille of the trip's work.
/// </summary>
public sealed record HoverLeg(HoverAct Act, (int X, int Y) From, (int X, int Y) To, int Start, int End);

/// <summary>
/// How a hovering bot is held at one moment. The point is the middle of its body, in scene units. The two tilts are
/// radians, positive clockwise on the screen. <see cref="Heading"/> runs from 1 (nose east) to -1 (nose west), and
/// <see cref="Clamp"/> and <see cref="Thrust"/> from 0 to 1.
/// </summary>
public readonly record struct HoverPose(
    double X, double Y, double Tilt, double ThrusterTilt, double Heading, double Clamp, double Thrust)
{
    /// <summary>How much of the idle drift it takes: none once it holds the ceiling.</summary>
    public double Airborne => 1 - Clamp;
}

/// <summary>
/// How the evidence bot flies (<c>2026-12-17-evidence-drone-design.md</c>, "How it moves"): it leans to speed up, leans
/// back to stop, overshoots once, and holds dead still on a ceiling.
/// <para>
/// <b>Everything is worked out from the legs and the moment</b>, the lean included, which is the flight's own
/// acceleration measured on its curve. A body simulated frame by frame was rejected: a paused feed, a jump of the demo and
/// a still card would each show a different lean at one moment. It is here and not in the view because a glide with the
/// body level is the failure the design names first, and no screenshot catches it.
/// </para>
/// <para>
/// The work is taken to last <see cref="NominalWorkMs"/> whatever the clock's speed, so at another speed the corridor
/// plays faster or slower and leans the same.
/// </para>
/// </summary>
public static class HoverFlight
{
    /// <summary>The work's length at the demo's ×5, in real milliseconds: 200 ticks of 200 ms.</summary>
    public const int NominalWorkMs = 40_000;

    /// <summary>How far under the ceiling the rise stops, for the clamps to cross.</summary>
    public const double GripGap = 5;

    /// <summary>How far past its hover the drop falls before the bot catches itself.</summary>
    public const double DropDip = 12;

    public const double MaxTiltDegrees = 14;
    public const double MaxOvershoot = 8;

    /// <summary>The half width of the window the acceleration is measured over: shorter, and the settle shows as a twitch.</summary>
    public const double LeanMs = 80;

    /// <summary>The acceleration, in scene units a second squared, at which the lean reaches three quarters of its most.</summary>
    private const double LeanAt = 180;

    /// <summary>How much further than the body a thruster swings.</summary>
    private const double ThrusterSwing = 1.8;

    /// <summary>The share of a leg that turns the bot round.</summary>
    private const double TurnShare = 0.12;

    /// <summary>The bot at <paramref name="permille"/> of the work; before the first leg and after the last it rests at that leg's end.</summary>
    public static HoverPose At(IReadOnlyList<HoverLeg> legs, double permille)
    {
        ArgumentNullException.ThrowIfNull(legs);
        if (legs.Count == 0)
        {
            throw new ArgumentException("A flight has at least one leg.", nameof(legs));
        }

        var p = Math.Clamp(permille, legs[0].Start, legs[^1].End);
        var (x, y) = Point(legs, p);
        var (clamp, thrust) = Hold(legs, p);
        var lead = LeanMs * 1000 / NominalWorkMs;
        var held = clamp > 0;
        return new HoverPose(
            x, y,
            held ? 0 : Lean(legs, p),
            held ? 0 : ThrusterSwing * Lean(legs, p + lead),
            HeadingAt(legs, p),
            clamp,
            thrust);
    }

    /// <summary>
    /// The idle drift of a bot in the air, in scene units: two slow sines, on frame time. <paramref name="idleMs"/> 0 is
    /// no drift, which is what a card and reduce motion pass.
    /// </summary>
    public static (double X, double Y) Drift(long idleMs, double airborne) => (
        0.8 * airborne * Math.Sin(Math.Tau * idleMs / 4300d),
        1.2 * airborne * Math.Sin(Math.Tau * idleMs / 3100d));

    /// <summary>0 to 1 with no jump in speed or in acceleration at either end, which is what keeps the lean smooth.</summary>
    /// <summary><see cref="Ease"/> for the stage, which draws a door that swings as everything else here moves.</summary>
    public static double Eased(double u) => Ease(u);

    internal static double Ease(double u)
    {
        u = Math.Clamp(u, 0, 1);
        return u * u * u * ((u * ((6 * u) - 15)) + 10);
    }

    /// <summary>A bump from 0 up to 1 and back, as smooth at its ends as <see cref="Ease"/>.</summary>
    private static double Bump(double u) => u is <= 0 or >= 1 ? 0 : 64 * Math.Pow(u * (1 - u), 3);

    private static HoverLeg LegAt(IReadOnlyList<HoverLeg> legs, double permille)
    {
        foreach (var leg in legs)
        {
            if (permille < leg.End)
            {
                return leg;
            }
        }

        return legs[^1];
    }

    private static double Through(HoverLeg leg, double permille) =>
        leg.End <= leg.Start ? 1 : Math.Clamp((permille - leg.Start) / (leg.End - leg.Start), 0, 1);

    private static (double X, double Y) Point(IReadOnlyList<HoverLeg> legs, double permille)
    {
        var leg = LegAt(legs, permille);
        var u = Through(leg, permille);
        var (fromX, fromY) = leg.From;
        var (toX, toY) = leg.To;

        switch (leg.Act)
        {
            case HoverAct.Fly:
                var distance = Math.Sqrt(Math.Pow(toX - fromX, 2) + Math.Pow(toY - fromY, 2));
                var over = distance > 0 ? Math.Min(0.04, MaxOvershoot / distance) : 0;
                var along = Ease(u / 0.85) + (over * Bump((u - 0.6) / 0.4));
                return (fromX + ((toX - fromX) * along), fromY + ((toY - fromY) * along));
            case HoverAct.Rise:
                return (fromX, fromY + ((toY + GripGap - fromY) * Ease(u)));
            case HoverAct.Grip:
                return (toX, toY + (GripGap * (1 - Ease((u - 0.35) / 0.45))) + Bump((u - 0.6) / 0.4));
            case HoverAct.Drop:
                var v = (u - 0.45) / 0.55;
                return (fromX, fromY + ((toY - fromY) * Ease(v / 0.6)) + (DropDip * Bump((v - 0.35) / 0.65)));
            default:
                return leg.From;
        }
    }

    private static (double Clamp, double Thrust) Hold(IReadOnlyList<HoverLeg> legs, double permille)
    {
        var leg = LegAt(legs, permille);
        var u = Through(leg, permille);
        return leg.Act switch
        {
            HoverAct.Grip => (Ease(u / 0.35), 1 - Ease((u - 0.8) / 0.2)),
            HoverAct.Cling => (1, 0),
            HoverAct.Drop => (1 - Ease((u - 0.3) / 0.15), Ease(u / 0.3)),
            _ => (0, 1),
        };
    }

    private static double Lean(IReadOnlyList<HoverLeg> legs, double permille)
    {
        var step = LeanMs * 1000 / NominalWorkMs;
        var seconds = LeanMs / 1000;
        double X(double p) => Point(legs, Math.Clamp(p, legs[0].Start, legs[^1].End)).X;
        var acceleration = (X(permille + step) - (2 * X(permille)) + X(permille - step)) / (seconds * seconds);
        return double.DegreesToRadians(MaxTiltDegrees) * Math.Tanh(acceleration / LeanAt);
    }

    private static double HeadingAt(IReadOnlyList<HoverLeg> legs, double permille)
    {
        double heading = 1;
        foreach (var leg in legs)
        {
            if (leg.Start > permille)
            {
                break;
            }

            if (leg.Act != HoverAct.Fly || leg.To.X == leg.From.X)
            {
                continue;
            }

            double next = Math.Sign(leg.To.X - leg.From.X);
            heading = next == heading
                ? next
                : heading * Math.Cos(Math.PI * Ease(Through(leg, permille) / TurnShare));
        }

        return heading;
    }
}
