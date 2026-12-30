using Dimenship.Core.Content;
using Dimenship.Core.Content.Json;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Programs;

/// <summary>
/// The words a fighter's program gained with the finds (fighter programs spec, Decisions 9 and 22), as the language holds them: <c>if any</c>
/// with its where lines, <c>if target distance</c> and <c>drop target</c>. What each comes to in a fight is <c>FightWordFlightTests</c>'.
/// </summary>
public sealed class FightWordTests
{
    private static readonly TargetKindId Enemy = new("enemy");
    private static readonly ProgramFor Fighters = ProgramFor.OfPurpose(new PurposeId("combat"));
    private static readonly ProgramFor Miners = ProgramFor.OfPurpose(new PurposeId("mining"));

    private static readonly TargetStage Close = new WhereNumber("distance", Comparison.LessThan, 80_000);
    private static readonly TargetStage Far = new WhereNumber("distance", Comparison.GreaterThan, 20_000);
    private static readonly RuleStep Dodge = new SetTactics(new TacticId("break_distance"));

    private static Branch IfAny(params TargetStage[] where) => new(new AnyMatches(Enemy, where), new[] { Dodge }, null);

    private static IReadOnlyList<ProgramRule> Saying(params RuleStep[] steps) => new[] { new ProgramRule("Fly", steps) };

    private static IReadOnlyList<ProgramFault> Faults(ProgramFor type, params RuleStep[] steps) =>
        ProgramCheck.Faults(type, Saying(steps), Shipped.Catalog);

    // --- the tree and its addresses

    [Test]
    public void TwoOfThem_WrittenAlike_AreAlike()
    {
        Assert.That(new AnyMatches(Enemy, new[] { Close }), Is.EqualTo(new AnyMatches(Enemy, new List<TargetStage> { Close })));
        Assert.That(new AnyMatches(Enemy, new[] { Close }), Is.Not.EqualTo(new AnyMatches(Enemy, new[] { Far })));
        Assert.That(new AnyMatches(Enemy, new[] { Close }).GetHashCode(), Is.EqualTo(new AnyMatches(Enemy, new List<TargetStage> { Close }).GetHashCode()));
    }

    [Test]
    public void ThePath_NamesAWhereLine_WhereverItsIfStands()
    {
        var hurt = new Branch(new ArmourIs(Comparison.LessThan, 50), new RuleStep[] { IfAny(Close, Far) }, new RuleStep[] { IfAny(Far) });
        var rules = Saying(hurt);

        Assert.That(ProgramPath.Step(rules, "rules[0].body[0].then[0].stages[1]"), Is.EqualTo(Far));
        Assert.That(ProgramPath.Step(rules, "rules[0].body[0].else[0].stages[0]"), Is.EqualTo(Far));
        Assert.That(ProgramPath.Steps(rules, "rules[0].body[0].stages"), Is.Null, "an if of another question has no where lines");

        var changed = ProgramPath.WithBody(rules, "rules[0].body[0].then[0].stages", new RuleStep[] { Close });
        Assert.That(ProgramPath.Step(changed, "rules[0].body[0].then[0]"), Is.EqualTo(ProgramPath.Step(rules, "rules[0].body[0].then[0]")! is Branch b
            ? b with { If = new AnyMatches(Enemy, new[] { Close }) } : null).Using<RuleStep>(SameStep));
        Assert.That(
            () => ProgramPath.WithBody(rules, "rules[0].body[0].then[0].stages", new[] { Dodge }), Throws.ArgumentException,
            "a tactic is no where line");
    }

    [Test]
    public void EveryStep_IsWalkedInTheOrderTheTextHasThem()
    {
        var rules = Saying(IfAny(Close, Far));

        Assert.That(ProgramPath.All(rules).Select(s => s.Path), Is.EqualTo(new[]
        {
            "rules[0].body[0]", "rules[0].body[0].stages[0]", "rules[0].body[0].stages[1]", "rules[0].body[0].then[0]",
        }));
        Assert.That(RuleText.Lines(new FacilityProgram(new ProgramId("p"), "P", Fighters, rules), Shipped.Catalog).Skip(1).Select(l => l.Path),
            Is.EqualTo(ProgramPath.All(rules).Select(s => s.Path)));
        Assert.That(ProgramPath.Any(rules, s => s == Far), Is.True);
        Assert.That(ProgramPath.Steps(new FacilityProgram(new ProgramId("p"), "P", Fighters, rules)), Is.EqualTo(2),
            "one question however many where lines, as a target is one action");
    }

    // --- the text

    /// <summary>The where lines stand further in than what is done, or the first of them would read as an action.</summary>
    [Test]
    public void TheText_SetsTheWhereLinesFurtherInThanWhatIsDone()
    {
        var program = new FacilityProgram(new ProgramId("p"), "P", Fighters, Saying(
            IfAny(new WhereTag("aims", Comparison.Equal, "this"), Close),
            new Branch(new TargetDistanceIs(Comparison.GreaterThan, 90_000), new RuleStep[] { new DropTarget() }, null)));

        Assert.That(RuleText.Lines(program, Shipped.Catalog).Select(l => l.Text), Is.EqualTo(new[]
        {
            "FLY",
            "if any enemy",
            "    where aims = this",
            "    where distance < 80 m",
            "  tactics = break distance",
            "if target distance is > 90 m",
            "  drop target",
        }));
    }

    // --- the written form

    [Test]
    public void TheJson_RoundTrips()
    {
        var rules = Saying(IfAny(Close), new Branch(new TargetDistanceIs(Comparison.GreaterThan, 90_000), new RuleStep[] { new DropTarget() }, null));
        var written = ProgramJson.Write(rules);

        Assert.That((written[0].Body![0].If, written[0].Body![0].Kind, written[0].Body![0].Stages!.Count), Is.EqualTo(("any", "enemy", 1)));
        Assert.That((written[0].Body![1].If, written[0].Body![1].Compare, written[0].Body![1].Amount), Is.EqualTo(("target_distance", ">", 90_000L)));
        Assert.That(written[0].Body![1].Then![0], Is.EqualTo(new RuleStepDto { Drop = "target" }));
        Assert.That(
            ProgramJson.Read(written, (path, message) => Assert.Fail($"{path}: {message}"))![0].Body, Is.EqualTo(rules[0].Body).Using<RuleStep>(SameStep));
    }

    [Test]
    public void TheJson_RefusesByPath_AMissingKind_AnUnknownWord_AndAFieldOfAnotherWord()
    {
        IReadOnlyList<string> Refused(RuleStepDto step)
        {
            var paths = new List<string>();
            ProgramJson.Read(new[] { new RuleDto { Name = "Fly", Body = new[] { step } } }, (path, _) => paths.Add(path));
            return paths;
        }

        var then = new[] { new RuleStepDto { Exit = "here" } };
        Assert.That(Refused(new RuleStepDto { If = "any", Then = then }), Is.EqualTo(new[] { "rules[0].body[0].kind" }));
        Assert.That(Refused(new RuleStepDto { If = "any", Kind = "enemy", Percent = 3, Then = then }), Is.EqualTo(new[] { "rules[0].body[0].percent" }));
        Assert.That(Refused(new RuleStepDto { If = "armour", Compare = "<", Percent = 3, Kind = "enemy", Then = then }), Is.EqualTo(new[] { "rules[0].body[0].kind" }));
        Assert.That(
            Refused(new RuleStepDto { If = "any", Kind = "enemy", Stages = new[] { new RuleStepDto { Exit = "here" } }, Then = then }),
            Does.Contain("rules[0].body[0].stages[0].exit"));
        Assert.That(Refused(new RuleStepDto { If = "target_distance", Compare = ">", Then = then }), Is.EqualTo(new[] { "rules[0].body[0].amount" }));
        Assert.That(Refused(new RuleStepDto { Drop = "rock" }), Is.EqualTo(new[] { "rules[0].body[0].drop" }));
        Assert.That(Refused(new RuleStepDto { Drop = "target", Return = "craft" }), Is.EqualTo(new[] { "rules[0].body[0]" }));
    }

    // --- the judge

    [Test]
    public void AFightersProgram_MaySayAllThree()
    {
        Assert.That(Faults(Fighters, IfAny(Close)), Is.Empty);
        Assert.That(Faults(Fighters, IfAny()), Is.Empty, "no where line asks whether there is any at all");
        Assert.That(Faults(Fighters, new Branch(new TargetDistanceIs(Comparison.GreaterThan, 90_000), new RuleStep[] { new DropTarget() }, null)), Is.Empty);
    }

    [Test]
    public void AWhereLine_IsHeldAsATargetsIs_AndASortHasNoPlaceThere()
    {
        var sorted = Faults(Fighters, IfAny(Close, new SortBy("distance", SortOrder.Low))).Single();
        Assert.That((sorted.Path, sorted.Message), Is.EqualTo(("rules[0].body[0].stages[1]", "An if any asks whether there is one, so it has nothing to sort.")));
        Assert.That(Faults(Fighters, IfAny(new WhereNumber("load", Comparison.LessThan, 1000))).Single().Path, Is.EqualTo("rules[0].body[0].stages[0].where"));
        Assert.That(
            Faults(Fighters, IfAny(Enumerable.Repeat(Close, ProgramCheck.MostStages + 1).ToArray())).Single().Path,
            Is.EqualTo($"rules[0].body[0].stages[{ProgramCheck.MostStages}]"));
        Assert.That(
            Faults(Fighters, new Branch(new AnyMatches(new TargetKindId("ghost"), Array.Empty<TargetStage>()), new[] { Dodge }, null)).Single().Path,
            Is.EqualTo("rules[0].body[0].kind"));
        Assert.That(
            Faults(Fighters, new Branch(new AnyMatches(new TargetKindId("rock"), Array.Empty<TargetStage>()), new[] { Dodge }, null)).Single().Message,
            Is.EqualTo("A bot for fighting drones cannot target rock."));
    }

    [Test]
    public void ATargetsDistance_IsWholeMetres_AsAWhereDistanceIs()
    {
        string? Wrong(long amount) => Faults(
            Fighters, new Branch(new TargetDistanceIs(Comparison.LessThan, amount), new RuleStep[] { new DropTarget() }, null)).SingleOrDefault()?.Path;

        Assert.That(Wrong(0), Is.Null);
        Assert.That(Wrong(1_500), Is.EqualTo("rules[0].body[0].amount"));
        Assert.That(Wrong(-1_000), Is.EqualTo("rules[0].body[0].amount"));
    }

    /// <summary>They are for work that is a fight. A miner's rock does not aim, and does not slip away.</summary>
    [Test]
    public void AMinersProgram_MaySayNoneOfThem_AndIsToldSoInWords()
    {
        var any = Faults(Miners, new Branch(new AnyMatches(new TargetKindId("rock"), Array.Empty<TargetStage>()), new RuleStep[] { new ExitProgram() }, null)).Single();
        var far = Faults(Miners, new Branch(new TargetDistanceIs(Comparison.GreaterThan, 1000), new RuleStep[] { new ExitProgram() }, null)).Single();
        var drop = Faults(Miners, new DropTarget()).Single();

        Assert.That((any.Path, any.Message), Is.EqualTo(("rules[0].body[0].if", "A bot for mining rocks cannot ask this.")));
        Assert.That((far.Path, far.Message), Is.EqualTo(("rules[0].body[0].if", "A bot for mining rocks cannot ask this.")));
        Assert.That((drop.Path, drop.Message), Is.EqualTo(("rules[0].body[0]", "There is no DROP TARGET line for a bot for mining rocks.")));
    }

    [Test]
    public void AFacilitysProgram_MaySayNoneOfThem()
    {
        foreach (var type in new[] { FacilityType.Factory, FacilityType.MatterReactor, FacilityType.MissionDock })
        {
            Assert.That(Faults(ProgramFor.Of(type), IfAny()).Select(f => f.Path), Does.Contain("rules[0].body[0].if"), $"{type}");
            Assert.That(
                Faults(ProgramFor.Of(type), new Branch(new TargetDistanceIs(Comparison.Equal, 0), new RuleStep[] { new ExitProgram() }, null)).Single().Path,
                Is.EqualTo("rules[0].body[0].if"), $"{type}");
            Assert.That(Faults(ProgramFor.Of(type), new DropTarget()).Single().Message, Does.StartWith("There is no DROP TARGET line for"), $"{type}");
        }
    }

    // --- the runner and the picker

    private sealed class Flier(long? distance, bool any) : IProgramCycle
    {
        public List<RuleStep> Done { get; } = new();

        public (TargetKindId Kind, IReadOnlyList<TargetStage> Where)? Asked { get; private set; }

        public int StoragePercentFull => 0;

        public int CargoPercentFull => 0;

        public int ArmourPercent => 0;

        public long? TargetDistance => distance;

        public bool Any(TargetKindId kind, IReadOnlyList<TargetStage> where)
        {
            Asked = (kind, where);
            return any;
        }

        public bool Holds(Fact fact) => false;

        public long Need(ItemId item) => 0;

        public long Stock(ItemId item) => 0;

        public bool? StockCovers(ItemId item, int runs) => false;

        public void Do(RuleStep action) => Done.Add(action);
    }

    [Test]
    public void TheRunner_AsksTheFlier_AndTakesTheBranchItAnswers()
    {
        var program = new FacilityProgram(new ProgramId("p"), "P", Fighters, Saying(
            new Branch(new AnyMatches(Enemy, new[] { Close }), new[] { Dodge }, new RuleStep[] { new ReturnToCraft() })));
        var some = new Flier(null, any: true);
        var none = new Flier(null, any: false);
        RuleRunner.Run(program, some);
        RuleRunner.Run(program, none);

        Assert.That(some.Asked!.Value.Kind, Is.EqualTo(Enemy));
        Assert.That(some.Asked!.Value.Where, Is.EqualTo(new[] { Close }));
        Assert.That(some.Done, Is.EqualTo(new[] { Dodge }));
        Assert.That(none.Done, Is.EqualTo(new RuleStep[] { new ReturnToCraft() }));
    }

    /// <summary>With no target there is no distance, so every comparison is false: read as 0 it would drop what the flier does not have, or call it near.</summary>
    [Test]
    public void WithNoTarget_EveryComparisonOfItsDistanceIsFalse()
    {
        foreach (var compare in Enum.GetValues<Comparison>())
        {
            var program = new FacilityProgram(new ProgramId("p"), "P", Fighters, Saying(
                new Branch(new TargetDistanceIs(compare, 0), new RuleStep[] { new DropTarget() }, null)));
            var flier = new Flier(null, any: false);
            RuleRunner.Run(program, flier);
            Assert.That(flier.Done, Is.Empty, $"{compare}");
        }

        var far = new Flier(90_001, any: false);
        RuleRunner.Run(new FacilityProgram(new ProgramId("p"), "P", Fighters, Saying(
            new Branch(new TargetDistanceIs(Comparison.GreaterThan, 90_000), new RuleStep[] { new DropTarget() }, null))), far);
        Assert.That(far.Done, Is.EqualTo(new RuleStep[] { new DropTarget() }));
    }

    [Test]
    public void ThePicker_SaysWhetherOnePassesEveryWhere_AndNotEachADifferentOne()
    {
        TargetCandidate Drone(int number, long distance, string aims) =>
            new(number, new Dictionary<string, long> { ["distance"] = distance }, new Dictionary<string, string> { ["aims"] = aims });

        var where = new TargetStage[] { new WhereTag("aims", Comparison.Equal, "this"), Close };

        Assert.That(TargetPicker.Any(where, new[] { Drone(1, 100_000, "this"), Drone(2, 10_000, "friend") }), Is.False);
        Assert.That(TargetPicker.Any(where, new[] { Drone(1, 100_000, "this"), Drone(2, 10_000, "this") }), Is.True);
        Assert.That(TargetPicker.Any(Array.Empty<TargetStage>(), new[] { Drone(1, 1, "nobody") }), Is.True);
        Assert.That(TargetPicker.Any(Array.Empty<TargetStage>(), Array.Empty<TargetCandidate>()), Is.False);
    }

    /// <summary>By what a step's text says: a branch compares its lists by reference, so two read alike are not equal.</summary>
    private static bool SameStep(RuleStep one, RuleStep other) =>
        RuleText.Lines(new FacilityProgram(new ProgramId("p"), "P", Fighters, Saying(one)), Shipped.Catalog)
            .SequenceEqual(RuleText.Lines(new FacilityProgram(new ProgramId("p"), "P", Fighters, Saying(other)), Shipped.Catalog));
}
