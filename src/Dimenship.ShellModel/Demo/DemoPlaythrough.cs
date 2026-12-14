using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Launch;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// A beat the play-through has just entered, and what the presenter would see of it. Handed to the
/// callback of <see cref="DemoPlaythrough.Run"/> while the director stands on the beat's briefing,
/// so a recorder taking a checkpoint here keeps exactly the moment a presenter resets to.
/// </summary>
/// <param name="Visit">The director's <see cref="DemoDirector.Visit"/> on this beat.</param>
/// <param name="Program">The program on screen as the beat opens.</param>
public sealed record BeatEntered(int Visit, string BeatId, SimulationEngine Engine, DemoDirector Director, MissionProgram Program);

/// <summary>
/// The presenter's path through the publisher demo, played by commands the shell can issue and
/// nothing else. It is one function so the test that proves the demo can be finished and the tool
/// that records its checkpoints cannot disagree about what a presenter does.
/// <para>
/// Every move is derived from the snapshot and the director, never from a flag the run keeps. A
/// run resumed from a checkpoint has no memory of what the earlier run pressed, so a flag
/// ("the pad is built", "the bot was ordered") would be false on resume and press the same order
/// twice. The snapshot already says whether a pad is built, an order is under way or a trip has
/// flown, a bot is free in the hangar, and the kernel's own projections (<see cref="PadCargo"/>,
/// <see cref="RecipeOrder"/>, <see cref="ConstructionProgress"/>) net orders already placed.
/// </para>
/// </summary>
public static class DemoPlaythrough
{
    private static readonly ExecutorId Pad = new("dock_a");
    private static readonly StorageId PadHold = new("dock_a_hold");
    private static readonly StratumId Rift = new("shallow_rift");
    private static readonly StratumId DayBehind = new("native_day_behind");
    private static readonly ItemId ExtractionBot = new("extraction_bot");
    private static readonly ItemId EvidenceBot = new("evidence_bot");

    /// <summary>
    /// The most ticks one run plays: two hours, well past the presenter's path of under one, so a
    /// slower route still finishes and a stuck one stops rather than running for ever.
    /// </summary>
    public const long TickLimit = 2 * Units.TicksPerHour;

    /// <summary>
    /// The preset with rule 3 told to wait for the patrol before it records: the fix the
    /// demo's debrief points at, and the only program that is recorded on the first trip.
    /// </summary>
    public static MissionProgram AuthoredFix { get; } = new(CorridorWatch.Preset.Rules
        .Select((rule, i) => i != 2
            ? rule
            : new MissionRule(rule.When, new MissionStatement[]
            {
                new MissionAction(MissionActionKind.WaitForPatrol), new MissionAction(MissionActionKind.Record),
            }))
        .ToList());

    /// <summary>
    /// Play the demo from whatever state the engine and director are in until the director
    /// finishes or <see cref="TickLimit"/> ticks have passed, and return one line per beat
    /// change, <c>tick {t}: {from} -> {to}</c>, with <c>finished</c> after the last beat.
    /// <para>
    /// It does not assume a fresh director: it plays the beats from where the director stands, so
    /// a director put back by <see cref="DemoDirector.Restore"/> over a loaded engine carries on.
    /// It observes before it acknowledges, as the shell does, because a restored director that has
    /// observed nothing refuses to leave a beat that chooses its successor.
    /// </para>
    /// <para>
    /// <paramref name="program"/> is the program on screen as the run starts, and stays on screen
    /// until the director first stands on the <c>fix</c> beat, then <paramref name="fix"/> does.
    /// <paramref name="entered"/> fires for a beat before that switch, so the callback at the fix
    /// beat still sees the program the player has yet to correct, and the debrief after it sees the
    /// fixed one. A run resumed past the fix is handed the fixed program as
    /// <paramref name="program"/>, which is what its checkpoint holds. The Programs view
    /// counts as open once the director is at or past the <c>program</c> beat, which is sticky in
    /// the way the shell's is, and is found by id in <see cref="PublisherDemo.Beats"/> so a
    /// reordered list moves it.
    /// </para>
    /// <para>
    /// <paramref name="entered"/> is called once for the beat the run starts on and once for each
    /// beat entered after it. <paramref name="beforeObserve"/> is called before each observation
    /// with the state the director is about to read, which is how a test learns the tick an
    /// objective first showed done. <see cref="TickLimit"/> counts ticks from the state given, not
    /// from tick zero, so a resumed run gets the same budget as a fresh one.
    /// </para>
    /// <para>
    /// While Mara checks (<c>prepare</c>) the run takes the beat's suggestions as the hint words them:
    /// ASSEMBLE a second extraction bot, launch both to the Shallow Rift with the second in bay 2, and
    /// unload the craft when it is home. <paramref name="takeSuggestions"/> false skips them, which is
    /// how a test shows the beat waits on her reply and nothing else.
    /// </para>
    /// </summary>
    /// <exception cref="InvalidOperationException">A command the presenter would press was refused; the message is the kernel's reason.</exception>
    public static IReadOnlyList<string> Run(
        SimulationEngine engine,
        ContentCatalog catalog,
        Scenario scenario,
        DemoDirector director,
        MissionProgram program,
        MissionProgram fix,
        Action<BeatEntered>? entered = null,
        Action<DemoDirector, DemoState>? beforeObserve = null,
        bool takeSuggestions = true)
    {
        var rift = catalog.Stratum(Rift) ?? throw new ArgumentException($"The catalog has no site '{Rift}'.", nameof(catalog));
        var corridor = catalog.Stratum(DayBehind) ?? throw new ArgumentException($"The catalog has no site '{DayBehind}'.", nameof(catalog));
        var slot = scenario.Facilities.Single(f => f.Id == Pad);
        var programIndex = IndexOf("program");

        var transitions = new List<string>();
        var shown = program;
        var fixMade = false;
        var endTick = engine.Snapshot.Tick + TickLimit;

        bool ProgramOpen() => director.Index >= programIndex;

        // Every trip at or before the latest judged one is retired, as the director retires them.
        bool Retired(MissionState mission) =>
            director.LastDebrief is { } last && mission.Id.Value <= last.Mission.Value;

        IReadOnlyList<MissionState> Undebriefed(StratumId site) => engine.Snapshot.Missions
            .Where(m => m.Site == site && !Retired(m))
            .ToList();

        DemoState StateNow() => new(engine.Snapshot, shown, ProgramOpen(),
            engine.Snapshot.Missions.Where(m => m.Site == DayBehind && Retired(m)).Select(m => m.Id).ToHashSet(),
            director.LastDebrief, director.LeadSubmittedAt);

        void Enter()
        {
            entered?.Invoke(new BeatEntered(director.Visit, director.Current.Id, engine, director, shown));
            fixMade |= director.Current.Id == "fix";
            shown = fixMade ? fix : program;
        }

        // One director call, and the record of whatever it moved.
        void Step(Action call)
        {
            var before = (director.Visit, director.Stage, director.Current.Id);
            call();
            var tick = engine.Snapshot.Tick;

            if (director.Stage == DirectorStage.Finished && before.Stage != DirectorStage.Finished)
                transitions.Add($"tick {tick}: {before.Id} -> finished");
            else if (director.Visit != before.Visit)
            {
                transitions.Add($"tick {tick}: {before.Id} -> {director.Current.Id}");
                Enter();
            }
        }

        void Settle()
        {
            bool moved;
            do
            {
                var before = (director.Visit, director.Stage);
                beforeObserve?.Invoke(director, StateNow());

                Step(() => director.Observe(engine.Snapshot, shown, ProgramOpen()));
                if (director.Stage == DirectorStage.Briefing)
                {
                    // The acknowledge records the beat's story flag first, as the overlay's does, so
                    // the lawyer's plate opens the day-behind site before the evidence bot's beat is entered.
                    if (director.Current.FlagToRecord(engine.Snapshot) is { } flag
                        && engine.Execute(new RecordStoryFlag(flag)) is CommandRefused refused)
                        throw new InvalidOperationException($"On '{director.Current.Id}' at tick {engine.Snapshot.Tick}, the kernel refused the story flag '{flag}': {refused.Reason}");
                    Step(director.Acknowledge);
                }

                moved = (director.Visit, director.Stage) != before;
            }
            while (moved && director.Stage != DirectorStage.Finished);
        }

        void Press(Command command)
        {
            var result = engine.Execute(command);
            if (result is CommandRefused refused)
                throw new InvalidOperationException($"On '{director.Current.Id}' at tick {engine.Snapshot.Tick}, the kernel refused {command.GetType().Name}: {refused.Reason}");
            Settle();
        }

        int IndexOf(string id)
        {
            for (var i = 0; i < PublisherDemo.Beats.Count; i++)
            {
                if (PublisherDemo.Beats[i].Id == id)
                    return i;
            }

            throw new InvalidOperationException($"The demo has no beat '{id}'.");
        }

        // Launching the pad, shared by the rift, the corridor and the fix, the way the presenter
        // does it: LAUNCH opens the holoscreen, which is a composer built afresh, refreshed against
        // the snapshot, told the mission type and the site, and CONFIRM LAUNCH issues its command.
        // The playthrough issues the screen's command and never one of its own, so a composer that
        // formed a different launch would change the checkpoints and fail their test, not pass the
        // demo by a path the screen does not take. The press waits while the screen has no command,
        // which is while the site's bot is not free in the hangar (a bot still held for the plan that
        // made it is not), and the screen's CONFIRM LAUNCH stands disabled.
        void Launch(StratumDefinition site)
        {
            var composer = new LaunchComposer(catalog, scenario, Pad);
            composer.Refresh(engine.Snapshot);
            // The screen refuses a locked kind or site (a story lock, step C), and a playthrough that
            // ignored the answer would launch whatever the composer was left on: on a scenario whose
            // locks the demo's path never opens, the wrong trip, silently. It fails by name instead.
            if (!composer.ChooseKind(site.Kind))
                throw new InvalidOperationException($"On '{director.Current.Id}' at tick {engine.Snapshot.Tick}, the launch screen would not take the {site.Kind} kind for '{site.Id}': {composer.KindLock(site.Kind) ?? "it is not offered"}.");
            if (!composer.ChooseSite(site.Id))
                throw new InvalidOperationException($"On '{director.Current.Id}' at tick {engine.Snapshot.Tick}, the launch screen would not take the site '{site.Id}': {composer.SiteLock(site.Id) ?? "it is not offered"}.");
            if (composer.Command is { } launch)
                Press(launch);
        }

        // The wait's crew trip, on the same screen: it opens with the crew last sent, one bot, and the
        // presenter puts the second in bay 2 (bays count from 1). Fill refuses while the second bot is
        // not free in the hangar, and then nothing is pressed, as CONFIRM LAUNCH would have launched one.
        void LaunchCrew()
        {
            var composer = new LaunchComposer(catalog, scenario, Pad);
            composer.Refresh(engine.Snapshot);
            if (!composer.ChooseKind(rift.Kind) || !composer.ChooseSite(rift.Id))
                throw new InvalidOperationException($"On '{director.Current.Id}' at tick {engine.Snapshot.Tick}, the launch screen would not take the Shallow Rift.");
            if (composer.Fill(2, ExtractionBot) && composer.Command is { Bots: 2 } launch)
                Press(launch);
        }

        // While Mara checks: the Rift trip flown since the lead went in, if any. The rift beat's
        // one-bot trip left before it, so it is never mistaken for the crew's.
        MissionState? CrewTrip(WorldSnapshot snapshot) =>
            snapshot.Missions.LastOrDefault(m => m.Site == Rift && m.DepartedAtTick >= director.LeadSubmittedAt);

        long ExtractionBotsAboard(WorldSnapshot snapshot) =>
            snapshot.Storages.Sum(s => s.Items.Where(i => i.Id == ExtractionBot).Sum(i => i.Amount));

        // The first beat's entry is the run's own start: the director has not moved to reach it.
        Enter();
        Settle();

        while (director.Stage != DirectorStage.Finished && engine.Snapshot.Tick < endTick)
        {
            var snapshot = engine.Snapshot;
            if (director.Stage == DirectorStage.Tracking)
            {
                switch (director.Current.Id)
                {
                    case "build_pad" when !snapshot.Executors.Any(e => e.Id == Pad && e.Built)
                                          && ConstructionProgress.ActivePlan(snapshot, Pad) is null:
                        var order = ConstructionOrder.For(catalog.Facility(slot.Archetype)!, slot.Id, slot.LocalStorage)!;
                        Press(new OrderGoal(order.Goal, order.Destination));
                        break;

                    case "extraction_bot" when !director.Ticks[0] && !RecipeOrder.UnderWay(snapshot, ExtractionBot):
                        Press(RecipeOrder.For(catalog, scenario, ExtractionBot)!.Order);
                        break;

                    case "evidence_bot" when !director.Ticks[0] && !RecipeOrder.UnderWay(snapshot, EvidenceBot):
                        Press(RecipeOrder.For(catalog, scenario, EvidenceBot)!.Order);
                        break;

                    case "rift" when !snapshot.Missions.Any(m => m.Site == Rift):
                        Launch(rift);
                        break;

                    // The craft is home: the bot is back in the hangar, and what it brought goes to the hold.
                    case "rift" when snapshot.Missions.Any(m => m.Site == Rift && m.Phase == MissionPhase.Delivered):
                        foreach (var unload in PadCargo.Unload(snapshot, scenario, PadHold))
                            Press(unload);
                        break;

                    case "watch" when Undebriefed(DayBehind).Count == 0:
                        Launch(corridor);
                        break;

                    // The bot came home to the hangar: the fix relaunches it.
                    case "fix" when Undebriefed(DayBehind).Count == 0:
                        Launch(corridor);
                        break;

                    // While Mara checks: a second extraction bot, then both to the Rift, then unload.
                    case "prepare" when takeSuggestions && CrewTrip(snapshot) is null
                                        && ExtractionBotsAboard(snapshot) < 2_000:
                        if (!RecipeOrder.UnderWay(snapshot, ExtractionBot))
                            Press(RecipeOrder.For(catalog, scenario, ExtractionBot)!.Order);
                        break;

                    case "prepare" when takeSuggestions && CrewTrip(snapshot) is null:
                        LaunchCrew();
                        break;

                    case "prepare" when takeSuggestions && CrewTrip(snapshot) is { Phase: MissionPhase.Delivered }:
                        foreach (var unload in PadCargo.Unload(snapshot, scenario, PadHold))
                            Press(unload);
                        break;
                }
            }

            engine.Advance(1);
            Settle();
        }

        return transitions;
    }
}
