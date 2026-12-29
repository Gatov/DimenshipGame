using Dimenship.Core.Simulation;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The shipped vessel's snapshot with its computer as busy as a test needs. To play to a crowded computer takes an hour of ticks and
/// proves nothing about a word on a screen.
/// </summary>
internal static class Computers
{
    /// <summary>
    /// The shipped computer's 23 micro-cores with <paramref name="inUse"/> of them taken, an open simulation's 8 among those when
    /// one is <paramref name="open"/> and a working <paramref name="scan"/>'s 6.
    /// </summary>
    public static WorldSnapshot With(long inUse, bool open = false, WorldSnapshot? on = null, ScanReading? scan = null)
    {
        var snapshot = on ?? new Vessel().Engine.Snapshot;
        var simulation = open ? 8_000 : 0;
        var research = scan is { Runs: true } ? 6_000 : 0;
        return snapshot with
        {
            Computer = snapshot.Computer! with
            {
                Capacity = 23_000,
                Facilities = inUse - simulation - research - 850,
                Programs = 850,
                Simulation = simulation,
                Scan = scan,
                Research = research,
                SimulationOpen = open,
                SimulationNeeds = 8_000,
                ResearchNeeds = 6_000,
                PowerDraw = 300 + 20 * inUse / 1_000,
            },
        };
    }
}
