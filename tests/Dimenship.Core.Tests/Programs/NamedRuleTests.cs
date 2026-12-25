using System.Text.Json;
using Dimenship.Core.Content;
using Dimenship.Core.Content.Json;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Programs;

/// <summary>
/// A program is named rules run top to bottom like statements, and <c>exit</c> ends the run
/// (<c>docs/superpowers/specs/2026-12-21-named-rules-design.md</c>): the runner, the check, the text and the JSON.
/// </summary>
public class NamedRuleTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>A cycle that records what it was told to do, and whose job flips <c>this has no job</c> as a room's does.</summary>
    private sealed class Cycle : IProgramCycle
    {
        public List<RuleStep> Done { get; } = new();

        public HashSet<Fact> Facts { get; } = new() { Fact.HasNoJob };

        public bool? Covers { get; init; } = true;

        public void Do(RuleStep action)
        {
            Done.Add(action);
            if (action is SetJob)
            {
                Facts.Remove(Fact.HasNoJob);
            }
        }

        public bool Holds(Fact fact) => Facts.Contains(fact);

        public long Need(ItemId item) => 0;

        public long Stock(ItemId item) => 0;

        public int StoragePercentFull => 0;

        public int CargoPercentFull => 0;

        public bool? StockCovers(ItemId item, int batches) => Covers;
    }

    private static readonly SetJob Components = new(DefaultVessel.Component, SpecPrograms.Batches(1));
    private static readonly SetJob Metals = new(DefaultVessel.BasicMetals, SpecPrograms.Batches(1));

    private static FacilityProgram Factory(params ProgramRule[] rules) => new(new ProgramId("t"), "T", FacilityType.Factory, rules);

    private static ProgramRule Rule(string name, params RuleStep[] body) => new(name, body);

    private static IReadOnlyList<ProgramFault> Faults(ProgramFor type, params ProgramRule[] rules) =>
        ProgramCheck.Faults(type, rules, Shipped.Catalog.Items, Shipped.Catalog.Schematics.All, Shipped.Catalog.TargetKinds, Shipped.Catalog.Purposes);

    [Test]
    public void Run_DoesEveryActionReached_InOrder()
    {
        var load = new LoadJob(null);
        var cycle = new Cycle();

        var end = RuleRunner.Run(Factory(Rule("A", Components), Rule("B", Metals), Rule("C", load)), cycle);

        Assert.That(cycle.Done, Is.EqualTo(new RuleStep[] { Components, Metals, load }));
        Assert.That(end.Exited, Is.False);
    }

    [Test]
    public void Exit_EndsTheRun_AndWhatWasDoneStands()
    {
        var cycle = new Cycle();

        var end = RuleRunner.Run(Factory(Rule("A", Components), Rule("B", new ExitProgram()), Rule("C", new LoadJob(null))), cycle);

        Assert.That((end.Exited, cycle.Done.Count), Is.EqualTo((true, 1)));
    }

    [Test]
    public void AConditionReadsWhatAnActionAboveDid()
    {
        var cycle = new Cycle();

        RuleRunner.Run(Factory(Rule("A", Components), Rule("B", SpecPrograms.If(new FactHolds(Fact.HasNoJob), new RuleStep[] { Metals }))), cycle);

        Assert.That(cycle.Done, Is.EqualTo(new RuleStep[] { Components }));
    }

    [Test]
    public void StockForWithNoJob_AddsNothingUnmet()
    {
        var program = Factory(Rule("A", SpecPrograms.If(new StockCovers(DefaultVessel.Hydrogen, 1), new RuleStep[] { new LoadJob(DefaultVessel.Hydrogen) })));

        Assert.That(RuleRunner.Run(program, new Cycle { Covers = null }).Unmet, Is.Empty);
        Assert.That(RuleRunner.Run(program, new Cycle { Covers = false }).Unmet, Has.Count.EqualTo(1));
    }

    [TestCase("", "rules[0].name")]
    [TestCase("A rule name far too long ok", "rules[0].name")]
    [TestCase("a/b", "rules[0].name")]
    public void ARuleName_IsRequired_Short_AndPlain(string name, string path) =>
        Assert.That(Faults(ProgramFor.Of(FacilityType.Factory), Rule(name, Components)).Select(f => f.Path), Is.EqualTo(new[] { path }));

    [Test]
    public void ARuleName_IsItsOwn_InAnyCase() =>
        Assert.That(
            Faults(ProgramFor.Of(FacilityType.Factory), Rule("Find", Components), Rule("FIND", new LoadJob(null))).Select(f => f.Path),
            Is.EqualTo(new[] { "rules[1].name" }));

    [Test]
    public void AStepAfterAnExit_IsRefused() =>
        Assert.That(
            Faults(ProgramFor.Of(FacilityType.Factory), Rule("A", new ExitProgram(), Components)).Select(f => (f.Path, f.Message)),
            Is.EqualTo(new[] { ("rules[0].body[1]", "Nothing after an exit is run.") }));

    [Test]
    public void ARuleAfterAnUnconditionalExit_IsRefused() =>
        Assert.That(
            Faults(ProgramFor.Of(FacilityType.Factory), Rule("A", Components, new ExitProgram()), Rule("B", new LoadJob(null))).Select(f => (f.Path, f.Message)),
            Is.EqualTo(new[] { ("rules[1]", "Nothing after an exit is run.") }));

    [Test]
    public void AnExitUnderAnIf_LeavesTheRulesBelowAlone() =>
        Assert.That(
            Faults(ProgramFor.Of(FacilityType.Factory),
                Rule("A", SpecPrograms.If(new FactHolds(Fact.HasOrderedWork), new RuleStep[] { new ExitProgram() })), Rule("B", Components)),
            Is.Empty);

    [Test]
    public void AJobInABotsProgram_IsRefused() =>
        Assert.That(
            Faults(ProgramFor.OfPurpose(new PurposeId("mining")), Rule("A", Components)).Select(f => (f.Path, f.Message)),
            Is.EqualTo(new[] { ("rules[0].body[0]", "There is no JOB line for a bot.") }));

    [Test]
    public void ABotsQuestionInAFactorysProgram_IsRefused() =>
        Assert.That(
            Faults(ProgramFor.Of(FacilityType.Factory), Rule("A", SpecPrograms.If(new FactHolds(Fact.HasNoTarget), new RuleStep[] { Components })))
                .Select(f => (f.Path, f.Message)),
            Is.EqualTo(new[] { ("rules[0].body[0].if", "A factory cannot ask this.") }));

    [Test]
    public void AJobQuestionAboveEveryJob_IsAllowed() =>
        Assert.That(
            Faults(ProgramFor.Of(FacilityType.Factory),
                Rule("A", SpecPrograms.If(new FactHolds(Fact.JobNeedsMaterial), new RuleStep[] { new LoadJob(null) })), Rule("B", Components)),
            Is.Empty);

    [Test]
    public void ARuleWrittenWithAKind_IsRefused_AtItsRule()
    {
        var failure = Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<IReadOnlyList<RuleDto>>("""[ { "rule": "job", "body": [ { "unload": "this" } ] } ]""", Options));

        Assert.That(failure!.Path, Is.EqualTo("$[0].rule"));
    }

    [Test]
    public void NameAndExit_RoundTrip()
    {
        const string text = """[{"name":"Hold","body":[{"if":"no_job","then":[{"exit":"here"}]}]}]""";
        var paths = new List<string>();

        var rules = ProgramJson.Read(JsonSerializer.Deserialize<IReadOnlyList<RuleDto>>(text, Options), (path, _) => paths.Add(path));

        Assert.That(paths, Is.Empty);
        Assert.That(JsonSerializer.Serialize(ProgramJson.Write(rules!), Options), Is.EqualTo(text));
    }

    [Test]
    public void AnExitOfAnotherWord_IsRefused_AtIt()
    {
        var paths = new List<string>();

        ProgramJson.Read(
            JsonSerializer.Deserialize<IReadOnlyList<RuleDto>>("""[{"name":"Hold","body":[{"exit":"now"}]}]""", Options), (path, _) => paths.Add(path));

        Assert.That(paths, Is.EqualTo(new[] { "rules[0].body[0].exit" }));
    }

    [Test]
    public void ARulesHeading_IsItsNameInCapitals_AndExitReadsEXIT() =>
        Assert.That(
            RuleText.Lines(Factory(Rule("Hold when full", SpecPrograms.If(new StorageFillIs(Comparison.GreaterThan, 90), new RuleStep[] { new ExitProgram() }))),
                Shipped.Catalog).Select(l => l.Text),
            Is.EqualTo(new[] { "HOLD WHEN FULL", "if storage is > 90 % full", "  exit" }));
}
