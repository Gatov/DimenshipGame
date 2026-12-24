using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.ShellModel.Launch;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>The twenty fixed sample fields a launch is shown by (seeded rock field spec, Decision 9), on the shipped Rift.</summary>
public class TripSamplesTests
{
    /// <summary>Nearest Rock, going home only when full.</summary>
    private static FacilityProgram Fill => Runs.NearestRock with
    {
        Rules = new[]
        {
            new ProgramRule("Go home", new RuleStep[]
            {
                new Branch(new CargoFillIs(Comparison.GreaterOrEqual, 100), new RuleStep[] { new ReturnToCraft(), new ExitProgram() }, null),
            }),
            Runs.NearestRock.Rules[1],
        },
    };

    private static TripRange Fly(int bots, FacilityProgram program) => TripSamples.Fly(
        Runs.Rift, Runs.Dock, Enumerable.Repeat(new CrewMember(Runs.Miner, program), bots).ToList(), Vessel.Catalog);

    [Test]
    public void TheRiftsTypicalTrip()
    {
        Assert.That(Fly(1, Runs.NearestRock), Is.EqualTo(new TripRange(236, 261, 317)));
        Assert.That(Fly(2, Runs.NearestRock), Is.EqualTo(new TripRange(163, 182, 248)));
        Assert.That(Fly(1, Fill), Is.EqualTo(new TripRange(219, 239, 273)));
    }

    [Test]
    public void ATimedSite_IsOneLengthThreeTimes()
    {
        var site = Vessel.Catalog.Stratum(new StratumId("native_day_behind"))!;

        Assert.That(TripSamples.Fly(site, Runs.Dock, Array.Empty<CrewMember>(), Vessel.Catalog), Is.EqualTo(new TripRange(250, 250, 250)));
    }

    [Test]
    public void TheSamples_TakeNothingFromTheWorld()
    {
        var vessel = new Vessel();
        vessel.Commission(new ExecutorId("dock_a"));
        vessel.PutInHangar(Runs.Miner);
        vessel.Engine.Advance(1);
        var composer = new LaunchComposer(Vessel.Catalog, Vessel.Scenario, new ExecutorId("dock_a"));
        composer.Refresh(vessel.Engine.Snapshot);
        var before = WorldSave.Write(Vessel.Catalog, vessel.Engine.State);

        _ = composer.Bays;

        Assert.That(composer.Estimate.Typical.Longest, Is.GreaterThan(composer.Estimate.Typical.Shortest), "fixture: samples were flown");
        Assert.That(WorldSave.Write(Vessel.Catalog, vessel.Engine.State), Is.EqualTo(before));
    }
}
