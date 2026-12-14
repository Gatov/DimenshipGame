using NUnit.Framework;

namespace Dimenship.Shell.Tests;

/// <summary>
/// The craft's bay placement, read as a loadout frame's sockets are (launch holoscreen spec,
/// Decision 6): the shipped sidecar beside <c>missions/glyphs/craft.svg</c>, copied beside the test
/// binary, so the file checked is the file the launch screen reads.
/// </summary>
public class CraftBaysSidecarTests
{
    private static string Shipped(string file) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "assets", "missions", "glyphs", file));

    /// <summary>
    /// Bay order is the order the screen numbers and fills bays in, so a sidecar that listed bay 2
    /// first would put the first bot in the lower hatch's box; and a canvas other than the drawing's
    /// viewBox would stand every anchor off its hatch.
    /// </summary>
    [Test]
    public void TheCraftsBaySidecar_LoadsWithNoWarnings_AndPlacesBayOneThenBayTwo()
    {
        var result = FrameArtSerializer.Load(Shipped("craft.json"));

        Assert.That(result.Warnings, Is.Empty);
        var art = result.Art!;
        Assert.That(FrameArtSerializer.Check(art, "craft", new[] { "bay_1", "bay_2" }), Is.Empty);
        Assert.That(art.Sockets.Select(socket => socket.Id), Is.EqualTo(new[] { "bay_1", "bay_2" }));
        Assert.That(art.Artwork, Is.EqualTo("craft.svg"));

        var drawing = SvgStrokes.Parse(Shipped(art.Artwork)).Drawing!;
        Assert.That(art.Canvas, Is.EqualTo(drawing.Canvas));
    }
}
