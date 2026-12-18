using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The vessel's first order, end to end on the content the game ships. Every other planner and
/// commissioning test builds its own world, which is exactly how the shipped vessel came to hold a
/// construction schematic nobody had unlocked and a construction unit that filled a facility buffer
/// to the millilitre — both invisible to a world a builder made.
/// </summary>
public class LaunchPadTests
{
    /// <summary>
    /// A bound on the ticks an order to build one slot may take on a quiet vessel, so a stall fails
    /// rather than hangs. It is not a measurement of how long the order takes.
    /// </summary>
    private const int LongEnough = 2_000;

    private static OrderRequest LaunchPad(SimulationEngine engine) =>
        ConstructionOrder.For(
            engine.Catalog.Facility(engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Archetype)!,
            DefaultVessel.DockA, DefaultVessel.DockAHold)!.Request;

    private static OrderId Place(SimulationEngine engine, OrderRequest request)
    {
        var result = engine.Execute(new PlaceOrder(engine.PlanOrder(request)));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return ((CommandAccepted)result).Order!.Value;
    }

    [Test]
    public void TheShippedVessel_CanPlanItsFirstLaunchPad()
    {
        var engine = Shipped.Engine();

        var plan = engine.PlanOrder(LaunchPad(engine));

        // Before assemble_dock_unit was unlocked this could not be planned at all: the headline order
        // could not be composed.
        Assert.That(plan.Refusal, Is.Null);
        Assert.That(plan.Shortages, Is.Empty, "the first order should not be missing anything");
        Assert.That(
            plan.Jobs.Select(j => (j.Schematic, j.Runs, j.Room)).ToList(),
            Is.EqualTo(new[] { (DefaultVessel.AssembleDockUnit, 1, DefaultVessel.FactoryA) }),
            "one factory run, because the unit's only input is Basic Metals");
    }

    /// <summary>
    /// A whole unit is 1,000 milli-units and a factory buffer is 40 permille of a hold, so the
    /// item's hold capacity is what decides how much of a buffer one unit is. This pins it at just under
    /// half (2,400 room), which leaves the factory making a unit room for its 10,000 kg of metal beside it.
    /// </summary>
    [Test]
    public void AWholeConstructionUnit_IsJustUnderHalfAFactoryBuffer()
    {
        var engine = Shipped.Engine();

        Assert.That(
            engine.Room(DefaultVessel.FactoryABuffer, DefaultVessel.MissionDockConstructionUnit),
            Is.EqualTo(2_400));
    }

    /// <summary>
    /// Every slot the vessel ships unbuilt, read off the state rather than listed, so a slot added
    /// in content is covered without anyone remembering to add it here. The vessel is stocked,
    /// because the opening's 6,200 kg pay for a pad and no more.
    /// <para>
    /// Factory Beta is why the line is asserted as well: two lines feed its buffer from the hold, and
    /// the planner once handed its unit to the Technical Materials feed rather than the factory feed
    /// beside it. A unit now reaches its slot as the order's delivery, which goes on the fastest built
    /// line from the hold, first declared of equals; so the delivery's line is asserted to be the fastest
    /// into the slot's buffer, found by rule from the state and the catalog, and at least one slot must
    /// offer a slower one, or the check proves nothing. Commissioning alone never caught it: the slow
    /// line still built the slot.
    /// </para>
    /// </summary>
    [Test]
    public void EveryShippedUnbuiltSlot_CommissionsFromAQuietVessel_OnTheFastestLineIn()
    {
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

            var plan = engine.PlanOrder(order.Request);
            Assert.That((plan.Refusal, plan.Shortages.Count, plan.Jobs.Count), Is.EqualTo(((string?)null, 0, 1)), $"'{slot}'");
            Place(engine, order.Request);

            ExecutorId? line = null;
            for (var i = 0; i < LongEnough && !facility.Built; i++)
            {
                engine.Advance(1);
                line ??= engine.State.Tasks.All
                    .FirstOrDefault(t => t.Purpose == HaulPurpose.Delivery && t.Transfer.To == facility.LocalStorage)
                    ?.ExecutorId;
            }

            Assert.That(facility.Built, Is.True, $"'{slot}' did not commission");
            Assert.That(line, Is.Not.Null, $"'{slot}': the unit was never delivered");
            var candidates = engine.State.Vessel.Transports
                .Where(t => t.Built && t.From == engine.State.Vessel.Hold && t.To == facility.LocalStorage)
                .Select(t => (t.Id, Rate: engine.Catalog.Transport(t.Archetype)!.ThroughputPerTick * t.ThroughputPermille))
                .ToList();
            var fastest = candidates.Max(c => c.Rate);
            Assert.That(candidates.Single(c => c.Id == line).Rate, Is.EqualTo(fastest),
                $"'{slot}': the unit rides a slower line than the fastest into its buffer");
            slowerLineOffered |= candidates.Any(c => c.Rate < fastest);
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
        var dock = engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA);
        Assert.That(dock.Built, Is.False, "the pad is authored unbuilt");

        var order = Place(engine, LaunchPad(engine));
        for (var i = 0; i < LongEnough && engine.State.Orders.Find(order)!.State == OrderState.Active; i++)
        {
            engine.Advance(1);
        }

        Assert.That(dock.Built, Is.True, "the order ran to commissioning without stalling on a full buffer");
        Assert.That(engine.State.Orders.Find(order)!.State, Is.EqualTo(OrderState.Complete),
            "the unit's delivery landing finishes the order");
        Assert.That(
            engine.State.Journal.Events.Any(e =>
                e.Code == EventCode.FacilityBuilt && e.Subject == DefaultVessel.DockA.Value),
            Is.True);
    }
}
