using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// What a fight brought and what it cost (<c>2026-12-29-fighter-programs-worth-writing-design.md</c>, Decision 5): the cargo that landed, what
/// mending what broke takes, and how many bots are gone. A fitting is whole or broken, so parts and bots are the only thing a fight costs, and this is
/// the only score there is.
/// <para>
/// <b>It charges what this trip broke</b>, and not what its bots left with broken, which is on the bill of the trip that broke that. REPAIR plans
/// everything broken on a bot now, so the two are one sum for a bot that left whole. Both are <see cref="JobRecipe"/>'s: a price list here would
/// one day ask for other metal than the factory takes.
/// </para>
/// <para>
/// A bot that is gone has no price: what replaces it, if anything does, is the player's to choose. Nor is the Scrap said that a refit gives back, since
/// the line is of what the repair takes.
/// </para>
/// </summary>
public sealed record FightBill(IReadOnlyList<ItemAmount> Landed, IReadOnlyList<ItemAmount> Repair, int BotsLost)
{
    /// <summary>
    /// The bill of a trip that met a swarm and is home, with its cargo in the hold; null for any other, a mining trip among them, which breaks nothing.
    /// <paramref name="flownBy"/>, asked by a bot's place in the crew, leaves out what the other bots landed, broke and lost.
    /// </summary>
    public static FightBill? Of(MissionState mission, ContentCatalog catalog, Func<int, bool>? flownBy = null)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(catalog);
        if (!MissionPhases.IsHome(mission.Phase) || mission.Run is not { Swarm: not null } run)
        {
            return null;
        }

        var bots = Enumerable.Range(0, run.Bots.Count).Where(bot => flownBy?.Invoke(bot) != false).ToList();
        return new FightBill(
            Sum(bots.Select(bot => new ItemAmount(run.Item, run.LandedBy(bot))).Where(amount => amount.Quantity > 0)),
            Sum(bots.Where(run.ComesHome).SelectMany(RepairOf)),
            bots.Count(bot => !run.ComesHome(bot)));

        // The refit from the bot as it came home to the bot as it left: what goes in is what the trip broke, and a fitting broken before is broken in both.
        IReadOnlyList<ItemAmount> RepairOf(int bot)
        {
            var left = mission.Builds[bot];
            var home = run.Outcomes[bot].Broken.Aggregate(left, (build, part) => build.WithBroken(part.Socket));
            return JobRecipe.Of(catalog, new Refit(mission.Bots[bot], home, left)).Inputs;
        }
    }

    /// <summary>
    /// Whether a fight was won: every drone is down and somebody is left to say so, whatever was gathered after. The one meaning of the word, for a
    /// program's record and a simulation alike, or the two would count one fight differently.
    /// </summary>
    internal static bool IsWon(FieldRun run) => !run.Lost && Enumerable.Range(0, run.Drones.Count).All(drone => run.DroneDownAt(drone) is not null);

    /// <summary>
    /// How much of the swarm's strength the crew took off it, in whole percent rounded down, so that a fight with a drone still flying never reads 100.
    /// A drone's share stops at what it had: two bots may fire at one in the same tick, and what the second did to a drone already down is no damage.
    /// </summary>
    public static int DamagePercent(FieldRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        if (run.Swarm is not { } swarm || run.Drones.Count == 0)
        {
            return 0;
        }

        var taken = Enumerable.Range(1, run.Drones.Count)
            .Sum(drone => Math.Min(swarm.Drone.Strength, run.Shots.Where(shot => !shot.ByDrone && shot.Target == drone).Sum(shot => shot.Damage)));
        return (int)(taken * 100 / (swarm.Drone.Strength * run.Drones.Count));
    }

    /// <summary>
    /// The line a fight's report opens with: <c>WON</c>, or <c>NOT WON · 80 % DAMAGE DEALT</c>, or the same of a lost crew. The percent is the owner's choice
    /// over the drones left (2027-01-01), since two fights that both left one drone may have gone very differently. A won fight gives none: it is always all of it.
    /// </summary>
    internal static ReportLine Verdict(FieldRun run)
    {
        var outcome = SimulationWords.Outcome(run);
        return outcome == SimulationWords.Won
            ? new ReportLine(outcome, null, outcome)
            : new ReportLine($"{outcome} · {DamagePercent(run)} % DAMAGE DEALT", null, outcome);
    }

    /// <summary>The two together, each item once and in the order first met.</summary>
    public FightBill And(FightBill other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return new FightBill(Sum(Landed.Concat(other.Landed)), Sum(Repair.Concat(other.Repair)), BotsLost + other.BotsLost);
    }

    /// <summary>
    /// The bill as a trip's report ends with it, a line each: what landed, who is lost, and what the repair takes.
    /// <c>NOTHING TO REPAIR</c> is said only where nobody is lost, since of a crew that is gone it would read as good news.
    /// </summary>
    public IReadOnlyList<string> Lines(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var lines = new List<string> { Landed.Count == 0 ? "LANDED NOTHING" : $"LANDED {Words(Landed)}" };
        if (BotsLost > 0)
        {
            lines.Add(BotsLost == 1 ? "LOST 1 BOT" : $"LOST {BotsLost} BOTS");
        }

        if (Repair.Count > 0)
        {
            lines.Add($"REPAIRING WHAT BROKE TAKES {Words(Repair)}");
        }
        else if (BotsLost == 0)
        {
            lines.Add("NOTHING TO REPAIR");
        }

        return lines;

        string Words(IReadOnlyList<ItemAmount> amounts) => RunNoteText.List(amounts.Select(Word).ToList());

        string Word(ItemAmount amount)
        {
            var item = catalog.Item(amount.Item) ?? throw new ArgumentException($"There is no item '{amount.Item}'.", nameof(catalog));
            var label = item.Label.ToUpperInvariant();
            return item.Unit == ItemUnit.Kilogram
                ? $"{ItemQuantity.Digits(amount.Quantity)} KG OF {label}"
                : $"{ItemQuantity.Format(item, amount.Quantity)} {label}";
        }
    }

    private static IReadOnlyList<ItemAmount> Sum(IEnumerable<ItemAmount> amounts) =>
        amounts.GroupBy(amount => amount.Item).Select(item => new ItemAmount(item.Key, item.Sum(amount => amount.Quantity))).ToList();
}
