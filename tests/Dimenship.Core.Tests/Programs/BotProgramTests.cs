using Dimenship.Core.Content;
using Dimenship.Core.Content.Json;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Programs;

/// <summary>
/// A bot's program in the facilities' language (mining bot programs spec, Decision 2): TARGET and RETURN rules,
/// the words they take, and the default the Extraction Bot ships with.
/// </summary>
public sealed class BotProgramTests
{
    private static readonly ItemId ExtractionBot = new("extraction_bot");

    private static FacilityProgram NearestRock => Shipped.Catalog.Program(new ProgramId("nearest_rock"))!;

    [Test]
    public void NearestRock_Ships_ForTheExtractionBot_AndPrintsAsTheSpecShowsIt()
    {
        Assert.That(NearestRock.For, Is.EqualTo(ProgramFor.OfBot(ExtractionBot)));
        Assert.That(RuleText.Lines(NearestRock, Shipped.Catalog).Select(l => l.Text), Is.EqualTo(new[]
        {
            "RULE 1: RETURN",
            "if this carries cargo",
            "  return to craft",
            "RULE 2: TARGET",
            "if this has no target",
            "  target = nearest rock",
        }));
    }

    [Test]
    public void TheLocksFilter_RoundTripsThroughJson()
    {
        var rules = new[]
        {
            new ProgramRule(RuleKind.Target, new RuleStep[]
            {
                new Branch(new FactHolds(Fact.HasNoTarget),
                    new RuleStep[] { new SetTarget(RockSelector.Nearest, new LocksFilter(Comparison.LessThan, 1)) }, null),
            }),
        };

        var read = ProgramJson.Read(ProgramJson.Write(rules), (path, message) => Assert.Fail($"{path}: {message}"))!;

        Assert.That(read[0].Body[0], Is.EqualTo(rules[0].Body[0]).Using<RuleStep>(SameStep));
        var program = new FacilityProgram(new ProgramId("user:1"), "Spread Out", ProgramFor.OfBot(ExtractionBot), read);
        Assert.That(RuleText.Lines(program, Shipped.Catalog)[^1].Text, Is.EqualTo("  target = nearest rock with locks < 1"));
    }

    [Test]
    public void ATargetStep_IsRefused_InAFactoryProgram()
    {
        var rules = new[] { new ProgramRule(RuleKind.Job, new RuleStep[] { new SetTarget(RockSelector.Nearest, null) }) };

        Assert.That(ProgramCheck.Faults(FacilityType.Factory, rules, Shipped.Catalog.Items, Shipped.Catalog.Schematics.All), Is.Not.Empty);
    }

    [Test]
    public void ANeedCondition_IsRefused_InABotProgram()
    {
        var rules = new[]
        {
            new ProgramRule(RuleKind.Target, new RuleStep[]
            {
                new Branch(new NeedIs(DefaultVessel.BasicMetals, Comparison.GreaterThan, 0),
                    new RuleStep[] { new SetTarget(RockSelector.Nearest, null) }, null),
            }),
        };

        var faults = ProgramCheck.Faults(ProgramFor.OfBot(ExtractionBot), rules, Shipped.Catalog.Items, Shipped.Catalog.Schematics.All);

        Assert.That(faults.Select(f => f.Path), Does.Contain("rules[0].body[0].if"));
    }

    [Test]
    public void ALocksCount_PastEight_IsRefused()
    {
        var rules = new[]
        {
            new ProgramRule(RuleKind.Target, new RuleStep[] { new SetTarget(RockSelector.Farthest, new LocksFilter(Comparison.LessThan, 9)) }),
        };

        Assert.That(ProgramCheck.Faults(ProgramFor.OfBot(ExtractionBot), rules, Shipped.Catalog.Items, Shipped.Catalog.Schematics.All), Is.Not.Empty);
    }

    [Test]
    public void TheRunner_ReachesTheReturn_BeforeTheTarget_WhenCarrying()
    {
        Assert.That(RuleRunner.Run(NearestRock, RuleKind.Return, new Facts(Fact.CarriesCargo)).Step, Is.InstanceOf<ReturnToCraft>());
        Assert.That(RuleRunner.Run(NearestRock, RuleKind.Return, new Facts()).Step, Is.Null);
        Assert.That(RuleRunner.Run(NearestRock, RuleKind.Target, new Facts(Fact.HasNoTarget)).Step,
            Is.EqualTo(new SetTarget(RockSelector.Nearest, null)));
    }

    private static bool SameStep(RuleStep a, RuleStep b) =>
        a is Branch x && b is Branch y
            ? x.If == y.If && x.Then.Count == y.Then.Count && x.Then.Zip(y.Then).All(p => SameStep(p.First, p.Second))
            : a == b;

    private sealed class Facts(params Fact[] holding) : IRuleReadings
    {
        public bool Holds(Fact fact) => holding.Contains(fact);

        public long Need(ItemId item) => 0;

        public long Stock(ItemId item) => 0;

        public int StoragePercentFull => 0;

        public bool StockCovers(ItemId item, int batches) => false;
    }
}
