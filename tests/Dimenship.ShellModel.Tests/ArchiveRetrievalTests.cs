using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class ArchiveRetrievalTests
{
    private static MissionCondition At(string w) => new(MissionConditionKind.AtWaypoint, w);
    private static MissionCondition Patrol => new(MissionConditionKind.PatrolInRange);
    private static MissionCondition Holding => new(MissionConditionKind.HoldingSample);
    private static MissionAction Move(string w) => new(MissionActionKind.MoveTo, w);
    private static MissionAction Wait => new(MissionActionKind.WaitForPatrol);
    private static MissionAction Take => new(MissionActionKind.TakeSample);
    private static MissionAction Home => new(MissionActionKind.ReturnToCraft);
    private static MissionRule Rule(MissionCondition? when, params MissionStatement[] then) => new(when, then);

    private static MissionProgram With(Func<List<MissionRule>, List<MissionRule>> edit) =>
        new(edit(ArchiveRetrieval.Preset.Rules.ToList()));

    [Test]
    public void ThePreset_IsScorched_AtRuleThree()
    {
        var outcome = ArchiveRetrieval.Resolve(ArchiveRetrieval.Preset);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Scorched));
        Assert.That(outcome.Headline, Is.EqualTo("Alarm: the sample was scorched"));
        Assert.That(outcome.Trace, Is.EqualTo(new[]
        {
            "Rule 1 · at Landing Zone → move to Archive Hall",
            "Rule 2 · at Archive Hall → move to Record Shelf",
            "Rule 3 · at Record Shelf → take a sample",
            "Rule 3 fired with the patrol in range. Nothing in the program checks for the patrol.",
        }));
    }

    [Test]
    public void ThePreset_WithAWaitBeforeTheSample_IsRecovered()
    {
        var program = With(rules =>
        {
            rules[2] = Rule(At(ArchiveRetrieval.Shelf), Wait, Take);
            return rules;
        });

        var outcome = ArchiveRetrieval.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Recovered));
        Assert.That(outcome.Headline, Is.EqualTo("Sample recovered"));
        Assert.That(outcome.Trace, Does.Contain(
            "Rule 3 · at Record Shelf → wait until the patrol is out of range, take a sample"));
        Assert.That(outcome.Trace[^1], Is.EqualTo("Sample taken clean and carried home."));
    }

    [Test]
    public void APatrolRule_BeforeTheSample_Recovers_AndAfterIt_Scorches()
    {
        var patrolRule = Rule(Patrol, Wait);

        var before = ArchiveRetrieval.Resolve(With(r => { r.Insert(2, patrolRule); return r; }));
        var after = ArchiveRetrieval.Resolve(With(r => { r.Add(patrolRule); return r; }));

        Assert.That(before.Kind, Is.EqualTo(OutcomeKind.Recovered));
        Assert.That(after.Kind, Is.EqualTo(OutcomeKind.Scorched));
        Assert.That(after.Trace[^1], Is.EqualTo(
            "Rule 3 fired with the patrol in range, before any rule waited for it."));
    }

    [Test]
    public void APatrolRule_AppendedLast_WithAHigherPriority_RunsFirst_AndRecovers()
    {
        var patrolRule = new MissionRule(Patrol, new MissionStatement[] { Wait }, Priority: 100);

        var outcome = ArchiveRetrieval.Resolve(With(r => { r.Add(patrolRule); return r; }));

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Recovered));
        var trace = outcome.Trace.ToList();
        var waited = trace.IndexOf("Rule 5 · patrol in range → wait until the patrol is out of range");
        var took = trace.IndexOf("Rule 3 · at Record Shelf → take a sample");
        Assert.That(waited, Is.GreaterThanOrEqualTo(0));
        Assert.That(waited, Is.LessThan(took));
    }

    [Test]
    public void ARuleWithTheSamePriority_KeepsItsListPosition()
    {
        var first = new MissionRule(null, new MissionStatement[] { Move(ArchiveRetrieval.Archive) }, Priority: 7);
        var second = new MissionRule(null, new MissionStatement[] { Move(ArchiveRetrieval.Shelf) }, Priority: 7);

        var outcome = ArchiveRetrieval.Resolve(new MissionProgram(new[] { first, second }));

        Assert.That(outcome.Trace[0], Is.EqualTo("Rule 1 · always → move to Archive Hall"));
    }

    [Test]
    public void ABranchThatChecksThePatrol_ButTakesTheSampleAnyway_IsNotToldNothingChecks()
    {
        var branch = new MissionBranch(new[] { new MissionArm(Patrol, new MissionStatement[] { Take }) }, null);
        var program = With(r =>
        {
            r[2] = new MissionRule(At(ArchiveRetrieval.Shelf), new MissionStatement[] { branch });
            return r;
        });

        var outcome = ArchiveRetrieval.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Scorched));
        Assert.That(outcome.Trace[^1], Is.EqualTo(
            "Rule 3 fired with the patrol in range, before any rule waited for it."));
    }

    [Test]
    public void WithoutTheReturnRule_TheBotHoldsTheSampleAndStalls()
    {
        var program = With(r =>
        {
            r[2] = Rule(At(ArchiveRetrieval.Shelf), Wait, Take);
            r.RemoveAt(3);
            return r;
        });

        var outcome = ArchiveRetrieval.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Headline, Is.EqualTo("No sample"));
        Assert.That(outcome.Trace[^1], Is.EqualTo("The bot held the sample and no rule brought it home."));
    }

    [Test]
    public void WithoutTheFirstRule_TheBotNeverReachesTheShelf()
    {
        var outcome = ArchiveRetrieval.Resolve(With(r => { r.RemoveAt(0); return r; }));

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace, Is.EqualTo(new[] { "The bot never reached the record shelf." }));
    }

    [Test]
    public void AnEmptyProgram_Stalls()
    {
        var outcome = ArchiveRetrieval.Resolve(new MissionProgram(Array.Empty<MissionRule>()));

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace, Is.EqualTo(new[] { "The bot never reached the record shelf." }));
    }

    [Test]
    public void RulesThatSendTheBotBackAndForth_End()
    {
        var program = new MissionProgram(new[]
        {
            Rule(At(ArchiveRetrieval.Landing), Move(ArchiveRetrieval.Archive)),
            Rule(At(ArchiveRetrieval.Archive), Move(ArchiveRetrieval.Landing)),
        });

        var outcome = ArchiveRetrieval.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace, Has.Count.EqualTo(3));
        Assert.That(outcome.Trace[^1], Is.EqualTo("The bot never reached the record shelf."));
    }

    [Test]
    public void ReturningWithoutASample_NamesTheRuleThatSentTheBotHome()
    {
        var program = new MissionProgram(new[] { Rule(null, Home) });

        var outcome = ArchiveRetrieval.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace, Is.EqualTo(new[]
        {
            "Rule 1 · always → return to the craft",
            "Rule 1 sent the bot home without a sample.",
        }));
    }

    [Test]
    public void ABotThatReachedTheShelfAndLeft_IsToldItReachedTheShelf()
    {
        var program = new MissionProgram(new[]
        {
            Rule(At(ArchiveRetrieval.Landing), Move(ArchiveRetrieval.Shelf)),
            Rule(At(ArchiveRetrieval.Shelf), Move(ArchiveRetrieval.Landing)),
        });

        var outcome = ArchiveRetrieval.Resolve(program);

        Assert.That(outcome.Trace[^1], Is.EqualTo("The bot reached the record shelf and no rule took a sample."));
    }

    [Test]
    public void BlocksFromOtherDomains_DoNothing_AndNeverThrow()
    {
        var other = new MissionCondition(MissionConditionKind.Other);
        var nothing = new MissionAction(MissionActionKind.Other);
        var program = new MissionProgram(new[]
        {
            Rule(other, nothing),
            Rule(At(ArchiveRetrieval.Landing), nothing, Move(ArchiveRetrieval.Archive)),
            Rule(null, nothing),
            Rule(other, Home),
            new MissionRule(At(ArchiveRetrieval.Archive), new MissionStatement[]
            {
                new MissionBranch(new[] { new MissionArm(other, new[] { nothing }) }, new[] { nothing }),
            }),
            Rule(new MissionCondition(MissionConditionKind.AtWaypoint, null), Home),
            Rule(At(ArchiveRetrieval.Archive), new MissionAction(MissionActionKind.MoveTo, null)),
        });

        MissionOutcome? outcome = null;
        Assert.DoesNotThrow(() => outcome = ArchiveRetrieval.Resolve(program));

        Assert.That(outcome!.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace, Has.Some.EqualTo("Rule 7 · at Archive Hall → move to [?]"));
        Assert.That(outcome.Trace.Any(l => l.StartsWith("Rule 1 ")), Is.False, "an Other condition never holds");
        Assert.That(outcome.Trace.Any(l => l.StartsWith("Rule 3 · always → (does nothing in the field)")), Is.True);
    }

    [Test]
    public void AWaypointTheVocabularyLacks_IsShownInBrackets()
    {
        var program = new MissionProgram(new[] { Rule(null, Move("cellar")) });

        Assert.That(ArchiveRetrieval.Resolve(program).Trace[0], Is.EqualTo("Rule 1 · always → move to [cellar]"));
    }

    [Test]
    public void ABranch_RunsItsFirstMatchingArm()
    {
        var branch = new MissionBranch(
            new[] { new MissionArm(Patrol, new MissionStatement[] { Wait, Take }) },
            new MissionStatement[] { Take });
        var program = With(r =>
        {
            r[2] = new MissionRule(At(ArchiveRetrieval.Shelf), new MissionStatement[] { branch });
            return r;
        });

        var outcome = ArchiveRetrieval.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Recovered));
    }

    [Test]
    public void ABranchWithNoMatchingArm_RunsItsOtherwise()
    {
        var branch = new MissionBranch(
            new[] { new MissionArm(Holding, new MissionStatement[] { Home }) },
            new MissionStatement[] { Take });
        var program = With(r =>
        {
            r[2] = new MissionRule(At(ArchiveRetrieval.Shelf), new MissionStatement[] { branch });
            return r;
        });

        Assert.That(ArchiveRetrieval.Resolve(program).Kind, Is.EqualTo(OutcomeKind.Scorched));
    }

    [Test]
    public void Resolve_IsAPureFunction()
    {
        var first = ArchiveRetrieval.Resolve(ArchiveRetrieval.Preset);
        var second = ArchiveRetrieval.Resolve(ArchiveRetrieval.Preset);

        Assert.That(second, Is.EqualTo(first));
        Assert.That(second.Headline, Is.EqualTo(first.Headline));
        Assert.That(second.Trace.SequenceEqual(first.Trace), Is.True);
        Assert.That(second.GetHashCode(), Is.EqualTo(first.GetHashCode()));
    }

    [Test]
    public void TheOutcomeEquality_ComparesTheTraceByValue()
    {
        var a = new MissionOutcome(OutcomeKind.Stalled, "No sample", new[] { "x" });
        var b = new MissionOutcome(OutcomeKind.Stalled, "No sample", new[] { "x" });
        var c = new MissionOutcome(OutcomeKind.Stalled, "No sample", new[] { "y" });

        Assert.That(a, Is.EqualTo(b));
        Assert.That(a, Is.Not.EqualTo(c));
    }

    [Test]
    public void ThePresetsWalk_IsTwoMovesThenTheScorch()
    {
        var walk = ArchiveRetrieval.Walk(ArchiveRetrieval.Preset);

        Assert.That(walk.Steps, Is.EqualTo(new[]
        {
            new WalkStep(WalkStepKind.MoveTo, ArchiveRetrieval.Archive, 1),
            new WalkStep(WalkStepKind.MoveTo, ArchiveRetrieval.Shelf, 2),
            new WalkStep(WalkStepKind.Scorched, ArchiveRetrieval.Shelf, 3),
        }));
        Assert.That(walk.Outcome, Is.EqualTo(ArchiveRetrieval.Resolve(ArchiveRetrieval.Preset)));
    }

    [Test]
    public void TheFixesWalk_WaitsTakesTheSample_AndGoesHome()
    {
        Assert.That(ArchiveRetrieval.Walk(DemoPlaythrough.AuthoredFix).Steps.Select(s => s.Kind), Is.EqualTo(new[]
        {
            WalkStepKind.MoveTo, WalkStepKind.MoveTo, WalkStepKind.WaitForPatrol,
            WalkStepKind.TakeSample, WalkStepKind.ReturnToCraft,
        }));
    }

    [Test]
    public void ASampleTakenAwayFromTheShelf_IsNotAStep()
    {
        // Rule 1 takes a sample at the landing, where there is none to take, then moves on as the preset does.
        var program = With(r =>
        {
            r[0] = Rule(At(ArchiveRetrieval.Landing), Take, Move(ArchiveRetrieval.Archive));
            return r;
        });

        var walk = ArchiveRetrieval.Walk(program);

        Assert.That(walk.Steps, Is.EqualTo(new[]
        {
            new WalkStep(WalkStepKind.MoveTo, ArchiveRetrieval.Archive, 1),
            new WalkStep(WalkStepKind.MoveTo, ArchiveRetrieval.Shelf, 2),
            new WalkStep(WalkStepKind.Scorched, ArchiveRetrieval.Shelf, 3),
        }));
    }

    [Test]
    public void AMoveWithNoWaypoint_IsNotAStep()
    {
        var program = new MissionProgram(new[]
        {
            Rule(At(ArchiveRetrieval.Landing), new MissionAction(MissionActionKind.MoveTo, null), Move(ArchiveRetrieval.Archive)),
        });

        Assert.That(ArchiveRetrieval.Walk(program).Steps, Is.EqualTo(new[]
        {
            new WalkStep(WalkStepKind.MoveTo, ArchiveRetrieval.Archive, 1),
        }));
    }

    [Test]
    public void AWalkThatNeverReachesTheShelf_HasNoSampleAndNoScorch()
    {
        var walk = ArchiveRetrieval.Walk(With(r => { r.RemoveAt(1); return r; }));

        Assert.That(walk.Outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(walk.Steps.Select(s => s.Kind), Is.EqualTo(new[] { WalkStepKind.MoveTo }));
    }

    [Test]
    public void EveryStepNamesTheRuleThatFiredIt()
    {
        Assert.That(ArchiveRetrieval.Walk(ArchiveRetrieval.Preset).Steps.Select(s => s.Rule),
            Is.EqualTo(new[] { 1, 2, 3 }));
        Assert.That(ArchiveRetrieval.Walk(DemoPlaythrough.AuthoredFix).Steps.Select(s => s.Rule),
            Is.EqualTo(new[] { 1, 2, 3, 3, 4 }));
    }

    [Test]
    public void TheWaypoints_AreLandingArchiveShelf_WithTheirLabels()
    {
        Assert.That(ArchiveRetrieval.Waypoints, Is.EqualTo(new[]
        {
            ("landing", "Landing Zone"), ("archive", "Archive Hall"), ("record_shelf", "Record Shelf"),
        }));
    }
}
