using Dimenship.Core.Content;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The computer's scan for a site (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>, Decisions 2 to 4): the press
/// that starts it, and its work of a tick. Whether it may work is <see cref="CoreUse"/>'s to say, and what the find is worth
/// <see cref="SiteLocation"/>'s.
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

        if (SiteLocation.Next(State, Catalog) is null)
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
    /// It always ends in a find, of the site next in turn as it ends (<see cref="SiteLocation.Next"/>), and draws no random number. The find replaces the location held, whatever became of that one. More work
    /// done than a scan takes ends it too: the length is content, and a retune must not leave a scan that can never end.
    /// </para>
    /// <para>
    /// The location held is asked about last, with a scan or without one, so that a find on the tick the old one runs out has taken its
    /// place and nothing is said of the old. It is told on that one tick and only while no craft took it.
    /// </para>
    /// </summary>
    private void AdvanceScan(ComputerReading? reading)
    {
        if (State.Vessel.Computer is not { } computer)
        {
            return;
        }

        var now = State.Clock.Tick;
        if (reading?.Scan is { Runs: true } scan)
        {
            if (scan.Done < scan.WorkTicks - 1)
            {
                computer.ScanDone = scan.Done + 1;
            }
            else
            {
                var site = SiteLocation.Next(State, Catalog)!.Id;
                computer.Found = new FoundSite(site, now);
                computer.ScanDone = null;
                Emit(EventCategory.Planning, EventCode.SiteFound, site.Value, SimEvent.NoData);
            }
        }

        if (SiteLocation.Of(State, Catalog) is { Standing: LocationStanding.Obsolete } location && location.ExpiresAtTick == now)
        {
            Emit(EventCategory.Planning, EventCode.LocationObsolete, location.Site.Value, SimEvent.NoData);
        }
    }
}
