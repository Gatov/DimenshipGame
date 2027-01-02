using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Robotics;
using Dimenship.ShellModel.Story;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// The publisher demo's beats (<c>2026-12-19-demo-wins-mara-over-design.md</c>, Decision 1): the one demo-specific part
/// of the director (D5), which owns no story of its own. The start screen's Campaign opens it, for a player as for a
/// presenter, and Sandbox never does, so a player who wants the vessel without the script has a door of their own.
/// <para>
/// Every objective reads the snapshot, so it ticks from what the vessel did and not from a button
/// the player presses to say so; Mara's reply alone also needs the tick the lead went to her. The
/// ids it names are carried here as strings, as
/// <c>PowerCard</c>'s sink is, because this project names no content tree: a rename in content
/// fails the play-through test, which is where it should fail.
/// </para>
/// <para>
/// The intro, the lawyer's words, the lead and Mara's reply are the story's, and
/// <c>docs/design/story.md</c> is where they are written and changed first: a sentence here is a copy
/// of one there, so the story cannot drift into code that nobody reads as a story. Mara is met in three
/// chats, which are not copied here either: the beats read <see cref="StoryChats"/>, whose first one a
/// campaign with story locks shows too.
/// </para>
/// <para>
/// <c>automate_pad</c> teaches the first program a player writes (<c>2026-12-20-first-program-lesson-design.md</c>). It
/// stands straight after the first UNLOAD TO HOLD, because the shortest useful program there is does that press, and a player
/// who has just made it wants to be rid of it. It asks <c>if this carries cargo</c> first, so the first program a player
/// writes already looks before it acts. The wait for Mara then shows it working: its trips unload by themselves.
/// </para>
/// <para>
/// <c>fix_fighters</c> teaches the second (<c>2026-12-30-pgc-demo-fights-design.md</c>, Decision 5): a fight is lost, the replay says which rule sent the
/// bots home, twenty simulated swarms say what the rule costs, and the crew that flies with its number lowered wins. It is the concept of the game in one sequence:
/// <i>I cannot go there, so I send machines; they fail; I find out why; I fix it.</i> It runs why, change, try, fly
/// (<c>2026-12-27-demo-shows-why-and-tries-it-design.md</c>). Two of those steps are suggested and never hold the beat, because a tool is offered and a
/// lesson is required, and they tick on what only the shell knows (<see cref="Facts"/>).
/// </para>
/// <para>
/// The path is a straight line. <c>watch</c> sends the evidence bot out with its uploaded mission, the
/// mission always succeeds, and its recording is the <c>lead</c>. The demo once asked for a program
/// there, let it fail and had the presenter fix it; evidence missions are pre-coded now, so the
/// demo's high point is the recording and what it does for the case.
/// </para>
/// <para>
/// After it the demo waits on Mara. <c>lead</c> is the recording, and
/// its button, SUBMIT TO MARA, is a confirmation and never a choice: a lead is never a guess. The
/// director remembers the tick it was pressed. <c>answer</c> is what she says to it at once, that it is
/// no evidence but she can ask. <c>prepare</c> has the ship work while she checks: the computer scans, the miner flies and a second fighter is
/// copied, all at once. <c>ship_wreck</c> is the fight, and <c>fix_fighters</c> spends the rest of the wait and holds her reply,
/// which arrives <see cref="ReplyLagTicks"/> after the lead whatever the player has done. In <c>reply</c>
/// she takes the case, and the demo ends on it, because being believed is what the demo was for: her wait frames the fights and none stands after it.
/// </para>
/// <para>
/// <b>None of the fights can fail for good</b> (computer scans spec, Decision 11): a crew that is lost is built again, from metal the safe Rift always
/// has, and another scan finds another place. Nor does a fight that was won end the lesson before it began: the briefing says so in other words
/// (<see cref="Beat.OtherBodies"/>), and the rule costs a crew seven fights in the simulation's twenty.
/// </para>
/// <para>
/// The campaign goes on past it, into the month before the first hearing (<c>docs/design/story.md</c> section 3.6, item 1). <c>second_miner</c> asks for the
/// slow trip of two that <c>tune_miners</c> explains and mends (<c>2026-12-24-demo-teaches-the-miners-design.md</c>, Decision 3), and in
/// <c>share_field</c> the miners, who leave the small rocks and still split a large one, learn to prefer a rock nobody has taken (mining bot programs
/// spec, Decision 10). The publisher's demo reaches none of them: <see cref="DemoEnds"/> is the reply, and the checkpoints, the playthrough's demo run and
/// the rehearsal's autopilot all stop there (<see cref="DemoIsOver"/>).
/// </para>
/// </summary>
public static class PublisherDemo
{
    private const string Dock = "dock_a";
    private const string DockHold = "dock_a_hold";
    private static readonly PurposeId Mining = new("mining");
    private static readonly PurposeId Evidence = new("evidence");
    private static readonly PurposeId Combat = new("combat");
    private const string ShallowRift = "shallow_rift";
    private const string NativeDayBehind = "native_day_behind";
    private const string ShipWreck = "ship_wreck";
    private const string MatterMix = "matter_mix";

    // The lesson's two hints, each shown under its step and both together behind the briefing's HINT. Declared above the
    // beats, and constants, so the briefing cannot tell the player another way than the checklist does.
    private const string OwnProgramHint = "Press PROGRAM: EMPTY on the pad, then + ADD RULE.";
    // The second says where a rule comes from too: the first step ticks on any program of the player's, and one copied
    // by CLONE, or whose rule was taken out again, has none to drag into.
    private const string UnloadHint = "Drag IF this carries cargo into the rule (+ ADD RULE makes one), drag UNLOAD this into the IF, then press APPLY.";

    // The campaign's two lessons for the miners (demo teaches the miners spec, Decision 3; mining bot programs spec, Decision 10), which share their first hint and their last. Shown as the pad lesson's
    // are: each under its step, and all of a lesson's behind HINT.
    private const string OwnMinerHint = "On Programs, pick Mining rocks under BOTS and change a block: that makes your copy, and the miners in the hangar keep it.";
    private const string LoadHint = "Drag WHERE into the target above SORT BY, set it to load >= 1600 kg, then press APPLY.";
    private const string LocksHint = "Drag SORT BY into the target above distance, set it to locks, low first, then press APPLY.";
    private const string TwoMinersHint = "LAUNCH with two bots. Each flies the program it keeps.";

    // The miners' two tools (demo shows why spec, Decision 2). The second names Central Computing too, whose SIMULATE opens
    // the setup on the latest field, so it is true with no replay open.
    private const string AskWhyHint = "On EVENTS, press REPLAY on the trip's line. Then press a mark on a bot's lane, or the lane.";
    private const string TryItHint = "Press SIMULATE, under the replay or on Central Computing, then RUN SIMULATION. Nothing is sent.";

    // The flags the wait records: the scan's, which the computer names, and the fight's, which its site does.
    private const string ScanFlag = "recon";
    private const string FightFlag = "ship_wreck";

    // The fights' hints (2026-12-30-pgc-demo-fights-design.md, Decisions 3 and 5), shown as the others' are.
    private const string ScanHint = "Click Central Computing and press SCAN FOR SITES.";
    private const string ScanWaitsHint = "The scan uses micro-cores nothing else needs. If it waits, hold an order.";
    private const string OneMinerHint = "LAUNCH on Launch Pad 1: MINING, the Shallow Rift, one bot.";
    private const string CopyFighterHint = "Open Robotics and press your fighter in the list, then CREATE COPY, ASSEMBLE and CONFIRM ASSEMBLE.";
    private const string FightHint = "LAUNCH to COMBAT with both. If the coordinates have run out, scan again.";
    private const string AskFightHint = "On EVENTS, press REPLAY on the fight's line. Then press the lane of the bot that left first, where it turns back.";
    private const string OwnFighterHint = "On Programs, pick Fighting drones under BOTS and change a block: that makes your copy, and the fighters in the hangar keep it.";
    private const string StayHint = "In IF armour is < 30 %, type 15 over the 30, then press APPLY.";
    private const string TryFightHint = "Press SIMULATE, then RUN SIMULATION. Nothing is sent.";
    private const string FightAgainHint = "LAUNCH to COMBAT with both. If a part is broken, press REPAIR on Robotics first. If nobody comes home, build again and scan again.";

    // What the lesson's briefing says after its first sentences, which are of the fight just flown.
    private const string TheLogsSay = "I was not there. But every bot keeps a log, and it says which of my rules it followed.";

    // Where the steps are done, for the button on the briefing and the tracker (Objective.Screen).
    private static readonly StepScreen OnThePad = new(StepScreenKind.LaunchPad);
    private static readonly StepScreen InRobotics = new(StepScreenKind.Robotics);
    private static readonly StepScreen InThePadsProgram = new(StepScreenKind.Programs, Facility: new ExecutorId(Dock));
    private static readonly StepScreen InTheMinersProgram = new(StepScreenKind.Programs, Purpose: Mining);
    private static readonly StepScreen InTheFightersProgram = new(StepScreenKind.Programs, Purpose: Combat);
    private static readonly StepScreen OnTheComputer = new(StepScreenKind.CentralComputing);

    /// <summary>
    /// The last beat the publisher's demo shows: Mara's reply. The campaign goes on to <c>second_miner</c> and the miners' lessons
    /// after it, but a presenter, the rehearsal's autopilot and the demo's checkpoints all stop here.
    /// </summary>
    public const string DemoEnds = "reply";

    /// <summary>
    /// Whether the lesson of the fight waits for the second fight. False makes its two steps, the scan and the crew home with scrap, suggested, so
    /// the beat ends on the twenty swarms and Mara's reply: about 45 seconds of a demo that runs over ten minutes, for the win on screen
    /// (<c>2026-12-30-pgc-demo-fights-design.md</c>, Decision 12).
    /// </summary>
    public const bool SecondFightRequired = true;

    /// <summary>How many of <see cref="Beats"/> are the publisher's demo, the first of them up to <see cref="DemoEnds"/>.</summary>
    public static int DemoBeatCount => Beats.Select(b => b.Id).ToList().IndexOf(DemoEnds) + 1;

    /// <summary>
    /// Whether the publisher's demo is over: the director has gone past <see cref="DemoEnds"/>, or finished. The overlay's
    /// glance reads it as finished, so the autopilot ends its rehearsal there and the presenter's closing beat is the
    /// reply, whatever the campaign does after it.
    /// </summary>
    public static bool DemoIsOver(DemoDirector director)
    {
        ArgumentNullException.ThrowIfNull(director);
        return director.Stage == DirectorStage.Finished || director.Index >= DemoBeatCount;
    }

    /// <summary>The beats, in the order the director walks them.</summary>
    public static IReadOnlyList<Beat> Beats { get; } = new[]
    {
        Plate("intro", new[]
        {
            "I was still building the Dimenship when my AI cut in: Elias Varn was dead \u2014 a rival's engineer, once a friend \u2014 and every record said I killed him.",
            "Enforcement was already on its way. It gave me four minutes.",
            "I had one way out. I shifted \u2014 out of the world, into the void of a distant stratum, where I get a month for every day at home.",
            "Here I can think. I can plan. I can't go back \u2014 but my machines can.",
        }, "demo/intro_1.svg", "demo/intro_2.svg", "demo/intro_3.svg", "demo/intro_4.svg"),

        Directive(1, "build_pad", "Build the first Launch Pad",
            new[]
            {
                "The Dimenship left unfinished. At home, gravity made every hull section a crane job, and each one took weeks. Out here they weigh nothing, and the machinery aboard can finish the work.",
                "First the essentials: a Launch Pad, because nothing leaves without one. One mining bot was finished before I ran. It is waiting in the hangar.",
            },
            new[] { new Objective("Launch Pad 1 is built", d => Built(d.Snapshot, Dock), Screen: OnThePad) },
            "Select the dark Launch Pad 1 slot on the base graph and press BUILD in the inspector.",
            "demo/launch_pad.svg"),

        Directive(2, "rift", "Send it to the Shallow Rift",
            new[]
            {
                "Launch the bot to the Shallow Rift and bring the Matter Mix into the hold.",
                "No picture reaches me from out there, only the bots' logs. The monitor redraws the trip from them.",
            },
            new[]
            {
                new Objective("The bot is in the hangar", d => InHangar(d.Snapshot, Mining), Screen: OnThePad),
                new Objective("Launched to the Shallow Rift", d => d.Snapshot.Missions.Any(m => m.Site.Value == ShallowRift), Screen: OnThePad),
                new Objective("The craft is home", d => RiftDelivered(d.Snapshot)),
                new Objective("The Matter Mix is in the hold", d => RiftDelivered(d.Snapshot) && Stock(d.Snapshot, DockHold, MatterMix) == 0, Screen: OnThePad),
            },
            "Select Launch Pad 1 and press LAUNCH. On the screen choose MINING and the Shallow Rift, then CONFIRM LAUNCH. When the craft is home press UNLOAD TO HOLD.",
            "missions/scenes/shallow_rift.svg"),

        Directive(3, "automate_pad", "Teach the pad to unload itself",
            new[] { "Do I have to do this every time? Maybe I should automate it. The pad can run a program." },
            new[]
            {
                new Objective("Launch Pad 1 runs a program of yours", d => WrittenProgram(d.Snapshot, Dock) is not null, Hint: OwnProgramHint, Screen: InThePadsProgram),
                new Objective("It unloads the pad when there is cargo", d => UnloadsItself(d.Snapshot, Dock), Hint: UnloadHint, Screen: InThePadsProgram),
            },
            $"{OwnProgramHint} {UnloadHint}",
            "demo/launch_pad.svg"),

        Chat("lawyer", StoryChats.Lawyer) with { RecordsFlags = new[] { LawyerRequest.Flag } },

        Directive(4, "evidence_bot", "Assemble an evidence bot (a Surveyor for Story missions)",
            new[]
            {
                "She won't take my word. But one stratum runs a day behind home, and there that night hasn't happened yet. A machine of mine could be in that corridor at 02:14 and film who really walks it.",
                "The frame comes with nothing to film with, nothing to hold it up and nothing to hide it. Fit the camera, the hover engine that carries it, and the camouflage that makes it pass for a ceiling light, then have the factory make it.",
            },
            new[]
            {
                new Objective("The camera is fitted", d => d.CameraFitted, Screen: InRobotics),
                new Objective("The hover engine is fitted", d => d.Facts.HoverEngineFitted, Screen: InRobotics),
                new Objective("The camouflage is fitted", d => d.Facts.CamouflageFitted, Screen: InRobotics),
                new Objective("An evidence bot is assembled", d => Assembled(d.Snapshot, Evidence), Screen: InRobotics),
            },
            "Open Robotics and press NEW BOT, then SURVEYOR. Press the TOOL box and fit the High-Res Evidence Camera, the THRUSTER box and fit the Hover Engine, then the DEFENSE box and fit the Camouflage. Then press ASSEMBLE and CONFIRM ASSEMBLE.",
            BotArt.Picture(new ItemId("surveyor"), new FittingId("high_res_evidence_camera"))),

        Directive(5, "watch", "Watch the night again",
            new[] { "A stratum a day behind home still has the night Varn died to come. Send the evidence bot to watch the corridor outside his lab, and bring the craft home. The bot will hang there as one more ceiling light from 01:59 to 02:29." },
            new[]
            {
                new Objective("The evidence bot is in the hangar", d => InHangar(d.Snapshot, Evidence), Screen: OnThePad),
                new Objective("Launched to the Native Strata · a day behind", d => CorridorTrips(d.Snapshot).Any(), Screen: OnThePad),
                new Objective("The craft is home", d => CorridorTrips(d.Snapshot).Any(m => m.Phase == MissionPhase.Delivered)),
            },
            "Select Launch Pad 1 and press LAUNCH. On the screen choose INVESTIGATION and NATIVE STRATA \u00b7 A DAY BEHIND, then CONFIRM LAUNCH.",
            "missions/scenes/native_day_behind.svg"),

        Plate("lead", new[]
        {
            "In a stratum a day behind home, my bot watched that night again: Ruta Lind walked the corridor at 02:14, alone, and wedged the stairwell door open with her mop. Mara can ask her how she got through.",
        }, "demo/corridor.svg") with { CloseText = "SUBMIT TO MARA", SubmitsLead = true },

        Chat("answer", StoryChats.Answer),

        // Its first step is a scan under way or one that has ended, so that a player whose scan is over before the next look has done it.
        Directive(6, "prepare", "While Mara checks",
            new[] { "Her answer takes time at home, and far more of it here. So the ship works. The miner can fly again, and Central Computing can search the news of a faster stratum for a ship that was lost. If it finds one, I want two armed bots, and I have one." },
            new[]
            {
                new Objective("Central Computing is scanning", d => d.Snapshot.Computer?.Scan is not null || Found(d.Snapshot), Hint: ScanHint, Screen: OnTheComputer),
                new Objective("The miner is sent out again", d => RiftTrips(d.Snapshot, d.LeadSubmittedAt).Any(), Hint: OneMinerHint, Screen: OnThePad),
                new Objective("Two bots carry a weapon", d => Fighters(d.Snapshot) >= CrewOfTwo, Hint: CopyFighterHint, Screen: InRobotics),
                new Objective("A ship wreck is found", d => Found(d.Snapshot), Hint: ScanWaitsHint),
                new Objective("The craft is home", d => RiftTrips(d.Snapshot, d.LeadSubmittedAt).Any(m => m.Phase == MissionPhase.Delivered)),
            },
            $"{ScanHint} {OneMinerHint} {CopyFighterHint}",
            BotArt.Picture(new ItemId("hauler"), new FittingId("pulse_gun_mk1"))) with { RecordsFlags = new[] { ScanFlag, FightFlag } },

        Directive(7, "ship_wreck", "Take the ship wreck",
            new[] { "A small ship that never had a crew, and its own drones guard it. There is metal in them. Send both fighters." },
            new[]
            {
                new Objective("The fighters are sent to the ship wreck", d => WreckTrips(d.Snapshot).Any(), Hint: FightHint, Screen: OnThePad),
                new Objective("The craft is home", d => WreckTrips(d.Snapshot).Any(m => m.Phase == MissionPhase.Delivered)),
            },
            FightHint,
            "missions/scenes/ship_wreck.svg"),

        Directive(8, "fix_fighters", "Find out why they ran",
            new[] { $"One drone was left, and they came home with nothing. {TheLogsSay}" },
            new[]
            {
                new Objective("Central Computing scans for another place to fight", d => Scanned(d.Snapshot), Suggested: !SecondFightRequired, Hint: ScanHint, Screen: OnTheComputer),
                new Objective("See why they came home", d => d.Facts.AskedFightWhy, Suggested: true, Hint: AskFightHint),
                new Objective("Every fighter keeps a program of yours", d => OwnFighterPrograms(d.Snapshot).Count > 0, Hint: OwnFighterHint, Screen: InTheFightersProgram),
                new Objective("It fights on down to 15 % armour", d => FightersTaught(d.Snapshot), Hint: StayHint, Screen: InTheFightersProgram),
                new Objective("Try it on twenty swarms", d => d.Facts.TriedFight, Suggested: true, Hint: TryFightHint),
                new Objective("A crew comes home with scrap", d => TaughtFights(d.Snapshot).Any(), Suggested: !SecondFightRequired, Hint: FightAgainHint, Screen: OnThePad),
                new Objective("Mara's reply arrives", ReplyArrived, Awaited: true),
            },
            $"{ScanHint} {AskFightHint} {OwnFighterHint} {StayHint} {TryFightHint} {FightAgainHint}",
            "missions/scenes/ship_wreck.svg") with
            {
                OtherBodies = new[]
                {
                    new BodyWhen(s => LastFight(s) is { } run && FightBill.IsWon(run), new[]
                    {
                        "They won. But one of my rules sends a bot home as soon as its armour is low, and the next swarm may be bigger. Before I trust them with it, I want to see what that rule costs.",
                    }),
                    new BodyWhen(s => LastFight(s) is { LandedScrap: true }, new[] { $"They came home early. {TheLogsSay}" }),
                    new BodyWhen(s => LastFight(s) is { } run && DronesLeft(run) != 1, new[] { $"They came home with nothing. {TheLogsSay}" }),
                },
            },

        Chat("reply", StoryChats.Reply),

        // The campaign goes on past the demo's end (DemoEnds): the month before the first hearing, Story section 3.6, item 1.
        Directive(9, "second_miner", "Send two miners to the Rift",
            new[] { "Mara has the case, and the hearing is a month away out here. Metal is what I can make of a month. Build a second miner and send both to the Rift." },
            new[]
            {
                new Objective("A second extraction bot is assembled", d => Miners(d.Snapshot) >= 2, Screen: InRobotics),
                new Objective("Two bots sent to the Shallow Rift", d => CrewTrips(d.Snapshot, d.LeadSubmittedAt).Any(), Screen: OnThePad),
                new Objective("The craft is home", d => CrewTrips(d.Snapshot, d.LeadSubmittedAt).Any(m => m.Phase == MissionPhase.Delivered)),
            },
            "Open Robotics and press your miner in the list, then CREATE COPY, ASSEMBLE and CONFIRM ASSEMBLE. Then LAUNCH on Launch Pad 1: MINING, the Shallow Rift, put a bot in bay 2, CONFIRM LAUNCH.",
            "demo/launch_pad.svg"),

        Directive(10, "tune_miners", "Teach the miners to leave small rocks",
            new[] { "Two miners should have been quicker than that. Play the trip again and ask a bot why it flew where it did. A bot carries 1,600 kg: teach them to leave any rock that holds less, and try it on the same rocks before you send them." },
            new[]
            {
                new Objective("See why the last trip was slow", d => d.Facts.AskedWhy, Suggested: true, Hint: AskWhyHint),
                new Objective("Every miner keeps a program of yours", d => OwnMinerPrograms(d.Snapshot).Count > 0, Hint: OwnMinerHint, Screen: InTheMinersProgram),
                new Objective("It leaves rocks too small to fill a bot", d => MinersTaught(d.Snapshot, LeavesSmallRocks), Hint: LoadHint, Screen: InTheMinersProgram),
                new Objective("Try it on the same rocks", d => d.Facts.TriedLesson, Suggested: true, Hint: TryItHint),
                new Objective("Two miners fly it and come home", d => FullLoadTrips(d.Snapshot).Any(m => m.Phase == MissionPhase.Delivered), Hint: TwoMinersHint, Screen: OnThePad),
            },
            $"{AskWhyHint} {OwnMinerHint} {LoadHint} {TryItHint} {TwoMinersHint}",
            "missions/scenes/shallow_rift.svg"),

        Directive(11, "share_field", "Teach the miners to share the field",
            new[] { "The miners leave the small rocks now, but both still go for the same one. When it runs out under them they split what is left, and each flies home part empty. One should look for a rock nobody has taken." },
            new[]
            {
                new Objective("Every miner keeps a program of yours", d => OwnMinerPrograms(d.Snapshot).Count > 0, Hint: OwnMinerHint, Screen: InTheMinersProgram),
                new Objective("It prefers a rock nobody has taken", d => MinersTaught(d.Snapshot, PrefersFreeRocks), Hint: LocksHint, Screen: InTheMinersProgram),
                new Objective("Two miners fly it", d => SharedFieldTrips(d.Snapshot).Any(m => m.Phase == MissionPhase.Delivered), Hint: TwoMinersHint, Screen: OnThePad),
            },
            $"{OwnMinerHint} {LocksHint} {TwoMinersHint}",
            "missions/scenes/shallow_rift.svg"),
    };

    /// <summary>
    /// How long Mara takes to answer, in ticks from the press of SUBMIT TO MARA (demo design,
    /// Decision 6). Her clock and not the player's: the reply comes whatever the vessel has done, and
    /// it is tuned so that a presenter who says the words of the sheet brings the taught crew home before it, and the report of the won fight is read
    /// before the glass rises over it. A constant and not a site's or a
    /// scenario's, because the wait exists only in the demo; the campaign's lag is the evidence spec's, not yet built.
    /// <para>
    /// Measured on the playthrough (<see cref="DemoPlaythrough"/>): the lead goes in at tick 1055 and the second fight's crew is home at 1908, 853 on. A
    /// presenter adds <see cref="PresenterTicks"/> (820), so 853 plus 820 leaves 27 to spare of 1700, which is 340 seconds at the demo's ×5
    /// and much of it fast-forwarded: a quicker presenter presses F8 once the report is read. A slower one gets her reply during the trip: its line ticks, and
    /// the glass waits for the craft, since the trip is a step of the same beat. A content change that moves the gap moves this by hand, and
    /// <c>ThePlaythrough_BringsTheTaughtCrewHome_BeforeMarasReply</c> fails until it does.
    /// </para>
    /// </summary>
    public const long ReplyLagTicks = 1700;

    /// <summary>
    /// The ticks a presenter spends between SUBMIT TO MARA and the end of the second fight's report that the playthrough does not: her answer, three briefings,
    /// three beats' presses, the replay and the simulation, with the clock at the demo's ×5, less what is hidden behind a scan or a trip. It is measured at
    /// <c>PresenterPace.Talk</c>, the slowest pace the demo is presented at. Set by one who only reads, her reply covers the report as it is being talked about.
    /// </summary>
    public const long PresenterTicks = 820;

    /// <summary>
    /// Whether Mara has answered: <see cref="ReplyLagTicks"/> have passed since the lead was submitted.
    /// It lasts once it holds, as every objective must, because time only moves forward; and it is
    /// false before the lead, so no snapshot can reach her reply without SUBMIT TO MARA.
    /// </summary>
    public static bool ReplyArrived(DemoState state) =>
        state.LeadSubmittedAt is { } submitted && state.Snapshot.Tick >= submitted + ReplyLagTicks;

    /// <summary>
    /// Whether an evidence bot has its camera (bot equipment spec, Decision 12): in the draft on the Robotics screen, in a bot
    /// ordered, or in one the vessel has, wherever it is. The draft is what ticks the line as the player fits the camera, and a
    /// tick is kept from then on (<see cref="DemoDirector.Observe"/>). The order and the bot are for a director that starts or is
    /// restored with ASSEMBLE already pressed: there is no draft then, and the line would ask for a camera that is in.
    /// <para>
    /// A function of its own and not the objective's, because the <paramref name="draft"/> is the screen's and no snapshot has
    /// it. By the tool's purpose, as every line that asks for a bot is, so a camera does it on whatever frame takes one.
    /// </para>
    /// </summary>
    public static bool CameraFitted(ContentCatalog catalog, WorldSnapshot snapshot, BotDesign? draft)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(snapshot);
        return (draft is not null && BotReading.PurposeOf(catalog, draft.Build) == Evidence)
            || BotOrder.UnderWay(snapshot, catalog, Evidence)
            || snapshot.Bots.Any(b => b.Purpose == Evidence);
    }

    /// <summary>
    /// Whether an evidence bot has its camouflage (camouflage spec, Decision 7), read off the draft, an order and the roster as
    /// <see cref="CameraFitted"/> is.
    /// </summary>
    public static bool CamouflageFitted(ContentCatalog catalog, WorldSnapshot snapshot, BotDesign? draft) =>
        Carries(catalog, snapshot, draft, reading => reading.HasCamouflage);

    /// <summary>The same of its hover engine (frame sizes spec, Decision 8), which the corridor asks for as it does the camouflage.</summary>
    public static bool HoverEngineFitted(ContentCatalog catalog, WorldSnapshot snapshot, BotDesign? draft) =>
        Carries(catalog, snapshot, draft, reading => reading.Hovers);

    /// <summary>
    /// Whether an evidence bot carries a part. The draft's need not have its camera yet, since the player may fit them in any order.
    /// <para>
    /// A bot of the roster counts once it is back from the factory. One made without the part has already ticked the line that asks for a
    /// bot, so this is the line its refit ends the beat by, and the next beat must not open on a bot that is still away.
    /// </para>
    /// </summary>
    private static bool Carries(ContentCatalog catalog, WorldSnapshot snapshot, BotDesign? draft, Func<BotReading, bool> part)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(snapshot);
        return (draft is not null && part(BotReading.Of(catalog, draft.Build)))
            || BotOrder.UnderWay(snapshot, Fitted)
            || snapshot.Bots.Any(b => b.Factory is null && Fitted(b.Build));

        bool Fitted(BotBuild build) => BotReading.Of(catalog, build) is var reading && reading.Purpose == Evidence && part(reading);
    }

    /// <summary>
    /// The shell's facts for the director (demo shows why spec, Decision 3), read off the Robotics draft and the Missions
    /// model, which is null before its panel first opens: nothing was asked or tried on a screen nobody has seen. The
    /// overlay, the fast-forward and the playthrough all read them here, so none can tick a line the others do not.
    /// <para>
    /// Each lasts once it holds, which the director requires of every step: the model remembers both for as long as its
    /// world is open, and a jump, which opens another world with another model, forgets both. Whether a simulation
    /// tried the lesson is asked of the trips that were run and never of what the bots keep now: a simulation of the
    /// shipped crew, run before the edit, would otherwise tick the step as soon as the bots were taught.
    /// </para>
    /// </summary>
    public static ShellFacts Facts(ContentCatalog catalog, WorldSnapshot snapshot, BotDesign? draft, MissionMonitorModel? missions) =>
        new(CameraFitted(catalog, snapshot, draft), HoverEngineFitted(catalog, snapshot, draft), CamouflageFitted(catalog, snapshot, draft),
            missions?.AskedACrewWhy == true, Tried(missions, TriesTheLesson), missions?.AskedAFightWhy == true, Tried(missions, TriesTheFight));

    /// <summary>
    /// Whether any simulation run tried a lesson. The overlay asks on every frame of every beat, so with none run
    /// nothing is made to ask it.
    /// </summary>
    private static bool Tried(MissionMonitorModel? missions, Func<SimulatedTrip, bool> tries) =>
        missions is { Simulated.Count: > 0 } && missions.Simulated.Any(tries);

    /// <summary>
    /// Whether a simulated trip tried the miners' lesson (demo shows why spec, Decision 2): it has a crew, and every copy
    /// flew a program that <see cref="LeavesSmallRocks"/>. One copy on the shipped program beside a taught one is the
    /// old fault half mended, and its time says nothing of the program the real crew is about to fly.
    /// </summary>
    public static bool TriesTheLesson(SimulatedTrip trip)
    {
        ArgumentNullException.ThrowIfNull(trip);
        return trip.Crew.Count > 0 && trip.Crew.All(copy => LeavesSmallRocks(copy.Program));
    }

    /// <summary>
    /// Whether a simulated trip tried the fight's lesson (<c>2026-12-30-pgc-demo-fights-design.md</c>, Decision 5): it is one of twenty swarms, and
    /// every copy flew a program that stays in the fight (<see cref="HurtFighter"/>).
    /// </summary>
    public static bool TriesTheFight(SimulatedTrip trip)
    {
        ArgumentNullException.ThrowIfNull(trip);
        return trip.Fights is not null && trip.Crew.Count > 0 && trip.Crew.All(copy => HurtFighter.StaysInTheFight(copy.Program));
    }

    private static Beat Plate(string id, string[] body, params string[] art) =>
        new(id, BeatKind.Plate, "", "", body, Array.Empty<Objective>(), null, art);

    /// <summary>
    /// A chat's beat. The drawing is named on the beat too, as every other beat's is, so one rule checks every drawing
    /// the demo shows (<c>EveryBeatsArt_IsShippedLineArtThatTraces</c>).
    /// </summary>
    private static Beat Chat(string id, StoryChat chat) =>
        new(id, BeatKind.Chat, "", "", Array.Empty<string>(), Array.Empty<Objective>(), null, new[] { StoryArt.PathOf(chat.Art) }, Chat: chat);

    private static Beat Directive(int number, string id, string title, IReadOnlyList<string> body, IReadOnlyList<Objective> objectives, string hint, string art) =>
        new(id, BeatKind.Directive, $"DIRECTIVE {number}", title, body, objectives, hint, new[] { art });

    /// <summary>A director for the demo: the one place the shell, the playthrough and the recorder get theirs, so none of them can walk another list.</summary>
    public static DemoDirector CreateDirector() => new(Beats);

    /// <summary>
    /// The programs the miners aboard keep, when every one of them keeps one the player wrote (bots are individuals spec,
    /// Decision 7), and none while any keeps a shipped one or there is no miner. Wherever each is: a miner away on the
    /// shipped program has still to be taught. What a new bot starts on does not count, because nobody flies it yet.
    /// </summary>
    private static IReadOnlyList<FacilityProgram> OwnMinerPrograms(WorldSnapshot snapshot) => OwnPrograms(snapshot, Mining);

    /// <summary>The programs the fighters aboard keep, by the miners' rule: the player's own, of every fighter, or none.</summary>
    public static IReadOnlyList<FacilityProgram> OwnFighterPrograms(WorldSnapshot snapshot) => OwnPrograms(snapshot, Combat);

    private static IReadOnlyList<FacilityProgram> OwnPrograms(WorldSnapshot snapshot, PurposeId purpose)
    {
        var kept = snapshot.Bots.Where(b => b.Purpose == purpose).Select(b => b.Program).Distinct().ToList();
        return kept.All(id => id is { IsWritten: true })
            ? kept.Select(id => snapshot.Program(id!.Value)).OfType<FacilityProgram>().ToList()
            : Array.Empty<FacilityProgram>();
    }

    /// <summary>Whether every miner aboard keeps a program of the player's that has learned the <paramref name="lesson"/>.</summary>
    private static bool MinersTaught(WorldSnapshot snapshot, Func<FacilityProgram, bool> lesson) =>
        OwnMinerPrograms(snapshot) is { Count: > 0 } programs && programs.All(lesson);

    /// <summary>
    /// Whether a program's TARGET prefers a rock nobody has taken (target picker spec, Decision 4): a <c>target</c>
    /// anywhere in it whose first sort is <c>locks</c>, low first, or that keeps only free rocks by a where on locks that
    /// lets a rock through at 0 and at no count above, as <c>where locks &lt; 1</c> and <c>where locks = 0</c> do. A sort
    /// on locks below another only breaks that one's ties, so it does not count. Anywhere and not only first, as the pad
    /// lesson takes <c>unload this</c> under an <c>if</c>: a lesson that refused a more careful program would teach that
    /// it was wrong.
    /// </summary>
    public static bool PrefersFreeRocks(FacilityProgram program) =>
        ProgramPath.Any(program.Rules, step => step is SetTarget target
            && (target.Stages.OfType<SortBy>().FirstOrDefault() is { Property: "locks", Order: SortOrder.Low }
                || target.Stages.Any(stage => stage is WhereNumber { Property: "locks" } locks
                    && RuleRunner.Compares(0, locks.Compare, locks.Amount)
                    && !Enumerable.Range(1, ProgramCheck.MostLocks).Any(n => RuleRunner.Compares(n, locks.Compare, locks.Amount)))));

    /// <summary>What a miner on the Hauler's basic set carries, in milli-kg: the load the miners' lesson speaks of. A test holds it to the catalog's.</summary>
    public const long BotLoad = 1_600_000;

    /// <summary>The heaviest rock a field grows, three loads. A target that passes even this one over would find nothing to cut.</summary>
    public const long LargestRock = 3 * BotLoad;

    /// <summary>
    /// Whether a program's TARGET leaves every rock too small to fill a bot (demo teaches the miners spec, Decision 3): a
    /// <c>target</c> anywhere in it with a where on <c>load</c> that lets the largest rock through and none under a bot's
    /// load. Tried at the two ends and not read as <c>&gt;= 1600</c>, so a player who asks for more than the hint does, or
    /// says it with another comparison, is not told they are wrong.
    /// </summary>
    public static bool LeavesSmallRocks(FacilityProgram program) =>
        ProgramPath.Any(program.Rules, step => step is SetTarget target
            && target.Stages.Any(stage => stage is WhereNumber { Property: "load" } load
                && RuleRunner.Compares(LargestRock, load.Compare, load.Amount)
                && !RuleRunner.Compares(BotLoad - 1, load.Compare, load.Amount)
                && !RuleRunner.Compares(1, load.Compare, load.Amount)));

    /// <summary>The trips the miners' first lesson asks for: two bots, both on a program that leaves small rocks.</summary>
    public static IEnumerable<MissionState> FullLoadTrips(WorldSnapshot snapshot) => TripsOn(snapshot, LeavesSmallRocks);

    /// <summary>The trips their second asks for: two bots, both on a program that shares the field.</summary>
    internal static IEnumerable<MissionState> SharedFieldTrips(WorldSnapshot snapshot) => TripsOn(snapshot, PrefersFreeRocks);

    /// <summary>
    /// Two miners to the Shallow Rift, both on a program the miners keep now, which a lesson's second step
    /// has made one it has <paramref name="taught"/>. A trip flown before that program was written cannot name it, and one
    /// flown on it before the player's edit flew a copy without it, so each bay's copy must have the lesson in it too: no
    /// earlier trip counts.
    /// </summary>
    private static IEnumerable<MissionState> TripsOn(WorldSnapshot snapshot, Func<FacilityProgram, bool> taught) =>
        MinersTaught(snapshot, taught)
            ? snapshot.Missions.Where(m => m.Site.Value == ShallowRift && m.Crew is { Count: 2 } crew
                && crew.All(c => OwnMinerPrograms(snapshot).Any(p => p.Id == c.Id) && taught(c)))
            : Enumerable.Empty<MissionState>();

    /// <summary>
    /// The fights that end the lesson: home, with scrap of a drone landed, and every bay on a program of the player's that stays in the fight, as it was when
    /// the crew left. At any site with a swarm, since a scan finds what it finds. Read off the trip alone and not off what the fighters keep now, so a
    /// crew that is taught something else afterwards does not open the step again.
    /// </summary>
    public static IEnumerable<MissionState> TaughtFights(WorldSnapshot snapshot) =>
        snapshot.Missions.Where(m => m.Phase == MissionPhase.Delivered && m.Run is { Swarm: not null, LandedScrap: true }
            && m.Crew is { Count: > 0 } crew && crew.All(program => program.Id.IsWritten && HurtFighter.StaysInTheFight(program)));

    /// <summary>Whether every fighter aboard keeps a program of the player's that stays in the fight (<see cref="HurtFighter"/>).</summary>
    private static bool FightersTaught(WorldSnapshot snapshot) =>
        OwnFighterPrograms(snapshot) is { Count: > 0 } programs && programs.All(HurtFighter.StaysInTheFight);

    /// <summary>The trips to the ship wreck, wherever each has got to, those that were lost with them.</summary>
    private static IEnumerable<MissionState> WreckTrips(WorldSnapshot snapshot) => snapshot.Missions.Where(m => m.Site.Value == ShipWreck);

    /// <summary>The last fight a crew came home from, which is what the lesson's briefing speaks of; null where there was none.</summary>
    private static FieldRun? LastFight(WorldSnapshot snapshot) =>
        snapshot.Missions.LastOrDefault(m => m.Phase == MissionPhase.Delivered && m.Run?.Swarm is not null)?.Run;

    private static int DronesLeft(FieldRun run) => Enumerable.Range(0, run.Drones.Count).Count(drone => run.DroneDownAt(drone) is null);

    /// <summary>
    /// The lane the lesson's hint sends the player to: the first bot that turned back for the craft, or the first bot where none did. The playthrough and the
    /// rehearsal's autopilot both press it, so what is rehearsed is what the hint says.
    /// </summary>
    public static int FirstToLeave(ReplayLanes lanes)
    {
        ArgumentNullException.ThrowIfNull(lanes);
        return Enumerable.Range(0, lanes.Bots.Count).MinBy(bot => lanes.Bots[bot].Spans.FirstOrDefault(span => span.Kind == LaneKind.Retreating)?.Start ?? long.MaxValue);
    }

    /// <summary>The trips to the corridor, wherever each has got to. The demo flies one.</summary>
    private static IEnumerable<MissionState> CorridorTrips(WorldSnapshot snapshot) =>
        snapshot.Missions.Where(m => m.Site.Value == NativeDayBehind);

    private static bool Built(WorldSnapshot snapshot, string executor) =>
        snapshot.Executor(new ExecutorId(executor)) is { Built: true };

    /// <summary>
    /// The program a facility runs, if the player wrote it. One written and not set to run is null here, because it does
    /// nothing for the facility, and a step ticked by it would leave the player with a pad that still waits for a press.
    /// </summary>
    private static FacilityProgram? WrittenProgram(WorldSnapshot snapshot, string executor) =>
        snapshot.Executor(new ExecutorId(executor))?.Program is { IsWritten: true } program
            ? snapshot.Program(program)
            : null;

    /// <summary>
    /// Whether a pad runs a program of the player's with an <c>unload this</c> under an <c>if this carries cargo</c> (demo
    /// teaches the miners spec, Decision 1). At any depth, with whatever else is asked round it: a lesson that refused a more
    /// careful program would teach that it was wrong. An unload that asks nothing works too, and does not tick: asking first
    /// is what the lesson teaches.
    /// </summary>
    internal static bool UnloadsItself(WorldSnapshot snapshot, string pad) =>
        WrittenProgram(snapshot, pad) is { } program
        && ProgramPath.Any(program.Rules, step => step is Branch { If: FactHolds { Fact: Fact.CarriesCargo } } asks && Unloads(asks.Then));

    /// <summary>Whether <c>unload this</c> stands anywhere under these steps.</summary>
    private static bool Unloads(IReadOnlyList<RuleStep> steps) => ProgramPath.Any(new[] { new ProgramRule(string.Empty, steps) }, step => step is UnloadThis);

    /// <summary>What one storage holds of an item, present or held for a plan; none listed reads as none.</summary>
    private static long Stock(WorldSnapshot snapshot, string storage, string item) =>
        snapshot.Storage(new StorageId(storage))?.Items.FirstOrDefault(i => i.Id.Value == item)?.Amount ?? 0;

    /// <summary>
    /// A bot for <paramref name="purpose"/> is assembled once the roster has one, at home or on a trip. One still in the factory
    /// or on the line does not count, or the next beat would open on a bot the hangar cannot launch: a new one joins the roster
    /// only when it is whole in its hangar, and one a refit has just made fit for the work is still at its factory. And it lasts,
    /// since a bot on a trip keeps its place. Fast-forward stops on the tick a line first holds, and a clock still running can
    /// pass that tick before the director is shown it.
    /// </summary>
    private static bool Assembled(WorldSnapshot snapshot, PurposeId purpose) => snapshot.Bots.Any(b => b.Purpose == purpose && b.Factory is null);

    private static bool InHangar(WorldSnapshot snapshot, PurposeId purpose) =>
        snapshot.Bots.Any(b => b.Purpose == purpose && b.Hangar is not null);

    /// <summary>How many miners the vessel has, those away with them. The playthrough counts with it too, so it and the objective cannot disagree.</summary>
    internal static int Miners(WorldSnapshot snapshot) => snapshot.Bots.Count(b => b.Purpose == Mining);

    /// <summary>
    /// Whether a scan has ever found a site (computer scans spec, Decision 6). The location stays readable once it is used or obsolete, so the
    /// step lasts: one that asked for a good location would open again under a player who took their time.
    /// </summary>
    private static bool Found(WorldSnapshot snapshot) => snapshot.Location is not null;

    /// <summary>
    /// Whether the computer looks for another place to fight, or has one that is not used up. Unlike <see cref="Found"/> it does not last by itself, since a used
    /// location is the first fight's as well as the second's; the director's tick does, and between the press and the landing it holds throughout.
    /// </summary>
    private static bool Scanned(WorldSnapshot snapshot) =>
        snapshot.Computer?.Scan is not null || snapshot.Location?.Standing is LocationStanding.Good or LocationStanding.Taken;

    /// <summary>The bots the fight's beats have the player arm and send.</summary>
    internal const int CrewOfTwo = 2;

    /// <summary>
    /// How many bots with a weapon the vessel has, those away on a trip with them and none at a factory (<see cref="Assembled"/> says why).
    /// The playthrough counts with it too. A crew the drones brought down is gone from it, and the checklist keeps the step it ticked.
    /// </summary>
    internal static int Fighters(WorldSnapshot snapshot) => snapshot.Bots.Count(b => b.Purpose == Combat && b.Factory is null);

    /// <summary>
    /// The Rift trips launched after the lead went to Mara. The launch time is what keeps the rift beat's trip, still on the ledger and delivered, from
    /// ticking a line that asks for another. Whoever flew was a miner, because the Rift takes no other bot. The playthrough reads its trips here as well.
    /// </summary>
    internal static IEnumerable<MissionState> RiftTrips(WorldSnapshot snapshot, long? leadSubmittedAt) =>
        leadSubmittedAt is not { } submitted
            ? Enumerable.Empty<MissionState>()
            : snapshot.Missions.Where(m => m.Site.Value == ShallowRift && m.DepartedAtTick >= submitted);

    /// <summary>Those a crew of two or more flew: the bays are what keep a trip of one bot from ticking a line about a crew.</summary>
    internal static IEnumerable<MissionState> CrewTrips(WorldSnapshot snapshot, long? leadSubmittedAt) =>
        RiftTrips(snapshot, leadSubmittedAt).Where(m => m.Bays.Count >= 2);

    private static bool RiftDelivered(WorldSnapshot snapshot) =>
        snapshot.Missions.Any(m => m.Site.Value == ShallowRift && m.Phase == MissionPhase.Delivered);
}
