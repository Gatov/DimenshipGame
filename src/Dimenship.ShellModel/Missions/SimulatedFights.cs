using Dimenship.Core.Content;
using Dimenship.Core.Trips;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// How a number of fights came out, added up: how many were won, how many parts they broke, how many bots they lost and what they landed, in milli-units.
/// <para>
/// <paramref name="Broken"/> counts a lost bot's parts too. Left out, a crew that lost more bots would read as one that broke less.
/// </para>
/// </summary>
public readonly record struct FightTotals(int Fights, int Won, int Broken, int BotsLost, long Landed)
{
    /// <summary>The totals of these runs. What won means is <see cref="FightBill.IsWon"/>'s, as on a program's record.</summary>
    public static FightTotals Of(IReadOnlyList<FieldRun> runs)
    {
        ArgumentNullException.ThrowIfNull(runs);
        return new FightTotals(
            runs.Count,
            runs.Count(FightBill.IsWon),
            runs.Sum(run => run.Outcomes.Sum(outcome => outcome.Broken.Count)),
            runs.Sum(run => Enumerable.Range(0, run.Bots.Count).Count(bot => !run.ComesHome(bot))),
            runs.Sum(run => run.Landed));
    }
}

/// <summary>
/// One crew flown against twenty swarms of the site a past trip fought at (<c>2026-12-29-fighter-programs-worth-writing-design.md</c>, Decision 6).
/// <para>
/// <b>A fight is never flown alone.</b> A site grows two, three or four drones and stands them anywhere, so one result credits no changed line of a program.
/// </para>
/// <para>
/// <b>Every crew meets the same twenty</b> (<see cref="SeedsOf"/>), or two programs would be told apart by their luck. They are worked out outside
/// the world, as every simulation is (<see cref="SimulatedTrip"/>), and take no number of the world's: one drawn for a simulation would change the next real trip.
/// </para>
/// <para>
/// <see cref="Flown"/> is the crew the trip left with over the same twenty, and not the one fight it had: beside a single fight the twenty would say
/// nothing about what the player changed.
/// </para>
/// </summary>
public sealed class SimulatedFights
{
    /// <summary>How many swarms a crew meets, the one the trip met among them. <see cref="SimulationWords"/> says the number in words too.</summary>
    public const int Count = 20;

    private SimulatedFights(PastField field, IReadOnlyList<CopyCrew> inBayOrder, ContentCatalog catalog)
    {
        var seeds = SeedsOf(field);
        AsFlown = RunsOf(SimulatedTrip.AsFlown(field));
        Trips = RunsOf(inBayOrder).Select((run, swarm) => new SimulatedTrip(field, inBayOrder, run, seeds[swarm], this, swarm)).ToList();
        Totals = FightTotals.Of(Trips.Select(trip => trip.Run).ToList());
        Flown = FightTotals.Of(AsFlown);

        List<FieldRun> RunsOf(IReadOnlyList<CopyCrew> crew)
        {
            var members = SimulatedTrip.Members(crew);
            return seeds.Select(seed => FieldRun.Of(field.Site, field.Dock, members, catalog, seed)).ToList();
        }
    }

    /// <summary>The crew's twenty fights, the swarm the trip met first.</summary>
    public IReadOnlyList<SimulatedTrip> Trips { get; }

    /// <summary>The same twenty as the crew of the trip would fight them, as it left.</summary>
    public IReadOnlyList<FieldRun> AsFlown { get; }

    /// <summary>The crew's fights added up.</summary>
    public FightTotals Totals { get; }

    /// <summary><see cref="AsFlown"/> added up.</summary>
    public FightTotals Flown { get; }

    /// <summary>The two totals in one line (<see cref="SimulationWords.Totals"/>).</summary>
    public string Words => SimulationWords.Totals(Totals, Flown);

    /// <summary>The twenty fights of <paramref name="crew"/>, flown in bay order. <paramref name="field"/> has a swarm, and the crew is somebody.</summary>
    public static SimulatedFights Fly(PastField field, IReadOnlyList<CopyCrew> crew, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(crew);
        ArgumentNullException.ThrowIfNull(catalog);
        if (!field.IsFight)
        {
            throw new ArgumentException("There is no swarm at this field.", nameof(field));
        }

        if (crew.Count == 0)
        {
            throw new ArgumentException("A simulation flies at least one copy.", nameof(crew));
        }

        return new SimulatedFights(field, crew.OrderBy(c => c.Bay).ToList(), catalog);
    }

    /// <summary>
    /// The seeds of the twenty: the trip's own, then 1, 2, 3 and on without it. A trip whose own is one of those would otherwise meet that swarm twice, and count
    /// it twice.
    /// </summary>
    public static IReadOnlyList<ulong> SeedsOf(PastField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        return Enumerable.Range(1, Count).Select(seed => (ulong)seed).Where(seed => seed != field.Seed).Take(Count - 1).Prepend(field.Seed).ToList();
    }
}
