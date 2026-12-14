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

    /// <summary>What a trip to <paramref name="site"/> does there, from the shipped dock's craft hold.</summary>
    private static SiteWork WorkAt(string site) => SiteWork.Of(
        Vessel.Catalog.Stratum(new StratumId(site))!,
        Vessel.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!.CraftHold);

    /// <summary>
    /// The Rift is worked one rock a sortie (rift mining animation spec, Decision 3): it must place a
    /// worked rock and a stand-off for every sortie a site may have, each a rock actor, so a rock can
    /// be collected away without a later sortie flying back to where it was.
    /// </summary>
    [Test]
    public void TheRift_PlacesAWorkedRock_ForEverySortieASiteMayHave()
    {
        var rift = Scene("shallow_rift");
        var actors = rift.Rocks.Select(r => r.Place).ToHashSet();

        Assert.That(DemoTimelines.RiftRocks, Is.EqualTo(SiteWork.MaxSorties));
        for (var k = 1; k <= DemoTimelines.RiftRocks; k++)
        {
            Assert.That(rift.Places.ContainsKey($"stand_{k}"), Is.True, $"stand_{k}");
            Assert.That(actors, Does.Contain($"rock_{k}"), $"rock_{k} is a rock actor");
        }
    }

    [Test]
    public void SortieK_WorksRockK()
    {
        var rift = DemoTimelines.Rift(WorkAt("shallow_rift"));
        var cuts = rift.Bot.Where(e => e.Kind == TimelineEventKind.Cut).Select(e => e.Face).ToList();

        Assert.That(cuts, Is.EqualTo(Enumerable.Range(1, cuts.Count).Select(k => $"rock_{k}")));
    }

    /// <summary>
    /// The Rift is framed 200 units tall, and the feed's strips cover about 20 units at the window's
    /// top and bottom, so the miner's work keeps between y 75 and y 225 (Decision 2).
    /// </summary>
    [Test]
    public void TheRiftsWork_KeepsClearOfTheFeedsStrips()
    {
        var rift = Scene("shallow_rift");

        Assert.That(rift.ViewHeight, Is.EqualTo(200));
        foreach (var (id, (_, y)) in rift.Places.Where(p => p.Key.StartsWith("rock_") || p.Key.StartsWith("stand_")))
        {
            Assert.That(y, Is.InRange(75, 225), id);
        }
    }

    /// <summary>
    /// A straight leg from the dock to a stand-off crosses no rock but its own (Decision 3), worked or
    /// field: a miner flying through a rock reads as a scene with no depth.
    /// </summary>
    [Test]
    public void NoLegFromTheDock_CrossesAnotherRock()
    {
        var rift = Scene("shallow_rift");
        var dock = rift.Places["dock"];

        for (var k = 1; k <= DemoTimelines.RiftRocks; k++)
        {
            var stand = rift.Places[$"stand_{k}"];
            foreach (var rock in rift.Rocks.Where(r => r.Place != $"rock_{k}"))
            {
                var centre = rift.Places[rock.Place];
                Assert.That(DistanceToSegment(centre, dock, stand), Is.GreaterThan(rock.Radius),
                    $"the leg to stand_{k} crosses {rock.Place}");
            }
        }
    }

    private static double DistanceToSegment((int X, int Y) p, (int X, int Y) a, (int X, int Y) b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        var t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / ((dx * dx) + (dy * dy)), 0d, 1d);
        var (x, y) = (a.X + (t * dx), a.Y + (t * dy));
        return Math.Sqrt(((p.X - x) * (p.X - x)) + ((p.Y - y) * (p.Y - y)));
    }
}

