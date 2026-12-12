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

    /// <summary>The preset with rule 3 told to wait for the patrol before it takes the sample.</summary>
    private static MissionProgram Fixed() => new(ArchiveRetrieval.Preset.Rules
        .Select((rule, i) => i != 2
            ? rule
            : new MissionRule(rule.When, new MissionStatement[]
            {
                new MissionAction(MissionActionKind.WaitForPatrol), new MissionAction(MissionActionKind.TakeSample),
            }))
        .ToList());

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
    /// The presenter's path over the shipped vessel, by commands the shell can issue and nothing else.
    /// The program on screen is <paramref name="firstTrip"/> until the fix beat is reached, then
    /// <paramref name="afterFix"/>; the program view counts as open from the program beat on.
    /// </summary>
    private static Played PlayThrough(MissionProgram firstTrip, MissionProgram afterFix)
    {
        var engine = new Vessel().Engine;
        var director = PublisherDemo.CreateDirector();
        var rift = Vessel.Catalog.Stratum(Rift)!;
        var archive = Vessel.Catalog.Stratum(Archive)!;

        var firstDone = new Dictionary<(string Beat, int Objective), long>();
        var leftAt = new Dictionary<string, long>();
        var transitions = new List<string>();
        var debriefs = new List<OutcomeKind>();
        var program = firstTrip;
        var programOpen = false;
        DebriefRecord? lastDebrief = null;

        // What the objectives saw: every trip at or before the latest judged one is retired.
        DemoState StateNow() => new(engine.Snapshot, program, programOpen,
            engine.Snapshot.Missions
                .Where(m => m.Site == Archive && director.LastDebrief is { } last && m.Id.Value <= last.Mission.Value)
                .Select(m => m.Id)
                .ToHashSet(),
            director.LastDebrief);

        // One director call, and the record of whatever it moved.
        void Step(Action call)
        {
            var before = (director.Index, director.Stage, Id: director.Current.Id);
            call();
            var tick = engine.Snapshot.Tick;

            var left = director.Index != before.Index || (director.Stage == DirectorStage.Finished && before.Stage != DirectorStage.Finished);
            if (left)
            {
                leftAt.TryAdd(before.Id, tick);
                transitions.Add($"tick {tick}: {before.Id} -> {(director.Stage == DirectorStage.Finished ? "finished" : director.Current.Id)}");
            }

            if (director.LastDebrief is { } judged && !ReferenceEquals(judged, lastDebrief))
            {
                lastDebrief = judged;
                debriefs.Add(judged.Outcome.Kind);
            }
        }

        void Settle()
        {
            bool moved;
            do
            {
                if (director.Current.Id == "program")
                    programOpen = true;
                if (director.Current.Id == "fix")
                    program = afterFix;

                var beat = director.Current;
                var before = (director.Index, director.Stage);
                for (var i = 0; i < beat.Objectives.Count; i++)
                {
                    if (!firstDone.ContainsKey((beat.Id, i)) && beat.Objectives[i].Done(StateNow()))
                        firstDone[(beat.Id, i)] = engine.Snapshot.Tick;
                }

                Step(() => director.Observe(engine.Snapshot, program, programOpen));
                if (director.Stage == DirectorStage.Briefing)
                    Step(director.Acknowledge);

                moved = (director.Index, director.Stage) != before;
            }
            while (moved && director.Stage != DirectorStage.Finished);
        }

        void Press(Command command)
        {
            var result = engine.Execute(command);
            Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
            Settle();
        }

        bool Launched(StratumId site) => engine.Snapshot.Missions.Any(m => m.Site == site);

        var padBuilt = false;
        var assembled = new HashSet<ItemId>();
        var loadedFor = new HashSet<StratumId>();
        var unloaded = false;
        var relaunched = false;
        Settle();

        while (director.Stage != DirectorStage.Finished && engine.Snapshot.Tick < Units.TicksPerHour * 2)
        {
            var snapshot = engine.Snapshot;
            switch (director.Stage == DirectorStage.Tracking ? director.Current.Id : "")
            {
                case "build_pad" when !padBuilt:
                    var slot = Vessel.Scenario.Facilities.Single(f => f.Id == Pad);
                    var order = ConstructionOrder.For(Vessel.Catalog.Facility(slot.Archetype)!, slot.Id, slot.LocalStorage)!;
                    Press(new OrderGoal(order.Goal, order.Destination));
                    padBuilt = true;
                    break;

                case "extraction_bot" when assembled.Add(ExtractionBot):
                    Press(RecipeOrder.For(Vessel.Catalog, ExtractionBot)!.Order);
                    break;

                case "rift" when loadedFor.Add(Rift):
                    foreach (var load in PadCargo.Load(snapshot, rift, PadHold))
                        Press(load);
                    break;

                case "rift" when !Launched(Rift) && PadCargo.Shortfall(snapshot, rift, PadHold).Count == 0:
                    Press(new LaunchExpedition(Pad, Rift));
                    break;

                case "rift" when !unloaded && snapshot.Missions.Any(m => m.Site == Rift && m.Phase == MissionPhase.Delivered):
                    foreach (var unload in PadCargo.Unload(snapshot, Vessel.Scenario, PadHold, rift))
                        Press(unload);
                    unloaded = true;
                    break;

                case "evidence_bot" when assembled.Add(EvidenceBot):
                    Press(RecipeOrder.For(Vessel.Catalog, EvidenceBot)!.Order);
                    break;

                case "archive" when loadedFor.Add(Archive):
                    foreach (var load in PadCargo.Load(snapshot, archive, PadHold))
                        Press(load);
                    break;

                case "archive" when !Launched(Archive) && PadCargo.Shortfall(snapshot, archive, PadHold).Count == 0:
                    Press(new LaunchExpedition(Pad, Archive));
                    break;

                // The bot is still on the pad: the fix relaunches without an unload.
                case "fix" when !relaunched && PadCargo.Shortfall(snapshot, archive, PadHold).Count == 0:
                    Press(new LaunchExpedition(Pad, Archive));
                    relaunched = true;
                    break;
            }

            engine.Advance(1);
            Settle();
        }

        foreach (var line in transitions)
            TestContext.Out.WriteLine(line);

        Assert.That(engine.ClaimInvariantViolations(), Is.Empty);
        return new Played(director, engine, leftAt, firstDone, transitions, debriefs);
    }

    [Test]
    public void TheDemo_PlaysThroughOnTheShippedVessel()
    {
        var played = PlayThrough(ArchiveRetrieval.Preset, Fixed());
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

    [Test]
    public void AFixBeforeTheFirstLaunch_GoesStraightToTheEvidence()
    {
        var played = PlayThrough(Fixed(), Fixed());

        Assert.That(played.Director.Stage, Is.EqualTo(DirectorStage.Finished), $"stuck on {played.Director.Current.Id}");
        Assert.That(played.Debriefs, Is.EqualTo(new[] { OutcomeKind.Recovered }));
        Assert.That(played.LeftAt.Keys, Does.Not.Contain("fix"));
        Assert.That(played.Transitions, Has.None.Contain("fix"));
        Assert.That(played.Transitions.Select(t => t[(t.IndexOf(": ", StringComparison.Ordinal) + 2)..]),
            Does.Contain("debrief -> evidence"));
    }
}
