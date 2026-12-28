using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Robotics;

namespace Dimenship.Ui;

/// <summary>
/// A bot's frame in the words the launch holoscreen shows under its name, and the drawing its picture is cut from (launch
/// holoscreen spec, Decision 3). Both are the Robotics screen's own, so a bay and that screen show one bot alike.
/// </summary>
/// <param name="Frame">The frame's name.</param>
/// <param name="Art">The frame's line art with its tool on it, a <c>res://</c> path <see cref="LineArtThumb"/> draws.</param>
public sealed record BotPicture(string Frame, string Art)
{
    /// <summary>The picture of <paramref name="bot"/>, or null for an item that is no frame.</summary>
    public static BotPicture? Of(HangarBot bot) =>
        ShellContent.Catalog.Item(bot.Kind) is { Frame: not null } item
            ? new BotPicture($"{item.Label} Frame", LineArtThumb.AssetsRoot + BotArt.Picture(bot.Kind, bot.Tool))
            : null;
}
