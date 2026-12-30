using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// What the tests read of a replay and no screen does: the halves of a list a view is handed whole, and what a simulation has to say of itself, written
/// here from its run so that its lanes are held to something other than themselves.
/// </summary>
internal static class Replays
{
    /// <summary>The words of <see cref="ReplayReasons.Listed"/>.</summary>
    public static IReadOnlyList<string> Rows(this ReplayReasons reasons, int lane, long ticksFromLaunch) =>
        reasons.Listed(lane, ticksFromLaunch).Select(row => row.Text).ToList();

    /// <summary>What each of those rows is, in their order.</summary>
    public static IReadOnlyList<RowTone> Tones(this ReplayReasons reasons, int lane, long ticksFromLaunch) =>
        reasons.Listed(lane, ticksFromLaunch).Select(row => row.Tone).ToList();

    /// <summary>The comparison with the trip as flown, then the run's own notes, every bot named as a copy.</summary>
    public static IReadOnlyList<string> Report(this SimulatedTrip trip, WorldSnapshot snapshot)
    {
        var names = trip.Crew.ToDictionary(c => c.Bay, c => SimulationWords.Copy(snapshot.Bots.Single(b => b.Id == c.Bot).Name));
        return trip.Run.Report.Select(note => RunNoteText.Of(note, names)).Prepend(trip.Compared).ToList();
    }
}
