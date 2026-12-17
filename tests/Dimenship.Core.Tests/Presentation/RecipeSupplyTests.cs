using Dimenship.Core.Content;
using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// Where each input of an ASSEMBLE order comes from, read off the draft the order would commit
/// (<see cref="RecipeSupply"/>). The Loadouts cost box once compared the recipe's inputs with the
/// raw hold and read SHORT on three demo screens whose order then succeeded, because the planner made
/// the missing metal from rock or hydrogen.
/// <para>
/// The vessel makes a probe from 100 metal and 10 wire. Metal is made two ways, as the shipped Basic
/// Metals are: <c>separate</c>, declared first, takes 250 rock for 50, and <c>synthesize</c> takes
/// 100 gas for 20, gas being a passive extractor's output. Wire is made by a schematic only an
/// argument unlocks, and otherwise only the hold has it.
/// </para>
/// </summary>
public class RecipeSupplyTests
{
    private static readonly ItemId Rock = new("rock");
    private static readonly ItemId Gas = new("gas");
    private static readonly ItemId Metal = new("metal");
    private static readonly ItemId Wire = new("wire");
    private static readonly ItemId Probe = new("probe");
    private static readonly ItemId Miner = new("miner");
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId ReactorBuffer = new("reactor_buffer");
    private static readonly StorageId ExtractorBuffer = new("extractor_buffer");
    private static readonly StorageId Hangar = new("hangar");
    private static readonly StorageId PadHold = new("pad_hold");
    private static readonly SchematicId Extract = new("extract");
    private static readonly SchematicId Separate = new("separate");
    private static readonly SchematicId Synthesize = new("synthesize");
    private static readonly SchematicId DrawWire = new("draw_wire");
    private static readonly SchematicId MakeProbe = new("make_probe");

    private static SimulationEngine Vessel(
        long metal = 0, long wire = 0, long rock = 0, bool miner = false, bool wireUnlocked = false)
    {
        var hold = new List<ItemAmount>();
        foreach (var (item, amount) in new[] { (Metal, metal), (Wire, wire), (Rock, rock) })
        {
            if (amount > 0)
            {
                hold.Add(new ItemAmount(item, amount));
            }
        }

        return new WorldBuilder()
            .Item(Rock)
            .Item(Gas)
            .Item(Metal)
            .Item(Wire)
            .Item(Probe)
            .Item(Miner, bot: true)
            .Storage(Hold, StorageArchetype.FullHold, hold.ToArray())
            .Storage(ReactorBuffer)
            .Storage(ExtractorBuffer)
            .Storage(Hangar, StorageArchetype.FullHold, miner ? new[] { new ItemAmount(Miner, 1_000) } : Array.Empty<ItemAmount>())
            .Storage(PadHold)
            .Schematic(Extract, new ItemAmount(Gas, 10), FacilityType.Extractor)
            .Schematic(Separate, new ItemAmount(Metal, 50), FacilityType.MatterReactor, inputs: new ItemAmount(Rock, 250))
            .Schematic(Synthesize, new ItemAmount(Metal, 20), FacilityType.MatterReactor, inputs: new ItemAmount(Gas, 100))
            .Schematic(DrawWire, new ItemAmount(Wire, 10), FacilityType.MatterReactor, unlocked: wireUnlocked,
                inputs: new ItemAmount(Metal, 10))
            .Schematic(MakeProbe, new ItemAmount(Probe, 1), FacilityType.MatterReactor,
                inputs: new[] { new ItemAmount(Metal, 100), new ItemAmount(Wire, 10) })
            .Producer(new ExecutorId("extractor"), FacilityType.Extractor, Extract, storage: ExtractorBuffer, commandable: false)
            .Producer(new ExecutorId("reactor"), FacilityType.MatterReactor, null, storage: ReactorBuffer)
            .Producer(new ExecutorId("pad"), FacilityType.MissionDock, null, storage: PadHold, craftHold: 1_000, hangar: Hangar)
            .Transport(new ExecutorId("extractor_out"), ExtractorBuffer, Hold, throughputPerTick: 1_000)
            .Transport(new ExecutorId("reactor_feed"), Hold, ReactorBuffer, throughputPerTick: 1_000)
            .Transport(new ExecutorId("reactor_return"), ReactorBuffer, Hold, throughputPerTick: 1_000)
            .Stratum(new StratumId("rift"), MissionKind.Mining, new[] { new ItemAmount(Miner, 1_000) },
                new[] { new ItemAmount(Rock, 1_000) }, transitTicks: 10, workTicks: 10)
            .Engine();
    }

    /// <summary>
    /// A probe's supply, read off the draft the old rules would commit, or off the order plan the room
    /// programs place (<paramref name="byOrder"/>). Every case below asks both, so the two readings
    /// cannot part while the shell moves from one to the other.
    /// </summary>
    private static IReadOnlyList<InputSupply> SupplyOfAProbe(SimulationEngine engine, bool byOrder = false)
    {
        var recipe = engine.Catalog.Schematics.Get(MakeProbe);
        if (byOrder)
        {
            var plan = engine.PlanOrder(new Dimenship.Core.Orders.OrderRequest(recipe.Output, Recipe: MakeProbe));
            return RecipeSupply.Of(plan, recipe, engine.Catalog.Schematics);
        }

        var draft = PlanDraftEditor.Create(recipe.Output, engine);
        return RecipeSupply.Of(draft, recipe, engine.Catalog.Schematics);
    }

    private static InputSupply Line(IReadOnlyList<InputSupply> supply, ItemId item) =>
        supply.Single(line => line.Input.Item == item);

    [TestCase(false)]
    [TestCase(true)]
    public void EveryInput_IsListed_InTheRecipesOrder_WithItsQuantity(bool byOrder)
    {
        var supply = SupplyOfAProbe(Vessel(metal: 100, wire: 10), byOrder);

        Assert.That(supply.Select(line => line.Input), Is.EqualTo(new[]
        {
            new ItemAmount(Metal, 100),
            new ItemAmount(Wire, 10),
        }));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AnInputTheHoldCovers_IsHeld(bool byOrder)
    {
        var supply = SupplyOfAProbe(Vessel(metal: 100, wire: 10), byOrder);

        Assert.That(Line(supply, Metal).Source, Is.EqualTo(InputSource.Held));
        Assert.That(Line(supply, Metal).MadeFrom, Is.Empty);
        Assert.That(Line(supply, Wire).Source, Is.EqualTo(InputSource.Held));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AnInputTheDraftMakes_IsMade_FromTheInputsOfTheRecipeItChose(bool byOrder)
    {
        var supply = SupplyOfAProbe(Vessel(metal: 0, wire: 10, rock: 500), byOrder);

        Assert.That(Line(supply, Metal).Source, Is.EqualTo(InputSource.Made));
        Assert.That(Line(supply, Metal).MadeFrom, Is.EqualTo(new[] { Rock }), "rock covers two runs of separation");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AnInputMadeOnAPassiveSource_IsMade_FromWhatThatSourceGives(bool byOrder)
    {
        var supply = SupplyOfAProbe(Vessel(metal: 0, wire: 10), byOrder);

        Assert.That(Line(supply, Metal).Source, Is.EqualTo(InputSource.Made));
        Assert.That(Line(supply, Metal).MadeFrom, Is.EqualTo(new[] { Gas }),
            "no rock and no miner: the planner plans on the extractor's gas, which arrives by itself");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AnInputPartlyHeld_AndTheRestMade_IsMade(bool byOrder)
    {
        var supply = SupplyOfAProbe(Vessel(metal: 60, wire: 10, rock: 250), byOrder);

        Assert.That(Line(supply, Metal).Source, Is.EqualTo(InputSource.Made));
        Assert.That(Line(supply, Metal).MadeFrom, Is.EqualTo(new[] { Rock }));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AnInputWhoseMakingIsShortOfARawMaterial_IsShort(bool byOrder)
    {
        var supply = SupplyOfAProbe(Vessel(metal: 0, wire: 10, miner: true), byOrder);

        Assert.That(Line(supply, Metal).Source, Is.EqualTo(InputSource.Short),
            "a miner aboard: separation is planned on rock the hold lacks, and the draft says so");
        Assert.That(Line(supply, Wire).Source, Is.EqualTo(InputSource.Held), "the other input is not tarred with it");
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AnInputTheHoldHasTooLittleOf_AndNothingUnlockedMakes_IsShort(bool byOrder)
    {
        var supply = SupplyOfAProbe(Vessel(metal: 100, wire: 5), byOrder);

        Assert.That(Line(supply, Wire).Source, Is.EqualTo(InputSource.Short));
        Assert.That(Line(supply, Metal).Source, Is.EqualTo(InputSource.Held));
    }

    [Test]
    public void AnInputMadeOnlyByALockedSchematic_IsShort()
    {
        var engine = Vessel(metal: 100, wire: 0);
        var recipe = engine.Catalog.Schematics.Get(MakeProbe);
        var draft = PlanDraftEditor.Create(recipe.Output, engine);

        Assert.That(draft.Issues.Select(i => i.Kind), Does.Contain(DraftIssueKind.LockedSchematic), "the precondition");
        Assert.That(Line(RecipeSupply.Of(draft, recipe, engine.Catalog.Schematics), Wire).Source, Is.EqualTo(InputSource.Short));
    }

    [Test]
    public void AnInputMadeOnlyByALockedSchematic_IsShort_InAnOrderPlanToo()
    {
        var engine = Vessel(metal: 100, wire: 0);
        var recipe = engine.Catalog.Schematics.Get(MakeProbe);
        var plan = engine.PlanOrder(new Dimenship.Core.Orders.OrderRequest(recipe.Output, Recipe: MakeProbe));

        Assert.That(plan.Shortages.Select(s => s.Item), Does.Contain(Wire), "the precondition");
        Assert.That(Line(RecipeSupply.Of(plan, recipe, engine.Catalog.Schematics), Wire).Source, Is.EqualTo(InputSource.Short));
    }

    [TestCase(false)]
    [TestCase(true)]
    public void AnInputMadeFromAnotherInput_IsMade_WhenTheHoldCoversBoth(bool byOrder)
    {
        var supply = SupplyOfAProbe(Vessel(metal: 110, wire: 0, wireUnlocked: true), byOrder);

        Assert.That(Line(supply, Wire).Source, Is.EqualTo(InputSource.Made));
        Assert.That(Line(supply, Wire).MadeFrom, Is.EqualTo(new[] { Metal }));
        Assert.That(Line(supply, Metal).Source, Is.EqualTo(InputSource.Held));
    }

    /// <summary>The draft ASSEMBLE would commit for <paramref name="bot"/> on the shipped vessel, read for its supply.</summary>
    private static IReadOnlyList<InputSupply> ShippedSupply(SimulationEngine engine, ItemId bot)
    {
        var order = RecipeOrder.For(engine.Catalog, Shipped.DefaultVessel, bot)!;
        var draft = PlanDraftEditor.Create(order.Order.Goal, engine, order.Order.Destination, order.Order.AssemblyTarget);
        return RecipeSupply.Of(draft, order.Recipe, engine.Catalog.Schematics);
    }

    [Test]
    public void OnTheShippedVessel_AfterPad1_TheMinersMetal_IsMadeFromMatterMix()
    {
        // The demo's beat 2: the pad takes 6,000 kg of the opening 6,200, and the miner wants 300.
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);

        var metal = Line(ShippedSupply(engine, DefaultVessel.ExtractionBot), DefaultVessel.BasicMetals);

        Assert.That(metal.Source, Is.EqualTo(InputSource.Made), "200 kg held, and the opening rock makes the rest");
        Assert.That(metal.MadeFrom, Is.EqualTo(new[] { DefaultVessel.MatterMix }));
    }

    [Test]
    public void OnTheShippedVessel_WithAPadAndNothingElse_TheMinersMetal_IsMadeFromHydrogen()
    {
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);
        foreach (var storage in new[] { DefaultVessel.ResourceStorage, DefaultVessel.ExtractorBuffer })
        {
            engine.State.Vessel.Storages.Single(s => s.Id == storage).Stock.Clear();
        }

        engine.Advance(1);

        var metal = Line(ShippedSupply(engine, DefaultVessel.ExtractionBot), DefaultVessel.BasicMetals);

        Assert.That(metal.Source, Is.EqualTo(InputSource.Made), "the order that finishes by itself reads no SHORT");
        Assert.That(metal.MadeFrom, Is.EqualTo(new[] { DefaultVessel.Hydrogen }));
    }
}
