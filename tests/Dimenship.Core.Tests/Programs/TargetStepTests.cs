using Dimenship.Core.Content;
using Dimenship.Core.Content.Json;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Programs;

/// <summary>
/// <c>target = kind</c> and its stages as the program's language holds them (target picker spec, Decisions 1 and 5):
/// how they print, how they are written, and every picker the check refuses, at its place. An <c>enemy</c> kind with a
/// <c>role</c> tag stands beside the shipped rock, and mining is let target it, so the tag's rules are
/// tested although no shipped kind has a tag.
/// </summary>
public sealed class TargetStepTests
{
    private static readonly PurposeId Mining = new("mining");
    private static readonly TargetKindId Rock = new("rock");
    private static readonly TargetKindId Friend = new("friend");
    private static readonly ProgramFor Bot = ProgramFor.OfPurpose(Mining);

    private static readonly IReadOnlyList<TargetKind> Kinds = Shipped.Catalog.TargetKinds.Append(new TargetKind(Friend, "Friend", new[]
    {
        new TargetProperty("role", "role", PropertyType.Tag, null, new[] { "repair", "cannon" }),
    })).ToList();

    private static readonly IReadOnlyList<PurposeDefinition> Purposes = Shipped.Catalog.Purposes
        .Select(p => p.Id == Mining ? p with { Targets = new[] { Rock, Friend } } : p).ToList();

    private static IReadOnlyList<ProgramRule> Targeting(TargetKindId kind, params TargetStage[] stages) =>
        new[] { new ProgramRule("Find", new RuleStep[] { new SetTarget(kind, stages) }) };

    private static IReadOnlyList<string> Faults(IReadOnlyList<ProgramRule> rules, IReadOnlyList<PurposeDefinition>? purposes = null) =>
        ProgramCheck.Faults(Bot, rules, Shipped.Catalog.Items, Shipped.Catalog.Schematics.All, Kinds, purposes ?? Purposes, Shipped.Catalog.Tactics).Select(f => f.Path).ToList();

    private static string Words(TargetStage stage) => RuleText.Words(stage, Shipped.Catalog.TargetKind(Rock));

    [Test]
    public void AWhere_PrintsInThePropertysUnit()
    {
        Assert.That(Words(new WhereNumber("load", Comparison.GreaterThan, 1_000_000)), Is.EqualTo("where load > 1,000 kg"));
        Assert.That(Words(new WhereNumber("locks", Comparison.LessThan, 1)), Is.EqualTo("where locks < 1"));
        Assert.That(Words(new WhereNumber("distance", Comparison.LessOrEqual, 50_000)), Is.EqualTo("where distance <= 50 m"));
        Assert.That(Words(new SortBy("locks", SortOrder.High)), Is.EqualTo("sort by locks high first"));
        Assert.That(RuleText.Words(new WhereTag("role", Comparison.NotEqual, "repair"), null), Is.EqualTo("where role != repair"));
    }

    [Test]
    public void ATarget_PrintsItsKind_ThenItsStages_OneLevelIn()
    {
        var program = new FacilityProgram(new ProgramId("user:1"), "Free Rock", Bot, Targeting(Rock,
            new WhereNumber("load", Comparison.GreaterThan, 1_000_000), new SortBy("locks", SortOrder.Low), new SortBy("distance", SortOrder.Low)));

        Assert.That(RuleText.Lines(program, Shipped.Catalog).Select(l => (l.Text, l.Path)), Is.EqualTo(new[]
        {
            ("FIND", "rules[0]"),
            ("target = rock", "rules[0].body[0]"),
            ("  where load > 1,000 kg", "rules[0].body[0].stages[0]"),
            ("  sort by locks low first", "rules[0].body[0].stages[1]"),
            ("  sort by distance low first", "rules[0].body[0].stages[2]"),
        }));
    }

    [Test]
    public void TheJson_RoundTrips_AWhereATagAndTwoSorts()
    {
        var rules = Targeting(Friend,
            new WhereTag("role", Comparison.Equal, "repair"), new WhereNumber("distance", Comparison.LessThan, 50_000),
            new SortBy("locks", SortOrder.High), new SortBy("distance", SortOrder.Low));

        var written = ProgramJson.Write(rules);
        var read = ProgramJson.Read(written, (path, message) => Assert.Fail($"{path}: {message}"))!;

        Assert.That(read[0].Body[0], Is.EqualTo(rules[0].Body[0]));
        Assert.That(written[0].Body![0].Target, Is.EqualTo("friend"));
        Assert.That(written[0].Body![0].Stages!.Select(s => (s.Where, s.Sort, s.Compare, s.Amount, s.Tag, s.Order)), Is.EqualTo(new[]
        {
            ((string?)"role", (string?)null, (string?)"=", (long?)null, (string?)"repair", (string?)null),
            ("distance", null, "<", 50_000, null, null),
            (null, "locks", null, null, null, "high"),
            (null, "distance", null, null, null, "low"),
        }));
    }

    private static IReadOnlyList<string> Refusals(params RuleStepDto[] body)
    {
        var refused = new List<string>();
        ProgramJson.Read(new[] { new RuleDto { Name = "Find", Body = body } }, (path, _) => refused.Add(path));
        return refused;
    }

    [Test]
    public void AStageList_HoldsStagesOnly_AndAStageSaysOneThing()
    {
        Assert.That(Refusals(new RuleStepDto { Target = "rock", Stages = new[] { new RuleStepDto { Target = "rock", Sort = "locks", Order = "low" } } }),
            Is.EqualTo(new[] { "rules[0].body[0].stages[0].target" }));
        Assert.That(Refusals(new RuleStepDto { Target = "rock", Stages = new[] { new RuleStepDto { Where = "locks", Sort = "locks" } } }),
            Is.EqualTo(new[] { "rules[0].body[0].stages[0]" }));
        Assert.That(Refusals(new RuleStepDto { Target = "rock", Stages = new[] { new RuleStepDto { Sort = "locks", Order = "middle" } } }),
            Is.EqualTo(new[] { "rules[0].body[0].stages[0].order" }));
        Assert.That(Refusals(new RuleStepDto { Target = "rock", Stages = new[] { new RuleStepDto { Where = "locks", Compare = "<" } } }),
            Is.EqualTo(new[] { "rules[0].body[0].stages[0].amount" }));
    }

    [Test]
    public void AStageWritten_WhereAStepStands_IsRefused() =>
        Assert.That(Refusals(new RuleStepDto { Sort = "distance", Order = "low" }), Is.EqualTo(new[] { "rules[0].body[0]" }));

    [Test]
    public void ATarget_WithoutStages_ReadsAsNone() =>
        Assert.That(ProgramJson.Read(new[] { new RuleDto { Name = "Find", Body = new[] { new RuleStepDto { Target = "rock" } } } }, (p, m) => Assert.Fail($"{p}: {m}"))![0].Body[0],
            Is.EqualTo(new SetTarget(Rock, Array.Empty<TargetStage>())));

    [Test]
    public void ATargets_Equality_ComparesItsStages_ByWhatTheySay() =>
        Assert.That(new SetTarget(Rock, new TargetStage[] { new SortBy("distance", SortOrder.Low) }),
            Is.EqualTo(new SetTarget(Rock, new List<TargetStage> { new SortBy("distance", SortOrder.Low) })));

    [Test]
    public void APickerThatCanRun_HasNoFault() =>
        Assert.That(Faults(Targeting(Friend, new WhereTag("role", Comparison.Equal, "repair"), new SortBy("distance", SortOrder.Low))), Is.Empty);

    [Test]
    public void AnUnknownKind_IsRefused() =>
        Assert.That(Faults(Targeting(new TargetKindId("gas"))), Is.EqualTo(new[] { "rules[0].body[0].target" }));

    [Test]
    public void AKindThePurposeDoesNotList_IsRefused() =>
        Assert.That(Faults(Targeting(Friend), Shipped.Catalog.Purposes), Is.EqualTo(new[] { "rules[0].body[0].target" }));

    [Test]
    public void APropertyTheKindLacks_IsRefused()
    {
        Assert.That(Faults(Targeting(Rock, new WhereNumber("role", Comparison.LessThan, 1))), Is.EqualTo(new[] { "rules[0].body[0].stages[0].where" }));
        Assert.That(Faults(Targeting(Rock, new SortBy("purity", SortOrder.Low))), Is.EqualTo(new[] { "rules[0].body[0].stages[0].sort" }));
    }

    [Test]
    public void ATag_ComparedAsANumber_OrANumberAsATag_IsRefused()
    {
        Assert.That(Faults(Targeting(Friend, new WhereNumber("role", Comparison.LessThan, 1))), Is.EqualTo(new[] { "rules[0].body[0].stages[0].where" }));
        Assert.That(Faults(Targeting(Rock, new WhereTag("load", Comparison.Equal, "big"))), Is.EqualTo(new[] { "rules[0].body[0].stages[0].where" }));
    }

    [Test]
    public void ATag_ComparedByOrder_IsRefused() =>
        Assert.That(Faults(Targeting(Friend, new WhereTag("role", Comparison.LessThan, "repair"))), Is.EqualTo(new[] { "rules[0].body[0].stages[0].compare" }));

    [Test]
    public void ASortOnATag_IsRefused() =>
        Assert.That(Faults(Targeting(Friend, new SortBy("role", SortOrder.Low))), Is.EqualTo(new[] { "rules[0].body[0].stages[0].sort" }));

    [Test]
    public void ATagValueThePropertyDoesNotList_IsRefused() =>
        Assert.That(Faults(Targeting(Friend, new WhereTag("role", Comparison.Equal, "medic"))), Is.EqualTo(new[] { "rules[0].body[0].stages[0].tag" }));

    [Test]
    public void AWhereAfterASort_IsRefused() =>
        Assert.That(Faults(Targeting(Rock, new SortBy("distance", SortOrder.Low), new WhereNumber("locks", Comparison.LessThan, 1))),
            Is.EqualTo(new[] { "rules[0].body[0].stages[1]" }));

    [Test]
    public void ASeventhStage_IsRefused() =>
        Assert.That(Faults(Targeting(Rock, Enumerable.Repeat<TargetStage>(new SortBy("distance", SortOrder.Low), 7).ToArray())),
            Is.EqualTo(new[] { "rules[0].body[0].stages[6]" }));

    [Test]
    public void AStage_OutsideATarget_IsRefused() =>
        Assert.That(Faults(new[] { new ProgramRule("Find", new RuleStep[] { new SortBy("distance", SortOrder.Low) }) }),
            Is.EqualTo(new[] { "rules[0].body[0]" }));

    [Test]
    public void ALocksCount_OutsideZeroToEight_IsRefused()
    {
        Assert.That(Faults(Targeting(Rock, new WhereNumber("locks", Comparison.LessThan, 9))), Is.EqualTo(new[] { "rules[0].body[0].stages[0].amount" }));
        Assert.That(Faults(Targeting(Rock, new WhereNumber("locks", Comparison.LessThan, -1))), Is.EqualTo(new[] { "rules[0].body[0].stages[0].amount" }));
    }

    [Test]
    public void AMilliAmount_NotInWholeUnits_OrPastTheMost_IsRefused()
    {
        Assert.That(Faults(Targeting(Rock, new WhereNumber("load", Comparison.GreaterThan, 1_500))), Is.EqualTo(new[] { "rules[0].body[0].stages[0].amount" }));
        Assert.That(Faults(Targeting(Rock, new WhereNumber("distance", Comparison.GreaterThan, ProgramCheck.MostAmount + 1000))),
            Is.EqualTo(new[] { "rules[0].body[0].stages[0].amount" }));
    }
}
