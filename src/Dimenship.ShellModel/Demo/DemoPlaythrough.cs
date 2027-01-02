using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Programs;
using Dimenship.ShellModel.Robotics;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// A beat the play-through has just entered, and what the presenter would see of it. Handed to the
/// callback of <see cref="DemoPlaythrough.Run"/> while the director stands on the beat's briefing,
/// so a recorder taking a checkpoint here keeps exactly the moment a presenter resets to.
/// </summary>
public sealed record BeatEntered(string BeatId, SimulationEngine Engine, DemoDirector Director);

/// <summary>
/// The presenter's path through the publisher demo, played by commands the shell can issue and
/// nothing else. It is one function so the test that proves the demo can be finished and the tool
/// that records its checkpoints cannot disagree about what a presenter does.
/// <para>
/// Every move is derived from the snapshot and the director, never from a flag the run keeps, but for the draft on the
/// Robotics screen, which is in no save and is begun and ordered within one tick. A run resumed
/// from a checkpoint has no memory of what the earlier run pressed, so a flag
/// ("the pad is built", "the bot was ordered") would be false on resume and press the same order
/// twice. The snapshot already says whether a pad is built, an order is under way or a trip has
/// flown, which bots there are and what each is for, and the kernel's own projections (<see cref="PadCargo"/>,
/// <see cref="BotOrder"/>, <see cref="ConstructionProgress"/>) net orders already placed.
/// </para>
/// <para>
/// <b>It places orders</b> (room programs plan, Task 10): BUILD and ASSEMBLE are a
/// <c>PlaceOrder</c> of the engine's plan for the same request and UNLOAD an <c>UnloadPad</c>, where they were
/// an <c>OrderGoal</c> and a transfer per item. <b>A launch, a program and a bot go through their screens' own models</b>, and a
/// press a model does not take stops the run by the press's name, so the demo cannot be finished here by a path no player
/// has. The rooms run the
/// shipped default program, a batch of one, so what a bot is made from is called, made and sent home one run at a time.
/// </para>
/// </summary>
public static class DemoPlaythrough
{
    private static readonly ExecutorId Pad = new("dock_a");
    private static readonly StorageId PadHold = new("dock_a_hold");
    private static readonly StratumId Rift = new("shallow_rift");
    private static readonly StratumId DayBehind = new("native_day_behind");
    private static readonly ItemId Hauler = new("hauler");
    private static readonly ItemId Surveyor = new("surveyor");
    private static readonly PurposeId Mining = new("mining");
    private static readonly PurposeId Evidence = new("evidence");
    private static readonly PurposeId Combat = new("combat");

    /// <summary>
    /// The most ticks one run plays: two hours, well past the presenter's path of under one, so a
    /// slower route still finishes and a stuck one stops rather than running for ever.
    /// </summary>
    public const long TickLimit = 2 * Units.TicksPerHour;

    /// <summary>
    /// Play the demo from whatever state the engine and director are in until the director
    /// finishes or <see cref="TickLimit"/> ticks have passed, and return one line per beat
    /// change, <c>tick {t}: {from} -> {to}</c>, with <c>finished</c> after the last beat.
    /// <para>
    /// It does not assume a fresh director: it plays the beats from where the director stands, so
    /// a director put back by <see cref="DemoDirector.Restore"/> over a loaded engine carries on.
    /// It observes before it acknowledges, as the shell does, because the acknowledge that sends the
    /// lead to Mara reads its tick from the last observation.
    /// </para>
    /// <para>
    /// <paramref name="entered"/> is called once for the beat the run starts on and once for each
    /// beat entered after it. <paramref name="beforeObserve"/> is called before each observation
    /// with the state the director is about to read, which is how a test learns the tick an
    /// objective first showed done. <see cref="TickLimit"/> counts ticks from the state given, not
    /// from tick zero, so a resumed run gets the same budget as a fresh one.
    /// </para>
    /// <para>
    /// While Mara checks (<c>prepare</c>) the run does as the hints word it, all three at once: SCAN FOR SITES, the miner to the Shallow Rift, and ASSEMBLE
    /// a copy of the fighter. The pad unloads the craft itself, by the program of <c>automate_pad</c>. In <c>ship_wreck</c> both fighters are launched
    /// together. Then <c>fix_fighters</c>: a scan for another place, the fighters' program edited on the Programs screen's own model, its first step
    /// removed and applied, and the same two bots launched on it.
    /// </para>
    /// <para>
    /// Round that edit it uses the lesson's two tools (demo shows why spec, Decisions 1 and 7), each through the model
    /// its screen stands on: before it, the fight's replay opened on the Missions model and the lane of the bot that left first picked;
    /// after it, a simulation set up on that trip's field as the setup opens, run and handed to the Missions model. The miners' lesson has the same two.
    /// Neither takes a tick, so every trip and transition is on the tick it was. A simulation does hold micro-cores while it is
    /// open (micro-cores spec, Decision 6), so it is opened and closed by the kernel's commands as the shell does it, and a
    /// demo whose computer has no room for one there fails here and not in front of the publisher. <paramref name="tools"/>
    /// false leaves both out, which is how a test holds that the beat ends without them.
    /// </para>
    /// <para>
    /// <b>A crew that is lost is the same position as before its bots were built</b>, with a used location, and coordinates that ran out are the same as none,
    /// so in either beat of a fight the run scans, mines, builds and launches again by the moves it already has.
    /// </para>
    /// <para>
    /// The publisher's demo ends at Mara's reply (<see cref="PublisherDemo.DemoEnds"/>), so the run stops as the director
    /// leaves it, the next beat on its briefing and never entered, and the last line is <c>reply -&gt; second_miner</c>:
    /// the checkpoints are the demo's thirteen and no more. <paramref name="campaign"/> true plays on to the campaign's
    /// end: in <c>second_miner</c> a copy of the miner and both launched, in <c>tune_miners</c> the miners' target given <c>where load &gt;= 1600 kg</c>, and in
    /// <c>share_field</c> <c>sort by locks low first</c> above its sort by distance, two bots launched on each.
    /// </para>
    /// <para>
    /// <paramref name="pressed"/> is called with the beat's id and each press the Robotics and the Programs screens took, in
    /// order, and with <c>REPLAY</c>, <c>PICK</c>, <c>SIMULATE</c> and <c>RUN SIMULATION</c> for a lesson's tools.
    /// </para>
    /// </summary>
    /// <exception cref="InvalidOperationException">A command the presenter would press was refused, or a screen's model would not take a press; the message is the reason.</exception>
    public static IReadOnlyList<string> Run(
        SimulationEngine engine,
        ContentCatalog catalog,
        DemoDirector director,
        Action<BeatEntered>? entered = null,
        Action<DemoDirector, DemoState>? beforeObserve = null,
        bool campaign = false,
        Action<string, string>? pressed = null,
        bool tools = true)
    {
        var rift = catalog.Stratum(Rift) ?? throw new ArgumentException($"The catalog has no site '{Rift}'.", nameof(catalog));
        var corridor = catalog.Stratum(DayBehind) ?? throw new ArgumentException($"The catalog has no site '{DayBehind}'.", nameof(catalog));

        var transitions = new List<string>();
        var endTick = engine.Snapshot.Tick + TickLimit;

        void Enter() => entered?.Invoke(new BeatEntered(director.Current.Id, engine, director));

        // Where the run stops: the campaign's end, or the demo's.
        bool Over() => director.Stage == DirectorStage.Finished || (!campaign && PublisherDemo.DemoIsOver(director));

        // The bot on the Robotics screen, which the shell reads off the screen it has parked.
        BotDesign? draft = null;

        // The Missions panel's model, one for the run as the shell parks one for the world, over the vessel's pads as
        // the panel makes it. It is asked what the overlay asks it: whether a crew or a fight was asked why, and what was simulated.
        var missions = new MissionMonitorModel(LaunchPads.Of(engine.Snapshot));
        ShellFacts Facts() => PublisherDemo.Facts(catalog, engine.Snapshot, draft, missions);

        void Pressed(string step) => pressed?.Invoke(director.Current.Id, step);

        // What stops the run, with where it stood.
        InvalidOperationException Stopped(string why) => new($"On '{director.Current.Id}' at tick {engine.Snapshot.Tick}, {why}");

        InvalidOperationException NotTaken(string screen, string step, string? why) =>
            Stopped($"the {screen} screen would not {step}: {why ?? "it changed nothing"}");

        // One director call, and the record of whatever it moved.
        void Step(Action call)
        {
            var before = (director.Index, director.Stage, director.Current.Id);
            call();
            var tick = engine.Snapshot.Tick;

            if (director.Stage == DirectorStage.Finished && before.Stage != DirectorStage.Finished)
                transitions.Add($"tick {tick}: {before.Id} -> finished");
            else if (director.Index != before.Index)
            {
                transitions.Add($"tick {tick}: {before.Id} -> {director.Current.Id}");
                if (!Over())
                    Enter();
            }
        }

        void Settle()
        {
            bool moved;
            do
            {
                var before = (director.Index, director.Stage);
                beforeObserve?.Invoke(director, new DemoState(engine.Snapshot, director.LeadSubmittedAt, Facts()));

                Step(() => director.Observe(engine.Snapshot, Facts()));
                if (director.Stage == DirectorStage.Briefing)
                {
                    // The acknowledge records the beat's story flags first, as the overlay's does, so
                    // the lawyer's plate opens the day-behind site before the evidence bot's beat is entered.
                    foreach (var flag in director.Current.FlagsToRecord(engine.Snapshot))
                    {
                        if (engine.Execute(new RecordStoryFlag(flag)) is CommandRefused refused)
                            throw Stopped($"the kernel refused the story flag '{flag}': {refused.Reason}");
                    }

                    Step(director.Acknowledge);
                }

                moved = (director.Index, director.Stage) != before;
            }
            while (moved && !Over());
        }

        void Press(Command command)
        {
            if (engine.Execute(command) is CommandRefused refused)
                throw Stopped($"the kernel refused {command.GetType().Name}: {refused.Reason}");
            Settle();
        }

        // Launching the pad, shared by the rift and the corridor, the way the presenter
        // does it: LAUNCH opens the holoscreen, which is a composer built afresh, refreshed against
        // the snapshot, told the mission type and the site, and CONFIRM LAUNCH issues its command.
        // The playthrough issues the screen's command and never one of its own, so a composer that
        // formed a different launch would change the checkpoints and fail their test, not pass the
        // demo by a path the screen does not take. The press waits while the screen has no command,
        // which is while the site's bot is not free in the hangar (a bot still held for the plan that
        // made it is not), and the screen's CONFIRM LAUNCH stands disabled.
        // A crew's trip goes through it too: the screen opens with the crew last sent, one bot,
        // and the presenter puts the second in bay 2 (bays count from 1), the first bot its picker lists. It
        // lists none while the second bot is not free in the hangar, and then nothing is pressed, as CONFIRM
        // LAUNCH would have launched one.
        void Launch(StratumDefinition site, int bots = 1)
        {
            var composer = new LaunchComposer(catalog, engine.Snapshot, Pad);
            // The screen refuses a locked kind or site (a story lock, step C), and a playthrough that
            // ignored the answer would launch whatever the composer was left on: on a scenario whose
            // locks the demo's path never opens, the wrong trip, silently. It fails by name instead.
            if (!composer.ChooseKind(site.Kind))
                throw Stopped($"the launch screen would not take the {site.Kind} kind for '{site.Id}': {composer.KindLock(site.Kind)?.Reason ?? "it is not offered"}.");
            if (!composer.ChooseSite(site.Id))
                throw Stopped($"the launch screen would not take the site '{site.Id}': {composer.SiteLock(site.Id)?.Reason ?? "it is not offered"}.");
            for (var bay = 2; bay <= bots; bay++)
            {
                if (composer.BotsFor(bay).FirstOrDefault(b => !b.Refused) is not { } bot || !composer.Fill(bay, bot.Id))
                    return;
            }

            if (composer.Command is { } launch && launch.Bots.Count == bots)
                Press(launch);
        }

        // A lesson on the Programs screen's own model, as Launch goes through the launch screen's: what to pick, the
        // edits its hints ask for, then APPLY. A step the screen would not take stops the run instead of passing by
        // another path.
        void Teach(Action<ProgramScreen> pick, params (string Step, Action<ProgramEditor> Edit)[] edits)
        {
            var screen = new ProgramScreen(catalog, engine.Execute);
            void Do(string step, bool done)
            {
                if (!done)
                    throw NotTaken("Programs", step, screen.Refused?.Reason);
                Pressed(step);
                screen.See(engine.Snapshot);
            }

            screen.See(engine.Snapshot);
            pick(screen);
            foreach (var (step, edit) in edits)
                Do(step, screen.Edit(edit));
            Do("apply the program", screen.Apply());
            Settle();
        }

        // A new bot on the Robotics screen's own model: what its hint asks for, and the button's two presses. The
        // director looks after each, as it does in the shell, where a draft ticks the camera's line before anything is ordered.
        void Assemble(params (string Step, Func<RoboticsScreen, bool> Press)[] presses)
        {
            var screen = new RoboticsScreen(catalog, engine.Execute, engine.PlanOrder);
            screen.See(engine.Snapshot);
            foreach (var (step, press) in presses
                .Append(("take ASSEMBLE", s => !s.Press() && s.Card?.Strip.Button is { Armed: true }))
                .Append(("take CONFIRM ASSEMBLE", s => s.Press())))
            {
                if (!press(screen))
                {
                    var strip = screen.Card?.Strip;
                    throw NotTaken("Robotics", step, strip?.Refusal ?? (strip?.Button is { Enabled: false } off ? off.Text : null));
                }

                Pressed(step);
                draft = screen.Draft;
                screen.See(engine.Snapshot);
                Settle();
            }
        }

        static (string, Func<RoboticsScreen, bool>) NewBot() =>
            ("take NEW BOT", s => { s.NewBot(); return s.Card is { IsDraft: true }; });

        static (string, Func<RoboticsScreen, bool>) OnFrame(string step, ItemId frame) =>
            (step, s => { s.UseFrame(frame); return s.Draft?.Build.Frame == frame; });

        // A copy of the first bot aboard for a purpose, on the program that one keeps.
        void AssembleCopy(PurposeId purpose, string words) => Assemble(
            (words, s =>
            {
                if (engine.Snapshot.Bots.FirstOrDefault(b => b.Purpose == purpose) is not { } first)
                    return false;
                s.Pick(first.Id);
                return s.Card?.Bot == first.Id;
            }),
            ("take CREATE COPY", s => s.CreateCopy()));

        // One more fighter: a copy while there is one to copy, and else a Hauler by AUTO FIT, whose words are the ones it lists the purpose by.
        void AssembleFighter()
        {
            if (engine.Snapshot.Bots.Any(b => b.Purpose == Combat))
                AssembleCopy(Combat, "pick the first fighter");
            else
                Assemble(NewBot(), OnFrame("take HAULER", Hauler), ("take AUTO FIT, Fighting drones", s => s.AutoFit(Combat)));
        }

        // Whether the hold is short of what one more fighter takes: something it lacks that nobody aboard would make, by the
        // plan ASSEMBLE shows. More of it then comes only from the Rift.
        bool ShortOfAFighter(WorldSnapshot snapshot) =>
            engine.PlanOrder(BotOrder.New(snapshot, new BotDesign(catalog.Purpose(Combat)!.BasicSet(Hauler)!, null)))
                .Takes.Any(taken => taken.Lacked > 0 && !taken.BeingMade);

        // The camera, the hover engine and the camouflage, by hand: a Surveyor runs all three off its own power.
        void AssembleEvidenceBot() => Assemble(
            NewBot(),
            OnFrame("take SURVEYOR", Surveyor),
            ("open the TOOL box", s => { s.PickSocket("tool"); return s.Choices.Count > 0; }),
            ("fit the High-Res Evidence Camera", s => s.Take(new FittingId("high_res_evidence_camera"))),
            ("open the THRUSTER box", s => { s.PickSocket("thruster"); return s.Choices.Count > 0; }),
            ("fit the Hover Engine", s => s.Take(new FittingId("hover_engine"))),
            ("open the DEFENSE box", s => { s.PickSocket("defense"); return s.Choices.Count > 0; }),
            ("fit the Camouflage", s => s.Take(new FittingId("camouflage"))));

        void AutomatePad()
        {
            var body = ProgramPath.List(ProgramPath.Rule(0), ProgramPath.Body);
            Teach(screen => screen.Pick(Pad),
                ("add a rule", e => e.AddRule()),
                ("take IF this carries cargo", e => e.Insert(body, 0, new Branch(new FactHolds(Fact.CarriesCargo), Array.Empty<RuleStep>(), null))),
                ("take UNLOAD this", e => e.Insert(ProgramPath.List(ProgramPath.At(body, 0), ProgramPath.Then), 0, new UnloadThis())));
        }

        // Fighting drones picked under BOTS and the number of the first step on armour lowered, the shipped program's IF armour is < 30 %.
        void TeachFighters() => Teach(screen => screen.PickPurpose(Combat), ("type 15 over the 30 in IF armour is < 30 %", e =>
        {
            var (path, step) = ProgramPath.All(e.Rules).First(s => s.Step is Branch { If: ArmourIs });
            e.SetCondition(path, (ArmourIs)((Branch)step).If with { Percent = HurtFighter.LeastArmour });
        }));

        // Mining picked under BOTS and its target given a stage above SORT BY distance. The first edit copies
        // the built-in and gives the miners the copy; the second lesson's is an edit of that copy.
        void TeachMiners(string step, TargetStage stage) => Teach(screen => screen.PickPurpose(Mining), (step, e =>
        {
            var (path, target) = ProgramPath.All(e.Rules).First(s => s.Step is SetTarget);
            var above = ((SetTarget)target).Stages.TakeWhile(s => s is not SortBy).Count();
            e.Insert(ProgramPath.List(path, ProgramPath.Stages), above, stage);
        }));

        // The trip a lesson asks about and tries again: the miners' crew, or the last fight, home.
        MissionState TripHome(string step)
        {
            var trip = director.Current.Id == "fix_fighters" ? LastFight(engine.Snapshot) : CrewTrip(engine.Snapshot);
            return trip is { Phase: MissionPhase.Delivered } ? trip : throw NotTaken("Missions", step, "no crew is home from the trip the lesson is about");
        }

        // Why: REPLAY on the trip's line of the log, then a press on a bot's lane. The model takes both or the run stops.
        void AskWhy()
        {
            const string open = "open a crew's REPLAY";
            var fight = director.Current.Id == "fix_fighters";
            missions.Open(TripHome(open), catalog, engine.Snapshot);
            if (missions.Replay is null || missions.Lanes is not { } lanes)
                throw NotTaken("Missions", open, "the trip has no replay with lanes");
            Pressed("REPLAY");
            Settle();

            var lane = fight ? PublisherDemo.FirstToLeave(lanes) : 0;
            missions.PickLane(lane);
            if (missions.PickedLane != lane || !(fight ? missions.AskedAFightWhy : missions.AskedACrewWhy))
                throw NotTaken("Missions", "pick a bot on the replay's lanes", "the pick was not taken as asking the crew");
            Pressed("PICK");
            Settle();
        }

        // Try: SIMULATE on that trip opens the setup on its field with its bots in their bays, each copy on the program
        // its bot keeps now, and RUN SIMULATION hands the trip to the Missions panel. Nothing is set on the setup. The
        // kernel refuses it while the computer has no room, and the micro-cores go back once the presenter leaves the replay.
        void TryIt()
        {
            Press(new OpenSimulation());
            var setup = new SimulationComposer(catalog, engine.Snapshot, new SimulationSetup(), TripHome("open SIMULATE").Id);
            Pressed("SIMULATE");
            if (setup.Trip is not { } trip)
                throw NotTaken("simulation's setup", "RUN SIMULATION", setup.Words.NothingAboard);
            missions.OpenSimulation(trip, engine.Snapshot, catalog);
            Pressed("RUN SIMULATION");
            Settle();
            missions.CloseReplay();
            Press(new CloseSimulation());
        }

        MissionState? LastFight(WorldSnapshot snapshot) => snapshot.Missions.LastOrDefault(m => m.Phase == MissionPhase.Delivered && m.Run?.Swarm is not null);

        // The place to fight has to be found, or found again: its trip is over, or its time ran out.
        bool NeedsAScan(WorldSnapshot snapshot) =>
            snapshot.Computer?.Scan is null && snapshot.Location?.Standing is not (LocationStanding.Good or LocationStanding.Taken);

        // One move towards two fighters at the place the scan finds. A crew that was lost is built again from what the Rift brings, and
        // the site is the location's own, since a won fight may lead the next scan to another.
        void SendFighters(WorldSnapshot snapshot)
        {
            if (PublisherDemo.Fighters(snapshot) < PublisherDemo.CrewOfTwo && ShortOfAFighter(snapshot))
            {
                if (PadIdle(snapshot) && PublisherDemo.Miners(snapshot) is > 0 and var miners)
                    Launch(rift, bots: Math.Min(miners, 2));
            }
            else if (PublisherDemo.Fighters(snapshot) < PublisherDemo.CrewOfTwo)
            {
                if (!BotOrder.UnderWay(snapshot, catalog, Combat))
                    AssembleFighter();
            }
            else if (snapshot.Location is { Standing: LocationStanding.Good } location && PadIdle(snapshot))
            {
                Launch(catalog.Stratum(location.Site)!, bots: PublisherDemo.CrewOfTwo);
            }
        }

        // The pad is free for a crew: nothing of its own is under way, and its program has emptied its hold, which a launch
        // needs for what the next trip brings.
        bool PadIdle(WorldSnapshot snapshot) =>
            PadMissions.For(snapshot, Pad).UnderWay is null
            && snapshot.Storage(PadHold)?.Items.All(i => i.Amount == 0) != false;

        // The two miners' Rift trip, by the objective's own rule.
        MissionState? CrewTrip(WorldSnapshot snapshot) =>
            PublisherDemo.CrewTrips(snapshot, director.LeadSubmittedAt).LastOrDefault();

        // The first beat's entry is the run's own start: the director has not moved to reach it.
        Enter();
        Settle();

        while (!Over() && engine.Snapshot.Tick < endTick)
        {
            var snapshot = engine.Snapshot;
            if (director.Stage == DirectorStage.Tracking)
            {
                switch (director.Current.Id)
                {
                    // BUILD: planned against storage as it stands. A plan the planner refused is placed anyway, so the
                    // kernel's refusal names the beat and the tick.
                    case "build_pad" when snapshot.Executor(Pad) is { Built: false } pad
                                          && ConstructionProgress.ActiveOrder(snapshot, Pad) is null:
                        Press(new PlaceOrder(engine.PlanOrder(ConstructionOrder.For(catalog, pad)!.Request)));
                        break;

                    case "evidence_bot" when !director.Ticks[2] && !BotOrder.UnderWay(snapshot, catalog, Evidence):
                        AssembleEvidenceBot();
                        break;

                    case "rift" when !snapshot.Missions.Any(m => m.Site == Rift):
                        Launch(rift);
                        break;

                    // The craft is home: the bot is back in the hangar, and what it brought goes to the hold by one UNLOAD,
                    // which is not offered while an unloading is under way.
                    case "rift" when snapshot.Missions.Any(m => m.Site == Rift && m.Phase == MissionPhase.Delivered)
                                     && PadCargo.UnloadCommand(snapshot, Pad) is { } unload:
                        Press(unload);
                        break;

                    case "automate_pad" when !PublisherDemo.UnloadsItself(snapshot, Pad.Value):
                        AutomatePad();
                        break;

                    case "watch" when !snapshot.Missions.Any(m => m.Site == DayBehind):
                        Launch(corridor);
                        break;

                    // While Mara checks: the scan, the miner and the second fighter, on one tick, since none waits for another. Nothing
                    // unloads the craft here: the pad's own program does, which is what the lesson was for.
                    case "prepare":
                        if (snapshot.Location is null && snapshot.Computer?.Scan is null)
                            Press(new StartScan());
                        if (!PublisherDemo.RiftTrips(engine.Snapshot, director.LeadSubmittedAt).Any() && PadIdle(engine.Snapshot))
                            Launch(rift);
                        if (PublisherDemo.Fighters(engine.Snapshot) < PublisherDemo.CrewOfTwo && !BotOrder.UnderWay(engine.Snapshot, catalog, Combat))
                            AssembleFighter();
                        break;

                    case "ship_wreck" when NeedsAScan(snapshot):
                        Press(new StartScan());
                        break;

                    case "ship_wreck":
                        SendFighters(snapshot);
                        break;

                    // The scan first, because it takes a minute, and none once the lesson's fight is home.
                    case "fix_fighters" when !PublisherDemo.TaughtFights(snapshot).Any() && NeedsAScan(snapshot):
                        Press(new StartScan());
                        break;

                    // Why, change, try: one move of the run, since a replay and a simulation take no tick. The replay is
                    // asked before the edit and the simulation run after it.
                    case "fix_fighters" when !director.Ticks[3]:
                        if (tools)
                            AskWhy();
                        TeachFighters();
                        if (tools)
                            TryIt();
                        break;

                    case "fix_fighters" when !PublisherDemo.TaughtFights(snapshot).Any():
                        SendFighters(snapshot);
                        break;

                    // The campaign goes on: a second miner, then both to the Rift.
                    case "second_miner" when CrewTrip(snapshot) is null && PublisherDemo.Miners(snapshot) < 2:
                        if (!BotOrder.UnderWay(snapshot, catalog, Mining))
                            AssembleCopy(Mining, "pick the first miner");
                        break;

                    case "second_miner" when CrewTrip(snapshot) is null && PadIdle(snapshot):
                        Launch(rift, bots: 2);
                        break;

                    // The miners' lesson, by the same moves.
                    case "tune_miners" when !director.Ticks[2]:
                        if (tools)
                            AskWhy();
                        TeachMiners("leave rocks under a bot's load", new WhereNumber("load", Comparison.GreaterOrEqual, PublisherDemo.BotLoad));
                        if (tools)
                            TryIt();
                        break;

                    // The same two bots, once the pad has unloaded what they brought and nothing else is under way from it.
                    case "tune_miners" when !PublisherDemo.FullLoadTrips(snapshot).Any() && PadIdle(snapshot):
                        Launch(rift, bots: 2);
                        break;

                    case "share_field" when !director.Ticks[1]:
                        TeachMiners("sort the target by locks first", new SortBy("locks", SortOrder.Low));
                        break;

                    case "share_field" when !PublisherDemo.SharedFieldTrips(snapshot).Any() && PadIdle(snapshot):
                        Launch(rift, bots: 2);
                        break;
                }
            }

            engine.Advance(1);
            Settle();
        }

        return transitions;
    }
}
