using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Programs;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// A launch to a site with a swarm, as the vessel sees it (drone swarm spec, Decision 1): the trip is worked out from the
/// mission's seed as a mining trip is, so nothing of a fight is saved and nothing of it is told before the craft is there.
/// </summary>
public class SwarmExpeditionTests
{
    private static readonly StratumId Wreck = new("wreck");
    private static readonly StorageId PadHold = FieldVessel.PadHold;
    private static readonly ExecutorId Pad = FieldVessel.Pad;

    /// <summary>The craft's arrival, and a tick well into the fight.</summary>
    private const long Arrival = SimulationEngine.LaunchPreparationTicks + FieldVessel.Transit;

    private const long MidFight = Arrival + 100;

    private static WorldBuilder Builder(params ProgramRule[] rules) => Builder(0, rules);

    private static WorldBuilder Builder(long carries, params ProgramRule[] rules) => SwarmVessel.Builder(carries: carries)
        .Program(SwarmVessel.Program(rules.Length > 0 ? rules : new[] { SwarmVessel.Attack }) with { Id = new ProgramId("attack") })
        .Storage(WorldBuilder.Hold)
        .Storage(PadHold)
        .Storage(FieldVessel.Hangar, StorageArchetype.FullHold, new ItemAmount(SwarmVessel.Fighter, 2_000))
        .Producer(
            Pad, FacilityType.MissionDock, null, storage: PadHold, craftHold: 8_000_000, hangar: FieldVessel.Hangar, craftBays: 2)
        .Stratum(Wreck, MissionKind.Scavenging, SwarmVessel.Combat.Purpose, FieldVessel.MatterMix, FieldVessel.Transit, SwarmVessel.Field, botLimit: 2);

    private static SimulationEngine Launched(WorldBuilder builder, long ticks)
    {
        var engine = builder.Engine();
        Launches.Send(engine, Pad, Wreck, 2);
        engine.Advance(ticks);
        return engine;
    }

    private static string Written(SimulationEngine engine) => WorldSave.Write(engine.Catalog, engine.State);

    private static Mission Trip(SimulationEngine engine) => engine.State.Missions.Missions.Single();

    [Test]
    public void ALaunchToASwarm_GrowsItFromTheMissionsSeed_AndBringsEveryBotHome()
    {
        var engine = Launched(Builder(), MidFight);

        var run = engine.Snapshot.Missions.Single().Run!;
        var seed = Trip(engine).FieldSeed!.Value;
        Assert.That(run.Drones.Select((_, i) => run.DronePlace(i, 0)), Is.EqualTo(SwarmVessel.Swarm.Grow(seed)));
        Assert.That(run.Bots.Select(l => l[0].Kind), Is.All.EqualTo(LegKind.Engage));

        engine.Advance(1_000);
        Assert.That(Trip(engine).Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.Available(FieldVessel.Hangar, SwarmVessel.Fighter), Is.EqualTo(2_000));
        Assert.That(engine.State.Bots.Bots.Select(b => b.Hangar), Is.All.EqualTo(FieldVessel.Hangar));
    }

    /// <summary>How many drones there are and how long the fight lasts would be known at the launch, to whoever looked.</summary>
    [Test]
    public void ASwarmTrip_IsWithheldUntilTheCraftArrives()
    {
        var engine = Launched(Builder(), Arrival - 1);
        Assert.That((engine.Snapshot.Missions.Single().Run, engine.Snapshot.Missions.Single().Work), Is.EqualTo(((FieldRun?)null, (long?)null)));

        engine.Advance(1);
        Assert.That(engine.Snapshot.Missions.Single().Run, Is.Not.Null);
    }

    /// <summary>A trip keeps its crew's programs as it flew them, so a word the save could not write would lose the trip.</summary>
    [Test]
    public void AProgramOfAFightsWords_IsSavedAndLoaded()
    {
        var builder = Builder(SwarmVessel.FighterRules);
        var engine = Launched(builder, 5);
        var saved = Written(engine);
        var loaded = WorldSave.Read(saved, builder.Catalog(), new[] { builder.Scenario() });

        Assert.That(loaded.Errors, Is.Empty);
        Assert.That(saved, Does.Contain("cannot_fire").And.Contain("armour"));
        Assert.That(WorldSave.Write(builder.Catalog(), loaded.State!), Is.EqualTo(saved));
    }

    [TestCase(5)]
    [TestCase(MidFight)]
    [TestCase(Arrival + 605)]
    public void ASaveMidFight_ComesBackTheSame(long ticks)
    {
        var builder = Builder();
        var straight = Launched(builder, ticks);
        var saved = Written(straight);
        var loaded = WorldSave.Read(saved, builder.Catalog(), new[] { builder.Scenario() });
        Assert.That(loaded.Errors, Is.Empty);
        var resumed = new SimulationEngine(builder.Catalog(), loaded.State!);
        Assert.That(resumed.Snapshot.Missions.Single().Run, Is.EqualTo(straight.Snapshot.Missions.Single().Run));

        straight.Advance(1_000);
        resumed.Advance(1_000);
        Assert.That(Written(resumed), Is.EqualTo(Written(straight)));
    }

    /// <summary>Not a stock of nothing either, which a save would carry and every list of the hold would show.</summary>
    [Test]
    public void NothingLands_AndTheHoldIsAsItWas()
    {
        var engine = Launched(Builder(), 1_500);

        Assert.That(Trip(engine).Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(engine.State.Vessel.Storages.Single(s => s.Id == PadHold).Stock, Is.Empty);
    }

    /// <summary>A trip that lands nothing needs no room, so a full hold is no reason to keep a fighter at home.</summary>
    [Test]
    public void AFullHold_KeepsNoFighterHome()
    {
        var engine = Builder().Engine();
        engine.State.Vessel.Storages.Single(s => s.Id == PadHold).Stock.Add(new StoredItem(FieldVessel.MatterMix, 100_000_000));

        Launches.Send(engine, Pad, Wreck, 2);
        engine.Advance(1_500);
        Assert.That(Trip(engine).Phase, Is.EqualTo(MissionPhase.Delivered));
    }

    /// <summary>
    /// A vessel whose one site yields nothing has nobody who mines. Were a fighter taken for a miner, an order short of
    /// material would be told that mining brings it.
    /// </summary>
    [Test]
    public void ASiteThatYieldsNothing_MakesNoMinerOfAFighter()
    {
        var fights = Builder(1_600_000);
        Assert.That(Collaborators.Over(fights).Orders().CanMine, Is.False);

        var mines = fights.Stratum(new StratumId("seam"), MissionKind.Mining, SwarmVessel.Combat.Purpose, FieldVessel.MatterMix, FieldVessel.Transit,
            SwarmVessel.Mixed);
        Assert.That(Collaborators.Over(mines).Orders().CanMine, Is.True);
    }
}
