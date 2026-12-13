using Dimenship.Core.Presentation;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// The sortie under way as words, <c>SORTIE 2/4</c>, from <see cref="MissionSorties"/>: one wording
/// for the pad's card (<c>WORKING · SORTIE 2/4</c>) and the Missions feed's header, so the two never
/// name a sortie differently for one craft. What is mined is not here: the feed shows it on its
/// cargo bar. The phase word and the alarm are the caller's.
/// </summary>
public static class TripHeader
{
    /// <summary>The sortie under way, <c>SORTIE 2/4</c>.</summary>
    public static string Sortie(SortieReading reading) => $"SORTIE {reading.Current}/{reading.Count}";
}
