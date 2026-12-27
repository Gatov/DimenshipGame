using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The fields a simulation may fly (trip simulation spec, Decision 4): the ones real trips found, each named by its
/// trip, and none the player has not seen.
/// </summary>
[TestFixture]
public sealed class PastFieldsTests
{
    private static readonly ExecutorId DockA = new("dock_a");

    private static IReadOnlyList<PastField> Of(Vessel vessel) => PastFields.Of(vessel.Engine.Snapshot, Vessel.Catalog);

    /// <summary>A second trip to the Rift from the pad the first flew from, home: the pad is emptied first, as a player would.</summary>
    private static void FlyTheRiftAgain(Vessel vessel)
    {
        var engine = vessel.Engine;
        Assert.That(engine.Execute(new UnloadPad(DockA)), Is.InstanceOf<CommandAccepted>());
        engine.Advance(1_000);
        var launch = engine.Execute(Launches.Of(engine, DockA, Missions.Rift));
        Assert.That(launch, Is.InstanceOf<CommandAccepted>(), (launch as CommandRefused)?.Reason);
        Missions.AdvanceUntilAllHome(engine);
    }

    [Test]
    public void NoFieldIsOffered_BeforeATripIsHome()
    {
        Assert.That(Of(new Vessel()), Is.Empty);
    }

    [Test]
    public void ATripHomeFromTheRift_OffersItsField()
    {
        var vessel = new Vessel();
        var home = Missions.HomeFromTheRift(vessel);

        var field = Of(vessel).Single();
        Assert.That(field.Trip.Id, Is.EqualTo(home.Id));
        Assert.That(field.Seed, Is.EqualTo(home.FieldSeed));
        Assert.That(field.Flown, Is.SameAs(home.Run));
        Assert.That(field.Rocks, Is.EqualTo(home.Run!.Rocks.Count));
        Assert.That(field.Total, Is.EqualTo(home.Run.Rocks.Sum(r => r.Load)));
        Assert.That(field.FlownTicks, Is.EqualTo(TripClock.TripLength(Runs.Rift, home.Work!)));
        Assert.That(field.OpenBays, Is.EqualTo(2));
        Assert.That(field.Site, Is.SameAs(Runs.Rift));
        Assert.That(field.Dock, Is.SameAs(Runs.Dock));
        Assert.That(field.PadName, Is.EqualTo("PAD 1"));
    }

    [Test]
    public void ATripStillWorking_OffersNone()
    {
        var vessel = new Vessel();
        Missions.LaunchFromDockA(vessel);
        while (vessel.Engine.Snapshot.Missions.Single().Phase != MissionPhase.Working)
            vessel.Engine.Advance(1);

        Assert.That(vessel.Engine.Snapshot.Missions.Single().Run, Is.Not.Null, "fixture: the craft has seen its field");
        Assert.That(Of(vessel), Is.Empty, "a field is on offer once its trip is home, not before");
    }

    [Test]
    public void TheCorridorsTrip_OffersNone()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheDayBehind();
        Missions.AdvanceUntilAllHome(vessel.Engine);

        Assert.That(vessel.Engine.Snapshot.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered), "fixture");
        Assert.That(Of(vessel), Is.Empty, "a timed site has no field");
    }

    [Test]
    public void Fields_AreListedLatestFirst()
    {
        var vessel = new Vessel();
        Missions.HomeFromTheRift(vessel);
        FlyTheRiftAgain(vessel);

        var fields = Of(vessel);
        Assert.That(fields, Has.Count.EqualTo(2));
        Assert.That(fields[0].Trip.DepartedAtTick, Is.GreaterThan(fields[1].Trip.DepartedAtTick));
    }

    [Test]
    public void AFieldOfOneTrip_IsFoundByItsTrip_AndATripWithNoneAnswersNull()
    {
        var vessel = new Vessel();
        var home = Missions.HomeFromTheRift(vessel);
        FlyTheRiftAgain(vessel);
        var snapshot = vessel.Engine.Snapshot;

        Assert.That(PastFields.Of(home.Id, snapshot, Vessel.Catalog)!.Trip.Id, Is.EqualTo(home.Id));
        Assert.That(PastFields.Of(new MissionId(999), snapshot, Vessel.Catalog), Is.Null);
    }

    [Test]
    public void AFieldsWords_SayItsTripItsRocksAndHowLongItWasFlown()
    {
        var vessel = new Vessel();
        var home = Missions.HomeFromTheRift(vessel);

        var words = string.Join(" · ", new[]
        {
            Units.FormatSimTime(home.DepartedAtTick),
            "PAD 1",
            $"{home.Run!.Rocks.Count} ROCKS",
            $"{ItemQuantity.Digits(home.Run.Rocks.Sum(r => r.Load))} KG",
            $"FLOWN IN {TripClock.Text(TripClock.TripLength(Runs.Rift, home.Work!))}",
        });
        var field = Of(vessel).Single();
        Assert.That(field.Words, Is.EqualTo(words));
        Assert.That(field.Name, Is.EqualTo($"{Units.FormatSimTime(home.DepartedAtTick)} · PAD 1"), "a picker's first line");
        Assert.That($"{field.Name} · {field.Found}", Is.EqualTo(words), "and its second is the rest");
    }

    /// <summary>A save can outlive its pad's place in the vessel; the field its trip found is still one the player saw.</summary>
    [Test]
    public void AFieldWhosePadIsGone_IsOfferedWithNoCraft()
    {
        var vessel = new Vessel();
        Missions.HomeFromTheRift(vessel);
        var snapshot = vessel.Engine.Snapshot;
        var without = snapshot with { Executors = snapshot.Executors.Where(e => e.Id != DockA).ToList() };

        var field = PastFields.Of(without, Vessel.Catalog).Single();
        Assert.That(field.Dock, Is.Null);
        Assert.That(field.PadName, Is.EqualTo("PAD ?"));
        Assert.That(field.OpenBays, Is.EqualTo(1), "a dock that is not there has one bay, as the kernel reads it");
    }
}
