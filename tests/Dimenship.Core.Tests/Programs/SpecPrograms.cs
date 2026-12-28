using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;

namespace Dimenship.Core.Tests.Programs;

/// <summary>
/// The design's programs built by hand (facility programs spec, <i>The built-in programs</i>), and short
/// names for building others. By hand and not from the shipped file, so the language is held to the design
/// before any content uses it, and the shipped file can be held to these.
/// </summary>
internal static class SpecPrograms
{
    public static readonly ItemId Bulkhead = new("bulkhead");
    public static readonly ItemId Scrap = new("scrap");

    public static readonly FacilityProgram Basic = new(new("basic"), "Basic", FacilityType.Factory, FactoryRules(FullRuns(1)));

    public static readonly FacilityProgram FullLoad = new(new("full_load"), "Full Load", FacilityType.Factory, FactoryRules(All));

    public static readonly FacilityProgram BasicReactor = new(new("basic_reactor"), "Basic Reactor", FacilityType.MatterReactor, new[]
    {
        Job(If(new FactHolds(Fact.HasNoJob),
            new[]
            {
                If(new FactHolds(Fact.HasOrderedWork),
                    new[] { new TakeOrderedWork(FullRuns(10)) },
                    new[]
                    {
                        If(Needed(DefaultVessel.BasicMetals),
                            new[] { new SetJob(DefaultVessel.BasicMetals, UpToNeed(10)) },
                            new[]
                            {
                                If(Needed(DefaultVessel.TechnicalMaterials), new[] { new SetJob(DefaultVessel.TechnicalMaterials, UpToNeed(10)) }),
                            }),
                    }),
            })),
        Load(If(new FactHolds(Fact.JobNeedsMaterial),
            new[]
            {
                If(new FactHolds(Fact.JobIsOrderedWork),
                    new[] { new LoadJob(null) },
                    new[]
                    {
                        If(new StockCovers(DefaultVessel.MatterMix, 1),
                            new[] { new LoadJob(DefaultVessel.MatterMix) },
                            new[]
                            {
                                If(new StockCovers(DefaultVessel.Hydrogen, 1), new[] { new LoadJob(DefaultVessel.Hydrogen) }),
                            }),
                    }),
            })),
    });

    public static readonly FacilityProgram Empty = new(new("empty"), "Empty", FacilityType.MissionDock, Array.Empty<ProgramRule>());

    /// <summary>A miner's default (mining bot programs spec, <i>The two programs</i>).</summary>
    public static readonly FacilityProgram NearestRock = new(new("nearest_rock"), "Nearest Rock", ProgramFor.OfPurpose(new PurposeId("mining")), new[]
    {
        new ProgramRule("Go home", new RuleStep[] { If(new FactHolds(Fact.CarriesCargo), new RuleStep[] { new ReturnToCraft(), new ExitProgram() }) }),
        new ProgramRule("Find", new RuleStep[] { If(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new SetTarget(new TargetKindId("rock"), new TargetStage[] { new SortBy("distance", SortOrder.Low) }) }) }),
    });

    /// <summary>The design's own example of a pad program the player can write.</summary>
    public static readonly FacilityProgram UnloadBelow80 = new(new("unload_below_80"), "Unload below 80", FacilityType.MissionDock, new[]
    {
        new ProgramRule("Unload", new RuleStep[]
        {
            If(new StorageFillIs(Comparison.LessThan, 80), new RuleStep[] { new UnloadThis() }),
        }),
    });

    public static JobSize All => JobSize.All;

    public static JobSize FullRuns(int n) => JobSize.FullRuns(n);

    /// <summary>So much of the product, in milli-units.</summary>
    public static JobSize Amount(long n) => new(SizeKind.Exactly, SizeUnit.Amount, n);

    public static JobSize UpToNeed(int n) => new(SizeKind.UpToNeed, SizeUnit.FullRuns, n);

    /// <summary>What is needed, and at most so much of the product, in milli-units.</summary>
    public static JobSize UpToNeedAmount(long n) => new(SizeKind.UpToNeed, SizeUnit.Amount, n);

    public static NeedIs Needed(ItemId item) => new(item, Comparison.GreaterThan, 0);

    public static Branch If(RuleCondition condition, IReadOnlyList<RuleStep> then, IReadOnlyList<RuleStep>? otherwise = null) =>
        new(condition, then, otherwise);

    public static ProgramRule Job(params RuleStep[] body) => new("Choose a job", body);

    public static ProgramRule Load(params RuleStep[] body) => new("Load for it", body);

    /// <summary>Load for it, Basic's second rule,, which any factory program can use as it stands.</summary>
    public static ProgramRule LoadWhatJobNeeds => Load(If(new FactHolds(Fact.JobNeedsMaterial), new RuleStep[] { new LoadJob(null) }));

    /// <summary>Two full runs of each product, whatever is wanted: a later line overwrites an earlier one, so the last one stands.</summary>
    public static ProgramRule MakesEach(params ItemId[] products) =>
        Job(products.Select(product => new SetJob(product, FullRuns(2))).ToArray());

    /// <summary>
    /// The spec's own program (tasks book their material spec, Decision 6): it makes what its queued work lacks, a part at a
    /// time, the deepest last. A program a player can write; no shipped one holds these lines.
    /// </summary>
    public static ProgramRule[] MakesItsParts => PartsOf(5);

    /// <summary>The same with another most a job: 1 makes the parts of one run before those of the next.</summary>
    public static ProgramRule[] PartsOf(int batches) => new[]
    {
        QueuedWorkFirst,
        new ProgramRule("Modules", new RuleStep[] { If(LacksMaterial, new RuleStep[] { MakesNeeded(DefaultVessel.Module, batches) }) }),
        new ProgramRule("Components", new RuleStep[] { If(LacksMaterial, new RuleStep[] { MakesNeeded(DefaultVessel.Component, batches) }) }),
        LoadWhatJobNeeds,
    };

    /// <summary>The same, and with nothing of its own to do it answers what the others lack.</summary>
    public static ProgramRule[] AnswersNeeds => new[]
    {
        QueuedWorkFirst,
        new ProgramRule("Modules", new RuleStep[]
        {
            If(LacksMaterial, new RuleStep[] { MakesNeeded(DefaultVessel.Module, 5) }),
            If(new FactHolds(Fact.HasNoJob), new RuleStep[] { MakesNeeded(DefaultVessel.Module, 5) }),
        }),
        new ProgramRule("Components", new RuleStep[]
        {
            If(LacksMaterial, new RuleStep[] { MakesNeeded(DefaultVessel.Component, 5) }),
            If(new FactHolds(Fact.HasNoJob), new RuleStep[] { MakesNeeded(DefaultVessel.Component, 5) }),
        }),
        LoadWhatJobNeeds,
    };

    private static FactHolds LacksMaterial => new(Fact.JobLacksMaterial);

    public static ProgramRule QueuedWorkFirst => new("Queue", new RuleStep[]
    {
        If(new FactHolds(Fact.HasNoJob), new RuleStep[] { If(new FactHolds(Fact.HasOrderedWork), new RuleStep[] { new TakeOrderedWork(FullRuns(1)) }) }),
    });

    /// <summary>A line that answers a need, and no more than is needed.</summary>
    public static Branch MakesNeeded(ItemId item, int batches) => If(Needed(item), new RuleStep[] { new SetJob(item, UpToNeed(batches)) });

    /// <summary>
    /// A load line that is never reached, because storage is never more than full, so its room stands on
    /// <see cref="RoomWait.NoLoadRule"/>. Leaving the line out would read the same for that room and be another world for
    /// the rest: a program that cannot load what it makes is never counted as help, whatever its room last said.
    /// </summary>
    public static ProgramRule NeverLoads =>
        Load(If(new StorageFillIs(Comparison.GreaterThan, 100), LoadWhatJobNeeds.Body));

    /// <summary>Basic's rules with another size for queued work.</summary>
    public static ProgramRule[] FactoryRules(JobSize ordered) => new[]
    {
        Job(If(new FactHolds(Fact.HasNoJob), new[] { If(new FactHolds(Fact.HasOrderedWork), new[] { new TakeOrderedWork(ordered) }) })),
        LoadWhatJobNeeds,
    };
}
