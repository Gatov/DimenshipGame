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

        public int ArmourPercent => 0;

        public long? TargetDistance => null;

        public bool Any(TargetKindId kind, IReadOnlyList<TargetStage> where) => false;

        public bool? StockCovers(ItemId item, int runs) => Covers;
    }

    private static readonly SetJob Components = new(DefaultVessel.Component, SpecPrograms.FullRuns(1));
    private static readonly SetJob Metals = new(DefaultVessel.BasicMetals, SpecPrograms.FullRuns(1));

    private static FacilityProgram Factory(params ProgramRule[] rules) => new(new ProgramId("t"), "T", FacilityType.Factory, rules);

    private static ProgramRule Rule(string name, params RuleStep[] body) => new(name, body);

    private static IReadOnlyList<ProgramFault> Faults(ProgramFor type, params ProgramRule[] rules) =>
        ProgramCheck.Faults(type, rules, Shipped.Catalog.Items, Shipped.Catalog.Schematics.All, Shipped.Catalog.TargetKinds, Shipped.Catalog.Purposes, Shipped.Catalog.Tactics);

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

    /// <summary>A watch that keeps what it is told, with the actions the cycle had been handed by then.</summary>
    private sealed class Watch(Cycle? cycle = null) : IRunWatch
    {
        public List<string> Paths { get; } = new();

        /// <summary>How many actions the cycle had done as each path was told: one fewer than its place, if told just before.</summary>
        public List<int> DoneBefore { get; } = new();

        public void Reaching(string path)
        {
            Paths.Add(path);
            DoneBefore.Add(cycle?.Done.Count ?? 0);
        }
    }

    /// <summary>A cycle whose every answer is drawn from a seed, so that over enough seeds a program's every reachable action is reached.</summary>
    private sealed class DrawnCycle(int seed) : IProgramCycle
    {
        private readonly Random _random = new(seed);

        public List<RuleStep> Done { get; } = new();

        public void Do(RuleStep action) => Done.Add(action);

        public bool Holds(Fact fact) => _random.Next(2) == 0;

        public long Need(ItemId item) => _random.Next(3) * 1_000_000L;

        public long Stock(ItemId item) => _random.Next(3) * 1_000_000L;

        public int StoragePercentFull => _random.Next(101);

        public int CargoPercentFull => _random.Next(101);

        public int ArmourPercent => _random.Next(101);

        public long? TargetDistance => null;

        public bool Any(TargetKindId kind, IReadOnlyList<TargetStage> where) => false;

        public bool? StockCovers(ItemId item, int runs) => _random.Next(2) == 0;
    }

    /// <summary>A branch taken, one not taken, an else, an else if and an exit, with an action after the exit and a rule below it.</summary>
    private static FacilityProgram Winding(LoadJob load, UnloadThis unload) => Factory(
        Rule("Taken", SpecPrograms.If(new FactHolds(Fact.HasNoJob), new RuleStep[] { Components }), Metals),
        Rule("Not taken", SpecPrograms.If(new FactHolds(Fact.HasNoJob), new RuleStep[] { Metals })),
        Rule("Else", SpecPrograms.If(new FactHolds(Fact.HasOrderedWork), new RuleStep[] { Metals }, new RuleStep[] { load })),
        Rule("Else if", SpecPrograms.If(
            new FactHolds(Fact.HasNoJob),
            new RuleStep[] { Metals },
            new RuleStep[] { SpecPrograms.If(new StorageFillIs(Comparison.LessThan, 50), new RuleStep[] { unload }) })),
        Rule("Exit", Components, new ExitProgram(), Metals),
        Rule("Below", Metals));

    [Test]
    public void AWatch_IsToldThePathOfEveryActionReached_InTheOrderReached()
    {
        var cycle = new Cycle();
        var watch = new Watch(cycle);

        RuleRunner.Run(Winding(new LoadJob(null), new UnloadThis()), cycle, watch);

        Assert.That(watch.Paths, Is.EqualTo(new[]
        {
            "rules[0].body[0].then[0]", "rules[0].body[1]", "rules[2].body[0].else[0]", "rules[3].body[0].else[0].then[0]", "rules[4].body[0]",
        }));
        Assert.That(watch.DoneBefore, Is.EqualTo(new[] { 0, 1, 2, 3, 4 }), "each is told just before the cycle is handed its action");
    }

    [Test]
    public void EveryPathTold_IsThePathTheTextPrintsThatStepAt()
    {
        var reached = 0;
        foreach (var program in Shipped.Catalog.Programs.Append(Winding(new LoadJob(null), new UnloadThis())))
        {
            for (var seed = 0; seed < 40; seed++)
            {
                var cycle = new DrawnCycle(seed);
                var watch = new Watch();

                RuleRunner.Run(program, cycle, watch);

                Assert.That(watch.Paths, Has.Count.EqualTo(cycle.Done.Count), $"{program.Id}, seed {seed}");
                for (var i = 0; i < watch.Paths.Count; i++)
                {
                    Assert.That(ProgramPath.Step(program.Rules, watch.Paths[i]), Is.SameAs(cycle.Done[i]), $"{program.Id}, seed {seed}, {watch.Paths[i]}");
                }

                reached += watch.Paths.Count;
            }
        }

        Assert.That(reached, Is.GreaterThan(Shipped.Catalog.Programs.Count), "the shipped programs reached actions to be told of");
    }

    [Test]
    public void AnActionNotReached_IsNeverTold()
    {
        var watch = new Watch();

        RuleRunner.Run(Winding(new LoadJob(null), new UnloadThis()), new Cycle(), watch);

        Assert.That(watch.Paths, Has.None.StartsWith("rules[1]"), "a branch not taken");
        Assert.That(watch.Paths, Has.None.EqualTo("rules[2].body[0].then[0]"), "the then of a branch whose else was taken");
        Assert.That(watch.Paths, Has.None.EqualTo("rules[3].body[0].then[0]"));
    }

    [Test]
    public void NothingIsToldAfterAnExit()
    {
        var watch = new Watch();

        RuleRunner.Run(Winding(new LoadJob(null), new UnloadThis()), new Cycle(), watch);

        Assert.That(watch.Paths[^1], Is.EqualTo("rules[4].body[0]"));
        Assert.That(watch.Paths, Has.None.EqualTo("rules[4].body[1]"), "an exit is no action, and the cycle is never handed it");
    }

    [Test]
    public void AWatchedRun_EndsAsTheUnwatchedOneDoes()
    {
        foreach (var program in Shipped.Catalog.Programs.Append(Winding(new LoadJob(null), new UnloadThis())))
        {
            for (var seed = 0; seed < 40; seed++)
            {
                var plain = new DrawnCycle(seed);
                var watched = new DrawnCycle(seed);

                var end = RuleRunner.Run(program, plain);
                var seen = RuleRunner.Run(program, watched, new Watch());

                Assert.That((seen.Exited, seen.Unmet), Is.EqualTo((end.Exited, end.Unmet)), $"{program.Id}, seed {seed}");
                Assert.That(watched.Done, Is.EqualTo(plain.Done), $"{program.Id}, seed {seed}");
            }
        }
    }

    [Test]
    public void ARunWithNoWatch_IsTheRunOfTwoArguments()
    {
        var plain = new Cycle();
        var unwatched = new Cycle();
        var program = Winding(new LoadJob(null), new UnloadThis());

        var end = RuleRunner.Run(program, plain);
        var same = RuleRunner.Run(program, unwatched, null);

        Assert.That((same.Exited, unwatched.Done), Is.EqualTo((end.Exited, plain.Done)));
    }
}
