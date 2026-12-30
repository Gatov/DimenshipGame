using Dimenship.Core.Content;
using Dimenship.Core.Content.Json;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Programs;

/// <summary>
/// <c>tactics = circle</c> as the program's language holds it (fighter programs spec, Decisions 15 and 19): how it prints, how it is
/// written, and who may say it.
/// </summary>
public sealed class TacticStepTests
{
    private static readonly TacticId Circle = new("circle");
    private static readonly ProgramFor Fighters = ProgramFor.OfPurpose(new PurposeId("combat"));

    private static IReadOnlyList<ProgramRule> Saying(params RuleStep[] steps) => new[] { new ProgramRule("Fly", steps) };

    private static IReadOnlyList<ProgramFault> Faults(ProgramFor type, params RuleStep[] steps) =>
        ProgramCheck.Faults(type, Saying(steps), Shipped.Catalog);

    [Test]
    public void ATactic_PrintsByItsLabel() =>
        Assert.That(RuleText.Words(new SetTactics(new TacticId("break_distance")), Shipped.Catalog), Is.EqualTo("tactics = break distance"));

    [Test]
    public void TheJson_RoundTrips_AndIsAVerbOfItsOwn()
    {
        var written = ProgramJson.Write(Saying(new SetTactics(Circle)));

        Assert.That(written[0].Body![0], Is.EqualTo(new RuleStepDto { Tactics = "circle" }));
        Assert.That(
            ProgramJson.Read(written, (path, message) => Assert.Fail($"{path}: {message}"))![0].Body, Is.EqualTo(new[] { new SetTactics(Circle) }));
    }

    [Test]
    public void TheJson_HoldsThePercent_WhereOneIsSaid()
    {
        var step = new SetTactics(Circle, 110);
        var written = ProgramJson.Write(Saying(step));

        Assert.That(written[0].Body![0], Is.EqualTo(new RuleStepDto { Tactics = "circle", Percent = 110 }));
        Assert.That(ProgramJson.Read(written, (path, message) => Assert.Fail($"{path}: {message}"))![0].Body, Is.EqualTo(new[] { step }));
    }

    [Test]
    public void TheJson_RefusesATactic_BesideAnotherVerb_WithAnOperand_WithNoName_AndInAStage()
    {
        IReadOnlyList<string> Refused(RuleStepDto step)
        {
            var paths = new List<string>();
            ProgramJson.Read(new[] { new RuleDto { Name = "Fly", Body = new[] { step } } }, (path, _) => paths.Add(path));
            return paths;
        }

        Assert.That(Refused(new RuleStepDto { Tactics = "circle", Return = "craft" }), Is.EqualTo(new[] { "rules[0].body[0]" }));
        Assert.That(Refused(new RuleStepDto { Tactics = "circle", Runs = 3 }), Is.EqualTo(new[] { "rules[0].body[0].runs" }));
        Assert.That(Refused(new RuleStepDto { Tactics = "circle", Percent = 3_000_000_000 }), Is.EqualTo(new[] { "rules[0].body[0].percent" }));
        Assert.That(Refused(new RuleStepDto { Tactics = "" }), Is.EqualTo(new[] { "rules[0].body[0].tactics" }));
        Assert.That(
            Refused(new RuleStepDto { Target = "enemy", Stages = new[] { new RuleStepDto { Tactics = "circle", Sort = "distance", Order = "low" } } }),
            Is.EqualTo(new[] { "rules[0].body[0].stages[0].tactics" }));
    }

    [Test]
    public void AFightersProgram_MaySetEveryTacticItsPurposeLists_AndNoOther()
    {
        foreach (var tactic in Shipped.Catalog.Tactics)
        {
            Assert.That(Faults(Fighters, new SetTactics(tactic.Id)), Is.Empty);
        }

        var wrong = Faults(Fighters, new SetTactics(new TacticId("loop"))).Single();
        Assert.That((wrong.Path, wrong.Message), Is.EqualTo(("rules[0].body[0].tactics", "There are no tactics 'loop' for fighting drones.")));
    }

    [Test]
    public void ANumber_PrintsAfterTheTactic() =>
        Assert.That(RuleText.Words(new SetTactics(Circle, 110), Shipped.Catalog), Is.EqualTo("tactics = circle at 110 % of best range"));

    [Test]
    public void ANumber_IsForATacticThatHoldsARange_AndWithinItsLimits()
    {
        (string, string)? Wrong(string tactic, int percent) =>
            Faults(Fighters, new SetTactics(new TacticId(tactic), percent)).Select(f => ((string, string)?)(f.Path, f.Message)).SingleOrDefault();

        foreach (var tactic in new[] { "head_on", "circle" })
        {
            Assert.That((Wrong(tactic, 50), Wrong(tactic, 120)), Is.EqualTo(((ValueTuple<string, string>?)null, (ValueTuple<string, string>?)null)), tactic);
        }

        const string At = "rules[0].body[0].percent";
        Assert.That(Wrong("circle", 121), Is.EqualTo((At, "'circle' is flown at 50 to 120 % of best range, not 121.")));
        Assert.That(Wrong("head_on", 49), Is.EqualTo((At, "'head on' is flown at 50 to 120 % of best range, not 49.")));
        Assert.That(Wrong("break_distance", 100), Is.EqualTo((At, "'break distance' holds no range.")));
        Assert.That(Wrong("retreat", 100), Is.EqualTo((At, "'retreat' holds no range.")));
        Assert.That(
            ProgramCheck.Faults(Fighters, Saying(new SetTactics(new TacticId("loop"), 100)), Shipped.Catalog).Select(f => f.Path),
            Is.EqualTo(new[] { "rules[0].body[0].tactics" }), "one fault is one message");
    }

    /// <summary>Review Focus 5: a tactic in a program whose bots do not fight would be a line nobody ever reads.</summary>
    [Test]
    public void AMinersProgram_AndAFacilitys_MaySetNone()
    {
        foreach (var type in new[]
                 {
                     ProgramFor.OfPurpose(new PurposeId("mining")), ProgramFor.OfPurpose(new PurposeId("evidence")),
                     ProgramFor.Of(FacilityType.Factory), ProgramFor.Of(FacilityType.MissionDock),
                 })
        {
            var fault = Faults(type, new SetTactics(Circle)).Single();
            Assert.That(fault.Path, Does.StartWith("rules[0].body[0]"), $"{type}");
        }
    }
}
