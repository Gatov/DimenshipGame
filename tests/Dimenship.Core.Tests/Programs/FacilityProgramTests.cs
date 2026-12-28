using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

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

/// <summary>
/// The language of a facility's program (facility programs spec, Decisions 1 to 6): what it reads as, what
/// it comes to for a set of readings, and what is refused before it can run. The text is the design's own,
/// word for word, because the player is promised that what is shown is what runs.
/// </summary>
public class FacilityProgramTests
{
    /// <summary>A cycle whose readings are fixed: it records each action reached and changes nothing they read.</summary>
    private sealed class Readings : IProgramCycle
    {
        public List<RuleStep> Done { get; } = new();

        public void Do(RuleStep action) => Done.Add(action);

        public HashSet<Fact> Facts { get; init; } = new();

        public Dictionary<ItemId, long> NeedOf { get; init; } = new();

        public Dictionary<ItemId, long> StockOf { get; init; } = new();

        public HashSet<ItemId> Covered { get; init; } = new();

        public int StoragePercentFull { get; init; }

        public int CargoPercentFull => 0;

        public int ArmourPercent => 0;

        public bool Holds(Fact fact) => Facts.Contains(fact);

        public long Need(ItemId item) => NeedOf.GetValueOrDefault(item);

        public long Stock(ItemId item) => StockOf.GetValueOrDefault(item);

        public bool? StockCovers(ItemId item, int runs) => Covered.Contains(item);
    }

    private static string[] Text(FacilityProgram program) =>
        RuleText.Lines(program, Shipped.Catalog).Select(l => l.Text).ToArray();

    private static string TextOf(FacilityType type, RuleStep step) =>
        Text(new FacilityProgram(new("t"), "T", type, new[] { new ProgramRule("T", new[] { step }) }))[1];

    [Test]
    public void TheReactorsProgram_ReadsAsTheDesignWritesIt() =>
        Assert.That(Text(SpecPrograms.BasicReactor), Is.EqualTo(new[]
        {
            "CHOOSE A JOB",
            "if this has no job",
            "  if this has queued work",
            "    job = next queued work, 10 full runs",
            "  else if need Basic Metals > 0",
            "    job = Basic Metals, min(need, 10 full runs)",
            "  else if need Technical Materials > 0",
            "    job = Technical Materials, min(need, 10 full runs)",
            "LOAD FOR IT",
            "if job needs material",
            "  if job is queued work",
            "    load what job needs",
            "  else if storage has Matter Mix for 1 run",
            "    load Matter Mix for job",
            "  else if storage has Void Dust for 1 run",
            "    load Void Dust for job",
        }));

    [Test]
    public void AProgramThatMakesItsParts_ReadsAsTheDesignWritesIt() =>
        Assert.That(Text(new FacilityProgram(new("parts"), "Makes its parts", FacilityType.Factory, SpecPrograms.MakesItsParts)).Skip(4), Is.EqualTo(new[]
        {
            "MODULES",
            "if job lacks material",
            "  if need Robot Modules > 0",
            "    job = Robot Modules, min(need, 5 full runs)",
            "COMPONENTS",
            "if job lacks material",
            "  if need Components > 0",
            "    job = Components, min(need, 5 full runs)",
            "LOAD FOR IT",
            "if job needs material",
            "  load what job needs",
        }));

    [Test]
    public void TheFactorysPrograms_ReadAsTheDesignWritesThem()
    {
        Assert.That(Text(SpecPrograms.Basic), Is.EqualTo(new[]
        {
            "CHOOSE A JOB",
            "if this has no job",
            "  if this has queued work",
            "    job = next queued work, 1 full run",
            "LOAD FOR IT",
            "if job needs material",
            "  load what job needs",
        }));
        Assert.That(Text(SpecPrograms.FullLoad)[3], Is.EqualTo("    job = next queued work, all"));
    }

    [Test]
    public void APadsProgram_ReadsAsTheDesignWritesIt_AndOneWithNoRulesSaysSo()
    {
        Assert.That(Text(SpecPrograms.UnloadBelow80), Is.EqualTo(new[] { "UNLOAD", "if storage is < 80 % full", "  unload this" }));
        Assert.That(Text(SpecPrograms.Empty), Is.EqualTo(new[] { "(no rules)" }));
    }

    [Test]
    public void EveryOtherWord_HasItsText()
    {
        var nothing = Array.Empty<RuleStep>();
        string Condition(RuleCondition condition) => TextOf(FacilityType.Factory, new Branch(condition, nothing, null));

        Assert.Multiple(() =>
        {
            Assert.That(Condition(new StockCovers(DefaultVessel.MatterMix, 2)), Is.EqualTo("if storage has Matter Mix for 2 runs"));
            Assert.That(Condition(new StockIs(SpecPrograms.Bulkhead, Comparison.LessThan, 10_000)), Is.EqualTo("if storage has Bulkheads < 10"));
            Assert.That(Condition(new StockIs(DefaultVessel.MatterMix, Comparison.GreaterOrEqual, 500_000)), Is.EqualTo("if storage has Matter Mix >= 500 kg"));
            Assert.That(Condition(new StockIs(DefaultVessel.MatterMix, Comparison.NotEqual, 0)), Is.EqualTo("if storage has Matter Mix != 0"));
            Assert.That(Condition(new NeedIs(DefaultVessel.Component, Comparison.Equal, 3_000)), Is.EqualTo("if need Components = 3"));
            Assert.That(Condition(new StorageFillIs(Comparison.LessOrEqual, 5)), Is.EqualTo("if storage is <= 5 % full"));
            Assert.That(
                TextOf(FacilityType.Factory, new SetJob(SpecPrograms.Bulkhead, SpecPrograms.FullRuns(2))),
                Is.EqualTo("job = Bulkheads, 2 full runs"));
            Assert.That(
                TextOf(FacilityType.Factory, new SetJob(DefaultVessel.Component, SpecPrograms.Amount(4_000))),
                Is.EqualTo("job = Components, 4"));
            Assert.That(
                TextOf(FacilityType.MatterReactor, new SetJob(DefaultVessel.BasicMetals, SpecPrograms.UpToNeedAmount(250_000))),
                Is.EqualTo("job = Basic Metals, min(need, 250 kg)"));
        });
    }

    [Test]
    public void AnElse_WithMoreThanOneIfInIt_IsWrittenAsAnElse()
    {
        var program = SpecPrograms.UnloadBelow80 with
        {
            Rules = new[]
            {
                new ProgramRule("Unload", new RuleStep[]
                {
                    SpecPrograms.If(new StorageFillIs(Comparison.LessThan, 80), new RuleStep[] { new UnloadThis() }, new RuleStep[] { new UnloadThis() }),
                }),
            },
        };

        var lines = RuleText.Lines(program, Shipped.Catalog);

        Assert.That(lines.Select(l => l.Text), Is.EqualTo(new[] { "UNLOAD", "if storage is < 80 % full", "  unload this", "else", "  unload this" }));
        Assert.That(lines.Select(l => l.Path), Is.EqualTo(new[]
        {
            "rules[0]", "rules[0].body[0]", "rules[0].body[0].then[0]", string.Empty, "rules[0].body[0].else[0]",
        }));
    }

    [Test]
    public void EveryLinesPath_LeadsBackToItsStep_AndTheJobsLineIsFound()
    {
        var lines = RuleText.Lines(SpecPrograms.BasicReactor, Shipped.Catalog);

        var technical = RuleText.LineOfJob(SpecPrograms.BasicReactor, lines, DefaultVessel.TechnicalMaterials);
        Assert.That(technical, Is.EqualTo(7));
        Assert.That(
            ProgramPath.Step(SpecPrograms.BasicReactor.Rules, lines[technical!.Value].Path),
            Is.EqualTo(new SetJob(DefaultVessel.TechnicalMaterials, SpecPrograms.UpToNeed(10))));
        Assert.That(RuleText.LineOfJob(SpecPrograms.BasicReactor, lines, null), Is.EqualTo(3));
        Assert.That(RuleText.LineOfJob(SpecPrograms.BasicReactor, lines, DefaultVessel.Component), Is.Null);
    }

    [Test]
    public void ABodyIsReplacedByItsPath_AndNothingElseMoves()
    {
        var rules = SpecPrograms.BasicReactor.Rules;
        const string Path = "rules[0].body[0].then[0].else[0].then";

        var changed = ProgramPath.WithBody(rules, Path, new RuleStep[] { new SetJob(DefaultVessel.BasicMetals, SpecPrograms.FullRuns(3)) });

        var text = Text(SpecPrograms.BasicReactor with { Rules = changed });
        var expected = Text(SpecPrograms.BasicReactor);
        expected[5] = "    job = Basic Metals, 3 full runs";
        Assert.That(text, Is.EqualTo(expected));
        Assert.That(ProgramPath.Steps(rules, Path), Has.Count.EqualTo(1));
        Assert.That(ProgramPath.Steps(rules, "rules[0].body[4].then"), Is.Null);
        Assert.That(ProgramPath.Step(rules, "rules[7].body[0]"), Is.Null);
    }

    [Test]
    public void TheRunner_DoesEveryActionItReaches_InOrder()
    {
        var idle = new Readings
        {
            Facts = { Fact.HasNoJob },
            NeedOf = { [DefaultVessel.TechnicalMaterials] = 1 },
        };
        RuleRunner.Run(SpecPrograms.BasicReactor, idle);
        Assert.That(idle.Done, Is.EqualTo(new RuleStep[] { new SetJob(DefaultVessel.TechnicalMaterials, SpecPrograms.UpToNeed(10)) }));

        var chosen = new Readings { Facts = { Fact.JobNeedsMaterial }, Covered = { DefaultVessel.Hydrogen } };
        var end = RuleRunner.Run(SpecPrograms.BasicReactor, chosen);
        Assert.That(chosen.Done, Is.EqualTo(new RuleStep[] { new LoadJob(DefaultVessel.Hydrogen) }));
        Assert.That(end.Unmet, Is.EqualTo(new[] { new StockCovers(DefaultVessel.MatterMix, 1) }));
    }

    [Test]
    public void WhenNoSourceIsThere_TheRunnerSaysWhichWereAsked()
    {
        var readings = new Readings { Facts = { Fact.JobNeedsMaterial } };
        var end = RuleRunner.Run(SpecPrograms.BasicReactor, readings);

        Assert.That(readings.Done, Is.Empty);
        Assert.That(end.Unmet.Select(u => u.Item), Is.EqualTo(new[] { DefaultVessel.MatterMix, DefaultVessel.Hydrogen }));
    }

    [Test]
    public void ABranchTaken_IsNotLeftForItsElse_ButTheNextRuleIsRead()
    {
        var bulkheads = new SetJob(SpecPrograms.Bulkhead, SpecPrograms.FullRuns(2));
        var components = new SetJob(DefaultVessel.Component, SpecPrograms.FullRuns(1));
        var program = SpecPrograms.Basic with
        {
            Rules = new[]
            {
                SpecPrograms.Job(SpecPrograms.If(
                    new FactHolds(Fact.HasNoJob),
                    new[] { SpecPrograms.If(SpecPrograms.Needed(DefaultVessel.Module), new[] { bulkheads }) },
                    new[] { bulkheads })),
                SpecPrograms.Job(components),
            },
        };

        var readings = new Readings { Facts = { Fact.HasNoJob } };
        RuleRunner.Run(program, readings);
        Assert.That(readings.Done, Is.EqualTo(new RuleStep[] { components }));
    }

    [TestCase(Comparison.LessThan, 9, true)]
    [TestCase(Comparison.LessThan, 10, false)]
    [TestCase(Comparison.LessOrEqual, 10, true)]
    [TestCase(Comparison.Equal, 10, true)]
    [TestCase(Comparison.NotEqual, 10, false)]
    [TestCase(Comparison.GreaterOrEqual, 10, true)]
    [TestCase(Comparison.GreaterThan, 10, false)]
    public void EveryComparison_IsReadAsItIsWritten(Comparison compare, int has, bool runs)
    {
        var program = SpecPrograms.UnloadBelow80 with
        {
            Rules = new[]
            {
                new ProgramRule("Unload", new RuleStep[]
                {
                    SpecPrograms.If(new StockIs(DefaultVessel.MatterMix, compare, 10), new RuleStep[] { new UnloadThis() }),
                }),
            },
        };
        var readings = new Readings { StockOf = { [DefaultVessel.MatterMix] = has } };

        RuleRunner.Run(program, readings);
        Assert.That(readings.Done.Contains(new UnloadThis()), Is.EqualTo(runs));
    }

    private static IReadOnlyList<ProgramFault> Faults(FacilityType type, params ProgramRule[] rules) =>
        ProgramCheck.Faults(type, rules, Shipped.Catalog.Items, Shipped.Catalog.Schematics.All, Shipped.Catalog.TargetKinds, Shipped.Catalog.Purposes);

    [Test]
    public void TheDesignsPrograms_AndOneWithNoRules_HaveNoFault() => Assert.Multiple(() =>
    {
        foreach (var program in new[]
                 {
                     SpecPrograms.Basic, SpecPrograms.FullLoad, SpecPrograms.BasicReactor, SpecPrograms.Empty, SpecPrograms.UnloadBelow80,
                 })
        {
            Assert.That(Faults(program.For.Facility!.Value, program.Rules.ToArray()), Is.Empty, program.Label);
        }

        Assert.That(Faults(FacilityType.Factory, SpecPrograms.MakesItsParts), Is.Empty, "a factory may ask what its job lacks");
        Assert.That(
            Faults(FacilityType.MatterReactor, SpecPrograms.Load(SpecPrograms.If(new FactHolds(Fact.JobLacksMaterial), new RuleStep[] { new ExitProgram() }))),
            Is.Empty, "and so may a reactor");
        Assert.That(Faults(FacilityType.Factory), Is.Empty, "a factory's program may have no rules");
        Assert.That(Faults(FacilityType.MatterReactor), Is.Empty, "a reactor's program may have no rules");
        Assert.That(
            Faults(FacilityType.MatterReactor, SpecPrograms.Load(new LoadJob(SpecPrograms.Scrap))), Is.Empty, "Scrap is asked for by name");
    });

    private static IEnumerable<TestCaseData> Wrong()
    {
        TestCaseData Case(string name, string path, FacilityType type, params ProgramRule[] rules) =>
            new TestCaseData(path, type, rules).SetArgDisplayNames(name);

        var empty = Array.Empty<RuleStep>();
        var press = new SetJob(DefaultVessel.Component, SpecPrograms.FullRuns(1));
        var factory = FacilityType.Factory;
        var pad = FacilityType.MissionDock;
        ProgramRule Unload(RuleCondition condition) =>
            new("Unload", new RuleStep[] { SpecPrograms.If(condition, new RuleStep[] { new UnloadThis() }) });
        ProgramRule JobIf(RuleCondition condition) => SpecPrograms.Job(SpecPrograms.If(condition, new RuleStep[] { press }));

        yield return Case("an empty rule", "rules[0].body", factory, SpecPrograms.Job());
        yield return Case("an empty then", "rules[0].body[0].then", factory, SpecPrograms.Job(SpecPrograms.If(new FactHolds(Fact.HasNoJob), empty)));
        yield return Case("an empty else", "rules[0].body[0].else", factory,
            SpecPrograms.Job(SpecPrograms.If(new FactHolds(Fact.HasNoJob), new RuleStep[] { press }, empty)));
        yield return Case("an unload in a factory's", "rules[1].body[0].then[0]", factory, SpecPrograms.LoadWhatJobNeeds, SpecPrograms.UnloadBelow80.Rules[0]);
        yield return Case("a load in a pad's", "rules[0].body[0]", pad, SpecPrograms.Load(new LoadJob(null)));
        yield return Case("a name taken", "rules[1].name", factory, SpecPrograms.LoadWhatJobNeeds, SpecPrograms.LoadWhatJobNeeds);
        yield return Case("a step after an exit", "rules[0].body[1]", factory, SpecPrograms.Job(new ExitProgram(), press));
        yield return Case("a fact in a pad's", "rules[0].body[0].if", pad, Unload(new FactHolds(Fact.HasNoJob)));
        yield return Case("what the job lacks in a pad's", "rules[0].body[0].if", pad, Unload(new FactHolds(Fact.JobLacksMaterial)));
        yield return Case("need in a pad's", "rules[0].body[0].if", pad, Unload(SpecPrograms.Needed(DefaultVessel.Component)));
        yield return Case("stock for runs in a pad's", "rules[0].body[0].if", pad, Unload(new StockCovers(DefaultVessel.MatterMix, 1)));
        yield return Case("a product it cannot make", "rules[0].body[0].item", factory,
            SpecPrograms.Job(new SetJob(DefaultVessel.BasicMetals, SpecPrograms.FullRuns(1))));
        yield return Case("a bot", "rules[0].body[0].item", factory,
            SpecPrograms.Job(new SetJob(DefaultVessel.Hauler, SpecPrograms.FullRuns(1))));
        yield return Case("a material nothing takes", "rules[0].body[0].item", factory, SpecPrograms.Load(new LoadJob(DefaultVessel.Hydrogen)));
        yield return Case("stock of a material nothing takes", "rules[0].body[0].item", factory,
            SpecPrograms.Load(SpecPrograms.If(new StockCovers(DefaultVessel.Hydrogen, 1), new RuleStep[] { new LoadJob(null) })));
        yield return Case("an item there is none of", "rules[0].body[0].item", factory, JobIf(SpecPrograms.Needed(new ItemId("nothing"))));
        yield return Case("all of a product", "rules[0].body[0].size", factory, SpecPrograms.Job(press with { Size = SpecPrograms.All }));
        yield return Case("queued work up to need", "rules[0].body[0].size", factory, SpecPrograms.Job(new TakeOrderedWork(SpecPrograms.UpToNeed(1))));
        yield return Case("no runs", "rules[0].body[0].fullRuns", factory, SpecPrograms.Job(press with { Size = SpecPrograms.FullRuns(0) }));
        yield return Case("100 full runs", "rules[0].body[0].fullRuns", factory, SpecPrograms.Job(press with { Size = SpecPrograms.FullRuns(100) }));
        yield return Case("a job for nothing", "rules[0].body[0].amount", factory, SpecPrograms.Job(press with { Size = SpecPrograms.Amount(0) }));
        yield return Case("half a piece", "rules[0].body[0].amount", factory, SpecPrograms.Job(press with { Size = SpecPrograms.Amount(1_500) }));
        yield return Case("a job for too much", "rules[0].body[0].amount", factory,
            SpecPrograms.Job(press with { Size = SpecPrograms.UpToNeedAmount(ProgramCheck.MostAmount + 1_000) }));
        yield return Case("queued work in an amount", "rules[0].body[0].amount", factory, SpecPrograms.Job(new TakeOrderedWork(SpecPrograms.Amount(4_000))));
        yield return Case("stock for 100 runs", "rules[0].body[0].runs", factory,
            SpecPrograms.Load(SpecPrograms.If(new StockCovers(DefaultVessel.BasicMetals, 100), new RuleStep[] { new LoadJob(null) })));
        yield return Case("101 %", "rules[0].body[0].percent", pad, Unload(new StorageFillIs(Comparison.LessThan, 101)));
        yield return Case("less than none", "rules[0].body[0].amount", pad, Unload(new StockIs(DefaultVessel.MatterMix, Comparison.LessThan, -1_000)));
        yield return Case("too much", "rules[0].body[0].amount", pad,
            Unload(new StockIs(DefaultVessel.MatterMix, Comparison.LessThan, ProgramCheck.MostAmount + 1_000)));
        yield return Case("half a kilogram", "rules[0].body[0].amount", pad, Unload(new StockIs(DefaultVessel.MatterMix, Comparison.LessThan, 500)));
        yield return Case("11 rules", "rules[10]", factory,
            Enumerable.Range(1, 11).Select(i => SpecPrograms.LoadWhatJobNeeds with { Name = $"Load {i}" }).ToArray());
        yield return Case("101 steps", "rules[0].body[100]", factory, SpecPrograms.Job(Enumerable.Repeat<RuleStep>(press, 101).ToArray()));
        yield return Case("9 levels", "rules[0].body[0]" + string.Concat(Enumerable.Repeat(".then[0]", 8)), factory, SpecPrograms.Job(Nested(press, 8)));
    }

    private static RuleStep Nested(RuleStep inner, int ifs) =>
        ifs == 0 ? inner : SpecPrograms.If(new FactHolds(Fact.HasNoJob), new[] { Nested(inner, ifs - 1) });

    [TestCaseSource(nameof(Wrong))]
    public void WhatCannotRun_IsRefusedAtItsPlace(string path, FacilityType type, ProgramRule[] rules)
    {
        var faults = Faults(type, rules);

        Assert.That(faults.Select(f => f.Path), Is.EqualTo(new[] { path }));
        Assert.That(faults[0].Message, Is.Not.Empty);
        Assert.That(faults[0].IsEmptyList, Is.EqualTo(new[] { ".body", ".then", ".else" }.Any(path.EndsWith)), "only an empty list is unfinished");
    }

    [Test]
    public void AChainOfElseIfs_IsOneLevel()
    {
        RuleStep chain = new SetJob(DefaultVessel.Component, SpecPrograms.FullRuns(1));
        for (var i = 0; i < 20; i++)
        {
            chain = SpecPrograms.If(
                SpecPrograms.Needed(DefaultVessel.Component),
                new RuleStep[] { new SetJob(DefaultVessel.Component, SpecPrograms.FullRuns(1)) },
                new[] { chain });
        }

        Assert.That(Faults(FacilityType.Factory, SpecPrograms.Job(chain)), Is.Empty);
    }

    [Test]
    public void AReactorCanLoadScrap_AndAFactoryCanMakeNoBot()
    {
        var items = Shipped.Catalog.Items;
        var recipes = Shipped.Catalog.Schematics.All;

        Assert.That(ProgramCheck.Inputs(FacilityType.MatterReactor, items, recipes), Does.Contain(SpecPrograms.Scrap));
        Assert.That(ProgramCheck.Products(FacilityType.MatterReactor, items, recipes), Is.EqualTo(new[] { DefaultVessel.BasicMetals, DefaultVessel.TechnicalMaterials }));
        Assert.That(ProgramCheck.Products(FacilityType.Factory, items, recipes), Does.Contain(SpecPrograms.Bulkhead).And.Not.Contain(DefaultVessel.Hauler));
    }

    [Test]
    public void TheShippedPrograms_AreTheDesigns() => Assert.Multiple(() =>
    {
        var design = new[] { SpecPrograms.Basic, SpecPrograms.FullLoad, SpecPrograms.BasicReactor, SpecPrograms.Empty, SpecPrograms.NearestRock };
        var shipped = Shipped.Catalog.Programs;

        Assert.That(shipped.Select(p => (p.Id, p.Label, p.For)), Is.EqualTo(design.Select(p => (p.Id, p.Label, p.For))));
        foreach (var (program, meant) in shipped.Zip(design))
        {
            Assert.That(Text(program), Is.EqualTo(Text(meant)), meant.Id.Value);
        }
    });

    /// <summary>All but the reactor's, whose steps name the shipped items and a built world has its own.</summary>
    [Test]
    public void TheTestBuilder_CarriesTheShippedPrograms()
    {
        var built = new WorldBuilder().Catalog().Programs;
        var shipped = Shipped.Catalog.Programs;

        Assert.That(built.Select(p => (p.Id, p.For)), Is.EqualTo(shipped.Select(p => (p.Id, p.For))));
        Assert.That(
            built.Where(p => p.For != FacilityType.MatterReactor).Select(Text),
            Is.EqualTo(shipped.Where(p => p.For != FacilityType.MatterReactor).Select(Text)));
    }

    [TestCase(FacilityType.Factory, "basic")]
    [TestCase(FacilityType.MatterReactor, "basic_reactor")]
    [TestCase(FacilityType.MissionDock, "empty")]
    [TestCase(FacilityType.Extractor, null)]
    public void TheFirstProgramOfAKind_IsWhatThatKindStartsOn(FacilityType kind, string? program) =>
        Assert.That(Shipped.Catalog.FirstProgramFor(kind)?.Id.Value, Is.EqualTo(program));

    [Test]
    public void AnUnknownProgram_IsNotFound() =>
        Assert.That(Shipped.Catalog.Program(new("hoard_everything")), Is.Null);

    [TestCase("")]
    [TestCase("   ")]
    [TestCase(" Metal")]
    [TestCase("A name of twenty-five let.")]
    [TestCase("basic")]
    public void AName_IsShort_Trimmed_AndNobodyElses(string name) =>
        Assert.That(ProgramCheck.NameFault(name, new[] { "Basic" }), Is.Not.Null);

    [Test]
    public void AGoodName_HasNoFault() => Assert.That(ProgramCheck.NameFault("Basic v2", new[] { "Basic" }), Is.Null);
}
