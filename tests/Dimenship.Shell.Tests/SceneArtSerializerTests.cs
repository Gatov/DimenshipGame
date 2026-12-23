using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class SceneArtSerializerTests
{
    /// <summary>
    /// A minimal valid sidecar. Every test but the first copies it and breaks exactly one thing,
    /// so a failure is about the rule under test and not about the fixture.
    /// </summary>
    private const string Valid = """
        {
          "notes": "fixture",
          "scene": "test_scene",
          "artwork": "test_scene.svg",
          "canvas": { "width": 1200, "height": 720 },
          "places": {
            "landing": { "x": 240, "y": 380 },
            "seam": { "x": 900, "y": 300 }
          }
        }
        """;

    [Test]
    public void AGoodSidecar_LoadsEveryPlace()
    {
        var result = SceneArtSerializer.Load(Valid);

        Assert.That(result.Warnings, Is.Empty);
        Assert.That(result.Art, Is.Not.Null);
        Assert.That(result.Art!.Scene, Is.EqualTo("test_scene"));
        Assert.That(result.Art.Artwork, Is.EqualTo("test_scene.svg"));
        Assert.That(result.Art.Canvas, Is.EqualTo((1200, 720)));
        Assert.That(result.Art.Places, Is.EquivalentTo(new Dictionary<string, (int X, int Y)>
        {
            ["landing"] = (240, 380),
            ["seam"] = (900, 300),
        }));
    }

    [TestCase("\"scene\": \"test_scene\",", "scene")]
    [TestCase("\"artwork\": \"test_scene.svg\",", "artwork")]
    [TestCase("\"canvas\": { \"width\": 1200, \"height\": 720 },", "canvas")]
    [TestCase("\"x\": 900, ", "x")]
    public void AMissingField_IsWarned_AndThereIsNoArt(string removed, string named)
    {
        var result = SceneArtSerializer.Load(Valid.Replace(removed, string.Empty));

        Assert.That(result.Art, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains(named));
    }

    [Test]
    public void AnUnknownField_IsRefused()
    {
        var result = SceneArtSerializer.Load(Valid.Replace("\"x\": 240,", "\"x\": 240, \"z\": 0,"));

        Assert.That(result.Art, Is.Null);
        Assert.That(result.Warnings, Has.Count.EqualTo(1));
        Assert.That(result.Warnings[0], Does.StartWith("placement file is not valid"));
    }

    [Test]
    public void AFractionalCoordinate_IsRefused()
    {
        var result = SceneArtSerializer.Load(Valid.Replace("\"x\": 900", "\"x\": 900.5"));

        Assert.That(result.Art, Is.Null);
        Assert.That(result.Warnings, Has.Count.EqualTo(1));
        Assert.That(result.Warnings[0], Does.StartWith("placement file is not valid"));
    }

    [TestCase("\"x\": 900", "\"x\": 1201")]
    [TestCase("\"y\": 300", "\"y\": -1")]
    public void APlaceOutsideTheCanvas_IsWarned(string from, string to)
    {
        var result = SceneArtSerializer.Load(Valid.Replace(from, to));

        Assert.That(result.Art, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains("'seam'").And.Contains("outside the 1200x720 canvas"));
    }

    [Test]
    public void APlaceIdThatCouldNotBeAContentId_IsWarned()
    {
        var result = SceneArtSerializer.Load(Valid.Replace("\"seam\"", "\"Seam\""));

        Assert.That(result.Art, Is.Null);
        Assert.That(result.Warnings, Is.EqualTo(new[] { "place id 'Seam' is not a valid id" }));
    }

    [Test]
    public void ASceneWithoutALanding_IsWarned()
    {
        var result = SceneArtSerializer.Load(Valid.Replace("\"landing\"", "\"elsewhere\""));

        Assert.That(result.Art, Is.Null);
        Assert.That(result.Warnings, Is.EqualTo(new[] { "scene places no landing" }));
    }

    [Test]
    public void ASceneNeedsNoApproach_BecauseTheCraftShiftsInAtItsStation()
    {
        var result = SceneArtSerializer.Load(Valid);

        Assert.That(result.Warnings, Is.Empty);
        Assert.That(result.Art!.Places.ContainsKey("approach"), Is.False);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void AnEmptyFile_IsWarned_AndThereIsNoArt(string? json)
    {
        var result = SceneArtSerializer.Load(json);

        Assert.That(result.Art, Is.Null);
        Assert.That(result.Warnings, Is.EqualTo(new[] { "placement file is empty" }));
    }

    [Test]
    public void Lerp_IsTheEndsAtZeroAndAThousand_AndClampsBeyond()
    {
        var from = (100, 700);
        var to = (300, 100);

        Assert.That(ScenePoint.Lerp(from, to, 0), Is.EqualTo(from));
        Assert.That(ScenePoint.Lerp(from, to, 1000), Is.EqualTo(to));
        Assert.That(ScenePoint.Lerp(from, to, 500), Is.EqualTo((200, 400)));
        Assert.That(ScenePoint.Lerp(from, to, -250), Is.EqualTo(from));
        Assert.That(ScenePoint.Lerp(from, to, 1750), Is.EqualTo(to));
    }

    /// <summary>The fixture with a window height and two rocks, one on the seam and one on the landing.</summary>
    private static string WithRocks(string rocks = """
        [ { "place": "seam", "shape": "pebble_1", "size": 18 }, { "place": "landing", "shape": "pebble_2", "size": 9 } ]
        """, string viewHeight = "480") =>
        Valid.Replace("\"places\": {", $"\"viewHeight\": {viewHeight}, \"rocks\": {rocks}, \"places\": {{");

    [Test]
    public void AViewHeightAndRocks_AreRead_InTheFilesOrder()
    {
        var result = SceneArtSerializer.Load(WithRocks());

        Assert.That(result.Warnings, Is.Empty);
        Assert.That(result.Art!.ViewHeight, Is.EqualTo(480));
        Assert.That(result.Art.Rocks, Is.EqualTo(new[] { new SceneRock("seam", "pebble_1", 18), new SceneRock("landing", "pebble_2", 9) }));
        Assert.That(result.Art.Rocks[0].Radius, Is.EqualTo(9));
    }

    [Test]
    public void ASidecarWithNeither_HasTheWholeHeight_AndNoRocks()
    {
        var art = SceneArtSerializer.Load(Valid).Art!;

        Assert.That(art.ViewHeight, Is.Null);
        Assert.That(art.Rocks, Is.Empty);
    }

    [TestCase("0")]
    [TestCase("721")]
    public void AViewHeightOutsideTheCanvas_IsWarned(string height)
    {
        var result = SceneArtSerializer.Load(WithRocks(viewHeight: height));

        Assert.That(result.Art, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains("viewHeight"));
    }

    private const string GoodLights = "\"lights\": { \"y\": 78, \"width\": 48, \"depth\": 14, \"at\": [400, 600] }";

    private static SceneArtLoadResult With(string field) => SceneArtSerializer.Load(Valid.Replace("\"places\": {", field + ", \"places\": {"));

    [Test]
    public void ACovertScenesFields_AreRead_AndAbsentTheyAreAStandingCraftAndNoLights()
    {
        var art = With("\"craft\": \"ghost\", \"focusY\": 160, " + GoodLights).Art!;
        Assert.That((art.Ghost, art.FocusY), Is.EqualTo((true, (int?)160)));
        Assert.That((art.Lights!.Y, art.Lights.Width, art.Lights.Depth), Is.EqualTo((78, 48, 14)));
        Assert.That(art.Lights.At, Is.EqualTo(new[] { 400, 600 }));

        var plain = SceneArtSerializer.Load(Valid).Art!;
        Assert.That((plain.Ghost, plain.FocusY, plain.Lights), Is.EqualTo((false, (int?)null, (SceneLights?)null)));
        Assert.That(With("\"craft\": \"standing\"").Art!.Ghost, Is.False);
    }

    [TestCase("\"craft\": \"gost\"", "craft")]
    [TestCase("\"focusY\": -1", "focusY")]
    [TestCase("\"focusY\": 100000", "focusY")]
    [TestCase("\"lights\": { \"y\": 78, \"width\": 48, \"at\": [400] }", "lights")]
    [TestCase("\"lights\": { \"y\": 78, \"width\": 48, \"depth\": 14, \"at\": [] }", "lights")]
    [TestCase("\"lights\": { \"y\": 78, \"width\": 48, \"depth\": 14, \"at\": [100000] }", "lights")]
    public void ABrokenCovertField_IsWarned(string field, string named)
    {
        var result = With(field);

        Assert.That(result.Art, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains(named));
    }

    [TestCase("""[ { "place": "nowhere", "shape": "pebble_1", "size": 18 } ]""", "does not place")]
    [TestCase("""[ { "place": "seam", "shape": "pebble_1", "size": 18 }, { "place": "seam", "shape": "pebble_2", "size": 9 } ]""", "already stands")]
    [TestCase("""[ { "place": "seam", "shape": "Pebble 1", "size": 18 } ]""", "no valid shape")]
    [TestCase("""[ { "place": "seam", "size": 18 } ]""", "no valid shape")]
    [TestCase("""[ { "place": "seam", "shape": "pebble_1", "size": 0 } ]""", "no positive size")]
    [TestCase("""[ null ]""", "is null")]
    public void ABadRock_IsWarned_AndThereIsNoArt(string rocks, string named)
    {
        var result = SceneArtSerializer.Load(WithRocks(rocks));

        Assert.That(result.Art, Is.Null);
        Assert.That(result.Warnings, Has.Some.Contains(named));
    }
}
