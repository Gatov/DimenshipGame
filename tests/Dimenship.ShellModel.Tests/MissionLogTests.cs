using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class MissionLogTests
{
    private static IReadOnlyList<MissionLogEntry> LogOf(Vessel vessel)
    {
        var snapshot = vessel.Engine.Snapshot;
        var mission = snapshot.Missions[^1];
        return MissionLog.Of(mission, Vessel.Catalog.Stratum(mission.Site)!, snapshot);
    }

    /// <summary>
    /// At every tick of a trip the log is the finished trip's up to that tick, so it neither runs ahead of the craft nor
    /// changes what it has said.
    /// </summary>
    private static IReadOnlyList<MissionLogEntry> AssertGrowsAsItFlies(Vessel vessel)
    {
        var live = new List<(long Tick, IReadOnlyList<MissionLogEntry> Log)>();
        while (vessel.Engine.Snapshot.Missions[^1].Phase != MissionPhase.Delivered)
        {
            live.Add((vessel.Engine.Snapshot.Tick, LogOf(vessel)));
            vessel.Engine.Advance(1);
        }

        var whole = LogOf(vessel);
        foreach (var (tick, log) in live)
        {
            Assert.That(log, Is.EqualTo(whole.Where(e => e.Tick <= tick)), $"at tick {tick}");
        }

        return whole;
    }

    [Test]
    public void AFieldTrip_LogsTheCraftsSteps_AndEveryLegOfEveryBot()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);

        var log = AssertGrowsAsItFlies(vessel);
        var run = vessel.Engine.Snapshot.Missions[^1].Run!;

        Assert.That(log.Where(e => e.Step != MissionLogStep.Bot).Select(e => e.Step), Is.EqualTo(new[]
        {
            MissionLogStep.Launched, MissionLogStep.Departed, MissionLogStep.Arrived, MissionLogStep.LeftSite, MissionLogStep.Docked,
        }));
        Assert.That(log.Select(e => e.Tick), Is.Ordered);
        Assert.That(log.Where(e => e.Step == MissionLogStep.Bot).Select(e => e.Leg), Is.EquivalentTo(run.Bots.SelectMany(legs => legs)));
        Assert.That(log.Any(e => e.Leg?.Kind == LegKind.Cut), Is.True, "fixture: the trip cut something");
        Assert.That(log[^1].Tick, Is.EqualTo(vessel.Engine.Snapshot.Tick), "docked on the tick the craft landed");
    }

    /// <summary>The bay is not enough to say who: the same bay is another bot's on the next trip.</summary>
    [Test]
    public void ALogEntry_CarriesTheBotsName()
    {
        var vessel = new Vessel();
        Missions.HomeFromTheRift(vessel);

        var name = vessel.Engine.Snapshot.Bots.Single(b => b.Kind == Runs.Miner).Name;
        Assert.That(LogOf(vessel).Where(e => e.Step == MissionLogStep.Bot).Select(e => (e.Bay, e.Bot)).Distinct(), Is.EqualTo(new[] { (1, name) }));
        Assert.That(LogOf(vessel).Where(e => e.Step != MissionLogStep.Bot).Select(e => e.Bot), Is.All.Null, "the craft's own steps are nobody's");
    }

    [Test]
    public void ATimedTrip_LogsTheCraftsStepsAlone()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheDayBehind();

        Assert.That(AssertGrowsAsItFlies(vessel).Select(e => e.Step), Is.EqualTo(new[]
        {
            MissionLogStep.Launched, MissionLogStep.Departed, MissionLogStep.Arrived, MissionLogStep.LeftSite, MissionLogStep.Docked,
        }));
    }

    [Test]
    public void ACraftCalledBack_LogsItsLaunchAndNothingElse()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        var mission = vessel.Engine.Snapshot.Missions[^1];
        Assert.That(vessel.Engine.Execute(new CancelExpedition(mission.Id)), Is.Not.InstanceOf<CommandRefused>());

        Assert.That(LogOf(vessel), Is.EqualTo(new[] { new MissionLogEntry(mission.DepartedAtTick, MissionLogStep.Launched) }));
    }
}
