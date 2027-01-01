using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The line art each beat names, against the files the game ships. A path that points at nothing
/// is a plate that draws an empty frame, and one the tracer refuses is a plate that draws a
/// fragment of its drawing, so each is held here rather than found on stage.
/// </summary>
public class DemoArtTests
{
    private static string[] AllArt() => PublisherDemo.Beats.SelectMany(b => b.Art).Distinct().ToArray();

    [Test]
    public void EveryBeatsArt_IsShippedLineArtThatTraces()
    {
        Assert.That(AllArt(), Is.Not.Empty);
        foreach (var path in AllArt())
        {
            var art = MountedArt.Read(path, part =>
            {
                var file = Path.Combine(AppContext.BaseDirectory, "assets", part);
                return File.Exists(file) ? File.ReadAllText(file) : null;
            });
            Assert.That(art.Problem, Is.Null, $"{path} is shipped under assets");

            var result = SvgStrokes.Parse(art.Svg!);
            Assert.That(result.Warnings, Is.Empty, $"{path} traces with no warnings");
            Assert.That(result.Drawing, Is.Not.Null, $"{path} traces");
            Assert.That(result.Drawing!.Strokes, Is.Not.Empty, $"{path} has strokes to draw");
        }
    }

    [Test]
    public void EveryBeat_HasArt()
    {
        foreach (var beat in PublisherDemo.Beats)
            Assert.That(beat.Art, Is.Not.Empty, $"{beat.Id} names its art");
    }

    [Test]
    public void TheIntro_HasOneDrawingForEachSentence()
    {
        var intro = PublisherDemo.Beats.Single(b => b.Id == "intro");
        Assert.That(intro.Art.Count, Is.EqualTo(4));
        Assert.That(intro.Body.Count, Is.EqualTo(intro.Art.Count));
        Assert.That(intro.Art, Is.EqualTo(new[] { "demo/intro_1.svg", "demo/intro_2.svg", "demo/intro_3.svg", "demo/intro_4.svg" }));
    }

    [Test]
    public void EachBeat_NamesTheDrawingsTheDemoSpecAssigns()
    {
        string[] Art(string id) => PublisherDemo.Beats.Single(b => b.Id == id).Art.ToArray();

        Assert.That(Art("build_pad"), Is.EqualTo(new[] { "demo/launch_pad.svg" }));
        Assert.That(Art("rift"), Is.EqualTo(new[] { "missions/scenes/shallow_rift.svg" }));
        Assert.That(Art("automate_pad"), Is.EqualTo(new[] { "demo/launch_pad.svg" }));
        Assert.That(Art("lawyer"), Is.EqualTo(new[] { "demo/lawyer.svg" }));
        Assert.That(Art("evidence_bot"), Is.EqualTo(new[] { "loadouts/frames/surveyor_frame.svg+loadouts/tools/high_res_evidence_camera.svg" }));
        Assert.That(Art("watch"), Is.EqualTo(new[] { "missions/scenes/native_day_behind.svg" }));
        Assert.That(Art("lead"), Is.EqualTo(new[] { "demo/corridor.svg" }));
        Assert.That(Art("answer"), Is.EqualTo(new[] { "demo/lawyer.svg" }));
        Assert.That(Art("prepare"), Is.EqualTo(new[] { "loadouts/frames/hauler_frame.svg+loadouts/tools/pulse_gun_mk1.svg" }));
        Assert.That(Art("ship_wreck"), Is.EqualTo(new[] { "missions/scenes/ship_wreck.svg" }));
        Assert.That(Art("fix_fighters"), Is.EqualTo(new[] { "missions/scenes/ship_wreck.svg" }));
        Assert.That(Art("reply"), Is.EqualTo(new[] { "demo/lawyer.svg" }));
    }
}
