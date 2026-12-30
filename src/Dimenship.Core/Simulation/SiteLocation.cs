using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>What the location the vessel holds is still worth.</summary>
public enum LocationStanding
{
    /// <summary>A craft may be launched at it.</summary>
    Good,

    /// <summary>A craft is under way there, one still preparing or unloading on its pad included.</summary>
    Taken,

    /// <summary>The trip it was good for is over, whether or not anybody came home.</summary>
    Used,

    /// <summary>Its time ran out and no craft has it.</summary>
    Obsolete,
}

/// <summary>
/// The last location a scan found, as it stands now. <paramref name="ExpiresAtTick"/> is the first tick it is no longer good on, and says
/// nothing of a craft already launched.
/// </summary>
public sealed record LocationReading(StratumId Site, long FoundAtTick, long ExpiresAtTick, LocationStanding Standing);

/// <summary>
/// The one question of what a location a scan found is worth
/// (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>, Decisions 6 and 8), asked by the launch, the snapshot and the tick
/// alike, so that no screen offers a trip the kernel refuses.
/// <para>
/// <b>The standing is read off the mission ledger and never held.</b> A mark that a launch set would have to be cleared by a call-back
/// and by the next find, and one place that forgot would leave a location no craft had used refused for good.
/// </para>
/// </summary>
public static class SiteLocation
{
    /// <summary>
    /// The location held, or null before the first find and on a vessel with no computer.
    /// <para>
    /// The mission that took it is the one to its site, not called back, that left on the tick of the find or after: a command comes after its
    /// tick's work, so a launch on that very tick had these coordinates, and one from before had the ones they replaced. Whether a craft took
    /// it is asked before the time, because a location that runs out while its craft is away is still that craft's.
    /// </para>
    /// </summary>
    public static LocationReading? Of(WorldState state, ContentCatalog catalog)
    {
        if (state.Vessel.Computer?.Found is not { } found || catalog.Stratum(found.Site)?.Scan is not { } scan)
        {
            return null;
        }

        var expires = found.FoundAtTick + scan.GoodForTicks;
        var trip = state.Missions.Missions.LastOrDefault(m =>
            m.Target == found.Site && m.DepartedAtTick >= found.FoundAtTick && m.Phase != MissionPhase.Cancelled);
        var standing = trip is not null ? trip.IsUnderWay ? LocationStanding.Taken : LocationStanding.Used
            : state.Clock.Tick >= expires ? LocationStanding.Obsolete
            : LocationStanding.Good;
        return new LocationReading(found.Site, found.FoundAtTick, expires, standing);
    }

    /// <summary>
    /// The sites a scan can find as the vessel is, in file order: all of them where the scenario has no story locks, and else each that waits for no other, or whose
    /// other's drones the vessel has learned something from (fighter programs spec, Decisions 12 and 20). Nothing found is ever lost, so none leaves the list again.
    /// </summary>
    public static IEnumerable<StratumDefinition> Findable(WorldState state, ContentCatalog catalog) =>
        catalog.SitesToFind.Where(site => IsFindable(site, state, catalog));

    /// <summary>Whether a scan can find it as the vessel is, or it is always there.</summary>
    internal static bool IsFindable(StratumDefinition site, WorldState state, ContentCatalog catalog) =>
        site.Scan?.After is not { } after || !state.StoryLocks
        || ProgramFinds.TaughtBy(catalog.Stratum(after), catalog).Any(id => state.Finds.Any(f => f.Id == id));

    /// <summary>
    /// The site a scan that ends now finds, or null where there is none: the next in file order after the one last found, and round again, so that every site stays
    /// within reach whatever became of the last. In turn and not by chance, or a player could scan three times for the one they are ready for.
    /// </summary>
    public static StratumDefinition? Next(WorldState state, ContentCatalog catalog)
    {
        var sites = Findable(state, catalog).ToList();
        var last = sites.FindIndex(s => s.Id == state.Vessel.Computer?.Found?.Site);
        return sites.Count == 0 ? null : sites[(last + 1) % sites.Count];
    }

    /// <summary>
    /// Why no craft may be launched at <paramref name="site"/> for want of coordinates, in the player's words, or null when one may: a site
    /// with no <see cref="StratumDefinition.Scan"/> is always there. A location at another site is none for this one.
    /// </summary>
    public static string? Refusal(StratumDefinition site, LocationReading? location)
    {
        if (site.Scan is null)
        {
            return null;
        }

        return (location?.Site == site.Id ? location.Standing : (LocationStanding?)null) switch
        {
            null => $"The {site.Label} has not been found. Scan for it on Central Computing.",
            LocationStanding.Good => null,
            LocationStanding.Taken => $"A craft is already on its way to the {site.Label}.",
            LocationStanding.Used => $"The coordinates of the {site.Label} are used. Scan again.",
            LocationStanding.Obsolete => $"The coordinates of the {site.Label} are obsolete. Scan again.",
            _ => throw new ArgumentOutOfRangeException(nameof(location), location!.Standing, "No such standing."),
        };
    }
}
