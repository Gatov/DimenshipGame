using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// Runs of the shipped Shallow Rift, worked out by the kernel's own rules under the shipped dock on the field of any seed:
/// one bot or two, on the shipped Nearest Rock or on Spread Out, the improvement the campaign has the player write.
/// </summary>
internal static class Runs
{
    public static readonly StratumId RiftId = DefaultVessel.ShallowRift;
    public static readonly ItemId Miner = DefaultVessel.Hauler;
    public static readonly PurposeId Mining = new("mining");
    public static readonly PurposeId Evidence = new("evidence");

    /// <summary>What a new miner is fitted with: the mining purpose's basic set for its frame.</summary>
    public static BotBuild MinerBuild { get; } = Set(Mining, Miner);

    /// <summary>A miner that is not the basic one, slower and with more room, for a crew of two that are not alike.</summary>
    public static BotBuild SlowBuild { get; } = MinerBuild.With("thruster", new FittingId("compact_thruster"));

    /// <summary>A purpose's basic set on a frame. It throws for a frame whose size takes no tool for the purpose.</summary>
    public static BotBuild Set(PurposeId purpose, ItemId frame) => Shipped.BasicSet(purpose.Value, frame);

    public static StratumDefinition Rift => Vessel.Catalog.Stratum(RiftId)!;

    public static FacilityArchetype Dock => Vessel.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!;

    public static FacilityProgram NearestRock => Vessel.Catalog.FirstProgramFor(ProgramFor.OfPurpose(Mining))!;

    /// <summary>Nearest Rock, but past a rock another bot has targeted.</summary>
    public static FacilityProgram SpreadOut { get; } = new(new ProgramId("user:1"), "Spread Out", ProgramFor.OfPurpose(Mining), FieldVessel.SpreadOut);

    /// <summary>Nearest Rock, but a rock nobody has targeted before one somebody has: Spread Out by a sort.</summary>
    public static FacilityProgram FreeFirst { get; } = SpreadOut with
    {
        Rules = new[] { SpreadOut.Rules[0], FieldVessel.Find(new SortBy("locks", SortOrder.Low), new SortBy("distance", SortOrder.Low)) },
    };

    /// <summary>The seed <see cref="Of(int, bool, ulong)"/> uses when a test does not care which field it is.</summary>
    public const ulong AnySeed = 1;

    /// <summary>The Rift flown by <paramref name="bots"/> bots, every one on Spread Out or every one on Nearest Rock.</summary>
    public static FieldRun Of(int bots, bool spread = false, ulong seed = AnySeed) => Of(bots, spread ? SpreadOut : NearestRock, seed);

    /// <summary>The Rift flown by <paramref name="bots"/> bots on <paramref name="program"/>.</summary>
    public static FieldRun Of(int bots, FacilityProgram program, ulong seed = AnySeed) =>
        FieldRun.Of(Rift, Dock, Enumerable.Repeat(new CrewMember(MinerBuild, program), bots).ToList(), Vessel.Catalog, seed);

    /// <summary>
    /// A moment of <paramref name="run"/>'s work as the panel has it, from the clock's own two readings
    /// (<c>TripClock</c>): the permille and the thousandths past it, both rounded down.
    /// </summary>
    public static (int Permille, int Sub) MomentAt(FieldRun run, long milliTick)
    {
        var moment = milliTick * 1000 / run.WorkTicks;
        return ((int)(moment / 1000), (int)(moment % 1000));
    }
}
