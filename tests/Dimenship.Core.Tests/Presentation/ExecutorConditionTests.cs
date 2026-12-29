using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// U3: a facility is blocked only by output it cannot put down. Missing input is waiting, a hold is
/// held, and a changeover says what it is loading and how long is left. Every room runs its program,
/// so its standing is read off its wait, with orders or without (room programs plan, Task 12).
/// </summary>
public class ExecutorConditionTests
{
    private static readonly ItemId Ore = WorldBuilder.Ore;
    private static readonly ItemId Alloy = WorldBuilder.Alloy;
    private static readonly ItemId Chip = WorldBuilder.Chip;
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId Buffer = new("reactor_buffer");
    private static readonly ExecutorId Reactor = new("reactor");
    private static readonly SchematicId Smelt = new("smelt");
    private static readonly SchematicId Cast = new("cast");

    /// <summary>
    /// A reactor set up to smelt, fed from the hold and returning to it. Casting makes chips from
    /// nothing, so a changeover has somewhere to go, and nothing makes ore, so an order short of it waits.
    /// </summary>
    private static SimulationEngine Reactors(long alloyRoom, long ore, long switchOverTicks = 0) =>
        new WorldBuilder()
            .Item(Ore)
            .Item(Alloy, holdCapacity: alloyRoom)
            .Item(Chip)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(Ore, ore))
            .Storage(Buffer)
            .Schematic(Smelt, new ItemAmount(Alloy, 1), FacilityType.MatterReactor,
                inputs: new ItemAmount(Ore, 10))
            .Schematic(Cast, new ItemAmount(Chip, 1), FacilityType.MatterReactor)
            .Producer(Reactor, FacilityType.MatterReactor, Smelt, switchOverTicks: switchOverTicks, storage: Buffer)
            .Transport(new ExecutorId("feed"), Hold, Buffer, 1_000)
            .Transport(new ExecutorId("home"), Buffer, Hold, 1_000)
            .Engine();

    private static OrderId Order(SimulationEngine engine, ItemId item, long quantity, SchematicId recipe)
    {
        var result = engine.Execute(new PlaceOrder(engine.PlanOrder(
            new OrderRequest(new ItemAmount(item, quantity), Recipe: recipe))));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return ((CommandAccepted)result).Order!.Value;
    }

    [Test]
    public void ARoomWithNoOrder_IsIdle()
    {
        var engine = Reactors(alloyRoom: 1_000, ore: 0);
        engine.Advance(1);

        var condition = ExecutorCondition.For(engine.Snapshot, Reactor);

        Assert.That(condition.Standing, Is.EqualTo(ExecutorStanding.Idle));
        Assert.That(condition.Reason, Is.Null);
        Assert.That(condition.Setup, Is.EqualTo(Smelt));
    }

    [Test]
    public void ARoomShortOfInput_IsWaiting_NotBlocked()
    {
        var engine = Reactors(alloyRoom: 1_000, ore: 0);
        Order(engine, Alloy, 1, Smelt);
        engine.Advance(1);

        var condition = ExecutorCondition.For(engine.Snapshot, Reactor);

        Assert.That(condition.Standing, Is.EqualTo(ExecutorStanding.Waiting));
        Assert.That(condition.Reason, Is.EqualTo(PostponeReason.InsufficientInputMaterial));
        Assert.That(condition.Setup, Is.EqualTo(Smelt));
    }

    [Test]
    public void ARoomWhoseGoodsHaveNowhereToGo_IsBlocked()
    {
        var engine = Reactors(alloyRoom: 0, ore: 100);
        Order(engine, Alloy, 1, Smelt);
        for (var i = 0; i < 50 && engine.Snapshot.Executors.Single(e => e.Id == Reactor).Room!.Wait != RoomWait.StorageFull; i++)
        {
            engine.Advance(1);
        }

        var condition = ExecutorCondition.For(engine.Snapshot, Reactor);

        Assert.That(condition.Standing, Is.EqualTo(ExecutorStanding.Blocked));
        Assert.That(condition.Reason, Is.EqualTo(PostponeReason.DestinationFull));
    }

    [Test]
    public void ARoomWhoseOnlyOrderIsHeld_IsHeld()
    {
        var engine = Reactors(alloyRoom: 1_000, ore: 100);
        var order = Order(engine, Chip, 1, Cast);
        Assert.That(engine.Execute(new HoldOrder(order)), Is.InstanceOf<CommandAccepted>());

        engine.Advance(1);

        var condition = ExecutorCondition.For(engine.Snapshot, Reactor);
        Assert.That(condition.Standing, Is.EqualTo(ExecutorStanding.Held));
        Assert.That(condition.Reason, Is.EqualTo(PostponeReason.SafetyLock));
    }

    /// <summary>The reactor's condition with <paramref name="wait"/> written into the snapshot as its reading.</summary>
    private static ExecutorCondition Reading(RoomWait wait)
    {
        var engine = Reactors(alloyRoom: 1_000, ore: 0);
        engine.Advance(1);
        var snapshot = engine.Snapshot with
        {
            Executors = engine.Snapshot.Executors
                .Select(e => e.Id == Reactor ? e with { Room = e.Room! with { Wait = wait } } : e)
                .ToList(),
        };
        return ExecutorCondition.For(snapshot, Reactor);
    }

    [TestCase(RoomWait.NoLoadRule)]
    [TestCase(RoomWait.SourceNotNamed)]
    [TestCase(RoomWait.NoOrderedWorkRule)]
    [TestCase(RoomWait.RecipeLocked)]
    public void ARoomItsProgramLeavesStanding_IsNotReadAsIdle(RoomWait wait)
    {
        // It read Idle, as a room with nothing to do does, and no delivery or order would ever start it again.
        Assert.That(Reading(wait).Standing, Is.EqualTo(ExecutorStanding.ProgramStuck));
    }

    [TestCase(RoomWait.NoOrders)]
    [TestCase(RoomWait.NothingNeeded)]
    public void ARoomWithNothingToDo_IsIdle(RoomWait wait)
    {
        Assert.That(Reading(wait).Standing, Is.EqualTo(ExecutorStanding.Idle));
    }

    [TestCase(RoomWait.None, Tone.Good)]
    [TestCase(RoomWait.NoOrders, Tone.Quiet)]
    [TestCase(RoomWait.NothingNeeded, Tone.Quiet)]
    [TestCase(RoomWait.OrdersHeld, Tone.Routine)]
    [TestCase(RoomWait.WaitingForDelivery, Tone.Routine)]
    [TestCase(RoomWait.GoodsLeaving, Tone.Routine)]
    [TestCase(RoomWait.ChangingOver, Tone.Routine)]
    [TestCase(RoomWait.MissingMaterial, Tone.Attention)]
    [TestCase(RoomWait.NoPower, Tone.Attention)]
    [TestCase(RoomWait.NoCores, Tone.Attention)]
    [TestCase(RoomWait.NoOrderedWorkRule, Tone.Attention)]
    [TestCase(RoomWait.RecipeLocked, Tone.Attention)]
    [TestCase(RoomWait.StorageFull, Tone.Fault)]
    public void AWait_AsksForThePlayer_OnlyWhenItDoesNotEndByItself(RoomWait wait, Tone tone)
    {
        // A healthy factory goes through a delivery, a changeover and goods leaving on every batch.
        Assert.That(Reading(wait).Tone, Is.EqualTo(tone));
    }

    [TestCase(null, Tone.Routine)]
    [TestCase(PostponeReason.SafetyLock, Tone.Routine)]
    [TestCase(PostponeReason.InsufficientInputMaterial, Tone.Attention)]
    [TestCase(PostponeReason.InsufficientEnergy, Tone.Attention)]
    [TestCase(PostponeReason.DestinationFull, Tone.Fault)]
    public void APostponement_HasTheToneOfAFacilityItStops(PostponeReason? reason, Tone tone)
    {
        Assert.That(Tones.Of(reason), Is.EqualTo(tone));
    }

    [Test]
    public void AChangeover_NamesWhatItLoads_AndCountsDown_ThenWorks()
    {
        var engine = Reactors(alloyRoom: 1_000, ore: 100, switchOverTicks: 5);
        Order(engine, Chip, 1, Cast);
        engine.Advance(1);

        var changing = ExecutorCondition.For(engine.Snapshot, Reactor);
        Assert.That(changing.Standing, Is.EqualTo(ExecutorStanding.ChangingOver));
        Assert.That(changing.Setup, Is.EqualTo(Smelt), "the setup does not change until the changeover completes");
        Assert.That(changing.SwitchingTo, Is.EqualTo(Cast));
        Assert.That(changing.ChangeoverTicksRemaining, Is.EqualTo(4), "the deciding tick is the first tick of it");
        Assert.That(changing.ChangeoverTicksTotal, Is.EqualTo(5));

        engine.Advance(5);

        var working = ExecutorCondition.For(engine.Snapshot, Reactor);
        Assert.That(working.Standing, Is.EqualTo(ExecutorStanding.Working));
        Assert.That(working.Setup, Is.EqualTo(Cast));
        Assert.That(working.SwitchingTo, Is.Null);
        Assert.That(working.ChangeoverTicksRemaining, Is.Zero);
    }
}
