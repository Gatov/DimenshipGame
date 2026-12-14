using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class CorridorWatchTests
{
    private static MissionCondition At(string w) => new(MissionConditionKind.AtWaypoint, w);
    private static MissionCondition Patrol => new(MissionConditionKind.PatrolInRange);
    private static MissionCondition Holding => new(MissionConditionKind.HoldingRecording);
    private static MissionAction Move(string w) => new(MissionActionKind.MoveTo, w);
    private static MissionAction Wait => new(MissionActionKind.WaitForPatrol);
    private static MissionAction Take => new(MissionActionKind.Record);
    private static MissionAction Home => new(MissionActionKind.ReturnToCraft);
    private static MissionRule Rule(MissionCondition? when, params MissionStatement[] then) => new(when, then);

    private static MissionProgram With(Func<List<MissionRule>, List<MissionRule>> edit) =>
        new(edit(CorridorWatch.Preset.Rules.ToList()));

    [Test]
    public void ThePreset_IsSpotted_AndItsHeadlineSaysSo()
    {
        var outcome = CorridorWatch.Resolve(CorridorWatch.Preset);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Spotted));
        Assert.That(outcome.Headline, Is.EqualTo("Spotted: the drone saw the bot, and nothing was recorded"));
        Assert.That(outcome.Trace.Last(), Is.EqualTo("Rule 3 fired with the patrol in range. Nothing in the program checks for the patrol."));
    }

    [Test]
    public void TheAuthoredFix_IsRecorded()
    {
        var outcome = CorridorWatch.Resolve(DemoPlaythrough.AuthoredFix);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Recorded));
        Assert.That(outcome.Headline, Is.EqualTo("Recording made"));
        Assert.That(outcome.Trace.Last(), Is.EqualTo("Recorded clean and carried home."));
    }

    [Test]
    public void ThePreset_IsSpotted_AtRuleThree()
    {
        var outcome = CorridorWatch.Resolve(CorridorWatch.Preset);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Spotted));
        Assert.That(outcome.Headline, Is.EqualTo("Spotted: the drone saw the bot, and nothing was recorded"));
        Assert.That(outcome.Trace, Is.EqualTo(new[]
        {
            "Rule 1 · at Landing Zone → move to Alcove",
            "Rule 2 · at Alcove → move to Corridor Corner",
            "Rule 3 · at Corridor Corner → record",
            "Rule 3 fired with the patrol in range. Nothing in the program checks for the patrol.",
        }));
    }

    [Test]
    public void ThePreset_WithAWaitBeforeTheRecording_IsRecorded()
    {
        var program = With(rules =>
        {
            rules[2] = Rule(At(CorridorWatch.Corner), Wait, Take);
            return rules;
        });

        var outcome = CorridorWatch.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Recorded));
        Assert.That(outcome.Headline, Is.EqualTo("Recording made"));
        Assert.That(outcome.Trace, Does.Contain(
            "Rule 3 · at Corridor Corner → wait until the patrol is out of range, record"));
        Assert.That(outcome.Trace[^1], Is.EqualTo("Recorded clean and carried home."));
    }

    [Test]
    public void APatrolRule_BeforeTheRecording_Records_AndAfterIt_IsSpotted()
    {
        var patrolRule = Rule(Patrol, Wait);

        var before = CorridorWatch.Resolve(With(r => { r.Insert(2, patrolRule); return r; }));
        var after = CorridorWatch.Resolve(With(r => { r.Add(patrolRule); return r; }));

        Assert.That(before.Kind, Is.EqualTo(OutcomeKind.Recorded));
        Assert.That(after.Kind, Is.EqualTo(OutcomeKind.Spotted));
        Assert.That(after.Trace[^1], Is.EqualTo(
            "Rule 3 fired with the patrol in range, before any rule waited for it."));
    }

    [Test]
    public void APatrolRule_AppendedLast_WithAHigherPriority_RunsFirst_AndRecords()
    {
        var patrolRule = new MissionRule(Patrol, new MissionStatement[] { Wait }, Priority: 100);

        var outcome = CorridorWatch.Resolve(With(r => { r.Add(patrolRule); return r; }));

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Recorded));
        var trace = outcome.Trace.ToList();
        var waited = trace.IndexOf("Rule 5 · patrol in range → wait until the patrol is out of range");
        var took = trace.IndexOf("Rule 3 · at Corridor Corner → record");
        Assert.That(waited, Is.GreaterThanOrEqualTo(0));
        Assert.That(waited, Is.LessThan(took));
    }

    [Test]
    public void ARuleWithTheSamePriority_KeepsItsListPosition()
    {
        var first = new MissionRule(null, new MissionStatement[] { Move(CorridorWatch.Alcove) }, Priority: 7);
        var second = new MissionRule(null, new MissionStatement[] { Move(CorridorWatch.Corner) }, Priority: 7);

        var outcome = CorridorWatch.Resolve(new MissionProgram(new[] { first, second }));

        Assert.That(outcome.Trace[0], Is.EqualTo("Rule 1 · always → move to Alcove"));
    }

    [Test]
    public void ABranchThatChecksThePatrol_ButTakesTheRecordingAnyway_IsNotToldNothingChecks()
    {
        var branch = new MissionBranch(new[] { new MissionArm(Patrol, new MissionStatement[] { Take }) }, null);
        var program = With(r =>
        {
            r[2] = new MissionRule(At(CorridorWatch.Corner), new MissionStatement[] { branch });
            return r;
        });

        var outcome = CorridorWatch.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Spotted));
        Assert.That(outcome.Trace[^1], Is.EqualTo(
            "Rule 3 fired with the patrol in range, before any rule waited for it."));
    }

    [Test]
    public void WithoutTheReturnRule_TheBotHoldsTheRecordingAndStalls()
    {
        var program = With(r =>
        {
            r[2] = Rule(At(CorridorWatch.Corner), Wait, Take);
            r.RemoveAt(3);
            return r;
        });

        var outcome = CorridorWatch.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Headline, Is.EqualTo("Nothing recorded"));
        Assert.That(outcome.Trace[^1], Is.EqualTo("The bot held the recording and no rule brought it home."));
    }

    [Test]
    public void WithoutTheFirstRule_TheBotNeverReachesTheCorner()
    {
        var outcome = CorridorWatch.Resolve(With(r => { r.RemoveAt(0); return r; }));

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace, Is.EqualTo(new[] { "The bot never reached the corridor corner." }));
    }

    [Test]
    public void AnEmptyProgram_Stalls()
    {
        var outcome = CorridorWatch.Resolve(new MissionProgram(Array.Empty<MissionRule>()));

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace, Is.EqualTo(new[] { "The bot never reached the corridor corner." }));
    }

    [Test]
    public void RulesThatSendTheBotBackAndForth_End()
    {
        var program = new MissionProgram(new[]
        {
            Rule(At(CorridorWatch.Landing), Move(CorridorWatch.Alcove)),
            Rule(At(CorridorWatch.Alcove), Move(CorridorWatch.Landing)),
        });

        var outcome = CorridorWatch.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace, Has.Count.EqualTo(3));
        Assert.That(outcome.Trace[^1], Is.EqualTo("The bot never reached the corridor corner."));
    }

    [Test]
    public void ReturningWithoutARecording_NamesTheRuleThatSentTheBotHome()
    {
        var program = new MissionProgram(new[] { Rule(null, Home) });

        var outcome = CorridorWatch.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace, Is.EqualTo(new[]
        {
            "Rule 1 · always → return to the craft",
            "Rule 1 sent the bot home without a recording.",
        }));
    }

    [Test]
    public void ABotThatReachedTheCornerAndLeft_IsToldItReachedTheCorner()
    {
        var program = new MissionProgram(new[]
        {
            Rule(At(CorridorWatch.Landing), Move(CorridorWatch.Corner)),
            Rule(At(CorridorWatch.Corner), Move(CorridorWatch.Landing)),
        });

        var outcome = CorridorWatch.Resolve(program);

        Assert.That(outcome.Trace[^1], Is.EqualTo("The bot reached the corridor corner and no rule recorded."));
    }

    [Test]
    public void BlocksFromOtherDomains_DoNothing_AndNeverThrow()
    {
        var other = new MissionCondition(MissionConditionKind.Other);
        var nothing = new MissionAction(MissionActionKind.Other);
        var program = new MissionProgram(new[]
        {
            Rule(other, nothing),
            Rule(At(CorridorWatch.Landing), nothing, Move(CorridorWatch.Alcove)),
            Rule(null, nothing),
            Rule(other, Home),
            new MissionRule(At(CorridorWatch.Alcove), new MissionStatement[]
            {
                new MissionBranch(new[] { new MissionArm(other, new[] { nothing }) }, new[] { nothing }),
            }),
            Rule(new MissionCondition(MissionConditionKind.AtWaypoint, null), Home),
            Rule(At(CorridorWatch.Alcove), new MissionAction(MissionActionKind.MoveTo, null)),
        });

        MissionOutcome? outcome = null;
        Assert.DoesNotThrow(() => outcome = CorridorWatch.Resolve(program));

        Assert.That(outcome!.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace, Has.Some.EqualTo("Rule 7 · at Alcove → move to [?]"));
        Assert.That(outcome.Trace.Any(l => l.StartsWith("Rule 1 ")), Is.False, "an Other condition never holds");
        Assert.That(outcome.Trace.Any(l => l.StartsWith("Rule 3 · always → (does nothing in the field)")), Is.True);
    }

    [Test]
    public void AWaypointTheVocabularyLacks_IsShownInBrackets()
    {
        var program = new MissionProgram(new[] { Rule(null, Move("cellar")) });

        Assert.That(CorridorWatch.Resolve(program).Trace[0], Is.EqualTo("Rule 1 · always → move to [cellar]"));
    }

    [Test]
    public void ABranch_RunsItsFirstMatchingArm()
    {
        var branch = new MissionBranch(
            new[] { new MissionArm(Patrol, new MissionStatement[] { Wait, Take }) },
            new MissionStatement[] { Take });
        var program = With(r =>
        {
            r[2] = new MissionRule(At(CorridorWatch.Corner), new MissionStatement[] { branch });
            return r;
        });

        var outcome = CorridorWatch.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Recorded));
    }

    [Test]
    public void ABranchWithNoMatchingArm_RunsItsOtherwise()
    {
        var branch = new MissionBranch(
            new[] { new MissionArm(Holding, new MissionStatement[] { Home }) },
            new MissionStatement[] { Take });
        var program = With(r =>
        {
            r[2] = new MissionRule(At(CorridorWatch.Corner), new MissionStatement[] { branch });
            return r;
        });

        Assert.That(CorridorWatch.Resolve(program).Kind, Is.EqualTo(OutcomeKind.Spotted));
    }

    [Test]
    public void Resolve_IsAPureFunction()
    {
        var first = CorridorWatch.Resolve(CorridorWatch.Preset);
        var second = CorridorWatch.Resolve(CorridorWatch.Preset);

        Assert.That(second, Is.EqualTo(first));
        Assert.That(second.Headline, Is.EqualTo(first.Headline));
        Assert.That(second.Trace.SequenceEqual(first.Trace), Is.True);
        Assert.That(second.GetHashCode(), Is.EqualTo(first.GetHashCode()));
    }

    [Test]
    public void TheOutcomeEquality_ComparesTheTraceByValue()
    {
        var a = new MissionOutcome(OutcomeKind.Stalled, "Nothing recorded", new[] { "x" });
        var b = new MissionOutcome(OutcomeKind.Stalled, "Nothing recorded", new[] { "x" });
        var c = new MissionOutcome(OutcomeKind.Stalled, "Nothing recorded", new[] { "y" });

        Assert.That(a, Is.EqualTo(b));
        Assert.That(a, Is.Not.EqualTo(c));
    }

    [Test]
    public void ThePresetsWalk_IsTwoMovesThenTheSpotting()
    {
        var walk = CorridorWatch.Walk(CorridorWatch.Preset);

        Assert.That(walk.Steps, Is.EqualTo(new[]
        {
            new WalkStep(WalkStepKind.MoveTo, CorridorWatch.Alcove, 1),
            new WalkStep(WalkStepKind.MoveTo, CorridorWatch.Corner, 2),
            new WalkStep(WalkStepKind.Spotted, CorridorWatch.Corner, 3),
        }));
        Assert.That(walk.Outcome, Is.EqualTo(CorridorWatch.Resolve(CorridorWatch.Preset)));
    }

    [Test]
    public void TheFixesWalk_WaitsTakesTheRecording_AndGoesHome()
    {
        Assert.That(CorridorWatch.Walk(DemoPlaythrough.AuthoredFix).Steps.Select(s => s.Kind), Is.EqualTo(new[]
        {
            WalkStepKind.MoveTo, WalkStepKind.MoveTo, WalkStepKind.WaitForPatrol,
            WalkStepKind.Record, WalkStepKind.ReturnToCraft,
        }));
    }

    [Test]
    public void ARecordingMadeAwayFromTheCorner_IsNotAStep()
    {
        // Rule 1 takes a recording at the landing, where there is none to take, then moves on as the preset does.
        var program = With(r =>
        {
            r[0] = Rule(At(CorridorWatch.Landing), Take, Move(CorridorWatch.Alcove));
            return r;
        });

        var walk = CorridorWatch.Walk(program);

        Assert.That(walk.Steps, Is.EqualTo(new[]
        {
            new WalkStep(WalkStepKind.MoveTo, CorridorWatch.Alcove, 1),
            new WalkStep(WalkStepKind.MoveTo, CorridorWatch.Corner, 2),
            new WalkStep(WalkStepKind.Spotted, CorridorWatch.Corner, 3),
        }));
    }

    [Test]
    public void AMoveWithNoWaypoint_IsNotAStep()
    {
        var program = new MissionProgram(new[]
        {
            Rule(At(CorridorWatch.Landing), new MissionAction(MissionActionKind.MoveTo, null), Move(CorridorWatch.Alcove)),
        });

        Assert.That(CorridorWatch.Walk(program).Steps, Is.EqualTo(new[]
        {
            new WalkStep(WalkStepKind.MoveTo, CorridorWatch.Alcove, 1),
        }));
    }

    [Test]
    public void AWalkThatNeverReachesTheCorner_HasNoRecordingAndNoSpotting()
    {
        var walk = CorridorWatch.Walk(With(r => { r.RemoveAt(1); return r; }));

        Assert.That(walk.Outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(walk.Steps.Select(s => s.Kind), Is.EqualTo(new[] { WalkStepKind.MoveTo }));
    }

    [Test]
    public void EveryStepNamesTheRuleThatFiredIt()
    {
        Assert.That(CorridorWatch.Walk(CorridorWatch.Preset).Steps.Select(s => s.Rule),
            Is.EqualTo(new[] { 1, 2, 3 }));
        Assert.That(CorridorWatch.Walk(DemoPlaythrough.AuthoredFix).Steps.Select(s => s.Rule),
            Is.EqualTo(new[] { 1, 2, 3, 3, 4 }));
    }

    [Test]
    public void TheWaypoints_AreLandingDayBehindCorner_WithTheirLabels()
    {
        Assert.That(CorridorWatch.Waypoints, Is.EqualTo(new[]
        {
            ("landing", "Landing Zone"), ("alcove", "Alcove"), ("corner", "Corridor Corner"),
        }));
    }
}
