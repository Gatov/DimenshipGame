using Dimenship.Core.Content;
using Dimenship.Core.Simulation;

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

    /// <summary>A frame's line art, large.</summary>
    public static string Drawing(ItemId frame) => $"{Frames}/{frame}_frame.svg";

    /// <summary>Where the frame's sockets are on its <see cref="Drawing"/>, and their boxes beside it.</summary>
    public static string Placement(ItemId frame) => $"{Frames}/{frame}_frame.json";

    /// <summary>
    /// The frame seen small. The Hauler's is the miner's, which is drawn from it and which every bot at a rock field is shown as.
    /// </summary>
    public static string Glyph(ItemId frame) => $"missions/glyphs/{(frame.Value == "hauler" ? "miner" : frame.Value)}.svg";
}
