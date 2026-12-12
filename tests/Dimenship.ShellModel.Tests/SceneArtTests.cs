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
        Assert.That(Scene("shallow_rift").Canvas, Is.EqualTo((1200, 720)));
        Assert.That(Scene("native_archive").Canvas, Is.EqualTo((1200, 720)));
    }

    [Test]
    public void EveryPlaceATimelineNames_IsPlacedInItsScene()
    {
        var archive = new StratumId("native_archive");
        var cases = new (string Scene, string Trip, MissionTimeline Timeline)[]
        {
            ("shallow_rift", "rift", DemoTimelines.Rift()),
            ("native_archive", "preset", DemoTimelines.For(archive, ArchiveRetrieval.Preset)!),
            ("native_archive", "fix", DemoTimelines.For(archive, DemoPlaythrough.AuthoredFix)!),
        };

        foreach (var (scene, trip, timeline) in cases)
        {
            var places = Scene(scene).Places;
            var named = timeline.Bot.Concat(timeline.Patrol)
                .SelectMany(e => new[] { e.From, e.To })
                .Append("approach")
                .Append("landing")
                .Distinct();

            foreach (var place in named)
            {
                Assert.That(places.ContainsKey(place), Is.True, $"{trip}: {scene} does not place '{place}'");
            }
        }
    }
}
