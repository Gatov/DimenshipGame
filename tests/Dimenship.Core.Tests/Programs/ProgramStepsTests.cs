using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Programs;

/// <summary>
/// How long a program is, which is what it costs of the computer: each condition and each action once, and nothing for a name
/// or an <c>else</c> (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 3).
/// </summary>
public class ProgramStepsTests
{
    [TestCase("basic", 5)]
    [TestCase("full_load", 5)]
    [TestCase("basic_reactor", 14)]
    [TestCase("empty", 0)]
    public void Steps_CountEachConditionAndEachAction(string program, int steps) =>
        Assert.That(ProgramPath.Steps(Shipped.Catalog.Program(new ProgramId(program))!), Is.EqualTo(steps));

    [Test]
    public void ANameAndAnElse_AreNoSteps()
    {
        var asks = new FactHolds(Fact.HasNoJob);
        var alone = Program("Rule", SpecPrograms.If(asks, new RuleStep[] { new LoadJob(null) }));

        Assert.That(ProgramPath.Steps(alone), Is.EqualTo(2));
        Assert.That(ProgramPath.Steps(Program("A much longer name", alone.Rules[0].Body[0])), Is.EqualTo(2));
        Assert.That(
            ProgramPath.Steps(Program("Rule", SpecPrograms.If(asks, new RuleStep[] { new LoadJob(null) }, Array.Empty<RuleStep>()))),
            Is.EqualTo(2), "an else with nothing in it");
        Assert.That(
            ProgramPath.Steps(Program("Rule", SpecPrograms.If(asks, new RuleStep[] { new LoadJob(null) }, new RuleStep[] { new ExitProgram() }))),
            Is.EqualTo(3), "and with one step in it");
    }

    /// <summary>A target is one action, however many stages pick it. No facility's program has one; a bot's runs on the bot.</summary>
    [Test]
    public void ATarget_IsOneAction() =>
        Assert.That(
            ProgramPath.Steps(Program("Find", new SetTarget(new TargetKindId("rock"), new TargetStage[]
            {
                new SortBy("distance", SortOrder.Low), new SortBy("load", SortOrder.High),
            }))),
            Is.EqualTo(1));

    private static FacilityProgram Program(string rule, params RuleStep[] body) =>
        new(new("test"), "Test", FacilityType.Factory, new[] { new ProgramRule(rule, body) });
}
