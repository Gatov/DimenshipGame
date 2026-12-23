using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;
using static Dimenship.Core.Tests.Simulation.FieldVessel;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The number a launch to a rock field draws and keeps (seeded rock field spec, Decision 1): when one is taken, that a
/// trip is the same trip across a save, and that every new game meets the same fields in the same order.
/// </summary>
public class FieldSeedTests
{
    private const ulong First = 0x6DD26AF430766FD6;
    private const ulong Second = 0x84B45179435E4610;

    private static readonly StratumId Survey = new("survey");

    /// <summary>The field vessel with a timed site beside the Rift, worked by the same bot.</summary>
    private static WorldBuilder WithASurvey(long bots = 2_000) => Builder(bots)
        .Stratum(Survey, MissionKind.Scavenging, new[] { new ItemAmount(Miner, 1_000) }, Array.Empty<ItemAmount>(), Transit, workTicks: 30);

    private static ulong[] Streams(SimulationEngine engine) => engine.State.Random.Streams.ToArray();

    private static void Accept(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    [Test]
    public void ALaunchToAField_TakesOneNumber_AndATimedSiteNone()
    {
        var engine = WithASurvey().Engine();
        var before = Streams(engine);

        Accept(engine, new LaunchExpedition(Pad, Survey));
        Assert.That(engine.State.Missions.Missions[^1].FieldSeed, Is.Null);
        Assert.That(engine.Snapshot.Missions[^1].FieldSeed, Is.Null);
        Assert.That(Streams(engine), Is.EqualTo(before), "a timed site draws nothing");
        UntilDelivered(engine);

        Accept(engine, new LaunchExpedition(Pad, Rift, 2));
        Assert.That(engine.State.Missions.Missions[^1].FieldSeed, Is.EqualTo(First), "the first number, for the first field");
        Assert.That(engine.Snapshot.Missions[^1].FieldSeed, Is.EqualTo(First));
        Assert.That(engine.Snapshot.Missions[^1].Run!.Rocks, Is.EqualTo(FieldVessel.Field.Grow(First)));
        var expected = before.ToArray();
        SeededSequence.Step(ref expected[(int)RngDomain.Mission]);
        Assert.That(Streams(engine), Is.EqualTo(expected), "one step of one stream, whatever the crew");

        UntilDelivered(engine);
        Assert.That(Streams(engine), Is.EqualTo(expected), "and nothing during the trip");
    }

    /// <summary>
    /// The number is not put back. Were it, a cancel would be a way to have the same field again, which matters to nobody
    /// while the field is unseen, but a launch would no longer be told from the one before it.
    /// </summary>
    [Test]
    public void ACancelledLaunch_HasUsedItsNumber()
    {
        var engine = Builder().Engine();
        Accept(engine, new LaunchExpedition(Pad, Rift));
        Accept(engine, new CancelExpedition(engine.State.Missions.Missions[^1].Id));

        Accept(engine, new LaunchExpedition(Pad, Rift));

        Assert.That(engine.State.Missions.Missions.Select(m => m.FieldSeed), Is.EqualTo(new ulong?[] { First, Second }));
    }

    /// <summary>
    /// A refusal says that nothing happened, so it has drawn nothing: a launch refused by each check in turn, the last ones
    /// included, leaves the world as it was and the next field the first.
    /// </summary>
    [Test]
    public void ARefusedLaunch_HasNot()
    {
        var engine = Builder().Engine();
        var before = WorldSave.Write(engine.Catalog, engine.State);
        var nearest = new ProgramId("nearest_rock");

        foreach (var refused in new[]
                 {
                     new LaunchExpedition(Pad, Rift, 3),
                     new LaunchExpedition(Pad, Rift, 1, new[] { new ProgramId("basic") }),
                     new LaunchExpedition(Pad, Rift, 2, new[] { nearest }),
                     new LaunchExpedition(Pad, Rift, 1, new[] { nearest }, new[] { 3 }),
                     new LaunchExpedition(Pad, Rift, 2, new[] { nearest, nearest }, new[] { 2, 1 }),
                 })
        {
            Assert.That(engine.Execute(refused), Is.InstanceOf<CommandRefused>());
            Assert.That(WorldSave.Write(engine.Catalog, engine.State), Is.EqualTo(before));
        }

        Accept(engine, new LaunchExpedition(Pad, Rift));
        Assert.That(engine.State.Missions.Missions.Single().FieldSeed, Is.EqualTo(First));
    }

    /// <summary>A full pad hold is the check nearest the draw.</summary>
    [Test]
    public void ALaunchRefusedForWantOfRoom_DrawsNothing()
    {
        var engine = Builder().Engine();
        engine.State.Vessel.Storages.Single(s => s.Id == PadHold).Stock.Add(new StoredItem(MatterMix, 95_000_000));
        var before = Streams(engine);

        Assert.That(engine.Execute(new LaunchExpedition(Pad, Rift)), Is.InstanceOf<CommandRefused>());

        Assert.That(Streams(engine), Is.EqualTo(before));
    }

    /// <summary>
    /// The field every new game's first trip meets, which the demo is played on. It moves only if the default seed, the
    /// generator or the Rift's rules do, and then what the demo shows has to be looked at again.
    /// </summary>
    [Test]
    public void TheDefaultSeedsFirstField_IsThis()
    {
        var engine = Shipped.Engine();
        var seed = engine.State.Random.Next(RngDomain.Mission);

        Assert.That(seed, Is.EqualTo(First));
        Assert.That(Shipped.Catalog.Stratum(DefaultVessel.ShallowRift)!.Field!.Grow(seed).Select(r => r.Load / 1000),
            Is.EqualTo(new long[] { 1619, 995, 935, 2264, 1443, 1750, 1788, 888, 4222, 770 }));
    }

    private static IEnumerable<TestCaseData> Moments()
    {
        const long arrival = SimulationEngine.LaunchPreparationTicks + Transit;
        yield return new TestCaseData(0L, MissionPhase.Preparing);
        yield return new TestCaseData(SimulationEngine.LaunchPreparationTicks + 3, MissionPhase.Outbound);
        yield return new TestCaseData(arrival, MissionPhase.Working);
        yield return new TestCaseData(arrival + 25, MissionPhase.Working);
        yield return new TestCaseData(arrival + FirstWorkOfTwo - 1, MissionPhase.Working);
        yield return new TestCaseData(arrival + FirstWorkOfTwo + 5, MissionPhase.Inbound);
        yield return new TestCaseData(Trip(FirstWorkOfTwo), MissionPhase.Delivered);
    }

    /// <summary>
    /// The field is grown again after a load, from the seed alone, so the rest of the trip is the rest of that trip, and the
    /// next launch meets the field it would have met.
    /// </summary>
    [TestCaseSource(nameof(Moments))]
    public void ATripSavedMidway_EndsAsOneNeverSaved(long ticks, MissionPhase phase)
    {
        var builder = Builder();
        var straight = Launched(builder, ticks);
        var resumed = Reloaded(builder, Launched(builder, ticks));
        Assert.That(resumed.State.Missions.Missions.Single().Phase, Is.EqualTo(phase), "fixture: saved in another phase");
        Assert.That(resumed.Snapshot.Missions.Single().Run, Is.EqualTo(straight.Snapshot.Missions.Single().Run));

        foreach (var engine in new[] { straight, resumed })
        {
            engine.Advance(Trip(FirstWorkOfTwo) - ticks);
            Assert.That(engine.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered));
            Assert.That(engine.Available(PadHold, MatterMix), Is.EqualTo(8_000_000));
            Accept(engine, new LaunchExpedition(Pad, Rift, 2));
            UntilDelivered(engine);
        }

        Assert.That(resumed.State.Missions.Missions[^1].FieldSeed, Is.EqualTo(Second));
        Assert.That(Written(resumed), Is.EqualTo(Written(straight)));
    }

    /// <summary>
    /// The one phase no trip stays in by itself, since its room was kept: a pad's hold filled by hand while the craft was
    /// away keeps it docked, and it lands what the field it flew gave once there is room.
    /// </summary>
    [Test]
    public void ATripSavedWhileUnloading_EndsAsOneNeverSaved()
    {
        var builder = Builder();
        SimulationEngine Waiting()
        {
            var engine = Launched(builder, SimulationEngine.LaunchPreparationTicks);
            Stock(engine).Add(new StoredItem(MatterMix, 100_000_000));
            engine.Advance(Trip(FirstWorkOfTwo));
            return engine;
        }

        var straight = Waiting();
        var resumed = Reloaded(builder, Waiting());
        Assert.That(resumed.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Unloading), "fixture: it landed");

        foreach (var engine in new[] { straight, resumed })
        {
            Stock(engine).Clear();
            engine.Advance(1);
            Assert.That(engine.Available(PadHold, MatterMix), Is.EqualTo(8_000_000));
        }

        Assert.That(Written(resumed), Is.EqualTo(Written(straight)));

        static List<StoredItem> Stock(SimulationEngine engine) => engine.State.Vessel.Storages.Single(s => s.Id == PadHold).Stock;
    }

    [Test]
    public void AFieldTrip_WithNoSeed_IsRefused_ByPath()
    {
        var builder = WithASurvey();

        var errors = Rewritten(builder, Rift, mission => mission.Remove("fieldSeed"));

        Assert.That(errors, Is.EqualTo(new[] { "missions.missions[0].fieldSeed" }));
    }

    [Test]
    public void ATimedTrip_WithASeed_IsRefused_ByPath()
    {
        var builder = WithASurvey();

        var errors = Rewritten(builder, Survey, mission => mission["fieldSeed"] = 7);

        Assert.That(errors, Is.EqualTo(new[] { "missions.missions[0].fieldSeed" }));
    }

    /// <summary>A seed fills all 64 bits, so a save that passed one through a signed or a floating number would move the field.</summary>
    [Test]
    public void ASeedPastTheSignedRange_ComesBackWhole()
    {
        var builder = Builder();
        var engine = Launched(builder, 0);
        Accept(engine, new CancelExpedition(engine.State.Missions.Missions[^1].Id));
        Accept(engine, new LaunchExpedition(Pad, Rift));
        Assert.That(Second, Is.GreaterThan((ulong)long.MaxValue), "fixture");

        Assert.That(Reloaded(builder, engine).State.Missions.Missions[^1].FieldSeed, Is.EqualTo(Second));
    }

    private static SimulationEngine Launched(WorldBuilder builder, long ticks)
    {
        var engine = builder.Engine();
        Accept(engine, new LaunchExpedition(Pad, Rift, 2));
        engine.Advance(ticks);
        return engine;
    }

    private static string Written(SimulationEngine engine) => WorldSave.Write(engine.Catalog, engine.State);

    private static SimulationEngine Reloaded(WorldBuilder builder, SimulationEngine engine)
    {
        var read = WorldSave.Read(Written(engine), engine.Catalog, new[] { builder.Scenario() });
        Assert.That(read.Errors.Select(e => e.ToString()), Is.Empty);
        return new SimulationEngine(engine.Catalog, read.State!);
    }

    private static IEnumerable<string> Rewritten(WorldBuilder builder, StratumId site, Action<System.Text.Json.Nodes.JsonObject> rewrite)
    {
        var engine = builder.Engine();
        Accept(engine, new LaunchExpedition(Pad, site));
        var tree = System.Text.Json.Nodes.JsonNode.Parse(Written(engine))!;
        rewrite(tree["state"]!["missions"]!["missions"]![0]!.AsObject());
        return WorldSave.Read(tree.ToJsonString(), engine.Catalog, new[] { builder.Scenario() }).Errors.Select(e => e.Path);
    }
}
