using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// A small vessel with the shipped Shallow Rift's fields and the shipped bot's numbers (seeded rock field spec, Decisions
/// 2 and 3): one built pad with an 8,000 kg craft hold and two bays, a hangar of miners, and a site 20 ticks away.
/// Its bots mine, so the test builder's Nearest Rock is the program they start on, as shipped, and the
/// world starts on the default seed, so its launches meet the fields the shipped vessel's do.
/// </summary>
internal static class FieldVessel
{
    public static readonly ItemId Miner = new("hauler");
    public static readonly PurposeId Mining = new("mining");
    public static readonly ItemId MatterMix = new("matter_mix");
    public static readonly StorageId PadHold = new("pad_hold");
    public static readonly StorageId Hangar = new("hangar");
    public static readonly ExecutorId Pad = new("pad");
    public static readonly StratumId Rift = new("rift");
    public const long Transit = 20;

    /// <summary>Who flies bays 1 to 3 where a test reads a report in words.</summary>
    private static readonly IReadOnlyDictionary<int, string> Crew = new Dictionary<int, string> { [1] = "HM-K8", [2] = "HM-B3", [3] = "HM-Q2" };

    /// <summary>A line of a report, flown by <see cref="Crew"/>.</summary>
    public static string Text(RunNote note) => RunNoteText.Of(note, Crew);

    /// <summary>What a miner can do: 1,600 kg carried, 200 kg cut a tick, 10 m a tick every tick, 4 ticks of turning.</summary>
    public const long Carries = 1_600_000;

    public const long CutsPerTick = 200_000;

    public const long Acceleration = 10_000;

    public const long TurnTicks = 4;

    /// <summary>What every bot of <see cref="Builder"/>'s hangar is fitted with.</summary>
    public static readonly BotBuild MinerBuild = WorldBuilder.MinerBuild(Miner);

    /// <summary>The Rift's rules. <c>ShippedExpeditionTests</c> holds the shipped content to these.</summary>
    public static readonly FieldRules Field = new(
        new TargetKindId("rock"),
        new long[] { 530_000, 700_000, 920_000, 1_210_000, 1_600_000, 2_110_000, 2_780_000, 3_660_000, 4_800_000 },
        LeastTotal: 16_000_000,
        Fewest: 6,
        Most: 16,
        Near: 40_000,
        Far: 300_000,
        Side: 55_000,
        Gap: 34_000,
        Stand: 20_000,
        UnloadTicks: 2,
        WorkLimit: 600);

    /// <summary>
    /// The work of the default seed's first field: one bot on Nearest Rock, two on it, and two on <see cref="SpreadOut"/>.
    /// From the plan's model of the rules, as the trips of <c>FieldRunTests</c> are.
    /// </summary>
    public const long FirstWork = 217;

    public const long FirstWorkOfTwo = 142;

    public const long FirstWorkSpreadOut = 126;

    public static WorldBuilder Builder(long bots = 2_000) =>
        new WorldBuilder()
            .Miner(Miner, Carries, CutsPerTick, Acceleration, TurnTicks)
            .Item(MatterMix, holdCapacity: 100_000_000)
            .Storage(WorldBuilder.Hold)
            .Storage(PadHold)
            .Storage(Hangar, StorageArchetype.FullHold, new ItemAmount(Miner, bots))
            .Producer(Pad, FacilityType.MissionDock, null, storage: PadHold, craftHold: 8_000_000, hangar: Hangar, craftBays: 2)
            .Stratum(Rift, MissionKind.Mining, Mining, MatterMix, Transit, Field, botLimit: 2);

    /// <summary>The trip from launch to landing: preparation, the flight out, the work and the flight home.</summary>
    public static long Trip(long work) => SimulationEngine.LaunchPreparationTicks + 2 * Transit + work;

    /// <summary>Nearest Rock's Go home, its exit included, and a Find that skips a rock another bot has.</summary>
    public static IReadOnlyList<ProgramRule> SpreadOut => new[]
    {
        new ProgramRule("Go home", new RuleStep[]
        {
            new Branch(new FactHolds(Fact.CarriesCargo), new RuleStep[] { new ReturnToCraft(), new ExitProgram() }, null),
        }),
        new ProgramRule("Find", new RuleStep[]
        {
            new Branch(new FactHolds(Fact.HasNoTarget),
                new RuleStep[] { new SetTarget(new TargetKindId("rock"), new TargetStage[] { new WhereNumber("locks", Comparison.LessThan, 1), new SortBy("distance", SortOrder.Low) }) }, null),
        }),
    };

    /// <summary>A rock straight out from the craft, which a flight reaches without a turn to either side.</summary>
    public static FieldRock RockAt(long metres, long kilograms) => new(new FieldPoint(metres * 1000, 0), kilograms * 1000);

    /// <summary>Adds a program for the miner and answers its id.</summary>
    public static ProgramId Write(SimulationEngine engine, string name, IReadOnlyList<ProgramRule> rules)
    {
        var result = engine.Execute(new AddProgram(ProgramFor.OfPurpose(Mining), name, rules));
        return (result as CommandAccepted)?.Program
            ?? throw new InvalidOperationException((result as CommandRefused)?.Reason ?? "not accepted");
    }

    /// <summary>Advances until the newest mission is delivered, and answers how many ticks that took.</summary>
    public static long UntilDelivered(SimulationEngine engine)
    {
        var mission = engine.State.Missions.Missions[^1];
        var start = engine.State.Clock.Tick;
        while (mission.Phase != MissionPhase.Delivered)
        {
            if (engine.State.Clock.Tick - start > 2_000)
            {
                throw new InvalidOperationException("the trip never landed");
            }

            engine.Advance(1);
        }

        return engine.State.Clock.Tick - start;
    }
}
