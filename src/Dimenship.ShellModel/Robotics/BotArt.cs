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

    /// <summary>A frame's line art, large, with nothing on its tool port.</summary>
    public static string Drawing(ItemId frame) => $"{Frames}/{frame}_frame.svg";

    /// <summary>Where the frame's sockets are on its <see cref="Drawing"/>, and their boxes beside it.</summary>
    public static string Placement(ItemId frame) => $"{Frames}/{frame}_frame.json";

    /// <summary>A tool's line art, large, as it is mounted on a frame (<see cref="MountedArt"/>).</summary>
    public static string Tool(FittingId tool) => $"loadouts/tools/{tool}.svg";

    /// <summary>A frame's line art with <paramref name="tool"/> on it, which is how a bot is shown wherever it is shown large; null for one with none.</summary>
    public static string Picture(ItemId frame, FittingId? tool) => MountedArt.Join(Drawing(frame), tool is { } fitted ? Tool(fitted) : null);

    /// <summary>The tool a build has, broken or whole, or null.</summary>
    public static FittingId? ToolOf(ContentCatalog catalog, BotBuild build) =>
        build.Sockets.Select(s => s.Fitting).FirstOrDefault(f => f is { } fitting && catalog.Fitting(fitting)?.Tool is not null);

    /// <summary>
    /// A frame seen small, on a list. The Hauler's shows its tool: the miner's cone, a barrel, or a bare nose. The Surveyor's is one for all, whose tool
    /// lies inside its bowl.
    /// </summary>
    public static string Glyph(ContentCatalog catalog, ItemId frame, FittingId? tool)
    {
        var part = tool is { } fitted ? catalog.Fitting(fitted)?.Tool : null;
        var name = frame.Value != "hauler" || part is null ? frame.Value
            : part.Weapon is not null ? "fighter"
            : part.CutsPerTick > 0 ? "miner"
            : frame.Value;
        return $"missions/glyphs/{name}.svg";
    }
}
