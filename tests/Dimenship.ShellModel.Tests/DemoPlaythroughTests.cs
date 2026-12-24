using Dimenship.Core.Content;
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
    [Test]
    public void ThePlaythrough_FromANewGame_EntersEveryBeatOnce_InThePresentersOrder()
    {
        var entered = new List<(int Index, string Id)>();
        var engine = new Vessel(Vessel.Campaign).Engine;
        var director = PublisherDemo.CreateDirector();

        var transitions = DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, director,
            e => entered.Add((e.Director.Index, e.BeatId)));

        Assert.That(PublisherDemo.DemoIsOver(director), Is.True, $"stuck on {director.Current.Id}");
        Assert.That(entered, Is.EqualTo(PublisherDemo.Beats.Take(PublisherDemo.DemoBeatCount).Select((b, i) => (i, b.Id))),
            "the campaign's lesson after the reply is no beat of the demo's, and has no checkpoint");
        Assert.That(transitions, Has.Count.EqualTo(PublisherDemo.DemoBeatCount));
        Assert.That(transitions[0], Is.EqualTo("tick 0: intro -> build_pad"));
        Assert.That(transitions[^1], Does.EndWith("reply -> share_field"));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing), "the demo leaves DIRECTIVE 8 on its briefing, unplayed");
    }

    /// <summary>
    /// The evidence mission is uploaded and always succeeds: one trip to the corridor, home, and the
    /// recording is next. A second trip would mean some beat still waits on a fix nobody can make.
    /// </summary>
    [Test]
    public void ThePlaythrough_FliesOneCorridorTrip_AndGoesStraightToTheLead()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;

        var transitions = DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, PublisherDemo.CreateDirector());

        Assert.That(engine.Snapshot.Missions.Where(m => m.Site.Value == "native_day_behind").Select(m => m.Phase),
            Is.EqualTo(new[] { MissionPhase.Delivered }));
        Assert.That(transitions, Has.One.EndsWith("watch -> lead"));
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
            beforeObserve: (_, state) =>
            {
                home ??= state.Snapshot.Missions.Any(m => m.Site.Value == "shallow_rift" && m.Phase == MissionPhase.Delivered
                    && m.Manifest.Sum(a => a.Quantity) == 2_000)
                    ? state.Snapshot.Tick
                    : null;
            });

        Assert.That(PublisherDemo.DemoIsOver(director), Is.True, $"stuck on {director.Current.Id}");
        Assert.That(transitions[^1], Does.EndWith("reply -> share_field"));
        Assert.That(home, Is.Not.Null, "the two-bot trip never came home");
        Assert.That(home + PublisherDemo.PresenterTicks, Is.LessThanOrEqualTo(director.LeadSubmittedAt!.Value + PublisherDemo.ReplyLagTicks - 20),
            "a presenter who reads the wait's briefing and presses ASSEMBLE at the Calm pace must still bring the crew home first");
    }

    /// <summary>
    /// The lesson after the demo says two miners split a small rock and that a free rock mends it. Flown on the field the
    /// play-through's crew trip met: Nearest Rock reports a split, the one the story quotes among them, and the program the
    /// lesson's hints lead to reports none and lands sooner. Without this a change to the content or the default seed could leave DIRECTIVE 8 naming a fault nobody sees.
    /// </summary>
    [Test]
    public void TheLessonPaysOff()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, PublisherDemo.CreateDirector());
        var seed = engine.State.Missions.Missions.Single(m => m.Target == Runs.RiftId && m.Bays.Count == 2).FieldSeed!.Value;

        var nearest = Runs.Of(2, Runs.NearestRock, seed);
        var taught = Runs.Of(2, Runs.FreeFirst, seed);

        Assert.That(PublisherDemo.PrefersFreeRocks(Runs.FreeFirst), Is.True, "the program the lesson's middle step ticks");
        Assert.That(nearest.Report.Where(n => n.Kind == RunNoteKind.Split), Is.Not.Empty);
        Assert.That(nearest.Report.Select(RunNote.Text), Does.Contain("BOTS 1 AND 2 SPLIT ROCK 1: 500 AND 200 KG"), "story section 3.6 quotes it");
        Assert.That(taught.Report.Where(n => n.Kind == RunNoteKind.Split), Is.Empty);
        Assert.That(taught.WorkTicks, Is.LessThan(nearest.WorkTicks), "story section 3.6: it lands sooner");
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

        var transitions = DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, director, takeSuggestions: false);

        Assert.That(PublisherDemo.DemoIsOver(director), Is.True, $"stuck on {director.Current.Id}");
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
    public void InSandbox_ThePlaythroughRecordsTheRequestToo_AndNothingWaitedForIt()
    {
        // The flag is the lawyer beat's whatever the scenario, so a demo over a vessel with no locks
        // records it as harmlessly as Campaign does, and finishes the same way.
        var engine = new Vessel().Engine;
        var director = PublisherDemo.CreateDirector();

        DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Scenario, director);

        Assert.That(PublisherDemo.DemoIsOver(director), Is.True);
        Assert.That(engine.Snapshot.StoryFlags, Is.EqualTo(new[] { LawyerRequest.Flag }));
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
            e =>
            {
                if (e.BeatId is "rift" or "watch")
                    open.Add((e.BeatId,
                        RecipeOrder.UnderWay(e.Engine.Snapshot, new ItemId("extraction_bot")),
                        RecipeOrder.UnderWay(e.Engine.Snapshot, new ItemId("evidence_bot"))));
            });

        Assert.That(open, Is.EqualTo(new[] { ("rift", false, false), ("watch", false, false) }));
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

        DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, PublisherDemo.CreateDirector());

        long Made(string bot) =>
            engine.Snapshot.Storages.Sum(s => s.Items.Where(i => i.Id.Value == bot).Sum(i => i.Amount))
            + engine.Snapshot.Missions.Where(m => MissionPhases.IsUnderWay(m.Phase))
                .Sum(m => m.Manifest.Where(a => a.Item.Value == bot).Sum(a => a.Quantity));

        Assert.That(Made("extraction_bot"), Is.EqualTo(2_000));
        Assert.That(Made("evidence_bot"), Is.EqualTo(1_000));
    }

    /// <summary>What the lesson is for: the second Rift trip's cargo goes home with nobody pressing UNLOAD.</summary>
    [Test]
    public void AfterTheLesson_TheCrewsCargoGoesToTheHold_ByItself()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Campaign, PublisherDemo.CreateDirector());

        Assert.That(engine.Snapshot.Missions.Where(m => m.Site.Value == "shallow_rift").Select(m => m.Phase),
            Is.EqualTo(new[] { MissionPhase.Delivered, MissionPhase.Delivered }));
        Assert.That(engine.Snapshot.Storages.Single(s => s.Id.Value == "dock_a_hold").Items.Where(i => i.Id.Value == "matter_mix").Sum(i => i.Amount), Is.Zero);
    }
}
