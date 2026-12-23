namespace Dimenship.Shell;

/// <summary>
/// A leaf of the corridor's one door, swung on its hinge and seen from the front: its outline, its pane and its handle go
/// where the opening angle puts them, in the scene's own units. The drawing holds every door shut, so a door that opens is
/// drawn over it, and it has to be this same leaf or it would change as it moved.
/// </summary>
public static class DoorLeaf
{
    public const double Width = 60, Height = 104, HandleAcross = 52, HandleUp = 48;

    /// <summary>The pane's corners, across from the hinge and up from the foot.</summary>
    public const double PaneFrom = 12, PaneTo = 48, PaneFoot = 62, PaneHead = 90;

    /// <summary>How much nearer the free edge comes when the leaf swings into the corridor, and how much further off into a room.</summary>
    public const double Toward = 0.2, Away = -0.15;

    private const double Foot = 224, EyeLevel = 160;

    /// <summary>A door stands open at this and not at a right angle, or its leaf would be a line.</summary>
    private static readonly double Wide = double.DegreesToRadians(68);

    /// <summary>
    /// Where a point of the leaf is, <paramref name="across"/> from its hinge and <paramref name="up"/> from its foot.
    /// <paramref name="side"/> is 1 for a leaf that lies east of its hinge when shut and -1 for one west of it, and
    /// <paramref name="open"/> runs from 0 to 1.
    /// </summary>
    public static (double X, double Y) At(double hinge, int side, double open, double depth, double across, double up)
    {
        var (sin, cos) = Math.SinCos(Wide * open);
        var near = 1 + (depth * sin * across / Width);
        return (hinge + (side * across * cos), EyeLevel + ((Foot - up - EyeLevel) * near));
    }
}

/// <summary>
/// When the cleaner does each thing at the stairwell door, in permille of the work: she lets go of her cart, opens the
/// door, takes the mop out of the cart and plants it under the leaf, and takes hold of the cart again.
/// </summary>
/// <param name="Hinge">The door's hinge along x. The leaf lies east of it when shut.</param>
public sealed record DoorErrand(int Hinge, int LetsGo, int Opens, int Opened, int Fetches, int Planted, int TakesHold);

/// <summary>Her mop: the end of its handle in scene units, and how far it is turned from how it stands in the cart, in radians.</summary>
public readonly record struct MopPose(double X, double Y, double Turn);

/// <summary>What <see cref="CleanerErrand"/> adds to her walk at one moment.</summary>
/// <param name="Heading">1 facing west, -1 facing east, and between them as she turns.</param>
/// <param name="Lean">Her body's turn about the hips, in radians, west negative.</param>
/// <param name="Arm">Her arm's turn from how it is drawn, on the stage and not on her body.</param>
/// <param name="Open">How far the door is open, 0 to 1.</param>
public readonly record struct ErrandPose(
    (double X, double Y) Cart, double Wheel, double Heading, double Lean, double Arm, MopPose Mop, double Open);

/// <summary>
/// The cleaner at the stairwell door. The lead's words are that she wedged it open with her mop, and that is how Mara
/// proves she was alone, so the trip has to show it done: a walk that only ended at a shut door said the opposite.
/// </summary>
public static class CleanerErrand
{
    /// <summary>The foot of the mop's handle from her hips while it stands in the cart, and the handle's length, as <c>cleaner.json</c> hangs it.</summary>
    public const double MopX = -51, MopY = 23, HandleLength = 39.3;

    /// <summary>Which way the handle runs in the drawing, foot to head.</summary>
    private static readonly double MopDrawn = Math.Atan2(-78, -10);

    /// <summary>Her shoulder from her hips, and her arm as drawn, shoulder to hand.</summary>
    private const double ShoulderX = 3, ShoulderY = -26;

    public static readonly double ArmLength = Math.Sqrt((22 * 22) + (14 * 14));

    private static readonly double ArmDrawn = Math.Atan2(14, -22);

    private static readonly double Bend = double.DegreesToRadians(-35);

    /// <summary>Where the planted mop's handle meets the leaf's edge, up from the leaf's foot, and where its head stands on the floor.</summary>
    private const double MeetsUp = 26, HeadEast = 18, HeadY = 244;

    /// <summary>How long a turn on her heel takes, in permille of the work.</summary>
    private const double TurnTakes = 10;

    public static ErrandPose At(IReadOnlyList<WalkLeg> walk, DoorErrand errand, double permille)
    {
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(errand);
        var her = Her(walk, permille);
        var parked = Her(walk, errand.LetsGo);
        var cart = permille < errand.LetsGo || permille >= errand.TakesHold ? her : parked;
        var wheel = permille < errand.LetsGo ? her.Wheel : parked.Wheel + (Math.Abs(cart.X - parked.X) / CleanerGait.WheelRadius);

        var open = Ease(permille, errand.Opens, errand.Opened);
        var lean = Bend * (Ease(permille, errand.Fetches, errand.Planted - 12) - Ease(permille, errand.Planted, errand.Planted + 8));
        var mop = InReach(Mop((cart.X, cart.Y), errand, open, permille), her, lean, errand, permille);
        return new ErrandPose((cart.X, cart.Y), wheel, Heading(walk, permille), lean, Arm(her, lean, mop, errand, open, permille), mop, open);
    }

    /// <summary>Her hand in scene units, worked out from the pose alone, so a test measures the hand that is drawn.</summary>
    public static (double X, double Y) Hand(WalkPose her, ErrandPose pose)
    {
        var (x, y) = Shoulder(her, pose.Lean);
        return (x + (ArmLength * Math.Cos(ArmDrawn + pose.Arm)), y + (ArmLength * Math.Sin(ArmDrawn + pose.Arm)));
    }

    /// <summary>A point of the mop, 0 at the end of its handle and 1 where its head begins.</summary>
    public static (double X, double Y) Along(MopPose mop, double share)
    {
        var (sin, cos) = Math.SinCos(MopDrawn + mop.Turn);
        return (mop.X + (HandleLength * share * cos), mop.Y + (HandleLength * share * sin));
    }

    /// <summary>Where along x the viewfinder holds her: between her and her cart, so both are in it while she is away from it.</summary>
    /// <remarks>
    /// It goes no further west than the frame that stands on the stairwell door. She goes on past the jamb behind the wall,
    /// and a frame that went with her filmed blank wall and swung back to the door once she had gone.
    /// </remarks>
    public static double Middle(IReadOnlyList<WalkLeg> walk, DoorErrand errand, double permille) =>
        Math.Max(
            (Her(walk, permille).X + At(walk, errand, permille).Cart.X) / 2,
            errand.Hinge + (DoorLeaf.Width / 2) - CovertActors.DoorReach + CovertActors.AheadOfHer);

    private static WalkPose Her(IReadOnlyList<WalkLeg> walk, double permille) =>
        CleanerGait.At(walk, Math.Clamp(permille, walk[0].Start, walk[^1].End - 0.001))!.Value;

    private static (double X, double Y) Shoulder(WalkPose her, double lean)
    {
        var (sin, cos) = Math.SinCos(lean);
        return (her.X + (ShoulderX * cos) - (ShoulderY * sin), her.Y - CleanerGait.HipHeight + (ShoulderX * sin) + (ShoulderY * cos));
    }

    /// <summary>The mop: in the cart, then over and head down to the floor with its handle under the leaf's edge, where it stays.</summary>
    private static MopPose Mop((double X, double Y) cart, DoorErrand errand, double open, double permille)
    {
        var moved = Ease(permille, errand.Fetches, errand.Planted);
        var (fromX, fromY) = (cart.X + MopX, cart.Y - CleanerGait.HipHeight + MopY);
        if (moved == 0)
        {
            return new MopPose(fromX, fromY, 0);
        }

        var edge = DoorLeaf.At(errand.Hinge, 1, open, DoorLeaf.Toward, DoorLeaf.Width, MeetsUp);
        var head = Math.Atan2(HeadY - edge.Y, HeadEast);

        // Over toward the door and never back through her: the turn that takes the head west on its way down.
        return new MopPose(double.Lerp(fromX, edge.X, moved), double.Lerp(fromY, edge.Y, moved), (head - MopDrawn - Math.Tau) * moved);
    }

    /// <summary>The mop drawn in to her hand wherever its own way would take it past the end of her arm; not at either end, where it stands on its own.</summary>
    private static MopPose InReach(MopPose mop, WalkPose her, double lean, DoorErrand errand, double permille)
    {
        var carried = Math.Min(Ease(permille, errand.Fetches, errand.Fetches + 5), 1 - Ease(permille, errand.Planted - 5, errand.Planted));
        var held = Along(mop, Grip(errand, permille));
        var (x, y) = Shoulder(her, lean);
        var far = Math.Sqrt(Math.Pow(held.X - x, 2) + Math.Pow(held.Y - y, 2));
        if (carried <= 0 || far <= ArmLength)
        {
            return mop;
        }

        var back = (far - ArmLength) * carried / far;
        return mop with { X = mop.X - ((held.X - x) * back), Y = mop.Y - ((held.Y - y) * back) };
    }

    /// <summary>Where on the handle she holds it: down it as she plants it, because its middle is out of her reach by then.</summary>
    private static double Grip(DoorErrand errand, double permille) => double.Lerp(0.65, 0.3, Ease(permille, errand.Fetches, errand.Planted));

    private static double Arm(WalkPose her, double lean, MopPose mop, DoorErrand errand, double open, double permille)
    {
        var reaches = Ease(permille, errand.Opens - 8, errand.Opens) - Ease(permille, errand.Planted, errand.Planted + 8);
        if (reaches <= 0)
        {
            return 0;
        }

        // From the door's handle to the mop's.
        var handle = DoorLeaf.At(errand.Hinge, 1, open, DoorLeaf.Toward, DoorLeaf.HandleAcross, DoorLeaf.HandleUp);
        var held = Along(mop, Grip(errand, permille));
        var (x, y) = Shoulder(her, lean);
        var onHandle = Turned(Math.Atan2(handle.Y - y, handle.X - x) - ArmDrawn);
        var onMop = Turned(Math.Atan2(held.Y - y, held.X - x) - ArmDrawn);
        return reaches * double.Lerp(onHandle, onMop, Ease(permille, errand.Opened - 8, errand.Fetches));
    }

    private static double Turned(double angle) => Math.IEEERemainder(angle, Math.Tau);

    private static double Heading(IReadOnlyList<WalkLeg> walk, double permille)
    {
        var turned = 0d;
        foreach (var leg in walk.Where(l => l.To.X > l.From.X))
        {
            turned += Ease(permille, leg.Start - (TurnTakes / 2), leg.Start + (TurnTakes / 2)) - Ease(permille, leg.End, leg.End + TurnTakes);
        }

        return Math.Cos(Math.PI * turned);
    }

    private static double Ease(double permille, double from, double to) => HoverFlight.Ease((permille - from) / (to - from));
}
