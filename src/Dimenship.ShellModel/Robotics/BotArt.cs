using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Shell;

namespace Dimenship.ShellModel.Robotics;

/// <summary>
/// Where a frame's and a fitting's drawings are, relative to <c>assets/</c>, by the catalog's id. Here and not in the views, so
/// that a test holds the files to the catalog by the paths the views load: an id with no file is an empty box on screen and
/// nothing else says so.
/// </summary>
public static class BotArt
{
    private const string Frames = "loadouts/frames";

    /// <summary>
    /// The smallest stage the card gives a drawing, in pixels. The window at the largest interface scale leaves about this
    /// width beside the roster and the side zone, and the card scrolls rather than give less height. The boxes keep their size
    /// while the drawing scales, so below it they would stand over each other.
    /// </summary>
    public static readonly (int W, int H) SmallestStage = (660, 360);

    /// <summary>A fitting's picture, on a square.</summary>
    public static string Fitting(FittingId fitting) => $"loadouts/fittings/{fitting}.svg";

    /// <summary>
    /// A frame's line art, large, with nothing on its tool port: the bare machine, or the lamp it passes for once it is
    /// <paramref name="camouflaged"/>. Two whole drawings and not a shell over the frame, because line art hides nothing and the works would
    /// show through it. A frame drawn as a lamp before anyone fitted a disguise left the fitting nothing to change. Only a frame that takes
    /// camouflage has the second (<see cref="FrameDefinition.Takes"/>).
    /// </summary>
    public static string Drawing(ItemId frame, bool camouflaged = false) => $"{Frames}/{frame}_frame{(camouflaged ? ".camouflaged" : string.Empty)}.svg";

    /// <summary>Where the frame's sockets are on each <see cref="Drawing"/> it has, and their boxes beside it. One file, so no box moves as camouflage goes in.</summary>
    public static string Placement(ItemId frame) => $"{Frames}/{frame}_frame.json";

    /// <summary>A tool's line art, large, as it is mounted on a frame (<see cref="MountedArt"/>).</summary>
    public static string Tool(FittingId tool) => $"loadouts/tools/{tool}.svg";

    /// <summary>A frame's line art with <paramref name="tool"/> on it, or with none for null.</summary>
    public static string Picture(ItemId frame, FittingId? tool, bool camouflaged = false) =>
        MountedArt.Join(Drawing(frame, camouflaged), tool is { } fitted ? Tool(fitted) : null);

    /// <summary>A bot as it is shown wherever it is shown large: its frame or its disguise, with its tool on it.</summary>
    public static string Picture(ContentCatalog catalog, BotBuild build) => Picture(build.Frame, ToolOf(catalog, build), IsCamouflaged(catalog, build));

    /// <summary>The tool a build has, broken or whole, or null.</summary>
    public static FittingId? ToolOf(ContentCatalog catalog, BotBuild build) =>
        build.Sockets.Select(s => s.Fitting).FirstOrDefault(f => f is { } fitting && catalog.Fitting(fitting)?.Tool is not null);

    /// <summary>
    /// Whether a build has camouflage in it, broken or whole, as <see cref="ToolOf"/> asks: broken, it is still on the bot, and its box says so.
    /// Whether it hides the bot is <see cref="BotReading.HasCamouflage"/>.
    /// </summary>
    private static bool IsCamouflaged(ContentCatalog catalog, BotBuild build) =>
        build.Sockets.Any(s => s.Fitting is { } fitting && catalog.Fitting(fitting) is { IsCamouflage: true });

    /// <summary>
    /// A bot seen small, on a list. With camouflage it is the lamp it passes for. Else the Hauler's shows its tool: the miner's cone,
    /// a barrel, or a bare nose. The Surveyor's is one for all, since its tool is too small to read there.
    /// </summary>
    public static string Glyph(ContentCatalog catalog, BotBuild build)
    {
        var frame = build.Frame;
        var part = ToolOf(catalog, build) is { } fitted ? catalog.Fitting(fitted)?.Tool : null;
        var name = IsCamouflaged(catalog, build) ? "lamp"
            : frame.Value != "hauler" || part is null ? frame.Value
            : part.Weapon is not null ? "fighter"
            : part.CutsPerTick > 0 ? "miner"
            : frame.Value;
        return $"missions/glyphs/{name}.svg";
    }
}
