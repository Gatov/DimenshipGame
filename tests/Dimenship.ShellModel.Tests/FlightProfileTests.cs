using Dimenship.Core.Content;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The miner's flight between two places as it is drawn: burn toward the target, flip at the midpoint, burn to stop, then
/// turn to face what it came for, on the stages and the distance the kernel flies it by (<see cref="Flight"/>).
/// </summary>
public class FlightProfileTests
{
    /// <summary>Fourteen ticks, four of them turning: turns of 1.333 ticks and thrusts of 5.</summary>
    private static readonly TimelineEvent Out = new(TimelineEventKind.Fly, "dock", "stand_1", 0, 14, Face: "rock_1", TurnTicks: 4);

    [Test]
    public void TheDistance_IsTheKernels_AtEveryMoment()
    {
        const long real = 250_000;
        for (var into = 0L; into <= 14_000; into += 10)
        {
            Assert.That(FlightProfile.Distance(Out, into), Is.EqualTo(Flight.Travelled(real, 14, 4, into) * 1000d / real).Within(1), $"at {into}");
        }

        Assert.That((FlightProfile.Distance(Out, 0), FlightProfile.Distance(Out, 14_000)), Is.EqualTo((0, 1000)));
    }

    [Test]
    public void TheBot_TurnsOut_Burns_Flips_Brakes_AndTurnsToFace()
    {
        var stages = Enumerable.Range(0, 14_000).Select(into => (Stage: Flight.StageAt(14, 4, into), Facing: FlightProfile.FacingAt(Out, into, "rock_2")));

        foreach (var (stage, facing) in stages)
        {
            Assert.That(facing, Is.EqualTo(stage.Stage switch
            {
                FlightStage.TurnOut => new Facing("stand_1", "rock_2", stage.Permille, Burning: false),
                FlightStage.Burn => new Facing("stand_1", null, 0, Burning: true),
                FlightStage.Flip => new Facing("dock", "stand_1", stage.Permille, Burning: false),
                FlightStage.Brake => new Facing("dock", null, 0, Burning: true),
                _ => new Facing("rock_1", "dock", stage.Permille, Burning: false),
            }));
        }
    }

    /// <summary>
    /// The first flight of a trip has faced nothing before, and points at its target from the start. It is not under way
    /// yet, so its plume is out.
    /// </summary>
    [Test]
    public void AFirstFlight_PointsAtItsTarget_AndWaitsOutTheTurnUnlit()
    {
        Assert.That(FlightProfile.FacingAt(Out, 500), Is.EqualTo(new Facing("stand_1", null, 0, Burning: false)));
        Assert.That(FlightProfile.FacingAt(Out, 2_000), Is.EqualTo(new Facing("stand_1", null, 0, Burning: true)));
    }

    /// <summary>A bot may choose the place it already stands at. A flight that goes nowhere has no direction to face.</summary>
    [Test]
    public void AFlightToWhereItIs_FacesWhatItCameFor_Throughout()
    {
        var nowhere = Out with { From = "stand_1", End = 4 };

        for (var into = 0L; into < 4_000; into += 100)
            Assert.That(FlightProfile.FacingAt(nowhere, into, "rock_2"), Is.EqualTo(new Facing("rock_1", null, 0, Burning: false)));
    }
}
