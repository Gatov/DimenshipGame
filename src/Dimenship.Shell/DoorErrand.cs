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
/// When the cleaner does each thing at the stairwell door, in permille of the work: she lets go of her cart, lifts the mop
/// out of it as she passes, opens the door, plants the mop under the leaf, and takes hold of the cart again.
/// </summary>
/// <param name="Hinge">The door's hinge along x. The leaf lies east of it when shut.</param>
public sealed record DoorErrand(
    int Hinge, int LetsGo, int Lifts, int Lifted, int Opens, int Opened, int Plants, int Planted, int TakesHold)
{
    /// <summary>The middle of the doorway along x, where the viewfinder stands once she has gone.</summary>
    public double Middle => Hinge + (DoorLeaf.Width / 2);
}

/// <summary>Her mop: the middle of its head's foot in scene units, and how far its handle leans from upright, in radians, west negative.</summary>
public readonly record struct MopPose(double X, double Y, double Turn);

/// <summary>What <see cref="CleanerErrand"/> adds to her walk at one moment.</summary>
/// <param name="Turned">How far she has turned round: 0 facing west, half a turn facing east.</param>
/// <param name="Lean">Her body's turn about the hips, in radians, the way she faces negative.</param>
/// <param name="Near">Her near arm, its two angles positive toward where she faces, as her legs' are.</param>
/// <param name="Open">How far the door is open, 0 to 1.</param>
public readonly record struct ErrandPose(
    (double X, double Y) Cart, double Wheel, double Turned, double Lean, LimbPose Near, LimbPose Far, MopPose Mop, double Open)
{
    /// <summary>
    /// The share of her drawing's width that shows, side on and from the front. Whichever is wider is drawn, so she is never
    /// less than seven tenths of herself: one drawing flipped over narrowed to nothing, and she blinked out as she turned.
    /// </summary>
    public (double Side, double Front) Widths => (Math.Cos(Turned), Math.Sin(Turned));

    public bool FromTheFront => Widths.Front > Math.Abs(Widths.Side);

    /// <summary>Which way an angle toward where she faces turns: 1 as she is drawn, walking west, and -1 once she has turned round.</summary>
    public int Way => Widths.Side < 0 ? -1 : 1;
}

/// <summary>
/// The cleaner at the stairwell door. The lead's words are that she wedged it open with her mop, and that is how Mara
/// proves she was alone, so the trip has to show it done: a walk that only ended at a shut door said the opposite.
/// </summary>
/// <remarks>
/// It is the story's key action, so it is laid out to be read: the mop stands head down in the cart and is lifted out by
/// its handle, one hand keeps it while the other opens the door, and both plant it, west of her and in front of the leaf.
/// A mop carried head up had to be swung over across her body, and nobody could say what she had done.
/// </remarks>
public static class CleanerErrand
{
    /// <summary>The foot of the mop from her hips while it stands in the cart, as <c>cleaner.json</c> hangs it, and its whole length.</summary>
    public const double MopX = -51, MopY = 27, MopLength = 51;

    /// <summary>Her arm's two bones, as the drawing has them.</summary>
    public const double UpperArm = 16.5, Forearm = 17.5;

    /// <summary>Her shoulder from her hips.</summary>
    private const double ShoulderX = 3, ShoulderY = -26;

    /// <summary>The cart's handle from the point on the floor under the hips of whoever pushes it, as <c>cleaner.json</c> hangs it.</summary>
    public const double HandleX = -19, HandleY = -51;

    private static readonly double Bend = double.DegreesToRadians(-30), InCart = double.DegreesToRadians(-5);

    /// <summary>How far ahead of her hips she carries the mop, how high its foot is then, and how high it is raised to clear the cart.</summary>
    private const double CarriedAhead = 14, CarriedY = 231, Raised = 12;

    /// <summary>Where the planted mop's head stands: east of the leaf's edge, and on the floor.</summary>
    private const double HeadEast = 18, HeadY = 243;

    /// <summary>How long a turn on her heel takes, in permille of the work. It is done standing, and is over before she walks.</summary>
    private const double TurnTakes = 12;

    /// <summary>How long a hand takes to go from one thing to the next, in permille of the work.</summary>
    private const double HandTakes = 10;

    public static ErrandPose At(IReadOnlyList<WalkLeg> walk, DoorErrand errand, double permille)
    {
        ArgumentNullException.ThrowIfNull(walk);
        ArgumentNullException.ThrowIfNull(errand);
        var her = Her(walk, permille);
        var parked = Her(walk, errand.LetsGo);
        var cart = permille < errand.LetsGo || permille >= errand.TakesHold ? her : parked;
        var wheel = permille < errand.LetsGo ? her.Wheel : parked.Wheel + (Math.Abs(cart.X - parked.X) / CleanerGait.WheelRadius);

        var open = Ease(permille, errand.Opens, errand.Opened);
        var mop = Mop((cart.X, cart.Y), her, errand, permille);
        var bend = Ease(permille, errand.Plants + 4, errand.Planted) - Ease(permille, errand.Planted + 10, errand.Planted + 18);
        var lean = (Bend * bend) + her.Sway;
        return new ErrandPose(
            (cart.X, cart.Y), wheel, Turned(walk, permille), lean,
            Near(her, lean, (cart.X, cart.Y), mop, errand, permille), Far(her, lean, (cart.X, cart.Y), mop, errand, open, permille), mop, open);
    }

    /// <summary>A hand of hers in scene units as she faces west, worked out from the pose alone, so a test measures the hand that is drawn.</summary>
    public static (double X, double Y) Hand(WalkPose her, ErrandPose pose, LimbPose arm)
    {
        var (x, y) = Shoulder(her, pose.Lean);
        return (x - (UpperArm * Math.Sin(arm.Upper)) - (Forearm * Math.Sin(arm.Lower)), y + (UpperArm * Math.Cos(arm.Upper)) + (Forearm * Math.Cos(arm.Lower)));
    }

    /// <summary>
    /// Her limbs' own turns, by the part ids of <c>cleaner.json</c>, for <see cref="RigPose.Place"/> with her body turned by
    /// <see cref="ErrandPose.Way"/> times <see cref="ErrandPose.Lean"/>. Her legs stay under her when she bends, though they
    /// hang from what bends. Here and not in the stage, so a test can hold the drawn hand to <see cref="Hand"/>.
    /// </summary>
    public static IReadOnlyDictionary<string, double> Angles(WalkPose her, ErrandPose pose)
    {
        var angles = new Dictionary<string, double>();
        Limb("near_upper", "near_lower", her.Near);
        Limb("far_upper", "far_lower", her.Far);
        Limb("near_arm", "near_forearm", pose.Near);
        Limb("far_arm", "far_forearm", pose.Far);
        return angles;

        void Limb(string upper, string lower, LimbPose limb)
        {
            angles[upper] = pose.Way * (limb.Upper - pose.Lean);
            angles[lower] = pose.Way * (limb.Lower - limb.Upper);
        }
    }

    /// <summary>A point of the mop, 0 at its foot and 1 at the end of its handle.</summary>
    public static (double X, double Y) Along(MopPose mop, double share) =>
        (mop.X + (MopLength * share * Math.Sin(mop.Turn)), mop.Y - (MopLength * share * Math.Cos(mop.Turn)));

    /// <summary>Where along x the viewfinder holds her: between her and her cart, so both are in it while she is away from it.</summary>
    /// <remarks>
    /// It goes no further west than the frame that stands on the stairwell door. She goes on past the jamb behind the wall,
    /// and a frame that went with her filmed blank wall and swung back to the door once she had gone.
    /// </remarks>
    public static double Middle(IReadOnlyList<WalkLeg> walk, DoorErrand errand, double permille) =>
        Math.Max(
            (Her(walk, permille).X + At(walk, errand, permille).Cart.X) / 2,
            errand.Middle - CovertActors.DoorReach + CovertActors.AheadOfHer);

    private static WalkPose Her(IReadOnlyList<WalkLeg> walk, double permille) =>
        CleanerGait.At(walk, Math.Clamp(permille, walk[0].Start, walk[^1].End - 0.001))!.Value;

    private static (double X, double Y) Shoulder(WalkPose her, double lean)
    {
        var (sin, cos) = Math.SinCos(lean);
        return (her.X + (ShoulderX * cos) - (ShoulderY * sin), her.Y - her.Hip + (ShoulderX * sin) + (ShoulderY * cos));
    }

    /// <summary>The mop: in the cart, then upright in her hand, then its head on the floor and its handle against the leaf's edge, where it stays.</summary>
    private static MopPose Mop((double X, double Y) cart, WalkPose her, DoorErrand errand, double permille)
    {
        var lifted = Ease(permille, errand.Lifts, errand.Lifted);
        var planted = Ease(permille, errand.Plants, errand.Planted);
        var edge = DoorLeaf.At(errand.Hinge, 1, 1, DoorLeaf.Toward, DoorLeaf.Width, 0).X;
        var x = double.Lerp(double.Lerp(cart.X + MopX, her.X - CarriedAhead, lifted), edge + HeadEast, planted);
        var y = double.Lerp(double.Lerp(cart.Y - CleanerGait.HipHeight + MopY, CarriedY, lifted), HeadY, planted) - (Raised * Math.Sin(Math.PI * lifted));
        return new MopPose(x, y, double.Lerp(InCart * (1 - lifted), -Math.Asin(HeadEast / MopLength), planted));
    }

    /// <summary>The near hand: on the cart, then on the mop from the cart to the floor, then on the cart again.</summary>
    private static LimbPose Near(WalkPose her, double lean, (double X, double Y) cart, MopPose mop, DoorErrand errand, double permille)
    {
        // Straight from the cart's handle to the mop's as she goes by, and not by way of her side: there is no time for both.
        var taken = Ease(permille, errand.LetsGo - 2, errand.Lifts);
        var mopped = taken - Ease(permille, errand.Planted + 10, errand.Planted + 10 + HandTakes);
        var carted = 1 - taken + Ease(permille, errand.TakesHold - 6, errand.TakesHold);
        var grip = Along(mop, double.Lerp(0.68, 0.86, Ease(permille, errand.Plants, errand.Planted)));
        return Reach(her, lean, 1, (grip, mopped), (Handle(cart), carted));
    }

    /// <summary>The far hand: on the cart, on the door's handle until it swings out of reach, on the mop beside the other as she plants it, and on the cart again.</summary>
    private static LimbPose Far(
        WalkPose her, double lean, (double X, double Y) cart, MopPose mop, DoorErrand errand, double open, double permille)
    {
        var opening = Ease(permille, errand.Opens - HandTakes, errand.Opens) - Ease(permille, errand.Opened - 18, errand.Opened);
        var mopped = Ease(permille, errand.Plants, errand.Plants + HandTakes) - Ease(permille, errand.Planted + 10, errand.Planted + 10 + HandTakes);
        var handle = DoorLeaf.At(errand.Hinge, 1, open, DoorLeaf.Toward, DoorLeaf.HandleAcross, DoorLeaf.HandleUp);
        return Reach(her, lean, -1, (handle, opening), (Along(mop, 0.72), mopped), (Handle(cart), OnCart(errand, permille)));
    }

    private static (double X, double Y) Handle((double X, double Y) cart) => (cart.X + HandleX, cart.Y + HandleY);

    private static double OnCart(DoorErrand errand, double permille) =>
        1 - Ease(permille, errand.LetsGo - 2, errand.LetsGo + 10) + Ease(permille, errand.TakesHold - 6, errand.TakesHold);

    /// <summary>
    /// An arm whose hand is on what it holds, and hangs and swings against her legs for as much as it holds nothing.
    /// The hand's place is blended and not the angles, so it goes straight from one thing to the next.
    /// </summary>
    private static LimbPose Reach(WalkPose her, double lean, int side, params ((double X, double Y) At, double Share)[] holds)
    {
        var (x, y) = Shoulder(her, lean);
        var free = Math.Clamp(1 - holds.Sum(h => h.Share), 0, 1);
        var ahead = (4 + (side * 9 * her.Swing)) * free;
        var down = 32 * free;
        foreach (var (at, share) in holds)
        {
            ahead += (x - at.X) * share;
            down += (at.Y - y) * share;
        }

        return CleanerGait.Bent(ahead, down, UpperArm, Forearm, -1);
    }

    private static double Turned(IReadOnlyList<WalkLeg> walk, double permille)
    {
        var turned = 0d;
        foreach (var leg in walk.Where(l => l.To.X > l.From.X))
        {
            turned += Ease(permille, leg.Start - TurnTakes, leg.Start) - Ease(permille, leg.End, leg.End + TurnTakes);
        }

        return Math.PI * turned;
    }

    private static double Ease(double permille, double from, double to) => HoverFlight.Ease((permille - from) / (to - from));
}
