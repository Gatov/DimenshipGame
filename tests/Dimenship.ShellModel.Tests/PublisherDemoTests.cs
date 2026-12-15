using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Demo;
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
    public void TheDemo_HasItsThirteenBeats_InOrder()
    {
        var beats = PublisherDemo.Beats;

        Assert.That(beats.Select(b => b.Id), Is.EqualTo(new[]
        {
            "intro", "build_pad", "extraction_bot", "rift", "lawyer", "evidence_bot", "program", "watch",
            "debrief", "fix", "lead", "prepare", "reply",
        }));
        Assert.That(beats.Select(b => b.Kind), Is.EqualTo(new[]
        {
            BeatKind.Plate, BeatKind.Directive, BeatKind.Directive, BeatKind.Directive, BeatKind.Plate,
            BeatKind.Directive, BeatKind.Directive, BeatKind.Directive, BeatKind.Debrief, BeatKind.Directive,
            BeatKind.Plate, BeatKind.Directive, BeatKind.Plate,
        }));
        Assert.That(beats.Where(b => b.Kind == BeatKind.Directive).Select(b => b.Kicker),
            Is.EqualTo(new[] { "DIRECTIVE 1", "DIRECTIVE 2", "DIRECTIVE 3", "DIRECTIVE 4", "DIRECTIVE 5", "DIRECTIVE 6", "DIRECTIVE 7", "DIRECTIVE 8" }));
        Assert.That(beats.Where(b => b.Kind != BeatKind.Directive).Select(b => b.Kicker), Is.All.Empty);
        Assert.That(beats.Select(b => b.Objectives.Count), Is.EqualTo(new[] { 0, 1, 1, 4, 0, 1, 1, 3, 0, 2, 0, 4, 0 }));
    }

    [Test]
    public void TheDemoEnds_OnMarasReply()
    {
        var beats = PublisherDemo.Beats;

        Assert.That(beats.Select(b => b.Id).TakeLast(5), Is.EqualTo(new[] { "debrief", "fix", "lead", "prepare", "reply" }));
        Assert.That(beats[^1].Kind, Is.EqualTo(BeatKind.Plate));
        Assert.That(beats[^1].Art, Is.EqualTo(new[] { "demo/lawyer.svg" }));
        Assert.That(beats[^1].Body, Has.Count.EqualTo(1));
        Assert.That(beats[^1].Body[0], Does.StartWith("Mara: \u201cThe cleaner remembers that corridor"));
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

    [Test]
    public void TheWait_OnlyWaitsForMara()
    {
        var prepare = PublisherDemo.Beats.Single(b => b.Id == "prepare");

        Assert.That(prepare.Kicker, Is.EqualTo("DIRECTIVE 8"));
        Assert.That(prepare.Art, Is.EqualTo(new[] { "demo/launch_pad.svg" }));
        Assert.That(prepare.Objectives.Select(o => (o.Text, o.Suggested)), Is.EqualTo(new[]
        {
            ("A second extraction bot is assembled", true),
            ("Two bots sent to the Shallow Rift", true),
            ("The craft is home", true),
            ("Mara's reply arrives", false),
        }));
        Assert.That(PublisherDemo.Beats.Where(b => b.Id != "prepare").SelectMany(b => b.Objectives).Where(o => o.Suggested), Is.Empty);
    }

    [Test]
    public void MarasReply_ArrivesReplyLagTicksAfterTheLead_AndStays()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        const long lead = 400;
        DemoState At(long tick, long? submitted) =>
            new(snapshot with { Tick = tick }, CorridorWatch.Preset, false, new HashSet<MissionId>(), null, submitted);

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
        var prepare = PublisherDemo.Beats.Single(b => b.Id == "prepare");
        var crew = prepare.Objectives.Single(o => o.Text == "Two bots sent to the Shallow Rift");
        var home = prepare.Objectives.Single(o => o.Text == "The craft is home");
        var rift = Vessel.Catalog.Strata.Single(s => s.Id.Value == "shallow_rift");
        var hold = Vessel.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!.CraftHold;
        MissionState Trip(long id, long departed, int bots, MissionPhase phase) =>
            new(new MissionId(id), rift.Id, new ExecutorId("dock_a"), MissionKind.Mining, phase, departed, null,
                new[] { new ItemAmount(new ItemId("extraction_bot"), bots * 1_000L) }, new StorageId("dock_a_hold"),
                SiteWork.Of(rift, hold, bots));
        const long lead = 900;
        DemoState With(params MissionState[] missions) =>
            new(vessel.Engine.Snapshot with { Tick = 2_000, Missions = missions }, CorridorWatch.Preset, false,
                new HashSet<MissionId>(), null, lead);

        var oneBotBefore = Trip(1, 300, 1, MissionPhase.Delivered);
        var twoBotsBefore = Trip(1, 300, 2, MissionPhase.Delivered);
        var oneBotAfter = Trip(2, 1_000, 1, MissionPhase.Delivered);
        var twoBotsAfter = Trip(3, 1_000, 2, MissionPhase.Working);

        Assert.That(crew.Done(With(oneBotBefore)), Is.False);
        Assert.That(crew.Done(With(twoBotsBefore)), Is.False);
        Assert.That(crew.Done(With(oneBotBefore, oneBotAfter)), Is.False);
        Assert.That(home.Done(With(oneBotBefore, oneBotAfter)), Is.False);
        Assert.That(crew.Done(With(oneBotBefore, twoBotsAfter)), Is.True);
        Assert.That(home.Done(With(oneBotBefore, twoBotsAfter)), Is.False);
        Assert.That(home.Done(With(oneBotBefore, twoBotsAfter with { Phase = MissionPhase.Delivered })), Is.True);
    }

    /// <summary>
    /// The lawyer's plate is now built from the campaign's copy (<c>StoryPlates.Lawyer</c>), and the
    /// demo must not notice: the same sentence, the same drawing, no kicker, title or objective, so the
    /// checkpoints and a rehearsal see the beat they saw before the copy moved.
    /// </summary>
    [Test]
    public void OnlyTheLawyersPlate_RecordsAStoryFlag_AndItIsTheLawyersRequest()
    {
        // Campaign has the story's locks on, and the day-behind site waits for this flag: acknowledging her
        // plate is what opens it, as the campaign's own lawyer plate does on its first close.
        Assert.That(
            PublisherDemo.Beats.Where(b => b.RecordsFlag is not null).Select(b => (b.Id, b.RecordsFlag)),
            Is.EqualTo(new[] { ("lawyer", (string?)LawyerRequest.Flag) }));
    }

    [Test]
    public void TheLawyersPlate_IsUnchanged_ByComingFromTheSharedCopy()
    {
        var lawyer = PublisherDemo.Beats.Single(b => b.Id == "lawyer");

        Assert.That(lawyer.Kind, Is.EqualTo(BeatKind.Plate));
        Assert.That(lawyer.Kicker, Is.Empty);
        Assert.That(lawyer.Title, Is.Empty);
        Assert.That(lawyer.Body, Is.EqualTo(new[]
        {
            "A message, stretched thin across the strata, from Mara Quell, my lawyer: \u201cThey close the case at dawn, home time. Bring me something real.\u201d",
        }));
        Assert.That(lawyer.Objectives, Is.Empty);
        Assert.That(lawyer.Hint, Is.Null);
        Assert.That(lawyer.Art, Is.EqualTo(new[] { "demo/lawyer.svg" }));
        Assert.That(lawyer.Next, Is.Null);
        Assert.That(lawyer.OpensProgram, Is.Null);
    }

    [Test]
    public void TheBeatsThatChangedForThePrograms_SayWhatTheSpecSays()
    {
        Beat Beat(string id) => PublisherDemo.Beats.Single(b => b.Id == id);

        Assert.That(Beat("extraction_bot").Objectives.Single().Text, Is.EqualTo("An extraction bot is assembled"));
        Assert.That(Beat("extraction_bot").Hint, Is.EqualTo("Open Robotics, select Extraction Bot and press ASSEMBLE."));
        Assert.That(Beat("evidence_bot").Objectives.Single().Text, Is.EqualTo("An evidence bot is assembled"));
        Assert.That(Beat("evidence_bot").Hint, Is.EqualTo("Open Robotics, select Evidence Bot and press ASSEMBLE."));

        Assert.That(Beat("program").Body, Is.EqualTo(new[]
        {
            "The evidence bot runs Corridor Watch: it targets the nearest objective, the lab door, and its Evidence Collector walks it into reach and records what passes. Holding a recording, it comes home.",
            "Read it through before the bot goes.",
        }));
        Assert.That(Beat("program").Objectives.Single().Text, Is.EqualTo("Corridor Watch is open in Programs"));
        Assert.That(Beat("program").OpensProgram, Is.EqualTo(CorridorWatch.Key));
        Assert.That(Beat("program").Hint, Is.EqualTo("Programs, then Corridor Watch in the list."));

        Assert.That(Beat("watch").Objectives.Select(o => o.Text), Is.EqualTo(new[]
        {
            "The evidence bot is in the hangar", "Launched to the Native Strata · a day behind", "The craft is home",
        }));
        Assert.That(Beat("evidence_bot").Body, Is.EqualTo(new[] { "Watching that night again needs a bot that can watch unseen. Have the factory make an evidence bot." }));
        Assert.That(Beat("watch").Title, Is.EqualTo("Watch the night again"));
        Assert.That(Beat("watch").Body, Is.EqualTo(new[] { "A stratum a day behind home still has the night Varn died to come. Send the evidence bot to watch the corridor outside his lab, and bring the craft home." }));
        Assert.That(Beat("watch").Hint, Is.EqualTo(
            "Select Launch Pad 1 and press LAUNCH. On the screen choose INVESTIGATION and NATIVE STRATA \u00b7 A DAY BEHIND, then CONFIRM LAUNCH."));

        var debrief = Beat("debrief");
        Assert.That(debrief.Title, Is.EqualTo("Debrief"));
        Assert.That(debrief.Body, Is.Empty);
        Assert.That(debrief.Hint, Is.EqualTo("+ ADD NEW RULE. Drop CONTACT on its EVERY TICK (nearest hostile distance less than 25 m) and HOLD POSITION under its THEN."));

        var fix = Beat("fix");
        Assert.That(fix.Title, Is.EqualTo("Fix the program"));
        Assert.That(fix.Body, Is.EqualTo(new[]
        {
            "The debrief says who saw the bot, from how far, and what the bot was doing. Change the program so the bot reacts in time, then send the bot again.",
        }));
        Assert.That(fix.Objectives.Select(o => o.Text), Is.EqualTo(new[] { "Relaunched to the corridor", "The craft is home" }));
        Assert.That(fix.Hint, Is.EqualTo("Programs, Corridor Watch. Then LAUNCH on Launch Pad 1: INVESTIGATION, NATIVE STRATA \u00b7 A DAY BEHIND, CONFIRM LAUNCH."));
        Assert.That(fix.Next!(StateOf(null!, null)), Is.EqualTo("debrief"));
    }

    [Test]
    public void TheRiftBeat_LaunchesTheBotFromTheHangar_AndSaysSo()
    {
        var rift = PublisherDemo.Beats.Single(b => b.Id == "rift");

        Assert.That(rift.Body, Is.EqualTo(new[] { "Launch the bot to the Shallow Rift and bring the Matter Mix into the hold." }));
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
        Assert.That(objective.Done(StateOf(vessel.Engine.Snapshot, null)), Is.False, "no bot yet");

        vessel.PutInHangar(new ItemId("extraction_bot"));
        vessel.Engine.Advance(1);

        Assert.That(objective.Done(StateOf(vessel.Engine.Snapshot, null)), Is.True);
    }

    private static DemoState StateOf(WorldSnapshot snapshot, DebriefRecord? last) =>
        new(snapshot, CorridorWatch.Preset, false, new HashSet<MissionId>(), last);

    [Test]
    public void TheDebrief_GoesToTheEvidenceWhenRecorded_AndToTheFixOtherwise()
    {
        var debrief = PublisherDemo.Beats.Single(b => b.Id == "debrief");
        DebriefRecord Record(OutcomeKind kind) =>
            new(new MissionId(1), new MissionOutcome(kind, "", Array.Empty<string>()), 1, kind == OutcomeKind.Recorded ? 0 : 1);

        Assert.That(debrief.Next!(StateOf(null!, Record(OutcomeKind.Recorded))), Is.EqualTo("lead"));
        Assert.That(debrief.Next!(StateOf(null!, Record(OutcomeKind.Spotted))), Is.EqualTo("fix"));
        Assert.That(debrief.Next!(StateOf(null!, Record(OutcomeKind.Stalled))), Is.EqualTo("fix"));
        Assert.That(debrief.Next!(StateOf(null!, null)), Is.EqualTo("fix"));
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
    public void TheCreatedDirector_JudgesTheDayBehind_AndStartsOnTheIntro()
    {
        var director = PublisherDemo.CreateDirector();

        Assert.That(director.Current.Id, Is.EqualTo("intro"));
        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Briefing));
    }

    /// <summary>What a play-through saw: the director's end, and the record of how it got there.</summary>
    private sealed record Played(
        DemoDirector Director,
        SimulationEngine Engine,
        IReadOnlyDictionary<string, long> LeftAt,
        IReadOnlyDictionary<(string Beat, int Objective), long> FirstDone,
        IReadOnlyList<string> Transitions,
        IReadOnlyList<OutcomeKind> Debriefs);

    /// <summary>
    /// The presenter's path over the shipped vessel (<see cref="DemoPlaythrough"/>), with the record
    /// the assertions need. The program on screen is <paramref name="firstTrip"/> until the fix
    /// beat is reached, then <paramref name="afterFix"/>.
    /// </summary>
    private static Played PlayThrough(MissionProgram firstTrip, MissionProgram afterFix)
    {
        var engine = new Vessel().Engine;
        var director = PublisherDemo.CreateDirector();
        var firstDone = new Dictionary<(string Beat, int Objective), long>();
        var debriefs = new List<OutcomeKind>();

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

        // A debrief judges the trip as it is entered, so what it found is read there.
        void Entered(BeatEntered e)
        {
            if (e.Director.Current.Kind == BeatKind.Debrief)
                debriefs.Add(e.Director.LastDebrief!.Outcome.Kind);
        }

        var transitions = DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Scenario, director, firstTrip, afterFix,
            Entered, beforeObserve: Observing);

        foreach (var line in transitions)
            TestContext.Out.WriteLine(line);

        // The tick each beat was left on, read off the record of how it was left.
        var leftAt = new Dictionary<string, long>();
        foreach (var line in transitions)
        {
            var tick = long.Parse(line["tick ".Length..line.IndexOf(':')]);
            leftAt.TryAdd(line[(line.IndexOf(": ", StringComparison.Ordinal) + 2)..line.IndexOf(" -> ", StringComparison.Ordinal)], tick);
        }

        Assert.That(engine.ClaimInvariantViolations(), Is.Empty);
        return new Played(director, engine, leftAt, firstDone, transitions, debriefs);
    }

    [Test]
    public void TheDemo_PlaysThroughOnTheShippedVessel()
    {
        var played = PlayThrough(CorridorWatch.Preset, DemoPlaythrough.AuthoredFix);
        var director = played.Director;

        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished), $"stuck on {director.Current.Id} at tick {played.Engine.Snapshot.Tick}");
        Assert.That(played.Engine.Snapshot.Tick, Is.LessThanOrEqualTo(Units.TicksPerHour * 2));
        Assert.That(played.Debriefs, Is.EqualTo(new[] { OutcomeKind.Spotted, OutcomeKind.Recorded }));
        Assert.That(played.LeftAt.Keys, Is.EquivalentTo(PublisherDemo.Beats.Select(b => b.Id)));
        Assert.That(played.Transitions.Select(t => t[(t.IndexOf(": ", StringComparison.Ordinal) + 2)..]), Is.EqualTo(new[]
        {
            "intro -> build_pad", "build_pad -> extraction_bot", "extraction_bot -> rift", "rift -> lawyer",
            "lawyer -> evidence_bot", "evidence_bot -> program", "program -> watch", "watch -> debrief",
            "debrief -> fix", "fix -> debrief", "debrief -> lead", "lead -> prepare", "prepare -> reply", "reply -> finished",
        }));

        // A directive is left on the tick its last required objective first showed done, never before
        // and never later; on the presenter's path every suggested one has shown done too.
        foreach (var beat in PublisherDemo.Beats.Where(b => b.Objectives.Count > 0))
        {
            for (var i = 0; i < beat.Objectives.Count; i++)
                Assert.That(played.FirstDone.ContainsKey((beat.Id, i)), Is.True, $"{beat.Id} objective {i}: {beat.Objectives[i].Text}");

            var lastTicked = beat.Objectives.Select((o, i) => (o, i)).Where(x => !x.o.Suggested)
                .Select(x => played.FirstDone[(beat.Id, x.i)]).Max();
            Assert.That(played.LeftAt[beat.Id], Is.EqualTo(lastTicked), beat.Id);
        }

        Assert.That(PublisherDemo.Beats.Select(b => played.LeftAt[b.Id]), Is.Ordered);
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
    [TestCase("extraction_bot", "extraction_bot")]
    [TestCase("evidence_bot", "evidence_bot")]
    public void ABotBeatsObjective_StillHolds_TheTickAfterItFirstHolds(string beatId, string bot)
    {
        var engine = new Vessel().Engine;
        var director = PublisherDemo.CreateDirector();
        try
        {
            DemoPlaythrough.Run(engine, Vessel.Catalog, Vessel.Scenario, director,
                CorridorWatch.Preset, DemoPlaythrough.AuthoredFix,
                beforeObserve: (d, _) =>
                {
                    if (d.Current.Id == beatId && d.Stage == DirectorStage.Tracking)
                        throw new OperationCanceledException();
                });
        }
        catch (OperationCanceledException)
        {
        }

        var objective = PublisherDemo.Beats.Single(b => b.Id == beatId).Objectives.Single();
        bool Done() => objective.Done(new DemoState(engine.Snapshot, CorridorWatch.Preset, false,
            new HashSet<MissionId>(), null));

        Assert.That(engine.Execute(RecipeOrder.For(Vessel.Catalog, Vessel.Scenario, new ItemId(bot))!.Order), Is.Not.InstanceOf<CommandRefused>());
        var start = engine.Snapshot.Tick;
        while (!Done())
        {
            Assert.That(engine.Snapshot.Tick - start, Is.LessThan(FastForward.Cap), "the bot was never made");
            engine.Advance(1);
        }

        engine.Advance(1);

        Assert.That(Done(), Is.True);
    }
}
