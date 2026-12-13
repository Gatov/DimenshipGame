using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// The mission panel's phase reading: the phase word, and on a sortie site the sortie under way
/// and how much is mined of the amount (<c>ON SITE · SORTIE 2/4 · 40/80</c>), from
/// <see cref="MissionSorties"/> as the pad's card reads it, so the panel and the pad never name two
/// sorties for one craft. Quantities are <see cref="Units.FormatCompact"/>: a header read in
/// passing at five times speed has no room for three zeros a number, and nothing that is not zero
/// is dropped. The alarm is the caller's to put first; this never sees it.
/// </summary>
public static class TripHeader
{
    public static string Word(string phase, SortieReading? reading) => reading is null
        ? phase
        : $"{phase} · {Sortie(reading)} · {Units.FormatCompact(reading.Mined)}/{Units.FormatCompact(reading.Amount)}";

    /// <summary>The sortie under way, <c>SORTIE 2/4</c>: the words the pad's card and the panel share.</summary>
    public static string Sortie(SortieReading reading) => $"SORTIE {reading.Current}/{reading.Count}";
}
