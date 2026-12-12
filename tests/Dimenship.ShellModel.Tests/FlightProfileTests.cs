using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The miner's flight between two places: burn toward the target, flip at the midpoint, burn to
/// stop, then turn to face what it came for (the space mining bot spec). Integer permille
/// throughout, a function of progress alone.
/// </summary>
public class FlightProfileTests
{
    private static readonly TimelineEvent Out = new(TimelineEventKind.Fly, "dock", "stand_1", 0, 300, Face: "rock_1");

    [Test]
    public void Distance_IsZeroHalfAndWhole_AtStartMidAndEnd()
    {
        Assert.That(FlightProfile.Distance(0), Is.EqualTo(0));
        Assert.That(FlightProfile.Distance(500), Is.EqualTo(500));
        Assert.That(FlightProfile.Distance(1000), Is.EqualTo(1000));
        Assert.That(FlightProfile.Distance(250), Is.EqualTo(125), "a quarter of the time covers an eighth of the way");
    }

    [Test]
    public void Distance_NeverGoesBack()
    {
        for (var p = 1; p <= 1000; p++)
        {
            Assert.That(FlightProfile.Distance(p), Is.GreaterThanOrEqualTo(FlightProfile.Distance(p - 1)), $"p={p}");
        }
    }

    [Test]
    public void TheBot_FacesItsTarget_ThenFlips_ThenBrakes_ThenTurnsToFace()
    {
        Assert.That(FlightProfile.FacingAt(Out, 100), Is.EqualTo(new Facing("stand_1", null, 0, Burning: true)));
        Assert.That(FlightProfile.FacingAt(Out, 500), Is.EqualTo(new Facing("dock", "stand_1", 500, Burning: false)));
        Assert.That(FlightProfile.FacingAt(Out, 700), Is.EqualTo(new Facing("dock", null, 0, Burning: true)));
        Assert.That(FlightProfile.FacingAt(Out, 970), Is.EqualTo(new Facing("rock_1", "dock", 500, Burning: false)));
        Assert.That(FlightProfile.FacingAt(Out, 1000), Is.EqualTo(new Facing("rock_1", "dock", 1000, Burning: false)));
    }
}
