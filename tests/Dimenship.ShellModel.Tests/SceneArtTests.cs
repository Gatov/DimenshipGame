using System.Xml.Linq;
using Dimenship.Core.Content;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The shipped scene sidecars against the timelines that walk them. A place a timeline names and
/// the scene does not place is a glyph with nowhere to stand, which the panel could only skip.
/// </summary>
public class SceneArtTests
{
    private static string SidecarOf(string scene) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "scenes", scene + ".json"));

    internal static SceneArt Scene(string scene) => SceneArtSerializer.Load(SidecarOf(scene)).Art!;

    [TestCase("shallow_rift")]
    [TestCase("native_day_behind")]
    [TestCase("ship_wreck")]
    [TestCase("lost_freighter")]
    public void EveryShippedScene_Loads_WithNoWarnings(string scene)
    {
        var result = SceneArtSerializer.Load(SidecarOf(scene));

        Assert.That(result.Warnings, Is.Empty);
        Assert.That(result.Art!.Scene, Is.EqualTo(scene));
        Assert.That(result.Art.Artwork, Is.EqualTo(scene + ".svg"));
    }

    [Test]
    public void EveryShippedScene_IsOnTheSharedCanvas_AndTheFreightersThreeWindowsHigh()
    {
        Assert.That(Scene("shallow_rift").Canvas, Is.EqualTo((1600, 300)));
        Assert.That(Scene("native_day_behind").Canvas, Is.EqualTo((1600, 300)));
        Assert.That(Scene("ship_wreck").Canvas, Is.EqualTo((1600, 300)));
        Assert.That((Scene("lost_freighter").Canvas, Scene("lost_freighter").ViewHeight), Is.EqualTo(((1600, 900), 300)));
    }

    [TestCase("shallow_rift")]
    [TestCase("native_day_behind")]
    [TestCase("ship_wreck")]
    [TestCase("lost_freighter")]
    public void EveryShippedScene_HasASidecarCanvasEqualToItsSvgViewBox(string scene)
    {
        // LaserArt fits the SVG's viewBox into the stage, while the actors are placed through the
        // sidecar's canvas; if the two differ, a place lands on a different point of the drawing
        // than the one the sidecar names, and the bot walks through the wall.
        var svg = SvgStrokes.Parse(File.ReadAllText(
            Path.Combine(AppContext.BaseDirectory, "assets", "missions", "scenes", scene + ".svg")));

        Assert.That(svg.Warnings, Is.Empty);
        Assert.That(svg.Drawing!.Canvas, Is.EqualTo(Scene(scene).Canvas));
    }

    /// <summary>
    /// The specks a field shows are its cuts' dust and its backdrop's (<see cref="FieldBackdrop"/>). Drawn into the artwork as
    /// well, they read as dust no miner cut, and one beside a rock's weight as a digit of it.
    /// </summary>
    [Test]
    public void TheRiftsArtwork_DrawsNoSpecks()
    {
        // The elements and not the parsed strokes, in which a dash of the station's ring is as short as a speck. The ring's
        // own ticks are as short as well, and are known by where they stand.
        var landing = Scene("shallow_rift").Places["landing"];
        var marks = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "assets", "missions", "scenes", "shallow_rift.svg"))
            .Descendants()
            .Where(e => e.Attribute("stroke-dasharray") is null)
            .SelectMany(MarksOf);

        Assert.That(marks.Where(m => m.Size < 10 && Math.Abs(m.X - landing.X) + Math.Abs(m.Y - landing.Y) > 100), Is.Empty);
    }

    /// <summary>Each circle and each separate line of a path: where it begins (a circle, its centre) and how large it is.</summary>
    private static IEnumerable<(double X, double Y, double Size)> MarksOf(XElement element)
    {
        if (element.Name.LocalName == "circle")
        {
            yield return ((double)element.Attribute("cx")!, (double)element.Attribute("cy")!, 2 * (double)element.Attribute("r")!);
        }

        foreach (var line in ((string?)element.Attribute("d") ?? "").Split('M', StringSplitOptions.RemoveEmptyEntries))
        {
            var numbers = line.Split(new[] { ' ', 'L', 'Z' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(n => double.Parse(n, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            var (across, down) = (numbers.Where((_, i) => i % 2 == 0).ToList(), numbers.Where((_, i) => i % 2 == 1).ToList());
            yield return (across[0], down[0], Math.Max(across.Max() - across.Min(), down.Max() - down.Min()));
        }
    }

    /// <summary>
    /// The background is shown before the craft arrives and the rocks are not, though both come of one seed, so where a star
    /// or a mote is must say nothing of where a rock is: drawn from the seed as the field is, they would share its first numbers.
    /// </summary>
    [Test]
    public void NoStarOrMote_StandsWhereOneOfTheFieldsOwnDraws_WouldPutIt()
    {
        for (ulong seed = 1; seed <= 20; seed++)
        {
            var field = new SeededSequence(seed);
            var drawn = Enumerable.Range(0, 100).Select(_ => field.Next() / (double)ulong.MaxValue).Order().ToArray();
            var backdrop = FieldBackdrop.Of(seed);
            var places = backdrop.Stars.SelectMany(s => new[] { s.X, s.Y })
                .Concat(backdrop.Dust.SelectMany(d => d.Motes).SelectMany(m => new[] { m.X, m.Y }));

            Assert.That(places.Where(place => drawn.Any(d => Math.Abs(d - place) < 1e-7)), Is.Empty, $"seed {seed}");
        }
    }

    [Test]
    public void EveryPlaceATimelineNames_IsPlaced_ByItsSceneOrItself()
    {
        var cases = new (string Scene, string Trip, MissionTimeline Timeline)[]
        {
            ("shallow_rift", "rift", SiteTimelines.Rift(Runs.Of(1))),
            ("shallow_rift", "rift, two bots", SiteTimelines.Rift(Runs.Of(2))),
            ("native_day_behind", "evidence", SiteTimelines.DayBehind),
        };

        foreach (var (scene, trip, timeline) in cases)
        {
            Assert.That(timeline.MissingFrom(Scene(scene).Places), Is.Empty, $"{trip}: neither it nor {scene} places them");
        }
    }

    /// <summary>
    /// The second miner leaves from the same side of the craft as the first, its open starboard
    /// cradle: on <c>dock</c>'s side of the station (<c>landing</c>), so no flight out crosses the
    /// hull, and at least a miner's side (<see cref="MissionGlyphs.MinerSide"/>) above or below
    /// <c>dock</c>, so the two docked miners stand apart. A second dock mirrored to port was
    /// rejected, because every leg from there to a stand-off crossed the craft.
    /// </summary>
    [Test]
    public void TheRiftScene_PlacesASecondDock()
    {
        var places = Scene("shallow_rift").Places;

        Assert.That(places.ContainsKey("dock_2"), Is.True);
        var (landing, dock, dock2) = (places["landing"], places["dock"], places["dock_2"]);
        Assert.That(Math.Sign(dock2.X - landing.X), Is.EqualTo(Math.Sign(dock.X - landing.X)).And.Not.Zero,
            "on the first dock's side of the craft");
        Assert.That(Math.Abs(dock2.Y - dock.Y), Is.GreaterThanOrEqualTo(MissionGlyphs.MinerSide), "a miner's side from the first dock");
    }

    /// <summary>
    /// The rocks are counted from dock 1 and drawn beside a craft the sidecar places: moved in the sidecar alone, the docks
    /// would leave every miner setting out from where the craft is not.
    /// </summary>
    [Test]
    public void TheRiftsDocks_AreWhereItsFieldIsCountedFrom()
    {
        var sidecar = Scene("shallow_rift").Places;
        var trip = SiteTimelines.Rift(Runs.Of(2)).Placed!;

        Assert.That(sidecar["dock"], Is.EqualTo(trip["dock"]));
        Assert.That(sidecar["dock_2"], Is.EqualTo(trip["dock_2"]));
        Assert.That(sidecar.Keys, Is.EquivalentTo(new[] { "landing", "dock", "dock_2" }), "a rock's place is its trip's");
    }

    /// <summary>Every field the rules can grow is inside the drawing, whatever its seed.</summary>
    [Test]
    public void TheRiftsField_IsInsideItsScene()
    {
        var field = Runs.Rift.Field!;
        var (width, height) = Scene("shallow_rift").Canvas;
        var most = RockLook.Radius(field.Sizes[^1]);

        for (ulong seed = 1; seed <= 50; seed++)
        {
            foreach (var (place, (x, y)) in SiteTimelines.Rift(Runs.Of(1, seed: seed)).Placed!.Where(p => p.Key.StartsWith("rock_")))
            {
                Assert.That(x, Is.InRange(230 + 60, width - most), $"seed {seed} {place}");
                Assert.That(y, Is.InRange(most, height - most), $"seed {seed} {place}");
            }
        }
    }

    /// <summary>
    /// The craft leaves both bots starboard, as at the Rift, and the ring the drones watch is not reached by a bot that only stands at its dock.
    /// Where the ship stands is <c>FightStageTests</c>' to hold to the site's distance.
    /// </summary>
    [TestCase("ship_wreck")]
    [TestCase("lost_freighter")]
    public void AFightsDocks_AreClearOfTheCraft_AndOfTheRing(string site)
    {
        var places = Scene(site).Places;
        var swarm = Vessel.Catalog.Stratum(new StratumId(site))!.Field!.Swarm!;

        Assert.That(places.Keys, Is.EquivalentTo(new[] { "landing", "dock", "dock_2", "ship" }));
        var (rift, down) = (Scene("shallow_rift"), (Scene(site).Canvas.Height - Scene("shallow_rift").Canvas.Height) / 2);
        Assert.That(places["dock"], Is.EqualTo((rift.Places["dock"].X, rift.Places["dock"].Y + down)));
        Assert.That(places["dock_2"], Is.EqualTo((rift.Places["dock_2"].X, rift.Places["dock_2"].Y + down)));
        Assert.That(places["ship"].X - places["dock"].X, Is.GreaterThan(swarm.Ring / 1000));
    }

    /// <summary>
    /// The launch screen's two windows of a scene nobody is on (its thumbnail, and the flight plan's hexagon, which asks for the dock at a field):
    /// the wreck stands well to the left of the middle of its drawing, and a window about the middle, or about the dock, is one of nothing.
    /// </summary>
    [TestCase("ship_wreck", 64, 52)]
    [TestCase("ship_wreck", 240, 208)]
    [TestCase("lost_freighter", 64, 52)]
    [TestCase("lost_freighter", 240, 208)]
    public void AWindowOfAFightAtRest_IsAboutTheShip(string site, int width, int height)
    {
        var scene = Scene(site);
        var ship = PointOfInterest.Frame(scene.Canvas, scene.Places["ship"], (width, height), viewHeight: 300);

        Assert.That(scene.WindowAtRest((width, height)), Is.EqualTo(ship));
        Assert.That(scene.WindowAtRest((width, height), scene.Places["dock"]), Is.EqualTo(ship));
        Assert.That(ship.X + (ship.Width / 2), Is.EqualTo(scene.Places["ship"].X).Within(1), "clamped by neither end of the drawing");
    }

    /// <summary>A scene with no ship is seen where its viewer asks, and about its middle where the viewer asks for nothing.</summary>
    [TestCase("shallow_rift")]
    [TestCase("native_day_behind")]
    public void AWindowOfASceneWithNoShip_IsAboutWhereItsViewerAsks_ElseItsMiddle(string name)
    {
        var scene = Scene(name);

        Assert.That(scene.WindowAtRest((64, 52)), Is.EqualTo(PointOfInterest.Frame((1600, 300), (800, 150), (64, 52))));
        Assert.That(scene.WindowAtRest((64, 52), (230, 150)), Is.EqualTo(PointOfInterest.Frame((1600, 300), (230, 150), (64, 52))));
    }

    [TestCase("drone")]
    [TestCase("fighter")]
    [TestCase("hauler")]
    [TestCase("turret")]
    public void AFightsGlyphs_AreWellFormed_AndOnTheMinersCanvas(string glyph)
    {
        var svg = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "missions", "glyphs", glyph + ".svg"));

        Assert.That(SvgSource.IsWellFormed(svg), Is.True, "Godot crashes on SVG that is not");
        Assert.That(XDocument.Parse(svg).Root!.Attribute("viewBox")!.Value, Is.EqualTo($"0 0 {MissionGlyphs.MinerSide} {MissionGlyphs.MinerSide}"));
    }

    /// <summary>A pad's card draws its craft small, beside the hangar's bots and on their square, so the two are one size on the graph.</summary>
    [Test]
    public void TheCraftSeenSmall_IsWellFormed_AndOnTheSmallBotsCanvas()
    {
        var svg = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "missions", "glyphs", "craft_small.svg"));

        Assert.That(SvgSource.IsWellFormed(svg), Is.True, "Godot crashes on SVG that is not");
        Assert.That(MissionGlyphs.Side("craft_small"), Is.EqualTo(MissionGlyphs.MinerSide));
        Assert.That(XDocument.Parse(svg).Root!.Attribute("viewBox")!.Value, Is.EqualTo($"0 0 {MissionGlyphs.MinerSide} {MissionGlyphs.MinerSide}"));
    }

    /// <summary>A bot is drawn with the gun it has, by the fitting's id; one with no drawing falls back to a turret that is any gun's.</summary>
    [Test]
    public void EveryWeaponThatShips_HasADrawing()
    {
        var weapons = Vessel.Catalog.Fittings.Where(f => f.Tool?.Weapon is not null).ToList();
        Assert.That(weapons, Is.Not.Empty);
        foreach (var weapon in weapons)
        {
            Assert.That(File.Exists(Path.Combine(AppContext.BaseDirectory, "assets", "missions", "glyphs", $"{weapon.Id}.svg")), Is.True, weapon.Label);
        }
    }

    [Test]
    public void EveryPebbleARockMayBeDrawnAs_IsThere()
    {
        for (var index = 0; index < RockLook.ShapeCount; index++)
        {
            var file = Path.Combine(AppContext.BaseDirectory, "assets", "missions", "rocks", RockLook.Shape(index) + ".svg");
            Assert.That(File.Exists(file), Is.True, file);
        }
    }
}
