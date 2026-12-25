using Dimenship.Core.Content;
using Dimenship.Shell;
using Dimenship.ShellModel.Robotics;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The drawings the Robotics screen shows, held to the content they stand for: the files read here are found by
/// <see cref="BotArt"/>, as the views find them, so a frame or a fitting added to the catalog without its art fails here and
/// not as an empty box on screen.
/// </summary>
public class BotArtTests
{
    private static readonly ItemDefinition[] Frames = Vessel.Catalog.Items.Where(i => i.Frame is not null).ToArray();

    /// <summary>
    /// The smallest stage the view gives, then the ones a 1920x1080 window comes to with the console open and closed. Boxes
    /// keep their size while the drawing scales, so each is another layout.
    /// </summary>
    private static readonly (int W, int H)[] Stages = { BotArt.SmallestStage, (1300, 480), (1300, 700), (1900, 420) };

    private static string PathOf(string art) => Path.Combine(AppContext.BaseDirectory, "assets", art);

    private static string Read(string art) => File.ReadAllText(PathOf(art));

    private static string[] SocketsOf(ItemDefinition frame) => frame.Frame!.Sockets.Select(s => s.Name).ToArray();

    [Test]
    public void EveryFramesSidecar_PlacesEverySocketItsFrameDeclares_AndNoOther()
    {
        Assert.That(Frames, Is.Not.Empty);
        foreach (var frame in Frames)
        {
            var loaded = FrameArtSerializer.Load(Read(BotArt.Placement(frame.Id)));

            Assert.That(loaded.Warnings, Is.Empty, frame.Label);
            Assert.That(FrameArtSerializer.Check(loaded.Art!, frame.Id.Value, SocketsOf(frame)), Is.Empty, frame.Label);
            Assert.That(loaded.Art!.Artwork, Is.EqualTo(Path.GetFileName(BotArt.Drawing(frame.Id))), frame.Label);
        }
    }

    /// <summary>A leader that ends where nothing is drawn points at bare hull, and the sidecar alone cannot show it.</summary>
    [Test]
    public void EverySocketsAnchor_IsThePortDrawnThere_AndNoPortIsLeftWithoutASocket()
    {
        foreach (var frame in Frames)
        {
            var art = FrameArtSerializer.Load(Read(BotArt.Placement(frame.Id))).Art!;
            var ports = System.Xml.Linq.XDocument.Parse(Read(BotArt.Drawing(frame.Id))).Descendants()
                .Where(e => e.Name.LocalName == "circle" && e.Attribute("r")!.Value == "10")
                .Select(e => ((int)e.Attribute("cx")!, (int)e.Attribute("cy")!));

            Assert.That(ports, Is.EquivalentTo(art.Sockets.Select(s => s.Anchor)), frame.Label);
        }
    }

    [Test]
    public void EveryFittingThatShips_HasItsPicture_AndEveryFrameItsGlyph()
    {
        Assert.Multiple(() =>
        {
            foreach (var fitting in Vessel.Catalog.Fittings)
            {
                Assert.That(PathOf(BotArt.Fitting(fitting.Id)), Does.Exist, fitting.Label);
            }

            foreach (var frame in Frames)
            {
                Assert.That(PathOf(BotArt.Drawing(frame.Id)), Does.Exist, frame.Label);
                Assert.That(PathOf(BotArt.Glyph(frame.Id)), Does.Exist, frame.Label);
            }
        });
    }

    /// <summary>Godot's rasteriser takes the process down on a source that is not well-formed (<see cref="SvgSource"/>).</summary>
    [Test]
    public void TheNewDrawings_AreWellFormed()
    {
        var drawings = Vessel.Catalog.Fittings.Select(f => BotArt.Fitting(f.Id))
            .Concat(Frames.SelectMany(f => new[] { BotArt.Drawing(f.Id), BotArt.Glyph(f.Id) }));

        foreach (var drawing in drawings)
        {
            Assert.That(SvgSource.IsWellFormed(Read(drawing)), Is.True, drawing);
        }
    }

    [Test]
    public void TheBoxes_AreClearOfEachOther_AtTheSmallestWindow()
    {
        foreach (var frame in Frames)
        {
            var art = FrameArtSerializer.Load(Read(BotArt.Placement(frame.Id))).Art!;
            foreach (var stage in Stages)
            {
                var fit = StageGeometry.Fit(art.Canvas, stage);
                var anchors = art.Sockets.Select(s => StageGeometry.ToStage(fit, s.Anchor)).ToList();
                var boxes = art.Sockets
                    .Select(s => StageGeometry.BoxRect(fit, s.Box, (StageGeometry.BoxWidth, StageGeometry.BoxHeight), stage)).ToList();
                var leaders = boxes.Select((box, i) => StageGeometry.Leader(box, anchors[i])).ToList();

                Assert.That(StageGeometry.Problems(boxes, leaders), Is.Empty, $"{frame.Label} at {stage}");
                Assert.That(
                    boxes.Where(b => b.X < 0 || b.Y < 0 || b.X + b.W > stage.W || b.Y + b.H > stage.H), Is.Empty,
                    $"{frame.Label} at {stage}: the stage cuts what is outside it");

                // Problems does not see a box over a port, its own included, and the leader then ends under it.
                Assert.That(
                    anchors.Where(a => boxes.Any(b => a.X > b.X && a.X < b.X + b.W && a.Y > b.Y && a.Y < b.Y + b.H)), Is.Empty,
                    $"{frame.Label} at {stage}: a box covers a port");
            }
        }
    }
}
