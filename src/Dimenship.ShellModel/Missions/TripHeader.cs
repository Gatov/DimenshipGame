using Dimenship.Core.Presentation;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// The sortie under way as words, <c>SORTIE 2/4</c>, from <see cref="MissionSorties"/>: one wording
/// for the pad's card (<c>WORKING · SORTIE 2/4</c>) and the Missions feed's header, so the two never
/// name a sortie differently for one craft. What is mined is not here: the feed shows it on its
/// cargo bar. The phase word and the alarm are the caller's.
/// <para>
/// A crew past one bot is named after the count, <c>SORTIE 3/4 · 2 BOTS</c> (launch holoscreen spec,
/// step B), because a count that jumps by two a round reads as a skipped sortie unless the header
/// says two fly at once. One bot is not named, so a one-bot trip reads as it always did.
/// </para>
/// </summary>
public static class TripHeader
{
    /// <summary>The sortie under way, <c>SORTIE 2/4</c>, or <c>SORTIE 3/4 · 2 BOTS</c> for a crew.</summary>
    public static string Sortie(SortieReading reading) =>
        reading.Bots > 1
            ? $"SORTIE {reading.Current}/{reading.Count} · {reading.Bots} BOTS"
            : $"SORTIE {reading.Current}/{reading.Count}";
}
