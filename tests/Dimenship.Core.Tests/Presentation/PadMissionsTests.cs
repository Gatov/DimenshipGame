using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// A pad's missions as the pad's panel reads them (D13): the one under way and the last finished,
/// on the shipped vessel driven through <c>Execute</c> the way the player drives it.
/// </summary>
public class PadMissionsTests
{
    private const long FullTrip = SimulationEngine.LaunchPreparationTicks + 2 * 60 + 360;

    private static SimulationEngine PadWithABot(ExecutorId dock, StorageId hold, ItemId bot)
    {
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, dock);
        ShippedPads.BringBot(engine, hold, bot);
        return engine;
    }

    private static void Launch(SimulationEngine engine, ExecutorId dock, StratumId site)
    {
        var launch = engine.Execute(new LaunchExpedition(dock, site));
        Assert.That(launch, Is.InstanceOf<CommandAccepted>(), (launch as CommandRefused)?.Reason);
    }

    [Test]
    public void ANewCampaignsPad_HasNoMissions()
    {
        var pads = PadMissions.For(Shipped.Engine().Snapshot, DefaultVessel.DockA);

        Assert.That(pads.UnderWay, Is.Null);
        Assert.That(pads.LastFinished, Is.Null);
    }

    [Test]
    public void APadsMissionUnderWay_IsListed_AndAFinishedOneIsLast()
    {
        var engine = PadWithABot(DefaultVessel.DockA, DefaultVessel.DockAHold, DefaultVessel.ExtractionBot);
        Launch(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift);

        var first = PadMissions.For(engine.Snapshot, DefaultVessel.DockA);
        Assert.That(first.UnderWay, Is.Not.Null);
        Assert.That(first.UnderWay!.Phase, Is.EqualTo(MissionPhase.Preparing));
        Assert.That(first.LastFinished, Is.Null);

        engine.Advance(FullTrip);
        var delivered = PadMissions.For(engine.Snapshot, DefaultVessel.DockA);
        Assert.That(delivered.UnderWay, Is.Null);
        Assert.That(delivered.LastFinished!.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(delivered.LastFinished.Id, Is.EqualTo(first.UnderWay.Id));

        // The delivered matter mix fills the hold, so the relaunch waits on the unload, as in play.
        foreach (var task in PadCargo.Unload(engine.Snapshot, Shipped.DefaultVessel, DefaultVessel.DockAHold, Shipped.Catalog.Stratum(DefaultVessel.ShallowRift)))
        {
            Assert.That(engine.Execute(task), Is.InstanceOf<CommandAccepted>());
        }

        engine.Advance(200);
        Launch(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift);
        var relaunched = PadMissions.For(engine.Snapshot, DefaultVessel.DockA);
        Assert.That(relaunched.UnderWay!.Id, Is.Not.EqualTo(first.UnderWay.Id), "the second mission is the one under way");
        Assert.That(relaunched.LastFinished!.Id, Is.EqualTo(first.UnderWay.Id), "the first, delivered, is the last finished");
    }

    [Test]
    public void ACancelledMission_CountsAsFinished()
    {
        var engine = PadWithABot(DefaultVessel.DockA, DefaultVessel.DockAHold, DefaultVessel.ExtractionBot);
        Launch(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift);
        var id = PadMissions.For(engine.Snapshot, DefaultVessel.DockA).UnderWay!.Id;

        Assert.That(engine.Execute(new CancelExpedition(id)), Is.InstanceOf<CommandAccepted>());

        var pad = PadMissions.For(engine.Snapshot, DefaultVessel.DockA);
        Assert.That(pad.UnderWay, Is.Null, "a called-back craft is not under way");
        Assert.That(pad.LastFinished!.Id, Is.EqualTo(id));
        Assert.That(pad.LastFinished.Phase, Is.EqualTo(MissionPhase.Cancelled));
    }

    [Test]
    public void TheOtherPadsMissions_AreNotListed()
    {
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);
        ShippedPads.Build(engine, DefaultVessel.DockB);
        ShippedPads.BringBot(engine, DefaultVessel.DockAHold, DefaultVessel.ExtractionBot);
        Launch(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift);

        var other = PadMissions.For(engine.Snapshot, DefaultVessel.DockB);

        Assert.That(other.UnderWay, Is.Null);
        Assert.That(other.LastFinished, Is.Null);
        Assert.That(PadMissions.For(engine.Snapshot, DefaultVessel.DockA).UnderWay, Is.Not.Null);
    }
}
