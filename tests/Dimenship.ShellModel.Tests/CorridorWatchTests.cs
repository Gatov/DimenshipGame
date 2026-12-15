using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The stand-in resolver in the general vocabulary. Every control the Programs mock shows must be read
/// here and change the outcome when it should, so most tests below move one control and watch the
/// outcome move with it (docs/superpowers/specs/2026-12-15-general-mission-vocabulary-design.md).
/// </summary>
public class CorridorWatchTests
{
    private static MissionSubject Nearest(ContactClass of) => new(MissionSelector.Nearest, of);
    private static MissionSubject Farthest(ContactClass of) => new(MissionSelector.Farthest, of);

    private static MissionCondition Distance(MissionSubject subject, MissionComparison comparison, int metres) =>
        new(MissionConditionKind.ContactDistance, subject, comparison, metres);

    private static MissionCondition Hostile(MissionComparison comparison, int metres) =>
        Distance(Nearest(ContactClass.Hostile), comparison, metres);

    private static MissionCondition Holds(MissionComparison comparison, int count) =>
        new(MissionConditionKind.SelfHolds, Comparison: comparison, Value: count, Cargo: CorridorWatch.Recording);

    private static MissionAction Target(MissionSubject subject) => new(MissionActionKind.Target, subject);
    private static MissionAction Toward(MissionSubject subject) => new(MissionActionKind.MoveToward, subject);
    private static MissionAction Hold => new(MissionActionKind.HoldPosition);
    private static MissionAction Home => new(MissionActionKind.ReturnToCraft);

    private static MissionRule Rule(MissionCondition? when, params MissionStatement[] then) => new(when, then);
    private static MissionRule Rule(int priority, MissionCondition? when, params MissionStatement[] then) => new(when, then, priority);

    /// <summary>The preset with <paramref name="added"/> appended, as the canvas adds a rule.</summary>
    private static MissionProgram PresetAnd(params MissionRule[] added) =>
        new(CorridorWatch.Preset.Rules.Concat(added).ToList());

    private static MissionProgram HoldBelow(MissionComparison comparison, int metres) =>
        PresetAnd(Rule(Hostile(comparison, metres), Hold));

    [Test]
    public void ThePreset_IsSpotted_AndTheDebriefSaysWhoSawIt_FromHowFar_AndThatNothingReacted()
    {
        var outcome = CorridorWatch.Resolve(CorridorWatch.Preset);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Spotted));
        Assert.That(outcome.Headline, Is.EqualTo("Spotted by the Security Drone: nothing recorded"));
        Assert.That(outcome.Trace, Is.EqualTo(new[]
        {
            "Rule 1 · always → target nearest objective: Lab Door",
            "Evidence Collector closes on Lab Door: the bot walks to Corridor Corner.",
            "Security Drone detected at 30 m.",
            "Spotted by the Security Drone at 20 m, at Corridor Corner, while the Evidence Collector was recording. No rule fired on a hostile.",
        }));
    }

    [Test]
    public void TheAuthoredFix_HoldsAt24Metres_LetsGoAt25_Records_AndGoesHome()
    {
        var outcome = CorridorWatch.Resolve(DemoPlaythrough.AuthoredFix);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Recorded));
        Assert.That(outcome.Headline, Is.EqualTo("Recording made"));
        Assert.That(outcome.Trace, Is.EqualTo(new[]
        {
            "Rule 1 · always → target nearest objective: Lab Door",
            "Evidence Collector closes on Lab Door: the bot walks to Corridor Corner.",
            "Security Drone detected at 30 m.",
            "Rule 3 · nearest hostile distance less than 25 m → hold position: Security Drone at 24 m",
            "Hold released with the Security Drone at 25 m.",
            "Evidence Collector recorded Lab Door.",
            "Rule 2 · holds recording at least 1 → return to the craft",
            "Recorded clean and carried home.",
        }));
    }

    [Test]
    public void TheAuthoredFix_IsThePresetWithOneRuleAdded_AtTheCanvassDefaults()
    {
        Assert.That(DemoPlaythrough.AuthoredFix.Rules.Count, Is.EqualTo(CorridorWatch.Preset.Rules.Count + 1));
        Assert.That(DemoPlaythrough.AuthoredFix.Rules[^1], Is.EqualTo(CorridorWatch.HoldWhileHostileNear));
        Assert.That(CorridorWatch.HoldWhileHostileNear.Priority, Is.Zero, "a rule the canvas adds starts at priority 0");
    }

    [TestCase(30, OutcomeKind.Recorded)]
    [TestCase(25, OutcomeKind.Recorded)]
    [TestCase(21, OutcomeKind.Recorded)]
    [TestCase(20, OutcomeKind.Spotted)]
    [TestCase(15, OutcomeKind.Spotted)]
    public void TheDistance_Matters_TheHoldMustComeBeforeTheDroneSeesAt20Metres(int metres, OutcomeKind expected)
    {
        Assert.That(CorridorWatch.Resolve(HoldBelow(MissionComparison.LessThan, metres)).Kind, Is.EqualTo(expected));
    }

    [Test]
    public void AHoldThatNeverFired_IsToldNoRuleFiredOnAHostile()
    {
        var outcome = CorridorWatch.Resolve(HoldBelow(MissionComparison.LessThan, 15));

        Assert.That(outcome.Trace[^1], Is.EqualTo(
            "Spotted by the Security Drone at 20 m, at Corridor Corner, while the Evidence Collector was recording. No rule fired on a hostile."));
    }

    [Test]
    public void TheComparison_Matters_AtMost20_HoldsAt20_WhereLessThan20_DoesNot()
    {
        Assert.That(CorridorWatch.Resolve(HoldBelow(MissionComparison.LessOrEqual, 20)).Kind, Is.EqualTo(OutcomeKind.Recorded));
        Assert.That(CorridorWatch.Resolve(HoldBelow(MissionComparison.LessThan, 20)).Kind, Is.EqualTo(OutcomeKind.Spotted));
    }

    [Test]
    public void AHoldThatLetsGoTooEarly_IsSpotted_AndTheTraceSaysWhenItLetGo_NotThatNothingReacted()
    {
        var outcome = CorridorWatch.Resolve(HoldBelow(MissionComparison.GreaterThan, 25));

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Spotted));
        Assert.That(outcome.Trace, Does.Contain("Rule 3 · nearest hostile distance greater than 25 m → hold position: Security Drone at 30 m"));
        Assert.That(outcome.Trace, Does.Contain("Hold released with the Security Drone at 25 m."));
        Assert.That(outcome.Trace[^1], Is.EqualTo(
            "Spotted by the Security Drone at 20 m, at Corridor Corner, while the Evidence Collector was recording."));
    }

    [Test]
    public void TheSelector_Matters_NearestCoverIsTheAlcove_FarthestIsTheCorner()
    {
        var nearest = CorridorWatch.Walk(new MissionProgram(new[] { Rule(null, Toward(Nearest(ContactClass.Cover))) }));
        var farthest = CorridorWatch.Walk(new MissionProgram(new[] { Rule(null, Toward(Farthest(ContactClass.Cover))) }));

        Assert.That(nearest.Steps[0], Is.EqualTo(new WalkStep(WalkStepKind.MoveTo, CorridorWatch.Alcove, 1)));
        Assert.That(farthest.Steps[0], Is.EqualTo(new WalkStep(WalkStepKind.MoveTo, CorridorWatch.Corner, 1)));
    }

    [Test]
    public void TheClass_Matters_TheRecorderOnCover_RecordsNothing()
    {
        var program = new MissionProgram(new[]
        {
            Rule(10, null, Target(Nearest(ContactClass.Cover))),
            CorridorWatch.Preset.Rules[1],
        });

        var outcome = CorridorWatch.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace[0], Is.EqualTo("Rule 1 · always → target nearest cover: Alcove"));
        Assert.That(outcome.Trace[^1], Is.EqualTo("The Evidence Collector worked Alcove, which is not an objective, and recorded nothing."));
    }

    [TestCase(ContactClass.Resource)]
    [TestCase(ContactClass.Crew)]
    public void AClassThisSiteHasNone_Of_IsAnAbsentSubject_ThatDoesNothing_AndSaysSo(ContactClass of)
    {
        var outcome = CorridorWatch.Resolve(new MissionProgram(new[] { Rule(null, Target(Nearest(of))) }));
        var name = of.ToString().ToLowerInvariant();

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace[0], Is.EqualTo($"Rule 1 · always → target nearest {name}: no nearest {name} known."));
        Assert.That(outcome.Trace[^1], Is.EqualTo("No rule gave the bot a target, and the Evidence Collector recorded nothing."));
    }

    [Test]
    public void AHostile_IsKnownOnlyInsideTheSensorsRange()
    {
        // Out of range at the landing, a hostile condition never holds, whatever the comparison.
        var program = new MissionProgram(new[] { Rule(Hostile(MissionComparison.GreaterThan, 0), Home) });

        var outcome = CorridorWatch.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace.Any(l => l.StartsWith("Rule 1 ")), Is.False);
    }

    [Test]
    public void ThePriority_Matters_AReturnAboveTheHold_TakesTheBotHome_ABelowIt_Waits()
    {
        var flee = Rule(60, Hostile(MissionComparison.LessThan, 25), Home);
        var hide = Rule(Hostile(MissionComparison.LessThan, 25), Hold);
        var fleeFirst = CorridorWatch.Resolve(PresetAnd(hide, flee));
        var hideFirst = CorridorWatch.Resolve(PresetAnd(hide, flee with { Priority = -1 }));

        Assert.That(fleeFirst.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(fleeFirst.Trace, Does.Contain("Rule 3 wanted to hold position; rule 4 had the bot returning."));
        Assert.That(fleeFirst.Trace[^1], Is.EqualTo("Rule 4 sent the bot home without a recording."));
        Assert.That(hideFirst.Kind, Is.EqualTo(OutcomeKind.Recorded));
        Assert.That(hideFirst.Trace, Does.Contain("Rule 4 wanted to return to the craft; rule 3 had the bot holding position."));
    }

    [Test]
    public void ARuleWithTheSamePriority_KeepsItsListPosition()
    {
        var first = Rule(7, null, Toward(Nearest(ContactClass.Cover)));
        var second = Rule(7, null, Toward(Farthest(ContactClass.Cover)));

        var walk = CorridorWatch.Walk(new MissionProgram(new[] { first, second }));

        Assert.That(walk.Steps[0].Waypoint, Is.EqualTo(CorridorWatch.Alcove));
    }

    [Test]
    public void TheCargoCount_Matters_AtLeastTwoRecordings_NeverBringsTheBotHome()
    {
        var program = new MissionProgram(new[]
        {
            CorridorWatch.Preset.Rules[0],
            Rule(50, Holds(MissionComparison.GreaterOrEqual, 2), Home),
            CorridorWatch.HoldWhileHostileNear,
        });

        var outcome = CorridorWatch.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace[^1], Is.EqualTo("The bot held the recording and no rule brought it home."));
    }

    [Test]
    public void ABotSentTowardTheHostile_WalksIntoItsSight()
    {
        var outcome = CorridorWatch.Resolve(PresetAnd(Rule(20, Hostile(MissionComparison.LessThan, 30), Toward(Nearest(ContactClass.Hostile)))));

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Spotted));
        Assert.That(outcome.Trace[^1], Does.StartWith("Spotted by the Security Drone at 20 m, at Corridor Corner, walking toward it."));
    }

    [Test]
    public void ABotSentToTheDoor_StandsInTheOpen_AndHoldingStillDoesNotHideIt()
    {
        var program = new MissionProgram(new[]
        {
            Rule(null, Toward(Nearest(ContactClass.Objective))),
            Rule(Hostile(MissionComparison.LessThan, 30), Hold),
        });

        var outcome = CorridorWatch.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Spotted));
        Assert.That(outcome.Trace[^1], Is.EqualTo("Spotted by the Security Drone at 20 m, at Lab Door, in the open."));
    }

    [Test]
    public void AHoldThatNeverLetsGo_HidesTheBot_ButNothingIsRecorded()
    {
        var outcome = CorridorWatch.Resolve(PresetAnd(Rule(Distance(Nearest(ContactClass.Cover), MissionComparison.LessThan, 1), Hold)));

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace[^1], Is.EqualTo("The bot held position at Corridor Corner, and nothing was recorded."));
    }

    [Test]
    public void ATargetOnTheHostile_TakesTheTargetChannel_AndTheRecorderRecordsNothingWorthHaving()
    {
        var outcome = CorridorWatch.Resolve(PresetAnd(Rule(20, null, Target(Nearest(ContactClass.Hostile)))));

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Spotted));
        Assert.That(outcome.Trace, Does.Contain("Rule 3 · always → target nearest hostile: Security Drone"));
        Assert.That(outcome.Trace[^1], Does.StartWith(
            "Spotted by the Security Drone at 20 m, at Corridor Corner, while the Evidence Collector worked Security Drone."));
    }

    [Test]
    public void WithoutTheReturnRule_TheBotHoldsTheRecordingAndStalls()
    {
        var outcome = CorridorWatch.Resolve(new MissionProgram(new[] { CorridorWatch.Preset.Rules[0], CorridorWatch.HoldWhileHostileNear }));

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace[^1], Is.EqualTo("The bot held the recording and no rule brought it home."));
    }

    [Test]
    public void AnEmptyProgram_Stalls_AndSaysNoRuleGaveTheBotATarget()
    {
        var walk = CorridorWatch.Walk(new MissionProgram(Array.Empty<MissionRule>()));

        Assert.That(walk.Outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(walk.Outcome.Trace, Is.EqualTo(new[] { "No rule gave the bot a target, and the Evidence Collector recorded nothing." }));
        Assert.That(walk.Steps, Is.Empty);
    }

    [Test]
    public void AnUnconditionalHold_KeepsTheBotAtTheLanding()
    {
        var walk = CorridorWatch.Walk(PresetAnd(Rule(null, Hold)));

        Assert.That(walk.Outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(walk.Steps, Is.EqualTo(new[] { new WalkStep(WalkStepKind.HoldPosition, CorridorWatch.Landing, 3) }));
        Assert.That(walk.Outcome.Trace[^1], Is.EqualTo("The bot held position at Landing Zone, and nothing was recorded."));
    }

    [Test]
    public void ReturningWithoutARecording_NamesTheRuleThatSentTheBotHome()
    {
        var outcome = CorridorWatch.Resolve(new MissionProgram(new[] { Rule(null, Home) }));

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(outcome.Trace[^1], Is.EqualTo("Rule 1 sent the bot home without a recording."));
    }

    [Test]
    public void RulesThatSendTheBotBackAndForth_End_WhenTheWorkSpanRunsOut()
    {
        var program = new MissionProgram(new[]
        {
            Rule(Distance(Nearest(ContactClass.Cover), MissionComparison.LessThan, 1), Toward(Farthest(ContactClass.Cover))),
            Rule(null, Toward(Nearest(ContactClass.Cover))),
        });

        var walk = CorridorWatch.Walk(program);

        Assert.That(walk.Outcome.Kind, Is.EqualTo(OutcomeKind.Stalled));
        Assert.That(walk.Outcome.Trace[^1], Is.EqualTo($"The work span ran out after {CorridorWatch.MaxMoves} moves."));
        Assert.That(walk.Steps.Count(s => s.Kind == WalkStepKind.MoveTo), Is.EqualTo(CorridorWatch.MaxMoves));
    }

    [Test]
    public void BlocksFromOtherDomains_DoNothing_AndNeverThrow()
    {
        var other = new MissionCondition(MissionConditionKind.Other);
        var nothing = new MissionAction(MissionActionKind.Other);
        var program = new MissionProgram(new[]
        {
            Rule(other, nothing),
            Rule(null, nothing, Target(Nearest(ContactClass.Objective))),
            Rule(other, Home),
            Rule(null, new MissionBranch(new[] { new MissionArm(other, new[] { nothing }) }, new[] { nothing })),
            Rule(new MissionCondition(MissionConditionKind.ContactDistance, null), Home),
            Rule(new MissionCondition(MissionConditionKind.SelfHolds, Cargo: null, Comparison: MissionComparison.LessThan, Value: 5), Home),
            Rule(null, new MissionAction(MissionActionKind.MoveToward, null)),
        });

        MissionOutcome? outcome = null;
        Assert.DoesNotThrow(() => outcome = CorridorWatch.Resolve(program));

        Assert.That(outcome!.Kind, Is.EqualTo(OutcomeKind.Spotted), "the target rule still walks the bot to the corner");
        Assert.That(outcome.Trace.Any(l => l.StartsWith("Rule 1 ")), Is.False, "an Other condition never holds");
        Assert.That(outcome.Trace.Any(l => l.StartsWith("Rule 5 ") || l.StartsWith("Rule 6 ")), Is.False, "a half-filled condition never holds");
        Assert.That(outcome.Trace, Does.Contain("Rule 2 · always → (does nothing in the field), target nearest objective: nothing to do in the field."));
        Assert.That(outcome.Trace, Does.Contain("Rule 7 · always → move toward [?]: no [?] known."));
    }

    [Test]
    public void ABranch_RunsItsFirstMatchingArm_AndElseItsOtherwise()
    {
        var hideOrWork = new MissionBranch(
            new[] { new MissionArm(Hostile(MissionComparison.LessThan, 25), new MissionStatement[] { Hold }) },
            new MissionStatement[] { Target(Nearest(ContactClass.Objective)) });
        var program = new MissionProgram(new[] { Rule(null, hideOrWork), CorridorWatch.Preset.Rules[1] });

        var outcome = CorridorWatch.Resolve(program);

        Assert.That(outcome.Kind, Is.EqualTo(OutcomeKind.Recorded));
    }

    [Test]
    public void Resolve_IsAPureFunction()
    {
        foreach (var program in new[] { CorridorWatch.Preset, DemoPlaythrough.AuthoredFix })
        {
            var first = CorridorWatch.Resolve(program);
            var second = CorridorWatch.Resolve(program);

            Assert.That(second, Is.EqualTo(first));
            Assert.That(second.GetHashCode(), Is.EqualTo(first.GetHashCode()));
        }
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
    public void ThePresetsWalk_IsTheRecorderClosingIn_ThenTheSpotting()
    {
        var walk = CorridorWatch.Walk(CorridorWatch.Preset);

        Assert.That(walk.Steps, Is.EqualTo(new[]
        {
            new WalkStep(WalkStepKind.MoveTo, CorridorWatch.Corner, 1),
            new WalkStep(WalkStepKind.Spotted, CorridorWatch.Corner, 1),
        }));
        Assert.That(walk.Outcome, Is.EqualTo(CorridorWatch.Resolve(CorridorWatch.Preset)));
    }

    [Test]
    public void TheFixesWalk_Holds_Records_AndGoesHome_EachStepNamingItsRule()
    {
        var walk = CorridorWatch.Walk(DemoPlaythrough.AuthoredFix);

        Assert.That(walk.Steps, Is.EqualTo(new[]
        {
            new WalkStep(WalkStepKind.MoveTo, CorridorWatch.Corner, 1),
            new WalkStep(WalkStepKind.HoldPosition, CorridorWatch.Corner, 3),
            new WalkStep(WalkStepKind.Record, CorridorWatch.Corner, 1),
            new WalkStep(WalkStepKind.ReturnToCraft, CorridorWatch.Corner, 2),
        }));
    }

    [Test]
    public void ThePlaces_RunWestToEast_InTheDrawingsOrder_AndTheRangesAreTheSpecs()
    {
        Assert.That(CorridorWatch.Places.Select(p => p.Id), Is.EqualTo(new[]
        {
            CorridorWatch.Landing, CorridorWatch.Alcove, CorridorWatch.Corner, CorridorWatch.LabDoor,
        }));
        Assert.That(CorridorWatch.Places.Select(p => p.Metres), Is.Ordered.Ascending);
        Assert.That(CorridorWatch.Places.Select(p => p.Label), Is.EqualTo(new[]
        {
            "Landing Zone", "Alcove", "Corridor Corner", "Lab Door",
        }));
        Assert.That((CorridorWatch.SensorRange, CorridorWatch.DroneSight, CorridorWatch.RecorderReach), Is.EqualTo((30, 20, 25)));
    }

    [Test]
    public void TheCorner_IsTheOnlyCoverInTheDronesSight_AndInTheRecordersReachOfTheDoor()
    {
        var corner = CorridorWatch.Places.Single(p => p.Id == CorridorWatch.Corner);
        var door = CorridorWatch.Places.Single(p => p.Id == CorridorWatch.LabDoor);

        Assert.That(Math.Abs(CorridorWatch.DroneWatch - corner.Metres), Is.LessThanOrEqualTo(CorridorWatch.DroneSight));
        Assert.That(Math.Abs(door.Metres - corner.Metres), Is.LessThanOrEqualTo(CorridorWatch.RecorderReach));
        Assert.That(Math.Abs(CorridorWatch.DroneDock - corner.Metres), Is.GreaterThan(CorridorWatch.SensorRange),
            "a docked drone the corner could read would make a hold rule hold for the whole trip");
        Assert.That(corner.Metres, Is.GreaterThanOrEqualTo(CorridorWatch.SweepFrom));
        Assert.That(CorridorWatch.Places.Where(p => p.Id != CorridorWatch.Corner && p.Class == ContactClass.Cover)
            .All(p => Math.Abs(CorridorWatch.DroneWatch - p.Metres) > CorridorWatch.SensorRange), Is.True);
    }
}
