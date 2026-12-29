using Dimenship.Core.Content;
using Dimenship.ShellModel.Computing;
using Dimenship.ShellModel.Missions;

namespace Dimenship.ShellModel.Launch;

/// <summary>
/// How the launch screen words a trip nobody has flown, one table for its readout, its bar and its stage. A number of the work is exact at a
/// timed site, usual at a rock field and the site's limit at a fight, and three views that each chose the word would one day promise what no launch keeps.
/// <para>
/// <b>Of a fight it says only what the site's rules allow and that it is dangerous</b> (drone swarm spec, Decisions 1 and 17; computer scans spec, Decision
/// 10): the range its drones are drawn from and never how many wait on this trip, which nobody aboard knows, nor an amount of scrap, which would tell the
/// number in kilograms, nor how long a fight takes, from which a player could read off which weapon wins.
/// What it does say is when the craft calls its bots back. That is not the most a trip takes, since one far out has still to fly home.
/// </para>
/// </summary>
public static class TripWords
{
    /// <summary>What a site of a fight is, in the trip's line.</summary>
    public const string Dangerous = "DANGEROUS";

    /// <summary>The caption over the readout.</summary>
    public static string Caption(TripEstimate trip) =>
        trip.ByLimit ? "RECALLED AFTER" : trip.Sampled ? "TYPICAL TRIP" : "TRIP AT ×1";

    /// <summary>The readout: a range at a rock field, the limit at a fight, whose trip has no length to give, and one length elsewhere.</summary>
    public static string Length(TripEstimate trip) => trip.Sampled
        ? $"{TripClock.Text(trip.Typical.Shortest)} TO {TripClock.Text(trip.Typical.Longest)}"
        : TripClock.Text(trip.ByLimit ? trip.Work : trip.Total);

    /// <summary>The readout at <paramref name="speed"/> times the clock: <c>TYPICALLY 0:52 AT ×5</c>.</summary>
    public static string Fast(TripEstimate trip, int speed) =>
        $"{Hedge(trip)}{TripClock.Text((trip.ByLimit ? trip.Work : trip.Total) / speed)} AT ×{speed}";

    /// <summary><c>RECALLED AT 10:00</c>, <c>WORK TYPICALLY 2:12</c>, <c>WORK 3:20</c>.</summary>
    public static string Work(TripEstimate trip) =>
        trip.ByLimit ? $"RECALLED AT {TripClock.Text(trip.Work)}" : $"WORK {Hedge(trip)}{TripClock.Text(trip.Work)}";

    /// <summary>A fight's line under the readout. <paramref name="item"/> is what it may bring, by name and with no amount.</summary>
    public static string FightLine(string crew, TripEstimate trip, SwarmRules swarm, string item) =>
        $"{crew} · {Dangerous} · {ScanWords.Drones(swarm)} · RECALLED AFTER {TripClock.Text(trip.Work)} · HAUL WHAT {item} IT CAN";

    /// <summary>
    /// The two lines under a fight's site in the rail, where a rock field says its haul and its rocks: its drones, and how long its location is good
    /// for yet (<see cref="ILaunchSetup.ExpiresIn"/>), which takes the haul's place because the haul can wait and the time cannot.
    /// </summary>
    public static string FightDetail(SwarmRules swarm, string item, long? expiresIn) =>
        $"{ScanWords.Drones(swarm)}\n{(expiresIn is { } left ? ScanWords.Expires(left) : $"HAULS {item}")}";

    /// <summary>What stands before a rock field's number, which could be read as a promise, with its space.</summary>
    private static string Hedge(TripEstimate trip) => trip.Sampled ? "TYPICALLY " : "";
}
