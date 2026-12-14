using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Story;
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
        var engine = new Vessel(Vessel.Campaign).Engine;
        var played = PublisherDemo.CreateDirector();
        director = played;
        return DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, played, program, fix,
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
    public void OnTheCampaign_TheArchiveIsLocked_UntilTheLawyersPlateIsAcknowledged()
    {
        // Campaign has the story's locks on: Investigation is closed through the Rift's trip and the
        // lawyer's plate, and the acknowledge that closes her plate records her request, which opens
        // it for the evidence bot's beat. Read at each beat's entry, as the presenter meets it.
        var engine = new Vessel(Vessel.Campaign).Engine;
        var locked = new Dictionary<string, bool>();

        DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, PublisherDemo.CreateDirector(),
            ArchiveRetrieval.Preset, DemoPlaythrough.AuthoredFix,
            e =>
            {
                var composer = new LaunchComposer(Vessel.Catalog, Vessel.Campaign, new ExecutorId("dock_a"));
                composer.Refresh(e.Engine.Snapshot);
                locked.TryAdd(e.BeatId, composer.KindLock(MissionKind.Investigation) is not null);
            });

        Assert.That(locked["rift"], Is.True);
        Assert.That(locked["lawyer"], Is.True);
        Assert.That(locked["evidence_bot"], Is.False);
        Assert.That(engine.Snapshot.StoryFlags, Is.EqualTo(new[] { LawyerRequest.Flag }));
    }

    [Test]
    public void OnFreePlaysVessel_ThePlaythroughRecordsTheRequestToo_AndNothingWaitedForIt()
    {
        // The flag is the lawyer beat's whatever the scenario, so a demo over a vessel with no locks
        // records it as harmlessly as Campaign does, and finishes the same way.
        var engine = new Vessel().Engine;
        var director = PublisherDemo.CreateDirector();

        DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Scenario, director,
            ArchiveRetrieval.Preset, DemoPlaythrough.AuthoredFix);

        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished));
        Assert.That(engine.Snapshot.StoryFlags, Is.EqualTo(new[] { LawyerRequest.Flag }));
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
        var engine = new Vessel(Vessel.Campaign).Engine;

        DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, PublisherDemo.CreateDirector(),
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
    /// <summary>
    /// A bot beat ends only once its ASSEMBLE order has finished. Ending it while the order was still
    /// carrying the bot to the hold opened the next beat on a bot that was not yet free stock, so the
    /// LOAD there planned a second bot behind it; that order finished mid-flight and paused the trip
    /// under the presenter.
    /// </summary>
    [Test]
    public void TheBeatAfterEachBot_OpensOnlyOnceTheBotsAssemblyOrderHasFinished()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        var open = new List<(string Beat, bool Extraction, bool Evidence)>();

        DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, PublisherDemo.CreateDirector(),
            ArchiveRetrieval.Preset, DemoPlaythrough.AuthoredFix,
            e =>
            {
                if (e.BeatId is "rift" or "program")
                    open.Add((e.BeatId,
                        RecipeOrder.UnderWay(e.Engine.Snapshot, new ItemId("extraction_bot")),
                        RecipeOrder.UnderWay(e.Engine.Snapshot, new ItemId("evidence_bot"))));
            });

        Assert.That(open, Is.EqualTo(new[] { ("rift", false, false), ("program", false, false) }));
    }

    /// <summary>
    /// The presenter's path makes one bot of each kind. Two of either means a LOAD ordered a bot the
    /// vessel had already made, which is material spent on nothing and a plan finishing mid-trip.
    /// </summary>
    [Test]
    public void ThePresentersPath_MakesOneBotOfEachKind()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;

        DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, PublisherDemo.CreateDirector(),
            ArchiveRetrieval.Preset, DemoPlaythrough.AuthoredFix);

        long Made(string bot) =>
            engine.Snapshot.Storages.Sum(s => s.Items.Where(i => i.Id.Value == bot).Sum(i => i.Amount))
            + engine.Snapshot.Missions.Where(m => MissionPhases.IsUnderWay(m.Phase))
                .Sum(m => m.Manifest.Where(a => a.Item.Value == bot).Sum(a => a.Quantity));

        Assert.That(Made("extraction_bot"), Is.EqualTo(1_000));
        Assert.That(Made("evidence_bot"), Is.EqualTo(1_000));
    }
}
