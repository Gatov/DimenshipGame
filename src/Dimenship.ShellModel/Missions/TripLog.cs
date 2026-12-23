using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Demo;

namespace Dimenship.ShellModel.Missions;

/// <summary>What a trip's line in the log offers to open (mission replay spec, Decision 3).</summary>
public enum TripLink
{
    /// <summary>Nothing to see: a craft called back never left, and a site with no scene has no picture.</summary>
    None,

    /// <summary>The trip is still away: its pad's live feed.</summary>
    Watch,

    /// <summary>The trip is home: a <see cref="MissionReplay"/> of it.</summary>
    Replay,
}

/// <summary>One trip as the log lists it: when it left, what it was and how it stands, and what its link opens.</summary>
public sealed record TripRow(MissionId Id, long LaunchedAt, string Sentence, TripLink Link);

/// <summary>
/// Every trip of the campaign, for the log's missions filter, and the link a trip's line carries.
/// <para>
/// Read off the mission records and not off the journal. The journal is a window of the last few
/// hundred events of every kind, so a launch's line is pushed out by a couple of hours of routine
/// runs, and a list made from it would lose the very trips a player comes back for; the records are
/// kept for the life of the campaign.
/// </para>
/// </summary>
public static class TripLog
{
    /// <summary>Every trip in the order they were launched, which is the ledger's.</summary>
    public static IReadOnlyList<TripRow> Of(WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        return snapshot.Missions
            .Select(m => new TripRow(
                m.Id, m.DepartedAtTick,
                $"{snapshot.LabelOf(m.Dock)} to {EventNews.SiteOf(m, catalog)}, {Standing(m.Phase)}",
                LinkOf(m, catalog)))
            .ToList();
    }

    /// <summary>What <paramref name="mission"/>'s line opens, as the trip stands now.</summary>
    public static TripLink LinkOf(MissionState mission, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(catalog);
        if (catalog.Stratum(mission.Site) is null || !DemoTimelines.Sites.Contains(mission.Site))
        {
            return TripLink.None;
        }

        return MissionPhases.IsUnderWay(mission.Phase) ? TripLink.Watch
            : mission.Phase == MissionPhase.Delivered ? TripLink.Replay
            : TripLink.None;
    }

    /// <summary>
    /// The trip an event's line opens: a launch's or a landing's, and null for every other event and
    /// for a trip with nothing to open. A launch's line follows its trip, so it reads WATCH while the
    /// craft is away and REPLAY once it is home.
    /// </summary>
    public static (MissionId Id, TripLink Link)? LinkOf(SimEvent e, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(e);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (e.Code is not (EventCode.ExpeditionLaunched or EventCode.ExpeditionReturned)
            || EventNews.MissionOf(e, snapshot) is not { } mission)
        {
            return null;
        }

        var link = LinkOf(mission, catalog);
        return link == TripLink.None ? null : (mission.Id, link);
    }

    private static string Standing(MissionPhase phase) => phase switch
    {
        MissionPhase.Delivered => "home",
        MissionPhase.Cancelled => "cancelled",
        MissionPhase.Lost => "lost",
        MissionPhase.Unloading => "waiting to unload",
        _ => "away",
    };
}
