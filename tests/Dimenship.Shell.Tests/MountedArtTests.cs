using NUnit.Framework;

namespace Dimenship.Shell.Tests;

public class MountedArtTests
{
    private const string Frame = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1200 720" fill="none" stroke="#ffffff" stroke-width="2"><path d="M0 0 H10"/></svg>""";
    private const string Tool = """<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 480 320" fill="none" stroke="#ffffff" stroke-width="4"><path d="M240 160 H250"/></svg>""";

    private static readonly Dictionary<string, string> Files = new()
    {
        ["frames/a.svg"] = Frame,
        ["frames/a.json"] = """
            { "frame": "a", "artwork": "a.svg", "canvas": { "width": 1200, "height": 720 },
              "sockets": [ { "id": "tool", "anchor": { "x": 700, "y": 300 }, "box": { "x": 1000, "y": 300 } } ] }
            """,
        ["frames/a.hidden.svg"] = Frame,
        ["frames/bare.svg"] = Frame,
        ["tools/t.svg"] = Tool,
    };

    private static MountedDrawing Read(string path) => MountedArt.Read(path, Files.GetValueOrDefault);

    [Test]
    public void ATool_IsDrawnWithItsMountOnThePort_AndItsOwnWeight()
    {
        var picture = Read(MountedArt.Join("frames/a.svg", "tools/t.svg"));
        Assert.That(picture.Problem, Is.Null);

        var strokes = SvgStrokes.Parse(picture.Svg!).Drawing!.Strokes;
        Assert.That(strokes, Has.Count.EqualTo(2));
        Assert.That((strokes[1].Points[0].X, strokes[1].Points[0].Y, strokes[1].Points[^1].X), Is.EqualTo((700f, 300f, 710f)));
        Assert.That((strokes[0].Width, strokes[1].Width), Is.EqualTo((2f, 4f)));
    }

    /// <summary>A frame's other drawing has no sidecar of its own, or the two could place one socket twice.</summary>
    [Test]
    public void AFramesOtherDrawing_TakesItsToolWhereTheFrameDoes() =>
        Assert.That(Read("frames/a.hidden.svg+tools/t.svg"), Is.EqualTo(Read("frames/a.svg+tools/t.svg")));

    [Test]
    public void AFrameWithNoTool_IsItsOwnFile()
    {
        Assert.That(MountedArt.Join("frames/a.svg", null), Is.EqualTo("frames/a.svg"));
        Assert.That(Read("frames/a.svg"), Is.EqualTo(new MountedDrawing(Frame, null)));
    }

    [TestCase("frames/a.svg+tools/lost.svg", "'tools/lost.svg' is missing")]
    [TestCase("frames/bare.svg+tools/t.svg", "'frames/bare.json' places no tool")]
    public void AToolThatCannotBeMounted_LeavesTheFrame_AndSaysWhy(string path, string problem) =>
        Assert.That(Read(path), Is.EqualTo(new MountedDrawing(Frame, problem)));

    [Test]
    public void AMissingFrame_IsNoDrawing() => Assert.That(Read("frames/lost.svg+tools/t.svg"), Is.EqualTo(new MountedDrawing(null, "'frames/lost.svg' is missing")));

    [Test]
    public void ASourceThatIsNotWellFormed_IsNeverMounted() => Assert.That(MountedArt.Compose(Frame, "<svg><path", (0, 0)), Is.EqualTo(Frame));
}
