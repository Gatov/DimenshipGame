using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Computing;

/// <summary>
/// Every word of the computer's scan and of the location it finds
/// (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>, Decisions 7, 9 and 10), in one place, because the computer's
/// panel and the launch screen name the same site and the same time, and two copies would one day tell the player two.
/// <para>
/// <b>Nothing here says a danger, its limit or how precise the coordinates are</b> (Decision 7). They are the story's reason a location goes out of
/// date, and no jump is any riskier for them, so a figure on a screen would make a careful player wait or give up for nothing. The player reads how
/// long the location is good for, and then that it is not.
/// </para>
/// </summary>
public static class ScanWords
{
    /// <summary>The service's command, and what it reads while a scan is under way too, since there is none to stop one.</summary>
    public const string Scan = "SCAN FOR SITES";

    /// <summary>What a press does, once the story has opened the scan.</summary>
    public const string Does = "Searches the news of a faster stratum for a ship that was lost.";

    /// <summary>The service's state while the scan stands still for want of micro-cores.</summary>
    public const string Waiting = "WAITING";

    /// <summary>Why the button is off while a scan is under way, working or not.</summary>
    public const string OneAtATime = "One scan runs at a time.";

    /// <summary>The tag of a site that has to be found first and is not, or no longer is.</summary>
    public const string NoCoordinates = "NO COORDINATES";

    /// <summary>
    /// The state of a service whose scan is under way: <c>SCANNING 43%</c>, or <see cref="Waiting"/> with no share, since a number that
    /// stands still beside the word SCANNING would read as a game that hangs.
    /// </summary>
    public static ServiceHold UnderWay(ScanReading scan)
    {
        ArgumentNullException.ThrowIfNull(scan);
        return new ServiceHold(
            scan.Runs ? $"SCANNING {Units.FormatPermille(Done(scan) * 1_000 / scan.WorkTicks)}" : Waiting,
            OneAtATime);
    }

    /// <summary>
    /// The line under the service: how much work is left, <c>5:42 LEFT</c>, or what the scan waits for. The wait is worded as a room's is, and ends with
    /// what would free some: the open simulation it names, which can be closed, or else an order to hold.
    /// </summary>
    public static string Progress(ScanReading scan, ComputerReading computer)
    {
        ArgumentNullException.ThrowIfNull(scan);
        ArgumentNullException.ThrowIfNull(computer);
        if (scan.Runs)
        {
            return $"{TripClock.Text(scan.WorkTicks - Done(scan))} LEFT";
        }

        var waiting = WaitText.LacksCores(computer.ResearchNeeds, computer.Free, computer);
        return computer.SimulationOpen ? waiting : $"{waiting}. {SimulationWords.HoldAnOrder}";
    }

    /// <summary>
    /// How long something is good for yet, <c>2:50:00</c>: hours, minutes and seconds, always all three. A location is good for hours, and
    /// <see cref="TripClock.Text"/> would call them 170 minutes.
    /// </summary>
    public static string TimeLeft(long ticks) => string.Create(
        CultureInfo.InvariantCulture,
        $"{ticks / Units.TicksPerHour}:{ticks / Units.TicksPerMinute % 60:00}:{ticks % Units.TicksPerMinute:00}");

    /// <summary><c>EXPIRES IN 2:50:00</c>.</summary>
    public static string Expires(long ticks) => $"EXPIRES IN {TimeLeft(ticks)}";

    /// <summary>What was found: <c>LOST FREIGHTER · COMBAT · 3 TO 5 DRONES</c>, and no drones where none guard it.</summary>
    public static string Site(StratumDefinition site)
    {
        ArgumentNullException.ThrowIfNull(site);
        var named = $"{site.Label.ToUpperInvariant()} · {site.Kind.ToString().ToUpperInvariant()}";
        return site.Field?.Swarm is { } swarm ? $"{named} · {Drones(swarm)}" : named;
    }

    /// <summary>
    /// How many drones may guard a site, <c>3 TO 5 DRONES</c>, or <c>3 DRONES</c> where they never differ. The range its rules allow and never the number of a trip, which nobody aboard knows
    /// before the craft arrives.
    /// </summary>
    public static string Drones(SwarmRules swarm)
    {
        ArgumentNullException.ThrowIfNull(swarm);
        return swarm.Fewest != swarm.Most ? $"{swarm.Fewest} TO {swarm.Most} DRONES"
            : swarm.Most == 1 ? "1 DRONE"
            : $"{swarm.Most} DRONES";
    }

    /// <summary>What a location is still worth at <paramref name="tick"/>. Only a good one has a time: a craft that has left is in no hurry.</summary>
    public static string Worth(LocationReading location, long tick)
    {
        ArgumentNullException.ThrowIfNull(location);
        return location.Standing switch
        {
            LocationStanding.Good => Expires(location.ExpiresAtTick - tick),
            LocationStanding.Taken => "A CRAFT IS ON ITS WAY",
            LocationStanding.Used => "COORDINATES USED",
            LocationStanding.Obsolete => "COORDINATES OBSOLETE",
            _ => throw new ArgumentOutOfRangeException(nameof(location), location.Standing, "No such standing."),
        };
    }

    /// <summary>
    /// The work done, and never all of it: a scan under way has at least the tick that ends it before it. A save may hold more than a scan takes today,
    /// because the length is content, and would else read <c>116%</c>.
    /// </summary>
    private static long Done(ScanReading scan) => Math.Min(scan.Done, scan.WorkTicks - 1);
}
