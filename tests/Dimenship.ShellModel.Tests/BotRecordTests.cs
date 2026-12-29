using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Robotics;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>What a bot is credited with on its card, over trips really flown on the shipped vessel.</summary>
public class BotRecordTests
{
    private static readonly ExecutorId DockA = new("dock_a");
    private static readonly BotId First = new(1);
    private static readonly BotId Second = new(2);

    private static Vessel VesselWith(params BotBuild[] bots)
    {
        var vessel = new Vessel();
        vessel.Commission(DockA);
        foreach (var bot in bots)
        {
            vessel.PutInHangar(bot);
        }

        vessel.Engine.Advance(1);
        return vessel;
    }

    private static BotRecord Of(Vessel vessel, BotId bot) => BotRecord.Of(vessel.Engine.Snapshot, Vessel.Catalog, bot);

    [Test]
    public void TheRecord_CountsATripsOwnShare_FromTheMissionsKept()
    {
        // The second carries less than the first, so the two shares are told apart.
        var vessel = VesselWith(Runs.MinerBuild, Runs.Set(Runs.Mining, new ItemId("surveyor")));
        Launches.Send(vessel.Engine, DockA, Runs.RiftId, 2);
        Missions.AdvanceUntilAllHome(vessel.Engine);

        var run = vessel.Engine.Snapshot.Missions.Single().Run!;
        var shares = run.Bots.Select(legs => legs.Where(l => l.Kind == LegKind.Unload).Sum(l => l.CargoBefore)).ToList();
        Assert.That(shares[0], Is.Not.EqualTo(shares[1]), "fixture");
        Assert.That(new[] { Of(vessel, First), Of(vessel, Second) }, Is.EqualTo(new[] { new BotRecord(1, shares[0]), new BotRecord(1, shares[1]) }));
        Assert.That(Of(vessel, First).Landed + Of(vessel, Second).Landed, Is.EqualTo(run.Landed));

        // A second trip by the second bot alone, from bay 1, is added to its own record and to no other.
        var unload = vessel.Engine.Execute(new UnloadPad(DockA));
        Assert.That(unload, Is.InstanceOf<CommandAccepted>(), (unload as CommandRefused)?.Reason);
        vessel.Engine.Advance(600);
        var again = vessel.Engine.Execute(new LaunchExpedition(DockA, Runs.RiftId, new[] { Second }));
        Assert.That(again, Is.InstanceOf<CommandAccepted>(), (again as CommandRefused)?.Reason);
        Missions.AdvanceUntilAllHome(vessel.Engine);
        Assert.That(Of(vessel, First), Is.EqualTo(new BotRecord(1, shares[0])));
        Assert.That(Of(vessel, Second), Is.EqualTo(new BotRecord(2, shares[1] + vessel.Engine.Snapshot.Missions[^1].Run!.Landed)));
    }

    [Test]
    public void ATripUnderWay_IsNotCounted_ThoughItsEndIsKnownOnceTheCraftArrives()
    {
        var vessel = VesselWith(Runs.MinerBuild);
        Launches.Send(vessel.Engine, DockA, Runs.RiftId);
        while (vessel.Engine.Snapshot.Missions[0].Phase != MissionPhase.Delivered)
        {
            Assert.That(Of(vessel, First), Is.EqualTo(new BotRecord(0, 0)), $"{vessel.Engine.Snapshot.Missions[0].Phase}");
            vessel.Engine.Advance(1);
        }

        Assert.That(Of(vessel, First).Trips, Is.EqualTo(1));
        Assert.That(Of(vessel, First).Landed, Is.Positive);
    }

    [Test]
    public void ATripCalledBack_IsNone_AndOneThatLandsNothingIsATrip()
    {
        var vessel = VesselWith(Runs.MinerBuild, Runs.Set(Runs.Evidence, new ItemId("surveyor")));
        var mission = Launches.Send(vessel.Engine, DockA, Runs.RiftId);
        Assert.That(vessel.Engine.Execute(new CancelExpedition(mission)), Is.InstanceOf<CommandAccepted>());
        Assert.That(Of(vessel, First).Words, Is.EqualTo("NO TRIPS YET"));

        Launches.Send(vessel.Engine, DockA, new StratumId("native_day_behind"));
        Missions.AdvanceUntilAllHome(vessel.Engine);
        Assert.That(Of(vessel, Second).Words, Is.EqualTo("1 TRIP · 0 kg"));
    }

    [Test]
    public void TheWords_AreTripsAndKilograms() =>
        Assert.That(new BotRecord(12, 28_400_000).Words, Is.EqualTo("12 TRIPS · 28,400 kg"));
}
