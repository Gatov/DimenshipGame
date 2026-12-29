using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Launch;

/// <summary>
/// How long a trip like this one usually takes, launch to landing, in ticks: the shortest and the longest of the sample
/// trips once the two at each end are left out, and the middle one.
/// </summary>
public sealed record TripRange(long Shortest, long Middle, long Longest);

/// <summary>
/// A crew flown over twenty fixed sample fields of a site (seeded rock field spec, Decision 9). The launch screen shows
/// a range and not a length, because the field flown is grown by the launch and nobody has seen it: one sample field's
/// length read as a promise the trip then broke. The seeds are fixed, so two crews or two programs differ by themselves
/// and not by their rocks, and nothing is drawn from the world's streams, which looking at the screen must not move.
/// </summary>
public static class TripSamples
{
    /// <summary>The sample fields: seeds 1 to this many.</summary>
    public const int Count = 20;

    /// <summary>
    /// The places, from 0, read off the sorted lengths: the two shortest and the two longest are left out, so one freak
    /// field does not set the range.
    /// </summary>
    private const int Low = 2;

    private const int Mid = 10;

    private const int High = 17;

    /// <summary>
    /// What decides how <paramref name="member"/> flies, as text, for a screen that keeps the flights it has worked out: its bay, since a
    /// bot's dock is part of how far it flies, its frame, each socket and its program. One key for the launch and the simulation, and a socket is
    /// written whole, by its record, since a key that left something out would go on showing a repaired bot the trip it flew damaged. The
    /// program is in it by what it says and not as an object, because a snapshot hands out new objects on ticks that change nothing and the
    /// player can edit a program's rules under the same id while the screen is up.
    /// </summary>
    internal static string KeyOf(CrewMember member, ContentCatalog catalog) =>
        $"{member.Bay} {member.Build.Frame} {string.Join(' ', member.Build.Sockets)}\n{string.Join('\n', RuleText.Lines(member.Program, catalog).Select(l => l.Text))}";

    /// <summary>
    /// The lengths of <paramref name="crew"/>'s trip to <paramref name="site"/> by the kernel's own rules. A timed site
    /// is one length three times, and nothing is flown for it.
    /// </summary>
    public static TripRange Fly(
        StratumDefinition site, FacilityArchetype? dock, IReadOnlyList<CrewMember> crew, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(crew);
        ArgumentNullException.ThrowIfNull(catalog);
        if (site.Field is null)
        {
            var length = TripClock.TripLength(site, SiteWork.Of(site, null));
            return new TripRange(length, length, length);
        }

        var lengths = new long[Count];
        for (var i = 0; i < Count; i++)
        {
            var run = FieldRun.Of(site, dock, crew, catalog, (ulong)(i + 1));
            lengths[i] = TripClock.TripLength(site, SiteWork.Of(site, run));
        }

        Array.Sort(lengths);
        return new TripRange(lengths[Low], lengths[Mid], lengths[High]);
    }
}
