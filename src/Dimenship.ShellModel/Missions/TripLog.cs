using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Computing;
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

/// <summary>
/// One trip as the log lists it: when it left, what it was and how it stands, and what its link opens.
/// <paramref name="Simulate"/> says its line also offers a simulation on the field it found
/// (<see cref="TripLog.CanSimulate"/>), which is a second link beside the first and not another kind of <see cref="TripLink"/>:
/// a trip that is home is replayed and simulated both.
/// </summary>
public sealed record TripRow(MissionId Id, long LaunchedAt, string Sentence, TripLink Link, bool Simulate)
{
    /// <summary>
    /// Whether the line offers a simulation that the computer has no room for now (<see cref="SimulationGate"/>): it says so in the
    /// link's place, and there is nothing to press.
    /// </summary>
    public bool SimulateBusy { get; init; }
}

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
        var busy = SimulationGate.Hold(snapshot) is not null;
        return snapshot.Missions
            .Select(m => new TripRow(
                m.Id, m.DepartedAtTick,
                $"{snapshot.LabelOf(m.Dock)} to {EventNews.SiteOf(m, catalog)}, {Standing(m.Phase)}",
                LinkOf(m, catalog),
                CanSimulate(m, snapshot, catalog)))
            .Select(row => row with { SimulateBusy = busy && row.Simulate })
            .ToList();
    }

    /// <summary>
    /// Whether <paramref name="mission"/>'s line offers a simulation (trip simulation spec, Decision 11): its field is
    /// on offer, by <see cref="PastFields.Offers"/> and no test of its own, so the log never offers a field the setup
    /// would not open on. It asks nothing of the site's scene, as a replay's link does: a simulation is set up on the
    /// launch screen, which needs none. Whether the computer has room for one now is another question
    /// (<see cref="SimulationGate"/>), but a vessel with no computer never has, and offers none.
    /// </summary>
    public static bool CanSimulate(MissionState mission, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Computer is not null && PastFields.Offers(mission, catalog);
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
            : MissionPhases.IsHome(mission.Phase) ? TripLink.Replay
            : TripLink.None;
    }

    /// <summary>
    /// The trip an event's line opens: a landing's, and null for every other event. A launch's line opened its trip too, so
    /// the log offered every trip's replay twice. A trip still away is watched from its row in <see cref="Of"/>.
    /// </summary>
    public static (MissionId Id, TripLink Link)? LinkOf(SimEvent e, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(e);
        ArgumentNullException.ThrowIfNull(snapshot);
        return e.Code is EventCode.ExpeditionReturned or EventCode.ExpeditionLost
            && EventNews.MissionOf(e, snapshot) is { } mission
            ? (mission.Id, LinkOf(mission, catalog))
            : null;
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
