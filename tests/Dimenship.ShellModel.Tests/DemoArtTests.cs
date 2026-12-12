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
            var file = Path.Combine(AppContext.BaseDirectory, "assets", path);
            Assert.That(File.Exists(file), Is.True, $"{path} is shipped under assets");

            var result = SvgStrokes.Parse(File.ReadAllText(file));
            Assert.That(result.Warnings, Is.Empty, $"{path} traces with no warnings");
            Assert.That(result.Drawing, Is.Not.Null, $"{path} traces");
            Assert.That(result.Drawing!.Strokes, Is.Not.Empty, $"{path} has strokes to draw");
        }
    }

    [Test]
    public void EveryPlateAndDirective_HasArt_AndTheDebriefHasNone()
    {
        foreach (var beat in PublisherDemo.Beats)
        {
            if (beat.Kind == BeatKind.Debrief)
            {
                Assert.That(beat.Art, Is.Empty, $"{beat.Id} is a debrief and shows no art");
            }
            else
            {
                Assert.That(beat.Art, Is.Not.Empty, $"{beat.Id} names its art");
            }
        }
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
    public void EveryNewIntroLine_IsStillMarkedPlaceholder()
    {
        var intro = PublisherDemo.Beats.Single(b => b.Id == "intro");
        foreach (var line in intro.Body)
        {
            Assert.That(line, Does.StartWith("[PLACEHOLDER]"));
        }
    }

    [Test]
    public void EachBeat_NamesTheDrawingsTheDemoSpecAssigns()
    {
        string[] Art(string id) => PublisherDemo.Beats.Single(b => b.Id == id).Art.ToArray();

        Assert.That(Art("build_pad"), Is.EqualTo(new[] { "demo/launch_pad.svg" }));
        Assert.That(Art("extraction_bot"), Is.EqualTo(new[] { "loadouts/frames/hauler_frame.svg" }));
        Assert.That(Art("rift"), Is.EqualTo(new[] { "missions/scenes/shallow_rift.svg" }));
        Assert.That(Art("lawyer"), Is.EqualTo(new[] { "demo/lawyer.svg" }));
        Assert.That(Art("evidence_bot"), Is.EqualTo(new[] { "loadouts/frames/surveyor_frame.svg" }));
        Assert.That(Art("program"), Is.EqualTo(new[] { "demo/program_card.svg" }));
        Assert.That(Art("archive"), Is.EqualTo(new[] { "missions/scenes/native_archive.svg" }));
        Assert.That(Art("fix"), Is.EqualTo(new[] { "demo/program_card.svg" }));
        Assert.That(Art("evidence"), Is.EqualTo(new[] { "demo/evidence.svg" }));
    }
}
