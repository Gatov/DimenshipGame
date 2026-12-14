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
    public void TheDemo_HasTheSpecsElevenBeats_InOrder()
    {
        var beats = PublisherDemo.Beats;

        Assert.That(beats.Select(b => b.Id), Is.EqualTo(new[]
        {
            "intro", "build_pad", "extraction_bot", "rift", "lawyer", "evidence_bot", "program", "archive",
            "debrief", "fix", "evidence",
        }));
        Assert.That(beats.Select(b => b.Kind), Is.EqualTo(new[]
        {
            BeatKind.Plate, BeatKind.Directive, BeatKind.Directive, BeatKind.Directive, BeatKind.Plate,
            BeatKind.Directive, BeatKind.Directive, BeatKind.Directive, BeatKind.Debrief, BeatKind.Directive,
            BeatKind.Plate,
        }));
        Assert.That(beats.Where(b => b.Kind == BeatKind.Directive).Select(b => b.Kicker),
            Is.EqualTo(new[] { "DIRECTIVE 1", "DIRECTIVE 2", "DIRECTIVE 3", "DIRECTIVE 4", "DIRECTIVE 5", "DIRECTIVE 6", "DIRECTIVE 7" }));
        Assert.That(beats.Where(b => b.Kind != BeatKind.Directive).Select(b => b.Kicker), Is.All.Empty);
        Assert.That(beats.Select(b => b.Objectives.Count), Is.EqualTo(new[] { 0, 1, 1, 4, 0, 1, 1, 3, 0, 2, 0 }));
    }

    /// <summary>
    /// The lawyer's plate is now built from the campaign's copy (<c>StoryPlates.Lawyer</c>), and the
    /// demo must not notice: the same sentence, the same drawing, no kicker, title or objective, so the
    /// checkpoints and a rehearsal see the beat they saw before the copy moved.
    /// </summary>
    [Test]
    public void OnlyTheLawyersPlate_RecordsAStoryFlag_AndItIsTheLawyersRequest()
    {
        // Campaign has the story's locks on, and the Archive waits for this flag: acknowledging her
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
            "The evidence bot runs Archive Retrieval: walk to the archive, find the record shelf, take a sample, come home.",
            "Read it through before the bot goes.",
        }));
        Assert.That(Beat("program").Objectives.Single().Text, Is.EqualTo("Archive Retrieval is open in Programs"));
        Assert.That(Beat("program").OpensProgram, Is.EqualTo(ArchiveRetrieval.Key));
        Assert.That(Beat("program").Hint, Is.EqualTo("Programs, then Archive Retrieval in the list."));

        Assert.That(Beat("archive").Objectives.Select(o => o.Text), Is.EqualTo(new[]
        {
            "The evidence bot is in the hangar", "Launched to the Native Strata Archive", "The craft is home",
        }));
        Assert.That(Beat("archive").Body, Is.EqualTo(new[] { "Send the evidence bot to the Native Strata Archive and bring the craft home." }));
        Assert.That(Beat("archive").Hint, Is.EqualTo(
            "Select Launch Pad 1 and press LAUNCH. On the screen choose INVESTIGATION and the Native Strata Archive, then CONFIRM LAUNCH."));

        var debrief = Beat("debrief");
        Assert.That(debrief.Title, Is.EqualTo("Debrief"));
        Assert.That(debrief.Body, Is.Empty);
        Assert.That(debrief.Hint, Is.EqualTo("In rule 3, add MISSION \u00b7 WAIT UNTIL CLEAR before TAKE SAMPLE."));

        var fix = Beat("fix");
        Assert.That(fix.Title, Is.EqualTo("Fix the program"));
        Assert.That(fix.Body, Is.EqualTo(new[]
        {
            "The debrief names the rule that fired. Change the program so the bot accounts for it, then send the bot again.",
        }));
        Assert.That(fix.Objectives.Select(o => o.Text), Is.EqualTo(new[] { "Relaunched to the archive", "The craft is home" }));
        Assert.That(fix.Hint, Is.EqualTo("Programs, Archive Retrieval. Then LAUNCH on Launch Pad 1: INVESTIGATION, the Native Strata Archive, CONFIRM LAUNCH."));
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
        new(snapshot, ArchiveRetrieval.Preset, false, new HashSet<MissionId>(), last);

    [Test]
    public void TheDebrief_GoesToTheEvidenceWhenRecovered_AndToTheFixOtherwise()
    {
        var debrief = PublisherDemo.Beats.Single(b => b.Id == "debrief");
        DebriefRecord Record(OutcomeKind kind) =>
            new(new MissionId(1), new MissionOutcome(kind, "", Array.Empty<string>()), 1, kind == OutcomeKind.Recovered ? 0 : 1);

        Assert.That(debrief.Next!(StateOf(null!, Record(OutcomeKind.Recovered))), Is.EqualTo("evidence"));
        Assert.That(debrief.Next!(StateOf(null!, Record(OutcomeKind.Scorched))), Is.EqualTo("fix"));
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
    public void TheCreatedDirector_JudgesTheArchive_AndStartsOnTheIntro()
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
        var played = PlayThrough(ArchiveRetrieval.Preset, DemoPlaythrough.AuthoredFix);
        var director = played.Director;

        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished), $"stuck on {director.Current.Id} at tick {played.Engine.Snapshot.Tick}");
        Assert.That(played.Engine.Snapshot.Tick, Is.LessThanOrEqualTo(Units.TicksPerHour * 2));
        Assert.That(played.Debriefs, Is.EqualTo(new[] { OutcomeKind.Scorched, OutcomeKind.Recovered }));
        Assert.That(played.LeftAt.Keys, Is.EquivalentTo(PublisherDemo.Beats.Select(b => b.Id)));
        Assert.That(played.Transitions.Select(t => t[(t.IndexOf(": ", StringComparison.Ordinal) + 2)..]), Is.EqualTo(new[]
        {
            "intro -> build_pad", "build_pad -> extraction_bot", "extraction_bot -> rift", "rift -> lawyer",
            "lawyer -> evidence_bot", "evidence_bot -> program", "program -> archive", "archive -> debrief",
            "debrief -> fix", "fix -> debrief", "debrief -> evidence", "evidence -> finished",
        }));

        // A directive is left on the tick its last objective first showed done, never before and never later.
        foreach (var beat in PublisherDemo.Beats.Where(b => b.Objectives.Count > 0))
        {
            for (var i = 0; i < beat.Objectives.Count; i++)
                Assert.That(played.FirstDone.ContainsKey((beat.Id, i)), Is.True, $"{beat.Id} objective {i}: {beat.Objectives[i].Text}");

            var lastTicked = beat.Objectives.Select((_, i) => played.FirstDone[(beat.Id, i)]).Max();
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
                ArchiveRetrieval.Preset, DemoPlaythrough.AuthoredFix,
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
        bool Done() => objective.Done(new DemoState(engine.Snapshot, ArchiveRetrieval.Preset, false,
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
