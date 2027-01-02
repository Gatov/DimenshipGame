using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Simulation;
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
            "the campaign's lessons after the reply are no beats of the demo's, and have no checkpoints");
        Assert.That(transitions, Has.Count.EqualTo(PublisherDemo.DemoBeatCount));
        Assert.That(transitions[0], Is.EqualTo("tick 0: intro -> build_pad"));
        Assert.That(transitions[^1], Does.EndWith("reply -> second_miner"));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing), "the demo leaves DIRECTIVE 9 on its briefing, unplayed");
    }

    /// <summary>
    /// The tick each checkpoint is recorded at. One that moves is reported to the owner and marked here, never tuned away.
    /// </summary>
    [Test]
    public void TheDemo_PlaysThrough_WithNoCheckpointsTickMoved()
    {
        var entered = new List<(string, long)>();

        DemoPlaythrough.Run(new Vessel(Vessel.Campaign).Engine, Vessel.Catalog, PublisherDemo.CreateDirector(),
            e => entered.Add((e.BeatId, e.Engine.Snapshot.Tick)));

        Assert.That(entered, Is.EqualTo(new[]
        {
            ("intro", 0L), ("build_pad", 0L), ("rift", 146L), ("automate_pad", 403L), ("lawyer", 403L), ("evidence_bot", 403L),
            ("watch", 803L), ("lead", 1053L), ("answer", 1053L), ("prepare", 1053L), ("ship_wreck", 1353L), ("fix_fighters", 1466L), ("reply", 2753L),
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

    /// <summary>
    /// The wait is three presses and then the vessel works by itself (spec, Decision 3): none of the three waits for another, or the scan would not be
    /// hidden behind the trip and the beat would run two minutes.
    /// </summary>
    [Test]
    public void TheWait_Scans_Mines_AndBuilds_AtOnce()
    {
        var (engine, director) = OnBeat("09-prepare");
        var underWay = new List<(bool, bool, bool)>();
        PlayFrom(engine, director, () =>
        {
            var snapshot = engine.Snapshot;
            if (director.Current.Id != "prepare" || snapshot.Missions.All(m => m.Phase == MissionPhase.Delivered))
                return false;
            underWay.Add((snapshot.Computer?.Scan is { Runs: true }, snapshot.Missions[^1] is { Bots.Count: 1 } trip && trip.Site == Runs.RiftId, BotOrder.UnderWay(snapshot, Vessel.Catalog, Fights.Fighting)));
            return underWay.Count > 5;
        });

        Assert.That(underWay[^1], Is.EqualTo((true, true, true)));
    }

    [Test]
    public void TheSecondFighter_IsACopyOfTheFirst()
    {
        var (presses, bots) = PressedOn("prepare");
        Assert.That(presses, Is.EqualTo(new[] { "pick the first fighter", "take CREATE COPY", "take ASSEMBLE", "take CONFIRM ASSEMBLE" }));
        Assert.That(bots.Where(b => b.Purpose == Fights.Fighting).Select(b => b.Build), Is.EqualTo(new[] { Fights.Build, Fights.Build }));
        Assert.That(bots.Select(b => b.Name).Distinct().Count(), Is.EqualTo(bots.Count));
    }

    /// <summary>The two parts the corridor asks for and no more: its box for an engine stays empty, where AUTO FIT would fill it.</summary>
    [Test]
    public void TheEvidenceBot_IsASurveyor_WithTheCameraAndTheCamouflageFittedByHand()
    {
        var (presses, bots) = PressedOn("evidence_bot");

        Assert.That(presses, Is.EqualTo(new[]
        {
            "take NEW BOT", "take SURVEYOR", "open the TOOL box", "fit the High-Res Evidence Camera",
            "open the DEFENSE box", "fit the Camouflage", "take ASSEMBLE", "take CONFIRM ASSEMBLE",
        }));
        Assert.That(bots.Single(b => b.Purpose == Runs.Evidence).Build, Is.EqualTo(Runs.Set(Runs.Evidence, new ItemId("surveyor")).With("thruster", null)));
    }

    [Test]
    public void TheSecondMiner_IsACopyOfTheFirst()
    {
        // A first miner that is no basic Hauler, or a second built from the basic set again would pass for a copy.
        var vessel = new Vessel();
        vessel.Commission(new ExecutorId("dock_a"));
        vessel.Put(vessel.Engine.State.Vessel.Hold, new ItemId("basic_metals"), 2_000_000);
        vessel.Put(vessel.Engine.State.Vessel.Hold, new ItemId("technical_materials"), 200_000);
        vessel.PutInHangar(Runs.MinerBuild.With("thruster", new FittingId("heavy_thruster")).With("power", new FittingId("power_core_mk2")));
        vessel.Tick();
        PlayFrom("second_miner", vessel, () => vessel.Engine.Snapshot.Bots.Count == 2);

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

        var stopped = Assert.Throws<InvalidOperationException>(() => PlayFrom("evidence_bot", vessel, () => false));

        Assert.That(stopped!.Message, Does.Contain("On 'evidence_bot'").And.Contain("the Robotics screen would not take ASSEMBLE").And.Contain("HANGAR FULL"));
    }

    /// <summary>Plays from the briefing of <paramref name="beat"/> until <paramref name="reached"/>, or to the demo's end.</summary>
    private static void PlayFrom(string beat, Vessel vessel, Func<bool> reached)
    {
        var director = PublisherDemo.CreateDirector();
        director.Restore(new DirectorMemory(PublisherDemo.Beats.ToList().FindIndex(b => b.Id == beat), 0));
        PlayFrom(vessel.Engine, director, reached);
    }

    /// <summary>The same from where a director stands, through the campaign's lessons too.</summary>
    private static void PlayFrom(SimulationEngine engine, DemoDirector director, Func<bool> reached)
    {
        try
        {
            DemoPlaythrough.Run(engine, Vessel.Catalog, director, campaign: true, beforeObserve: (_, _) =>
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
    /// The lesson costs one edit on the Programs screen, APPLY and one launch. The fighters are home
    /// when it begins, so the copy reaches both; one away would keep the shipped program and leave the lesson open.
    /// </summary>
    [Test]
    public void TheLessonsEdit_ReachesBothFighters_WhoFlyItOnce()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        IReadOnlyList<BotState>? fighters = null;

        DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector(),
            e =>
            {
                if (e.BeatId == "fix_fighters")
                    fighters = engine.Snapshot.Bots.Where(b => b.Purpose == Fights.Fighting).ToList();
            });

        Assert.That(fighters!.Select(b => (b.Hangar?.Value, b.Program?.Value)), Is.EqualTo(new[] { ("hangar", "basic_fighter"), ("hangar", "basic_fighter") }));
        var played = engine.Snapshot;
        var written = played.Programs.Where(p => p.Id.IsWritten && p.For == ProgramFor.OfPurpose(Fights.Fighting)).Select(p => p.Id).ToList();
        Assert.That(written, Has.Count.EqualTo(1), "one copy, made by the first edit");
        Assert.That(played.Bots.Where(b => b.Purpose == Fights.Fighting).Select(b => b.Program), Is.All.EqualTo(written[0]));
        Assert.That(played.Missions.Count(m => m.Run?.Swarm is not null), Is.EqualTo(2), "one fight before the lesson and one after it");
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
                home ??= PublisherDemo.TaughtFights(state.Snapshot).Any()
                    ? state.Snapshot.Tick
                    : null;
            });

        Assert.That(PublisherDemo.DemoIsOver(director), Is.True, $"stuck on {director.Current.Id}");
        Assert.That(transitions[^1], Does.EndWith("reply -> second_miner"));
        Assert.That(home, Is.Not.Null, "the taught crew never came home");
        Assert.That(home + PublisherDemo.PresenterTicks, Is.LessThanOrEqualTo(director.LeadSubmittedAt!.Value + PublisherDemo.ReplyLagTicks - 20),
            "a presenter who says every line must still bring the crew home first");
    }

    /// <summary>
    /// The miners' lesson (demo teaches the miners spec, Decision 3): the same two bots, sent again on the
    /// program the hints lead to, are home sooner, and the trip's report says both times. The two fields
    /// never change for a player who does as the beats ask, so a change to the content or the campaign's seed that spoils the comparison fails here.
    /// </summary>
    [Test]
    public void TheMinersLesson_PaysOffOnTheNextTrip_AndTheReportSaysSo()
    {
        var crews = CrewsOf(PlayedCampaign());

        Assert.That(crews.Select(m => TripClock.TripLength(Runs.Rift, m.Work!)), Is.EqualTo(new[] { 195L, 171L, 144L }));
        Assert.That(MissionMonitorModel.Compared(crews[1], Runs.Rift, crews), Is.EqualTo("HOME IN 2:51. LAST TRIP WITH 2 BOTS: 3:15"), "the story quotes it");
        Assert.That(
            Runs.Of(2, Runs.NearestRock, crews[1].FieldSeed!.Value).WorkTicks, Is.GreaterThan(crews[1].Run!.WorkTicks),
            "the program's doing and not the field's: the shipped one is slower on the same rocks");
    }

    /// <summary>
    /// The campaign's last lesson says two miners still split a rock and that a free rock mends it. Flown on the field the
    /// crew before it met: their program reports the split the story quotes, and the same with the lesson's sort above
    /// it reports none. Without this DIRECTIVE 11 could be left naming a fault nobody sees.
    /// </summary>
    [Test]
    public void TheCampaignsLesson_PaysOff()
    {
        var played = PlayedCampaign();
        var last = CrewsOf(played)[1];
        var program = last.Crew![0];
        var target = ProgramPath.All(program.Rules).Single(s => s.Step is SetTarget);
        var stages = ((SetTarget)target.Step).Stages.Prepend(new SortBy("locks", SortOrder.Low)).ToList();
        var taught = program with { Rules = ProgramPath.WithStep(program.Rules, target.Path, (SetTarget)target.Step with { Stages = stages }) };

        Assert.That(PublisherDemo.PrefersFreeRocks(program), Is.False);
        Assert.That(PublisherDemo.PrefersFreeRocks(taught), Is.True, "the program the lesson's middle step ticks");
        Assert.That(MissionMonitorModel.ReportOf(last, played, Vessel.Catalog), Does.Contain("HM-K8 AND HM-B3 SPLIT ROCK 1: 1,000 AND 651 KG"), "story section 3.6 quotes it");
        Assert.That(Runs.Of(2, taught, last.FieldSeed!.Value).Report.Where(n => n.Kind == RunNoteKind.Split), Is.Empty);
    }

    /// <summary>The campaign played on from Mara's reply to its end, once for every test that reads its trips and changes nothing.</summary>
    private static WorldSnapshot PlayedCampaign() => Campaign.Value.Played;

    private static readonly Lazy<(IReadOnlyList<string> Transitions, WorldSnapshot Played, DirectorStage Stage)> Campaign = new(() =>
    {
        var (engine, director) = OnBeat("12-reply");
        var transitions = DemoPlaythrough.Run(engine, Vessel.Catalog, director, campaign: true);
        return (transitions, engine.Snapshot, director.Stage);
    });

    /// <summary>The campaign's trips with two miners, in the order they flew: on Nearest Rock, then on each lesson's program.</summary>
    private static IReadOnlyList<MissionState> CrewsOf(WorldSnapshot played) =>
        played.Missions.Where(m => m.Site == Runs.RiftId && m.Bays.Count == 2).ToList();

    /// <summary>Mara keeps her own time: the demo reaches her reply on the tick it comes, whatever was done sooner.</summary>
    [Test]
    public void ThePlaythrough_ReachesTheReply_OnMarasClock()
    {
        var director = PublisherDemo.CreateDirector();

        var transitions = DemoPlaythrough.Run(new Vessel(Vessel.Campaign).Engine, Vessel.Catalog, director);

        Assert.That(transitions, Does.Contain($"tick {director.LeadSubmittedAt!.Value + PublisherDemo.ReplyLagTicks}: fix_fighters -> reply"));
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
        Assert.That(engine.Snapshot.StoryFlags, Is.EqualTo(new[] { LawyerRequest.Flag, "recon", "ship_wreck" }));
    }

    [Test]
    public void WithNoStoryLocks_ThePlaythroughRecordsTheFlagsToo_AndNothingWaitedForThem()
    {
        // The flags are the beats' whatever the scenario, so a demo over a vessel with no locks
        // records them as harmlessly as Campaign does, and finishes the same way.
        var engine = new Vessel(Vessel.Campaign with { StoryLocks = false }).Engine;
        var director = PublisherDemo.CreateDirector();

        DemoPlaythrough.Run(engine, Vessel.Catalog, director);

        Assert.That(PublisherDemo.DemoIsOver(director), Is.True);
        Assert.That(engine.Snapshot.StoryFlags, Is.EqualTo(new[] { LawyerRequest.Flag, "recon", "ship_wreck" }));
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
        var open = new List<(string Beat, bool Fighter, bool Evidence)>();

        DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector(),
            e =>
            {
                if (e.BeatId is "watch" or "ship_wreck")
                    open.Add((e.BeatId,
                        BotOrder.UnderWay(e.Engine.Snapshot, Vessel.Catalog, Fights.Fighting),
                        BotOrder.UnderWay(e.Engine.Snapshot, Vessel.Catalog, Runs.Evidence)));
            });

        Assert.That(open, Is.EqualTo(new[] { ("watch", false, false), ("ship_wreck", false, false) }));
    }

    /// <summary>
    /// The presenter's path makes one evidence bot and one fighter, beside the miner and the fighter that were aboard. Another of any means an order for a bot the vessel had already made, which is
    /// material spent on nothing and a plan finishing mid-trip.
    /// </summary>
    [Test]
    public void ThePresentersPath_MakesOneEvidenceBot_AndOneFighter()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;

        DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector());

        Assert.That(engine.Snapshot.Bots.Select(b => b.Purpose), Is.EqualTo(new[] { Runs.Mining, Fights.Fighting, Runs.Evidence, Fights.Fighting }));
    }

    /// <summary>
    /// The campaign's lessons after Mara's reply (spec, Decision 8): a lesson the screens or the kernel would not let a player finish stops here. Begun on
    /// the checkpoint the reply is recorded at, since the demo before it is played by every other test of this file. The trip the last lesson asks for
    /// splits no rock, where the trip that left the small ones split one. Not that it lands sooner: the two fly two fields, and a preference for a free rock
    /// is worth a few seconds, less than one field differs from the next.
    /// </summary>
    [Test]
    public void FromMarasReply_TheCampaignTeachesTheMiners_AndEnds()
    {
        var (transitions, played, stage) = Campaign.Value;

        Assert.That(stage, Is.EqualTo(DirectorStage.Finished), string.Join('\n', transitions));
        Assert.That(transitions.Select(line => line[(line.IndexOf(':') + 2)..]), Is.EqualTo(new[]
        {
            "reply -> second_miner", "second_miner -> tune_miners", "tune_miners -> share_field", "share_field -> finished",
        }));
        var crews = CrewsOf(played);
        Assert.That(crews, Has.Count.EqualTo(3), "the slow trip, and one for each lesson");
        Assert.That(crews[1].Run!.Report.Select(n => n.Kind), Does.Contain(RunNoteKind.Split), "leaving small rocks, both still went for one and split it");
        Assert.That(crews[2].Run!.Report.Select(n => n.Kind), Does.Not.Contain(RunNoteKind.Split));
        Assert.That(played.Bots.Count(b => b.Purpose == Runs.Mining), Is.EqualTo(2));
    }

    /// <summary>
    /// No fight can fail for good (computer scans spec, Decision 11). Both fighters are lost, their location is used and the hold has
    /// nothing to build two more from: the miner and the scan bring both back, and the lesson is then of the fight they come home from. The run begins after
    /// the loss, so nothing but the vessel can tell it what is missing.
    /// </summary>
    [Test]
    public void ACrewLostAtTheShipWreck_IsBuiltAgain_AndTheLessonEnds()
    {
        var (engine, director) = ACrewLost();
        engine.State.Vessel.Storages.Single(s => s.Id == engine.State.Vessel.Hold).Stock.RemoveAll(i => i.Item.Value is "matter_mix" or "basic_metals");
        var tripsBefore = engine.Snapshot.Missions.Count(m => m.Site == Runs.RiftId);

        DemoPlaythrough.Run(engine, Vessel.Catalog, director);

        Assert.That(PublisherDemo.DemoIsOver(director), Is.True, $"stuck on {director.Current.Id}");
        var fights = engine.Snapshot.Missions.Where(m => m.Run?.Swarm is not null).ToList();
        Assert.That(fights[0].Phase, Is.EqualTo(MissionPhase.Lost));
        Assert.That(PublisherDemo.TaughtFights(engine.Snapshot).Any(), Is.True);
        Assert.That(engine.Snapshot.Missions.Count(m => m.Site == Runs.RiftId), Is.GreaterThan(tripsBefore), "the metal for two more came from the Rift");
    }

    /// <summary>
    /// The demo on its first fight with the crew lost: both fighters without armour, on a program that never turns back. They lose most
    /// fights and not all, so the launch is tried on one field after another until one is lost.
    /// </summary>
    private static (SimulationEngine Engine, DemoDirector Director) ACrewLost()
    {
        for (var field = 0; field < 20; field++)
        {
            var (engine, director) = OnBeat("10-ship_wreck");
            var reckless = (CommandAccepted)engine.Execute(new AddProgram(ProgramFor.OfPurpose(Fights.Fighting), "Reckless", Fights.ToTheEnd.Rules));
            foreach (var bot in engine.State.Bots.Bots.Where(b => b.Build == Fights.Build).ToList())
                (bot.Build, bot.Program) = (bot.Build.With("defense", null), reckless.Program!.Value);

            for (var drawn = 0; drawn < field; drawn++)
                engine.State.Random.Next(RngDomain.Mission);
            Launches.Send(engine, new ExecutorId("dock_a"), Fights.ShipWreck, 2);
            Missions.AdvanceUntilAllHome(engine);
            if (engine.Snapshot.Missions[^1].Phase == MissionPhase.Lost)
                return (engine, director);
        }

        throw new InvalidOperationException("Fixture: two bots without armour came home from twenty fields.");
    }

    /// <summary>
    /// A player of the campaign may launch one trip more and win the first fight (spec, Decision 6). The rule is as wrong, so the lesson is asked all the
    /// same, in words that do not say they ran, and it waits for a crew that flew the changed program.
    /// </summary>
    [Test]
    public void ACrewThatWonTheFirstFight_StillHasTheLesson_InOtherWords()
    {
        for (var field = 1; field < 20; field++)
        {
            var (engine, director) = OnBeat("10-ship_wreck");
            for (var drawn = 0; drawn < field; drawn++)
                engine.State.Random.Next(RngDomain.Mission);
            string? said = null;
            var fightsBefore = 0;
            PlayFrom(engine, director, () =>
            {
                if (director.Current.Id != "fix_fighters")
                    return false;
                said = director.Current.BodyOn(engine.Snapshot).Single();
                fightsBefore = engine.Snapshot.Missions.Count(m => m.Run?.Swarm is not null);
                return true;
            });
            if (said?.StartsWith("They won.", StringComparison.Ordinal) != true)
                continue;

            Assert.That(PublisherDemo.TaughtFights(engine.Snapshot), Is.Empty, "a fight won on the shipped program ends nothing");
            DemoPlaythrough.Run(engine, Vessel.Catalog, director);
            Assert.That(PublisherDemo.DemoIsOver(director), Is.True, $"stuck on {director.Current.Id}");
            Assert.That(PublisherDemo.TaughtFights(engine.Snapshot).Any(), Is.True);
            Assert.That(engine.Snapshot.Missions.Count(m => m.Run?.Swarm is not null), Is.GreaterThan(fightsBefore));
            return;
        }

        Assert.Fail("Fixture: no crew of nineteen won on the shipped program.");
    }

    [Test]
    public void CoordinatesThatRanOut_AreScannedForAgain()
    {
        var (engine, director) = OnBeat("10-ship_wreck");
        engine.Advance(Fights.Site.Scan!.GoodForTicks);
        Assert.That(engine.Snapshot.Location!.Standing, Is.EqualTo(LocationStanding.Obsolete), "fixture");

        PlayFrom(engine, director, () => director.Current.Id == "fix_fighters");

        Assert.That(director.Current.Id, Is.EqualTo("fix_fighters"));
        Assert.That(FightsOf(engine.Snapshot).Select(m => m.Phase), Is.EqualTo(new[] { MissionPhase.Delivered }));
    }

    /// <summary>A presenter who jumps to the lesson reads the briefing before the vessel has run a tick, so what it says is chosen from the world as loaded.</summary>
    [Test]
    public void TheLessonsCheckpoint_OpensOnTheDemosWords()
    {
        var (engine, director) = OnBeat("11-fix_fighters");

        Assert.That(director.Current.BodyOn(engine.Snapshot).Single(), Does.StartWith("One drone was left, and they came home with nothing."));
    }

    /// <summary>The world and the director as a presenter jumps to a beat, read from its checkpoint as recorded today.</summary>
    private static (SimulationEngine Engine, DemoDirector Director) OnBeat(string stem)
    {
        var recorded = DemoCheckpointsTests.Recorded().Single(c => c.Stem == stem);
        var director = PublisherDemo.CreateDirector();
        director.Restore(DemoCheckpointFile.Read(recorded.Demo).Checkpoint!.Director);
        return (new SimulationEngine(Vessel.Catalog, WorldSave.Read(recorded.World, Vessel.Catalog, new[] { Vessel.Campaign }).State!), director);
    }

    private static IReadOnlyList<MissionState> FightsOf(WorldSnapshot played) => played.Missions.Where(m => m.Site == Fights.ShipWreck).ToList();

    /// <summary>What the lesson is for: the later Rift trips' cargo goes home with nobody pressing UNLOAD.</summary>
    [Test]
    public void AfterTheLesson_TheCrewsCargoGoesToTheHold_ByItself()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector());

        Assert.That(engine.Snapshot.Missions.Where(m => m.Site.Value == "shallow_rift").Select(m => m.Phase),
            Is.EqualTo(new[] { MissionPhase.Delivered, MissionPhase.Delivered }));
        Assert.That(engine.Snapshot.Storages.Single(s => s.Id.Value == "dock_a_hold").Items.Where(i => i.Id.Value == "matter_mix").Sum(i => i.Amount), Is.Zero);
    }

    /// <summary>The demo's run with what it pressed on the fighters' lesson and the order its steps first showed done.</summary>
    private static (IReadOnlyList<string> Transitions, List<string> Presses, List<int> Order, WorldSnapshot Played) TheLesson(bool tools)
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        var presses = new List<string>();
        var order = new List<int>();
        var transitions = DemoPlaythrough.Run(engine, Vessel.Catalog, PublisherDemo.CreateDirector(),
            beforeObserve: (director, state) =>
            {
                if (director.Current.Id != "fix_fighters")
                    return;
                for (var i = 0; i < director.Current.Objectives.Count; i++)
                {
                    if (!order.Contains(i) && director.Current.Objectives[i].Done(state))
                        order.Add(i);
                }
            },
            pressed: (on, press) =>
            {
                if (on == "fix_fighters")
                    presses.Add(press);
            },
            tools: tools);
        return (transitions, presses, order, engine.Snapshot);
    }

    /// <summary>
    /// Why, change, try, fly (demo shows why spec, Decision 1), each through the model its screen stands on, so a step a
    /// model refuses fails the run and the demo cannot be finished here by a path no player has.
    /// </summary>
    [Test]
    public void ThePlaythrough_AsksTheLostFightWhy_AndTriesTheLessonOnTwentySwarms()
    {
        var (_, presses, order, _) = TheLesson(tools: true);

        Assert.That(presses, Is.EqualTo(new[]
        {
            "REPLAY", "PICK", "type 15 over the 30 in IF armour is < 30 %", "apply the program", "SIMULATE", "RUN SIMULATION",
        }));
        Assert.That(order, Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5, 6 }), "scan, why, own, stays, try, fly, and then her reply");
    }

    /// <summary>
    /// What the lesson's own hints show a player of the campaign on the setup, held against the trips the story quotes: a content
    /// change moves all of them by hand. Asked as the playthrough asks, of a setup opened on the first two-bot trip while
    /// its bots keep the taught program.
    /// </summary>
    [Test]
    public void TheSimulationOnTheTwoBotTripsField_ReadsShorterThanFlown()
    {
        var played = PlayedCampaign();
        var slow = CrewsOf(played)[0];

        var setup = new SimulationComposer(Vessel.Catalog, played, new SimulationSetup(), slow.Id);
        var lanes = MissionMonitorModel.LanesOf(slow, Runs.Rift, played, Vessel.Catalog)!;

        Assert.That(setup.Trip!.Crew.Select(c => c.Program), Is.All.Matches<FacilityProgram>(PublisherDemo.LeavesSmallRocks), "fixture: the copies fly what the bots keep");
        Assert.That(setup.Trip.Compared, Is.EqualTo("SIMULATED 2:35 · AS FLOWN 3:15 · LANDED 8,000 KG · AS FLOWN 8,000 KG"));
        Assert.That((TripClock.Text(setup.Trip.Ticks), SimulationWords.AsFlown(setup.Field.FlownTicks)), Is.EqualTo(("2:35", "AS FLOWN 3:15")), "what the player reads on the setup");
        Assert.That(lanes.Bots[0].Marks[0].Text, Is.EqualTo("HM-K8 AND HM-B3 SPLIT ROCK 1: 800 AND 690 KG"), "the mark the hint asks for");
        Assert.That(lanes.Bots.SelectMany(lane => lane.Marks).Min(mark => mark.At), Is.EqualTo(lanes.Bots[0].Marks[0].At), "and it is the trip's first");
    }

    [Test]
    public void WithNeitherToolUsed_TheBeatStillEnds()
    {
        var (transitions, presses, order, _) = TheLesson(tools: false);

        Assert.That(presses, Is.EqualTo(new[] { "type 15 over the 30 in IF armour is < 30 %", "apply the program" }));
        Assert.That(order, Is.EqualTo(new[] { 0, 2, 3, 5, 6 }), "neither suggestion was ever done");
        Assert.That(transitions[^1], Does.EndWith("reply -> second_miner"));
    }

    /// <summary>A replay sends no command and a simulation opened and closed takes no tick, so the world's tick at every transition is the same with and without them.</summary>
    [Test]
    public void TheToolsChangeNoTick()
    {
        var with = TheLesson(tools: true);
        var without = TheLesson(tools: false);

        Assert.That(with.Transitions, Is.EqualTo(without.Transitions));
        Assert.That(with.Played.Missions.Select(m => (m.DepartedAtTick, m.DockedAtTick)), Is.EqualTo(without.Played.Missions.Select(m => (m.DepartedAtTick, m.DockedAtTick))));
    }
}
