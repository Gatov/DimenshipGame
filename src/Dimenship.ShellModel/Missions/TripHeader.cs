using System.Globalization;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// A field trip's progress as words, <c>2/4 ROCKS · 4,000/8,000</c>, from <see cref="MissionProgress"/>: one wording
/// for the pad's card (<c>WORKING · 2/4 ROCKS · 4,000/8,000</c>) and the Missions feed's header, so the two never count a
/// craft's rocks differently (mining bot programs spec, Decision 9). The phase word and the alarm are the caller's, as
/// they were beside the sorties this replaced.
/// <para>
/// The crew is not named: the rocks a run cuts are counted whoever cut them, and the lanes on the scene show how many
/// bots fly. Quantities are whole units grouped by thousands, with any fraction kept, so 8,000 kg reads as the
/// economy's measure does.
/// </para>
/// </summary>
public static class TripHeader
{
    /// <summary>The rocks cut of those the run cuts, and what has landed in the craft of what it lands.</summary>
    public static string Progress(RunProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        var rocks = progress.Rocks == 1 ? "ROCK" : "ROCKS";
        return $"{progress.RocksCut}/{progress.Rocks} {rocks} · {Grouped(progress.Landed)}/{Grouped(progress.Hold)}";
    }

    /// <summary><c>4,000</c> for 4,000,000 milli-units, <c>1.5</c> for 1,500: the whole part grouped, the fraction compact.</summary>
    private static string Grouped(long milliUnits)
    {
        var compact = Units.FormatCompact(milliUnits);
        var point = compact.IndexOf('.');
        var whole = point < 0 ? compact : compact[..point];
        var grouped = long.Parse(whole, CultureInfo.InvariantCulture).ToString("N0", CultureInfo.InvariantCulture);
        return point < 0 ? grouped : grouped + compact[point..];
    }
}
