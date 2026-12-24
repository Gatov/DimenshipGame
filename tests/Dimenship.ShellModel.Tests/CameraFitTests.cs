using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The evidence bot's camera (<c>docs/superpowers/specs/2026-12-17-evidence-drone-design.md</c>, Decision 8): what may be
/// ordered, what a world opens with, and that no other button goes round it.
/// </summary>
public class CameraFitTests
{
    private static readonly ItemId Bot = CameraFit.Bot;

    [TestCase(CameraFit.Gripper)]
    [TestCase("mining_laser_mk1")]
    [TestCase(null)]
    public void AnEvidenceBot_CannotBeOrdered_WithoutItsCamera(string? tool) => Assert.That(CameraFit.Allows(Bot, tool), Is.False);

    [Test]
    public void AnEvidenceBot_CanBeOrdered_WithItsCamera() => Assert.That(CameraFit.Allows(Bot, CameraFit.Fitting), Is.True);

    [Test]
    public void AnyOtherItem_CanAlwaysBeOrdered() =>
        Assert.That(Vessel.Catalog.Items.Where(i => i.Id != Bot).All(i => CameraFit.Allows(i.Id, null)), Is.True);

    [Test]
    public void AFreshVessel_OpensWithTheGripper() =>
        Assert.That(CameraFit.OpensWith(new Vessel(Vessel.Campaign).Engine.Snapshot), Is.EqualTo(CameraFit.Gripper));

    [Test]
    public void AWorldWithAnEvidenceBot_OpensFitted_WhereverTheBotIs()
    {
        var stored = new Vessel();
        stored.PutInHangar(Bot);
        stored.Tick();
        Assert.That(CameraFit.OpensWith(stored.Engine.Snapshot), Is.EqualTo(CameraFit.Fitting), "in the hangar");

        var ordered = new Vessel();
        ordered.Engine.Execute(new PlaceOrder(ordered.Engine.PlanOrder(new(new(Bot, 1_000), Vessel.Hangar))));
        Assert.That(ordered.Engine.Snapshot.Orders, Is.Not.Empty, "fixture");
        Assert.That(CameraFit.OpensWith(ordered.Engine.Snapshot), Is.EqualTo(CameraFit.Fitting), "on order");

        var away = new Vessel();
        away.LaunchToTheDayBehind();
        for (var tick = 0; tick < 100; tick++)
        {
            away.Tick();
        }

        Assert.That(away.Engine.Available(Vessel.Hangar, Bot), Is.Zero, "fixture: it is aboard its craft");
        Assert.That(CameraFit.OpensWith(away.Engine.Snapshot), Is.EqualTo(CameraFit.Fitting), "away");
    }

    /// <summary>ASSEMBLE asks for the camera because it is the one way to a bot. A bot offered elsewhere would go round it.</summary>
    [Test]
    public void NothingButAssemble_OrdersAnEvidenceBot()
    {
        Assert.That(
            Enum.GetValues<FacilityType>().SelectMany(kind => MakeTargets.For(Vessel.Catalog, new Vessel().Engine.Snapshot, kind, item => item.Value)).Select(t => t.Item),
            Has.None.EqualTo(Bot), "MAKE HERE");

        var makes = new ProgramRule("Make one", new RuleStep[] { new SetJob(Bot, new JobSize(SizeKind.Batches, 1)) });
        Assert.That(
            new Vessel().Engine.Execute(new AddProgram(FacilityType.Factory, "Bots", new[] { makes })),
            Is.InstanceOf<CommandRefused>(), "a factory's program");
    }
}
