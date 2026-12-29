using Dimenship.Core.Content;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The computer's scan for a site (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>, Decisions 2 to 4): the press
/// that starts it, and its work of a tick. Whether it may work is <see cref="CoreUse"/>'s to say.
/// </summary>
public sealed partial class SimulationEngine
{
    /// <summary>
    /// Starts a scan (<see cref="Simulation.StartScan"/>). Too few micro-cores free is no refusal: the scan stands still and goes on by
    /// itself. The running one is asked about last, so that the reasons a press can never help are told before the one that passes.
    /// </summary>
    internal void StartScan()
    {
        if (_cores.Computer is not { } computer)
        {
            throw new ArgumentException("This vessel has no computer.");
        }

        if (Catalog.SiteToFind is null)
        {
            throw new ArgumentException("There is no site to scan for.");
        }

        if (StoryLock.ClosedBy(computer.Scan, State.StoryLocks, State.StoryFlags) is not null)
        {
            throw new ArgumentException("Scanning for sites is closed until the story reaches it.");
        }

        if (State.Vessel.Computer!.ScanDone is not null)
        {
            throw new ArgumentException("A scan is already running.");
        }

        State.Vessel.Computer.ScanDone = 0;
        Snapshot = AfterCommand();
    }

    /// <summary>
    /// A tick of the scan's work, on the reading the tick took as it began. That is the reading the computer's draw was paid by, so a scan
    /// never works on a tick it was not charged for, nor is charged for one it stood still in.
    /// <para>
    /// It always ends in a find, and draws no random number. The find replaces the location held, whatever became of that one. More work
    /// done than a scan takes ends it too: the length is content, and a retune must not leave a scan that can never end.
    /// </para>
    /// </summary>
    private void AdvanceScan(ComputerReading? computer)
    {
        if (computer?.Scan is not { Runs: true } scan)
        {
            return;
        }

        var vessel = State.Vessel.Computer!;
        if (scan.Done < scan.WorkTicks - 1)
        {
            vessel.ScanDone = scan.Done + 1;
            return;
        }

        var site = Catalog.SiteToFind!.Id;
        vessel.Found = new FoundSite(site, State.Clock.Tick);
        vessel.ScanDone = null;
        Emit(EventCategory.Planning, EventCode.SiteFound, site.Value, SimEvent.NoData);
    }
}
