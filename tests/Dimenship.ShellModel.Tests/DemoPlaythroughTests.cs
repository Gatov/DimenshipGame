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
    public void ThePlaythrough_FromANewGame_EntersFourteenBeats_InThePresentersOrder()
    {
        var entered = new List<(int Visit, string Id)>();

        var transitions = PlayFresh(CorridorWatch.Preset, DemoPlaythrough.AuthoredFix, entered, out var director);

        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished), $"stuck on {director.Current.Id}");
        Assert.That(entered.Select(e => e.Id), Is.EqualTo(new[]
        {
            "intro", "build_pad", "extraction_bot", "rift", "lawyer", "evidence_bot", "program", "watch",
            "debrief", "fix", "debrief", "lead", "prepare", "reply",
        }));
        Assert.That(entered.Select(e => e.Visit), Is.EqualTo(Enumerable.Range(0, 14)));
        Assert.That(transitions, Has.Count.EqualTo(14));
        Assert.That(transitions[0], Is.EqualTo("tick 0: intro -> build_pad"));
        Assert.That(transitions[^1], Does.EndWith("reply -> finished"));
    }

    /// <summary>
    /// The wait is tuned so a presenter who takes every suggestion brings the two-bot trip home a
    /// little before Mara answers (demo design, Decision 6): the reply then lands on a vessel that is
    /// ready, and the trip is never cut short under a rising plate. The playthrough presses ASSEMBLE on
    /// the tick the lead goes in; a presenter first reads the wait's briefing with the clock running at
    /// the demo's speed, which <see cref="PublisherDemo.PresenterTicks"/> stands for.
    /// </summary>
    [Test]
    public void ThePlaythrough_BringsTheCrewTripHome_BeforeMarasReply()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        var director = PublisherDemo.CreateDirector();
        long? home = null;

        var transitions = DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, director,
            CorridorWatch.Preset, DemoPlaythrough.AuthoredFix,
            beforeObserve: (_, state) =>
            {
                home ??= state.Snapshot.Missions.Any(m => m.Site.Value == "shallow_rift" && m.Phase == MissionPhase.Delivered
                    && m.Manifest.Sum(a => a.Quantity) == 2_000)
                    ? state.Snapshot.Tick
                    : null;
            });

        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished), $"stuck on {director.Current.Id}");
        Assert.That(transitions[^1], Does.EndWith("reply -> finished"));
        Assert.That(home, Is.Not.Null, "the two-bot trip never came home");
        Assert.That(home + PublisherDemo.PresenterTicks, Is.LessThanOrEqualTo(director.LeadSubmittedAt!.Value + PublisherDemo.ReplyLagTicks - 20),
            "a presenter who reads the wait's briefing and presses ASSEMBLE at the Calm pace must still bring the crew home first");
    }

    /// <summary>
    /// The suggestions are suggestions: a presenter who takes none still reaches Mara's reply, on her
    /// clock and no other.
    /// </summary>
    [Test]
    public void ThePlaythrough_WithNoSuggestionsTaken_StillEndsOnTheReply()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        var director = PublisherDemo.CreateDirector();

        var transitions = DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, director,
            CorridorWatch.Preset, DemoPlaythrough.AuthoredFix, takeSuggestions: false);

        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished), $"stuck on {director.Current.Id}");
        Assert.That(transitions, Does.Contain($"tick {director.LeadSubmittedAt!.Value + PublisherDemo.ReplyLagTicks}: prepare -> reply"));
        Assert.That(engine.Snapshot.Missions.Count(m => m.Site.Value == "shallow_rift"), Is.EqualTo(1));
    }

    [Test]
    public void OnTheCampaign_TheDayBehindIsLocked_UntilTheLawyersPlateIsAcknowledged()
    {
        // Campaign has the story's locks on: Investigation is closed through the Rift's trip and the
        // lawyer's plate, and the acknowledge that closes her plate records her request, which opens
        // it for the evidence bot's beat. Read at each beat's entry, as the presenter meets it.
        var engine = new Vessel(Vessel.Campaign).Engine;
        var locked = new Dictionary<string, bool>();

        DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, PublisherDemo.CreateDirector(),
            CorridorWatch.Preset, DemoPlaythrough.AuthoredFix,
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
            CorridorWatch.Preset, DemoPlaythrough.AuthoredFix);

        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished));
        Assert.That(engine.Snapshot.StoryFlags, Is.EqualTo(new[] { LawyerRequest.Flag }));
    }

    [Test]
    public void ThePlaythrough_WithTheFixFromTheStart_GoesStraightToTheEvidence()
    {
        var entered = new List<(int Visit, string Id)>();

        var transitions = PlayFresh(DemoPlaythrough.AuthoredFix, DemoPlaythrough.AuthoredFix, entered, out var director);

        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished), $"stuck on {director.Current.Id}");
        Assert.That(director.LastDebrief!.Outcome.Kind, Is.EqualTo(OutcomeKind.Recorded));
        Assert.That(entered.Select(e => e.Id), Does.Not.Contain("fix"));
        Assert.That(transitions, Has.None.Contain("fix"));
        Assert.That(transitions.Select(t => t[(t.IndexOf(": ", StringComparison.Ordinal) + 2)..]),
            Does.Contain("debrief -> lead"));
    }

    [Test]
    public void TheProgramOnScreen_IsThePresetAtTheFixBeat_AndTheFixOnceThePresenterHasMadeIt()
    {
        var seen = new List<(string Id, bool IsFix)>();
        var engine = new Vessel(Vessel.Campaign).Engine;

        DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, PublisherDemo.CreateDirector(),
            CorridorWatch.Preset, DemoPlaythrough.AuthoredFix,
            e => seen.Add((e.BeatId, ReferenceEquals(e.Program, DemoPlaythrough.AuthoredFix))));

        Assert.That(seen.Where(s => s.Id == "fix").Select(s => s.IsFix), Is.EqualTo(new[] { false }));
        Assert.That(seen.Where(s => s.Id == "debrief").Select(s => s.IsFix), Is.EqualTo(new[] { false, true }));
    }

    [Test]
    public void TheAuthoredFix_HoldsWhileAHostileIsNear_AndThePresetReadsNoHostile()
    {
        var added = DemoPlaythrough.AuthoredFix.Rules[^1];

        Assert.That(added.When!.Kind, Is.EqualTo(MissionConditionKind.ContactDistance));
        Assert.That(added.When.Subject, Is.EqualTo(new MissionSubject(MissionSelector.Nearest, ContactClass.Hostile)));
        Assert.That(added.Then.OfType<MissionAction>().Select(a => a.Kind), Is.EqualTo(new[] { MissionActionKind.HoldPosition }));
        Assert.That(CorridorWatch.Preset.Rules.Any(r => r.When?.Subject?.Class == ContactClass.Hostile), Is.False);
        Assert.That(CorridorWatch.Resolve(DemoPlaythrough.AuthoredFix).Kind, Is.EqualTo(OutcomeKind.Recorded));
        Assert.That(CorridorWatch.Resolve(CorridorWatch.Preset).Kind, Is.EqualTo(OutcomeKind.Spotted));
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
            CorridorWatch.Preset, DemoPlaythrough.AuthoredFix,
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
    /// The presenter's path makes one evidence bot and two extraction bots, the second while Mara
    /// checks. A third of either means an order for a bot the vessel had already made, which is
    /// material spent on nothing and a plan finishing mid-trip.
    /// </summary>
    [Test]
    public void ThePresentersPath_MakesTwoExtractionBots_AndOneEvidenceBot()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;

        DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, PublisherDemo.CreateDirector(),
            CorridorWatch.Preset, DemoPlaythrough.AuthoredFix);

        long Made(string bot) =>
            engine.Snapshot.Storages.Sum(s => s.Items.Where(i => i.Id.Value == bot).Sum(i => i.Amount))
            + engine.Snapshot.Missions.Where(m => MissionPhases.IsUnderWay(m.Phase))
                .Sum(m => m.Manifest.Where(a => a.Item.Value == bot).Sum(a => a.Quantity));

        Assert.That(Made("extraction_bot"), Is.EqualTo(2_000));
        Assert.That(Made("evidence_bot"), Is.EqualTo(1_000));
    }
}
