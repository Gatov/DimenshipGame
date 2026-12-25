using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.ShellModel.Programs;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>The two lists on the left of the Programs screen: whose program, and which (facility programs spec, Decision 9).</summary>
public class ProgramTargetsTests
{
    [Test]
    public void Targets_AreFactoriesReactorsPadsAndBots_WithUnbuiltOnesMarked()
    {
        var snapshot = new Vessel().Engine.Snapshot;
        var groups = ProgramTargets.Of(snapshot, Vessel.Catalog);

        Assert.That(groups.Select(g => (g.Title, g.Type)), Is.EqualTo(new[]
        {
            ("FACTORIES", (ProgramFor?)FacilityType.Factory), ("REACTORS", FacilityType.MatterReactor),
            ("LAUNCH PADS", FacilityType.MissionDock), ("BOTS", null),
        }));
        Assert.That(groups.SelectMany(g => g.Targets).Where(t => t.Facility is not null).Select(t => t.Facility!.Value),
            Is.EquivalentTo(snapshot.Executors.Where(e => e.Program is not null).Select(e => e.Id)), "every facility with a program, and no extractor");
        Assert.That(groups[0].Targets.Select(t => t.Built), Does.Contain(true).And.Contain(false));
        Assert.That(groups[0].Targets[0].Runs, Is.EqualTo(new ProgramId("basic")));
        Assert.That(groups[3].Targets.Last(), Is.EqualTo(new ProgramTarget(null, "Evidence Bot", null, true, new ItemId("evidence_bot"))));
    }

    [Test]
    public void TheBotsGroup_ListsTheExtractionBot_RunningNearestRock()
    {
        var bots = ProgramTargets.Of(new Vessel().Engine.Snapshot, Vessel.Catalog).Single(g => g.Title == "BOTS").Targets;

        Assert.That(bots.Select(b => b.Name), Is.EqualTo(new[] { "Extraction Bot", "Evidence Bot" }));
        Assert.That(bots[0], Is.EqualTo(new ProgramTarget(null, "Extraction Bot", new ProgramId("nearest_rock"), true, new ItemId("extraction_bot"))));
    }

    /// <summary>A bay is named by its number on the launch screen: one bot sent from bay 2 is BAY 2, not the first bot.</summary>
    [Test]
    public void ABotSentFromBay2_IsRunBy_Bay2()
    {
        var vessel = new Vessel();
        vessel.Commission(new ExecutorId("dock_a"));
        vessel.PutInHangar(Runs.Miner);
        vessel.Engine.Advance(1);
        Assert.That(vessel.Engine.Execute(Launches.Of(vessel.Engine, new ExecutorId("dock_a"), Runs.RiftId, 1, new[] { 2 })),
            Is.InstanceOf<CommandAccepted>());

        // On the way out the run is withheld, and the bay is the launch's own to say; at the site the run says the same.
        foreach (var (ticks, phase) in new[] { (0L, MissionPhase.Preparing), (15L, MissionPhase.Outbound), (15L, MissionPhase.Working) })
        {
            vessel.Engine.Advance(ticks);
            Assert.That(vessel.Engine.Snapshot.Missions.Single().Phase, Is.EqualTo(phase), "fixture");
            var rows = ProgramTargets.Programs(vessel.Engine.Snapshot, Dimenship.Core.Programs.ProgramFor.OfBot(Runs.Miner));

            Assert.That(rows.Single().RunBy, Is.EqualTo(new[] { "LAUNCH DEFAULT", "PAD 1 · BAY 2" }), $"{phase}");
        }
    }

    [Test]
    public void ABotProgram_IsRunBy_TheLaunchDefault_AndEachBayFlyingIt()
    {
        var vessel = new FieldVesselForTargets();
        var rows = ProgramTargets.Programs(vessel.Snapshot, Dimenship.Core.Programs.ProgramFor.OfBot(new ItemId("extraction_bot")));

        Assert.That(rows.Single().RunBy, Is.EqualTo(new[] { "LAUNCH DEFAULT", "PAD 1 · BAY 1", "PAD 1 · BAY 2" }));
    }

    /// <summary>The shipped vessel with two Extraction Bots on their way to the Rift from Pad 1.</summary>
    private sealed class FieldVesselForTargets
    {
        public FieldVesselForTargets()
        {
            var vessel = new Vessel();
            vessel.Commission(new ExecutorId("dock_a"));
            vessel.PutInHangar(Runs.Miner);
            vessel.PutInHangar(Runs.Miner);
            vessel.Engine.Advance(1);
            var launch = vessel.Engine.Execute(Launches.Of(vessel.Engine, new ExecutorId("dock_a"), Runs.RiftId, 2));
            Assert.That(launch, Is.InstanceOf<CommandAccepted>(), launch.ToString());
            Snapshot = vessel.Engine.Snapshot;
        }

        public WorldSnapshot Snapshot { get; }
    }

    [Test]
    public void ProgramRows_SayWhichAreBuiltIn_AndWhoRunsEach()
    {
        var vessel = new Vessel();
        var alpha = new ExecutorId("factory_a");
        var accepted = (CommandAccepted)vessel.Engine.Execute(new CloneProgram(new ProgramId("basic"), alpha));
        var rows = ProgramTargets.Programs(vessel.Engine.Snapshot, FacilityType.Factory);

        Assert.That(rows.Select(r => (r.Name, r.BuiltIn, r.RunBy.Contains("Factory Alpha"))), Is.EqualTo(new[]
        {
            ("Basic", true, false), ("Full Load", true, false), ("Basic v2", false, true),
        }));
        Assert.That(rows[2].Id, Is.EqualTo(accepted.Program));
        Assert.That(rows[2].RunBy, Is.EqualTo(new[] { "Factory Alpha" }));
        Assert.That(rows[0].RunBy, Does.Contain("Factory Beta"), "a slot not built yet runs it too, and the kernel keeps it for that");
    }
}
