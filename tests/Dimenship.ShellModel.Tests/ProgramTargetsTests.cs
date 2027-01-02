using Dimenship.Core.Content;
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
    }

    [Test]
    public void TheProgramsView_HasOneRowAPurposeWithPrograms_AndTheEvidenceBotsMission()
    {
        var vessel = new Vessel();
        vessel.PutInHangar(Runs.Set(Fights.Fighting, new ItemId("hauler")));
        vessel.PutInHangar(Runs.Set(Fights.Fighting, new ItemId("surveyor")));
        vessel.Engine.Advance(1);

        var bots = ProgramTargets.Of(vessel.Engine.Snapshot, Vessel.Catalog).Single(g => g.Title == "BOTS").Targets;

        Assert.That(bots, Is.EqualTo(new[]
        {
            new ProgramTarget(null, "Mining rocks", new ProgramId("nearest_rock"), true, Runs.Mining),
            new ProgramTarget(null, "Fighting drones", new ProgramId("basic_fighter"), true, new PurposeId("combat")),
            new ProgramTarget(null, "Story missions", null, true, Runs.Evidence),
        }), "two frames that fight are one row");
    }

    /// <summary>Drone swarm spec, Decision 20: neither the row nor the program behind it is there before the story's flag.</summary>
    [Test]
    public void WithStoryLocks_TheFightersAreNoRow_UntilTheStoryReachesThem()
    {
        var vessel = new Vessel(Vessel.Campaign);
        IEnumerable<string> Bots() => ProgramTargets.Of(vessel.Engine.Snapshot, Vessel.Catalog).Single(g => g.Title == "BOTS").Targets.Select(t => t.Name);
        var fighters = ProgramFor.OfPurpose(new PurposeId("combat"));

        Assert.That(Bots(), Is.EqualTo(new[] { "Mining rocks", "Story missions" }));
        Assert.That(ProgramTargets.Programs(vessel.Engine.Snapshot, fighters), Is.Empty);

        vessel.Engine.Execute(new RecordStoryFlag("ship_wreck"));

        Assert.That(Bots(), Is.EqualTo(new[] { "Mining rocks", "Fighting drones", "Story missions" }));
        Assert.That(ProgramTargets.Programs(vessel.Engine.Snapshot, fighters).Select(p => p.Name), Is.EqualTo(new[] { "Basic Fighter" }));
    }

    /// <summary>
    /// Who keeps it, by name and in roster order, wherever each is. A bay under way is not listed: it flies its bot's own
    /// program, and the bot is named already.
    /// </summary>
    [Test]
    public void ABotProgramsRow_SaysWhoKeepsIt()
    {
        var vessel = new Vessel();
        vessel.Commission(new ExecutorId("dock_a"));
        vessel.PutInHangar(Runs.Miner);
        vessel.PutInHangar(new ItemId("surveyor"));
        vessel.PutInHangar(Runs.Miner);
        vessel.Engine.Advance(1);
        Launches.Send(vessel.Engine, new ExecutorId("dock_a"), Runs.RiftId);

        Assert.That(Rows(vessel).Single().RunBy, Is.EqualTo(new[] { "NEW BOTS", "HM-K8", "HM-B3" }));
    }

    [Test]
    public void TwoProgramsOfAPurpose_EachSayTheirOwnKeepers()
    {
        var vessel = new Vessel();
        vessel.PutInHangar(Runs.Miner);
        vessel.PutInHangar(Runs.Miner);
        vessel.Engine.Advance(1);
        var copy = ((CommandAccepted)vessel.Engine.Execute(new CloneProgram(new ProgramId("nearest_rock"), null))).Program!.Value;
        Assert.That(vessel.Engine.Execute(new SetBotProgram(new BotId(2), copy)), Is.InstanceOf<CommandAccepted>());

        Assert.That(Rows(vessel).Select(r => string.Join(", ", r.RunBy)), Is.EqualTo(new[] { "NEW BOTS, HM-K8", "HM-B3" }));
    }

    private static IReadOnlyList<ProgramRow> Rows(Vessel vessel) =>
        ProgramTargets.Programs(vessel.Engine.Snapshot, Dimenship.Core.Programs.ProgramFor.OfPurpose(Runs.Mining));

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
