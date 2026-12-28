using Dimenship.Core.Content;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>
/// Who flew each bay of a trip, by name. A run knows its bots by bay, for it is worked out from programs and a seed alone,
/// and the same bay is another bot's on the next trip: whoever words a trip asks here, so the report and the
/// panel name one bot alike. Read off the snapshot each time and kept by nobody, and a bot that is gone is named all the same
/// (<see cref="BotNames"/>). The player may since have given a lost bot's name to one that flew with it. Two of a trip then answer to one name, and its
/// report would have a bot down and home at once, so the whole crew goes by the names the trip kept, which no two share.
/// </summary>
public static class CrewNames
{
    /// <summary>The names of <paramref name="mission"/>'s bots by the bay each flew from; empty for a trip nobody flew.</summary>
    public static IReadOnlyDictionary<int, string> Of(MissionState mission, WorldSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(snapshot);
        IReadOnlyList<string> names = mission.Bots.Select(bot => BotNames.Of(snapshot, bot)
            ?? throw new ArgumentException($"Mission {mission.Id} was flown by bot {bot}, which nothing names.", nameof(snapshot))).ToList();
        if (names.Where((name, i) => names.Skip(i + 1).Any(other => BotDesignation.Same(name, other))).Any())
        {
            names = mission.Names;
        }

        return mission.Bays.Zip(names).ToDictionary(m => m.First, m => m.Second);
    }
}
