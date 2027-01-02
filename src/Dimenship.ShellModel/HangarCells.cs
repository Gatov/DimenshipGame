using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Robotics;

namespace Dimenship.ShellModel;

/// <summary>
/// One bot on the hangar's card: its <paramref name="Name"/>, the name of its small picture (<paramref name="Glyph"/>, a mission
/// glyph: <c>miner</c>), whether it is in the hangar now (<paramref name="Home"/>), and its line of the card's tooltip.
/// </summary>
public sealed record HangarCell(string Name, string Glyph, bool Home, string Tip);

/// <summary>
/// What the hangar's card on the base graph shows (<c>2027-01-02-craft-and-bots-on-the-base-graph-design.md</c>, Decisions 3 and 4):
/// a cell for every bot that keeps a place in the hangar, in roster order, so a bot that leaves keeps its cell and the card says who
/// is out. Listing only the bots at home closed the cells up as a crew left, and the rest moved under the player's eye.
/// <para>
/// The picture is the Robotics roster's (<see cref="BotArt.Glyph"/>), which shows what a bot is for; the item icon of its frame was one
/// for a miner and a fighter. Where a bot is, is in Robotics' words too (<see cref="BotPlace.Of"/>), and left out for one at home with
/// nothing to wait for, which is most of them most of the time.
/// </para>
/// </summary>
public static class HangarCells
{
    /// <summary>The cells of <paramref name="storage"/>, or null for a storage no pad launches from.</summary>
    public static IReadOnlyList<HangarCell>? Of(WorldSnapshot snapshot, ContentCatalog catalog, StorageId storage)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return HangarBots.Kept(snapshot, storage)?.Select(bot =>
        {
            var place = BotPlace.Of(bot, snapshot);
            var frame = catalog.LabelOf(bot.Kind).ToUpperInvariant();
            return new HangarCell(
                bot.Name,
                Path.GetFileNameWithoutExtension(BotArt.Glyph(catalog, bot.Kind, BotArt.ToolOf(catalog, bot.Build))),
                bot.Hangar == storage,
                place == BotPlace.InHangar ? $"{bot.Name} · {frame}" : $"{bot.Name} · {frame} · {place}");
        }).ToList();
    }
}
