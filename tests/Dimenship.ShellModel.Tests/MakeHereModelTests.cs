using Dimenship.Core.Content;
using Dimenship.Core.Orders;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Programs;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The facility's MAKE form (<c>docs/superpowers/specs/2026-12-22-facility-queues-design.md</c>, Decisions 1
/// and 2), driven as the inspector drives it: a facility shown, one control, then a refresh against the
/// latest snapshot.
/// </summary>
public class MakeHereModelTests
{
    private static readonly ItemId BasicMetals = new("basic_metals");
    private static readonly ItemId Component = new("component");
    private static readonly ItemId Bulkhead = new("bulkhead");
    private static readonly ItemId Scrap = new("scrap");
    private static readonly ExecutorId ReactorA = new("reactor_a");
    private static readonly ExecutorId FactoryA = new("factory_a");
    private static readonly ExecutorId FactoryB = new("factory_b");
    private static readonly SchematicId RecycleScrap = new("recycle_scrap");
    private static readonly SchematicId SynthesizeBasic = new("synthesize_basic");

    private static IReadOnlyList<MakeTarget> Targets(string machine)
    {
        var snapshot = new Vessel().Engine.Snapshot;
        return MakeTargets.For(Vessel.Catalog, snapshot, snapshot.Executors.First(e => e.Archetype.Value == machine), item => item.Value);
    }

    private static ExecutorState Of(Vessel vessel, ExecutorId facility) => vessel.Engine.Snapshot.Executor(facility)!;

    /// <summary>Asks <paramref name="facility"/> for an item, by its recipe where the test names one.</summary>
    private static void Ask(Vessel vessel, MakeHereModel model, ExecutorId facility, ItemId item, long quantity, SchematicId? recipe = null)
    {
        model.Show(vessel.Engine.Snapshot, Of(vessel, facility));
        var index = model.Targets.ToList().FindIndex(t => t.Item == item && (recipe is null || t.Recipe == recipe));
        Assert.That(index, Is.GreaterThanOrEqualTo(0), $"fixture: {item} is offered");
        model.Select(index);
        model.SetQuantity(quantity);
        model.Refresh();
    }

    private static long Stored(Vessel vessel, ItemId item) =>
        vessel.Engine.Available(vessel.Engine.Snapshot.Hold!.Value, item);

    /// <summary>ASSEMBLE is the one way to a bot and BUILD to a construction unit, so neither is offered here.</summary>
    [Test]
    public void AFactory_OffersItsRecipes_WithoutBotsOrConstructionUnits()
    {
        var factory = Targets("factory");

        Assert.That(factory.Select(t => t.Item.Value), Is.EqualTo(new[] { "component", "module", "robot_frame", "bulkhead" }));
        Assert.That((factory[0].Lot, factory[0].FullRun), Is.EqualTo((1_000, 16_000)));
        Assert.That(factory[0].Label, Is.EqualTo("component"), "one source, so nothing to name");
    }

    [Test]
    public void AReactor_OffersEachSourceByName() =>
        Assert.That(Targets("matter_reactor").Select(t => t.Label), Is.EqualTo(new[]
        {
            "basic_metals from matter_mix", "technical_materials", "basic_metals from hydrogen", "basic_metals from scrap",
        }));

    [Test]
    public void ALaunchPad_MakesNothing() => Assert.That(Targets("mission_dock"), Is.Empty);

    /// <summary>
    /// The scenario is only where a campaign started. The form already open keeps what it asked for, although the
    /// new recipe goes in above it.
    /// </summary>
    [Test]
    public void ARecipeUnlockedDuringPlay_IsOfferedUnderMake_AndInTheProgramsView()
    {
        var pressComponents = new SchematicId("press_components");
        var vessel = new Vessel(Vessel.Scenario with
        {
            UnlockedSchematics = Vessel.Scenario.UnlockedSchematics.Where(id => id != pressComponents).ToList(),
        });
        var model = vessel.MakeHere();
        bool InMake() => model.Targets.Any(t => t.Recipe == pressComponents);
        bool InPrograms() => ProgramBlocks.For(FacilityType.Factory, vessel.Engine.Snapshot, Vessel.Catalog)
            .Where(b => b.Step is SetJob)
            .SelectMany(b => ProgramBlocks.Slots(b.Step, FacilityType.Factory, vessel.Engine.Snapshot, Vessel.Catalog))
            .Any(slot => slot.Use == SlotUse.Item && slot.Options.Any(o => o.Id == Component.Value));
        Ask(vessel, model, FactoryA, Bulkhead, 1);
        var (asked, quantity) = (model.Target, model.Quantity);
        Assert.That((InMake(), InPrograms()), Is.EqualTo((false, false)), "fixture: locked");

        vessel.Engine.State.Progress.UnlockedSchematics.Add(pressComponents);
        vessel.Tick();

        Assert.That(model.Show(vessel.Engine.Snapshot, Of(vessel, FactoryA)), Is.False, "the same facility");
        Assert.That((InMake(), InPrograms()), Is.EqualTo((true, true)));
        Assert.That((model.Target, model.Quantity), Is.EqualTo((asked, quantity)));
    }

    /// <summary>A facility makes the amount it was asked for, and nothing makes a part of a piece.</summary>
    [TestCase(0, 1_000)]
    [TestCase(-5, 1_000)]
    [TestCase(5_000, 5_000)]
    [TestCase(16_000, 16_000)]
    [TestCase(16_001, 17_000)]
    public void AQuantity_IsRoundedUpToAWholePiece(long asked, long made)
    {
        var vessel = new Vessel();
        var model = vessel.MakeHere();
        Ask(vessel, model, FactoryA, Component, asked);

        Assert.That(model.Quantity, Is.EqualTo(made));
        Assert.That(model.Plan!.Request.Goal.Quantity, Is.EqualTo(made));
    }

    /// <summary>The form starts at the amount that wastes no time, and says how any other divides.</summary>
    [Test]
    public void TheForm_StartsAtAFullRun_AndSaysHowTheAmountDivides()
    {
        var vessel = new Vessel();
        var model = vessel.MakeHere();
        Assert.That((model.Quantity, model.Step, model.Runs, model.Most), Is.EqualTo((0L, 0L, (string?)null, (string?)null)), "nothing shown yet");

        model.Show(vessel.Engine.Snapshot, Of(vessel, FactoryA));
        Assert.That((model.Quantity, model.Step), Is.EqualTo((16_000L, 16_000L)));
        Assert.That((model.Runs, model.Most), Is.EqualTo(("1 RUN · 8 s", "UP TO 16 A RUN · 150 kJ EACH")));

        model.SetQuantity(20_000);
        Assert.That(model.Runs, Is.EqualTo("16 + 4 · 2 RUNS · 16 s"));

        model.Select(1);
        Assert.That((model.Target!.Item.Value, model.Quantity), Is.EqualTo(("module", 4_000L)), "another product starts at its own full run");
    }

    /// <summary>MAKE HERE makes: an order netted against storage would complete at once and read as a dead button.</summary>
    [Test]
    public void AnOrder_NamesThisFacilityAndRecipe_AndMakesTheWholeAmount_WhateverStorageHolds()
    {
        var vessel = new Vessel();
        vessel.Put(vessel.Engine.Snapshot.Hold!.Value, Component, 20_000);
        var model = vessel.MakeHere();
        Ask(vessel, model, FactoryA, Component, 16_000);

        Assert.That(model.Place(), Is.InstanceOf<CommandAccepted>());

        var job = vessel.Engine.Snapshot.Orders.Single().Jobs.Single();
        Assert.That((job.Room, job.Lots), Is.EqualTo((FactoryA, 16)));
    }

    [Test]
    public void TheOrder_IsThisFacilitysAlone_AndItsPartsAreListedAndNotPlanned()
    {
        var vessel = new Vessel(Vessel.ReadyHull);
        vessel.Commission(FactoryB);
        var model = vessel.MakeHere();
        Ask(vessel, model, FactoryB, Bulkhead, 40_000);

        var plan = model.Plan!;
        Assert.That(plan.Refusal, Is.Null, "fixture");
        Assert.That(plan.Job!.Room, Is.EqualTo(FactoryB));
        Assert.That(plan.Takes.Single(t => t.Item == Component), Is.EqualTo(new Ingredient(Component, 160_000, 0, false)));
    }

    /// <summary>What nobody is making is said before the press and never stops it: the part may be queued after.</summary>
    [Test]
    public void APartNobodyIsMaking_IsSaidInTheForm_AndTheOrderIsStillPlaced()
    {
        var vessel = new Vessel();
        var model = vessel.MakeHere();
        Ask(vessel, model, FactoryA, Bulkhead, 1_000);

        var needed = model.Plan!.Takes.Single(t => t.Item == Component);
        Assert.That(WaitText.Takes(needed, Vessel.Catalog), Is.EqualTo("NEEDS 4 COMPONENTS · NOBODY IS MAKING THEM"));
        Assert.That(model.Place(), Is.InstanceOf<CommandAccepted>());
    }

    [Test]
    public void AStockOrder_IsMadeFromTheSourceThePlayerChose_WhateverStorageHolds()
    {
        var vessel = new Vessel();
        var model = vessel.MakeHere();
        var matterMix = new ItemId("matter_mix");
        var rock = Stored(vessel, matterMix);
        Assert.That(rock, Is.GreaterThanOrEqualTo(250_000), "fixture: the program would choose Matter Mix");

        Ask(vessel, model, ReactorA, BasicMetals, 20_000, SynthesizeBasic);
        Assert.That(model.Place(), Is.InstanceOf<CommandAccepted>());
        var metals = Stored(vessel, BasicMetals);

        for (var tick = 0; tick < 3_000 && vessel.Engine.Snapshot.Orders.Single().State == OrderState.Active; tick++)
        {
            vessel.Tick();
        }

        Assert.That(vessel.Engine.Snapshot.Orders.Single().State, Is.EqualTo(OrderState.Complete));
        Assert.That(Stored(vessel, BasicMetals), Is.EqualTo(metals + 20_000));
        Assert.That(Stored(vessel, matterMix), Is.EqualTo(rock), "no rock was spent on it");
    }

    [Test]
    public void RecyclingScrap_IsPlannedWithNoScrapAboard_AndSaysSo()
    {
        var vessel = new Vessel();
        var model = vessel.MakeHere();
        Ask(vessel, model, ReactorA, BasicMetals, 72_000, RecycleScrap);

        Assert.That(model.Plan!.Job!.Schematic, Is.EqualTo(RecycleScrap));
        Assert.That(model.Plan.Takes, Is.EqualTo(new[] { new Ingredient(Scrap, 80_000, 0, false) }), "the vessel has no Scrap yet");
    }

    [Test]
    public void ASecondPress_WhileQueuing_PlacesNothing_AndAfterTwoSecondsPlacesAnother()
    {
        var vessel = new Vessel();
        var model = vessel.MakeHere();
        Ask(vessel, model, FactoryA, Component, 16_000);

        var placed = model.Place();
        Assert.That(placed, Is.InstanceOf<CommandAccepted>());
        Assert.That(model.Queuing.Order, Is.EqualTo(((CommandAccepted)placed!).Order), "the card to outline");
        model.Refresh();
        Assert.That(model.Place(), Is.Null);
        Assert.That(vessel.OrderCount, Is.EqualTo(1));

        Assert.That(model.Queuing.Advance(QueuingHold.HoldMs), Is.True);
        Assert.That(model.Place(), Is.InstanceOf<CommandAccepted>());
        Assert.That(vessel.OrderCount, Is.EqualTo(2));
    }

    [Test]
    public void ChangingTheQuantity_WhileQueuing_StillPlacesNothing()
    {
        var vessel = new Vessel();
        var model = vessel.MakeHere();
        Ask(vessel, model, FactoryA, Component, 16_000);
        model.Place();

        model.SetQuantity(32_000);
        model.Refresh();

        Assert.That(model.Queuing.Active, Is.True);
        Assert.That(model.Place(), Is.Null);
        Assert.That(vessel.OrderCount, Is.EqualTo(1));
    }

    [Test]
    public void AChangedPlan_IsShown_AndPlacesNothing_AndDoesNotQueue()
    {
        var vessel = new Vessel();
        var model = vessel.MakeHere();
        Ask(vessel, model, FactoryA, Component, 16_000);
        Assert.That(vessel.Engine.Execute(new EjectStock(BasicMetals, Stored(vessel, BasicMetals))), Is.InstanceOf<CommandAccepted>());

        Assert.That(model.Place(), Is.Null, "the plan changed under the press");
        Assert.That((model.Replanned, model.Queuing.Active), Is.EqualTo((true, false)));
        Assert.That(model.Plan!.Takes.Single(), Is.EqualTo(new Ingredient(BasicMetals, 80_000, 0, true)), "the new plan is shown");
        Assert.That(vessel.OrderCount, Is.Zero);

        Assert.That(model.Place(), Is.InstanceOf<CommandAccepted>(), "the second press places what was shown");
        Assert.That(model.Replanned, Is.False);
    }

    [Test]
    public void ARefusedPlan_IsNotSent_AndDoesNotQueue()
    {
        var vessel = new Vessel();
        var model = vessel.MakeHere(planner: request => vessel.Engine.PlanOrder(request) with { Refusal = "No." });
        Ask(vessel, model, FactoryA, Component, 16_000);

        Assert.That(model.Place(), Is.Null);
        Assert.That(model.Queuing.Active, Is.False);
        Assert.That(vessel.OrderCount, Is.Zero);
    }

    [Test]
    public void APlacingTheKernelRefuses_KeepsItsWords_UntilTheAskChanges()
    {
        var vessel = new Vessel();
        var model = vessel.MakeHere(placer: plan => new CommandRefused(new PlaceOrder(plan), "Not now."));
        Ask(vessel, model, FactoryA, Component, 16_000);

        Assert.That(model.Place(), Is.InstanceOf<CommandRefused>());
        model.Refresh();
        Assert.That((model.Refused, model.Queuing.Active), Is.EqualTo(("Not now.", false)));

        model.SetQuantity(32_000);
        Assert.That(model.Refused, Is.Null);
    }

    [Test]
    public void AnotherFacility_EndsQueuing_AndKeepsTheItemAndQuantityOfItsKind()
    {
        var vessel = new Vessel(Vessel.ReadyHull);
        vessel.Commission(FactoryB);
        var model = vessel.MakeHere();
        Ask(vessel, model, FactoryA, Bulkhead, 3_000);
        Assert.That(model.Place(), Is.InstanceOf<CommandAccepted>());

        Assert.That(model.Show(vessel.Engine.Snapshot, Of(vessel, FactoryA)), Is.False, "the same facility, on the next snapshot");
        Assert.That(model.Queuing.Active, Is.True);

        Assert.That(model.Show(vessel.Engine.Snapshot, Of(vessel, ReactorA)), Is.True);
        Assert.That(model.Queuing.Active, Is.False, "the button is now for another facility");
        Assert.That((model.Index, model.Quantity), Is.EqualTo((0, model.Targets[0].FullRun)));

        model.Show(vessel.Engine.Snapshot, Of(vessel, FactoryB));
        Assert.That((model.Target!.Item, model.Quantity), Is.EqualTo((Bulkhead, 3_000L)));
    }
}
