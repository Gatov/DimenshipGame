using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Robotics;

namespace Dimenship.Ui;

/// <summary>
/// A bot's frame in the words the launch holoscreen shows under its name, and the drawing its picture is cut from (launch
/// holoscreen spec, Decision 3). Both are read off the catalog's frame, so a bay and the Robotics screen show one bot alike.
/// </summary>
/// <param name="Frame">The frame's name.</param>
/// <param name="Art">The frame's line art, a <c>res://</c> path <see cref="LineArtThumb"/> draws.</param>
public sealed record BotPicture(string Frame, string Art)
{
    /// <summary>The picture of a bot built on <paramref name="frame"/>, whatever its tool is for, or null for an item that is no frame.</summary>
    public static BotPicture? Of(ItemId frame) =>
        ShellContent.Catalog.Item(frame) is { Frame: not null } item
            ? new BotPicture($"{item.Label} Frame", LineArtThumb.AssetsRoot + BotArt.Drawing(frame))
            : null;
}
