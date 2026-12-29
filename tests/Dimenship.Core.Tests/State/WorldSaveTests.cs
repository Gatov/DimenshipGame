using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Orders;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.State;

/// <summary>
/// The five tests the save format exists to satisfy. They are the acceptance criteria for the
/// whole migration, not just for this stage: each of the three stages before it is only correct
/// if these pass, and each of the stages after it has to keep them passing.
/// </summary>
public class WorldSaveTests
{
    private static IReadOnlyList<Core.Content.Scenario> Scenarios => new[] { Shipped.ReadyHull };

    private static WorldState Load(string json, ContentCatalog catalog)
    {
        var result = WorldSave.Read(json, catalog, Scenarios);

        Assert.That(
            result.Errors.Select(e => e.ToString()).ToList(),
            Is.Empty,
            "the save did not load");

        return result.State!;
    }

    /// <summary>
    /// A vessel run far enough to have something in every interesting condition: a run in progress,
    /// a postponed haul, hauls part-moved and an order under way.
    /// A round-trip that only ever saw an idle world would prove very little.
    /// </summary>
    private static SimulationEngine Busy(long ticks = 300)
    {
        var engine = SimulationEngine.NewGame(Shipped.Catalog, WithAModuleHaul(Shipped.ReadyHull));
        engine.Advance(ticks);

        var placed = engine.Execute(new PlaceOrder(engine.PlanOrder(
            new OrderRequest(new ItemAmount(DefaultVessel.Component, 40_000)))));
        Assert.That(placed.Accepted, (placed as CommandRefused)?.Reason);

        // Until a run is under way and no stock moved this tick: a tick's net rate is scratch the save
        // does not carry, so a save made on a tick when stock moved reloads reading zero.
        for (var i = 0; i < 500; i++)
        {
            engine.Advance(1);
            if (engine.State.Tasks.All.Any(t => t.IsJob && t.RunActive)
                && engine.Snapshot.Resources.All(r => r.NetRatePerTick == 0))
            {
                break;
            }
        }

        return engine;
    }

    /// <summary>
    /// The vessel with one more standing haul authored: ten modules to Launch Pad 1, which never
    /// reach Resource Storage while no order makes them, so the line postpones for want of source
    /// material and keeps saying so. It is the scenario's, as a standing haul always is; writing work
    /// onto a line's queue mid-game was a fixture of the old executor (ruling R31).
    /// </summary>
    private static Scenario WithAModuleHaul(Scenario vessel) =>
        vessel with
        {
            InitialTransfers = vessel.InitialTransfers
                .Append(new ScenarioTransfer(DefaultVessel.Module, 10, DefaultVessel.ResourceStorage, DefaultVessel.DockAHold, DefaultVessel.DockASupply))
                .ToList(),
        };

    /// <summary>
    /// A canonical rendering of everything the shell can see. Used to compare two snapshots, which
    /// record equality cannot do: the record holds lists, and a list compares by reference.
    /// </summary>
    private static string Describe(WorldSnapshot snapshot)
    {
        var lines = new List<string> { $"tick={snapshot.Tick}", $"events={snapshot.TotalEventsEmitted}" };

        lines.AddRange(snapshot.Resources.Select(r =>
            $"resource {r.Id} {r.Amount}/{r.Capacity} {r.NetRatePerTick}"));

        lines.AddRange(snapshot.Storages.Select(s =>
            $"storage {s.Id} '{s.Label}' {s.FillPermille} "
            + string.Join(",", s.Items.Select(i => $"{i.Id}:{i.Amount}/{i.Capacity}"))));

        lines.Add($"energy {snapshot.Energy.Capacity} {snapshot.Energy.Draw} {snapshot.Energy.Reserve} "
            + $"{snapshot.Energy.CapHits} {snapshot.Energy.StarvedTicks}");

        lines.AddRange(snapshot.Executors.Select(e =>
            $"executor {e.Id} '{e.Label}' {e.Type} {e.LocalStorage} built={e.Built} {e.Status} {e.Configured} "
            + $"{e.CurrentTask} {e.PowerDraw} {e.RunTicksRemaining}/{e.RunTicksTotal} "
            + $"{e.SwitchOverTicksRemaining} {e.BlockReason} "
            + $"util={e.Utilization.Measured}:{e.Utilization.Working},{e.Utilization.Idle},"
            + $"{e.Utilization.WaitingForDelivery},{e.Utilization.MissingMaterial},{e.Utilization.StorageFull},{e.Utilization.Throttled},"
            + $"{e.Utilization.SwitchingOver},{e.Utilization.Held}"));

        lines.AddRange(snapshot.Transports.Select(t =>
            $"line {t.Id} '{t.Label}' {t.From}->{t.To} built={t.Built} {t.Status} {t.CurrentTask} "
            + $"[{string.Join(",", t.Cargo.Select(c => $"{c.Id}={c.Amount}"))}] "
            + $"{t.ThroughputPerTick} {t.LengthTicks} {t.Capacity} {t.CargoFillPermille} "
            + $"{t.LoadedLastTick} {t.DeliveredLastTick} {t.PowerDraw} {t.BlockReason} "
            + $"[{string.Join(",", t.Parcels.Select(p => $"{p.Position}:{p.Id}={p.Amount}"))}]"));

        lines.AddRange(snapshot.Sinks.Select(s => $"sink {s.Id} '{s.Label}' {s.PowerDraw}"));

        lines.AddRange(snapshot.Tasks.Select(t => t.Action switch
        {
            Produce p =>
                $"task {t.Id} produce {p.Schematic} {t.Executor} {t.LotsDone}/{p.Lots} "
                + $"{t.State} {t.LastReason} {t.PostponedAtTick} "
                + $"{t.EnqueuedAtTick}/{t.FirstStartedAtTick}/{t.CompletedAtTick} {t.Purpose}",
            Transfer x =>
                $"task {t.Id} transfer {x.Item} {t.Executor} {x.From}->{x.To} "
                + $"{t.MovedQuantity}/{x.Quantity} {t.State} {t.LastReason} {t.PostponedAtTick} "
                + $"{t.EnqueuedAtTick}/{t.FirstStartedAtTick}/{t.CompletedAtTick} {t.Purpose}",
            _ => $"task {t.Id} unknown {t.Executor} {t.State}",
        }));

        lines.AddRange(snapshot.InProcess.Select(i => $"in-process {i.Id} {i.InRuns} {i.OnBelts}"));
        lines.AddRange(snapshot.Orders.Select(o => $"order {o.Id} {o.State} {o.Delivered}"));
        lines.AddRange(snapshot.Missions.Select(m =>
            $"mission {m.Id} {m.Site} {m.Dock} {m.Kind} {m.Phase} {m.DepartedAtTick}->{m.PhaseEndsAtTick} docked={m.DockedAtTick} "
            + $"{m.Destination} [{string.Join(",", m.Manifest.Select(a => $"{a.Item}={a.Quantity}"))}] "
            + $"bots=[{string.Join(",", m.Bots)}]"));
        lines.AddRange(snapshot.Bots.Select(b => $"bot {b.Id} {b.Kind} {b.Serial} {b.Name} {b.Program} {b.Hangar} {b.Mission}"));

        lines.Add($"story locks={snapshot.StoryLocks} flags=[{string.Join(",", snapshot.StoryFlags)}]");

        lines.AddRange(snapshot.RecentEvents.Select(e =>
            $"event {e.Tick}|{e.Category}|{e.Code}|{e.Subject}|"
            + string.Join(",", e.Data.OrderBy(p => p.Key, StringComparer.Ordinal)
                .Select(p => $"{p.Key}={p.Value}"))));

        return string.Join("\n", lines);
    }

    [Test]
    public void RoundTrip_ReproducesTheWorldExactly()
    {
        var engine = Busy();
        var catalog = Shipped.Catalog;

        // Every condition the round-trip is supposed to survive, asserted to actually be present:
        // a fixture that quietly stopped exercising one of them would still pass.
        Assert.That(
            engine.State.Tasks.All.Where(t => t.IsJob).Any(t => t.RunActive),
            Is.True,
            "no run is in progress, so the round-trip proves less than it claims");
        Assert.That(
            engine.State.Tasks.All.Where(t => t.IsTransfer).Any(t => t.State == TaskState.Postponed),
            Is.True,
            "nothing is postponed");
        Assert.That(
            engine.State.Tasks.All.Where(t => t.IsTransfer).Any(t => t.LoadedQuantity > 0),
            Is.True,
            "no haul has loaded anything");
        Assert.That(engine.State.Orders.Ranked, Is.Not.Empty, "no order is under way");

        var written = WorldSave.Write(catalog, engine.State);
        var reloaded = Load(written, catalog);

        // Deep equality, by the only definition that is meaningful for a save: the world writes
        // the same bytes the second time. Canonical output is what makes this a real comparison —
        // sets are sorted and every ordered collection is an array.
        Assert.That(WorldSave.Write(catalog, reloaded), Is.EqualTo(written));

        // And the same world to anything reading it, not merely the same file.
        Assert.That(
            Describe(new SimulationEngine(catalog, reloaded).Snapshot),
            Is.EqualTo(Describe(engine.Snapshot)));
    }

    [Test]
    public void RoundTrip_KeepsARoomInEveryWait()
    {
        // Every room runs its program, so every room saves its wait. One room is given each wait in
        // turn (one naming what it misses, as a room that misses material does) on the stocked vessel,
        // and the save must load without an error and write the same bytes again: a wait the save
        // could not carry would come back as another, and the room would tell the player something new
        // after a load.
        var catalog = Shipped.Catalog;
        foreach (var wait in Enum.GetValues<RoomWait>())
        {
            var engine = Shipped.StockedEngine();
            var room = engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryA);
            room.Wait = wait;
            if (wait == RoomWait.MissingMaterial)
            {
                room.Missing = new ItemAmount(DefaultVessel.BasicMetals, 80_000);
                room.SomebodyIsMakingIt = true;
            }

            var written = WorldSave.Write(catalog, engine.State);
            var loaded = Load(written, catalog);

            Assert.That(loaded.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryA).Wait, Is.EqualTo(wait));
            Assert.That(WorldSave.Write(catalog, loaded), Is.EqualTo(written), $"a room {wait} did not save as it was");
        }
    }

    [Test]
    public void RoundTrip_KeepsASwitchOverUnderWay()
    {
        // A reconfiguration in flight is real state — ticks elapsed, and the job being switched to —
        // and a save that dropped it would resume a room set up for the wrong recipe. The reactor is
        // set up to smelt and is ordered chips, so it changes over to forge.
        var reactor = new ExecutorId("reactor");
        var smelt = new SchematicId("smelt");
        var forge = new SchematicId("forge");

        var builder = new WorldBuilder()
            .Item(WorldBuilder.Ore)
            .Item(WorldBuilder.Alloy)
            .Item(WorldBuilder.Chip)
            .Storage(WorldBuilder.Hold, StorageArchetype.FullHold, new ItemAmount(WorldBuilder.Ore, 1_000))
            .Schematic(smelt, new ItemAmount(WorldBuilder.Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(WorldBuilder.Ore, 1))
            .Schematic(forge, new ItemAmount(WorldBuilder.Chip, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(WorldBuilder.Ore, 1))
            .Storage(new StorageId("reactor_buffer"))
            .Producer(reactor, FacilityType.MatterReactor, smelt, switchOverTicks: 30, storage: new StorageId("reactor_buffer"))
            .Transport(new ExecutorId("feed"), WorldBuilder.Hold, new StorageId("reactor_buffer"), 1_000)
            .Transport(new ExecutorId("home"), new StorageId("reactor_buffer"), WorldBuilder.Hold, 1_000);

        var catalog = builder.Catalog();
        var engine = builder.Engine();
        var placed = engine.Execute(new PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(WorldBuilder.Chip, 5)))));
        Assert.That(placed.Accepted, (placed as CommandRefused)?.Reason);
        engine.Advance(5);

        var switching = engine.State.Vessel.Facilities.Single();
        Assert.That(switching.SwitchOverRemaining, Is.GreaterThan(0), "nothing is reconfiguring");
        Assert.That(switching.SwitchTarget, Is.Not.Null);

        var written = WorldSave.Write(catalog, engine.State);
        var result = WorldSave.Read(written, catalog, new[] { builder.Scenario() });

        Assert.That(result.Errors.Select(e => e.ToString()).ToList(), Is.Empty);
        Assert.That(WorldSave.Write(catalog, result.State!), Is.EqualTo(written));

        var resumed = new SimulationEngine(catalog, result.State!);
        resumed.Advance(40);
        engine.Advance(40);

        Assert.That(Describe(resumed.Snapshot), Is.EqualTo(Describe(engine.Snapshot)));
        Assert.That(
            resumed.State.Vessel.Facilities.Single().Configured,
            Is.EqualTo(forge),
            "the reconfiguration did not finish on the far side of the save");
    }

    [Test]
    public void RoundTrip_KeepsCargoWhereItStandsOnTheBelt()
    {
        // Cargo in flight is material the vessel owns and a position on the belt is how far it
        // still has to go. A save that wrote only the totals would land it all at once on the
        // first tick after a load; one that wrote nothing would lose it outright.
        var line = new ExecutorId("long_haul");
        var buffer = new StorageId("buffer");

        var builder = new WorldBuilder()
            .Item(WorldBuilder.Ore, holdCapacity: 10_000)
            .Storage(WorldBuilder.Hold, StorageArchetype.FullHold, new ItemAmount(WorldBuilder.Ore, 1_000))
            .Storage(buffer)
            .Transport(line, WorldBuilder.Hold, buffer, throughputPerTick: 10, lengthTicks: 6)
            .Transfer(WorldBuilder.Ore, 30, WorldBuilder.Hold, buffer, line);

        var catalog = builder.Catalog();
        var engine = builder.Engine();
        engine.Advance(3);

        var aboard = engine.State.Vessel.Transports.Single().Belt
            .Select((slot, i) => (Index: i, slot?.Quantity))
            .Where(s => s.Quantity is not null)
            .ToList();
        Assert.That(aboard, Has.Count.EqualTo(3), "three ticks of cargo, on three separate slots");

        var written = WorldSave.Write(catalog, engine.State);
        var result = WorldSave.Read(written, catalog, new[] { builder.Scenario() });
        Assert.That(result.Errors.Select(e => e.ToString()).ToList(), Is.Empty);

        var restored = result.State!.Vessel.Transports.Single();
        Assert.That(restored.LengthTicks, Is.EqualTo(6));
        Assert.That(
            restored.Belt.Select((slot, i) => (Index: i, slot?.Quantity)).Where(s => s.Quantity is not null),
            Is.EqualTo(aboard),
            "every parcel came back on the slot it was on");
        Assert.That(
            result.State!.Tasks.All.Single().LoadedQuantity, Is.EqualTo(30),
            "and the haul remembers it has nothing left to pick up");
    }

    [Test]
    public void ABeltPositionTheRouteNoLongerHas_IsReportedAsDrift()
    {
        // Shortening a route in content under a save that was mid-haul. Dropping the cargo or
        // piling it onto the last slot are both a vessel silently changing how much it owns.
        var line = new ExecutorId("long_haul");
        var buffer = new StorageId("buffer");

        var builder = new WorldBuilder()
            .Item(WorldBuilder.Ore, holdCapacity: 10_000)
            .Storage(WorldBuilder.Hold, StorageArchetype.FullHold, new ItemAmount(WorldBuilder.Ore, 1_000))
            .Storage(buffer)
            .Transport(line, WorldBuilder.Hold, buffer, throughputPerTick: 10, lengthTicks: 6)
            .Transfer(WorldBuilder.Ore, 30, WorldBuilder.Hold, buffer, line);

        var catalog = builder.Catalog();
        var engine = builder.Engine();
        engine.Advance(3);

        var written = WorldSave.Write(catalog, engine.State).Replace("\"lengthTicks\": 6", "\"lengthTicks\": 2");
        var result = WorldSave.Read(written, catalog, new[] { builder.Scenario() });

        Assert.That(
            result.Errors.Any(e => e.Message.Contains("on a belt 2 ticks long")),
            Is.True,
            string.Join("\n", result.Errors.Select(e => e.ToString())));
    }

    [Test]
    public void ASaveWrittenBeforeTheScenarioGainedRoutes_IsReportedAsDrift_EveryRoute()
    {
        // K4's treatment lines were the first routes a scenario gained under saves already written,
        // and the hangar lines came the same way. A save from before them is neither run without
        // them in silence nor given them; every one it lacks is named.
        var catalog = Shipped.Catalog;
        var before = Shipped.ReadyHull with
        {
            Routes = Shipped.ReadyHull.Routes.Where(r => !r.Id.Value.EndsWith("_hangar") && !r.Id.Value.StartsWith("hangar_")).ToList(),
        };
        var written = WorldSave.Write(catalog, ScenarioSeeder.Seed(catalog, before));

        var result = WorldSave.Read(written, catalog, Scenarios);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Select(e => e.Message),
            Is.EquivalentTo(new[]
                {
                    "factory_a_hangar", "factory_b_hangar", "factory_c_hangar", "hangar_factory_a", "hangar_factory_b", "hangar_factory_c",
                }
                .Select(id => $"the scenario has a route '{id}' this save does not.")));
    }

    /// <summary>
    /// The shipped vessel with Launch Pad 1 built, a miner in the hangar, and that bot
    /// sent to the Shallow Rift. Seeded in state rather than built and ordered, which takes 421
    /// ticks and proves nothing a save test needs.
    /// </summary>
    private static SimulationEngine Launched(int bots = 1, int home = 0)
    {
        var state = Shipped.ReadyState();
        state.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Built = true;
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.Hauler, bots + home);
        var engine = new SimulationEngine(Shipped.Catalog, state);
        Launches.Send(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift, bots);
        return engine;
    }

    [Test]
    public void AnExpeditionAway_SurvivesASave_AndReturnsOnTheSameTick()
    {
        var catalog = Shipped.Catalog;

        // The Shallow Rift: twenty ticks each way and 217 at work, on the field every new game meets first.
        const long trip = SimulationEngine.LaunchPreparationTicks + 2 * 20 + 217;

        var interrupted = Launched();
        interrupted.Advance(100);
        Assert.That(interrupted.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Working), "fixture: saved at the site");
        var resumed = new SimulationEngine(catalog, Load(WorldSave.Write(catalog, interrupted.State), catalog));
        resumed.Advance(trip - 100);

        var straight = Launched();
        straight.Advance(trip);

        var mission = resumed.State.Missions.Missions.Single();
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(resumed.Snapshot.RecentEvents.Single(e => e.Code == EventCode.ExpeditionReturned).Tick,
            Is.EqualTo(mission.ArrivesAtTick), "it returned on its tick, not one either side");
        Assert.That(Describe(resumed.Snapshot), Is.EqualTo(Describe(straight.Snapshot)));
        Assert.That(
            WorldSave.Write(catalog, resumed.State),
            Is.EqualTo(WorldSave.Write(catalog, straight.State)),
            "the two worlds differ somewhere the snapshot does not show");
    }

    [Test]
    public void ASaveMadeWithACraftAway_LandsTheBotInTheHangar_AfterLoading()
    {
        // The return's two destinations are found from the dock's saved hangar and the mission's
        // saved destination, and the room held for each is rebuilt from the ledger on load. A
        // world that lost either across the save would land the bot somewhere else, or not at all.
        var catalog = Shipped.Catalog;
        var original = Launched();
        var mixBefore = original.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix);
        while (original.State.Missions.Missions.Single().Phase != MissionPhase.Working)
        {
            original.Advance(1);
        }

        var loaded = new SimulationEngine(catalog, Load(WorldSave.Write(catalog, original.State), catalog));

        foreach (var engine in new[] { original, loaded })
        {
            while (engine.State.Missions.Missions.Single().Phase != MissionPhase.Delivered)
            {
                Assert.That(engine.State.Clock.Tick, Is.LessThan(1_000), "the craft never came home");
                engine.Advance(1);
            }
        }

        Assert.That(loaded.State.Clock.Tick, Is.EqualTo(original.State.Clock.Tick), "on the same tick");
        Assert.That(loaded.Available(DefaultVessel.Hangar, DefaultVessel.Hauler), Is.EqualTo(1_000),
            "the bot is home in the hangar");
        Assert.That(loaded.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.EqualTo(mixBefore + 8_000_000),
            "and the yield in the pad's hold");
        Assert.That(WorldSave.Write(catalog, loaded.State), Is.EqualTo(WorldSave.Write(catalog, original.State)));
    }

    [Test]
    public void ASaveMadeWithTwoBotsAway_LandsBothInTheHangar_AfterLoading()
    {
        // The save is made in Outbound, before the work has a length: the Working phase's end is
        // worked out when the craft arrives, from the crew the reloaded manifest and programs name and
        // nowhere else. A load that lost a bot would fly the field with one and land on another tick
        // (217 ticks of work, a 267-tick trip, and not 142 and 192).
        var catalog = Shipped.Catalog;
        var original = Launched(bots: 2);
        var mixBefore = original.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix);
        while (original.State.Missions.Missions.Single().Phase != MissionPhase.Outbound)
        {
            original.Advance(1);
        }

        var loaded = new SimulationEngine(catalog, Load(WorldSave.Write(catalog, original.State), catalog));
        Assert.That(loaded.State.Missions.Missions.Single().Phase, Is.EqualTo(MissionPhase.Outbound), "fixture: saved before the work");

        foreach (var engine in new[] { original, loaded })
        {
            while (engine.State.Missions.Missions.Single().Phase != MissionPhase.Delivered)
            {
                Assert.That(engine.State.Clock.Tick, Is.LessThan(1_000), "the craft never came home");
                engine.Advance(1);
            }
        }

        Assert.That(loaded.State.Clock.Tick, Is.EqualTo(original.State.Clock.Tick), "on the same tick");
        Assert.That(loaded.State.Clock.Tick, Is.EqualTo(192), "two bots, not one");
        Assert.That(loaded.Snapshot.Missions.Single().Run!.Bots, Has.Count.EqualTo(2), "the crew is read back off the manifest");
        Assert.That(loaded.Snapshot.Missions.Single().Work!.WorkTicks, Is.EqualTo(142), "two bots on Nearest Rock");
        Assert.That(loaded.Available(DefaultVessel.Hangar, DefaultVessel.Hauler), Is.EqualTo(2_000),
            "both bots are home in the hangar");
        Assert.That(loaded.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix), Is.EqualTo(mixBefore + 8_000_000));
        Assert.That(WorldSave.Write(catalog, loaded.State), Is.EqualTo(WorldSave.Write(catalog, original.State)));
    }

    /// <summary>
    /// A bot rides its line in halves, so a save can fall between them. The half in the hangar is stock and names nobody;
    /// the loaded world must enrol the bot on the tick the other half lands, with the serial it would have had, or the
    /// same play saved and not saved would call one bot by two names.
    /// </summary>
    [Test]
    public void ASaveWithABotHalfWayAlongTheLine_EnrolsItOnTheSameTick_UnderTheSameName()
    {
        var builder = BotRosterTests.Vessel(home: 1_000, made: (FieldVessel.Miner, 1_000));
        var catalog = builder.Catalog();
        var straight = builder.Engine();
        while (straight.Available(FieldVessel.Hangar, FieldVessel.Miner) != 1_500)
        {
            Assert.That(straight.State.Clock.Tick, Is.LessThan(50), "fixture: half a bot never arrived");
            straight.Advance(1);
        }

        var read = WorldSave.Read(WorldSave.Write(catalog, straight.State), catalog, new[] { builder.Scenario() });
        Assert.That(read.Errors, Is.Empty);
        var loaded = new SimulationEngine(catalog, read.State!);
        Assert.That(loaded.Snapshot.Bots, Has.Count.EqualTo(1), "half a bot is nobody");

        straight.Advance(1);
        loaded.Advance(1);

        Assert.That(loaded.Snapshot.Bots.Select(b => b.Name), Is.EqualTo(new[] { "HM-K8", "HM-B3" }));
        Assert.That(loaded.Snapshot.Bots, Is.EqualTo(straight.Snapshot.Bots));
        Assert.That(WorldSave.Write(catalog, loaded.State), Is.EqualTo(WorldSave.Write(catalog, straight.State)));
    }

    /// <summary>
    /// The roster's rule at a load (bots are individuals spec, Decision 1): what play could not have left is refused by
    /// path, since a roster that disagreed with the hangar would launch a bot nobody holds or hold one nobody can send.
    /// The fixture has bot 1 away on mission 1 and bot 2 in the hangar.
    /// </summary>
    [TestCase("a bot whose hangar holds none", "vessel.storages[hangar].stock")]
    [TestCase("a whole bot nobody is named for", "vessel.storages[hangar].stock")]
    [TestCase("a bot in a hangar and on a mission", "bots.bots[1]")]
    [TestCase("a bot in no place", "bots.bots[1]")]
    [TestCase("a bot in a storage that is no hangar", "bots.bots[1].hangar")]
    [TestCase("a bot on a mission that does not name it", "bots.bots[0].mission")]
    [TestCase("a bot on a mission that is over", "bots.bots[0].mission")]
    [TestCase("a bot on no mission there is", "bots.bots[0].mission")]
    [TestCase("a mission naming a bot at home", "missions.missions[0].bots")]
    [TestCase("a mission naming a bot there is not", "missions.missions[0].bots")]
    [TestCase("a mission naming one bot twice", "missions.missions[0].bots")]
    [TestCase("a mission naming nobody", "missions.missions[0].bots")]
    [TestCase("a mission naming a bot of a kind it did not take", "missions.missions[0].bots")]
    [TestCase("a count of serials below nothing", "bots.serials[0].last")]
    [TestCase("a count of ids below nothing", "bots.nextBotId")]
    [TestCase("two bots of one id", "bots.bots[1].id")]
    [TestCase("a bot past the last id given", "bots.bots[1].id")]
    [TestCase("two bots of one serial", "bots.bots[1].serial")]
    [TestCase("two bots of one name", "bots.bots[1].name")]
    [TestCase("a bot with no name", "bots.bots[1].name")]
    [TestCase("a name the rules fault", "bots.bots[1].name")]
    [TestCase("a name with a space no command would keep", "bots.bots[1].name")]
    [TestCase("a serial past the last given", "bots.bots[1].serial")]
    [TestCase("a bot of a kind that is no bot", "bots.bots[1].build.frame")]
    [TestCase("serials of letters that are no capitals", "bots.serials[0].letters")]
    [TestCase("serials of three letters", "bots.serials[0].letters")]
    [TestCase("serials of one pair of letters twice", "bots.serials[1].letters")]
    [TestCase("a bot named by no letters", "bots.bots[1].letters")]
    [TestCase("a bot named by letters nothing counts", "bots.bots[1].serial")]
    [TestCase("a bot on another purpose's program", "bots.bots[1].program")]
    [TestCase("a bot with no tool keeping a program", "bots.bots[1].program")]
    [TestCase("a bot on a program there is not", "bots.bots[1].program")]
    [TestCase("a miner keeping no program", "bots.bots[1].program")]
    public void ARosterNoPlayCouldLeave_IsReportedByPath(string edit, string path)
    {
        var catalog = Shipped.Catalog;
        var engine = Launched(home: 1);
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(catalog, engine.State))!;
        var state = tree["state"]!;
        var hangarAt = engine.State.Vessel.Storages.ToList().FindIndex(s => s.Id == DefaultVessel.Hangar);
        var stock = state["vessel"]!["storages"]![hangarAt]!["stock"]!.AsArray();
        var bots = state["bots"]!["bots"]!.AsArray();
        var serials = state["bots"]!["serials"]!.AsArray();
        var mission = state["missions"]!["missions"]![0]!;
        System.Text.Json.Nodes.JsonArray Ids(params long[] ids) => new(ids.Select(i => (System.Text.Json.Nodes.JsonNode)i).ToArray());

        switch (edit)
        {
            case "a bot whose hangar holds none": stock.Single()!["amount"] = 0; break;
            case "a whole bot nobody is named for": stock.Single()!["amount"] = 2_000; break;
            case "a bot in a hangar and on a mission": bots[1]!["mission"] = 1; break;
            case "a bot in no place": bots[1]!.AsObject().Remove("hangar"); break;
            case "a bot in a storage that is no hangar": bots[1]!["hangar"] = DefaultVessel.DockAHold.Value; break;
            case "a bot on a mission that does not name it": mission["bots"] = Ids(2); break;
            case "a bot on a mission that is over": mission["phase"] = "Delivered"; break;
            case "a bot on no mission there is": bots[0]!["mission"] = 9; break;
            case "a mission naming a bot at home": mission["bots"] = Ids(2); break;
            case "a mission naming a bot there is not": mission["bots"] = Ids(9); break;
            case "a mission naming one bot twice": mission["bots"] = Ids(1, 1); break;
            case "a mission naming nobody": mission["bots"] = Ids(); break;
            case "a mission naming a bot of a kind it did not take":
                bots[0]!["build"]!["frame"] = DefaultVessel.Surveyor.Value;
                bots[0]!.AsObject().Remove("program");
                break;
            case "a count of serials below nothing": serials[0]!["last"] = -5; break;
            case "a count of ids below nothing": state["bots"]!["nextBotId"] = -5; break;
            case "two bots of one id": bots[1]!["id"] = 1; break;
            case "a bot past the last id given": bots[1]!["id"] = 3; break;
            case "two bots of one serial": bots[1]!["serial"] = 1; break;
            case "two bots of one name": bots[1]!["name"] = "hm-k8"; break;
            case "a bot with no name": bots[1]!["name"] = ""; break;
            case "a name the rules fault": bots[1]!["name"] = "Kitty!"; break;
            case "a name with a space no command would keep": bots[1]!["name"] = "Kitty "; break;
            case "a serial past the last given": bots[1]!["serial"] = 3; break;
            case "a bot of a kind that is no bot": bots[1]!["build"]!["frame"] = DefaultVessel.MatterMix.Value; break;
            case "serials of letters that are no capitals": serials[0]!["letters"] = "hm"; break;
            case "serials of three letters": serials[0]!["letters"] = "HMX"; break;
            case "a bot named by no letters": bots[1]!["letters"] = ""; break;
            case "a bot named by letters nothing counts": bots[1]!["letters"] = "SM"; break;
            case "a bot with no tool keeping a program": bots[1]!["build"]!["sockets"]![0]!.AsObject().Remove("fitting"); break;
            case "serials of one pair of letters twice": serials.Add(System.Text.Json.Nodes.JsonNode.Parse(serials[0]!.ToJsonString())); break;
            case "a bot on another purpose's program": bots[1]!["program"] = FullLoad.Value; break;
            case "a bot on a program there is not": bots[1]!["program"] = "user:9"; break;
            case "a miner keeping no program": bots[1]!.AsObject().Remove("program"); break;
            default: throw new ArgumentOutOfRangeException(nameof(edit), edit, null);
        }

        var result = WorldSave.Read(tree.ToJsonString(), catalog, Scenarios);

        Assert.That(result.Succeeded, Is.False, edit);
        Assert.That(result.Errors.Select(e => e.Path), Has.Member(path.Replace("[hangar]", $"[{hangarAt}]")), string.Join("\n", result.Errors));
    }

    /// <summary>
    /// A name is the bot's own from the day it is given, so a letter changed in content renames nobody and refuses no save:
    /// the bots aboard keep their letters, and the next one is named by the new ones, counted from 1.
    /// </summary>
    [Test]
    public void ASave_LoadsAfterALetterChangesInContent_AndItsBotsKeepTheirNames()
    {
        var retuned = Shipped.Catalog with
        {
            Items = Shipped.Catalog.Items
                .Select(i => i.Id == DefaultVessel.Hauler ? i with { Frame = i.Frame! with { Letter = 'R' } } : i).ToList(),
            Purposes = Shipped.Catalog.Purposes.Select(p => p.Id == new PurposeId("mining") ? p with { Letter = 'X' } : p).ToList(),
        };

        var result = WorldSave.Read(WorldSave.Write(Shipped.Catalog, Launched(home: 1).State), retuned, Scenarios);

        Assert.That(result.Errors, Is.Empty);
        var engine = new SimulationEngine(retuned, result.State!);
        Roster.Put(engine.State, retuned, DefaultVessel.Hangar, DefaultVessel.Hauler, 1);
        Assert.That(engine.State.Bots.Bots.Select(b => (b.Letters, b.Serial, b.Name)),
            Is.EqualTo(new[] { ("HM", 1L, "HM-K8"), ("HM", 2L, "HM-B3"), ("RX", 1L, "RX-K8") }));
        Roster.AssertHolds(engine);
    }

    /// <summary>
    /// A bot fitted with another tool since it was named loads under the name and the letters it has: the letters are kept
    /// because its build no longer says them.
    /// </summary>
    [Test]
    public void ABotFittedForOtherWorkSinceItWasNamed_KeepsItsLetters()
    {
        var catalog = Shipped.Catalog;
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(catalog, Launched(home: 1).State))!;
        var saved = tree["state"]!["bots"]!["bots"]![1]!;
        saved["build"]!["sockets"]![0]!["fitting"] = "high_res_evidence_camera";
        saved.AsObject().Remove("program");

        var result = WorldSave.Read(tree.ToJsonString(), catalog, Scenarios);

        Assert.That(result.Errors, Is.Empty);
        var bot = result.State!.Bots.Bots[1];
        Assert.That((bot.Letters, bot.Serial, bot.Name), Is.EqualTo(("HM", 2L, "HM-B3")));
        Assert.That(new SimulationEngine(catalog, result.State).Snapshot.Bots[1].Purpose, Is.EqualTo(new PurposeId("evidence")));
    }

    /// <summary>A trip's program is the one of the bot in the same bay, so it is for what that bot's tool was as it left.</summary>
    [Test]
    public void AMissionsProgram_ForOtherWorkThanItsBots_IsReportedAsDrift() =>
        AssertMissionDrift(m => m["crew"]![0]!["for"] = "evidence", "missions.missions[0].crew[0].for", "evidence");

    /// <summary>
    /// A build is held to the rule a player's is, at the part that breaks it, on the roster and on a mission alike: a lost
    /// fitting would fly a lighter bot than the one that was built, and a build too few one bot fewer than the trip has.
    /// </summary>
    [TestCase("a fitting the catalog lost", "sockets[0].fitting", "gone_laser")]
    [TestCase("a fitting in a socket of another kind", "sockets[1].fitting", "does not go in a thruster socket")]
    [TestCase("a socket the frame lacks", "sockets", "The sockets listed are not")]
    [TestCase("a socket missing", "sockets", "The sockets listed are not")]
    [TestCase("a socket out of its order", "sockets", "The sockets listed are not")]
    [TestCase("a build over its volume", "", "of space")]
    public void ABuildNoPlayCouldLeave_IsReportedByPath(string edit, string path, string says)
    {
        // A frame no larger than its fittings is content's to say, so the volume case shrinks the Hauler and leaves the save.
        var catalog = Shipped.Catalog;
        var loaded = edit != "a build over its volume" ? catalog : catalog with
        {
            Items = catalog.Items.Select(i => i.Id == DefaultVessel.Hauler ? i with { Frame = i.Frame! with { Volume = 1_000 } } : i).ToList(),
        };
        foreach (var (name, build) in new (string, Func<System.Text.Json.Nodes.JsonNode, System.Text.Json.Nodes.JsonNode>)[]
        {
            ("bots.bots[1].build", state => state["bots"]!["bots"]![1]!["build"]!),
            ("missions.missions[0].builds[0]", state => state["missions"]!["missions"]![0]!["builds"]![0]!),
        })
        {
            var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(catalog, Launched(home: 1).State))!;
            var sockets = build(tree["state"]!)["sockets"]!.AsArray();
            switch (edit)
            {
                case "a fitting the catalog lost": sockets[0]!["fitting"] = "gone_laser"; break;
                case "a fitting in a socket of another kind": sockets[1]!["fitting"] = sockets[0]!["fitting"]!.GetValue<string>(); break;
                case "a socket the frame lacks": sockets[0]!["socket"] = "tail"; break;
                case "a socket missing": sockets.RemoveAt(sockets.Count - 1); break;
                case "a socket out of its order":
                    var first = sockets[0]!;
                    sockets.RemoveAt(0);
                    sockets.Add(first);
                    break;
                case "a build over its volume": break;
                default: throw new ArgumentOutOfRangeException(nameof(edit), edit, null);
            }

            var result = WorldSave.Read(tree.ToJsonString(), loaded, Scenarios);

            Assert.That(result.Succeeded, Is.False, $"{edit} at {name}");
            var at = path.Length == 0 ? name : $"{name}.{path}";
            var said = result.Errors.Where(e => e.Path == at).ToList();
            Assert.That(said, Has.Count.EqualTo(1), $"{edit} at {name}:\n{string.Join("\n", result.Errors)}");
            Assert.That(said[0].Message, Does.Contain(says));
            if (loaded == catalog)
            {
                Assert.That(result.Errors, Has.Count.EqualTo(1), $"one thing is wrong:\n{string.Join("\n", result.Errors)}");
            }
        }
    }

    [Test]
    public void AMissionWithFewerBuildsThanBots_IsReportedAsDrift() =>
        AssertMissionDrift(m => m["builds"] = new System.Text.Json.Nodes.JsonArray(), "missions.missions[0].builds", "0 builds for a crew of 1");

    /// <summary>A bot keeps its frame for good, so a build on another frame was never the bot's that the mission names.</summary>
    [Test]
    public void AMissionsBuild_OnAnotherFrameThanItsBots_IsReportedAsDrift() =>
        AssertMissionDrift(
            m => m["builds"]![0]!["frame"] = DefaultVessel.Surveyor.Value, "missions.missions[0].builds[0].frame", DefaultVessel.Surveyor.Value);

    [Test]
    public void AMissionNamingASiteTheCatalogLost_IsReportedAsDrift()
    {
        AssertMissionDrift(m => m["target"] = "gone_site", "missions.missions[0].target", "gone_site");
    }

    [Test]
    public void AMissionNamingAPadOrStorageTheVesselLacks_IsReportedAsDrift()
    {
        AssertMissionDrift(m => m["dock"] = "gone_pad", "missions.missions[0].dock", "gone_pad");
        AssertMissionDrift(m => m["destination"] = "gone_hold", "missions.missions[0].destination", "gone_hold");
    }

    [Test]
    public void AMissionCarryingAnItemTheCatalogLost_IsReportedAsDrift()
    {
        AssertMissionDrift(m => m["manifest"]![0]!["item"] = "gone_bot", "missions.missions[0].manifest[0].item", "gone_bot");
    }

    private static void AssertMissionDrift(
        Action<System.Text.Json.Nodes.JsonNode> rewrite, string path, string lost)
    {
        var catalog = Shipped.Catalog;
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(catalog, Launched().State))!;
        rewrite(tree["state"]!["missions"]!["missions"]![0]!);

        var result = WorldSave.Read(tree.ToJsonString(), catalog, Scenarios);

        Assert.That(result.Succeeded, Is.False, "a mission was loaded naming something that is gone");
        Assert.That(
            result.Errors.Any(e => e.Path == path && e.Message.Contains(lost, StringComparison.Ordinal)),
            Is.True,
            string.Join("\n", result.Errors.Select(e => e.ToString())));
    }

    [Test]
    public void DeterminismSurvivesASave_WhichIsWhatCatchesAFieldLivingOnlyInTheEngine()
    {
        // Some ticks, a save, a load, five hundred more — against the same ticks straight through. Any
        // value the engine kept to itself rather than putting in the world diverges here, and the
        // divergence is a behaviour change rather than a cosmetic one.
        //
        // Two orders are under way across the save, so rooms are mid-batch, hauls are aboard and a
        // changeover may be counting down when it is taken: the room programs' own state rides along.
        var catalog = Shipped.Catalog;

        static SimulationEngine Ordered()
        {
            var engine = Shipped.StockedEngine();
            foreach (var request in new[]
                     {
                         new OrderRequest(new ItemAmount(DefaultVessel.Component, 160_000)),
                         new OrderRequest(new ItemAmount(DefaultVessel.Module, 20_000)),
                     })
            {
                var placed = engine.Execute(new PlaceOrder(engine.PlanOrder(request)));
                Assert.That(placed.Accepted, (placed as CommandRefused)?.Reason);
            }

            return engine;
        }

        // Saved on the first tick from the fiftieth on that finds a room mid-batch, so the fixture does
        // not lean on how long the orders take.
        var interrupted = Ordered();
        var start = interrupted.State.Clock.Tick;
        interrupted.Advance(50);
        while (interrupted.State.Clock.Tick - start < 500 && interrupted.State.Vessel.Facilities.All(f => f.Batch is null))
        {
            interrupted.Advance(1);
        }

        Assert.That(interrupted.State.Vessel.Facilities.Any(f => f.Batch is not null), "fixture: no room is mid-batch at the save");
        var ran = interrupted.State.Clock.Tick - start;
        var resumed = new SimulationEngine(catalog, Load(WorldSave.Write(catalog, interrupted.State), catalog));
        resumed.Advance(500);

        var straight = Ordered();
        straight.Advance(ran + 500);

        Assert.That(Describe(resumed.Snapshot), Is.EqualTo(Describe(straight.Snapshot)));
        Assert.That(
            WorldSave.Write(catalog, resumed.State),
            Is.EqualTo(WorldSave.Write(catalog, straight.State)),
            "the two worlds differ somewhere the snapshot does not show");
    }

    [Test]
    public void FiveHundredTicks_ASave_AndFiveHundredMore_EqualAThousand()
    {
        // The save contract as the kernel's notes word it, to the tick: advance 500, save, load, advance
        // 500 more, against 1,000 in one go, byte for byte. The test above saves wherever a room is first
        // mid-batch; this one saves at the round number whatever the rooms are doing, with two orders still
        // under way on the stocked vessel at the save (five times the test above's, which both finish by
        // then), so a value the engine keeps to itself diverges here as well.
        var catalog = Shipped.Catalog;

        static SimulationEngine Ordered()
        {
            var engine = Shipped.StockedEngine();
            foreach (var request in new[]
                     {
                         new OrderRequest(new ItemAmount(DefaultVessel.Component, 800_000)),
                         new OrderRequest(new ItemAmount(DefaultVessel.Module, 100_000)),
                     })
            {
                var placed = engine.Execute(new PlaceOrder(engine.PlanOrder(request)));
                Assert.That(placed.Accepted, (placed as CommandRefused)?.Reason);
            }

            return engine;
        }

        var interrupted = Ordered();
        interrupted.Advance(500);
        Assert.That(interrupted.State.Orders.Ranked, Is.Not.Empty, "fixture: an order is still under way at the save");
        var resumed = new SimulationEngine(catalog, Load(WorldSave.Write(catalog, interrupted.State), catalog));
        resumed.Advance(500);

        var straight = Ordered();
        straight.Advance(1_000);

        Assert.That(Describe(resumed.Snapshot), Is.EqualTo(Describe(straight.Snapshot)));
        Assert.That(
            WorldSave.Write(catalog, resumed.State),
            Is.EqualTo(WorldSave.Write(catalog, straight.State)),
            "the two worlds differ somewhere the snapshot does not show");
    }

    private static readonly ProgramId FullLoad = new("full_load");

    /// <summary>
    /// Four orders, ranked third first, the second held, part delivered and bound for a slot, the
    /// fourth complete at once; Factory Alpha on Full Load with a batch of five, three lots called for and
    /// one started, 820 kg of scrap waiting, and a call haul half loaded. The batch, the scrap and
    /// the haul are written in by hand. The presses are five runs each (80 components), so the batch's
    /// lots are within what the job has left, which a load now checks (final fix wave, item 6); at one run
    /// they were not, and nothing said so.
    /// </summary>
    private static (Order First, Order Second, Order Third, TaskInstance Haul) WithOrders(SimulationEngine engine)
    {
        var press = new OrderRequest(new ItemAmount(DefaultVessel.Component, 80_000), Recipe: DefaultVessel.PressComponents);
        Order Place(OrderRequest request) => engine.PlaceOrder(engine.PlanOrder(request));

        var first = Place(press);
        var second = Place(new OrderRequest(
            new ItemAmount(new ItemId("bulkhead"), 2_000), DefaultVessel.FactoryBBuffer, DefaultVessel.FactoryB));
        var third = Place(press);
        Assert.That(Place(new OrderRequest(new ItemAmount(DefaultVessel.MatterMix, 1_000))).State, Is.EqualTo(OrderState.Complete));

        engine.RankOrder(third.Id, 0);
        second.Held = true;
        second.Delivered = 1_000;
        engine.SetRoomProgram(DefaultVessel.FactoryA, FullLoad);

        var job = first.Jobs.Single();
        var factory = engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryA);
        factory.Batch = new Batch { Job = job, Lots = 3, StartedLots = 1 };
        factory.PendingScrap = 820_000;

        var haul = new TaskInstance
        {
            Id = engine.State.Tasks.Mint(),
            Script = new TaskScript(
                new Transfer(DefaultVessel.BasicMetals, 80_000, DefaultVessel.ResourceStorage, DefaultVessel.FactoryABuffer)),
            ExecutorId = DefaultVessel.FactoryAFeed,
            EnqueuedAtTick = engine.State.Clock.Tick,
            Purpose = HaulPurpose.Call,
            ForJob = job,
            ForOrder = first.Id,
            LoadedQuantity = 40_000,
        };
        engine.State.Tasks.Add(haul);
        return (first, second, third, haul);
    }

    // A program of another kind, or none where one is run, is a room that would do nothing or run words it
    // has no answer for; the extractor's none is the one a save may leave out.
    [TestCase("reactor_a", "full_load", "program 'full_load' is for a factory")]
    [TestCase("reactor_a", null, "runs no program")]
    [TestCase("dock_a", "basic", "program 'basic' is for a factory")]
    [TestCase("extractor_01", "basic", "program 'basic' is for a factory")]
    public void AProgramOfAnotherKind_IsDrift(string facility, string? program, string message)
    {
        var engine = Shipped.ReadyEngine();
        var index = engine.State.Vessel.Facilities.FindIndex(f => f.Id.Value == facility);
        engine.State.Vessel.Facilities[index].Program = program is null ? null : new ProgramId(program);

        var result = WorldSave.Read(WorldSave.Write(Shipped.Catalog, engine.State), Shipped.Catalog, Scenarios);

        Assert.That(result.Errors.Select(e => e.Path), Is.EqualTo(new[] { $"vessel.facilities[{index}].program" }));
        Assert.That(result.Errors[0].Message, Does.Contain(message));
    }

    /// <summary>What a factory is left set up for when it built or refitted a bot, which no recipe names.</summary>
    [Test]
    public void AFactorySetUpForAFrame_SurvivesASave()
    {
        var engine = Shipped.ReadyEngine();
        var factory = engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryA);
        factory.Configured = JobRecipe.SetupOf(DefaultVessel.Hauler);

        var loaded = Load(WorldSave.Write(Shipped.Catalog, engine.State), Shipped.Catalog);

        Assert.That(loaded.Vessel.Facilities.Single(f => f.Id == factory.Id).Configured, Is.EqualTo(factory.Configured));
    }

    [TestCase("factory_a", "frame:component", "no frame 'component'")]
    [TestCase("factory_a", "frame:gone", "no frame 'gone'")]
    [TestCase("reactor_a", "frame:hauler", "which it cannot build.")]
    [TestCase("dock_a", "frame:hauler", "which it cannot build.")]
    [TestCase("factory_a", "gone", "no schematic 'gone'")]
    public void AFacilitySetUpForWhatItCannotMake_IsDrift(string facility, string setup, string message)
    {
        var engine = Shipped.ReadyEngine();
        var index = engine.State.Vessel.Facilities.FindIndex(f => f.Id.Value == facility);
        engine.State.Vessel.Facilities[index].Configured = new SchematicId(setup);

        var result = WorldSave.Read(WorldSave.Write(Shipped.Catalog, engine.State), Shipped.Catalog, Scenarios);

        Assert.That(result.Errors.Select(e => e.Path), Is.EqualTo(new[] { $"vessel.facilities[{index}].configured" }));
        Assert.That(result.Errors[0].Message, Does.Contain(message));
    }

    [Test]
    public void OrdersRanksProgramsBatchesAndHauls_SurviveASave()
    {
        var catalog = Shipped.Catalog;
        var engine = Shipped.ReadyEngine();
        engine.Advance(20);
        var (first, second, third, haul) = WithOrders(engine);

        var written = WorldSave.Write(catalog, engine.State);
        var loaded = Load(written, catalog);

        Assert.That(WorldSave.Write(catalog, loaded), Is.EqualTo(written));
        var book = loaded.Orders;
        Assert.That(book.Ranked.Select(o => o.Id), Is.EqualTo(new[] { third.Id, first.Id, second.Id }));
        Assert.That(book.All.Select(o => (o.Id.Value, o.State)), Is.EqualTo(new[]
        {
            (1L, OrderState.Active), (2L, OrderState.Active), (3L, OrderState.Active), (4L, OrderState.Complete),
        }));
        Assert.That(book.NextOrderId, Is.EqualTo(4));

        var held = book.Find(second.Id)!;
        Assert.That(
            (held.Held, held.Delivered, held.Destination, held.AssemblyTarget, held.Goal, held.PlacedAtTick),
            Is.EqualTo((true, 1_000L, (StorageId?)DefaultVessel.FactoryBBuffer, (ExecutorId?)DefaultVessel.FactoryB,
                new ItemAmount(new ItemId("bulkhead"), 2_000), 20L)));
        Assert.That(held.Jobs, Is.EqualTo(second.Jobs));
        Assert.That(book.Owning(first.Jobs.Single())!.Id, Is.EqualTo(first.Id));

        var factory = loaded.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryA);
        Assert.That((factory.Program, factory.PendingScrap), Is.EqualTo(((ProgramId?)FullLoad, 820_000L)));
        Assert.That((factory.Batch!.Job, factory.Batch.Lots, factory.Batch.StartedLots), Is.EqualTo((first.Jobs.Single(), 3, 1)));

        var reloadedHaul = loaded.Tasks.Task(haul.Id)!;
        Assert.That(
            (reloadedHaul.Purpose, reloadedHaul.ForJob, reloadedHaul.ForOrder, reloadedHaul.LoadedQuantity),
            Is.EqualTo((HaulPurpose.Call, (TaskId?)first.Jobs.Single(), (OrderId?)first.Id, 40_000L)));

        // And the world goes on as if it had never been saved.
        var resumed = new SimulationEngine(catalog, loaded);
        resumed.Advance(200);
        engine.Advance(200);
        Assert.That(WorldSave.Write(catalog, resumed.State), Is.EqualTo(WorldSave.Write(catalog, engine.State)));
    }

    [Test]
    public void AnOrderTheBookCannotBack_IsReported_NotRepaired()
    {
        // A job named by no task, a rank naming a finished order, and a batch for a job no order has.
        var catalog = Shipped.Catalog;
        var engine = Shipped.ReadyEngine();
        WithOrders(engine);
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(catalog, engine.State))!;
        tree["state"]!["orders"]!["orders"]![0]!["jobs"] = new System.Text.Json.Nodes.JsonArray(9_999L);
        tree["state"]!["orders"]!["ranked"] = new System.Text.Json.Nodes.JsonArray(3L, 4L, 2L);

        var result = WorldSave.Read(tree.ToJsonString(), catalog, Scenarios);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Select(e => e.Path),
            Is.SupersetOf(new[] { "orders.orders[0].jobs", "orders.ranked" }),
            string.Join("\n", result.Errors));
    }

    /// <summary>An order is one job in one facility; a second would be a part it does not know it waits for.</summary>
    [Test]
    public void AnOrderOfTwoJobs_IsRefused()
    {
        var engine = Shipped.ReadyEngine();
        WithOrders(engine);
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(Shipped.Catalog, engine.State))!;
        var orders = tree["state"]!["orders"]!["orders"]!;
        orders[0]!["jobs"]!.AsArray().Add(orders[2]!["jobs"]![0]!.GetValue<long>());
        orders[2]!["jobs"] = new System.Text.Json.Nodes.JsonArray();

        var result = WorldSave.Read(tree.ToJsonString(), Shipped.Catalog, Scenarios);

        Assert.That(result.Errors.Select(e => e.ToString()), Has.Some.Contains("orders.orders[0].jobs").And.Some.Contains("an order is one job"));
    }

    [TestCase("a program's task of nothing", "vessel.facilities[factory_b].programTasks[0].lots")]
    [TestCase("two program's tasks of one recipe", "vessel.facilities[factory_b].programTasks[1]")]
    [TestCase("a program's task its facility cannot make", "vessel.facilities[factory_b].programTasks[0]")]
    [TestCase("a program's task on the extractor", "vessel.facilities[extractor].programTasks[0]")]
    [TestCase("lots -1", "vessel.facilities[factory_a].batch.lots")]
    [TestCase("started -1", "vessel.facilities[factory_a].batch.startedLots")]
    [TestCase("started 4", "vessel.facilities[factory_a].batch.startedLots")]
    [TestCase("pendingScrap -1", "vessel.facilities[factory_a].pendingScrap")]
    [TestCase("scrap on a pad", "vessel.facilities[dock_a].pendingScrap")]
    [TestCase("scrap on the extractor", "vessel.facilities[extractor].pendingScrap")]
    [TestCase("goalQuantity 0", "orders.orders[0].goalQuantity")]
    [TestCase("delivered -1", "orders.orders[1].delivered")]
    [TestCase("delivered 2001", "orders.orders[1].delivered")]
    [TestCase("job queued", "orders.orders[0].jobs")]
    [TestCase("job retired", "orders.orders[0].jobs")]
    [TestCase("purpose on a job", "tasks.tasks[job].purpose")]
    [TestCase("missing without its wait", "vessel.facilities[factory_a].missing")]
    [TestCase("somebody making nothing missing", "vessel.facilities[factory_a].somebodyIsMakingIt")]
    [TestCase("somebody making nothing named", "vessel.facilities[factory_a].somebodyIsMakingIt")]
    [TestCase("missing material naming nothing", "vessel.facilities[factory_a].missing")]
    [TestCase("a task in a room's queue", "vessel.facilities[factory_a].queue")]
    [TestCase("a second standing task", "vessel.facilities[extractor].queue")]
    [TestCase("a standing order with an end", "vessel.facilities[extractor].queue")]
    [TestCase("a standing order of another recipe", "vessel.facilities[extractor].queue")]
    [TestCase("a changeover on the extractor", "vessel.facilities[extractor].switchOverRemaining")]
    [TestCase("a haul on a facility", "tasks.tasks[haul].executor")]
    [TestCase("a job on a pad", "orders.orders[2].jobs")]
    [TestCase("a job in a room of the wrong kind", "orders.orders[2].jobs")]
    [TestCase("lots beyond what is left", "vessel.facilities[factory_a].batch.lots")]
    [TestCase("a run of 3 with none in hand", "tasks.tasks[job].runLots")]
    [TestCase("a run in hand of nothing", "tasks.tasks[job].runLots")]
    public void AStateNoPlayCouldLeave_IsReportedByPath(string edit, string path)
    {
        // Each one, loaded, would be a room or an order the rules cannot reach: a program's task of nothing or named twice,
        // more runs started than called, scrap below nothing, an order for nothing or delivered past
        // its goal, a job in a queue, a job that is a haul, or a wait that names the wrong cause or
        // misses material it does not name (every room runs its program now, and a room that misses
        // material names it; the old rules' rooms read the wait off their category and named nothing). Scrap waiting on a pad or the extractor is scrap nothing steps: only a room puts
        // it down, so it would sit there for good, outside every ledger the player reads. A room reads no
        // queue, so a task in one is work no tick reaches (ruling R30); a facility that is not a room
        // holds at most its standing order, one production of its own recipe with no end, and never
        // changes over (ruling R31), so any other queue or a changeover under way is the same. A haul
        // rides a line, a job runs in a room that can run its recipe, and a batch is for no more than
        // its job has left to make (final fix wave, item 6): a haul on a facility never moves, a job on a pad
        // or in a reactor never runs a press, and material beyond that is for goods nobody ordered. A run
        // in hand of nothing would take its time and make nothing, and lots with no run in hand would be coming for ever.
        var catalog = Shipped.Catalog;
        var engine = Shipped.ReadyEngine();
        var (first, _, third, haul) = WithOrders(engine);
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(catalog, engine.State))!;
        var state = tree["state"]!;
        var facilities = state["vessel"]!["facilities"]!.AsArray();
        int At(ExecutorId id) => facilities.Select((f, i) => (f, i)).Single(p => (string)p.f!["id"]! == id.Value).i;
        var factoryAt = At(DefaultVessel.FactoryA);
        var betaAt = At(DefaultVessel.FactoryB);
        var dockAt = At(DefaultVessel.DockA);
        System.Text.Json.Nodes.JsonArray Standing(params (SchematicId Recipe, int Lots)[] all) => new(all
            .Select(t => (System.Text.Json.Nodes.JsonNode)new System.Text.Json.Nodes.JsonObject { ["recipe"] = t.Recipe.Value, ["lots"] = t.Lots })
            .ToArray());
        var extractorAt = At(DefaultVessel.Extractor01);
        var factory = facilities[factoryAt]!;
        var tasks = state["tasks"]!["tasks"]!.AsArray();
        var job = first.Jobs.Single().Value;
        var jobAt = tasks.Select((t, i) => (t, i)).Single(p => (long)p.t!["id"]! == job).i;
        var haulAt = tasks.Select((t, i) => (t, i)).Single(p => (long)p.t!["id"]! == haul.Id.Value).i;
        var thirdJob = tasks.Single(t => (long)t!["id"]! == third.Jobs.Single().Value)!;
        var extractor = facilities[extractorAt]!;
        var standing = (long)extractor["queue"]!.AsArray().Single()!;
        var standingAction = tasks.Single(t => (long)t!["id"]! == standing)!["action"]!;

        switch (edit)
        {
            case "a program's task of nothing": facilities[betaAt]!["programTasks"] = Standing((DefaultVessel.PressComponents, 0)); break;
            case "two program's tasks of one recipe":
                facilities[betaAt]!["programTasks"] = Standing((DefaultVessel.PressComponents, 1), (DefaultVessel.PressComponents, 2));
                break;
            case "a program's task its facility cannot make":
                facilities[betaAt]!["programTasks"] = Standing((DefaultVessel.SeparateBasic, 1));
                break;
            case "a program's task on the extractor":
                facilities[extractorAt]!["programTasks"] = Standing((DefaultVessel.PressComponents, 1));
                break;
            case "lots -1": factory["batch"]!["lots"] = -1; break;
            case "started -1": factory["batch"]!["startedLots"] = -1; break;
            case "started 4": factory["batch"]!["startedLots"] = 4; break;
            case "pendingScrap -1": factory["pendingScrap"] = -1; break;
            case "scrap on a pad": facilities[dockAt]!["pendingScrap"] = 820_000; break;
            case "scrap on the extractor": facilities[extractorAt]!["pendingScrap"] = 820_000; break;
            case "goalQuantity 0": state["orders"]!["orders"]![0]!["goalQuantity"] = 0; break;
            case "delivered -1": state["orders"]!["orders"]![1]!["delivered"] = -1; break;
            case "delivered 2001": state["orders"]!["orders"]![1]!["delivered"] = 2_001; break;
            case "job queued": factory["queue"]!.AsArray().Add(job); break;
            case "job retired": state["tasks"]!["retired"]!.AsArray().Add(job); break;
            case "purpose on a job": tasks[jobAt]!["purpose"] = "Call"; break;
            case "missing without its wait":
                factory["missing"] = new System.Text.Json.Nodes.JsonObject { ["item"] = "basic_metals", ["quantity"] = 1_000 };
                break;
            case "somebody making nothing missing": factory["somebodyIsMakingIt"] = true; break;
            case "somebody making nothing named":
                factory["wait"] = "MissingMaterial";
                factory["somebodyIsMakingIt"] = true;
                break;
            case "missing material naming nothing": factory["wait"] = "MissingMaterial"; break;
            case "a task in a room's queue": factory["queue"]!.AsArray().Add(standing); break;
            case "a second standing task": extractor["queue"]!.AsArray().Add(standing); break;
            case "a standing order with an end": standingAction["lots"] = 5; break;
            case "a standing order of another recipe": standingAction["schematic"] = DefaultVessel.PressComponents.Value; break;
            case "a changeover on the extractor": extractor["switchOverRemaining"] = 10; break;
            case "a haul on a facility": tasks[haulAt]!["executor"] = DefaultVessel.FactoryA.Value; break;
            case "a job on a pad": thirdJob["executor"] = DefaultVessel.DockA.Value; break;
            case "a job in a room of the wrong kind": thirdJob["executor"] = DefaultVessel.ReactorA.Value; break;
            case "lots beyond what is left": factory["batch"]!["lots"] = 1_000; break;
            case "a run of 3 with none in hand": tasks[jobAt]!["runLots"] = 3; break;
            case "a run in hand of nothing": tasks[jobAt]!["runAwaitingDeposit"] = true; break;
            default: throw new ArgumentOutOfRangeException(nameof(edit), edit, null);
        }

        var result = WorldSave.Read(tree.ToJsonString(), catalog, Scenarios);

        var expected = path
            .Replace("[factory_a]", $"[{factoryAt}]")
            .Replace("[factory_b]", $"[{betaAt}]")
            .Replace("[dock_a]", $"[{dockAt}]")
            .Replace("[extractor]", $"[{extractorAt}]")
            .Replace("[job]", $"[{jobAt}]")
            .Replace("[haul]", $"[{haulAt}]");
        Assert.That(result.Succeeded, Is.False, edit);
        Assert.That(result.Errors.Select(e => e.Path), Has.Member(expected), string.Join("\n", result.Errors));
    }

    /// <summary>
    /// What a facility's program has asked for and not begun, in the order its lines asked: another facility's next
    /// choice depends on it, and its order decides which gets material first. They stand beside a batch too.
    /// </summary>
    [Test]
    public void AFacilitysStandingTasks_SurviveASave()
    {
        var engine = Shipped.ReadyEngine();
        WithOrders(engine);
        var tasks = new[] { new ProgramTask(DefaultVessel.AssembleModules, 2), new ProgramTask(DefaultVessel.PressComponents, 1) };
        var factory = engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryA);
        factory.Standing.AddRange(tasks);
        Assert.That(factory.Batch, Is.Not.Null, "fixture");

        var loaded = Load(WorldSave.Write(Shipped.Catalog, engine.State), Shipped.Catalog);

        Assert.That(loaded.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryA).Standing, Is.EqualTo(tasks));
    }

    [Test]
    public void ScrapWaiting_UnderContentThatMarksNoScrap_IsReportedByPath()
    {
        // Content that drops its scrap item leaves a room's waiting scrap nothing to be put down as.
        // Loaded, the room's first tick would have to name an item the catalog does not have; it is
        // the save that is told, at the room, and not the tick that throws.
        var engine = Shipped.ReadyEngine();
        WithOrders(engine);
        var written = WorldSave.Write(Shipped.Catalog, engine.State);
        var noScrap = Shipped.Catalog with { Scrap = null };
        var factoryAt = engine.State.Vessel.Facilities
            .Select((f, i) => (f, i)).Single(p => p.f.Id == DefaultVessel.FactoryA).i;
        Assert.That(engine.State.Vessel.Facilities[factoryAt].PendingScrap, Is.GreaterThan(0));

        var result = WorldSave.Read(written, noScrap, Scenarios);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Select(e => e.Path),
            Has.Member($"vessel.facilities[{factoryAt}].pendingScrap"),
            string.Join("\n", result.Errors));
    }

    [Test]
    public void ASaveFromBeforeTheHeldCategory_LoadsWithNothingHeld()
    {
        // Held was appended to the utilization window after saves already existed. A save without
        // it is an older save, not a damaged one, and it loads the way a missing array always has:
        // as zeros, leaving every category it did record exactly where it was.
        var catalog = Shipped.Catalog;
        var engine = Busy();
        var written = WorldSave.Write(catalog, engine.State);

        var tree = System.Text.Json.Nodes.JsonNode.Parse(written)!;
        var stripped = 0;
        foreach (var facility in tree["state"]!["vessel"]!["facilities"]!.AsArray())
        {
            if (facility!["utilization"] is System.Text.Json.Nodes.JsonObject utilization
                && utilization.Remove("held"))
            {
                stripped++;
            }
        }

        Assert.That(stripped, Is.GreaterThan(0), "the fixture removed nothing, so it proves nothing");

        var loaded = Load(tree.ToJsonString(), catalog);
        var before = engine.State.Vessel.Facilities;
        var after = loaded.Vessel.Facilities;
        for (var i = 0; i < before.Count; i++)
        {
            Assert.That(after[i].Utilization.Held, Is.All.EqualTo(0));
            Assert.That(after[i].Utilization.Working, Is.EqualTo(before[i].Utilization.Working));
            Assert.That(after[i].Utilization.Measured, Is.EqualTo(before[i].Utilization.Measured));
        }
    }

    [Test]
    public void ContentStillReachesAnOldSave()
    {
        // The test whose absence let a capacity and three labels into the first draft of the state
        // tree. A value the catalog can answer must not be copied into a save, or rebalancing the
        // game would never reach anyone already playing it.
        var catalog = Shipped.Catalog;
        var engine = Shipped.ReadyEngine();
        engine.State.Vessel.Facilities
            .Single(f => f.Id == DefaultVessel.FactoryA).NameOverride = "Old Faithful";
        engine.Advance(50);

        var written = WorldSave.Write(catalog, engine.State);

        // The extractor is the one facility the scenario gives no name of its own, so it is the one
        // whose label can only have come from its archetype.
        var edited = catalog with
        {
            Facilities = catalog.Facilities
                .Select(f => f.Id.Value == "hydrogen_extractor"
                    ? f with { Label = "Scoop", Run = f.Run!.Value with { Ticks = 30 } }
                    : f)
                .ToList(),
            Storages = catalog.Storages
                .Select(s => s.Id.Value == "factory_buffer" ? s with { CapacityPermille = 50 } : s)
                .ToList(),
        };

        var loaded = new SimulationEngine(edited, Load(written, edited));

        var extractor = loaded.Snapshot.Executors.Single(e => e.Id == DefaultVessel.Extractor01);
        Assert.That(extractor.Label, Is.EqualTo("Scoop"), "a renamed archetype did not reach the save");

        var factoryA = loaded.Snapshot.Executors.Single(e => e.Id == DefaultVessel.FactoryA);
        Assert.That(
            factoryA.Label,
            Is.EqualTo("Old Faithful"),
            "content overwrote a name the player chose");

        var buffer = loaded.Snapshot.Storages.Single(s => s.Id == DefaultVessel.FactoryABuffer);
        var component = buffer.Items.Single(i => i.Id == DefaultVessel.Component);
        Assert.That(
            component.Capacity,
            Is.EqualTo(Shipped.Catalog.Item(DefaultVessel.Component)!.HoldCapacity * 50 / 1000),
            "a changed storage capacity did not reach the save");

        // The doubled work rate is visible as fewer ticks in a run, which is where an execution
        // number surfaces without advancing time. Read through the archetype at the point of use,
        // so it reaches a campaign that was saved before the change.
        Assert.That(extractor.RunTicksTotal, Is.LessThan(
            new SimulationEngine(catalog, Load(written, catalog)).Snapshot.Executors
                .Single(e => e.Id == DefaultVessel.Extractor01).RunTicksTotal));
    }

    [Test]
    public void EveryValueTheSnapshotShows_ComesFromTheCatalogAndTheState()
    {
        // The guard behind the other four. A value read from an engine field, a static, or a clock
        // is invisible until a load, and then it is a behaviour change on the very first tick —
        // programs evaluate against the previous tick's snapshot.
        var catalog = Shipped.Catalog;
        var engine = Busy();

        // A recorded flag, so the story half of the snapshot is compared with something in it. The
        // default vessel has no locks, and the command does not ask them.
        Assert.That(engine.Execute(new RecordStoryFlag("lawyer_request")).Accepted, Is.True);

        var direct = Describe(engine.Snapshot);
        var rebuilt = Describe(
            new SimulationEngine(catalog, Load(WorldSave.Write(catalog, engine.State), catalog)).Snapshot);

        Assert.That(rebuilt, Is.EqualTo(direct));
    }

    [Test]
    public void ANewerSave_IsRefusedRatherThanAttempted()
    {
        var catalog = Shipped.Catalog;
        var written = WorldSave.Write(catalog, Shipped.ReadyState())
            .Replace($"\"saveVersion\": {WorldSave.CurrentVersion}", "\"saveVersion\": 99");

        var result = WorldSave.Read(written, catalog, Scenarios);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.State, Is.Null);
        Assert.That(result.Errors.Single().Message, Does.Contain("newer version"));
    }

    // ---- the unfinished vessel's spaces --------------------------------------------------------

    private static readonly ItemId Bulkhead = new("bulkhead");
    private static readonly ItemId SlotUnit = new("slot_unit");
    private static readonly StorageId SmelterBuffer = new("smelter_buffer");
    private static readonly StorageId PressBuffer = new("press_buffer");
    private static readonly ExecutorId Smelter = new("smelter");
    private static readonly ExecutorId Press = new("press");
    private static readonly ExecutorId SmelterSupply = new("smelter_supply");
    private static readonly ExecutorId PressSupply = new("press_supply");
    private static readonly ExecutorId SmelterOut = new("smelter_out");
    private static readonly ExecutorId Interconnect = new("interconnect");

    private static readonly BareSlot[] BothBare =
    {
        new(Smelter, SmelterSupply, "Gutted."),
        new(Press, PressSupply, "Open to space."),
    };

    /// <summary>
    /// Two bare slots, the smelter's and the press's, priced 6 and then 10 bulkheads over a hold of
    /// 20. The smelter's supply line is slow (10 milli-units a tick, so its six bulkheads take 600
    /// ticks), its buffer already holds its construction unit, and a line back to the hold is laid
    /// when it is ready. The interconnect into the press's buffer is left unbuilt.
    /// </summary>
    private static WorldBuilder UnfinishedVessel(long[]? prices = null, BareSlot[]? slots = null) =>
        new WorldBuilder()
            .Item(Bulkhead, holdCapacity: 100_000)
            .Item(SlotUnit, holdCapacity: 40_000)
            .Storage(WorldBuilder.Hold, StorageArchetype.FullHold, new ItemAmount(Bulkhead, 20_000))
            .Storage(SmelterBuffer, StorageArchetype.FullHold, new ItemAmount(SlotUnit, 1_000))
            .Storage(PressBuffer, StorageArchetype.FullHold)
            .Producer(Smelter, FacilityType.MatterReactor, initialSchematic: null,
                storage: SmelterBuffer, builtAtStart: false, constructionUnit: SlotUnit)
            .Producer(Press, FacilityType.MatterReactor, initialSchematic: null,
                storage: PressBuffer, builtAtStart: false, constructionUnit: SlotUnit)
            .Transport(SmelterSupply, WorldBuilder.Hold, SmelterBuffer, throughputPerTick: 10)
            .Transport(PressSupply, WorldBuilder.Hold, PressBuffer, 1_000)
            .Transport(SmelterOut, SmelterBuffer, WorldBuilder.Hold, 1_000)
            .Transport(Interconnect, WorldBuilder.Hold, PressBuffer, 1_000, builtAtStart: false)
            .Unfinished(Bulkhead, prices ?? new long[] { 6_000, 10_000 }, slots ?? BothBare, Interconnect);

    /// <summary>The smelter's space started and its six bulkheads ordered down the slow line; the press's still bare.</summary>
    private static SimulationEngine Preparing(WorldBuilder builder)
    {
        var engine = builder.Engine();
        engine.PrepareSpace(Smelter);
        var placed = engine.Execute(new PlaceOrder(engine.PlanOrder(
            new OrderRequest(new ItemAmount(Bulkhead, 6_000), SmelterBuffer))));
        Assert.That(placed.Accepted, (placed as CommandRefused)?.Reason);
        return engine;
    }

    [Test]
    public void SavingMidPreparation_ContinuesIdentically()
    {
        var builder = UnfinishedVessel();
        var catalog = builder.Catalog();
        var scenarios = new[] { builder.Scenario() };

        var interrupted = Preparing(builder);
        interrupted.Advance(500);
        var smelter = interrupted.State.Vessel.Facilities.Single(f => f.Id == Smelter).Space;
        Assert.That(smelter.State, Is.EqualTo(SpaceState.Preparing), "fixture: saved mid-preparation");
        Assert.That(smelter.Fitted, Is.GreaterThan(0).And.LessThan(smelter.Price), "fixture: partly fitted");
        Assert.That(
            interrupted.State.Vessel.Facilities.Single(f => f.Id == Press).Space.State,
            Is.EqualTo(SpaceState.Bare), "fixture: one space still bare");

        var read = WorldSave.Read(WorldSave.Write(catalog, interrupted.State), catalog, scenarios);
        Assert.That(read.Errors.Select(e => e.ToString()), Is.Empty, "the save did not load");
        var resumed = new SimulationEngine(catalog, read.State!);
        resumed.Advance(500);

        var straight = Preparing(builder);
        straight.Advance(1_000);

        Assert.That(
            resumed.State.Vessel.Facilities.Single(f => f.Id == Smelter).Built,
            Is.True, "the space was readied and the waiting unit commissioned on the far side of the save");
        Assert.That(Describe(resumed.Snapshot), Is.EqualTo(Describe(straight.Snapshot)));
        Assert.That(WorldSave.Write(catalog, resumed.State), Is.EqualTo(WorldSave.Write(catalog, straight.State)));
    }

    [Test]
    public void ARetunedPrice_LoadsAndKeepsTheOldOne()
    {
        // Prices follow the opening stock's rule: an edit reaches new games, and a game in progress
        // keeps what it began with, without being called drift.
        var builder = UnfinishedVessel();
        var catalog = builder.Catalog();
        var engine = Preparing(builder);
        var retuned = UnfinishedVessel(prices: new long[] { 7_000, 11_000 }).Scenario();

        var result = WorldSave.Read(WorldSave.Write(catalog, engine.State), catalog, new[] { retuned });

        Assert.That(result.Errors.Select(e => e.ToString()), Is.Empty);
        var loaded = new SimulationEngine(catalog, result.State!);
        Assert.That(loaded.State.Vessel.Facilities.Single(f => f.Id == Smelter).Space.Price, Is.EqualTo(6_000));
        loaded.PrepareSpace(Press);
        Assert.That(
            loaded.State.Vessel.Facilities.Single(f => f.Id == Press).Space.Price,
            Is.EqualTo(10_000), "the second start takes the second saved price, not the retuned one");
    }

    [TestCase("supply line")]
    [TestCase("slot")]
    public void AChangedSupplyLineOrSlot_IsDrift(string change)
    {
        var builder = UnfinishedVessel();
        var catalog = builder.Catalog();
        // The smelter's line renamed to another that reaches its buffer, or the smelter no longer
        // bare at all: either way the saved smelter disagrees with its scenario.
        var edited = change == "supply line"
            ? new[] { new BareSlot(Smelter, SmelterOut, "Gutted."), BothBare[1] }
            : new[] { BothBare[1] };
        var scenario = UnfinishedVessel(slots: edited).Scenario();

        var result = WorldSave.Read(WorldSave.Write(catalog, Preparing(builder).State), catalog, new[] { scenario });

        Assert.That(result.Succeeded, Is.False);
        var error = result.Errors.Single();
        Assert.That(error.Path, Is.EqualTo("vessel.facilities[0].space"));
        Assert.That(error.Message, Does.Contain(Smelter.Value));
    }

    /// <summary>
    /// A space no play could have left, written into a mid-preparation save: each is reported at
    /// the space, or at the count of starts, and never loaded into a world that would then fit,
    /// commission or price it wrongly.
    /// </summary>
    [TestCase("fitted above price", "vessel.facilities[0].space")]
    [TestCase("preparing at no price", "vessel.facilities[0].space")]
    [TestCase("built and not ready", "vessel.facilities[1].space")]
    [TestCase("started below the spaces preparing", "vessel.preparation.started")]
    [TestCase("bare with a price", "vessel.facilities[1].space")]
    [TestCase("ready short of its price", "vessel.facilities[0].space")]
    [TestCase("not ready with nothing to prepare", "vessel.facilities[0].space")]
    [TestCase("started past the prices", "vessel.preparation.started")]
    public void ASpaceThatCannotBe_IsRefused(string situation, string path)
    {
        var builder = UnfinishedVessel();
        var catalog = builder.Catalog();
        var engine = Preparing(builder);
        engine.Advance(100);
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(catalog, engine.State))!;
        var vessel = tree["state"]!["vessel"]!.AsObject();
        var smelter = vessel["facilities"]![0]!.AsObject();
        var press = vessel["facilities"]![1]!.AsObject();
        Assert.That((string)smelter["id"]!, Is.EqualTo(Smelter.Value), "fixture: the smelter is first");

        switch (situation)
        {
            case "fitted above price":
                smelter["space"]!["fitted"] = 7_000;
                break;
            case "preparing at no price":
                smelter["space"]!["price"] = 0;
                smelter["space"]!["fitted"] = 0;
                break;
            case "built and not ready":
                press["built"] = true;
                break;
            case "started below the spaces preparing":
                vessel["preparation"]!["started"] = 0;
                break;
            case "bare with a price":
                press["space"]!["price"] = 10_000;
                break;
            case "ready short of its price":
                smelter["space"]!["state"] = nameof(SpaceState.Ready);
                break;
            case "not ready with nothing to prepare":
                vessel.Remove("preparation");
                break;
            default:
                vessel["preparation"]!["started"] = 3;
                break;
        }

        var result = WorldSave.Read(tree.ToJsonString(), catalog, new[] { builder.Scenario() });

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.Select(e => e.Path), Has.Member(path), string.Join("\n", result.Errors));
    }

    [TestCase("material")]
    [TestCase("linesLeftUnbuilt")]
    [TestCase("supplyLine")]
    public void APreparationNamingWhatIsGone_IsReportedAsDrift(string field)
    {
        var builder = UnfinishedVessel();
        var catalog = builder.Catalog();
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(catalog, Preparing(builder).State))!;
        var vessel = tree["state"]!["vessel"]!;
        var path = field switch
        {
            "material" => "vessel.preparation.material",
            "linesLeftUnbuilt" => "vessel.preparation.linesLeftUnbuilt",
            _ => "vessel.facilities[0].space.supplyLine",
        };
        switch (field)
        {
            case "material":
                vessel["preparation"]!["material"] = "gone_item";
                break;
            case "linesLeftUnbuilt":
                vessel["preparation"]!["linesLeftUnbuilt"] = new System.Text.Json.Nodes.JsonArray("gone_item");
                break;
            default:
                vessel["facilities"]![0]!["space"]!["supplyLine"] = "gone_item";
                break;
        }

        var result = WorldSave.Read(tree.ToJsonString(), catalog, new[] { builder.Scenario() });

        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Any(e => e.Path == path && e.Message.Contains("gone_item", StringComparison.Ordinal)),
            Is.True,
            string.Join("\n", result.Errors));
    }

    [Test]
    public void ADock_KeepsItsHangar_AcrossASave()
    {
        var catalog = Shipped.Catalog;
        var written = WorldSave.Write(catalog, Shipped.ReadyState());

        var loaded = Load(written, catalog);

        Assert.That(
            loaded.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Hangar,
            Is.EqualTo(DefaultVessel.Hangar));
        Assert.That(
            loaded.Vessel.Facilities.Where(f => f.Id != DefaultVessel.DockA && f.Id != DefaultVessel.DockB)
                .Select(f => f.Hangar),
            Is.All.Null, "only a dock has a hangar");
        Assert.That(WorldSave.Write(catalog, loaded), Is.EqualTo(written));
    }

    [Test]
    public void AVersion6Save_IsRefused_WithAMessageThatSaysWhy()
    {
        // The owner's decision: the room programs change what a room and an order are, and a version 6
        // world has plans, claims and queues no order could be made from. Nothing upgrades it.
        var catalog = Shipped.Catalog;
        Assert.That(WorldSave.CurrentVersion, Is.EqualTo(21));
        var written = WorldSave.Write(catalog, Busy().State)
            .Replace($"\"saveVersion\": {WorldSave.CurrentVersion}", "\"saveVersion\": 6");

        var result = WorldSave.Read(written, catalog, Scenarios);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.State, Is.Null);
        var refusal = result.Errors.Single();
        Assert.That(refusal.Path, Is.EqualTo("saveVersion"));
        Assert.That(
            refusal.Message,
            Is.EqualTo("This save is version 6. This build plays by new production rules and reads version 21 only."));
    }

    /// <summary>
    /// An older save is refused for its version before anything else in it is read: a version 11 world whose program says
    /// <c>"rule": "job"</c> carries a field no type has now, and was once refused with the serializer's words about it
    /// rather than the version (final review, Minor 1).
    /// </summary>
    [Test]
    public void AnOlderSave_WithAFieldNoLongerKnown_IsRefusedForItsVersion()
    {
        var catalog = Shipped.Catalog;
        var written = WorldSave.Write(catalog, Shipped.ReadyState())
            .Replace($"\"saveVersion\": {WorldSave.CurrentVersion}", "\"saveVersion\": 11")
            .Replace("\"savedAtTick\"", "\"rule\": \"job\",\n  \"savedAtTick\"");

        var result = WorldSave.Read(written, catalog, Scenarios);

        Assert.That(result.Errors.Select(e => (e.Path, e.Message)), Is.EqualTo(new[]
        {
            ("saveVersion", "This save is version 11. This build plays by new production rules and reads version 21 only."),
        }));
    }

    /// <summary>
    /// A version 16 bot is a kind and no more, so what it is fitted with could only be made up. It says <c>kind</c> where this
    /// version says <c>build</c>, and is refused for its version and not for that word.
    /// </summary>
    [Test]
    public void ASaveOfVersion16_IsRefused()
    {
        var catalog = Shipped.Catalog;
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(catalog, Launched().State))!;
        tree["saveVersion"] = 16;
        var bot = tree["state"]!["bots"]!["bots"]![0]!.AsObject();
        bot.Remove("build");
        bot["kind"] = DefaultVessel.Hauler.Value;
        tree["state"]!["missions"]!["missions"]![0]!.AsObject().Remove("builds");

        var result = WorldSave.Read(tree.ToJsonString(), catalog, Scenarios);

        Assert.That(result.State, Is.Null);
        Assert.That(result.Errors.Select(e => (e.Path, e.Message)), Is.EqualTo(new[]
        {
            ("saveVersion", "This save is version 16. This build plays by new production rules and reads version 21 only."),
        }));
    }

    /// <summary>
    /// A version 12 trip was flown among eight fixed rocks and names no seed, so there is no field to resume it on. It says
    /// <c>rngStream</c> where this version says <c>fieldSeed</c>, and is refused for its version and not for that word.
    /// </summary>
    [Test]
    public void AVersion12Save_IsRefused()
    {
        var catalog = Shipped.Catalog;
        var written = System.Text.RegularExpressions.Regex.Replace(
            WorldSave.Write(catalog, Launched().State).Replace($"\"saveVersion\": {WorldSave.CurrentVersion}", "\"saveVersion\": 12"),
            "\"fieldSeed\": \\d+", "\"rngStream\": 0");
        Assert.That(written, Does.Contain("\"saveVersion\": 12").And.Contain("\"rngStream\": 0"), "fixture");

        var result = WorldSave.Read(written, catalog, Scenarios);

        Assert.That(result.State, Is.Null);
        Assert.That(result.Errors.Select(e => (e.Path, e.Message)), Is.EqualTo(new[]
        {
            ("saveVersion", "This save is version 12. This build plays by new production rules and reads version 21 only."),
        }));
    }

    [TestCase(1)]
    [TestCase(4)]
    [TestCase(5)]
    [TestCase(9)]
    [TestCase(10)]
    [TestCase(11)]
    [TestCase(13)]
    [TestCase(14)]
    [TestCase(15)]
    [TestCase(16)]
    [TestCase(17)]
    [TestCase(18)]
    [TestCase(19)]
    [TestCase(20)]
    public void AnyOlderSave_IsRefused_InTheSameWords(int version)
    {
        var catalog = Shipped.Catalog;
        var written = WorldSave.Write(catalog, Shipped.ReadyState())
            .Replace($"\"saveVersion\": {WorldSave.CurrentVersion}", $"\"saveVersion\": {version}");

        var result = WorldSave.Read(written, catalog, Scenarios);

        Assert.That(
            result.Errors.Select(e => (e.Path, e.Message)),
            Is.EqualTo(new[]
            {
                ("saveVersion",
                    $"This save is version {version}. This build plays by new production rules and reads version 21 only."),
            }));
    }

    // ---- the vessel's computer (version 20) ----------------------------------------------------

    [Test]
    public void TheComputer_AndAnOpenSimulation_ComeBackFromASave()
    {
        var catalog = Shipped.Catalog;
        var state = Shipped.ReadyState();
        state.Vessel.Computer!.SimulationOpen = true;
        var written = WorldSave.Write(catalog, state);

        var loaded = Load(written, catalog);

        Assert.That(
            (loaded.Vessel.Computer!.Model, loaded.Vessel.Computer.SimulationOpen),
            Is.EqualTo((new ComputerId("central_computing_mk1"), true)));
        Assert.That(WorldSave.Write(catalog, loaded), Is.EqualTo(written));
    }

    [Test]
    public void AVesselWithNoComputer_WritesNone_AndLoads()
    {
        var world = CoreVessel.Of(1);
        var written = WorldSave.Write(world.Catalog(), world.State());

        var read = WorldSave.Read(written, world.Catalog(), new[] { world.Scenario() });

        Assert.That(written, Does.Not.Contain("\"computer\""));
        Assert.That(read.Errors, Is.Empty);
        Assert.That(read.State!.Vessel.Computer, Is.Null);
    }

    [TestCase("lost", "no computer 'lost' in the catalog loaded.")]
    [TestCase(null, "this save has no computer, and scenario 'default_vessel' has one.")]
    public void AComputerThatIsNotTheVessels_IsDrift(string? model, string says)
    {
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(Shipped.Catalog, Shipped.ReadyState()))!;
        var vessel = tree["state"]!["vessel"]!.AsObject();
        if (model is null)
        {
            vessel.Remove("computer");
        }
        else
        {
            vessel["computer"]!["model"] = model;
        }

        var result = WorldSave.Read(tree.ToJsonString(), Shipped.Catalog, Scenarios);

        Assert.That(result.Errors.Select(e => (e.Path, e.Message)), Is.EqualTo(new[] { ("vessel.computer", says) }));
    }

    [Test]
    public void AComputer_WhereTheScenarioHasNone_IsDrift()
    {
        var written = WorldSave.Write(Shipped.Catalog, Shipped.ReadyState());

        var result = WorldSave.Read(written, Shipped.Catalog, new[] { Shipped.ReadyHull with { Computing = null } });

        Assert.That(result.Errors.Select(e => (e.Path, e.Message)), Is.EqualTo(new[]
        {
            ("vessel.computer", "this save has a computer, and scenario 'default_vessel' has none."),
        }));
    }

    [TestCase("model")]
    [TestCase("simulationOpen")]
    [TestCase("powerDrawLastTick")]
    public void AComputerWithoutAField_IsRefused(string field)
    {
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(Shipped.Catalog, Shipped.ReadyState()))!;
        tree["state"]!["vessel"]!["computer"]!.AsObject().Remove(field);

        var result = WorldSave.Read(tree.ToJsonString(), Shipped.Catalog, Scenarios);

        Assert.That(result.Errors.Select(e => (e.Path, e.Message)), Is.EqualTo(new[] { ($"vessel.computer.{field}", "is required.") }));
    }

    // ---- the scan and the location it found (version 21) ---------------------------------------

    [Test]
    public void AScanUnderWay_AndALocationFound_ComeBackFromASave()
    {
        var catalog = Shipped.Catalog;
        var state = Shipped.ReadyState();
        state.Clock.Tick = 900;
        state.Vessel.Computer!.ScanDone = 43;
        state.Vessel.Computer.Found = new FoundSite(catalog.SiteToFind!.Id, 900);
        var written = WorldSave.Write(catalog, state);

        var loaded = Load(written, catalog);

        Assert.That(
            (loaded.Vessel.Computer!.ScanDone, loaded.Vessel.Computer.Found),
            Is.EqualTo(((long?)43, new FoundSite(catalog.SiteToFind.Id, 900))));
        Assert.That(WorldSave.Write(catalog, loaded), Is.EqualTo(written));
    }

    /// <summary>The state of a computer no play could have left, or that the content no longer has a place for. Each is named and none mended.</summary>
    [TestCase(-1, null, 0, "vessel.computer.scanDone", "is -1, below nothing.")]
    [TestCase(null, "ship_wreck", -1, "vessel.computer.found.foundAtTick", "is -1, before the world began.")]
    [TestCase(null, "ship_wreck", 901, "vessel.computer.found.foundAtTick", "is 901, and the save is from tick 900.")]
    [TestCase(null, "lost", 900, "vessel.computer.found.site", "no site 'lost' in the catalog loaded.")]
    [TestCase(null, "shallow_rift", 900, "vessel.computer.found.site", "'shallow_rift' is no site a scan finds.")]
    public void AScanOrALocation_NoPlayCouldLeave_IsRefusedByPath(int? done, string? site, int foundAt, string path, string says)
    {
        var state = Shipped.ReadyState();
        state.Clock.Tick = 900;
        state.Vessel.Computer!.ScanDone = done;
        state.Vessel.Computer.Found = site is null ? null : new FoundSite(new StratumId(site), foundAt);

        var result = WorldSave.Read(WorldSave.Write(Shipped.Catalog, state), Shipped.Catalog, Scenarios);

        Assert.That(result.Errors.Select(e => (e.Path, e.Message)), Is.EqualTo(new[] { (path, says) }));
    }

    /// <summary>With no site left to find, the scan's last tick would have nothing to write down.</summary>
    [Test]
    public void AScanUnderWay_WhereNoSiteHasToBeFoundAnyMore_IsDrift()
    {
        var state = Shipped.ReadyState();
        state.Vessel.Computer!.ScanDone = 43;
        var catalog = Shipped.Catalog with { Strata = Shipped.Catalog.Strata.Select(s => s with { Scan = null }).ToList() };

        var result = WorldSave.Read(WorldSave.Write(Shipped.Catalog, state), catalog, Scenarios);

        Assert.That(
            result.Errors.Select(e => (e.Path, e.Message)),
            Is.EqualTo(new[] { ("vessel.computer.scanDone", "is 43, and the catalog loaded has no site to scan for.") }));
    }

    [Test]
    public void ADockWhoseHangarNamesNoStorage_IsReportedAsDrift()
    {
        var catalog = Shipped.Catalog;
        var written = WorldSave.Write(catalog, Shipped.ReadyState());
        var index = Shipped.ReadyState().Vessel.Facilities.ToList().FindIndex(f => f.Id == DefaultVessel.DockA);
        var tree = System.Text.Json.Nodes.JsonNode.Parse(written)!;
        tree["state"]!["vessel"]!["facilities"]![index]!.AsObject()["hangar"] = "no_such_hangar";

        var result = WorldSave.Read(tree.ToJsonString(), catalog, Scenarios);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.Select(e => e.Path), Has.Member($"vessel.facilities[{index}].hangar"));
    }

    [Test]
    public void ADockWhoseHangarIsNotItsScenarios_OrIsMissing_IsReportedAsDrift_NamingTheDock()
    {
        // A dock that loaded with no hangar would be refused every launch with nothing said, so the
        // load says it instead. Another real storage is drift as much as a missing one.
        var catalog = Shipped.Catalog;
        var written = WorldSave.Write(catalog, Shipped.ReadyState());
        var index = Shipped.ReadyState().Vessel.Facilities.ToList().FindIndex(f => f.Id == DefaultVessel.DockA);

        foreach (var hangar in new string?[] { null, DefaultVessel.DockBHold.Value })
        {
            var tree = System.Text.Json.Nodes.JsonNode.Parse(written)!;
            tree["state"]!["vessel"]!["facilities"]![index]!.AsObject()["hangar"] = hangar;

            var result = WorldSave.Read(tree.ToJsonString(), catalog, Scenarios);

            Assert.That(result.Succeeded, Is.False, $"hangar {hangar ?? "(missing)"}");
            var error = result.Errors.Single();
            Assert.That(error.Path, Is.EqualTo($"vessel.facilities[{index}].hangar"));
            Assert.That(error.Message, Does.Contain(DefaultVessel.DockA.Value));
        }
    }

    [Test]
    public void StoryFlagsAndLocks_SurviveASave_ByteForByte()
    {
        // Campaign honours story locks, so the flag recorded at tick 100 is the one that opens its
        // archive. Five hundred ticks, a save, a load, five hundred more, against a
        // straight thousand: a flag or a lock the save dropped would differ here.
        var catalog = Shipped.Catalog;
        var locked = Shipped.Scenarios.Single(s => s.Id == "campaign");
        Assert.That(locked.StoryLocks, Is.True, "the fixture needs a scenario with locks");
        var scenarios = Shipped.Scenarios;

        static SimulationEngine Flagged(ContentCatalog catalog, Core.Content.Scenario scenario)
        {
            var engine = SimulationEngine.NewGame(catalog, scenario);
            engine.Advance(100);
            Assert.That(engine.Execute(new RecordStoryFlag("lawyer_request")).Accepted, Is.True);
            return engine;
        }

        var interrupted = Flagged(catalog, locked);
        interrupted.Advance(400);
        var read = WorldSave.Read(WorldSave.Write(catalog, interrupted.State), catalog, scenarios);
        Assert.That(read.Errors.Select(e => e.ToString()), Is.Empty, "the save did not load");
        Assert.That(read.State!.StoryLocks, Is.True);
        Assert.That(read.State.StoryFlags, Is.EqualTo(new[] { "lawyer_request" }));
        var resumed = new SimulationEngine(catalog, read.State);
        resumed.Advance(500);

        var straight = Flagged(catalog, locked);
        straight.Advance(900);

        Assert.That(Describe(resumed.Snapshot), Is.EqualTo(Describe(straight.Snapshot)));
        Assert.That(WorldSave.Write(catalog, resumed.State), Is.EqualTo(WorldSave.Write(catalog, straight.State)));
        Assert.That(resumed.Snapshot.StoryFlags, Is.EqualTo(new[] { "lawyer_request" }));
    }

    [Test]
    public void ASaveWhoseStoryLocksDifferFromItsScenario_IsReportedAsDrift()
    {
        // Whether a campaign's sites wait for the story is the scenario's to say. A save that
        // disagrees would open or close the archive in silence, so the load names the scenario.
        var catalog = Shipped.Catalog;
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(catalog, Shipped.ReadyState()))!;
        Assert.That(tree["state"]!["storyLocks"]!.GetValue<bool>(), Is.False);
        tree["state"]!.AsObject()["storyLocks"] = true;

        var result = WorldSave.Read(tree.ToJsonString(), catalog, Scenarios);

        Assert.That(result.Succeeded, Is.False);
        var error = result.Errors.Single();
        Assert.That(error.Path, Is.EqualTo("storyLocks"));
        Assert.That(error.Message, Does.Contain("default_vessel"));
    }

    [Test]
    public void ASaveHoldingAFlagNoSiteWaitsFor_IsReportedAsDrift()
    {
        var catalog = Shipped.Catalog;
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(catalog, Shipped.ReadyState()))!;
        tree["state"]!.AsObject()["storyFlags"] = new System.Text.Json.Nodes.JsonArray("lawyer_request", "lost_flag", "other_flag");

        var result = WorldSave.Read(tree.ToJsonString(), catalog, Scenarios);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.Select(e => e.Path), Is.All.EqualTo("storyFlags"));
        Assert.That(result.Errors.Select(e => e.Message).ToList(), Has.Count.EqualTo(2)
                .And.Some.Contains("'lost_flag'")
                .And.Some.Contains("'other_flag'")
                .And.None.Contains("lawyer_request"),
            "every flag no site waits for is listed, and the one the archive waits for is not");
    }

    [TestCase("plans")]
    [TestCase("claims")]
    public void AVersion7SaveCarryingTheOldPlansOrClaims_IsRefused_NotHalfRead(string field)
    {
        // Plans and claims went in Task 12 of the room programs plan. A save written between Task 1
        // and Task 12 carried them beside the orders; read now, their work would be dropped in silence,
        // so the file is refused at the field rather than loaded without it.
        var catalog = Shipped.Catalog;
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(catalog, Shipped.ReadyState()))!;
        tree["state"]!.AsObject()[field] = new System.Text.Json.Nodes.JsonObject();

        var result = WorldSave.Read(tree.ToJsonString(), catalog, Scenarios);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.Select(e => e.ToString()), Has.Some.Contains(field));
    }

    [Test]
    public void ContentDrift_IsReportedWithEveryMissingIdRatherThanAbsorbed()
    {
        var catalog = Shipped.Catalog;
        var written = WorldSave.Write(catalog, Shipped.ReadyState());

        var stripped = catalog with
        {
            Facilities = catalog.Facilities.Where(f => f.Id.Value != "factory").ToList(),
            Items = catalog.Items.Where(i => i.Id != DefaultVessel.MatterMix).ToList(),
        };

        var result = WorldSave.Read(written, stripped, Scenarios);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Count(e => e.Message.Contains("no facility archetype 'factory'")),
            Is.EqualTo(3),
            "three factories name it, and a load should say so once for each");
        Assert.That(result.Errors.Any(e => e.Message.Contains("no item 'matter_mix'")), Is.True);
    }

    [Test]
    public void TheScenarioIsPinnedById_AndReReadRatherThanRestored()
    {
        var catalog = Shipped.Catalog;
        var written = WorldSave.Write(catalog, Shipped.ReadyState());

        var result = WorldSave.Read(written, catalog, Array.Empty<Core.Content.Scenario>());

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.Any(e => e.Path == "scenarioId"), Is.True);
    }

    [Test]
    public void TimeFlowIsNotSaved_AndTheAutoPausePreferenceIs()
    {
        // A load resumes at 0×, which is the one state where every action is available. A save that
        // resumed at 4× would resume a vessel moving before its owner had looked at it. Auto-pause
        // is the other way round: a preference the player set, not a speed they left running.
        var catalog = Shipped.Catalog;
        var state = Shipped.ReadyState();
        state.Clock.Flow = TimeFlow.X4;
        state.Clock.AutoPauseOnCriticalAlert = true;

        var reloaded = Load(WorldSave.Write(catalog, state), catalog);

        Assert.That(reloaded.Clock.Flow, Is.EqualTo(TimeFlow.Paused));
        Assert.That(reloaded.Clock.AutoPauseOnCriticalAlert, Is.True);
    }

    [Test]
    public void TheJournalSurvivesInFull()
    {
        // Quiet opening emits little, so this fixture orders components on a stocked vessel and runs
        // until the journal has dropped events: its rooms' jobs and runs and the extractor's standing
        // runs fill it.
        var catalog = Shipped.Catalog;
        var engine = Shipped.StockedEngine();
        var placed = engine.Execute(new PlaceOrder(engine.PlanOrder(
            new OrderRequest(new ItemAmount(DefaultVessel.Component, 400_000)))));
        Assert.That(placed.Accepted, (placed as CommandRefused)?.Reason);
        for (var i = 0; i < 500 && engine.State.Journal.TotalEmitted <= JournalLedger.Capacity * 2; i++)
        {
            engine.Advance(100);
        }

        Assert.That(engine.State.Journal.TotalEmitted, Is.GreaterThan(JournalLedger.Capacity * 2), "fixture: the journal never filled");

        var reloaded = Load(WorldSave.Write(catalog, engine.State), catalog);

        Assert.That(reloaded.Journal.Events, Has.Count.EqualTo(JournalLedger.Capacity));
        Assert.That(reloaded.Journal.TotalEmitted, Is.EqualTo(engine.State.Journal.TotalEmitted));
    }

    [Test]
    public void ASetIsWrittenSorted_SoTwoSavesOfOneWorldAreByteIdentical()
    {
        var catalog = Shipped.Catalog;
        var first = Shipped.ReadyState();
        var second = Shipped.ReadyState();

        // Same members, inserted in the opposite order. A hash set has no order of its own, and
        // writing one in enumeration order would make a diff between two saves meaningless.
        foreach (var flag in new[] { "zulu", "alpha", "mike" })
        {
            first.Progress.Flags.Add(flag);
        }

        foreach (var flag in new[] { "mike", "alpha", "zulu" })
        {
            second.Progress.Flags.Add(flag);
        }

        Assert.That(WorldSave.Write(catalog, second), Is.EqualTo(WorldSave.Write(catalog, first)));
    }

    [Test]
    public void AStreamIsSavedWhereItStands_NotWhereItStarted()
    {
        // Saving the seed would replay every draw the world has already made the next time it
        // loads, which is the quietest possible way for a deterministic simulation to stop being
        // reproducible.
        var catalog = Shipped.Catalog;
        var state = Shipped.ReadyState();
        state.Random.Streams[(int)RngDomain.Mission] = 123_456;

        var reloaded = Load(WorldSave.Write(catalog, state), catalog);

        Assert.That(reloaded.Random.Streams[(int)RngDomain.Mission], Is.EqualTo(123_456));
    }

    /// <summary>
    /// Every path, with indices folded to <c>[]</c>, that a save may leave out because the state
    /// holds it as optional: absent is the value null, not a gap. Nothing else may be absent.
    /// </summary>
    private static readonly HashSet<string> OptionalFields = new(StringComparer.Ordinal)
    {
        "state.vessel.storages[].nameOverride",
        "state.vessel.preparation",
        "state.vessel.computer.scanDone",
        "state.vessel.computer.found",
        "state.vessel.facilities[].nameOverride",
        "state.vessel.facilities[].space.supplyLine",
        "state.vessel.facilities[].configured",
        "state.vessel.facilities[].switchTarget",
        "state.vessel.facilities[].current",
        "state.vessel.facilities[].blockReason",
        "state.vessel.facilities[].utilization.held",
        "state.vessel.facilities[].batch",
        "state.vessel.facilities[].missing",
        "state.vessel.transports[].nameOverride",
        "state.vessel.transports[].current",
        "state.vessel.transports[].blockReason",
        "state.vessel.reactors[].nameOverride",
        "state.vessel.reactors[].blockReason",
        "state.vessel.reactors[].utilization.held",
        "state.tasks.tasks[].lastReason",
        "state.tasks.tasks[].postponedAtTick",
        "state.tasks.tasks[].enqueuedAtTick",
        "state.tasks.tasks[].firstStartedAtTick",
        "state.tasks.tasks[].completedAtTick",
        "state.tasks.tasks[].action.lots",
        "state.tasks.tasks[].action.quantity",
        "state.tasks.tasks[].history[].reason",
        "state.tasks.tasks[].forJob",
        "state.tasks.tasks[].forOrder",
        "state.orders.orders[].destination",
        "state.orders.orders[].assemblyTarget",
        "state.bots.bots[].build.sockets[].fitting",
        "state.bots.homebound[].design.build.sockets[].fitting",
        "state.bots.homebound[].design.program",
        "state.tasks.tasks[].action.design.build.sockets[].fitting",
        "state.tasks.tasks[].action.design.program",
        "state.tasks.tasks[].action.fromBuild.sockets[].fitting",
        "state.tasks.tasks[].action.toBuild.sockets[].fitting",
        "state.missions.missions[].builds[].sockets[].fitting",
        "state.alerts.alerts[].rootCause",
        "state.alerts.alerts[].relatedSubjectId",
    };

    /// <summary>
    /// A world with something in most branches: a standing haul postponed for want of material, an
    /// expedition away with its manifest, an alert carrying its optional
    /// fields, and orders with a batch, scrap waiting and a call haul.
    /// </summary>
    private static string Populated()
    {
        var engine = SimulationEngine.NewGame(Shipped.Catalog, WithAModuleHaul(Shipped.ReadyHull));
        WithOrders(engine);
        engine.Advance(3);

        var state = engine.State;
        var mission = new Mission
        {
            Id = state.Missions.Mint(),
            Target = DefaultVessel.ShallowRift,
            Kind = MissionKind.Mining,
            Phase = MissionPhase.Outbound,
            Dock = DefaultVessel.DockA,
            DepartedAtTick = state.Clock.Tick,
            ArrivesAtTick = state.Clock.Tick + 600,
            Destination = DefaultVessel.DockAHold,
            FieldSeed = 7,
        };
        mission.Manifest.Add(new ItemAmount(DefaultVessel.Hauler, 1_000));
        state.Missions.Missions.Add(mission);
        Roster.Put(state, Shipped.Catalog, DefaultVessel.Hangar, DefaultVessel.Hauler, 1);
        var away = state.Enrol(Shipped.Catalog, new BotDesign(Shipped.BasicSet(DefaultVessel.Hauler), null), DefaultVessel.Hangar);
        away.Hangar = null;
        away.Mission = mission.Id;
        mission.Bots.Add(away.Id);
        mission.Builds.Add(away.Build);
        mission.Names.Add(away.Name);

        state.Alerts.Alerts.Add(new Alert
        {
            Id = state.Alerts.Mint(),
            Severity = AlertSeverity.Warning,
            Code = AlertCode.ExecutorBlocked,
            SubjectId = DefaultVessel.ReactorA.Value,
            RaisedAtTick = state.Clock.Tick,
            RootCause = PostponeReason.DestinationFull,
            RelatedSubjectId = DefaultVessel.ResourceStorage.Value,
        });

        state.Vessel.Computer!.ScanDone = 5;
        state.Vessel.Computer.Found = new FoundSite(Shipped.Catalog.SiteToFind!.Id, state.Clock.Tick);

        return WorldSave.Write(Shipped.Catalog, state);
    }

    /// <summary>
    /// Every field the save writes is reported by path when it is missing, except the ones the state
    /// holds as optional, which are never required. The list is found by walking a written save rather than kept
    /// by hand, so a field added to the format later is covered the day it is written, and a field
    /// read through a silent default fails here naming itself. The save loader once defaulted 94
    /// fields that way.
    /// </summary>
    [Test]
    public void EveryFieldTheSaveWrites_IsReportedWhenMissing_UnlessTheStateHoldsItAsOptional()
    {
        var (shapes, silent, refusedOptional) = RemoveEachField(Populated(), Shipped.Catalog, Scenarios);

        Assert.That(shapes, Has.Member("state.tasks.tasks[].history[].reason"), "the fixture has no postponed haul");
        Assert.That(shapes, Has.Member("state.alerts.alerts[].rootCause"), "the fixture has no alert");
        Assert.That(shapes, Has.Member("state.missions.missions[].manifest[].item"), "the fixture has no mission");
        Assert.That(shapes, Has.Member("state.missions.missions[].fieldSeed"), "the fixture has no field trip");
        Assert.That(shapes, Has.Member("state.missions.missions[].builds[].sockets[].socket"), "the fixture has no build on a mission");
        Assert.That(shapes, Has.Member("state.bots.bots[].hangar"), "the fixture has no bot at home");
        Assert.That(shapes, Has.Member("state.bots.bots[].mission"), "the fixture has no bot away");
        Assert.That(shapes, Has.Member("state.vessel.computer.scanDone"), "the fixture has no scan");
        Assert.That(shapes, Has.Member("state.vessel.computer.found.foundAtTick"), "the fixture has no location");
        Assert.That(shapes, Has.Member("state.storyLocks"), "the save does not write the story locks");
        Assert.That(shapes, Has.Member("state.storyFlags"), "the save does not write the story flags");
        Assert.That(shapes, Has.Member("state.vessel.facilities[].space.fitted"), "the save does not write a facility's space");
        Assert.That(shapes, Has.Member("state.orders.orders[].assemblyTarget"), "the fixture has no order");
        Assert.That(shapes, Has.Member("state.vessel.facilities[].batch.startedLots"), "the fixture has no batch");
        Assert.That(shapes, Has.Member("state.tasks.tasks[].forOrder"), "the fixture has no haul");

        Assert.That(silent, Is.Empty, "a missing field was not reported at its own path");
        Assert.That(refusedOptional, Is.Empty, "an optional field was required");

        // The shipped vessel has no reactors, so some optional paths are never written here. Each must still name a real save field, or a
        // typo in the list would quietly excuse nothing.
        var properties = typeof(SaveEnvelope).Assembly.GetTypes()
            .Where(t => t.Namespace == typeof(SaveEnvelope).Namespace && t.Name.EndsWith("Dto", StringComparison.Ordinal))
            .SelectMany(t => t.GetProperties())
            .Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..])
            .ToHashSet(StringComparer.Ordinal);
        Assert.That(
            OptionalFields.Select(f => f[(f.LastIndexOf('.') + 1)..]).Where(name => !properties.Contains(name)),
            Is.Empty,
            "an optional field names no save field");
    }

    [Test]
    public void EveryFieldOfASpaceUnderPreparation_IsReportedWhenMissing()
    {
        // The shipped vessel is whole, so it writes no preparation and no supply line. This walks a
        // save mid-preparation, where the preparation is written, and holds it to the same rule.
        var builder = UnfinishedVessel();
        var catalog = builder.Catalog();
        var engine = Preparing(builder);
        engine.Advance(100);

        var (shapes, silent, refusedOptional) = RemoveEachField(
            WorldSave.Write(catalog, engine.State), catalog, new[] { builder.Scenario() });

        Assert.That(shapes, Has.Member("state.vessel.preparation.linesLeftUnbuilt"), "the save does not write the preparation");
        Assert.That(shapes, Has.Member("state.vessel.facilities[].space.supplyLine"), "the save does not write a supply line");
        Assert.That(silent, Is.Empty, "a missing field was not reported at its own path");
        Assert.That(refusedOptional, Is.Empty, "an optional field was required");
    }

    /// <summary>One bot being built and one on its way to the hangar, the two places a save holds a design.</summary>
    private static SimulationEngine WithABotOnItsWay()
    {
        var engine = OrderEngine.WithFactoryBeta(new ItemAmount(DefaultVessel.BasicMetals, 5_000_000), new ItemAmount(DefaultVessel.TechnicalMaterials, 500_000));
        engine.State.Vessel.Transports.Single(line => line.Id == DefaultVessel.FactoryBHangar).Built = true;
        OrderEngine.Order(engine, OrderEngine.Design("mining", DefaultVessel.Hauler, new ProgramId("nearest_rock")), DefaultVessel.FactoryA);
        OrderEngine.Order(engine, OrderEngine.Design("evidence", DefaultVessel.Surveyor), DefaultVessel.FactoryA);
        for (var tick = 0; engine.State.Bots.Homebound.Count == 0; tick++)
        {
            Assert.That(tick, Is.LessThan(5_000), "fixture: no bot was made");
            engine.Advance(1);
        }

        Assert.That(engine.State.Tasks.All.Any(t => !t.IsFinished && t.IsJob && t.Job is Assemble), "fixture: the second is still to build");
        return engine;
    }

    [Test]
    public void EveryFieldOfADesign_IsReportedWhenMissing()
    {
        var engine = WithABotOnItsWay();

        var (shapes, silent, refusedOptional) = RemoveEachField(
            WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, Shipped.ReadyScenarios);

        Assert.That(shapes, Has.Member("state.tasks.tasks[].action.design.build.sockets[].socket"), "the save does not write what a factory builds");
        Assert.That(shapes, Has.Member("state.bots.homebound[].design.build.sockets[].socket"), "the save does not write who is on its way");
        Assert.That(silent, Is.Empty, "a missing field was not reported at its own path");
        Assert.That(refusedOptional, Is.Empty, "an optional field was required");
    }

    /// <summary>
    /// What a bot being built and one on its way are held to (bot equipment spec, Decision 13). A build of either is held to
    /// the rule a player's is, and a unit nobody is owed would stop the first tick that found it in the hangar, while a
    /// design with no unit would name the next bot made for somebody else.
    /// </summary>
    [TestCase("a task's fitting the catalog lost", "tasks.tasks[*].action.design.build.sockets[0].fitting", "gone_laser")]
    [TestCase("a design's fitting the catalog lost", "bots.homebound[0].design.build.sockets[0].fitting", "gone_laser")]
    [TestCase("neither a design nor a bot", "bots.homebound[0]", "exactly one of them")]
    [TestCase("both a design and a bot", "bots.homebound[0]", "exactly one of them")]
    [TestCase("a bot no factory has", "bots.homebound[0].bot", "which no factory has")]
    [TestCase("a storage that is no hangar", "bots.homebound[0].hangar", "which is no pad's hangar")]
    [TestCase("a design for another frame", "bots.homebound[0].frame", "and its design is for 'hauler'")]
    [TestCase("a unit nobody is owed", "bots.homebound", "names 0 'hauler' on the way, and 1000 milli-units")]
    [TestCase("a design with no unit", "bots.homebound", "names 2 'hauler' on the way, and 1000 milli-units")]
    [TestCase("an order for more than its bot", "orders.orders[*].goalItem", "builds one 'hauler'")]
    [TestCase("an order for a bot nobody builds", "orders.orders[*].jobs", "build no bot")]
    public void ABotOnItsWayNoPlayCouldLeave_IsReportedByPath(string edit, string path, string says)
    {
        var engine = WithABotOnItsWay();
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(engine.Catalog, engine.State))!;
        var state = tree["state"]!;
        var homebound = state["bots"]!["homebound"]!.AsArray();
        var building = state["tasks"]!["tasks"]!.AsArray().First(t => t!["action"]!["design"]?["build"]!["frame"]!.GetValue<string>() == "surveyor")!;
        var orders = state["orders"]!["orders"]!.AsArray();
        switch (edit)
        {
            case "a task's fitting the catalog lost": building["action"]!["design"]!["build"]!["sockets"]![0]!["fitting"] = "gone_laser"; break;
            case "a design's fitting the catalog lost": homebound[0]!["design"]!["build"]!["sockets"]![0]!["fitting"] = "gone_laser"; break;
            case "neither a design nor a bot": homebound[0]!.AsObject().Remove("design"); break;
            case "both a design and a bot": homebound[0]!["bot"] = 1; break;
            case "a bot no factory has": homebound[0]!.AsObject().Remove("design"); homebound[0]!["bot"] = 1; break;
            case "a storage that is no hangar": homebound[0]!["hangar"] = DefaultVessel.ResourceStorage.Value; break;
            case "a design for another frame": homebound[0]!["frame"] = DefaultVessel.Surveyor.Value; break;
            case "a unit nobody is owed": homebound.Clear(); break;
            case "a design with no unit": homebound.Add(homebound[0]!.DeepClone()); break;
            case "an order for more than its bot": orders.First(o => o!["goalItem"]!.GetValue<string>() == "hauler")!["goalQuantity"] = 2_000; break;
            case "an order for a bot nobody builds":
                orders.First(o => o!["goalItem"]!.GetValue<string>() == "surveyor")!["jobs"]!.AsArray().Clear();
                state["tasks"]!["tasks"]!.AsArray().Remove(building);
                break;
            default: throw new ArgumentOutOfRangeException(nameof(edit), edit, null);
        }

        var result = WorldSave.Read(tree.ToJsonString(), engine.Catalog, Shipped.ReadyScenarios);

        Assert.That(result.Succeeded, Is.False, edit);
        var at = new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(path).Replace("\\*", "\\d+") + "$");
        Assert.That(result.Errors.Where(e => at.IsMatch(e.Path)).Select(e => e.Message), Has.Some.Contains(says), string.Join("\n", result.Errors));
    }

    /// <summary>
    /// Three miners: bot 1's refit loaded by Factory Alpha and bot 2's waiting behind it, bot 3 with none; or, once
    /// <paramref name="done"/>, bot 1 refitted and on its way home, and bot 2's loaded or about to be.
    /// </summary>
    private static SimulationEngine WithARefitUnderWay(bool done)
    {
        var engine = OrderEngine.WithFactoryBeta(new ItemAmount(DefaultVessel.BasicMetals, 5_000_000), new ItemAmount(DefaultVessel.TechnicalMaterials, 500_000));
        Roster.Put(engine.State, engine.Catalog, DefaultVessel.Hangar, DefaultVessel.Hauler, 3);
        var to = Shipped.BasicSet(DefaultVessel.Hauler).With("power", new FittingId("power_core_mk2"));
        foreach (var bot in new long[] { 1, 2 })
        {
            var placed = engine.Execute(new PlaceOrder(engine.PlanOrder(BotOrder.Refit(engine.Snapshot, new BotId(bot), to))));
            Assert.That(placed, Is.TypeOf<CommandAccepted>(), (placed as CommandRefused)?.Reason);
        }

        for (var tick = 0; done ? engine.State.Bots.Homebound.Count == 0 : engine.State.Bots.Bots[0].Factory is null; tick++)
        {
            Assert.That(tick, Is.LessThan(5_000), "fixture: the refit never got so far");
            engine.Advance(1);
        }

        Assert.That(engine.State.Tasks.All.Where(t => t.IsJob && t.Job is Refit).Select(t => t.ExecutorId), Is.All.EqualTo(DefaultVessel.FactoryA), "fixture");
        return engine;
    }

    [Test]
    public void EveryFieldOfARefit_IsReportedWhenMissing([Values] bool done)
    {
        var engine = WithARefitUnderWay(done);

        var (shapes, silent, refusedOptional) = RemoveEachField(
            WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, Shipped.ReadyScenarios);

        Assert.That(shapes, Has.Member("state.tasks.tasks[].action.fromBuild.sockets[].socket"), "the save does not write what the bot had");
        Assert.That(shapes, Has.Member("state.tasks.tasks[].action.toBuild.sockets[].socket"), "the save does not write what it is to have");
        Assert.That(shapes, Has.Member("state.tasks.tasks[].action.bot"), "the save does not write whose refit it is");
        Assert.That(shapes, Has.Member("state.bots.bots[].factory"), "the save does not write where the bot is");
        Assert.That(shapes.Contains("state.bots.homebound[].bot"), Is.EqualTo(done), "a bot of the roster is on its way home once its refit is done");
        Assert.That(silent, Is.Empty, "a missing field was not reported at its own path");
        Assert.That(refusedOptional, Is.Empty, "an optional field was required");
    }

    /// <summary>
    /// What a refit under way is held to (bot equipment spec, Decision 13). The bot, its place, the job and the unit are four
    /// records of one visit, and any two that disagree lose the bot, or fit somebody else with what it was sent for.
    /// </summary>
    [TestCase("a bot at a factory with no refit", "bots.bots[2].factory", "no refit of bot 3 is under way")]
    [TestCase("a bot at another factory than its refit's", "bots.bots[0].factory", "no refit of bot 1 is under way")]
    [TestCase("a bot at a factory the vessel lacks", "bots.bots[0].factory", "which the vessel does not have")]
    [TestCase("a bot in the hangar and at the factory", "bots.bots[0]", "exactly one of them")]
    [TestCase("a refit under way whose bot is in the hangar", "tasks.tasks[*].action.bot", "which is not at 'factory_a'")]
    [TestCase("a refit waiting for a bot that has left", "tasks.tasks[*].action.bot", "which is not in a hangar")]
    [TestCase("a refit naming no bot", "tasks.tasks[*].action.bot", "names bot 9, which is not on the roster")]
    [TestCase("a bot with two refits", "tasks.tasks[*].action.bot", "names bot 1, which has another refit to come")]
    [TestCase("a refit from another build", "tasks.tasks[*].action.fromBuild", "is not what bot 1 is fitted with")]
    [TestCase("a refit to another frame", "tasks.tasks[*].action.toBuild.frame", "and the bot is a 'hauler'")]
    [TestCase("a refit to a fitting the catalog lost", "tasks.tasks[*].action.toBuild.sockets[0].fitting", "gone_laser")]
    [TestCase("a refit from a fitting the catalog lost", "tasks.tasks[*].action.fromBuild.sockets[0].fitting", "gone_laser")]
    [TestCase("a refit in a reactor", "orders.orders[*].jobs", "which is no room that can")]
    [TestCase("a refit no line can bring its bot to", "orders.orders[*].jobs", "which no built line joins to the hangar both ways")]
    [TestCase("an order for more than its bot", "orders.orders[*].goalItem", "refits one 'hauler'")]
    [TestCase("a bot on its way home that is still being worked on", "bots.homebound[0].bot", "which no factory has done with")]
    [TestCase("a unit too many", "bots.homebound", "names 1 'hauler' on the way, and 2000 milli-units")]
    public void ARefitNoPlayCouldLeave_IsReportedByPath(string edit, string path, string says) =>
        AssertRefitDrift(done: false, path, says, state =>
        {
            var bots = state["bots"]!["bots"]!.AsArray();
            var refits = state["tasks"]!["tasks"]!.AsArray().Where(t => t!["action"]!["toBuild"] is not null).ToList();
            var (first, second) = (refits[0]!["action"]!, refits[1]!["action"]!);
            var hangar = state["vessel"]!["storages"]!.AsArray().Single(s => s!["id"]!.GetValue<string>() == "hangar")!;
            switch (edit)
            {
                case "a bot at a factory with no refit": Send(bots[2]!); break;
                case "a bot at another factory than its refit's": bots[0]!["factory"] = "factory_b"; break;
                case "a bot at a factory the vessel lacks": bots[0]!["factory"] = "factory_z"; break;
                case "a bot in the hangar and at the factory": bots[0]!["hangar"] = "hangar"; break;
                case "a refit under way whose bot is in the hangar": bots[0]!.AsObject().Remove("factory"); bots[0]!["hangar"] = "hangar"; break;
                case "a refit waiting for a bot that has left": Send(bots[1]!); break;
                case "a refit naming no bot": second["bot"] = 9; break;
                case "a bot with two refits": second["bot"] = 1; break;
                case "a refit from another build": first["fromBuild"]!["sockets"]![0]!.AsObject().Remove("fitting"); break;
                case "a refit to another frame": first["toBuild"]!["frame"] = "surveyor"; break;
                case "a refit to a fitting the catalog lost": first["toBuild"]!["sockets"]![0]!["fitting"] = "gone_laser"; break;
                case "a refit from a fitting the catalog lost": first["fromBuild"]!["sockets"]![0]!["fitting"] = "gone_laser"; break;
                case "a refit in a reactor": refits[1]!["executor"] = "reactor_a"; break;
                case "a refit no line can bring its bot to": refits[1]!["executor"] = "factory_b"; break;
                case "an order for more than its bot": state["orders"]!["orders"]![0]!["goalQuantity"] = 2_000; break;
                case "a bot on its way home that is still being worked on":
                    state["bots"]!["homebound"]!.AsArray().Add(System.Text.Json.Nodes.JsonNode.Parse("{ \"hangar\": \"hangar\", \"frame\": \"hauler\", \"bot\": 1 }"));
                    break;
                case "a unit too many":
                    var buffer = state["vessel"]!["storages"]!.AsArray().Single(s => s!["id"]!.GetValue<string>() == "factory_b_buffer")!;
                    buffer["stock"]!.AsArray().Add(System.Text.Json.Nodes.JsonNode.Parse("{ \"item\": \"hauler\", \"amount\": 1000 }"));
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(edit), edit, null);
            }

            static void Send(System.Text.Json.Nodes.JsonNode bot)
            {
                bot.AsObject().Remove("hangar");
                bot["factory"] = "factory_a";
            }
        });

    /// <summary>The same for a bot refitted and on its way home, whose unit is owed to it by name.</summary>
    [TestCase("a bot owed twice", "bots.homebound[1].bot", "which no factory has done with")]
    [TestCase("a bot at home", "bots.homebound[0].bot", "which no factory has done with")]
    [TestCase("a bot there is not", "bots.homebound[0].bot", "which no factory has done with")]
    [TestCase("a bot of another frame", "bots.homebound[0].frame", "and bot 1 is a 'hauler'")]
    [TestCase("a bot nobody is bringing home", "bots.bots[0].factory", "no refit of bot 1 is under way")]
    public void ARefittedBotOnItsWayNoPlayCouldLeave_IsReportedByPath(string edit, string path, string says) =>
        AssertRefitDrift(done: true, path, says, state =>
        {
            var homebound = state["bots"]!["homebound"]!.AsArray();
            switch (edit)
            {
                case "a bot owed twice": homebound.Add(homebound[0]!.DeepClone()); break;
                case "a bot at home": homebound[0]!["bot"] = 3; break;
                case "a bot there is not": homebound[0]!["bot"] = 9; break;
                case "a bot of another frame": homebound[0]!["frame"] = "surveyor"; break;
                case "a bot nobody is bringing home": homebound.Clear(); break;
                default: throw new ArgumentOutOfRangeException(nameof(edit), edit, null);
            }
        });

    /// <summary>
    /// Nothing holds a refit whose bot has left, and loaded it would be a factory with a job no room may go on with and a bot in
    /// it. Before the run is done and after it alike, since the order is the player's to hold only once the bot is home.
    /// </summary>
    [Test]
    public void ASaveHoldingARefitWhoseBotHasLeft_IsDrift([Values] bool done) =>
        AssertRefitDrift(done, "orders.orders[0].held", "holds a refit whose bot 1 has left the hangar",
            state => state["orders"]!["orders"]![0]!["held"] = true);

    private static void AssertRefitDrift(bool done, string path, string says, Action<System.Text.Json.Nodes.JsonNode> edit)
    {
        var engine = WithARefitUnderWay(done);
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(engine.Catalog, engine.State))!;
        Assert.That(WorldSave.Read(tree.ToJsonString(), engine.Catalog, Shipped.ReadyScenarios).Errors, Is.Empty, "fixture: it loads as it is");
        edit(tree["state"]!);

        var result = WorldSave.Read(tree.ToJsonString(), engine.Catalog, Shipped.ReadyScenarios);

        Assert.That(result.Succeeded, Is.False);
        var at = new System.Text.RegularExpressions.Regex("^" + System.Text.RegularExpressions.Regex.Escape(path).Replace("\\*", "\\d+") + "$");
        Assert.That(result.Errors.Where(e => at.IsMatch(e.Path)).Select(e => e.Message), Has.Some.Contains(says), string.Join("\n", result.Errors));
    }

    /// <summary>
    /// A factory sends every bot home to one hangar, so a unit owed to another never lands where its entry says, and the tick
    /// it lands on finds a bot nobody is owed. The two hangars' sums taken together agree and would let it in.
    /// </summary>
    [Test]
    public void ABotOwedToAHangarNoFactorySendsTo_IsReportedAsDrift()
    {
        var other = new StorageId("other_hangar");
        var builder = BotRosterTests.Vessel(home: 0, made: (FieldVessel.Miner, 1_000))
            .Storage(new StorageId("other_pad_hold"))
            .Storage(other)
            .Producer(new ExecutorId("other_pad"), FacilityType.MissionDock, null, storage: new StorageId("other_pad_hold"), craftHold: 1_000, hangar: other);
        var engine = builder.Engine();
        var owed = engine.State.Bots.Homebound.Single();
        SaveLoadResult Load() => WorldSave.Read(WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, new[] { builder.Scenario() });
        Assert.That(Load().Errors, Is.Empty, "fixture");

        engine.State.Bots.Homebound[0] = owed with { Hangar = other };

        var error = Load().Errors.Single();
        Assert.That((error.Path, error.Message), Is.EqualTo(("bots.homebound[0].hangar", $"names '{other}', and a factory sends its bots to '{FieldVessel.Hangar}'.")));
    }

    /// <summary>
    /// A factory fetches a refit's bot from the one hangar it sends bots home to, so a bot waiting in another would never be
    /// loaded, and could not be launched meanwhile.
    /// </summary>
    [Test]
    public void ARefitWaitingForABotInAnotherHangar_IsReportedAsDrift()
    {
        var (works, other) = (new StorageId("works"), new StorageId("other_hangar"));
        var builder = FieldVessel.Builder(bots: 1_000)
            .Storage(works)
            .Producer(new ExecutorId("factory"), FacilityType.Factory, null, storage: works)
            .Transport(new ExecutorId("feed"), WorldBuilder.Hold, works, 1_000)
            .Transport(new ExecutorId("out"), works, FieldVessel.Hangar, 1_000)
            .Transport(new ExecutorId("in"), FieldVessel.Hangar, works, 1_000)
            .Storage(new StorageId("other_pad_hold"))
            .Storage(other)
            .Producer(new ExecutorId("other_pad"), FacilityType.MissionDock, null, storage: new StorageId("other_pad_hold"), craftHold: 1_000, hangar: other);
        var engine = builder.Engine();
        var bot = engine.State.Bots.Bots.Single();
        var placed = engine.Execute(new PlaceOrder(engine.PlanOrder(BotOrder.Refit(engine.Snapshot, bot.Id, bot.Build.With("tool", null)))));
        Assert.That(placed, Is.TypeOf<CommandAccepted>(), (placed as CommandRefused)?.Reason);
        SaveLoadResult Load() => WorldSave.Read(WorldSave.Write(engine.Catalog, engine.State), engine.Catalog, new[] { builder.Scenario() });
        Assert.That(Load().Errors, Is.Empty, "fixture");

        var (from, to) = (engine.State.Vessel.Storages.Single(s => s.Id == FieldVessel.Hangar).Stock, engine.State.Vessel.Storages.Single(s => s.Id == other).Stock);
        to.AddRange(from);
        from.Clear();
        bot.Hangar = other;

        var error = Load().Errors.Single();
        Assert.That((error.Path, error.Message), Is.EqualTo(("tasks.tasks[0].action.bot",
            $"is loaded by no factory and names bot {bot.Id}, which is in '{other}', and a factory takes its bots from '{FieldVessel.Hangar}'.")));
    }

    /// <summary>A bot away is never refitted, so a trip under way that left with other parts than its bot has is one no play flew.</summary>
    [Test]
    public void AMissionUnderWay_WhoseBuildIsNotItsBots_IsReportedAsDrift() =>
        AssertMissionDrift(
            m => m["builds"]![0]!["sockets"]![2]!.AsObject().Remove("fitting"), "missions.missions[0].builds[0]", "is not what bot 1 is fitted with");

    /// <summary>
    /// Removes each field a written save holds, one field shape at a time (the first facility's
    /// <c>built</c> stands for every facility's), and loads what is left. Answers every shape
    /// walked, the required fields that went unreported at their own path, and the optional ones
    /// whose absence was refused at their own path.
    /// </summary>
    private static (HashSet<string> Shapes, List<string> Silent, List<string> RefusedOptional) RemoveEachField(
        string save, ContentCatalog catalog, IReadOnlyList<Core.Content.Scenario> scenarios)
    {
        var written = System.Text.Json.Nodes.JsonNode.Parse(save)!;
        var fields = new List<(string Path, string Shape)>();
        var shapes = new HashSet<string>(StringComparer.Ordinal);
        Walk(written, string.Empty, string.Empty);

        var silent = new List<string>();
        var refusedOptional = new List<string>();
        foreach (var (path, shape) in fields)
        {
            var copy = System.Text.Json.Nodes.JsonNode.Parse(written.ToJsonString())!;
            Remove(copy, path);
            var result = WorldSave.Read(copy.ToJsonString(), catalog, scenarios);

            var relative = path.StartsWith("state.", StringComparison.Ordinal) ? path["state.".Length..] : path;

            // An optional field is never required. Its absence may still be refused for what it
            // means: a produce task without its run count is a standing order, and the claims
            // check rightly says the plan then holds more than that task needs.
            if (OptionalFields.Contains(shape))
            {
                if (result.Errors.Any(e => e.Path == relative))
                {
                    refusedOptional.Add($"{path}: {string.Join("; ", result.Errors)}");
                }

                continue;
            }

            if (!result.Errors.Any(e => relative == e.Path
                || relative.StartsWith(e.Path + ".", StringComparison.Ordinal)
                || relative.StartsWith(e.Path + "[", StringComparison.Ordinal)))
            {
                silent.Add(result.Succeeded
                    ? $"{path}: loaded without it"
                    : $"{path}: reported elsewhere ({string.Join("; ", result.Errors)})");
            }
        }

        return (shapes, silent, refusedOptional);

        void Walk(System.Text.Json.Nodes.JsonNode? node, string path, string shape)
        {
            switch (node)
            {
                case System.Text.Json.Nodes.JsonObject body:
                    foreach (var (name, child) in body)
                    {
                        var at = path.Length == 0 ? name : $"{path}.{name}";
                        var folded = shape.Length == 0 ? name : $"{shape}.{name}";
                        if (shapes.Add(folded))
                        {
                            fields.Add((at, folded));
                        }

                        // An event's data is a dictionary: its keys are values, not fields.
                        if (folded != "state.journal.events[].data")
                        {
                            Walk(child, at, folded);
                        }
                    }

                    break;

                case System.Text.Json.Nodes.JsonArray items:
                    for (var i = 0; i < items.Count; i++)
                    {
                        Walk(items[i], $"{path}[{i}]", $"{shape}[]");
                    }

                    break;
            }
        }

        static void Remove(System.Text.Json.Nodes.JsonNode root, string path)
        {
            var cut = path.LastIndexOf('.');
            var parent = cut < 0 ? root : Find(root, path[..cut]);
            parent!.AsObject().Remove(cut < 0 ? path : path[(cut + 1)..]);
        }

        static System.Text.Json.Nodes.JsonNode? Find(System.Text.Json.Nodes.JsonNode root, string path)
        {
            var node = root;
            foreach (var part in path.Split('.'))
            {
                var bracket = part.IndexOf('[');
                node = node![bracket < 0 ? part : part[..bracket]];
                for (var rest = bracket < 0 ? string.Empty : part[bracket..]; rest.Length > 0;)
                {
                    var close = rest.IndexOf(']');
                    node = node![int.Parse(rest[1..close])];
                    rest = rest[(close + 1)..];
                }
            }

            return node;
        }
    }

    [TestCase("Bogus")]
    [TestCase("42")]
    [TestCase("RunningTask, NoTasksQueued")]
    [TestCase("runningtask")]
    public void AnEnumThatNamesNoMember_IsReportedAtItsPath_NotThrown(string status)
    {
        // Enum.Parse threw out of the loader on an unknown name, and took "42" or a comma-joined
        // list without complaint, handing back a value no member has. A save is read by name or
        // not at all, and a bad name is one more collected error.
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(Shipped.Catalog, Busy().State))!;
        tree["state"]!["vessel"]!["facilities"]![0]!["status"] = status;

        var result = WorldSave.Read(tree.ToJsonString(), Shipped.Catalog, Scenarios);

        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Select(e => e.Path),
            Has.Member("vessel.facilities[0].status"),
            string.Join("\n", result.Errors));
    }

    [Test]
    public void AUtilizationBucketArrayOfTheWrongLength_IsReported_NotLeftToThrowOnALaterTick()
    {
        // The window indexes every category by one head. A short array loads, and then throws on
        // the tick the head reaches its end, long after the load said yes.
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(Shipped.Catalog, Busy().State))!;
        tree["state"]!["vessel"]!["facilities"]![0]!["utilization"]!["idle"] = new System.Text.Json.Nodes.JsonArray(0, 0);

        var result = WorldSave.Read(tree.ToJsonString(), Shipped.Catalog, Scenarios);

        Assert.That(
            result.Errors.Select(e => e.Path),
            Has.Member("vessel.facilities[0].utilization.idle"),
            string.Join("\n", result.Errors));
    }

    [TestCase(-1)]
    [TestCase(60)]
    public void AUtilizationHeadOutsideItsBuckets_IsReported(int head)
    {
        // The head is the bucket the next tick lands in, so one outside the array throws on the
        // first tick after the load.
        var tree = System.Text.Json.Nodes.JsonNode.Parse(WorldSave.Write(Shipped.Catalog, Busy().State))!;
        var utilization = tree["state"]!["vessel"]!["facilities"]![0]!["utilization"]!;
        Assert.That(utilization["working"]!.AsArray(), Has.Count.EqualTo(60), "fixture: a default window");
        utilization["head"] = head;

        var result = WorldSave.Read(tree.ToJsonString(), Shipped.Catalog, Scenarios);

        Assert.That(
            result.Errors.Select(e => e.Path),
            Has.Member("vessel.facilities[0].utilization.head"),
            string.Join("\n", result.Errors));
    }

    /// <summary>
    /// A save holding an item where the catalog no longer accepts it is drift, listed at every
    /// reference and never moved or dropped (<c>WorldSave.CheckAcceptance</c>). Written while the
    /// drone was an ordinary item: one in the hold, one aboard the line home, and the transfers that
    /// sent them; then read under a catalog that makes it a bot, which the hold refuses. The two are owed to a hangar, so who
    /// they are is not in question. Before the
    /// workpiece tier went (room programs spec, Decision 8) this was a blank made a workpiece.
    /// </summary>
    [Test]
    public void ASaveHoldingAnItemWhereItIsNoLongerAccepted_IsReportedAsDrift_EveryReference()
    {
        var drone = new ItemId("drone");
        var buffer = new StorageId("factory_buffer");
        var factory = new ExecutorId("factory");
        var home = new ExecutorId("factory_return");
        var hangar = new StorageId("hangar");
        var builder = new WorldBuilder()
            .Item(WorldBuilder.Ore)
            .Item(drone)
            .Storage(WorldBuilder.Hold, StorageArchetype.FullHold, new ItemAmount(drone, 1_000))
            .Storage(buffer, StorageArchetype.FullHold, new ItemAmount(drone, 2_000))
            .Storage(hangar)
            .Producer(new ExecutorId("pad"), FacilityType.MissionDock, null, hangar: hangar)
            // Not a room, so nothing sends the drones home but the two hauls the scenario authors.
            .Producer(factory, FacilityType.Factory, null, storage: buffer, commandable: false)
            .Transport(home, buffer, WorldBuilder.Hold, throughputPerTick: 1_000, lengthTicks: 5)
            .Transfer(drone, 1_000, buffer, WorldBuilder.Hold, home)
            .Transfer(drone, 1_000, buffer, WorldBuilder.Hold, home);
        var engine = builder.Engine();
        engine.Advance(1);
        Assert.That(engine.State.Vessel.Transports.Single(l => l.Id == home).CargoQuantity, Is.EqualTo(1_000),
            "fixture: the second is aboard the line home");
        var catalog = engine.Catalog with
        {
            Items = engine.Catalog.Items
                .Select(i => i.Id == drone ? i with { Bot = true, Unit = ItemUnit.Count, Frame = WorldBuilder.Frame('D') } : i).ToList(),
        };
        engine.State.Bots.Homebound.AddRange(Enumerable.Repeat(
            new Homebound(hangar, drone, new BotDesign(BotBuilds.Empty(catalog, drone), null), null), 3));
        var written = WorldSave.Write(engine.Catalog, engine.State);

        var result = WorldSave.Read(written, catalog, new[] { builder.Scenario() });

        var report = string.Join("\n", result.Errors.Select(e => e.ToString()));
        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.Count(e => e.Path.StartsWith("vessel.storages")), Is.EqualTo(1), "the drone in the hold: " + report);
        Assert.That(result.Errors.Count(e => e.Path.StartsWith("vessel.transports")), Is.EqualTo(1), "the drone aboard: " + report);
        Assert.That(result.Errors.Count(e => e.Path.StartsWith("tasks.tasks")), Is.EqualTo(2), "both transfers to the hold: " + report);
        Assert.That(result.Errors.All(e => e.Message.Contains("does not accept 'drone'")), Is.True, report);
    }
}
