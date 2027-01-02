using System.Globalization;
using System.Xml.Linq;

namespace Dimenship.Shell;

/// <summary>A drawing read by its path: its source, or null with what is wrong. A part that could not be mounted leaves the rest, and a <paramref name="Problem"/>.</summary>
public sealed record MountedDrawing(string? Svg, string? Problem);

/// <summary>
/// A bot's frame with its tool on it, as one drawing. A frame's line art has only a port where the tool goes, and each tool is drawn once, in a file of its own
/// with its mount in the middle of the canvas, so a bot looks like what is fitted. The other way, a drawing for each frame with each tool, is a
/// file more for every pair and a hull to redraw in all of them.
/// <para>
/// It is put together as SVG source and not as two pictures one over the other, so that whoever traces, crops or rasterises line art is handed one
/// drawing and needs to know nothing of tools. <see cref="Join"/> names such a drawing by one path, which a demo beat can hold as it holds any other.
/// </para>
/// </summary>
public static class MountedArt
{
    /// <summary>The socket a tool goes in, by its id in a frame's sidecar.</summary>
    public const string ToolSocket = "tool";

    private const char Plus = '+';

    /// <summary>The middle of a tool's canvas, which is where it is mounted.</summary>
    private static readonly (int X, int Y) Mount = (240, 160);

    /// <summary>What a drawing passes down to its strokes, which a tool keeps when it leaves its own root.</summary>
    private static readonly string[] Passed = { "fill", "stroke", "stroke-width", "stroke-linecap", "stroke-linejoin" };

    /// <summary>The one path of <paramref name="frame"/> with <paramref name="tool"/> on it, or the frame's own with none.</summary>
    public static string Join(string frame, string? tool) => tool is null ? frame : $"{frame}{Plus}{tool}";

    /// <summary>
    /// The drawing at <paramref name="path"/>, a file's own or one of <see cref="Join"/>'s, with <paramref name="read"/> to answer a file's text or null for one
    /// that is not there. The sidecar that places the tool is beside the frame, under its name up to the first point: a frame drawn twice, bare and
    /// <c>.camouflaged</c>, keeps its sockets where they were, and a second sidecar could only disagree.
    /// </summary>
    public static MountedDrawing Read(string path, Func<string, string?> read)
    {
        var parts = path.Split(Plus);
        if (read(parts[0]) is not { } frame)
        {
            return new MountedDrawing(null, $"'{parts[0]}' is missing");
        }

        if (parts.Length == 1)
        {
            return new MountedDrawing(frame, null);
        }

        if (read(parts[1]) is not { } tool)
        {
            return new MountedDrawing(frame, $"'{parts[1]}' is missing");
        }

        var sidecar = $"{parts[0][..parts[0].IndexOf('.', parts[0].LastIndexOf('/') + 1)]}.json";
        return FrameArtSerializer.Load(read(sidecar)).Art?.Sockets.FirstOrDefault(s => s.Id == ToolSocket) is { } socket
            ? new MountedDrawing(Compose(frame, tool, socket.Anchor), null)
            : new MountedDrawing(frame, $"'{sidecar}' places no tool");
    }

    /// <summary>
    /// <paramref name="frame"/> with <paramref name="tool"/>'s mount at <paramref name="port"/>, a place on the frame's canvas. One of them that is not
    /// well-formed leaves the frame as it is: Godot crashes on such a source, and its reader refuses the frame by the same question.
    /// </summary>
    public static string Compose(string frame, string tool, (int X, int Y) port)
    {
        if (!SvgSource.IsWellFormed(frame) || !SvgSource.IsWellFormed(tool))
        {
            return frame;
        }

        var (whole, part) = (XDocument.Parse(frame), XDocument.Parse(tool).Root!);
        var root = whole.Root!;
        var (x, y) = (port.X - Mount.X, port.Y - Mount.Y);
        root.Add(new XElement(
            root.Name.Namespace + "g",
            new XAttribute("transform", string.Create(CultureInfo.InvariantCulture, $"translate({x} {y})")),
            Passed.Select(name => part.Attribute(name)).OfType<XAttribute>().Select(a => new XAttribute(a)),
            part.Elements().Select(e => new XElement(e))));
        return root.ToString(SaveOptions.DisableFormatting);
    }
}
