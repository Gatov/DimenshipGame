using Dimenship.ShellModel.Launch;

namespace Dimenship.Ui;

/// <summary>
/// A bot's frame in the words the launch holoscreen shows under its name, and the drawing its picture is cut from (launch
/// holoscreen spec, Decision 3). Both are the Robotics screen's own, so a bay and that screen show one bot alike.
/// </summary>
/// <param name="Frame">The frame's name.</param>
/// <param name="Art">The bot's line art, its tool and its disguise included, a <c>res://</c> path <see cref="LineArtThumb"/> draws.</param>
public sealed record BotPicture(string Frame, string Art)
{
    /// <summary>The picture of <paramref name="bot"/>, or null for an item that is no frame.</summary>
    public static BotPicture? Of(HangarBot bot) =>
        ShellContent.Catalog.Item(bot.Kind) is { Frame: not null } item && bot.Picture is { } picture
            ? new BotPicture($"{item.Label} Frame", LineArtThumb.AssetsRoot + picture)
            : null;
}
