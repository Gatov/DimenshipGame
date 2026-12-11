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

    /// <summary>The demo's objectives read the snapshot only; the program is the preset and its view is closed.</summary>
    private static DemoState StateOf(WorldSnapshot snapshot) =>
        new(snapshot, ArchiveRetrieval.Preset, false, new HashSet<MissionId>(), null);

    [Test]
    public void TheDemo_HasTheSpecsNineBeats_InOrder()
    {
        var beats = PublisherDemo.Beats;

        Assert.That(beats.Select(b => b.Id), Is.EqualTo(new[]
        {
            "intro", "build_pad", "extraction_bot", "rift", "lawyer", "evidence_bot", "program", "archive", "evidence",
        }));
        Assert.That(beats.Select(b => b.Kind), Is.EqualTo(new[]
        {
            BeatKind.Plate, BeatKind.Directive, BeatKind.Directive, BeatKind.Directive, BeatKind.Plate,
            BeatKind.Directive, BeatKind.Directive, BeatKind.Directive, BeatKind.Plate,
        }));
        Assert.That(beats.Where(b => b.Kind == BeatKind.Directive).Select(b => b.Kicker),
            Is.EqualTo(new[] { "DIRECTIVE 1", "DIRECTIVE 2", "DIRECTIVE 3", "DIRECTIVE 4", "DIRECTIVE 5", "DIRECTIVE 6" }));
        Assert.That(beats.Where(b => b.Kind == BeatKind.Plate).Select(b => b.Kicker), Is.All.Empty);
        Assert.That(beats.Select(b => b.Objectives.Count), Is.EqualTo(new[] { 0, 1, 1, 4, 0, 1, 0, 3, 0 }));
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
    public void TheDemo_PlaysThroughOnTheShippedVessel()
    {
        var engine = new Vessel().Engine;
        var director = new DemoDirector(PublisherDemo.Beats);
        var rift = Vessel.Catalog.Stratum(Rift)!;
        var archive = Vessel.Catalog.Stratum(Archive)!;

        // When each objective was first seen done, and the tick each beat was left on.
        var firstDone = new Dictionary<(string Beat, int Objective), long>();
        var leftAt = new Dictionary<string, long>();

        void Settle()
        {
            bool moved;
            do
            {
                var beat = director.Current;
                var before = (director.Index, director.Stage);
                for (var i = 0; i < beat.Objectives.Count; i++)
                {
                    if (!firstDone.ContainsKey((beat.Id, i)) && beat.Objectives[i].Done(StateOf(engine.Snapshot)))
                        firstDone[(beat.Id, i)] = engine.Snapshot.Tick;
                }

                director.Observe(engine.Snapshot, ArchiveRetrieval.Preset, false);
                if (director.Stage == DirectorStage.Briefing)
                    director.Acknowledge();

                moved = (director.Index, director.Stage) != before;

                // Observing then acknowledging can pass a directive and the plate after it in one go.
                var passed = director.Stage == DirectorStage.Finished ? PublisherDemo.Beats.Count : director.Index;
                for (var i = before.Index; i < passed; i++)
                    leftAt[PublisherDemo.Beats[i].Id] = engine.Snapshot.Tick;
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
        var loadedFor = new HashSet<StratumId>();
        var unloaded = false;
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

                case "extraction_bot" when loadedFor.Add(Rift):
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

                case "evidence_bot" when loadedFor.Add(Archive):
                    foreach (var load in PadCargo.Load(snapshot, archive, PadHold))
                        Press(load);
                    break;

                case "archive" when !Launched(Archive) && PadCargo.Shortfall(snapshot, archive, PadHold).Count == 0:
                    Press(new LaunchExpedition(Pad, Archive));
                    break;
            }

            engine.Advance(1);
            Settle();
        }

        foreach (var (beat, tick) in leftAt)
            TestContext.Out.WriteLine($"{beat} left at tick {tick}");

        Assert.That(director.Stage, Is.EqualTo(DirectorStage.Finished), $"stuck on {director.Current.Id} at tick {engine.Snapshot.Tick}");
        Assert.That(engine.Snapshot.Tick, Is.LessThanOrEqualTo(Units.TicksPerHour * 2));
        Assert.That(leftAt.Keys, Is.EquivalentTo(PublisherDemo.Beats.Select(b => b.Id)));

        // A directive is left on the tick its last objective first showed done, never before and never later.
        foreach (var beat in PublisherDemo.Beats.Where(b => b.Objectives.Count > 0))
        {
            for (var i = 0; i < beat.Objectives.Count; i++)
                Assert.That(firstDone.ContainsKey((beat.Id, i)), Is.True, $"{beat.Id} objective {i}: {beat.Objectives[i].Text}");

            var lastTicked = beat.Objectives.Select((_, i) => firstDone[(beat.Id, i)]).Max();
            Assert.That(leftAt[beat.Id], Is.EqualTo(lastTicked), beat.Id);
        }

        Assert.That(PublisherDemo.Beats.Select(b => leftAt[b.Id]), Is.Ordered);
        Assert.That(engine.ClaimInvariantViolations(), Is.Empty);
    }
}
