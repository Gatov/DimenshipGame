using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>
/// Who flew each bay of a trip, by name. A run knows its bots by bay, for it is worked out from programs and a seed alone,
/// and the same bay is another bot's on the next trip: whoever words a trip asks here, so the report, the log and the
/// Programs screen name one bot alike. Read off the snapshot each time and kept by nobody.
/// </summary>
public static class CrewNames
{
    /// <summary>The names of <paramref name="mission"/>'s bots by the bay each flew from; empty for a trip nobody flew.</summary>
    public static IReadOnlyDictionary<int, string> Of(MissionState mission, WorldSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(snapshot);
        return mission.Bots.Zip(mission.Bays).ToDictionary(m => m.Second, m => snapshot.Bots.Single(b => b.Id == m.First).Name);
    }
}
