using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// What each shipped frame takes (frame sizes spec, Decision 3). The table is written out here, so that a part added to the catalog
/// without a thought for its size fails a test and not a player.
/// </summary>
public class FrameSizeTests
{
    private static readonly string[] LargeOnly =
    {
        "mining_laser_mk1", "rail_gun_mk1", "pulse_gun_mk1", "compact_thruster", "standard_thruster", "heavy_thruster", "power_core_mk2", "endurance_cell",
    };

    private static readonly string[] SmallOnly = { "high_res_evidence_camera", "camouflage", "hover_engine" };

    private static readonly string[] Either = { "power_core_mk1", "armour_plate_mk1" };

    private static FrameDefinition Frame(ItemId item) => Shipped.Catalog.Item(item)!.Frame!;

    [Test]
    public void TheSurveyorIsSmall_AndTheHaulerLarge() =>
        Assert.That(
            Shipped.Catalog.Items.Where(i => i.Frame is not null).Select(i => (i.Id, i.Frame!.Size)),
            Is.EquivalentTo(new[] { (DefaultVessel.Hauler, FrameSize.Large), (DefaultVessel.Surveyor, FrameSize.Small) }));

    [Test]
    public void EveryShippedFitting_IsInTheTable_AndOnTheFramesItSays()
    {
        Assert.That(Shipped.Catalog.Fittings.Select(f => f.Id.Value), Is.EquivalentTo(LargeOnly.Concat(SmallOnly).Concat(Either)));
        foreach (var fitting in Shipped.Catalog.Fittings)
        {
            var (hauler, surveyor) = (FaultOn(DefaultVessel.Hauler, fitting), FaultOn(DefaultVessel.Surveyor, fitting));
            Assert.That(hauler, SmallOnly.Contains(fitting.Id.Value) ? Is.EqualTo($"{fitting.Label} goes only on a small frame.") : Is.Null, fitting.Label);
            Assert.That(surveyor, LargeOnly.Contains(fitting.Id.Value) ? Is.EqualTo($"{fitting.Label} goes only on a large frame.") : Is.Null, fitting.Label);
        }
    }

    /// <summary>A socket nothing of the frame's size goes in would be drawn for nothing. The sensor's has nothing yet on either.</summary>
    [Test]
    public void EachFrame_HasSomethingForEverySocketThatHasAnything()
    {
        foreach (var frame in new[] { DefaultVessel.Hauler, DefaultVessel.Surveyor })
        {
            foreach (var socket in Frame(frame).Sockets.Where(s => s.Kind != SocketKind.Sensor))
            {
                Assert.That(Shipped.Catalog.Fittings.Any(f => f.Kind == socket.Kind && Frame(frame).Takes(f.Size)), Is.True, $"{socket.Name} on {frame}");
            }
        }
    }

    /// <summary>
    /// Only the Hauler fights (Decision 6). Asked of every weapon there is and not of the two by name, so one added without a size, which
    /// would go on any frame, fails here.
    /// </summary>
    [Test]
    public void NoWeapon_GoesOnTheSurveyor()
    {
        var weapons = Shipped.Catalog.Fittings.Where(f => f.Tool?.Weapon is not null).ToList();

        Assert.That(weapons, Is.Not.Empty);
        Assert.That(weapons.Where(w => Frame(DefaultVessel.Surveyor).Takes(w.Size)).Select(w => w.Label), Is.Empty);
        Assert.That(weapons.Where(w => !Frame(DefaultVessel.Hauler).Takes(w.Size)).Select(w => w.Label), Is.Empty);
    }

    /// <summary>
    /// A thruster is made for the void or for gravity, as its frame is (Decision 7), so none goes on both. One added without a size would,
    /// and would put a void's thruster on the Surveyor again.
    /// </summary>
    [Test]
    public void NoThruster_GoesOnBothFrames()
    {
        var thrusters = Shipped.Catalog.Fittings.Where(f => f.Thruster is not null).ToList();

        Assert.That(
            thrusters.Where(t => Frame(DefaultVessel.Surveyor).Takes(t.Size)).Select(t => t.Label), Is.EqualTo(new[] { "Hover Engine" }));
        Assert.That(
            thrusters.Where(t => Frame(DefaultVessel.Hauler).Takes(t.Size)).Select(t => t.Label),
            Is.EqualTo(new[] { "Compact Thruster", "Standard Thruster", "Heavy Thruster" }));
    }

    private static string? FaultOn(ItemId frame, FittingDefinition fitting) =>
        BotBuilds.Fault(Shipped.Catalog, BotBuilds.Empty(Shipped.Catalog, frame).With(Frame(frame).Sockets.Single(s => s.Kind == fitting.Kind).Name, fitting.Id));
}
