using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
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

    /// <summary>Every tool that ships, and none.</summary>
    private static readonly FittingId?[] Tools = Vessel.Catalog.Fittings.Where(f => f.Tool is not null).Select(f => (FittingId?)f.Id).Append(null).ToArray();

    private static readonly FittingId Camouflage = Vessel.Catalog.Fittings.Single(f => f.IsCamouflage).Id;

    /// <summary>A frame as it is, and as the lamp camouflage makes of it where the frame takes camouflage: no other has a second drawing.</summary>
    private static bool[] LooksOf(ItemDefinition frame) =>
        frame.Frame!.Takes(Vessel.Catalog.Fitting(Camouflage)!.Size) ? new[] { false, true } : new[] { false };

    /// <summary>
    /// The smallest stage the view gives, then the ones a 1920x1080 window comes to with the console open and closed. Boxes
    /// keep their size while the drawing scales, so each is another layout.
    /// </summary>
    private static readonly (int W, int H)[] Stages = { BotArt.SmallestStage, (1300, 480), (1300, 700), (1900, 420) };

    private static string PathOf(string art) => Path.Combine(AppContext.BaseDirectory, "assets", art);

    private static string Read(string art) => File.ReadAllText(PathOf(art));

    /// <summary>A build with this tool, and in its defense socket the camouflage or nothing.</summary>
    private static BotBuild Build(ItemId frame, FittingId? tool, bool camouflaged = false) =>
        BotBuilds.Empty(Vessel.Catalog, frame).With("tool", tool).With("defense", camouflaged ? Camouflage : null);

    private static string GlyphOf(BotBuild build) => BotArt.Glyph(Vessel.Catalog, build);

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

    /// <summary>
    /// A leader that ends where nothing is drawn points at bare hull, and the sidecar alone cannot show it. Both of a frame's drawings are held to the
    /// one sidecar, or its leaders would miss as camouflage goes in.
    /// </summary>
    [Test]
    public void EverySocketsAnchor_IsThePortDrawnThere_AndNoPortIsLeftWithoutASocket()
    {
        foreach (var frame in Frames)
        {
            var art = FrameArtSerializer.Load(Read(BotArt.Placement(frame.Id))).Art!;
            foreach (var camouflaged in LooksOf(frame))
            {
                var ports = System.Xml.Linq.XDocument.Parse(Read(BotArt.Drawing(frame.Id, camouflaged))).Descendants()
                    .Where(e => e.Name.LocalName == "circle" && e.Attribute("r")!.Value == "10")
                    .Select(e => ((int)e.Attribute("cx")!, (int)e.Attribute("cy")!));

                Assert.That(ports, Is.EquivalentTo(art.Sockets.Select(s => s.Anchor)), $"{frame.Label}, camouflaged: {camouflaged}");
            }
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
                if (fitting.Tool is not null)
                {
                    Assert.That(PathOf(BotArt.Tool(fitting.Id)), Does.Exist, $"{fitting.Label}, as it is mounted");
                }
            }

            foreach (var frame in Frames)
            {
                foreach (var camouflaged in LooksOf(frame))
                {
                    Assert.That(PathOf(BotArt.Drawing(frame.Id, camouflaged)), Does.Exist, frame.Label);
                    foreach (var tool in Tools)
                    {
                        Assert.That(PathOf(GlyphOf(Build(frame.Id, tool, camouflaged))), Does.Exist, $"{frame.Label} with {tool}");
                    }
                }
            }
        });
    }

    /// <summary>
    /// Every frame with every tool is one drawing that can be traced, cropped and rasterised, all of it on the canvas and no two alike. The hauler's frame once
    /// had the miner's cone drawn into it, and a bot refitted with a gun was still shown with that. A disguise is another drawing, and carries its tool too.
    /// </summary>
    [Test]
    public void ABotsPicture_ShowsTheToolItHas()
    {
        foreach (var (frame, camouflaged) in Frames.SelectMany(f => LooksOf(f).Select(look => (f, look))))
        {
            var strokes = new List<int>();
            foreach (var tool in Tools)
            {
                var picture = MountedArt.Read(BotArt.Picture(Vessel.Catalog, Build(frame.Id, tool, camouflaged)), art => File.Exists(PathOf(art)) ? Read(art) : null);
                Assert.That((picture.Problem, picture.Svg is null), Is.EqualTo(((string?)null, false)), $"{frame.Label} with {tool}");

                var traced = SvgStrokes.Parse(picture.Svg!);
                Assert.That(traced.Warnings, Is.Empty, $"{frame.Label} with {tool}");
                var points = traced.Drawing!.Strokes.SelectMany(s => s.Points).ToList();
                Assert.That(points.All(p => p.X is >= 0 and <= 1200 && p.Y is >= 0 and <= 720), Is.True, $"{frame.Label} with {tool}");
                strokes.Add(points.Count);
            }

            Assert.That(strokes, Is.Unique, frame.Label);
            Assert.That(strokes[^1], Is.EqualTo(strokes.Min()), "with no tool there is the bare frame");
        }
    }

    /// <summary>
    /// The Surveyor was once drawn as the corridor's lamp whatever was in it, so fitting the camouflage changed nothing the player could see. Armour
    /// goes in the same socket and is no disguise, and a broken one is still on the bot.
    /// </summary>
    [Test]
    public void ABot_IsALamp_WithCamouflageInIt_AndNotBefore()
    {
        var plate = Vessel.Catalog.Fittings.First(f => f.Part == PartKind.Armour).Id;
        var disguised = Frames.Where(f => LooksOf(f).Contains(true)).ToList();
        Assert.That(disguised, Is.Not.Empty);
        foreach (var frame in disguised)
        {
            var bare = BotBuilds.Empty(Vessel.Catalog, frame.Id);
            var hidden = bare.With("defense", Camouflage);

            foreach (var (build, camouflaged) in new[] { (bare, false), (bare.With("defense", plate), false), (hidden, true), (hidden.WithBroken("defense"), true) })
            {
                Assert.That(BotArt.Picture(Vessel.Catalog, build), Is.EqualTo(BotArt.Drawing(frame.Id, camouflaged)), frame.Label);
                Assert.That(Path.GetFileNameWithoutExtension(GlyphOf(build)) == "lamp", Is.EqualTo(camouflaged), frame.Label);
            }

            Assert.That(Read(BotArt.Drawing(frame.Id, camouflaged: true)), Is.Not.EqualTo(Read(BotArt.Drawing(frame.Id))), frame.Label);
        }
    }

    [Test]
    public void AHaulersGlyph_ShowsWhatItIsFor()
    {
        string Of(string? tool) => Path.GetFileNameWithoutExtension(GlyphOf(Build(new("hauler"), tool is null ? null : new FittingId(tool))));

        Assert.That(new[] { Of("mining_laser_mk1"), Of("pulse_gun_mk1"), Of("rail_gun_mk1"), Of(null) }, Is.EqualTo(new[] { "miner", "fighter", "fighter", "hauler" }));
    }

    /// <summary>Godot's rasteriser takes the process down on a source that is not well-formed (<see cref="SvgSource"/>).</summary>
    [Test]
    public void TheNewDrawings_AreWellFormed()
    {
        var drawings = Vessel.Catalog.Fittings.Select(f => BotArt.Fitting(f.Id))
            .Concat(Frames.SelectMany(f => LooksOf(f).SelectMany(look => Tools.Select(t => GlyphOf(Build(f.Id, t, look))).Append(BotArt.Drawing(f.Id, look)))))
            .Concat(Tools.OfType<FittingId>().Select(BotArt.Tool)).Distinct();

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
