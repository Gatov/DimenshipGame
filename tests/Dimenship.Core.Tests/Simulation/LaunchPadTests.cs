using Dimenship.Core.Planning;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The vessel's first plan, end to end on the content the game ships. Every other planner and
/// commissioning test builds its own world, which is exactly how the shipped vessel came to hold a
/// construction schematic nobody had unlocked and a construction unit that filled a facility buffer
/// to the millilitre — both invisible to a world a builder made.
/// </summary>
public class LaunchPadTests
{
    /// <summary>Long enough for the whole plan with the slowest leg at 50 a tick, and no longer.</summary>
    private const int LongEnough = 300;

    /// <summary>The ticks a construction unit's Basic Metals take down a 50 kg-a-tick feed.</summary>
    private static long MetalFeedTicks(SchematicId unit) =>
        Shipped.Catalog.Schematics.Get(unit).Inputs.Single(i => i.Item == DefaultVessel.BasicMetals).Quantity / 50_000;

    private static ProductionPlan PlanLaunchPad(SimulationEngine engine) =>
        ProductionPlanner.Plan(
            new ItemAmount(DefaultVessel.MissionDockConstructionUnit, 1_000), engine,
            destination: DefaultVessel.DockAHold);

    [Test]
    public void TheShippedVessel_CanPlanItsFirstLaunchPad()
    {
        var engine = Shipped.Engine();

        var plan = PlanLaunchPad(engine);

        // Before assemble_dock_unit was unlocked this came back as one LockedSchematic entry with
        // no runs and no transfers: the headline plan could not be composed at all.
        Assert.That(plan.Unplannable, Is.Empty, "the first plan should not be missing anything");
        Assert.That(
            plan.Runs().Select(r => r.Schematic).ToList(),
            Is.EqualTo(new[] { DefaultVessel.AssembleDockUnit }),
            "one factory run, because the unit's only input is Basic Metals");
        Assert.That(plan.Runs().Single().Executor, Is.EqualTo(DefaultVessel.FactoryA));
        Assert.That(plan.Transfers(), Is.Not.Empty);

        // Destination appends one final transfer, hold to the pad's own hold, for the goal amount.
        var delivery = plan.Transfers().Single(t => t.To == DefaultVessel.DockAHold);
        Assert.That(delivery.Item, Is.EqualTo(DefaultVessel.MissionDockConstructionUnit));
        Assert.That(delivery.Quantity, Is.EqualTo(1_000));
        Assert.That(delivery.Executor, Is.EqualTo(DefaultVessel.DockASupply));
    }

    /// <summary>
    /// A whole unit is 1,000 milli-units and a facility buffer is 50 permille of a hold, so the
    /// item's hold capacity is what decides how much of a buffer one unit is. This pins it at a third,
    /// which leaves the factory making a unit room for its 10,000 kg of metal beside it.
    /// </summary>
    [Test]
    public void AWholeConstructionUnit_IsAThirdOfAFacilityBuffer()
    {
        var engine = Shipped.Engine();

        Assert.That(
            engine.Room(DefaultVessel.FactoryABuffer, DefaultVessel.MissionDockConstructionUnit),
            Is.EqualTo(3_000));
    }

    /// <summary>
    /// A facility's buffer holds back one run's output at the schematic it is set up for, and
    /// transport subtracts that reservation. When a whole unit filled the buffer, the reservation
    /// was the whole buffer: the factory making the unit reported zero room for every item,
    /// including the Basic Metals its next run needs, and <c>Configured</c> never clears — so the
    /// factory could not be fed, could not be re-tasked, and stayed that way.
    /// </summary>
    [Test]
    public void AFactoryConfiguredForTheDockUnit_StillHasRoomForItsOwnInputs()
    {
        var engine = Shipped.Engine();
        engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.FactoryA).Configured =
            DefaultVessel.AssembleDockUnit;

        Assert.That(
            engine.RoomForDelivery(DefaultVessel.FactoryABuffer, DefaultVessel.BasicMetals),
            Is.GreaterThanOrEqualTo(6_000_000),
            "the reservation must leave room for the inputs of the run it is reserving for: a pad's 6,000 kg");
    }

    /// <summary>
    /// Every slot the vessel ships unbuilt, read off the state rather than listed, so a slot added
    /// in content is covered without anyone remembering to add it here.
    /// <para>
    /// All four construction schematics are the same one-run recipe of Basic Metals, and every
    /// slot's local storage has a hold-star line at least as fast as a factory feed, so each Build
    /// plan should estimate what the first Launch Pad's does, once the metal's own feed is taken off:
    /// a unit's kilograms over the feed's 50 a tick, which is what differs between a 6,000 kg pad and a
    /// 10,000 kg factory. The vessel is stocked, because the opening's 6,200 kg pay for a pad and no
    /// more.
    /// </para>
    /// <para>
    /// Factory Beta is why the line is asserted as well: two lines feed its buffer from the hold, and
    /// the planner used to hand its unit to the Technical Materials feed rather than the factory feed
    /// beside it, 145 ticks against 23 when they carried 7 and 50 milli-units a tick. Since the kilogram
    /// economy they carry 1,000 and 50,000, and a unit is 1,000 milli-units, so it crosses either in
    /// one tick and the estimates no longer tell them apart. So the unit's last leg is asserted to run
    /// on the fastest built line from its source into the slot's buffer, found by rule from the
    /// state and the catalog, and at least one slot must offer a slower one, or the check proves
    /// nothing. Commissioning alone never caught it: the slow line still built the slot inside
    /// <see cref="LongEnough"/>.
    /// </para>
    /// </summary>
    [Test]
    public void EveryShippedUnbuiltSlot_CommissionsFromAQuietVessel_AsFastAsTheFirstLaunchPad()
    {
        var launchPadEstimate = PlanLaunchPad(Shipped.StockedEngine()).EstimatedTicks - MetalFeedTicks(DefaultVessel.AssembleDockUnit);
        var slots = Shipped.State().Vessel.Facilities.Where(f => !f.Built).Select(f => f.Id).ToList();

        Assert.That(slots, Has.Count.EqualTo(5), "the thin opening build ships five slots unbuilt");
        var slowerLineOffered = false;

        foreach (var slot in slots)
        {
            var engine = Shipped.StockedEngine();
            var facility = engine.State.Vessel.Facilities.Single(f => f.Id == slot);

            // The order the inspector's BUILD and the build composer both draft, so this proves the
            // shared order, not a copy of it, commissions every slot.
            var order = ConstructionOrder.For(engine.Catalog.Facility(facility.Archetype)!, slot, facility.LocalStorage);
            Assert.That(order, Is.Not.Null, $"'{slot}' ships unbuilt with nothing that commissions it");
            Assert.That(order!.Goal.Quantity, Is.EqualTo(SimulationEngine.WholeConstructionUnit), $"'{slot}'");
            Assert.That(order.Destination, Is.EqualTo(facility.LocalStorage), $"'{slot}': into its own buffer");

            var plan = ProductionPlanner.Plan(order.Goal, engine, destination: order.Destination);

            Assert.That(plan.Unplannable, Is.Empty, $"'{slot}'");
            var unit = plan.Runs().Single().Schematic;
            Assert.That(plan.EstimatedTicks - MetalFeedTicks(unit), Is.EqualTo(launchPadEstimate), $"'{slot}'");

            var leg = plan.Transfers().Single(t => t.Item == order.Goal.Item && t.To == facility.LocalStorage);
            var candidates = engine.State.Vessel.Transports
                .Where(t => t.Built && t.From == leg.From && t.To == leg.To)
                .Select(t => (t.Id, Rate: engine.Catalog.Transport(t.Archetype)!.ThroughputPerTick * t.ThroughputPermille))
                .ToList();
            var fastest = candidates.Max(c => c.Rate);
            Assert.That(candidates.Single(c => c.Id == leg.Executor).Rate, Is.EqualTo(fastest),
                $"'{slot}': the unit rides a slower line than the fastest into its buffer");
            slowerLineOffered |= candidates.Any(c => c.Rate < fastest);

            engine.Commit(plan);
            engine.Advance(LongEnough);

            Assert.That(facility.Built, Is.True, $"'{slot}' did not commission");
        }

        Assert.That(slowerLineOffered, Is.True, "fixture: no slot offers a slower line, so the line choice is untested");
    }

    [Test]
    public void AFacilityWhoseArchetypeNamesNoUnit_HasNoConstructionOrder()
    {
        var engine = Shipped.Engine();
        var extractor = engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.Extractor01);
        var archetype = engine.Catalog.Facility(extractor.Archetype)!;
        Assert.That(archetype.ConstructionUnit, Is.Null, "fixture: the extractor is never commissioned");

        Assert.That(ConstructionOrder.For(archetype, extractor.Id, extractor.LocalStorage), Is.Null);
    }

    [Test]
    public void TheFirstLaunchPad_CommissionsFromAQuietVessel()
    {
        var engine = Shipped.Engine();

        engine.Commit(PlanLaunchPad(engine));

        var dock = engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA);
        Assert.That(dock.Built, Is.False, "the pad is authored unbuilt");

        engine.Advance(LongEnough);

        Assert.That(
            dock.Built,
            Is.True,
            "the plan ran to commissioning without stalling on a full buffer");
        Assert.That(
            engine.Snapshot.RecentEvents.Any(e =>
                e.Code == EventCode.FacilityBuilt && e.Subject == DefaultVessel.DockA.Value),
            Is.True);
        Assert.That(
            engine.Snapshot.RecentEvents.Any(e => e.Code == EventCode.PlanCompleted),
            Is.True,
            "the last spawned task — the pad's own delivery — retiring finishes the plan");
    }
}
