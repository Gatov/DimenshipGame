using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class RigSerializerTests
{
    private const string Valid = """
        { "notes": "n", "rig": "r", "scalePermille": 500,
          "pieces": [
            { "id": "body", "artwork": "b.svg", "canvas": { "width": 100, "height": 40 }, "pivot": { "x": 50, "y": 20 } },
            { "id": "limb", "artwork": "l.svg", "canvas": { "width": 10, "height": 30 }, "pivot": { "x": 5, "y": 5 } } ],
          "parts": [
            { "id": "far", "piece": "limb", "parent": "trunk", "at": { "x": 70, "y": 20 }, "folded": { "x": 50, "y": 20 } },
            { "id": "trunk", "piece": "body" },
            { "id": "foot", "piece": "limb", "parent": "far", "at": { "x": 5, "y": 25 } } ] }
        """;

    private static string GlyphFolder => Path.Combine(AppContext.BaseDirectory, "assets", "missions", "glyphs");

    /// <summary>The artwork every shipped rig's file names.</summary>
    internal static IEnumerable<string> ShippedPieces() =>
        Directory.GetFiles(GlyphFolder, "*.json").SelectMany(file => RigSerializer.Load(File.ReadAllText(file)).Art?.Pieces ?? Array.Empty<RigPiece>())
            .Select(piece => piece.Artwork);

    internal static RigArt Shipped(string rig)
    {
        var result = RigSerializer.Load(File.ReadAllText(Path.Combine(GlyphFolder, rig + ".json")));
        Assert.That(result.Warnings, Is.Empty);
        return result.Art!;
    }

    [Test]
    public void AGoodRig_Loads()
    {
        var result = RigSerializer.Load(Valid);
        Assert.That(result.Warnings, Is.Empty);
        Assert.That(result.Art!.Root.Id, Is.EqualTo("trunk"));
        Assert.That(result.Art.Parts.Select(p => p.Id), Is.EqualTo(new[] { "far", "trunk", "foot" }), "drawing order, not parent order");
    }

    [TestCase("\"notes\": \"n\"", "\"nots\": \"n\"", "not valid")]
    [TestCase("\"scalePermille\": 500", "\"scalePermille\": 0", "scalePermille")]
    [TestCase("\"piece\": \"body\"", "\"piece\": \"torso\"", "trunk")]
    [TestCase("\"parent\": \"trunk\"", "\"parent\": \"tronk\"", "far")]
    [TestCase("\"parent\": \"trunk\"", "\"parent\": \"foot\"", "itself")]
    [TestCase("\"id\": \"foot\"", "\"id\": \"far\"", "far")]
    [TestCase("\"pivot\": { \"x\": 50, \"y\": 20 }", "\"pivot\": { \"x\": 150, \"y\": 20 }", "body")]
    [TestCase("\"at\": { \"x\": 70, \"y\": 20 }", "\"at\": { \"x\": 170, \"y\": 20 }", "far")]
    [TestCase("\"id\": \"foot\", \"piece\": \"limb\", \"parent\": \"far\", \"at\"", "\"id\": \"foot\", \"piece\": \"limb\", \"at\"", "exactly one")]
    public void OneBrokenThing_YieldsNoRig_AndIsNamed(string was, string now, string named)
    {
        Assert.That(Valid, Does.Contain(was), "the case breaks what is there");
        var result = RigSerializer.Load(Valid.Replace(was, now));
        Assert.That(result.Art, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains(named));
    }

    private static PlacedPart Far(double angle, double heading, double fold = 0) =>
        RigPose.Place(RigSerializer.Load(Valid).Art!, (100, 100), angle, heading, folds: new Dictionary<string, double> { ["far"] = fold })
            .Single(p => p.Part.Id == "far");

    [Test]
    public void AChild_FollowsItsParentsTurn()
    {
        var far = Far(Math.PI / 2, 1);
        Assert.That((far.X, far.Y), Is.EqualTo((100d, 110d)).Within(0.001));
    }

    [Test]
    public void ARigTurnedRound_MirrorsItsJoints() => Assert.That(Far(0, -1).X, Is.EqualTo(90).Within(0.001));

    [Test]
    public void AFoldedPart_GoesToItsFoldedJoint() => Assert.That(Far(0, 1, fold: 1).X, Is.EqualTo(100).Within(0.001));

    [TestCase("evidence_bot", "dome", "cone", "thruster_fore", "thruster_aft", "fin", "antenna", "clamp_fore", "clamp_aft")]
    [TestCase("cleaner", "body", "near_arm", "near_forearm", "far_arm", "far_forearm", "front", "near_upper", "near_lower", "far_upper", "far_lower", "cart", "mop", "wheel_fore", "wheel_aft")]
    public void EveryShippedRig_NamesThePartsTheStagePoses_AndItsArtIsThere(string rig, params string[] parts)
    {
        var art = Shipped(rig);
        Assert.That(art.Rig, Is.EqualTo(rig));
        Assert.That(art.Parts.Select(p => p.Id), Is.EquivalentTo(parts));

        foreach (var piece in art.Pieces)
        {
            var svg = File.ReadAllText(Path.Combine(GlyphFolder, piece.Artwork));
            Assert.That(SvgSource.IsWellFormed(svg), Is.True, piece.Artwork);
            var root = System.Xml.Linq.XDocument.Parse(svg).Root!;
            Assert.That(root.Attribute("viewBox")?.Value, Is.EqualTo($"0 0 {piece.Canvas.Width} {piece.Canvas.Height}"), piece.Artwork);
            var paints = root.DescendantsAndSelf().SelectMany(e => new[] { e.Attribute("fill")?.Value, e.Attribute("stroke")?.Value }).OfType<string>();
            Assert.That(paints, Is.All.AnyOf("none", "#ffffff"), $"{piece.Artwork}: the stage colours it");
        }
    }

    /// <summary>The disguise is one shape or it is nothing: the bot's body is a light's outline at the rig's own scale.</summary>
    [Test]
    public void TheBotsBody_IsTheSizeAndShapeOfALight()
    {
        var art = Shipped("evidence_bot");
        var dome = art.PieceOf(art.Root);
        Assert.That(dome.Artwork, Is.EqualTo("evidence_dome.svg"));
        Assert.That(File.ReadAllText(Path.Combine(GlyphFolder, dome.Artwork)), Does.Contain("M8 8 L200 8 C200 44 154 64 104 64 C54 64 8 44 8 8 Z"));

        double Scene(int units) => units * art.ScalePermille / 1000d;
        Assert.That((Scene(200 - 8), Scene(64 - 8)), Is.EqualTo(((double)DomeShape.Width, (double)DomeShape.Depth)));
        Assert.That(dome.Pivot, Is.EqualTo((104, 36)), "it turns about its middle");
        Assert.That(DomeShape.Path(24, 0), Is.EqualTo("M0 0 L48 0 C48 9 36.5 14 24 14 C11.5 14 0 9 0 0 Z"));

        var outline = DomeShape.Points();
        Assert.That((outline.Max(p => p.X), outline.Min(p => p.Y), outline.Max(p => p.Y)), Is.EqualTo((24f, -7f, 7f)));
    }

    [Test]
    public void OnceItsKitIsFolded_NothingOfTheBotStandsOutsideItsDome()
    {
        var art = Shipped("evidence_bot");
        foreach (var part in art.Parts.Where(p => p.Folded is not null))
        {
            var (x, y) = part.Folded!.Value;
            Assert.That(x, Is.InRange(8, 200), part.Id);
            Assert.That(y, Is.InRange(8, 64), part.Id);
        }
    }

    [Test]
    public void TheCleanersLegs_AreAsLongAsTheOnesSheWalksOn()
    {
        var art = Shipped("cleaner");
        double Joint(string child) => art.Parts.Single(p => p.Id == child).At.Y - art.PieceOf(art.Parts.Single(p => p.Id == "near_upper")).Pivot.Y;
        Assert.That(Joint("near_lower") * art.ScalePermille / 1000d, Is.EqualTo(CleanerGait.UpperLeg));

        double Elbow() => art.Parts.Single(p => p.Id == "near_forearm").At.Y - art.PieceOf(art.Parts.Single(p => p.Id == "near_arm")).Pivot.Y;
        Assert.That(Elbow() * art.ScalePermille / 1000d, Is.EqualTo(CleanerErrand.UpperArm), "and her arm as the one she reaches with");

        var cart = art.Parts.Single(p => p.Id == "cart");
        var wheel = art.Parts.Single(p => p.Id == "wheel_fore");
        var mop = RigPose.Place(art, (0, 0), 0, 1).Single(p => p.Part.Id == "mop");
        Assert.That((mop.X, mop.Y), Is.EqualTo((CleanerErrand.MopX, CleanerErrand.MopY)), "the mop leaves the cart from where it stands in it");
        var axle = (cart.At.Y - art.PieceOf(art.Root).Pivot.Y + wheel.At.Y - art.PieceOf(cart).Pivot.Y) * art.ScalePermille / 1000d;
        Assert.That(axle + CleanerGait.WheelRadius, Is.EqualTo(CleanerGait.HipHeight).Within(0.6), "the cart stands on her floor");
        var hung = RigPose.Place(art, (0, 0), 0, 1).Single(p => p.Part.Id == "cart");
        Assert.That((hung.X, hung.Y), Is.EqualTo((CleanerErrand.HandleX, CleanerErrand.HandleY + CleanerGait.HipHeight)), "and she reaches for its handle where it is");
    }

    /// <summary>The trip's tests measure <see cref="CleanerErrand.Hand"/>, so it has to be the hand the rig draws.</summary>
    [Test]
    public void TheCleanersDrawnHand_IsTheOneTheTestsMeasure()
    {
        var art = Shipped("cleaner");
        var her = new WalkPose(500, 240, new LimbPose(0.3, 0.1), new LimbPose(-0.2, -0.4), 0, 40, 0, 0);
        var pose = new ErrandPose((500, 240), 0, 0, -0.35, new LimbPose(0.9, 1.4), new LimbPose(0.2, 0.7), default, 0);
        var placed = RigPose.Place(art, (her.X, her.Y - her.Hip), pose.Way * pose.Lean, 1, CleanerErrand.Angles(her, pose));
        foreach (var (part, arm) in new[] { ("near_forearm", pose.Near), ("far_forearm", pose.Far) })
        {
            var drawn = placed.Single(p => p.Part.Id == part);
            var (sin, cos) = Math.SinCos(drawn.Angle);
            var hand = CleanerErrand.Hand(her, pose, arm);
            Assert.That(drawn.X - (CleanerErrand.Forearm * sin), Is.EqualTo(hand.X).Within(0.001), part);
            Assert.That(drawn.Y + (CleanerErrand.Forearm * cos), Is.EqualTo(hand.Y).Within(0.001), part);
        }
    }
}
