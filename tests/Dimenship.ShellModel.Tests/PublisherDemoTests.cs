using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The publisher demo's beat list, and the proof that it can be finished: the director walks it
/// over a real engine on the shipped vessel, driven only by commands the shell can issue.
/// </summary>
public class PublisherDemoTests
{
    private static readonly ExecutorId Pad = new("dock_a");
    private static readonly StorageId PadHold = new("dock_a_hold");
    private static readonly StratumId Rift = new("shallow_rift");
    private static readonly StratumId Archive = new("native_archive");
    private static readonly ItemId ExtractionBot = new("extraction_bot");
    private static readonly ItemId EvidenceBot = new("evidence_bot");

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
            "The evidence bot is on Launch Pad 1", "Launched to the Native Strata Archive", "The craft is home",
        }));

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
        Assert.That(fix.Hint, Is.EqualTo("Programs, Archive Retrieval. Then LAUNCH on Launch Pad 1 with the Native Strata Archive selected."));
        Assert.That(fix.Next!(StateOf(null!, null)), Is.EqualTo("debrief"));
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
    public void EveryStoryString_IsMarkedAPlaceholder_UntilTheOwnerWritesIt()
    {
        foreach (var plate in PublisherDemo.Beats.Where(b => b.Kind == BeatKind.Plate))
        {
            Assert.That(plate.Body, Is.Not.Empty, plate.Id);
            Assert.That(plate.Body, Has.All.StartsWith("[PLACEHOLDER]"), plate.Id);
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
}
