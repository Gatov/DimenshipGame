using Dimenship.Core.Content.Json;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

public sealed partial class JsonContentSource
{
    /// <summary>
    /// The bots a scenario opens with, or null when any was refused. Each names a hangar a dock draws from, its frame, and what is fitted:
    /// a purpose's basic set or its own fittings, one and not both, since two would leave open which the bot has. A build is held to
    /// the rule the player's are, and each frame's bots to what their hangar holds.
    /// <para>
    /// Asked of the linked vessel and by one caller, <see cref="WithCampaign"/>, so that a scenario based on another is held to the same hangars
    /// as one with a vessel of its own.
    /// </para>
    /// </summary>
    private static IReadOnlyList<ScenarioBot>? LinkBots(ContentCatalog catalog, Scenario scenario, IReadOnlyList<ScenarioBotDto> dtos, ContentFields read)
    {
        var before = read.Faults;
        var hangars = scenario.Facilities.Select(f => f.Hangar).OfType<StorageId>().ToHashSet();
        var bots = new List<ScenarioBot>();
        foreach (var (dto, at) in read.Each(dtos, "bots"))
        {
            var named = read.Required(dto.Hangar, $"{at}.hangar");
            if (named is not null && !hangars.Contains(new StorageId(named)))
            {
                read.Refuse($"{at}.hangar", $"'{named}' is no dock's hangar in this scenario.");
                named = null;
            }

            var frame = read.Required(dto.Frame, $"{at}.frame");
            if (frame is not null && catalog.Item(new ItemId(frame)) is not { Bot: true })
            {
                read.Refuse($"{at}.frame", $"'{frame}' is no frame; a frame is a bot in items.json.");
                frame = null;
            }

            if (dto.Purpose is null == dto.Fittings is null)
            {
                read.Refuse(at, "needs a 'purpose', whose basic set it takes, or its 'fittings', and not both.");
                continue;
            }

            if (frame is null || BuildOf(catalog, dto, new ItemId(frame), at, read) is not { } build || named is null)
            {
                continue;
            }

            bots.Add(new ScenarioBot(new StorageId(named), build));
            CheckHangarHolds(catalog, scenario, bots, at, read);
        }

        return read.Faults == before ? bots : null;
    }

    private static BotBuild? BuildOf(ContentCatalog catalog, ScenarioBotDto dto, ItemId frame, string at, ContentFields read)
    {
        if (dto.Purpose is { } wanted)
        {
            var purpose = catalog.Purpose(new PurposeId(wanted));
            if (purpose?.BasicSet(frame) is { } set)
            {
                return set;
            }

            read.Refuse(
                $"{at}.purpose",
                purpose is null ? $"no purpose '{wanted}'." : $"'{wanted}' has no basic set for '{frame}'.");
            return null;
        }

        var before = read.Faults;
        var build = BotBuilds.Empty(catalog, frame);
        var filled = new HashSet<string>();
        foreach (var (socket, fitting) in dto.Fittings!)
        {
            var one = $"{at}.fittings.{socket}";
            if (read.Required(fitting, one) is { } id)
            {
                build = Fit(build, socket, id, filled, catalog.Fittings, one, one, read);
            }
        }

        CheckBuild(build, before, catalog.Items, catalog.Fittings, $"{at}.fittings", read);
        return read.Faults == before ? build : null;
    }

    /// <summary>Reported once, at the first bot too many: the ones after it are the same mistake.</summary>
    private static void CheckHangarHolds(ContentCatalog catalog, Scenario scenario, IReadOnlyList<ScenarioBot> bots, string at, ContentFields read)
    {
        var bot = bots[^1];
        var archetype = catalog.Storage(scenario.Storages.First(s => s.Id == bot.Hangar).Archetype)!;
        var places = archetype.CapacityOf(catalog.Item(bot.Build.Frame)!) / Units.MilliPerUnit;
        if (bots.Count(b => b.Hangar == bot.Hangar) == places + 1)
        {
            read.Refuse(at, $"'{bot.Hangar}' holds at most {places} bots.");
        }
    }
}
