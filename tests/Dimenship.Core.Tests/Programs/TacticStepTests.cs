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
    public void TheJson_RefusesATactic_BesideAnotherVerb_WithAnOperand_WithNoName_AndInAStage()
    {
        IReadOnlyList<string> Refused(RuleStepDto step)
        {
            var paths = new List<string>();
            ProgramJson.Read(new[] { new RuleDto { Name = "Fly", Body = new[] { step } } }, (path, _) => paths.Add(path));
            return paths;
        }

        Assert.That(Refused(new RuleStepDto { Tactics = "circle", Return = "craft" }), Is.EqualTo(new[] { "rules[0].body[0]" }));
        Assert.That(Refused(new RuleStepDto { Tactics = "circle", Percent = 3 }), Is.EqualTo(new[] { "rules[0].body[0].percent" }));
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
