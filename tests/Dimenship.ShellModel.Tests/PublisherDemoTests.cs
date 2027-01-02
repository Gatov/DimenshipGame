using System.Text.RegularExpressions;
using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Computing;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Programs;
using Dimenship.ShellModel.Robotics;
using Dimenship.ShellModel.Story;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The publisher demo's beat list, and the proof that it can be finished: the director walks it
/// over a real engine on the shipped vessel, driven only by commands the shell can issue.
/// </summary>
public class PublisherDemoTests
{
    [Test]
    public void TheDemo_HasItsThirteenBeats_InOrder_AndTheCampaignsLessonsAfterThem()
    {
        var beats = PublisherDemo.Beats;

        Assert.That(beats.Select(b => b.Id), Is.EqualTo(new[]
        {
            "intro", "build_pad", "rift", "automate_pad", "lawyer", "evidence_bot", "watch", "lead", "answer", "prepare", "ship_wreck", "fix_fighters", "reply",
            "second_miner", "tune_miners", "share_field",
        }));
        Assert.That(beats.Select(b => b.Kind), Is.EqualTo(new[]
        {
            BeatKind.Plate, BeatKind.Directive, BeatKind.Directive, BeatKind.Directive, BeatKind.Chat,
            BeatKind.Directive, BeatKind.Directive, BeatKind.Plate, BeatKind.Chat, BeatKind.Directive, BeatKind.Directive, BeatKind.Directive, BeatKind.Chat,
            BeatKind.Directive, BeatKind.Directive, BeatKind.Directive,
        }));
        Assert.That(beats.Where(b => b.Kind == BeatKind.Directive).Select(b => b.Kicker),
            Is.EqualTo(Enumerable.Range(1, 11).Select(n => $"DIRECTIVE {n}")));
        Assert.That(beats.Where(b => b.Kind != BeatKind.Directive).Select(b => b.Kicker), Is.All.Empty);
        Assert.That(beats.Select(b => b.Objectives.Count), Is.EqualTo(new[] { 0, 1, 4, 2, 0, 4, 3, 0, 0, 5, 2, 7, 0, 3, 5, 3 }));
    }

    [Test]
    public void TheOpening_SaysWhyTheShipIsUnfinished_AndWhatComesFirst()
    {
        Assert.That(PublisherDemo.Beats.Single(b => b.Id == "build_pad").Body, Is.EqualTo(new[]
        {
            "The Dimenship left unfinished. At home, gravity made every hull section a crane job, and each one took weeks. Out here they weigh nothing, and the machinery aboard can finish the work.",
            "First the essentials: a Launch Pad, because nothing leaves without one. One mining bot was finished before I ran. It is waiting in the hangar.",
        }));
        Assert.That(PublisherDemo.Beats.Single(b => b.Id == "evidence_bot").Body, Is.EqualTo(new[]
        {
            "She won't take my word. But one stratum runs a day behind home, and there that night hasn't happened yet. A machine of mine could be in that corridor at 02:14 and film who really walks it.",
            "The frame comes with nothing to film with, nothing to hold it up and nothing to hide it. Fit the camera, the hover engine that carries it, and the camouflage that makes it pass for a ceiling light, then have the factory make it.",
        }));
    }

    /// <summary>
    /// The wait's briefing speaks of her answer, so it may promise only what the reply brings: an answer, and no new request.
    /// </summary>
    [Test]
    public void TheWaitsBriefing_PromisesAnAnswer_AndNoNewRequest()
    {
        Assert.That(PublisherDemo.Beats.Single(b => b.Id == "prepare").Body, Is.EqualTo(new[]
        {
            "Her answer takes time at home, and far more of it here. So the ship works. The miner can fly again, and Central Computing can search the news of a faster stratum for a ship that was lost. If it finds one, I want two armed bots, and I have one.",
        }));
    }

    /// <summary>
    /// The story's words start in <c>docs/design/story.md</c> and are copied here, and a copy drifts: whoever edits one
    /// of the two sees this name the sentence the other does not have.
    /// </summary>
    [Test]
    public void EveryStorySentence_IsInTheStoryDocument()
    {
        var document = File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "story.md"));
        var story = string.Join(' ', document.Replace("*", "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

        var told = PublisherDemo.Beats.Where(b => b.Kind == BeatKind.Plate).SelectMany(b => b.Body)
            .Concat(PublisherDemo.Beats.SelectMany(b => b.OtherBodies).SelectMany(o => o.Body))
            .Concat(PublisherDemo.Beats.Where(b => b.Chat is not null).SelectMany(b => b.Chat!.Lines).Select(l => l.Words));

        Assert.That(told.Where(words => !story.Contains(words)), Is.Empty);
    }

    /// <summary>
    /// The publisher's demo stops at Mara's reply, whatever lessons the campaign gains after it (mining bot programs spec, Decision 10;
    /// computer scans spec, Constraints): the overlay's glance reads the demo as over the moment the reply is closed, which is what the
    /// autopilot stops on, and the rehearsal report's last target is the reply.
    /// </summary>
    [Test]
    public void TheDemo_StillEndsAtMarasReply()
    {
        var last = PublisherDemo.Beats[PublisherDemo.DemoBeatCount - 1];
        Assert.That(PublisherDemo.DemoBeatCount, Is.EqualTo(13));
        Assert.That((last.Id, last.Kind, PublisherDemo.DemoEnds), Is.EqualTo(("reply", BeatKind.Chat, "reply")));

        var director = PublisherDemo.CreateDirector();
        var over = PublisherDemo.Beats.Select((beat, index) =>
        {
            director.Restore(new DirectorMemory(index));
            return (beat.Id, PublisherDemo.DemoIsOver(director));
        });

        Assert.That(over.Where(b => b.Item2).Select(b => b.Id), Is.EqualTo(new[] { "second_miner", "tune_miners", "share_field" }), "the reply is the demo's");
        Assert.That(RehearsalTargets.D1[^1].BeatIds, Is.EqualTo(new[] { "reply" }));
    }

    [Test]
    public void TheMinersLesson_IsTheStorysWords()
    {
        var lesson = PublisherDemo.Beats.Single(b => b.Id == "tune_miners");

        Assert.That((lesson.Kicker, lesson.Title), Is.EqualTo(("DIRECTIVE 10", "Teach the miners to leave small rocks")));
        Assert.That(lesson.Body, Is.EqualTo(new[]
        {
            "Two miners should have been quicker than that. Play the trip again and ask a bot why it flew where it did. A bot carries 1,600 kg: teach them to leave any rock that holds less, and try it on the same rocks before you send them.",
        }));
        Assert.That(lesson.Objectives.Select(o => (o.Text, o.Hint, o.Awaited)), Is.EqualTo(new (string, string?, bool)[]
        {
            ("See why the last trip was slow", "On EVENTS, press REPLAY on the trip's line. Then press a mark on a bot's lane, or the lane.", false),
            ("Every miner keeps a program of yours", "On Programs, pick Mining rocks under BOTS and change a block: that makes your copy, and the miners in the hangar keep it.", false),
            ("It leaves rocks too small to fill a bot", "Drag WHERE into the target above SORT BY, set it to load >= 1600 kg, then press APPLY.", false),
            ("Try it on the same rocks", "Press SIMULATE, under the replay or on Central Computing, then RUN SIMULATION. Nothing is sent.", false),
            ("Two miners fly it and come home", "LAUNCH with two bots. Each flies the program it keeps.", false),
        }));

        var document = File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "story.md"));
        var story = string.Join(' ', document.Replace("*", "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.That(
            lesson.Body.Concat(lesson.Objectives.Select(o => o.Text)).Concat(lesson.Objectives.Select(o => o.Hint).OfType<string>()).Where(words => !story.Contains(words)),
            Is.Empty);
    }

    /// <summary>The load the lesson speaks of is the catalog's, and so is the heaviest rock it must let through.</summary>
    [Test]
    public void TheMinersLesson_SpeaksOfTheLoadABotCarries()
    {
        Assert.That(PublisherDemo.BotLoad, Is.EqualTo(BotReading.Of(Vessel.Catalog, Runs.MinerBuild).Hold));
        Assert.That(PublisherDemo.LargestRock, Is.EqualTo(Runs.Rift.Field!.Sizes.Max()));
    }

    /// <summary>
    /// The lesson's middle step: a target that leaves every rock under a load, however it is said, and never one that
    /// leaves them all, which would send two bots out to find nothing.
    /// </summary>
    [Test]
    public void LeavesSmallRocks_IsAWhereOnLoadThatRefusesLessThanABotsLoad_AndLetsTheLargestThrough()
    {
        var distance = new SortBy("distance", SortOrder.Low);
        FacilityProgram Load(Comparison compare, long kg) => Targeting(new WhereNumber("load", compare, kg * 1_000), distance);

        Assert.That(PublisherDemo.LeavesSmallRocks(Load(Comparison.GreaterOrEqual, 1_600)), Is.True);
        Assert.That(PublisherDemo.LeavesSmallRocks(Load(Comparison.GreaterThan, 1_600)), Is.True);
        Assert.That(PublisherDemo.LeavesSmallRocks(Load(Comparison.GreaterOrEqual, 2_000)), Is.True, "pickier than asked");
        Assert.That(PublisherDemo.LeavesSmallRocks(Load(Comparison.GreaterOrEqual, 0)), Is.False, "as the property comes");
        Assert.That(PublisherDemo.LeavesSmallRocks(Load(Comparison.GreaterOrEqual, 1_000)), Is.False);
        Assert.That(PublisherDemo.LeavesSmallRocks(Load(Comparison.LessThan, 1_600)), Is.False);
        Assert.That(PublisherDemo.LeavesSmallRocks(Load(Comparison.GreaterOrEqual, 16_000)), Is.False, "no rock is that large");
        Assert.That(PublisherDemo.LeavesSmallRocks(Targeting(new SortBy("load", SortOrder.High), distance)), Is.False, "largest first still cuts small ones");
        Assert.That(PublisherDemo.LeavesSmallRocks(Vessel.Catalog.Program(new ProgramId("nearest_rock"))!), Is.False);
    }

    /// <summary>Two miners at home and one program the player wrote, which leaves small rocks and nobody keeps yet.</summary>
    private static (SimulationEngine Engine, ProgramId Written) TwoMinersAndAProgram()
    {
        var vessel = new Vessel();
        vessel.Commission(new ExecutorId("dock_a"));
        vessel.PutInHangar(Runs.Miner);
        vessel.PutInHangar(Runs.Miner);
        vessel.Engine.Advance(1);
        return (vessel.Engine, ((CommandAccepted)vessel.Engine.Execute(new AddProgram(ProgramFor.OfPurpose(Runs.Mining), "Mine", TaughtRules))).Program!.Value);
    }

    private static void Give(SimulationEngine engine, long bot, ProgramId program) =>
        Assert.That(engine.Execute(new SetBotProgram(new BotId(bot), program)), Is.InstanceOf<CommandAccepted>());

    /// <summary>The first three steps of the miners' lesson that must be done, as they stand on <paramref name="engine"/>'s vessel.</summary>
    private static bool[] TheLesson(SimulationEngine engine) => BeatOf("tune_miners").Objectives
        .Where(o => !o.Suggested).Take(3).Select(o => o.Done(new DemoState(engine.Snapshot))).ToArray();

    [Test]
    public void TheMinersLesson_IsDone_WhenEveryMinerAboardKeepsAProgramThePlayerWrote()
    {
        var (engine, written) = TwoMinersAndAProgram();
        Assert.That(engine.Execute(new SetNewBotProgram(Runs.Mining, written)), Is.InstanceOf<CommandAccepted>());
        Assert.That(TheLesson(engine), Is.EqualTo(new[] { false, false, false }), "what a new bot starts on is flown by neither miner");

        Give(engine, 1, written);
        Give(engine, 2, written);

        Assert.That(TheLesson(engine), Is.EqualTo(new[] { true, true, false }));
    }

    [Test]
    public void OneMinerStillOnNearestRock_LeavesItOpen()
    {
        var (engine, written) = TwoMinersAndAProgram();

        Give(engine, 1, written);

        Assert.That(TheLesson(engine), Is.EqualTo(new[] { false, false, false }));
    }

    /// <summary>Two programs of the player's are as much their own as one, and each has to have learned the lesson.</summary>
    [Test]
    public void TwoMinersOnTwoProgramsOfThePlayers_AreTaught_OnceBothAre()
    {
        var (engine, written) = TwoMinersAndAProgram();
        var nearest = ((CommandAccepted)engine.Execute(new CloneProgram(new ProgramId("nearest_rock"), null))).Program!.Value;
        Give(engine, 1, written);
        Give(engine, 2, nearest);
        Assert.That(TheLesson(engine), Is.EqualTo(new[] { true, false, false }));

        Assert.That(engine.Execute(new ChangeProgram(nearest, engine.Snapshot.Program(written)!.Rules)), Is.InstanceOf<CommandAccepted>());
        Assert.That(TheLesson(engine), Is.EqualTo(new[] { true, true, false }));
    }

    [Test]
    public void TheTripObjective_IsDone_WhenTwoBaysFlyThatProgram()
    {
        var (engine, written) = TwoMinersAndAProgram();
        Give(engine, 1, written);
        Give(engine, 2, written);

        Launches.Send(engine, new ExecutorId("dock_a"), Runs.RiftId);
        Missions.AdvanceUntilAllHome(engine);
        Assert.That(TheLesson(engine), Is.EqualTo(new[] { true, true, false }), "one bay is no crew");

        // The next trip's cargo needs the room of the first's.
        Assert.That(engine.Execute(new UnloadPad(new ExecutorId("dock_a"))), Is.InstanceOf<CommandAccepted>());
        engine.Advance(600);
        Launches.Send(engine, new ExecutorId("dock_a"), Runs.RiftId, 2);
        Missions.AdvanceUntilAllHome(engine);
        Assert.That(TheLesson(engine), Is.EqualTo(new[] { true, true, true }));
    }

    /// <summary>A bay starts on nothing now: it flies what its bot keeps, and a sentence that says otherwise teaches a thing that is gone.</summary>
    [Test]
    public void NoSentenceOnTheGlass_SpeaksOfALaunchDefault()
    {
        var said = PublisherDemo.Beats
            .SelectMany(b => b.Body.Append(b.Title).Append(b.Hint).Concat(b.Objectives.SelectMany(o => new[] { o.Text, o.Hint })))
            .OfType<string>().ToList();

        Assert.That(said, Has.None.Contains("launch default").IgnoreCase);
        Assert.That(said, Has.None.Contains("launches with a program").IgnoreCase);
        Assert.That(said, Has.None.Contains("bays start").IgnoreCase);
    }

    [Test]
    public void TheShareFieldLesson_IsTheStorysWords()
    {
        var lesson = PublisherDemo.Beats.Single(b => b.Id == "share_field");

        Assert.That((lesson.Kicker, lesson.Title), Is.EqualTo(("DIRECTIVE 11", "Teach the miners to share the field")));
        Assert.That(lesson.Body, Is.EqualTo(new[]
        {
            "The miners leave the small rocks now, but both still go for the same one. When it runs out under them they split what is left, and each flies home part empty. One should look for a rock nobody has taken.",
        }));
        Assert.That(lesson.Objectives.Select(o => (o.Text, o.Hint)), Is.EqualTo(new (string, string?)[]
        {
            ("Every miner keeps a program of yours", "On Programs, pick Mining rocks under BOTS and change a block: that makes your copy, and the miners in the hangar keep it."),
            ("It prefers a rock nobody has taken", "Drag SORT BY into the target above distance, set it to locks, low first, then press APPLY."),
            ("Two miners fly it", "LAUNCH with two bots. Each flies the program it keeps."),
        }));
        Assert.That(lesson.Objectives.Any(o => o.Suggested), Is.False);

        var document = File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "story.md"));
        var story = string.Join(' ', document.Replace("*", "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        Assert.That(lesson.Body.Concat(lesson.Objectives.Select(o => o.Hint!)).Append(lesson.Title).Where(words => !story.Contains(words)), Is.Empty);
    }

    /// <summary>
    /// The wait opens the scan and everything of a fight as its briefing is closed, by flags something in the content waits for: any other is one the
    /// kernel refuses, and the beats then ask for what is not there. Both at once, because the copy of the fighter needs the weapon open while the scan runs.
    /// </summary>
    [Test]
    public void TheWait_OpensTheScan_AndTheFight()
    {
        Assert.That(PublisherDemo.Beats.Where(b => b.RecordsFlags.Count > 0).Select(b => (b.Id, string.Join(' ', b.RecordsFlags))), Is.EqualTo(new[]
        {
            ("lawyer", LawyerRequest.Flag), ("prepare", "recon ship_wreck"),
        }));
        Assert.That(BeatOf("prepare").RecordsFlags.Select(flag => StoryLock.IsWaitedFor(flag, Vessel.Catalog)), Is.All.True);
    }

    private static string TheStory { get; } = string.Join(' ', File.ReadAllText(Path.Combine(TestContext.CurrentContext.TestDirectory, "story.md"))
        .Replace("*", "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Every word a directive puts on the glass, which the story document writes first.</summary>
    private static IEnumerable<string> Told(Beat beat) => beat.Body.Append(beat.Title)
        .Concat(beat.OtherBodies.SelectMany(o => o.Body)).Concat(beat.Objectives.SelectMany(o => new[] { o.Text, o.Hint })).OfType<string>();

    [Test]
    public void TheFightsDirectives_AreTheStorysWords()
    {
        var (prepare, wreck, fix) = (BeatOf("prepare"), BeatOf("ship_wreck"), BeatOf("fix_fighters"));

        Assert.That(new[] { prepare, wreck, fix }.Select(b => (b.Kicker, b.Title)), Is.EqualTo(new[]
        {
            ("DIRECTIVE 6", "While Mara checks"), ("DIRECTIVE 7", "Take the ship wreck"), ("DIRECTIVE 8", "Find out why they ran"),
        }));
        Assert.That(prepare.Objectives.Select(o => (o.Text, o.Hint)), Is.EqualTo(new (string, string?)[]
        {
            ("Central Computing is scanning", "Click Central Computing and press SCAN FOR SITES."),
            ("The miner is sent out again", "LAUNCH on Launch Pad 1: MINING, the Shallow Rift, one bot."),
            ("Two bots carry a weapon", "Open Robotics and press your fighter in the list, then CREATE COPY, ASSEMBLE and CONFIRM ASSEMBLE."),
            ("A ship wreck is found", "The scan uses micro-cores nothing else needs. If it waits, hold an order."),
            ("The craft is home", null),
        }));
        Assert.That(wreck.Body, Is.EqualTo(new[] { "A small ship that never had a crew, and its own drones guard it. There is metal in them. Send both fighters." }));
        Assert.That(wreck.Objectives.Select(o => (o.Text, o.Hint)), Is.EqualTo(new (string, string?)[]
        {
            ("The fighters are sent to the ship wreck", "LAUNCH to COMBAT with both. If the coordinates have run out, scan again."),
            ("The craft is home", null),
        }));
        Assert.That(fix.Objectives.Select(o => (o.Text, o.Hint, o.Suggested, o.Awaited)), Is.EqualTo(new (string, string?, bool, bool)[]
        {
            ("Central Computing scans for another place to fight", "Click Central Computing and press SCAN FOR SITES.", false, false),
            ("See why they came home", "On EVENTS, press REPLAY on the fight's line. Then press the lane of the bot that left first, where it turns back.", true, false),
            ("Every fighter keeps a program of yours",
                "On Programs, pick Fighting drones under BOTS and change a block: that makes your copy, and the fighters in the hangar keep it.", false, false),
            ("It fights on down to 15 % armour", "In IF armour is < 30 %, type 15 over the 30, then press APPLY.", false, false),
            ("Try it on twenty swarms", "Press SIMULATE, then RUN SIMULATION. Nothing is sent.", true, false),
            ("A crew comes home with scrap", "LAUNCH to COMBAT with both. If a part is broken, press REPAIR on Robotics first. If nobody comes home, build again and scan again.", false, false),
            ("Mara's reply arrives", null, false, true),
        }));

        Assert.That(new[] { prepare, wreck, fix, BeatOf("second_miner") }.SelectMany(Told).Where(words => !TheStory.Contains(words)),
            Is.EqualTo(new[] { "Mara's reply arrives" }), "her line is the clock's and no step of the lesson");
        Assert.That(new[] { wreck, fix }.Select(b => b.Art), Is.All.EqualTo(new[] { "missions/scenes/ship_wreck.svg" }));
    }

    /// <summary>
    /// The lesson's briefing speaks of the fight just flown, and a player of the campaign may have flown another than the demo's. It counts the drones
    /// left only where one was, says nothing came home only where nothing did, and after a fight that was won it does not say they ran.
    /// </summary>
    [Test]
    public void TheLessonsBriefing_SaysHowTheFightWent()
    {
        var world = new Vessel().Engine.Snapshot;
        static bool Won(FieldRun run) => FightTotals.Of(new[] { run }).Won == 1;
        static int Left(FieldRun run) => Enumerable.Range(0, run.Drones.Count).Count(drone => run.DroneDownAt(drone) is null);
        string Said(string how, Func<FieldRun, bool> which)
        {
            // No shipped program goes for scrap while a drone still flies, and a player's may: the shipped rules with Gather above Fight.
            var greedy = Fights.Fighter with { Rules = new[] { "Go home", "Gather", "Fight" }.Select(name => Fights.Fighter.Rules.Single(r => r.Name == name)).ToArray() };
            var run = new[] { Fights.Fighter, greedy }
                .SelectMany(program => Enumerable.Range(1, 200).Select(seed => Fights.Fly((ulong)seed, Fights.Crew(program, program)))).FirstOrDefault(which);
            Assert.That(run, Is.Not.Null, $"fixture: no fight {how}");
            return BeatOf("fix_fighters").BodyOn(world with { Missions = new[] { Fights.Over(run!) } }).Single();
        }

        Assert.That(Said("left one drone", run => !run.Lost && Left(run) == 1 && !run.LandedScrap), Is.EqualTo(
            "One drone was left, and they came home with nothing. I was not there. But every bot keeps a log, and it says which of my rules it followed."));
        Assert.That(Said("left two", run => !run.Lost && Left(run) == 2 && !run.LandedScrap), Does.StartWith("They came home with nothing. I was not there."));
        Assert.That(Said("was left with scrap aboard", run => !run.Lost && Left(run) > 0 && run.LandedScrap), Does.StartWith("They came home early. I was not there."));
        Assert.That(Said("was won", Won), Is.EqualTo(
            "They won. But one of my rules sends a bot home as soon as its armour is low, and the next swarm may be bigger. Before I trust them with it, I want to see what that rule costs."));
    }

    [Test]
    public void OneConstant_LeavesTheSecondFightOut()
    {
        var steps = BeatOf("fix_fighters").Objectives;
        Assert.That(new[] { steps[0].Suggested, steps[5].Suggested }, Is.All.EqualTo(!PublisherDemo.SecondFightRequired));
        Assert.That(PublisherDemo.SecondFightRequired, Is.True, "until the owner has played it by hand (Decision 12)");
    }

    /// <summary>Which steps of a beat hold on this vessel now.</summary>
    private static bool[] Steps(string beat, SimulationEngine engine) =>
        BeatOf(beat).Objectives.Select(o => o.Done(new DemoState(engine.Snapshot))).ToArray();

    /// <summary>
    /// A step must last once it holds (<see cref="DemoDirector"/>). A scan is under way for a while and then is not, and what it found is
    /// good for one trip: a beat that asked for either would stand still for a player who was quick. The lesson's scan is for another place, so there a used
    /// location is none.
    /// </summary>
    [Test]
    public void TheScansSteps_LastOnceTheyHold()
    {
        var vessel = new Vessel();
        var engine = vessel.Engine;
        var dock = new ExecutorId("dock_a");
        var scan = Vessel.Catalog.Computers.Single().Scan!.WorkTicks;
        vessel.Commission(dock);
        vessel.PutInHangar(Fights.Build);
        engine.Advance(1);
        (bool Scanning, bool Found, bool Another) Scans() => (Steps("prepare", engine)[0], Steps("prepare", engine)[3], Steps("fix_fighters", engine)[0]);
        Assert.That(Scans(), Is.EqualTo((false, false, false)));

        Assert.That(engine.Execute(new StartScan()), Is.InstanceOf<CommandAccepted>());
        Assert.That(Scans(), Is.EqualTo((true, false, true)), "from the press, before the scan has worked a tick");

        void Holds(LocationStanding standing, bool another)
        {
            Assert.That((engine.Snapshot.Location?.Standing, engine.Snapshot.Computer?.Scan), Is.EqualTo(((LocationStanding?)standing, (ScanReading?)null)), "fixture");
            Assert.That(Scans(), Is.EqualTo((true, true, another)), $"{standing}");
        }

        engine.Advance(scan);
        Holds(LocationStanding.Good, another: true);
        Launches.Send(engine, dock, Fights.ShipWreck);
        Holds(LocationStanding.Taken, another: true);
        Missions.AdvanceUntilAllHome(engine);
        Holds(LocationStanding.Used, another: false);

        Assert.That(engine.Execute(new StartScan()), Is.InstanceOf<CommandAccepted>());
        engine.Advance(scan + Fights.Site.Scan!.GoodForTicks);
        Holds(LocationStanding.Obsolete, another: false);
    }

    /// <summary>
    /// The wait asks for two bots with a weapon that a launch could take, and the fight for a crew that came home: one the drones brought
    /// down leaves it open, and the player builds again.
    /// </summary>
    [Test]
    public void TheFightsSteps_AskForTwoFightersAboard_AndACrewHome()
    {
        var vessel = new Vessel();
        vessel.PutInHangar(Runs.MinerBuild);
        vessel.PutInHangar(Fights.Build);
        vessel.Tick();
        Assert.That(Steps("prepare", vessel.Engine)[2], Is.False, "a miner carries no weapon");

        vessel.PutInHangar(Fights.Far);
        vessel.Tick();
        Assert.That(Steps("prepare", vessel.Engine)[2], Is.True, "any weapon will do");
        Assert.That(Steps("ship_wreck", vessel.Engine), Is.EqualTo(new[] { false, false }));

        var snapshot = vessel.Engine.Snapshot;
        bool[] Flown(bool lost)
        {
            var trip = Fights.Over(Fights.Trips.First(t => t.Run.Lost == lost).Run);
            return BeatOf("ship_wreck").Objectives.Select(o => o.Done(new DemoState(snapshot with { Missions = new[] { trip } }))).ToArray();
        }

        Assert.That(Flown(lost: true), Is.EqualTo(new[] { true, false }));
        Assert.That(Flown(lost: false), Is.EqualTo(new[] { true, true }));

        var away = snapshot.Bots.Select(b => b.Build == Fights.Far ? b with { Factory = new ExecutorId("factory_a"), Hangar = null } : b).ToList();
        Assert.That(BeatOf("prepare").Objectives[2].Done(new DemoState(snapshot with { Bots = away })), Is.False, "one at a factory cannot be launched");
    }

    private static FacilityProgram Targeting(params TargetStage[] stages) => new(new ProgramId("user:1"), "Mine", ProgramFor.OfPurpose(Runs.Mining), new[]
    {
        new ProgramRule("Find", new RuleStep[]
        {
            new Branch(new FactHolds(Fact.HasNoTarget), new RuleStep[] { new SetTarget(new TargetKindId("rock"), stages) }, null),
        }),
    });

    /// <summary>
    /// The lesson's middle step (target picker spec, Decision 4): a target that prefers a free rock, by a first sort on locks
    /// low first, or by a where on locks that lets a rock through at 0 and at no count above. Nearest Rock and a sort
    /// on locks high first crowd the rocks and do not tick it.
    /// </summary>
    [Test]
    public void PrefersFreeRocks_IsAFirstSortOnLocksLowFirst_OrAWhereThatKeepsOnlyFreeRocks()
    {
        var distance = new SortBy("distance", SortOrder.Low);

        Assert.That(PublisherDemo.PrefersFreeRocks(Targeting(new SortBy("locks", SortOrder.Low), distance)), Is.True);
        Assert.That(PublisherDemo.PrefersFreeRocks(Targeting(new WhereNumber("locks", Comparison.LessThan, 1), distance)), Is.True);
        Assert.That(PublisherDemo.PrefersFreeRocks(Targeting(new WhereNumber("locks", Comparison.Equal, 0), distance)), Is.True);
        Assert.That(PublisherDemo.PrefersFreeRocks(Targeting(new WhereNumber("locks", Comparison.LessThan, 2), distance)), Is.False);
        Assert.That(PublisherDemo.PrefersFreeRocks(Targeting(distance, new SortBy("locks", SortOrder.Low))), Is.False, "locks only breaks distance's ties");
        Assert.That(PublisherDemo.PrefersFreeRocks(Targeting(new SortBy("locks", SortOrder.High), distance)), Is.False);
        Assert.That(PublisherDemo.PrefersFreeRocks(Vessel.Catalog.Program(new ProgramId("nearest_rock"))!), Is.False);
    }

    /// <summary>
    /// The lesson's last step asks for a trip flown on a program that skips taken rocks. A trip flown on the player's
    /// program before they added the locks filter names the same program, but it flew the old copy, crowding the same
    /// rocks; it must not tick the step the moment the filter is applied (final review, Important 1).
    /// </summary>
    [Test]
    public void ATripFlownBeforeTheLocksFilter_DoesNotTickTwoMinersFlyIt()
    {
        var vessel = new Vessel();
        vessel.Commission(new ExecutorId("dock_a"));
        vessel.PutInHangar(Runs.Miner);
        vessel.PutInHangar(Runs.Miner);
        vessel.Engine.Advance(1);
        var nearest = vessel.Engine.Snapshot.Program(new ProgramId("nearest_rock"))!;
        var written = (CommandAccepted)vessel.Engine.Execute(new AddProgram(ProgramFor.OfPurpose(Runs.Mining), "Mine", nearest.Rules));
        Assert.That(vessel.Engine.Execute(new SetNewBotProgram(Runs.Mining, written.Program!.Value)), Is.InstanceOf<CommandAccepted>());
        foreach (var miner in vessel.Engine.Snapshot.Bots)
            Assert.That(vessel.Engine.Execute(new SetBotProgram(miner.Id, written.Program!.Value)), Is.InstanceOf<CommandAccepted>());
        Assert.That(vessel.Engine.Execute(Launches.Of(vessel.Engine, new ExecutorId("dock_a"), Runs.RiftId, 2)), Is.InstanceOf<CommandAccepted>());
        for (var i = 0; i < 400 && vessel.Engine.Snapshot.Missions.Any(m => m.Phase != MissionPhase.Delivered); i++)
            vessel.Engine.Advance(1);
        Assert.That(vessel.Engine.Snapshot.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered));

        var spread = new[]
        {
            nearest.Rules[0],
            new ProgramRule("Find", new RuleStep[]
            {
                new Branch(new FactHolds(Fact.HasNoTarget),
                    new RuleStep[] { new SetTarget(new TargetKindId("rock"), new TargetStage[] { new WhereNumber("locks", Comparison.LessThan, 1), new SortBy("distance", SortOrder.Low) }) }, null),
            }),
        };
        Assert.That(vessel.Engine.Execute(new ChangeProgram(written.Program!.Value, spread)), Is.InstanceOf<CommandAccepted>());

        var lesson = PublisherDemo.Beats.Single(b => b.Id == "share_field");
        var state = new DemoState(vessel.Engine.Snapshot);
        Assert.That(lesson.Objectives.Select(o => o.Done(state)), Is.EqualTo(new[] { true, true, false }));
    }

    /// <summary>
    /// A chat beat is its chat and the drawing beside it, and nothing else: the words are the chat's, so a body beside
    /// them would be a second copy nobody draws.
    /// </summary>
    [Test]
    public void EveryChatBeat_CarriesItsChat_AndItsDrawing()
    {
        var chats = PublisherDemo.Beats.Where(b => b.Kind == BeatKind.Chat).ToList();

        Assert.That(chats.Select(b => b.Chat), Is.EqualTo(new[] { StoryChats.Lawyer, StoryChats.Answer, StoryChats.Reply }));
        Assert.That(chats.Select(b => b.Art), Is.All.EqualTo(new[] { "demo/lawyer.svg" }));
        Assert.That(chats.Select(b => b.Body), Is.All.Empty);
        Assert.That(chats.SelectMany(b => b.Objectives), Is.Empty);
        Assert.That(chats.Select(b => b.Hint), Is.All.Null);
        Assert.That(PublisherDemo.Beats.Where(b => b.Kind != BeatKind.Chat).Select(b => b.Chat), Is.All.Null);
    }

    [Test]
    public void TheLeadPlate_SubmitsToMara()
    {
        var lead = PublisherDemo.Beats.Single(b => b.Id == "lead");

        Assert.That(lead.Kind, Is.EqualTo(BeatKind.Plate));
        Assert.That(lead.CloseText, Is.EqualTo("SUBMIT TO MARA"));
        Assert.That(lead.SubmitsLead, Is.True);
        Assert.That(lead.Art, Is.EqualTo(new[] { "demo/corridor.svg" }));
        Assert.That(PublisherDemo.Beats.Where(b => b.SubmitsLead).Select(b => b.Id), Is.EqualTo(new[] { "lead" }));
        Assert.That(PublisherDemo.Beats.Where(b => b.Id != "lead").Select(b => b.CloseText), Is.All.Null);
    }

    /// <summary>What the campaign asks for once Mara has the case: the slow trip of two that the miners' lesson then explains. It speaks of her wait no more.</summary>
    [Test]
    public void TheCampaign_AsksForASecondMiner_AndACrewsTripHome()
    {
        var beat = BeatOf("second_miner");

        Assert.That((beat.Kicker, beat.Title), Is.EqualTo(("DIRECTIVE 9", "Send two miners to the Rift")));
        Assert.That(beat.Body, Is.EqualTo(new[]
        {
            "Mara has the case, and the hearing is a month away out here. Metal is what I can make of a month. Build a second miner and send both to the Rift.",
        }));
        Assert.That(beat.Art, Is.EqualTo(new[] { "demo/launch_pad.svg" }));
        Assert.That(beat.Objectives.Select(o => o.Text), Is.EqualTo(new[]
        {
            "A second extraction bot is assembled", "Two bots sent to the Shallow Rift", "The craft is home",
        }));
        Assert.That(PublisherDemo.Beats.Where(b => b.Objectives.Any(o => o.Suggested)).Select(b => b.Id), Is.EqualTo(new[] { "fix_fighters", "tune_miners" }),
            "the two lessons alone offer tools; nothing here is suggested");
        Assert.That(PublisherDemo.Beats.SelectMany(b => b.Objectives).Where(o => o.Awaited).Select(o => o.Text), Is.EqualTo(new[] { "Mara's reply arrives" }));
    }

    /// <summary>A player who tries 20 % finds the step still open, and only its words can say why.</summary>
    [Test]
    public void TheLessonsStep_NamesTheArmourItAsksFor()
    {
        Assert.That(PublisherDemo.Beats.Single(b => b.Id == "fix_fighters").Objectives.Select(o => o.Text), Has.One.Contains($"down to {HurtFighter.LeastArmour} %"));
    }

    /// <summary>
    /// The hint, the playthrough's move and the presenter all name the number that is typed over, and only the shipped program knows it: a retune of it would leave
    /// them pointing at a line the screen does not show.
    /// </summary>
    [Test]
    public void TheLessonsHint_NamesTheNumberTheShippedProgramHas()
    {
        var armour = Fights.Fighter.Rules.SelectMany(r => r.Body).OfType<Branch>().Select(b => b.If).OfType<ArmourIs>().Single();

        Assert.That(armour, Is.EqualTo(new ArmourIs(Comparison.LessThan, 30)));
        Assert.That(PublisherDemo.Beats.Single(b => b.Id == "fix_fighters").Objectives.Select(o => o.Hint).OfType<string>(), Has.One.Contains($"In IF armour is < {armour.Percent} %, type {HurtFighter.LeastArmour} over the {armour.Percent}"));
    }

    [Test]
    public void MarasReply_ArrivesReplyLagTicksAfterTheLead_AndStays()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        const long lead = 400;
        DemoState At(long tick, long? submitted) =>
            new(snapshot with { Tick = tick }, submitted);

        Assert.That(PublisherDemo.ReplyArrived(At(lead + PublisherDemo.ReplyLagTicks - 1, lead)), Is.False);
        Assert.That(PublisherDemo.ReplyArrived(At(lead + PublisherDemo.ReplyLagTicks, lead)), Is.True);
        Assert.That(PublisherDemo.ReplyArrived(At(lead + PublisherDemo.ReplyLagTicks + 10_000, lead)), Is.True);
        Assert.That(PublisherDemo.ReplyArrived(At(lead + PublisherDemo.ReplyLagTicks + 10_000, null)), Is.False);
    }

    /// <summary>
    /// The crew line counts only a trip launched after the lead went to Mara: the rift beat's one-bot
    /// trip is still on the ledger, delivered, and must not tick a line about two bots, nor a later
    /// one-bot trip.
    /// </summary>
    [Test]
    public void TheOneBotRiftTrip_NeverTicksTheCrewLine()
    {
        var vessel = new Vessel();
        var prepare = BeatOf("second_miner");
        var crew = prepare.Objectives.Single(o => o.Text == "Two bots sent to the Shallow Rift");
        var home = prepare.Objectives.Single(o => o.Text == "The craft is home");
        var rift = Vessel.Catalog.Strata.Single(s => s.Id.Value == "shallow_rift");
        MissionState Trip(long id, long departed, int bots, MissionPhase phase) =>
            new(new MissionId(id), rift.Id, new ExecutorId("dock_a"), MissionKind.Mining, phase, departed, null,
                new[] { new ItemAmount(new ItemId("hauler"), bots * 1_000L) }, Enumerable.Range(1, bots).ToList(), new StorageId("dock_a_hold"),
                SiteWork.Of(rift, Runs.Of(bots)), Runs.Of(bots));
        const long lead = 900;
        DemoState With(params MissionState[] missions) =>
            new(vessel.Engine.Snapshot with { Tick = 2_000, Missions = missions }, lead);

        var oneBotBefore = Trip(1, 300, 1, MissionPhase.Delivered);
        var twoBotsBefore = Trip(1, 300, 2, MissionPhase.Delivered);
        var oneBotAfter = Trip(2, 1_000, 1, MissionPhase.Delivered);
        var twoBotsAfter = Trip(3, 1_000, 2, MissionPhase.Working);

        var again = BeatOf("prepare").Objectives;
        Assert.That((again[1].Done(With(oneBotBefore)), again[4].Done(With(oneBotBefore))), Is.EqualTo((false, false)), "the wait asks for a trip after the lead");
        Assert.That((again[1].Done(With(oneBotBefore, oneBotAfter)), again[4].Done(With(oneBotBefore, oneBotAfter))), Is.EqualTo((true, true)));

        Assert.That(crew.Done(With(oneBotBefore)), Is.False);
        Assert.That(crew.Done(With(twoBotsBefore)), Is.False);
        Assert.That(crew.Done(With(oneBotBefore, oneBotAfter)), Is.False);
        Assert.That(home.Done(With(oneBotBefore, oneBotAfter)), Is.False);
        Assert.That(crew.Done(With(oneBotBefore, twoBotsAfter)), Is.True);
        Assert.That(home.Done(With(oneBotBefore, twoBotsAfter)), Is.False);
        Assert.That(home.Done(With(oneBotBefore, twoBotsAfter with { Phase = MissionPhase.Delivered })), Is.True);
    }

    /// <summary>Every step the player does names its screen; one with none is waited for.</summary>
    [Test]
    public void EveryStepThePlayerDoes_NamesItsScreen()
    {
        var none = PublisherDemo.Beats.SelectMany(b => b.Objectives.Where(o => o.Screen is null && !o.Suggested).Select(o => (b.Id, o.Text)));

        Assert.That(none, Is.EqualTo(new[]
        {
            ("rift", "The craft is home"), ("watch", "The craft is home"), ("prepare", "A ship wreck is found"), ("prepare", "The craft is home"),
            ("ship_wreck", "The craft is home"), ("fix_fighters", "Mara's reply arrives"), ("second_miner", "The craft is home"),
        }));
        Assert.That(
            PublisherDemo.Beats.SelectMany(b => b.Objectives).Select(o => o.Screen).OfType<StepScreen>().Where(s => s.Kind == StepScreenKind.Programs),
            Is.All.Matches<StepScreen>(s => s.Facility is null != s.Purpose is null), "Programs opens on one thing");
    }

    /// <summary>
    /// The first directive that asks for a kind of bot says which it is, by the frame and the purpose the Robotics screen
    /// offers. The labels are the catalog's, so renaming one there fails here; the directives after it use the name alone.
    /// </summary>
    [TestCase("evidence_bot", "An evidence bot", "surveyor", "evidence")]
    public void ABotsFirstDirective_SaysWhichItIs_InTheScreensWords(string beat, string name, string frame, string purpose)
    {
        var (f, p) = (Vessel.Catalog.Item(new ItemId(frame))!.Label, Vessel.Catalog.Purpose(new PurposeId(purpose))!.Label);

        Assert.That(BeatOf(beat).Title, Is.EqualTo($"Assemble {name.ToLowerInvariant()} (a {f} for {p})"));
        Assert.That(BeatOf(beat).Objectives[^1].Text, Is.EqualTo($"{name} is assembled"));
    }

    /// <summary>
    /// The second fighter and the second miner are copies of the bots the vessel began with. Each hint is walked on the Robotics screen, word by word, so a
    /// button renamed there fails here and does not send the player to look for a choice that is gone.
    /// </summary>
    [Test]
    public void TheCopiesHints_AreInTheScreensWords()
    {
        var (vessel, robotics) = AtRobotics();
        vessel.PutInHangar(Runs.MinerBuild);
        vessel.PutInHangar(Fights.Build);
        vessel.Tick();
        robotics.See(vessel.Engine.Snapshot);
        robotics.Pick(vessel.Engine.Snapshot.Bots[1].Id);
        Assert.That(robotics.CreateCopy(), Is.True, "nothing is drawn yet, so one press is enough");
        var button = robotics.Card!.Strip.Button!;

        Assert.That(BeatOf("prepare").Objectives[2].Hint, Is.EqualTo(
            $"Open Robotics and press your fighter in the list, then {CardWords.CreateCopy}, {button.Text} and {button.Confirm}."));
        Assert.That(BeatOf("second_miner").Hint, Does.StartWith(
            $"Open Robotics and press your miner in the list, then {CardWords.CreateCopy}, {button.Text} and {button.Confirm}."));
    }

    [Test]
    public void TheBotBeatsAndTheWatch_SayWhatToPress()
    {
        Assert.That(BeatOf("evidence_bot").Objectives.Select(o => o.Text), Is.EqualTo(new[]
        {
            "The camera is fitted", "The hover engine is fitted", "The camouflage is fitted", "An evidence bot is assembled",
        }));
        Assert.That(BeatOf("evidence_bot").Hint, Is.EqualTo(
            "Open Robotics and press NEW BOT, then SURVEYOR. Press the TOOL box and fit the High-Res Evidence Camera, the THRUSTER box and fit the Hover Engine, then the DEFENSE box and fit the Camouflage. Then press ASSEMBLE and CONFIRM ASSEMBLE."));
        Assert.That(BeatOf("second_miner").Hint, Is.EqualTo(
            "Open Robotics and press your miner in the list, then CREATE COPY, ASSEMBLE and CONFIRM ASSEMBLE. Then LAUNCH on Launch Pad 1: MINING, the Shallow Rift, put a bot in bay 2, CONFIRM LAUNCH."));
        Assert.That(BeatOf("watch").Body.Single(), Does.EndWith("The bot will hang there as one more ceiling light from 01:59 to 02:29."));

        Assert.That(BeatOf("watch").Objectives.Select(o => o.Text), Is.EqualTo(new[]
        {
            "The evidence bot is in the hangar", "Launched to the Native Strata · a day behind", "The craft is home",
        }));
        Assert.That(BeatOf("watch").Title, Is.EqualTo("Watch the night again"));
        Assert.That(BeatOf("watch").Hint, Is.EqualTo(
            "Select Launch Pad 1 and press LAUNCH. On the screen choose INVESTIGATION and NATIVE STRATA \u00b7 A DAY BEHIND, then CONFIRM LAUNCH."));
    }

    /// <summary>
    /// The bot's beat waits for all four: a bot from an earlier trip does not stand in for the camera, and what is fitted
    /// ticks its line and holds the beat. The fast-forward's question has the same answer as the director's.
    /// </summary>
    [Test]
    public void TheEvidenceBotsBeat_HoldsUntilTheCameraIsIn_AndTheBotIsMade()
    {
        var vessel = new Vessel();
        var director = PublisherDemo.CreateDirector();
        director.Restore(new DirectorMemory(PublisherDemo.Beats.ToList().FindIndex(b => b.Id == "evidence_bot"), null));
        director.Acknowledge();

        Assert.That(director.Observe(vessel.Engine.Snapshot, new ShellFacts(CameraFitted: false)), Is.False);
        Assert.That(director.Ticks, Is.EqualTo(new[] { false, false, false, false }));
        Assert.That(director.WouldTick(vessel.Engine.Snapshot, new ShellFacts(CameraFitted: false)), Is.False);
        Assert.That(director.WouldTick(vessel.Engine.Snapshot, new ShellFacts(CameraFitted: true)), Is.True);
        Assert.That(director.Observe(vessel.Engine.Snapshot, new ShellFacts(CameraFitted: true)), Is.False);
        Assert.That(director.Ticks, Is.EqualTo(new[] { true, false, false, false }));

        var fitted = new ShellFacts(CameraFitted: true, HoverEngineFitted: true, CamouflageFitted: true);
        Assert.That(director.WouldTick(vessel.Engine.Snapshot, fitted), Is.True);
        Assert.That(director.Observe(vessel.Engine.Snapshot, fitted), Is.False, "the bot is still to make");
        Assert.That(director.Ticks, Is.EqualTo(new[] { true, true, true, false }));

        vessel.PutInHangar(new ItemId("surveyor"));
        vessel.Tick();
        Assert.That(director.Observe(vessel.Engine.Snapshot, fitted), Is.True);
        Assert.That(director.Current.Id, Is.EqualTo("watch"));
    }

    private static readonly ItemId HaulerFrame = new("hauler");
    private static readonly ItemId SurveyorFrame = new("surveyor");
    private static readonly FittingId Camera = new("high_res_evidence_camera");
    private static readonly FittingId HoverEngine = new("hover_engine");
    private static readonly FittingId Camouflage = new("camouflage");

    /// <summary>A vessel with the material for a few bots and somewhere to send them, and its Robotics screen.</summary>
    private static (Vessel Vessel, RoboticsScreen Robotics) AtRobotics()
    {
        var vessel = new Vessel();
        vessel.Commission(new ExecutorId("dock_a"));
        vessel.Put(vessel.Engine.State.Vessel.Hold, new ItemId("basic_metals"), 2_000_000);
        vessel.Put(vessel.Engine.State.Vessel.Hold, new ItemId("technical_materials"), 200_000);
        vessel.Tick();
        var robotics = new RoboticsScreen(Vessel.Catalog, vessel.Engine.Execute, vessel.Engine.PlanOrder);
        robotics.See(vessel.Engine.Snapshot);
        return (vessel, robotics);
    }

    /// <summary>The bot's beat as it stands, read as the shell reads it.</summary>
    private static bool[] TheEvidenceBeat(Vessel vessel, RoboticsScreen robotics)
    {
        var snapshot = vessel.Engine.Snapshot;
        var state = new DemoState(snapshot, Facts: PublisherDemo.Facts(Vessel.Catalog, snapshot, robotics.Draft, null));
        return BeatOf("evidence_bot").Objectives.Select(o => o.Done(state)).ToArray();
    }

    /// <summary>ASSEMBLE and CONFIRM ASSEMBLE, which leave an order and no draft.</summary>
    private static void OrderTheDraft(RoboticsScreen robotics)
    {
        Assert.That(robotics.Press(), Is.False, "the first press arms");
        Assert.That(robotics.Press(), Is.True, robotics.Card?.Strip.Refusal);
        Assert.That(robotics.Draft, Is.Null);
    }

    /// <summary>
    /// The draft is the screen's and is gone with the second press, so its order and then its bot have to go on saying what it
    /// said. Asked on every tick between, since each hands over to the next at a different moment.
    /// </summary>
    [Test]
    public void TheFittingObjectives_ReadTheDraft_ThenTheOrder_ThenTheBot()
    {
        var (vessel, robotics) = AtRobotics();
        robotics.NewBot();
        robotics.UseFrame(SurveyorFrame);
        Assert.That(TheEvidenceBeat(vessel, robotics), Is.EqualTo(new[] { false, false, false, false }), "nothing in the tool socket");

        robotics.PickSocket("tool");
        Assert.That(robotics.Take(Camera), Is.True);
        Assert.That(TheEvidenceBeat(vessel, robotics), Is.EqualTo(new[] { true, false, false, false }), "nothing holds it up");
        robotics.PickSocket("thruster");
        Assert.That(robotics.Take(HoverEngine), Is.True);
        Assert.That(TheEvidenceBeat(vessel, robotics), Is.EqualTo(new[] { true, true, false, false }), "nothing hides it");
        robotics.PickSocket("defense");
        Assert.That(robotics.Take(Camouflage), Is.True);
        Assert.That(TheEvidenceBeat(vessel, robotics), Is.EqualTo(new[] { true, true, true, false }), "fitted, and not ordered");

        OrderTheDraft(robotics);
        var ticks = 0;
        for (; vessel.Engine.Snapshot.Bots.Count == 0; ticks++)
        {
            Assert.That(ticks, Is.LessThan(FastForward.Cap), "the bot was never made");
            Assert.That(TheEvidenceBeat(vessel, robotics), Is.EqualTo(new[] { true, true, true, false }), $"{ticks} ticks after the order");
            vessel.Tick();
        }

        Assert.That(ticks, Is.GreaterThan(1), "fixture: it took a while to make");
        for (var after = 0; after < 100; after++, vessel.Tick())
            Assert.That(TheEvidenceBeat(vessel, robotics), Is.EqualTo(new[] { true, true, true, true }), $"{after} ticks after it came");
    }

    /// <summary>Nothing blocks ASSEMBLE for want of a camera (Call 8). The beat goes on asking for one.</summary>
    [Test]
    public void ASurveyorWithNoCamera_CanBeAssembled_AndTheObjectiveStaysOpen()
    {
        var (vessel, robotics) = AtRobotics();
        robotics.NewBot();
        robotics.UseFrame(SurveyorFrame);
        OrderTheDraft(robotics);

        for (var ticks = 0; vessel.Engine.Snapshot.Bots.Count == 0; ticks++)
        {
            Assert.That(ticks, Is.LessThan(FastForward.Cap), "the bot was never made");
            vessel.Tick();
            Assert.That(TheEvidenceBeat(vessel, robotics), Is.EqualTo(new[] { false, false, false, false }));
        }

        Assert.That(vessel.Engine.Snapshot.Bots.Single().Build, Is.EqualTo(Vessel.Bare(SurveyorFrame)));
    }

    /// <summary>
    /// The two ways on from a Surveyor made with no camera. The beat ends when an evidence bot stands in its hangar, by either:
    /// the next one tells the player to launch it, and one still on its way home from the factory cannot be launched.
    /// </summary>
    [TestCase(false)]
    [TestCase(true)]
    public void ASurveyorMadeWithNoCamera_IsMadeUpFor_ByANewBot_OrByARefit(bool refitted)
    {
        var (vessel, robotics) = AtRobotics();
        vessel.PutInHangar(Vessel.Bare(SurveyorFrame));
        vessel.Tick();
        robotics.See(vessel.Engine.Snapshot);
        Assert.That(TheEvidenceBeat(vessel, robotics), Is.EqualTo(new[] { false, false, false, false }), "fixture");
        if (!refitted)
        {
            robotics.NewBot();
            robotics.UseFrame(SurveyorFrame);
        }

        robotics.PickSocket("tool");
        Assert.That(robotics.Take(Camera), Is.True);
        robotics.PickSocket("thruster");
        Assert.That(robotics.Take(HoverEngine), Is.True);
        robotics.PickSocket("defense");
        Assert.That(robotics.Take(Camouflage), Is.True);
        robotics.Press();
        Assert.That(robotics.Press(), Is.True, robotics.Card?.Strip.Refusal);

        bool Ready() => vessel.Engine.Snapshot.Bots.Any(b => b.Purpose == Runs.Evidence && b.Hangar is not null);
        var changedAndAway = 0;
        for (var ticks = 0; !Ready(); ticks++, vessel.Tick())
        {
            Assert.That(ticks, Is.LessThan(FastForward.Cap), "it never came");
            var fitted = vessel.Engine.Snapshot.Bots.Any(b => b.Purpose == Runs.Evidence);
            Assert.That(TheEvidenceBeat(vessel, robotics), Is.EqualTo(new[] { !refitted || fitted, !refitted, !refitted, false }), $"{ticks} ticks after the order");
            changedAndAway += fitted ? 1 : 0;
        }

        Assert.That(changedAndAway > 0, Is.EqualTo(refitted), "fixture: a refitted bot has its camera before it is home");
        Assert.That(TheEvidenceBeat(vessel, robotics), Is.EqualTo(new[] { true, true, true, true }));
        Assert.That(vessel.Engine.Snapshot.Bots.Count, Is.EqualTo(refitted ? 1 : 2));
    }

    /// <summary>
    /// A bot made with its camera and not with all the corridor asks for ticks the line that asks for a bot, so the missing part's line is
    /// what holds the beat, and until the refitted bot is home: the next beat tells the player to launch it.
    /// </summary>
    [TestCase("thruster", 1)]
    [TestCase("defense", 2)]
    public void ABotMadeWithoutAPart_HoldsTheBeat_UntilItsRefitIsHome(string socket, int line)
    {
        var set = Runs.Set(Runs.Evidence, SurveyorFrame);
        var (vessel, robotics) = AtRobotics();
        vessel.PutInHangar(set.With(socket, null));
        vessel.Tick();
        robotics.See(vessel.Engine.Snapshot);
        Assert.That(TheEvidenceBeat(vessel, robotics), Is.EqualTo(new[] { true, line != 1, line != 2, true }));

        robotics.PickSocket(socket);
        Assert.That(robotics.Take(set.Sockets.Single(s => s.Socket == socket).Fitting), Is.True);
        robotics.Press();
        Assert.That(robotics.Press(), Is.True, robotics.Card?.Strip.Refusal);

        var changedAndAway = 0;
        vessel.Tick();
        for (var ticks = 0; !TheEvidenceBeat(vessel, robotics)[line]; ticks++, vessel.Tick())
        {
            Assert.That(ticks, Is.LessThan(FastForward.Cap), "it never came");
            changedAndAway += vessel.Engine.Snapshot.Bots.Single().Build == set ? 1 : 0;
        }

        Assert.That(changedAndAway, Is.GreaterThan(0), "fixture: it is fitted before it is home");
        Assert.That(vessel.Engine.Snapshot.Bots.Single().Hangar, Is.Not.Null);
    }

    /// <summary>
    /// A Hauler may fight as well as mine, and a Surveyor have no camera yet, so a beat that counted frames would take a fighter for its
    /// extraction bot or a bare frame for its evidence bot.
    /// </summary>
    [Test]
    public void TheObjectives_CountBotsByPurpose_WhateverTheirFrame()
    {
        bool Done(string beat, int objective, WorldSnapshot snapshot) =>
            PublisherDemo.Beats.Single(b => b.Id == beat).Objectives[objective].Done(new DemoState(snapshot, 0));

        var vessel = new Vessel();
        vessel.Commission(new ExecutorId("dock_a"));
        vessel.PutInHangar(Runs.Set(Fights.Fighting, HaulerFrame));
        vessel.PutInHangar(Vessel.Bare(SurveyorFrame));
        vessel.Tick();
        var neither = vessel.Engine.Snapshot;
        Assert.That(new[] { Done("rift", 0, neither), Done("evidence_bot", 3, neither), Done("watch", 0, neither) }, Is.All.False, "both frames, and neither fit for the work");

        vessel.PutInHangar(Runs.Set(Runs.Evidence, SurveyorFrame));
        vessel.Tick();
        var filming = vessel.Engine.Snapshot;
        Assert.That(new[] { Done("evidence_bot", 3, filming), Done("watch", 0, filming) }, Is.All.True, "the camera");
        Assert.That(Done("rift", 0, filming), Is.False);

        vessel.PutInHangar(Runs.Set(Runs.Mining, HaulerFrame));
        vessel.Tick();
        var one = vessel.Engine.Snapshot;
        Assert.That(Done("rift", 0, one), Is.True, "the laser");
        Assert.That(Done("second_miner", 0, one), Is.False, "the other Hauler is no second miner");

        vessel.PutInHangar(Runs.Set(Runs.Mining, HaulerFrame));
        vessel.Tick();
        Assert.That(Done("second_miner", 0, vessel.Engine.Snapshot), Is.True);

        var miners = vessel.Engine.Snapshot.Bots.Where(b => b.Purpose == Runs.Mining).Select(b => b.Id).ToList();
        Assert.That(
            vessel.Engine.Execute(new LaunchExpedition(new ExecutorId("dock_a"), Runs.RiftId, miners)),
            Is.InstanceOf<CommandAccepted>());
        vessel.Tick();
        Assert.That(Done("second_miner", 1, vessel.Engine.Snapshot), Is.True, "a crew of two");
        Assert.That(Done("second_miner", 0, vessel.Engine.Snapshot), Is.True, "and both are still the vessel's");
        Assert.That(Done("rift", 0, vessel.Engine.Snapshot), Is.False, "but neither is in the hangar");
    }

    /// <summary>
    /// What a hint names must be on a screen, or it sends the player to look for a control that is gone. What a model words is
    /// read off the model, step by step where a hint walks Robotics, and what only a view words is listed. With all of it taken
    /// out of a hint, no name is left: no word with a capital that does not begin a sentence.
    /// </summary>
    [Test]
    public void EveryHint_NamesOnlyWhatTheScreensShow()
    {
        var (vessel, robotics) = AtRobotics();
        vessel.PutInHangar(Runs.Miner);
        vessel.Tick();
        robotics.See(vessel.Engine.Snapshot);
        var shown = new List<string> { RoboticsScreen.NewBotName, CardWords.AutoFit, CardWords.CopyFrom, CardWords.CreateCopy, CardWords.Repair };
        robotics.NewBot();
        shown.AddRange(robotics.Card!.Frames.Select(f => f.Label));
        shown.AddRange(robotics.AutoFits.Select(p => p.Label));
        shown.AddRange(robotics.Card!.Boxes.Select(b => $"{b.Kind} box"));
        shown.AddRange(new[] { robotics.Card!.Strip.Button!.Text, robotics.Card!.Strip.Button!.Confirm });
        foreach (var socket in new[] { "tool", "thruster", "defense" })
        {
            robotics.PickSocket(socket);
            shown.AddRange(robotics.Choices.Select(c => c.Label));
        }

        Assert.That(robotics.Card!.Copies, Is.Not.Empty, "a miner is listed under COPY FROM");

        shown.AddRange(Vessel.Catalog.Strata.SelectMany(s => new[] { s.Label, s.Label.ToUpperInvariant(), s.Kind.ToString().ToUpperInvariant() }));
        shown.AddRange(vessel.Engine.Snapshot.Executors.Select(e => e.Label));
        shown.AddRange(new[] { ProgramFor.OfPurpose(Runs.Mining), ProgramFor.OfPurpose(Fights.Fighting), FacilityType.MissionDock }
            .SelectMany(type => ProgramBlocks.For(type, vessel.Engine.Snapshot, Vessel.Catalog)).Select(b => b.Keyword));
        shown.AddRange(new[] { "SORT BY", "WHERE" });

        // The miners' two tools: the simulation's button and its setup's, and the card that offers one, whose panel starts a scan too.
        shown.AddRange(new[] { SimulationWords.Run, SimulationWords.Simulate, ScanWords.Scan, ComputingReport.Title });

        // Worded by the views alone: the rail's titles, the pad's and a slot's commands, the launch screen's button, the
        // Programs screen's list and buttons, and the Missions panel's log card and the link on a trip's line of it.
        shown.AddRange(new[] { "Robotics", "Programs", "BUILD", "LAUNCH", "CONFIRM LAUNCH", "UNLOAD TO HOLD", "PROGRAM: EMPTY", "BOTS", "+ ADD RULE", "APPLY", "REMOVE", "EVENTS", "REPLAY" });

        foreach (var beat in PublisherDemo.Beats)
        {
            foreach (var hint in beat.Objectives.Select(o => o.Hint).Append(beat.Hint).OfType<string>())
            {
                var rest = shown.Distinct().OrderByDescending(name => name.Length).Aggregate(hint, (text, name) => text.Replace(name, "\u00b7"));
                Assert.That(
                    Regex.Matches(rest, @"(?<!^|[.:] )\b[A-Z][\w-]*").Select(m => m.Value), Is.Empty,
                    $"{beat.Id} names what no screen shows: {hint}");
            }
        }
    }

    /// <summary>
    /// A jump back to the lawyer from a later checkpoint shows her beat over a world that already
    /// holds her request. Recording it twice is a refusal, which the shell would log as a fault.
    /// </summary>
    [Test]
    public void TheLawyersRequest_IsRecordedOnce_HoweverOftenHerBeatIsClosed()
    {
        var lawyer = PublisherDemo.Beats.Single(b => b.Id == "lawyer");
        var engine = new Vessel(Vessel.Campaign).Engine;

        Assert.That(lawyer.FlagsToRecord(engine.Snapshot), Is.EqualTo(new[] { LawyerRequest.Flag }));
        engine.Execute(new RecordStoryFlag(LawyerRequest.Flag));
        engine.Advance(1);
        Assert.That(lawyer.FlagsToRecord(engine.Snapshot), Is.Empty);
    }

    [Test]
    public void TheRiftBeat_LaunchesTheBotFromTheHangar_AndSaysSo()
    {
        var rift = PublisherDemo.Beats.Single(b => b.Id == "rift");

        Assert.That(rift.Body, Is.EqualTo(new[]
        {
            "Launch the bot to the Shallow Rift and bring the Matter Mix into the hold.",
            "No picture reaches me from out there, only the bots' logs. The monitor redraws the trip from them.",
        }));
        Assert.That(rift.Objectives.Select(o => o.Text), Is.EqualTo(new[]
        {
            "The bot is in the hangar", "Launched to the Shallow Rift", "The craft is home", "The Matter Mix is in the hold",
        }));
        Assert.That(rift.Hint, Is.EqualTo(
            "Select Launch Pad 1 and press LAUNCH. On the screen choose MINING and the Shallow Rift, then CONFIRM LAUNCH. When the craft is home press UNLOAD TO HOLD."));
    }

    [Test]
    public void TheBotInTheHangar_TicksTheRiftBeatsFirstObjective()
    {
        var vessel = new Vessel();
        var objective = PublisherDemo.Beats.Single(b => b.Id == "rift").Objectives[0];
        Assert.That(objective.Done(new DemoState(vessel.Engine.Snapshot)), Is.False, "no bot yet");

        vessel.PutInHangar(new ItemId("hauler"));
        vessel.Engine.Advance(1);

        Assert.That(objective.Done(new DemoState(vessel.Engine.Snapshot)), Is.True);
    }

    [Test]
    public void EveryStoryPlate_SaysSomething_AndNoPlaceholderShips()
    {
        foreach (var plate in PublisherDemo.Beats.Where(b => b.Kind == BeatKind.Plate))
        {
            Assert.That(plate.Body, Is.Not.Empty, plate.Id);
            Assert.That(plate.Body, Has.None.Contains("PLACEHOLDER"), plate.Id);
            Assert.That(plate.Body, Has.All.Not.Empty, plate.Id);
        }
    }

    [Test]
    public void TheCreatedDirector_StartsOnTheIntro()
    {
        var director = PublisherDemo.CreateDirector();

        Assert.That(director.Current.Id, Is.EqualTo("intro"));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing));
    }

    /// <summary>
    /// The presenter's path over the shipped vessel (<see cref="DemoPlaythrough"/>), with the tick each
    /// beat was left on and the tick each objective first showed done.
    /// </summary>
    [Test]
    public void TheDemo_PlaysThroughOnTheShippedVessel()
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        var director = PublisherDemo.CreateDirector();
        var firstDone = new Dictionary<(string Beat, int Objective), long>();

        // What the objectives saw: the tick each first showed done, whatever the director then did.
        void Observing(DemoDirector at, DemoState state)
        {
            var beat = at.Current;
            for (var i = 0; i < beat.Objectives.Count; i++)
            {
                if (!firstDone.ContainsKey((beat.Id, i)) && beat.Objectives[i].Done(state))
                    firstDone[(beat.Id, i)] = state.Snapshot.Tick;
            }
        }

        var transitions = DemoPlaythrough.Run(engine, Vessel.Catalog, director, beforeObserve: Observing);
        foreach (var line in transitions)
            TestContext.Out.WriteLine(line);

        // The tick each beat was left on, read off the record of how it was left.
        var leftAt = new Dictionary<string, long>();
        foreach (var line in transitions)
        {
            var tick = long.Parse(line["tick ".Length..line.IndexOf(':')]);
            leftAt.Add(line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..line.IndexOf(" -> ", StringComparison.Ordinal)], tick);
        }

        Assert.That(PublisherDemo.DemoIsOver(director), Is.True, $"stuck on {director.Current.Id} at tick {engine.Snapshot.Tick}");
        Assert.That(engine.Snapshot.Tick, Is.LessThanOrEqualTo(Units.TicksPerHour * 2));
        Assert.That(leftAt.Keys, Is.EqualTo(PublisherDemo.Beats.Take(PublisherDemo.DemoBeatCount).Select(b => b.Id)));

        // A directive is left on the tick its last objective first showed done, never before and never later.
        foreach (var beat in PublisherDemo.Beats.Take(PublisherDemo.DemoBeatCount).Where(b => b.Objectives.Count > 0))
        {
            for (var i = 0; i < beat.Objectives.Count; i++)
                Assert.That(firstDone.ContainsKey((beat.Id, i)), Is.True, $"{beat.Id} objective {i}: {beat.Objectives[i].Text}");

            var lastTicked = beat.Objectives.Select((_, i) => firstDone[(beat.Id, i)]).Max();
            Assert.That(leftAt[beat.Id], Is.EqualTo(lastTicked), beat.Id);
        }

        Assert.That(PublisherDemo.Beats.Take(PublisherDemo.DemoBeatCount).Select(b => leftAt[b.Id]), Is.Ordered);
    }

    /// <summary>
    /// A bot beat's objective, once done, is still done a tick later. F8 stops on the tick an
    /// objective first holds, and when the clock is running the shell may advance one more tick
    /// before it hands the director a snapshot. "Aboard" read alone held for that one tick only:
    /// the finished bot was whole in the factory's buffer, and the next tick put half a unit of it
    /// on the line to the hold, so the director missed it and the beat waited, still, for the whole
    /// bot to reach the hold (4.4 s at x5 in the live rehearsal, none at a fixed 30 fps, where no
    /// tick landed in that frame).
    /// </summary>
    [TestCase("evidence_bot", "surveyor")]
    public void ABotBeatsObjective_StillHolds_TheTickAfterItFirstHolds(string beatId, string bot)
    {
        var engine = new Vessel(Vessel.Campaign).Engine;
        var director = PublisherDemo.CreateDirector();
        try
        {
            DemoPlaythrough.Run(engine, Vessel.Catalog, director,
                beforeObserve: (d, _) =>
                {
                    if (d.Current.Id == beatId && d.Stage == DirectorStage.Tracking)
                        throw new OperationCanceledException();
                });
        }
        catch (OperationCanceledException)
        {
        }

        var objective = PublisherDemo.Beats.Single(b => b.Id == beatId).Objectives.Last();
        bool Done() => objective.Done(new DemoState(engine.Snapshot));

        Assert.That(engine.Execute(new PlaceOrder(Vessel.PlanABot(engine, new ItemId(bot)))),
            Is.Not.InstanceOf<CommandRefused>());
        var start = engine.Snapshot.Tick;
        while (!Done())
        {
            Assert.That(engine.Snapshot.Tick - start, Is.LessThan(FastForward.Cap), "the bot was never made");
            engine.Advance(1);
        }

        engine.Advance(1);

        Assert.That(Done(), Is.True);
    }

    private static readonly ExecutorId LessonPad = new("dock_a");

    private static bool[] LessonTicks(Vessel vessel)
    {
        var state = new DemoState(vessel.Engine.Snapshot);
        return PublisherDemo.Beats.Single(b => b.Id == "automate_pad").Objectives.Select(o => o.Done(state)).ToArray();
    }

    private static ProgramRule UnloadRule(params RuleStep[] body) => new("Unload", body);

    /// <summary>The lesson's program: <c>if this carries cargo</c>, <c>unload this</c>.</summary>
    private static Branch UnloadCargo => If(new FactHolds(Fact.CarriesCargo), new UnloadThis());

    private static Branch If(RuleCondition asks, params RuleStep[] then) => new(asks, then, null);

    private static ProgramId Written(Vessel vessel, FacilityType type, params ProgramRule[] rules) =>
        ((CommandAccepted)vessel.Engine.Execute(new AddProgram(type, "Mine", rules))).Program!.Value;

    /// <summary>
    /// The hints quote what is on screen, and what is on screen comes from the catalog and the block list: a program or
    /// a block renamed there would leave the first words a new player follows naming a button that is gone. The second
    /// also says where a rule comes from, because the first step ticks on a program with no rule in it.
    /// </summary>
    [Test]
    public void TheLessonsHints_NameWhatIsOnScreen()
    {
        var vessel = new Vessel();
        vessel.Commission(LessonPad);
        vessel.Tick();
        var snapshot = vessel.Engine.Snapshot;
        var starts = snapshot.Program(snapshot.Executors.Single(e => e.Id == LessonPad).Program!.Value)!;
        var blocks = ProgramBlocks.For(FacilityType.MissionDock, snapshot, Vessel.Catalog);
        var block = blocks.Single(b => b.Step is UnloadThis);
        var asks = blocks.Single(b => b.Step is Branch { If: FactHolds { Fact: Fact.CarriesCargo } });
        const string addRule = "+ ADD RULE";
        var lesson = PublisherDemo.Beats.Single(b => b.Id == "automate_pad");

        Assert.That(lesson.Objectives[0].Hint, Does.Contain($"PROGRAM: {starts.Label.ToUpperInvariant()}").And.Contain(addRule));
        Assert.That(lesson.Objectives[1].Hint, Does.Contain($"{block.Keyword} {block.Words}").And.Contain($"{asks.Keyword} {asks.Words}").And.Contain(addRule));
        Assert.That(lesson.Hint, Is.EqualTo($"{lesson.Objectives[0].Hint} {lesson.Objectives[1].Hint}"));
    }

    /// <summary>
    /// The way the hints tell it: the copy ticks the first step, and the applied unload under its question the second. An
    /// unload that asks nothing does not, though it works: asking first is the lesson.
    /// </summary>
    [Test]
    public void TheLesson_TicksAsThePadsProgramIsWritten()
    {
        var vessel = new Vessel();
        vessel.Commission(LessonPad);
        vessel.Tick();
        var empty = vessel.Engine.Snapshot.Executors.Single(e => e.Id == LessonPad).Program!.Value;
        Assert.That(LessonTicks(vessel), Is.EqualTo(new[] { false, false }));

        var copy = ((CommandAccepted)vessel.Engine.Execute(new CloneProgram(empty, LessonPad))).Program!.Value;
        Assert.That(LessonTicks(vessel), Is.EqualTo(new[] { true, false }));

        vessel.Engine.Execute(new ChangeProgram(copy, new[] { UnloadRule(new UnloadThis()) }));
        Assert.That(LessonTicks(vessel), Is.EqualTo(new[] { true, false }), "it asks nothing");

        vessel.Engine.Execute(new ChangeProgram(copy, new[] { UnloadRule(UnloadCargo) }));
        Assert.That(LessonTicks(vessel), Is.EqualTo(new[] { true, true }));
    }

    /// <summary>The hint's way is not the only right one. A program the pad does not run unloads nothing.</summary>
    [Test]
    public void TheLesson_TakesAnyProgramThatAsksForCargo_AndNoneThePadDoesNotRun()
    {
        var vessel = new Vessel();
        vessel.Commission(LessonPad);
        vessel.Tick();
        var room = new StorageFillIs(Comparison.LessThan, 80);
        var inIf = Written(vessel, FacilityType.MissionDock, UnloadRule(If(room, UnloadCargo)));
        Assert.That(LessonTicks(vessel), Is.EqualTo(new[] { false, false }), "written, and not on the pad");

        vessel.Engine.Execute(new SetRoomProgram(LessonPad, inIf));
        Assert.That(LessonTicks(vessel), Is.EqualTo(new[] { true, true }), "with more asked round it");

        vessel.Engine.Execute(new ChangeProgram(inIf, new[] { UnloadRule(If(room, new UnloadThis())) }));
        Assert.That(LessonTicks(vessel), Is.EqualTo(new[] { true, false }), "it asks of storage and not of its cargo");
    }

    [Test]
    public void TheLesson_IsNotTickedByAnotherFacilitysProgram()
    {
        var vessel = new Vessel(Vessel.ReadyHull);
        var other = new ExecutorId("dock_b");
        vessel.Commission(LessonPad);
        vessel.Commission(other);
        vessel.Tick();
        vessel.Engine.Execute(new SetRoomProgram(other, Written(vessel, FacilityType.MissionDock, UnloadRule(UnloadCargo))));
        var factory = vessel.Engine.Snapshot.Executors.First(e => e is { Built: true, Type: FacilityType.Factory });
        vessel.Engine.Execute(new CloneProgram(factory.Program!.Value, factory.Id));

        Assert.That(LessonTicks(vessel), Is.EqualTo(new[] { false, false }));
    }

    /// <summary>A player who found Programs alone must not be asked to do again what is done.</summary>
    [Test]
    public void APadAlreadyAutomated_PassesTheLesson_OnAcknowledge()
    {
        var vessel = new Vessel();
        vessel.Commission(LessonPad);
        vessel.Tick();
        vessel.Engine.Execute(new SetRoomProgram(LessonPad, Written(vessel, FacilityType.MissionDock, UnloadRule(UnloadCargo))));
        var director = PublisherDemo.CreateDirector();
        director.Restore(new DirectorMemory(PublisherDemo.Beats.ToList().FindIndex(b => b.Id == "automate_pad")));

        Assert.That(director.Current.Id, Is.EqualTo("automate_pad"));
        Assert.That(director.Observe(vessel.Engine.Snapshot), Is.False, "its briefing is still read");
        director.Acknowledge();
        director.Observe(vessel.Engine.Snapshot);
        Assert.That(director.Current.Id, Is.EqualTo("lawyer"));
    }

    /// <summary>
    /// The lesson offers two tools and requires neither (demo shows why spec, Decision 2): a step that held the beat
    /// would turn one press that will not land into a demo standing still.
    /// </summary>
    [Test]
    public void TheMinersLesson_HasFiveSteps_TwoOfThemSuggested()
    {
        var lesson = BeatOf("tune_miners");
        Assert.That(lesson.Objectives.Select(o => o.Suggested), Is.EqualTo(new[] { true, false, false, true, false }));

        var snapshot = new Vessel().Engine.Snapshot;
        bool Done(int step, ShellFacts facts) => lesson.Objectives[step].Done(new DemoState(snapshot, 0, facts));
        Assert.That((Done(0, default), Done(0, new ShellFacts(AskedWhy: true)), Done(0, new ShellFacts(CameraFitted: true, TriedLesson: true))),
            Is.EqualTo((false, true, false)));
        Assert.That((Done(3, default), Done(3, new ShellFacts(TriedLesson: true)), Done(3, new ShellFacts(CameraFitted: true, AskedWhy: true))),
            Is.EqualTo((false, true, false)));
        Assert.That(lesson.HintedObjectives(new bool[5]), Is.EqualTo(new[] { 0, 1 }), "at the start the replay's hint and the program's");
        Assert.That(lesson.HintedObjectives(new[] { false, true, true, false, false }), Is.EqualTo(new[] { 3, 4 }), "after the edit the simulation's and the launch's");
    }

    /// <summary>The fighters' lesson, by the same rule: its two tools never hold it, and each hint comes when its step is the next to do.</summary>
    [Test]
    public void TheFightersLesson_HasSevenSteps_AndItsToolsAreSuggested()
    {
        var lesson = BeatOf("fix_fighters");
        var snapshot = new Vessel().Engine.Snapshot;
        bool Done(int step, ShellFacts facts) => lesson.Objectives[step].Done(new DemoState(snapshot, 0, facts));

        Assert.That((Done(1, default), Done(1, new ShellFacts(AskedFightWhy: true)), Done(1, new ShellFacts(AskedWhy: true, TriedFight: true))), Is.EqualTo((false, true, false)));
        Assert.That((Done(4, default), Done(4, new ShellFacts(TriedFight: true)), Done(4, new ShellFacts(TriedLesson: true, AskedFightWhy: true))), Is.EqualTo((false, true, false)));
        Assert.That(lesson.HintedObjectives(new bool[7]), Is.EqualTo(new[] { 0 }), "the scan first, since it takes a minute");
        Assert.That(lesson.HintedObjectives(new[] { true, false, false, false, false, false, false }), Is.EqualTo(new[] { 1, 2 }));
        Assert.That(lesson.HintedObjectives(new[] { true, false, true, true, false, false, false }), Is.EqualTo(new[] { 4, 5 }));
        Assert.That(lesson.HintedObjectives(new[] { true, false, true, true, false, true, false }), Is.Empty, "her line has none, and nothing stands in for it");
    }

    [Test]
    public void TheBriefingsHint_IsEveryStepsHint_InOrder()
    {
        foreach (var lesson in new[] { "automate_pad", "fix_fighters", "tune_miners", "share_field" }.Select(BeatOf))
        {
            Assert.That(lesson.Hint, Is.EqualTo(string.Join(' ', lesson.Objectives.Select(o => o.Hint).OfType<string>())), lesson.Id);
        }
    }

    private static Beat BeatOf(string id) => PublisherDemo.Beats.Single(b => b.Id == id);

    /// <summary>A field two miners found on the shipped program, and the crew that flew it.</summary>
    private static (Vessel Vessel, PastField Field, IReadOnlyList<CopyCrew> AsFlown) AFieldACrewFound()
    {
        var vessel = new Vessel();
        var dock = new ExecutorId("dock_a");
        vessel.Commission(dock);
        vessel.PutInHangar(Runs.MinerBuild);
        vessel.PutInHangar(Runs.MinerBuild);
        vessel.Engine.Advance(1);
        Launches.Send(vessel.Engine, dock, Runs.RiftId, 2);
        Missions.AdvanceUntilAllHome(vessel.Engine);
        var field = PastFields.Of(vessel.Engine.Snapshot, Vessel.Catalog)[0];
        var flown = SimulatedTrip.AsFlown(field);
        Assert.That(flown.Select(c => c.Program), Is.All.EqualTo(Runs.NearestRock), "fixture: both flew the shipped program");
        return (vessel, field, flown);
    }

    /// <summary>The shipped program with the lesson's where in its target, as the hints lead to.</summary>
    private static FacilityProgram Taught => Targeting() with { Rules = TaughtRules };

    /// <summary>The shipped program's first rule, then a target that leaves rocks under a bot's load: the lesson's program.</summary>
    private static ProgramRule[] TaughtRules => new[]
    {
        Runs.NearestRock.Rules[0],
        Targeting(new WhereNumber("load", Comparison.GreaterOrEqual, PublisherDemo.BotLoad), new SortBy("distance", SortOrder.Low)).Rules[0],
    };

    /// <summary>
    /// What a simulation tried is asked of the copies it flew (demo shows why spec, Decision 3), so it stays what it was
    /// whatever the bots keep afterwards.
    /// </summary>
    [Test]
    public void ASimulationOfTheTaughtCrew_TriesTheLesson()
    {
        var (_, field, flown) = AFieldACrewFound();
        Assert.That(PublisherDemo.LeavesSmallRocks(Taught), Is.True, "fixture");

        var trip = SimulatedTrip.Fly(field, flown.Select(c => c with { Program = Taught }).ToList(), Vessel.Catalog);

        Assert.That(PublisherDemo.TriesTheLesson(trip), Is.True);
        Assert.That(PublisherDemo.TriesTheLesson(SimulatedTrip.Fly(field, new[] { flown[0] with { Program = Taught } }, Vessel.Catalog)), Is.True,
            "one copy is a crew to a simulation, and every one of it flew the lesson");
    }

    [Test]
    public void ASimulationWithOneCopyOnTheShippedProgram_DoesNot()
    {
        var (_, field, flown) = AFieldACrewFound();

        var mixed = SimulatedTrip.Fly(field, new[] { flown[0] with { Program = Taught }, flown[1] }, Vessel.Catalog);

        Assert.That(PublisherDemo.TriesTheLesson(mixed), Is.False);
    }

    [Test]
    public void ASimulationOfTheCrewAsFlown_DoesNot()
    {
        var (_, field, flown) = AFieldACrewFound();

        Assert.That(PublisherDemo.TriesTheLesson(SimulatedTrip.Fly(field, flown, Vessel.Catalog)), Is.False);
    }

    /// <summary>
    /// The shell's facts are read off the Missions model, which there is none of before its panel first opens, and both
    /// last when the replay closes: a director shown them a frame after CLOSE still ticks.
    /// </summary>
    [Test]
    public void TheShellsFacts_AreReadOffTheMissionsModel_AndLastWhenTheReplayCloses()
    {
        var (vessel, field, flown) = AFieldACrewFound();
        var snapshot = vessel.Engine.Snapshot;
        ShellFacts Facts(MissionMonitorModel? model) => PublisherDemo.Facts(Vessel.Catalog, snapshot, null, model);
        Assert.That(Facts(null), Is.EqualTo(default(ShellFacts)), "no panel has opened yet");

        var missions = new MissionMonitorModel(LaunchPads.Of(snapshot));
        missions.Open(field.Trip, Vessel.Catalog, snapshot);
        Assert.That(Facts(missions), Is.EqualTo(default(ShellFacts)), "a replay opened asks nobody");
        missions.PickLane(1);
        Assert.That(Facts(missions), Is.EqualTo(new ShellFacts(AskedWhy: true)));

        missions.OpenSimulation(SimulatedTrip.Fly(field, flown, Vessel.Catalog), snapshot, Vessel.Catalog);
        Assert.That(Facts(missions), Is.EqualTo(new ShellFacts(AskedWhy: true)), "the crew as flown tries nothing");
        missions.OpenSimulation(SimulatedTrip.Fly(field, flown.Select(c => c with { Program = Taught }).ToList(), Vessel.Catalog), snapshot, Vessel.Catalog);
        missions.OpenSimulation(SimulatedTrip.Fly(field, flown, Vessel.Catalog), snapshot, Vessel.Catalog);
        missions.CloseReplay();

        Assert.That(Facts(missions), Is.EqualTo(new ShellFacts(AskedWhy: true, TriedLesson: true)), "any one of the simulations run will do");
    }

    private static FacilityProgram Shipped(string id) => Vessel.Catalog.Program(new ProgramId(id))!;

    /// <summary>Basic Fighter as a player's copy, its rule Go home turned by <paramref name="turn"/>.</summary>
    private static FacilityProgram GoingHome(Func<IReadOnlyList<RuleStep>, IEnumerable<RuleStep>> turn) => Fights.Fighter with
    {
        Id = new ProgramId("user:5"),
        Rules = Fights.Fighter.Rules.Select(r => r.Name == "Go home" ? r with { Body = turn(r.Body).ToArray() } : r).ToArray(),
    };

    /// <summary>The lesson done the shorter way, which ticks it as well: the first line of Go home taken out.</summary>
    private static FacilityProgram Staying { get; } = GoingHome(body => body.Skip(1));

    private static readonly RuleStep[] Retreats = { new SetTactics(new TacticId("retreat")), new ExitProgram() };

    /// <summary>
    /// The lesson's step is ticked by what a hurt bot does and not by how the program says it (spec, Decision 5), so a player who writes the
    /// same thing another way, or keeps a line for the very end as the shipped Stand Off does, is not told they are wrong.
    /// </summary>
    [Test]
    public void AProgramStaysInTheFight_WhenAHurtBotDoes_HoweverItIsWritten()
    {
        RuleStep Under(int percent) => new Branch(new ArmourIs(Comparison.LessThan, percent), Retreats, null);
        FacilityProgram First(RuleStep step) => GoingHome(body => body.Skip(1).Prepend(step));

        Assert.That(HurtFighter.StaysInTheFight(Fights.Fighter), Is.False, "as it ships");
        Assert.That(HurtFighter.StaysInTheFight(Fights.FleeingUnder(Fights.Fighter, 15)), Is.True, "as the hint says");
        Assert.That(HurtFighter.StaysInTheFight(Staying), Is.True, "the line taken out");
        Assert.That(HurtFighter.StaysInTheFight(First(Under(10))), Is.True);
        Assert.That(HurtFighter.StaysInTheFight(First(Under(15))), Is.True);
        Assert.That(HurtFighter.StaysInTheFight(First(Under(16))), Is.False);
        Assert.That(HurtFighter.StaysInTheFight(First(new Branch(new ArmourIs(Comparison.GreaterOrEqual, 30), new RuleStep[] { new ExitProgram() }, Retreats))), Is.False,
            "the same retreat said the other way round");
        Assert.That(HurtFighter.StaysInTheFight(First(Retreats[0])), Is.False, "at any armour, as nothing after it sets another tactic");
        Assert.That(HurtFighter.StaysInTheFight(Shipped("stand_off")), Is.True, "it goes home under 15 %, and it wins");
    }

    /// <summary>A bot told to fly home when hurt leaves the fight as surely as one told to retreat, and one that then takes an enemy again does not.</summary>
    [Test]
    public void ABotSentToTheCraftWhenHurt_LeavesTheFight()
    {
        RuleStep Under(params RuleStep[] then) => new Branch(new ArmourIs(Comparison.LessThan, 30), then, null);

        Assert.That(HurtFighter.StaysInTheFight(GoingHome(body => body.Skip(1).Prepend(Under(new ReturnToCraft(), new ExitProgram())))), Is.False);
        Assert.That(HurtFighter.StaysInTheFight(GoingHome(body => body.Skip(1).Prepend(Under(new ReturnToCraft())))), Is.True, "Fight, below it, takes a target where there is none");
    }

    [Test]
    public void ASimulationOfTheTaughtCrew_IsTheTry()
    {
        var (_, field) = Fights.Home(Fights.Build, Fights.Build);
        var flown = SimulatedTrip.AsFlown(field);
        bool Tries(params FacilityProgram[] programs) =>
            PublisherDemo.TriesTheFight(SimulatedFights.Fly(field, flown.Zip(programs, (copy, program) => copy with { Program = program }).ToList(), Vessel.Catalog).Trips[0]);

        Assert.That(Tries(Staying, Staying), Is.True);
        Assert.That(Tries(Staying, Fights.Fighter), Is.False, "one copy still runs");
        Assert.That(Tries(Fights.Fighter, Fights.Fighter), Is.False);

        var (_, rocks, miners) = AFieldACrewFound();
        Assert.That(PublisherDemo.TriesTheFight(SimulatedTrip.Fly(rocks, miners, Vessel.Catalog)), Is.False, "a miner has no armour to run at, and no fight");
    }

    [Test]
    public void TheFightsFacts_AreReadOffTheMissionsModel()
    {
        var (engine, field) = Fights.Home(Fights.Build, Fights.Build);
        var missions = new MissionMonitorModel(LaunchPads.Of(engine.Snapshot));
        ShellFacts Facts() => PublisherDemo.Facts(Vessel.Catalog, engine.Snapshot, null, missions);

        missions.Open(field.Trip, Vessel.Catalog, engine.Snapshot);
        missions.PickLane(0);
        Assert.That(Facts(), Is.EqualTo(new ShellFacts(AskedFightWhy: true)));

        var taught = SimulatedTrip.AsFlown(field).Select(copy => copy with { Program = Staying }).ToList();
        missions.OpenSimulation(SimulatedFights.Fly(field, taught, Vessel.Catalog).Trips[0], engine.Snapshot, Vessel.Catalog);
        missions.CloseReplay();
        Assert.That(Facts(), Is.EqualTo(new ShellFacts(AskedFightWhy: true, TriedFight: true)));
    }

    /// <summary>
    /// The fight that ends the lesson is one flown on the player's own changed program that brought scrap home, wherever the swarm was: after a fight
    /// won, the next scan may find another kind of place (spec, Decision 6).
    /// </summary>
    [Test]
    public void ATaughtFight_IsOneThatLandedScrap_OnAProgramThatStays()
    {
        var world = new Vessel().Engine.Snapshot;
        var freighter = Vessel.Catalog.Stratum(new StratumId("lost_freighter"))!;
        MissionState Flown(StratumDefinition site, Func<FieldRun, bool> which, params FacilityProgram[] programs)
        {
            var run = Enumerable.Range(1, 60).Select(seed => FieldRun.Of(site, Runs.Dock, Fights.Crew(programs), Vessel.Catalog, (ulong)seed)).First(which);
            return Fights.Over(run) with { Site = site.Id, Crew = programs };
        }

        bool Taught(MissionState trip) => PublisherDemo.TaughtFights(world with { Missions = new[] { trip } }).Any();
        bool Paid(FieldRun run) => run.LandedScrap;

        Assert.That(Taught(Flown(Fights.Site, Paid, Staying, Staying)), Is.True);
        Assert.That(Taught(Flown(freighter, Paid, Staying, Staying)), Is.True);
        Assert.That(Taught(Flown(Fights.Site, run => !run.Lost && !run.LandedScrap, Fights.Fighter, Fights.Fighter) with { Crew = new[] { Staying, Staying } }), Is.False, "nothing landed");
        Assert.That(Taught(Flown(Fights.Site, Paid, Fights.Fighter, Fights.Fighter)), Is.False, "a fight won on the shipped program");
        Assert.That(Taught(Flown(Fights.Site, Paid, Staying, Fights.Fighter)), Is.False, "half a crew");
        Assert.That(Taught(Flown(Fights.Site, Paid, Shipped("stand_off"), Shipped("stand_off"))), Is.False, "a program that stays, and nobody wrote it");
        Assert.That(Taught(Flown(Fights.Site, Paid, Staying, Staying) with { Phase = MissionPhase.Inbound }), Is.False, "not home yet");
    }

    /// <summary>Two fighters are taught by one program or by two of the player's, and one still on a shipped program is not.</summary>
    [Test]
    public void EveryFighterAboardKeepsAProgramOfThePlayers_OrNoneCounts()
    {
        var vessel = new Vessel();
        vessel.PutInHangar(Fights.Build);
        vessel.PutInHangar(Fights.Build);
        vessel.Engine.Advance(1);
        var written = ((CommandAccepted)vessel.Engine.Execute(new AddProgram(ProgramFor.OfPurpose(Fights.Fighting), "Stay", Staying.Rules))).Program!.Value;
        IEnumerable<ProgramId> Own() => PublisherDemo.OwnFighterPrograms(vessel.Engine.Snapshot).Select(p => p.Id);

        Assert.That(Own(), Is.Empty);
        Give(vessel.Engine, 1, written);
        Assert.That(Own(), Is.Empty, "the other still runs");
        Give(vessel.Engine, 2, written);
        Assert.That(Own(), Is.EqualTo(new[] { written }));
    }
}
