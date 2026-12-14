using Dimenship.Core.Content;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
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

    private static SceneArt Scene(string scene) => SceneArtSerializer.Load(SidecarOf(scene)).Art!;

    [TestCase("shallow_rift")]
    [TestCase("native_archive")]
    public void EveryShippedScene_Loads_WithNoWarnings(string scene)
    {
        var result = SceneArtSerializer.Load(SidecarOf(scene));

        Assert.That(result.Warnings, Is.Empty);
        Assert.That(result.Art!.Scene, Is.EqualTo(scene));
        Assert.That(result.Art.Artwork, Is.EqualTo(scene + ".svg"));
    }

    [Test]
    public void EveryShippedScene_IsOnTheSharedCanvas()
    {
        Assert.That(Scene("shallow_rift").Canvas, Is.EqualTo((1600, 300)));
        Assert.That(Scene("native_archive").Canvas, Is.EqualTo((1600, 300)));
    }

    [TestCase("shallow_rift")]
    [TestCase("native_archive")]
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

    [Test]
    public void EveryPlaceATimelineNames_IsPlacedInItsScene()
    {
        var archive = new StratumId("native_archive");
        var cases = new (string Scene, string Trip, MissionTimeline Timeline)[]
        {
            ("shallow_rift", "rift", DemoTimelines.Rift(WorkAt("shallow_rift"))),
            ("shallow_rift", "rift, two bots", DemoTimelines.Rift(WorkAt("shallow_rift", bots: 2))),
            ("native_archive", "preset", DemoTimelines.For(archive, ArchiveRetrieval.Preset, WorkAt("native_archive"))!),
            ("native_archive", "fix", DemoTimelines.For(archive, DemoPlaythrough.AuthoredFix, WorkAt("native_archive"))!),
        };

        foreach (var (scene, trip, timeline) in cases)
        {
            var places = Scene(scene).Places;
            var named = timeline.Places.Append(SceneArtSerializer.Approach).Append(SceneArtSerializer.Landing);

            foreach (var place in named)
            {
                Assert.That(places.ContainsKey(place), Is.True, $"{trip}: {scene} does not place '{place}'");
            }
        }
    }

    /// <summary>
    /// The second miner leaves from the same side of the craft as the first, its open starboard
    /// cradle: on <c>dock</c>'s side of the station (<c>landing</c>), so no flight out crosses the
    /// hull, and at least the miner's drawn height (46 of its 64-unit glyph) above or below
    /// <c>dock</c>, so the two docked miners stand apart. A second dock mirrored to port was
    /// rejected, because every leg from there to a stand-off crossed the craft.
    /// </summary>
    [Test]
    public void TheRiftScene_PlacesASecondDock()
    {
        const int MinerDrawnHeight = 46;
        var places = Scene("shallow_rift").Places;

        Assert.That(places.ContainsKey("dock_2"), Is.True);
        var (landing, dock, dock2) = (places["landing"], places["dock"], places["dock_2"]);
        Assert.That(Math.Sign(dock2.X - landing.X), Is.EqualTo(Math.Sign(dock.X - landing.X)).And.Not.Zero,
            "on the first dock's side of the craft");
        Assert.That(Math.Abs(dock2.Y - dock.Y), Is.GreaterThanOrEqualTo(MinerDrawnHeight), "a miner's height from the first dock");
    }

    /// <summary>What a trip to <paramref name="site"/> does there, from the shipped dock's craft hold.</summary>
    private static SiteWork WorkAt(string site, int bots = 1) => SiteWork.Of(
        Vessel.Catalog.Stratum(new StratumId(site))!,
        Vessel.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!.CraftHold,
        bots);
}
