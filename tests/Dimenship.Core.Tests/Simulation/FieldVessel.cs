using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// A small vessel with the shipped Shallow Rift's field (mining bot programs spec, Decision 1): one built pad with an
/// 8,000 kg craft hold and two bays, a hangar of Extraction Bots, and a site of eight 2,000 kg rocks 20 ticks away. The
/// bot is named <c>extraction_bot</c>, so the test builder's Nearest Rock is its launch program, as shipped.
/// </summary>
internal static class FieldVessel
{
    public static readonly ItemId Miner = new("extraction_bot");
    public static readonly ItemId MatterMix = new("matter_mix");
    public static readonly StorageId PadHold = new("pad_hold");
    public static readonly StorageId Hangar = new("hangar");
    public static readonly ExecutorId Pad = new("pad");
    public static readonly StratumId Rift = new("rift");
    public const long Transit = 20;

    private static readonly long[] Distances = { 60, 85, 125, 160, 205, 215, 265, 300 };

    public static WorldBuilder Builder(long bots = 2_000) =>
        new WorldBuilder()
            .Item(Miner, holdCapacity: 1_000_000, bot: true, speed: 10_000, targets: new[] { new TargetKindId("rock") })
            .Item(MatterMix, holdCapacity: 100_000_000)
            .Storage(WorldBuilder.Hold)
            .Storage(PadHold)
            .Storage(Hangar, StorageArchetype.FullHold, new ItemAmount(Miner, bots))
            .Producer(Pad, FacilityType.MissionDock, null, storage: PadHold, craftHold: 8_000_000, hangar: Hangar, craftBays: 2)
            .Stratum(Rift, MissionKind.Mining, new[] { new ItemAmount(Miner, 1_000) }, new ItemAmount(MatterMix, 16_000_000),
                Transit, new RockField(new TargetKindId("rock"), Distances.Select(d => new Rock(d * 1000, 2_000_000)).ToList(), 16, 2, 600), botLimit: 2);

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

    /// <summary>Adds a program for the miner and answers its id.</summary>
    public static ProgramId Write(SimulationEngine engine, string name, IReadOnlyList<ProgramRule> rules)
    {
        var result = engine.Execute(new AddProgram(ProgramFor.OfBot(Miner), name, rules));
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
