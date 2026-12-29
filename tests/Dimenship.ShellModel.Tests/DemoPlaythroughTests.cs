using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Missions;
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

        var transitions = DemoPlaythrough.Run(engine, Vessel.Catalog, director,
            e => entered.Add((e.Director.Index, e.BeatId)));

        Assert.That(PublisherDemo.DemoIsOver(director), Is.True, $"stuck on {director.Current.Id}");
        Assert.That(entered, Is.EqualTo(PublisherDemo.Beats.Take(PublisherDemo.DemoBeatCount).Select((b, i) => (i, b.Id))),
            "the campaign's lesson after the reply is no beat of the demo's, and has no checkpoint");
        Assert.That(transitions, Has.Count.EqualTo(PublisherDemo.DemoBeatCount));
        Assert.That(transitions[0], Is.EqualTo("tick 0: intro -> build_pad"));
        Assert.That(transitions[^1], Does.EndWith("reply -> share_field"));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing), "the demo leaves DIRECTIVE 9 on its briefing, unplayed");
    }

    /// <summary>
    /// The tick each checkpoint was recorded at before a bot had fittings (bot equipment spec, Decision 12): the demo's bots
    /// cost, work and fly as the two fixed bots did. One that moves is reported to the owner and marked here, never tuned away.
    /// </summary>
    [Test]
    public void TheDemo_PlaysThrough_WithNoCheckpointsTickMoved()
    {
        var entered = new List<(string, long)>();

        DemoPlaythrough.Run(new Vessel(Vessel.Campaign).Engine, Vessel.Catalog, PublisherDemo.CreateDirector(),
            e => entered.Add((e.BeatId, e.Engine.Snapshot.Tick)));

        Assert.That(entered, Is.EqualTo(new[]
        {
            ("intro", 0L), ("build_pad", 0L), ("extraction_bot", 146L), ("rift", 265L), ("automate_pad", 548L), ("lawyer", 548L),
            ("evidence_bot", 548L), ("watch", 971L), ("lead", 1221L), ("answer", 1221L), ("prepare", 1221L), ("tune_miners", 1640L), ("reply", 2081L),
        }));
    }

    /// <summary>What the demo pressed on a beat, in order, and the bots it left.</summary>
    private static (IReadOnlyList<string> Presses, IReadOnlyList<BotState> Bots) PressedOn(string beat)
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        var presses = new List<string>();
        DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector(), pressed: (on, press) =>
        {
            if (on == beat)
                presses.Add(press);
        });
        return (presses, engine.Snapshot.Bots);
    }

    [Test]
    public void TheFirstMiner_IsBuiltBy_NewBot_Hauler_AutoFitMining_Assemble()
    {
        var (presses, bots) = PressedOn("extraction_bot");

        Assert.That(presses, Is.EqualTo(new[] { "take NEW BOT", "take HAULER", "take AUTO FIT, Mining rocks", "take ASSEMBLE", "take CONFIRM ASSEMBLE" }));
        Assert.That(bots[0].Build, Is.EqualTo(Runs.Set(Runs.Mining, new ItemId("hauler"))));
    }

    [Test]
    public void TheEvidenceBot_IsASurveyor_WithTheCameraFittedByHand()
    {
        var (presses, bots) = PressedOn("evidence_bot");

        Assert.That(presses, Is.EqualTo(new[]
        {
            "take NEW BOT", "take SURVEYOR", "open the TOOL box", "fit the High-Res Evidence Camera", "take ASSEMBLE", "take CONFIRM ASSEMBLE",
        }));
        Assert.That(bots[1].Build, Is.EqualTo(Runs.Set(Runs.Evidence, new ItemId("surveyor"))));
    }

    [Test]
    public void TheSecondMiner_IsACopyOfTheFirst()
    {
        var (presses, _) = PressedOn("prepare");
        Assert.That(presses, Is.EqualTo(new[] { "take NEW BOT", "take COPY OF the first miner", "take ASSEMBLE", "take CONFIRM ASSEMBLE" }));

        // A first miner that is no basic Hauler, or a second built from the basic set again would pass for a copy.
        var vessel = new Vessel();
        vessel.Commission(new ExecutorId("dock_a"));
        vessel.Put(vessel.Engine.State.Vessel.Hold, new ItemId("basic_metals"), 2_000_000);
        vessel.Put(vessel.Engine.State.Vessel.Hold, new ItemId("technical_materials"), 200_000);
        vessel.PutInHangar(Runs.Set(Runs.Mining, new ItemId("surveyor")).With("power", new FittingId("power_core_mk2")));
        vessel.Tick();
        PlayFrom("prepare", vessel, () => vessel.Engine.Snapshot.Bots.Count == 2);

        var bots = vessel.Engine.Snapshot.Bots;
        Assert.That(bots.Select(b => b.Build).Distinct().Count(), Is.EqualTo(1));
        Assert.That(bots.Select(b => b.Program), Is.All.EqualTo(new ProgramId("nearest_rock")));
        Assert.That(bots[1].Name, Is.Not.EqualTo(bots[0].Name));
    }

    /// <summary>A press the Robotics screen does not take fails the run where it stands, and not later as a bot that never came.</summary>
    [Test]
    public void APressRoboticsWillNotTake_StopsTheRun_ByName()
    {
        var vessel = new Vessel();
        for (var bot = 0; bot < 6; bot++)
            vessel.PutInHangar(Vessel.Bare(Runs.Miner));
        vessel.Tick();

        var stopped = Assert.Throws<InvalidOperationException>(() => PlayFrom("extraction_bot", vessel, () => false));

        Assert.That(stopped!.Message, Does.Contain("On 'extraction_bot'").And.Contain("the Robotics screen would not take ASSEMBLE").And.Contain("HANGAR FULL"));
    }

    /// <summary>Plays from the briefing of <paramref name="beat"/> until <paramref name="reached"/>, or to the demo's end.</summary>
    private static void PlayFrom(string beat, Vessel vessel, Func<bool> reached)
    {
        var director = PublisherDemo.CreateDirector();
        director.Restore(new DirectorMemory(PublisherDemo.Beats.ToList().FindIndex(b => b.Id == beat), 0));
        try
        {
            DemoPlaythrough.Run(vessel.Engine, Vessel.Catalog, director, beforeObserve: (_, _) =>
            {
                if (reached())
                    throw new OperationCanceledException();
            });
        }
        catch (OperationCanceledException)
        {
        }
    }

    /// <summary>
    /// The miners' lesson costs the presses it had: one edit on the Programs screen, APPLY and one launch. The miners are home
    /// when it begins, so the copy reaches both; one away would keep the shipped program and leave the lesson open.
    /// </summary>
    [Test]
    public void TheDemo_PlaysThrough_WithThePressesItHad()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        IReadOnlyList<BotState>? miners = null;

        DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector(),
            e =>
            {
                if (e.BeatId == "tune_miners")
                    miners = engine.Snapshot.Bots.Where(b => b.Purpose == Runs.Mining).ToList();
            });

        Assert.That(miners!.Select(b => (b.Hangar?.Value, b.Program?.Value)), Is.EqualTo(new[] { ("hangar", "nearest_rock"), ("hangar", "nearest_rock") }));
        var played = engine.Snapshot;
        var written = played.Programs.Where(p => p.Id.IsWritten && p.For == ProgramFor.OfPurpose(Runs.Mining)).Select(p => p.Id).ToList();
        Assert.That(written, Has.Count.EqualTo(1), "one copy, made by the first edit");
        Assert.That(played.Bots.Where(b => b.Purpose == Runs.Mining).Select(b => b.Program), Is.All.EqualTo(written[0]));
        Assert.That(CrewsOf(played), Has.Count.EqualTo(2), "one trip before the lesson and one after it");
    }

    /// <summary>
    /// The evidence mission is uploaded and always succeeds: one trip to the corridor, home, and the
    /// recording is next. A second trip would mean some beat still waits on a fix nobody can make.
    /// </summary>
    [Test]
    public void ThePlaythrough_FliesOneCorridorTrip_AndGoesStraightToTheLead()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;

        var transitions = DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector());

        Assert.That(engine.Snapshot.Missions.Where(m => m.Site.Value == "native_day_behind").Select(m => m.Phase),
            Is.EqualTo(new[] { MissionPhase.Delivered }));
        Assert.That(transitions, Has.One.EndsWith("watch -> lead"));
    }

    /// <summary>
    /// The wait is tuned so a presenter who follows the hints brings the taught crew home a little before Mara answers (demo
    /// design, Decision 6), so its report can be read before the glass rises. The playthrough presses each button on the
    /// tick it can; a presenter reads two briefings and edits a program with the clock running at the demo's speed, which
    /// <see cref="PublisherDemo.PresenterTicks"/> stands for.
    /// </summary>
    [Test]
    public void ThePlaythrough_BringsTheTaughtCrewHome_BeforeMarasReply()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        var director = PublisherDemo.CreateDirector();
        long? home = null;

        var transitions = DemoPlaythrough.Run(engine, Vessel.Catalog, director,
            beforeObserve: (_, state) =>
            {
                home ??= PublisherDemo.FullLoadTrips(state.Snapshot).Any(m => m.Phase == MissionPhase.Delivered)
                    ? state.Snapshot.Tick
                    : null;
            });

        Assert.That(PublisherDemo.DemoIsOver(director), Is.True, $"stuck on {director.Current.Id}");
        Assert.That(transitions[^1], Does.EndWith("reply -> share_field"));
        Assert.That(home, Is.Not.Null, "the taught crew never came home");
        Assert.That(home + PublisherDemo.PresenterTicks, Is.LessThanOrEqualTo(director.LeadSubmittedAt!.Value + PublisherDemo.ReplyLagTicks - 20),
            "a presenter at the Calm pace must still bring the crew home first");
    }

    /// <summary>
    /// The demo's high point for programs (demo teaches the miners spec, Decision 3): the same two bots, sent again on the
    /// program the hints lead to, are home more than a minute sooner, and the trip's report says both times. The two fields
    /// never change, so a change to the content or the default seed that spoils the comparison fails here and not in front
    /// of a publisher.
    /// </summary>
    [Test]
    public void TheMinersLesson_PaysOffOnTheNextTrip_AndTheReportSaysSo()
    {
        var crews = CrewsOf(PlayedDemo());

        Assert.That(crews.Select(m => TripClock.TripLength(Runs.Rift, m.Work!)), Is.EqualTo(new[] { 217L, 149L }));
        Assert.That(MissionMonitorModel.Compared(crews[1], Runs.Rift, crews), Is.EqualTo("HOME IN 2:29. LAST TRIP WITH 2 BOTS: 3:37"), "the story quotes it");
        Assert.That(
            Runs.Of(2, Runs.NearestRock, crews[1].FieldSeed!.Value).WorkTicks, Is.GreaterThan(crews[1].Run!.WorkTicks),
            "the program's doing and not the field's: the shipped one is slower on the same rocks");
    }

    /// <summary>
    /// The lesson after the demo says two miners still split a rock and that a free rock mends it. Flown on the field the
    /// demo's last crew met: their program reports the split the story quotes, and the same with the lesson's sort above
    /// it reports none. Without this DIRECTIVE 9 could be left naming a fault nobody sees.
    /// </summary>
    [Test]
    public void TheCampaignsLesson_PaysOff()
    {
        var played = PlayedDemo();
        var last = CrewsOf(played)[1];
        var program = last.Crew![0];
        var target = ProgramPath.All(program.Rules).Single(s => s.Step is SetTarget);
        var stages = ((SetTarget)target.Step).Stages.Prepend(new SortBy("locks", SortOrder.Low)).ToList();
        var taught = program with { Rules = ProgramPath.WithStep(program.Rules, target.Path, (SetTarget)target.Step with { Stages = stages }) };

        Assert.That(PublisherDemo.PrefersFreeRocks(program), Is.False);
        Assert.That(PublisherDemo.PrefersFreeRocks(taught), Is.True, "the program the lesson's middle step ticks");
        Assert.That(MissionMonitorModel.ReportOf(last, played), Does.Contain("HM-K8 AND HM-B3 SPLIT ROCK 2: 982 AND 800 KG"), "story section 3.6 quotes it");
        Assert.That(Runs.Of(2, taught, last.FieldSeed!.Value).Report.Where(n => n.Kind == RunNoteKind.Split), Is.Empty);
    }

    private static WorldSnapshot PlayedDemo()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector());
        return engine.Snapshot;
    }

    /// <summary>The demo's two trips with two bots, in the order they flew: on Nearest Rock, then on the lesson's program.</summary>
    private static IReadOnlyList<MissionState> CrewsOf(WorldSnapshot played) =>
        played.Missions.Where(m => m.Site == Runs.RiftId && m.Bays.Count == 2).ToList();

    /// <summary>Mara keeps her own time: the demo reaches her reply on the tick it comes, whatever was done sooner.</summary>
    [Test]
    public void ThePlaythrough_ReachesTheReply_OnMarasClock()
    {
        var director = PublisherDemo.CreateDirector();

        var transitions = DemoPlaythrough.Run(new Vessel(Vessel.Campaign).Engine, Vessel.Catalog, director);

        Assert.That(transitions, Does.Contain($"tick {director.LeadSubmittedAt!.Value + PublisherDemo.ReplyLagTicks}: tune_miners -> reply"));
    }

    [Test]
    public void OnTheCampaign_TheDayBehindIsLocked_UntilTheLawyersPlateIsAcknowledged()
    {
        // Campaign has the story's locks on: Investigation is closed through the Rift's trip and the
        // lawyer's plate, and the acknowledge that closes her plate records her request, which opens
        // it for the evidence bot's beat. Read at each beat's entry, as the presenter meets it.
        var engine = new Vessel(Vessel.Campaign).Engine;
        var locked = new Dictionary<string, bool>();

        DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector(),
            e =>
            {
                var composer = new LaunchComposer(Vessel.Catalog, e.Engine.Snapshot, new ExecutorId("dock_a"));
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

        DemoPlaythrough.Run(engine, Vessel.Catalog, director);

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

        DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector(),
            e =>
            {
                if (e.BeatId is "rift" or "watch")
                    open.Add((e.BeatId,
                        BotOrder.UnderWay(e.Engine.Snapshot, Vessel.Catalog, Runs.Mining),
                        BotOrder.UnderWay(e.Engine.Snapshot, Vessel.Catalog, Runs.Evidence)));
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

        DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector());

        Assert.That(engine.Snapshot.Bots.Select(b => b.Purpose), Is.EqualTo(new[] { Runs.Mining, Runs.Evidence, Runs.Mining }));
    }

    /// <summary>What the lesson is for: the later Rift trips' cargo goes home with nobody pressing UNLOAD.</summary>
    [Test]
    public void AfterTheLesson_TheCrewsCargoGoesToTheHold_ByItself()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector());

        Assert.That(engine.Snapshot.Missions.Where(m => m.Site.Value == "shallow_rift").Select(m => m.Phase),
            Is.EqualTo(new[] { MissionPhase.Delivered, MissionPhase.Delivered, MissionPhase.Delivered }));
        Assert.That(engine.Snapshot.Storages.Single(s => s.Id.Value == "dock_a_hold").Items.Where(i => i.Id.Value == "matter_mix").Sum(i => i.Amount), Is.Zero);
    }
}
