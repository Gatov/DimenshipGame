using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The presenter's path as a function: the demo played from a new game, and from a world a
/// checkpoint put back, by commands the shell can issue and nothing else.
/// </summary>
public class DemoPlaythroughTests
{
    private static IReadOnlyList<string> PlayFresh(
        MissionProgram program, MissionProgram fix, List<(int Visit, string Id)> entered, out DemoDirector director)
    {
        var engine = new Vessel().Engine;
        var played = PublisherDemo.CreateDirector();
        director = played;
        return DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Scenario, played, program, fix,
            e => entered.Add((e.Visit, e.BeatId)));
    }

    [Test]
    public void ThePlaythrough_FromANewGame_EntersTwelveBeats_InThePresentersOrder()
    {
        var entered = new List<(int Visit, string Id)>();

        var transitions = PlayFresh(ArchiveRetrieval.Preset, DemoPlaythrough.AuthoredFix, entered, out var director);

        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished), $"stuck on {director.Current.Id}");
        Assert.That(entered.Select(e => e.Id), Is.EqualTo(new[]
        {
            "intro", "build_pad", "extraction_bot", "rift", "lawyer", "evidence_bot", "program", "archive",
            "debrief", "fix", "debrief", "evidence",
        }));
        Assert.That(entered.Select(e => e.Visit), Is.EqualTo(Enumerable.Range(0, 12)));
        Assert.That(transitions, Has.Count.EqualTo(12));
        Assert.That(transitions[0], Is.EqualTo("tick 0: intro -> build_pad"));
        Assert.That(transitions[^1], Does.EndWith("evidence -> finished"));
    }

    [Test]
    public void ThePlaythrough_WithTheFixFromTheStart_GoesStraightToTheEvidence()
    {
        var entered = new List<(int Visit, string Id)>();

        var transitions = PlayFresh(DemoPlaythrough.AuthoredFix, DemoPlaythrough.AuthoredFix, entered, out var director);

        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished), $"stuck on {director.Current.Id}");
        Assert.That(director.LastDebrief!.Outcome.Kind, Is.EqualTo(OutcomeKind.Recovered));
        Assert.That(entered.Select(e => e.Id), Does.Not.Contain("fix"));
        Assert.That(transitions, Has.None.Contain("fix"));
        Assert.That(transitions.Select(t => t[(t.IndexOf(": ", StringComparison.Ordinal) + 2)..]),
            Does.Contain("debrief -> evidence"));
    }

    [Test]
    public void TheProgramOnScreen_IsThePresetAtTheFixBeat_AndTheFixOnceThePresenterHasMadeIt()
    {
        var seen = new List<(string Id, bool IsFix)>();
        var engine = new Vessel().Engine;

        DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Scenario, PublisherDemo.CreateDirector(),
            ArchiveRetrieval.Preset, DemoPlaythrough.AuthoredFix,
            e => seen.Add((e.BeatId, ReferenceEquals(e.Program, DemoPlaythrough.AuthoredFix))));

        Assert.That(seen.Where(s => s.Id == "fix").Select(s => s.IsFix), Is.EqualTo(new[] { false }));
        Assert.That(seen.Where(s => s.Id == "debrief").Select(s => s.IsFix), Is.EqualTo(new[] { false, true }));
    }

    [Test]
    public void TheAuthoredFix_WaitsForThePatrolBeforeTakingTheSample_AndThePresetDoesNot()
    {
        var rule3 = DemoPlaythrough.AuthoredFix.Rules[2].Then;

        Assert.That(rule3.OfType<MissionAction>().Select(a => a.Kind),
            Is.EqualTo(new[] { MissionActionKind.WaitForPatrol, MissionActionKind.TakeSample }));
        Assert.That(ArchiveRetrieval.Resolve(DemoPlaythrough.AuthoredFix).Kind, Is.EqualTo(OutcomeKind.Recovered));
        Assert.That(ArchiveRetrieval.Resolve(ArchiveRetrieval.Preset).Kind, Is.EqualTo(OutcomeKind.Scorched));
    }
}
