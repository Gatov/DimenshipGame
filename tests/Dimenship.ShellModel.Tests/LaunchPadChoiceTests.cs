using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

public class LaunchPadChoiceTests
{
    private static readonly ExecutorId DockA = new("dock_a");
    private static readonly ExecutorId DockB = new("dock_b");

    private static IReadOnlyList<ExecutorId> Pads => MissionMonitorModel.PadsOf(new Vessel().Engine.Snapshot);

    private static ExecutorId? Choice(Vessel vessel) => LaunchPadChoice.For(vessel.Engine.Snapshot, Pads);

    /// <summary>Crews the pad with an evidence bot from the hangar and sends it to the corridor.</summary>
    private static void SendFrom(Vessel vessel, ExecutorId pad)
    {
        vessel.Commission(pad);
        vessel.PutInHangar(new ItemId("evidence_bot"));
        var result = vessel.Engine.Execute(Launches.Of(vessel.Engine, pad, new StratumId("native_day_behind")));
        Assert.That(result, Is.Not.InstanceOf<CommandRefused>(), (result as CommandRefused)?.Reason);
    }

    [Test]
    public void OnANewCampaign_ItIsTheFirstPadsSlot()
    {
        var vessel = new Vessel();

        Assert.That(vessel.Engine.Snapshot.Executors.Single(e => e.Id == DockA).Built, Is.False);
        Assert.That(Choice(vessel), Is.EqualTo(DockA));
    }

    [Test]
    public void WithTheFirstPadBuiltAndIdle_ItIsTheFirstPad()
    {
        var vessel = new Vessel();
        vessel.Commission(DockA);
        vessel.Commission(DockB);
        vessel.Engine.Advance(1);

        Assert.That(Choice(vessel), Is.EqualTo(DockA));
    }

    [Test]
    public void WithTheFirstPadsCraftAway_ItIsTheSecondPad_WhenThatIsBuilt()
    {
        var vessel = new Vessel(Vessel.ReadyHull);
        vessel.Commission(DockB);
        SendFrom(vessel, DockA);
        vessel.Engine.Advance(1);

        Assert.That(Choice(vessel), Is.EqualTo(DockB));
    }

    [Test]
    public void WithTheFirstPadsCraftAway_AndTheSecondUnbuilt_ItIsTheFirstBuiltPad()
    {
        var vessel = new Vessel();
        SendFrom(vessel, DockA);
        vessel.Engine.Advance(1);

        Assert.That(Choice(vessel), Is.EqualTo(DockA));
    }

    [Test]
    public void WithBothCraftAway_ItIsTheFirstBuiltPad()
    {
        var vessel = new Vessel();
        SendFrom(vessel, DockA);
        SendFrom(vessel, DockB);
        vessel.Engine.Advance(1);

        Assert.That(Choice(vessel), Is.EqualTo(DockA));
    }

    /// <summary>
    /// The ladder's last rung is the first pad, built or not, so the command always has somewhere to
    /// go; a pad that is bare hull is not somewhere, since nothing can be built or launched there
    /// until its space is prepared (unfinished vessel spec, Decision 8).
    /// </summary>
    [Test]
    public void GoToLaunchPad_NeverChoosesABarePad()
    {
        var vessel = new Vessel();
        var snapshot = vessel.Engine.Snapshot;

        Assert.That(LaunchPadChoice.For(snapshot, new[] { DockB }), Is.Null, "Launch Pad 2 is bare hull");
        Assert.That(LaunchPadChoice.For(snapshot, new[] { DockB, DockA }), Is.EqualTo(DockA),
            "an unbuilt pad whose space is ready is still a place to go");
    }

    [Test]
    public void WithNoPads_ItIsNone()
    {
        var vessel = new Vessel();

        Assert.That(LaunchPadChoice.For(vessel.Engine.Snapshot, Array.Empty<ExecutorId>()), Is.Null);
    }
}
