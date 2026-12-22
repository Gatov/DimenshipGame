using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Production;

/// <summary>
/// Setup identity is the schematic (D1, Decision 1:
/// <c>2026-09-24-setup-identity-and-interruption-boundary-design.md</c>). A changeover is due
/// exactly when the next run's schematic differs from the one the room is set up for — not when the
/// order changes, and not when only the output item stays the same.
/// </summary>
public class SetupIdentityTests
{
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly ItemId Alloy = WorldBuilder.Alloy;
    private static readonly ItemId Chip = WorldBuilder.Chip;
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly SchematicId Smelt = new("smelt");
    private static readonly SchematicId Synthesize = new("synthesize");
    private static readonly ExecutorId Reactor = new("reactor");

    private static readonly StorageId Buffer = new("reactor_buffer");

    /// <summary>A reactor room set up for nothing yet, fed from the hold and returning to it.</summary>
    private static SimulationEngine Room(params ItemAmount[] hold) =>
        new WorldBuilder()
            .Item(Ore)
            .Item(Alloy)
            .Item(Chip)
            .Storage(Hold, StorageArchetype.FullHold, hold)
            .Storage(Buffer)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Schematic(Synthesize, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Chip, 10))
            .Producer(Reactor, FacilityType.MatterReactor, null, switchOverTicks: 30, storage: Buffer)
            .Transport(new ExecutorId("feed"), Hold, Buffer, 1_000)
            .Transport(new ExecutorId("home"), Buffer, Hold, 1_000)
            .Engine();

    private static Order Place(SimulationEngine engine, SchematicId recipe, long quantity) =>
        engine.PlaceOrder(engine.PlanOrder(new OrderRequest(new ItemAmount(Alloy, quantity), Recipe: recipe)));

    /// <summary>Runs until both orders are complete, and counts the changeovers the room began on the way.</summary>
    private static int ChangeoversUntilDone(SimulationEngine engine, Order first, Order second)
    {
        var room = engine.State.Vessel.Facilities.Single(f => f.Id == Reactor);
        var began = 0;
        var was = false;
        for (var i = 0; i < 2_000 && !(first.IsFinished && second.IsFinished); i++)
        {
            engine.Advance(1);
            var changing = room.SwitchOverRemaining > 0;
            began += changing && !was ? 1 : 0;
            was = changing;
        }

        Assert.That((first.State, second.State), Is.EqualTo((OrderState.Complete, OrderState.Complete)), "both orders finished");
        return began;
    }

    [Test]
    public void TwoOrders_OnOneRecipe_RunInOneSetUp_WithNoChangeover()
    {
        // Two orders, not one order of two runs: one order cannot tell a recipe-keyed setup from an
        // order-keyed one, and the design forbids charging merely for a different order.
        var engine = Room(new ItemAmount(Ore, 1_000));
        var first = Place(engine, Smelt, 2);
        var second = Place(engine, Smelt, 2);

        Assert.That(ChangeoversUntilDone(engine, first, second), Is.Zero,
            "a second order on the recipe the room is set up for paid for a changeover");
        Assert.That(engine.Available(Hold, Alloy), Is.EqualTo(4));
    }

    [Test]
    public void TwoRecipes_WithTheSameOutput_CostAFullChangeover()
    {
        // The shipped reactor makes basic metals from matter mix or from void dust, at a fourfold
        // difference in energy. Those are two processes; letting the shared output id make the move
        // free would erase the choice the two recipes exist to offer.
        var engine = Room(new ItemAmount(Ore, 1_000), new ItemAmount(Chip, 1_000));
        var first = Place(engine, Smelt, 1);
        var second = Place(engine, Synthesize, 1);

        Assert.That(ChangeoversUntilDone(engine, first, second), Is.EqualTo(1));
        Assert.That(engine.Available(Hold, Alloy), Is.EqualTo(2));
    }

    [Test]
    public void AChangingOverRoom_DrawsItsStandingPower_AndNothingElse()
    {
        // Reconfiguration does no work, so it takes no production charge: the one place where "energy
        // is proportional to work" is directly observable as a zero. Moved onto a room from a facility
        // that changed over between queued tasks, which no longer exists (ruling R31).
        var engine = new WorldBuilder()
            .Energy(100_000)
            .Item(Ore)
            .Item(Alloy)
            .Item(Chip)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Chip, 1_000))
            .Storage(Buffer)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Schematic(Synthesize, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                energy: 9_000, inputs: new ItemAmount(Chip, 10))
            .Producer(Reactor, FacilityType.MatterReactor, Smelt, standingDraw: 300, switchOverTicks: 4, storage: Buffer)
            .Transport(new ExecutorId("feed"), Hold, Buffer, 1_000)
            .Transport(new ExecutorId("home"), Buffer, Hold, 1_000)
            .Engine();
        var room = engine.State.Vessel.Facilities.Single(f => f.Id == Reactor);
        var order = Place(engine, Synthesize, 1);

        var changingOver = 0;
        var ran = false;
        for (var i = 0; i < 100 && !order.IsFinished; i++)
        {
            engine.Advance(1);
            if (engine.Snapshot.Executors.Single(e => e.Id == Reactor).Status == ExecutorStatus.SwitchingOver)
            {
                changingOver++;
                Assert.That(engine.Snapshot.Energy.Draw, Is.EqualTo(300), "standing power, and no charge for the changeover");
            }
            else if (engine.Snapshot.Energy.Draw == 9_300)
            {
                ran = true;
            }
        }

        Assert.That(changingOver, Is.EqualTo(4), "fixture: the changeover was watched");
        Assert.That(ran, Is.True, "the run after it draws its charge, plus standing");
        Assert.That(room.Configured, Is.EqualTo(Synthesize));
    }

    [Test]
    public void TheShippedReactor_HasTwoProcesses_ForOneOutput()
    {
        // The property the test above models, pinned on the content it is about. If the shipped
        // catalog ever stops having two recipes for basic metals, the model test stops describing
        // the vessel.
        var producers = Shipped.Catalog.Schematics.ForOutput(DefaultVessel.BasicMetals)
            .Where(s => s.RequiredFacilityType == FacilityType.MatterReactor)
            .Select(s => s.Id.Value)
            .ToList();

        Assert.That(producers, Is.SupersetOf(new[] { "separate_basic", "synthesize_basic" }));
    }
}
