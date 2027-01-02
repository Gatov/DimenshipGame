using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>What the hangar's card shows of each bot, and the rule that lights a pad's craft.</summary>
public class HangarCellsTests
{
    /// <summary>Launch Pad 1 built, and a miner, an evidence bot with its camouflage and a second miner in the hangar.</summary>
    private static SimulationEngine Crewed()
    {
        var state = Shipped.State();
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built = true;
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.Hauler, 1);
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.Surveyor, 1);
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.Hauler, 1);
        return new SimulationEngine(Shipped.Catalog, state);
    }

    private static IReadOnlyList<HangarCell> Cells(WorldSnapshot snapshot) => HangarCells.Of(snapshot, Shipped.Catalog, DefaultVessel.Hangar)!;

    [Test]
    public void EveryBotAtHome_IsACellWithItsPicture_InRosterOrder()
    {
        var snapshot = Crewed().Snapshot;

        var cells = Cells(snapshot);

        Assert.That(cells.Select(c => c.Name), Is.EqualTo(snapshot.Bots.Select(b => b.Name)));
        Assert.That(cells.Select(c => c.Glyph), Is.EqualTo(new[] { "miner", "lamp", "miner" }), "what each is for, which its frame's icon did not say");
        Assert.That(cells.Select(c => c.Home), Is.All.True);
        Assert.That(cells[0].Tip, Is.EqualTo($"{snapshot.Bots[0].Name} · HAULER"), "a bot at home says no place");
    }

    /// <summary>The cells moved up as a crew left, so nothing said who was out.</summary>
    [Test]
    public void ABotThatIsAway_KeepsItsCell_AndSaysWhereItIs()
    {
        var engine = Crewed();
        var before = Cells(engine.Snapshot);
        Launches.Send(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift);

        var cells = Cells(engine.Snapshot);

        Assert.That(cells.Select(c => (c.Name, c.Glyph)), Is.EqualTo(before.Select(c => (c.Name, c.Glyph))), "nobody moves");
        Assert.That(cells.Select(c => c.Home), Is.EqualTo(new[] { false, true, true }), "aboard the craft as the launch is prepared");
        Assert.That(cells[0].Tip, Is.EqualTo($"{cells[0].Name} · HAULER · AWAY · PAD 1"));
    }

    [Test]
    public void ABotAtAFactory_KeepsItsCell_AndALostOneGivesItUp()
    {
        var snapshot = Crewed().Snapshot;
        var second = snapshot.Bots[1];
        var refit = snapshot with { Bots = snapshot.Bots.Select(b => b.Id == second.Id ? b with { Hangar = null, Factory = DefaultVessel.FactoryA } : b).ToList() };

        Assert.That(Cells(refit).Select(c => (c.Home, c.Tip)).ElementAt(1), Is.EqualTo((false, $"{second.Name} · SURVEYOR · AT FACTORY")));
        Assert.That(Cells(snapshot with { Bots = snapshot.Bots.Where(b => b.Id != second.Id).ToList() }).Select(c => c.Glyph), Is.EqualTo(new[] { "miner", "miner" }));
    }

    [Test]
    public void AStorageNoPadLaunchesFrom_HasNoCells()
    {
        Assert.That(HangarCells.Of(Crewed().Snapshot, Shipped.Catalog, DefaultVessel.DockAHold), Is.Null);
    }

    /// <summary>The word and the picture are one rule, or a card could say away beside a lit craft.</summary>
    [Test]
    public void ThePadSaysCraftAway_ExactlyWhileItsCraftIsNotHome()
    {
        var engine = Crewed();
        Launches.Send(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift);
        var mission = engine.Snapshot.Missions.Single();
        var idle = new Dimenship.Core.Presentation.ExecutorCondition(Dimenship.Core.Presentation.ExecutorStanding.Idle, null, null, null, 0, 0);

        Assert.That(StandingWords.CraftIsHome(null), Is.True, "no trip under way");
        foreach (var phase in Enum.GetValues<MissionPhase>().Where(MissionPhases.IsUnderWay))
        {
            var trip = mission with { Phase = phase };
            Assert.That(StandingWords.Standing(idle, trip).Text == "Craft away", Is.EqualTo(!StandingWords.CraftIsHome(trip)), phase.ToString());
        }

        Assert.That(
            Enum.GetValues<MissionPhase>().Where(MissionPhases.IsUnderWay).Where(p => StandingWords.CraftIsHome(mission with { Phase = p })),
            Is.EqualTo(new[] { MissionPhase.Preparing, MissionPhase.Unloading }));
    }
}
