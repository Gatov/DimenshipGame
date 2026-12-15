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
    [TestCase("native_day_behind")]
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
        Assert.That(Scene("native_day_behind").Canvas, Is.EqualTo((1600, 300)));
    }

    [TestCase("shallow_rift")]
    [TestCase("native_day_behind")]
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
        var corridor = new StratumId("native_day_behind");
        var cases = new (string Scene, string Trip, MissionTimeline Timeline)[]
        {
            ("shallow_rift", "rift", DemoTimelines.Rift(WorkAt("shallow_rift"))),
            ("shallow_rift", "rift, two bots", DemoTimelines.Rift(WorkAt("shallow_rift", bots: 2))),
            ("native_day_behind", "preset", DemoTimelines.For(corridor, CorridorWatch.Preset, WorkAt("native_day_behind"))!),
            ("native_day_behind", "fix", DemoTimelines.For(corridor, DemoPlaythrough.AuthoredFix, WorkAt("native_day_behind"))!),
        };

        foreach (var (scene, trip, timeline) in cases)
        {
            var places = Scene(scene).Places;
            var named = timeline.Places.Append(SceneArtSerializer.Landing);

            foreach (var place in named)
            {
                Assert.That(places.ContainsKey(place), Is.True, $"{trip}: {scene} does not place '{place}'");
            }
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
    /// The corridor draws the drone's sight as far along the floor as the resolver lets it see: its
    /// <see cref="CorridorWatch.DroneSight"/> metres at the drawing's own scale, which is read from
    /// the corner and the drone's watch, 16 m apart. A zone drawn short would show the fixed trip's
    /// bot recording outside it while the first trip's is spotted outside it too.
    /// </summary>
    [Test]
    public void TheCorridorsPatrolSight_IsTheDronesSight_AtTheDrawingsScale()
    {
        var corridor = Scene("native_day_behind");
        var metres = CorridorWatch.DroneWatch - CorridorWatch.Places.Single(p => p.Id == CorridorWatch.Corner).Metres;
        var units = corridor.Places["patrol_watch"].X - corridor.Places[CorridorWatch.Corner].X;

        Assert.That(corridor.PatrolSight, Is.EqualTo(CorridorWatch.DroneSight * units / metres).Within(2));
        Assert.That(Scene("shallow_rift").PatrolSight, Is.Null, "the Rift has no patrol");
    }

    /// <summary>What a trip to <paramref name="site"/> does there, from the shipped dock's craft hold.</summary>
    private static SiteWork WorkAt(string site, int bots = 1) => SiteWork.Of(
        Vessel.Catalog.Stratum(new StratumId(site))!,
        Vessel.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!.CraftHold,
        bots);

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
    /// A straight leg from either dock to a stand-off crosses no rock but its own (Decision 3), worked
    /// or field: a miner flying through a rock reads as a scene with no depth. The second dock is held
    /// to every stand-off and not only the ones a two-bot Rift trip flies to, because a longer site
    /// would send its miner to the rest.
    /// </summary>
    [Test]
    public void NoLegFromADock_CrossesAnotherRock([Values("dock", "dock_2")] string from)
    {
        var rift = Scene("shallow_rift");
        var dock = rift.Places[from];

        for (var k = 1; k <= DemoTimelines.RiftRocks; k++)
        {
            var stand = rift.Places[$"stand_{k}"];
            foreach (var rock in rift.Rocks.Where(r => r.Place != $"rock_{k}"))
            {
                var centre = rift.Places[rock.Place];
                Assert.That(DistanceToSegment(centre, dock, stand), Is.GreaterThan(rock.Radius),
                    $"the leg from {from} to stand_{k} crosses {rock.Place}");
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

