using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The shipped Shallow Rift's runs, worked out by the kernel's own <see cref="SiteRun.Of"/> under the shipped dock: one
/// bot or two, on the shipped Nearest Rock or on Spread Out, the improvement the campaign has the player write.
/// </summary>
internal static class Runs
{
    public static readonly StratumId RiftId = new("shallow_rift");
    public static readonly ItemId Miner = new("extraction_bot");

    public static StratumDefinition Rift => Vessel.Catalog.Stratum(RiftId)!;

    public static FacilityArchetype Dock => Vessel.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!;

    public static FacilityProgram NearestRock => Vessel.Catalog.FirstProgramFor(ProgramFor.OfBot(Miner))!;

    /// <summary>Nearest Rock, but past a rock another bot has targeted.</summary>
    public static FacilityProgram SpreadOut { get; } = new(new ProgramId("user:1"), "Spread Out", ProgramFor.OfBot(Miner), new[]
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
    });

    /// <summary>The Rift flown by <paramref name="bots"/> bots, every one on Spread Out or every one on Nearest Rock.</summary>
    public static SiteRun Of(int bots, bool spread = false) =>
        SiteRun.Of(Rift, Dock, Enumerable.Repeat(new CrewMember(Miner, spread ? SpreadOut : NearestRock), bots).ToList(), Vessel.Catalog);
}
