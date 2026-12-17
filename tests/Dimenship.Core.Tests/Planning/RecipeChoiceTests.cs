using Dimenship.Core.Content;
using Dimenship.Core.Planning.Draft;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Planning;

/// <summary>
/// Which recipe the planner takes when several unlocked ones make an item
/// (<c>docs/superpowers/specs/2026-12-16-kilogram-economy-design.md</c>, Decision 5): the first, in
/// declaration order, whose inputs what the draft has left covers for the whole shortfall; failing
/// that, on a vessel that cannot mine, the first fed by a passive source; failing that, the first.
/// <para>
/// The vessel makes metal two ways, as the shipped one makes Basic Metals: <c>separate</c>, declared
/// first, takes 250 rock for 50, and <c>synthesize</c> takes 100 gas for 20. Gas is the output of a
/// passive extractor, set up for it and scheduled by nobody, and rock is a mining site's yield. A
/// goal of 100 metal is two runs of the first and five of the second: 500 rock or 500 gas.
/// </para>
/// </summary>
public class RecipeChoiceTests
{
    private static readonly ItemId Rock = new("rock");
    private static readonly ItemId Gas = new("gas");
    private static readonly ItemId Metal = new("metal");
    private static readonly ItemId PartA = new("part_a");
    private static readonly ItemId PartB = new("part_b");
    private static readonly ItemId Kit = new("kit");
    private static readonly ItemId Miner = new("miner");
    private static readonly StorageId Hold = WorldBuilder.Hold;
    private static readonly StorageId ReactorBuffer = new("reactor_buffer");
    private static readonly StorageId ExtractorBuffer = new("extractor_buffer");
    private static readonly StorageId Hangar = new("hangar");
    private static readonly StorageId PadHold = new("pad_hold");
    private static readonly SchematicId Extract = new("extract");
    private static readonly SchematicId Separate = new("separate");
    private static readonly SchematicId Synthesize = new("synthesize");
    private static readonly ExecutorId Reactor = new("reactor");

    private static readonly ItemAmount HundredMetal = new(Metal, 100);

    /// <summary>
    /// The vessel, its hold opening with <paramref name="rock"/> and <paramref name="gas"/>, and a
    /// miner in the hangar when <paramref name="miner"/> is set. The kit, made of two parts each made
    /// of 50 metal, is the draft that needs metal twice.
    /// </summary>
    private static SimulationEngine Vessel(long rock = 0, long gas = 0, bool miner = false)
    {
        var hold = new List<ItemAmount>();
        if (rock > 0)
        {
            hold.Add(new ItemAmount(Rock, rock));
        }

        if (gas > 0)
        {
            hold.Add(new ItemAmount(Gas, gas));
        }

        return new WorldBuilder()
            .Item(Rock)
            .Item(Gas)
            .Item(Metal)
            .Item(PartA)
            .Item(PartB)
            .Item(Kit)
            .Item(Miner, bot: true)
            .Storage(Hold, StorageArchetype.FullHold, hold.ToArray())
            .Storage(ReactorBuffer)
            .Storage(ExtractorBuffer)
            .Storage(Hangar, StorageArchetype.FullHold, miner ? new[] { new ItemAmount(Miner, 1_000) } : Array.Empty<ItemAmount>())
            .Storage(PadHold)
            .Schematic(Extract, new ItemAmount(Gas, 10), FacilityType.Extractor)
            .Schematic(Separate, new ItemAmount(Metal, 50), FacilityType.MatterReactor, inputs: new ItemAmount(Rock, 250))
            .Schematic(Synthesize, new ItemAmount(Metal, 20), FacilityType.MatterReactor, inputs: new ItemAmount(Gas, 100))
            .Schematic(new SchematicId("make_a"), new ItemAmount(PartA, 50), FacilityType.MatterReactor,
                inputs: new ItemAmount(Metal, 50))
            .Schematic(new SchematicId("make_b"), new ItemAmount(PartB, 50), FacilityType.MatterReactor,
                inputs: new ItemAmount(Metal, 50))
            .Schematic(new SchematicId("make_kit"), new ItemAmount(Kit, 1), FacilityType.MatterReactor,
                inputs: new[] { new ItemAmount(PartA, 50), new ItemAmount(PartB, 50) })
            .Producer(new ExecutorId("extractor"), FacilityType.Extractor, Extract, storage: ExtractorBuffer, commandable: false)
            .Producer(Reactor, FacilityType.MatterReactor, null, storage: ReactorBuffer)
            .Producer(new ExecutorId("pad"), FacilityType.MissionDock, null, storage: PadHold, craftHold: 1_000, hangar: Hangar)
            .Transport(new ExecutorId("extractor_out"), ExtractorBuffer, Hold, throughputPerTick: 1_000)
            .Transport(new ExecutorId("reactor_feed"), Hold, ReactorBuffer, throughputPerTick: 1_000)
            .Transport(new ExecutorId("reactor_return"), ReactorBuffer, Hold, throughputPerTick: 1_000)
            .Stratum(new StratumId("rift"), MissionKind.Mining, new[] { new ItemAmount(Miner, 1_000) },
                new[] { new ItemAmount(Rock, 1_000) }, transitTicks: 10, workTicks: 10)
            .Engine();
    }

    /// <summary>The schematics of the draft's metal rows, in step order.</summary>
    private static IReadOnlyList<SchematicId> MetalRecipes(PlanDraft draft) =>
        draft.Steps
            .Select(s => s.Work)
            .OfType<DraftProduce>()
            .Where(p => p.Schematic == Separate || p.Schematic == Synthesize)
            .Select(p => p.Schematic)
            .ToList();

    private static DraftStep MetalRow(PlanDraft draft) =>
        draft.Steps.Single(s => s.Work is DraftProduce p && (p.Schematic == Separate || p.Schematic == Synthesize));

    private static void AddToHold(SimulationEngine engine, ItemId item, long amount)
    {
        var hold = engine.State.Vessel.Storages.Single(s => s.Id == Hold);
        var at = hold.Stock.FindIndex(s => s.Item == item);
        if (at < 0)
        {
            hold.Stock.Add(new StoredItem(item, amount));
        }
        else
        {
            hold.Stock[at] = hold.Stock[at] with { Amount = hold.Stock[at].Amount + amount };
        }
    }

    [Test]
    public void TheFirstRecipeTheHoldCovers_IsChosen()
    {
        var engine = Vessel(rock: 500, gas: 500);

        var draft = PlanDraftEditor.Create(HundredMetal, engine);

        Assert.That(MetalRecipes(draft), Is.EqualTo(new[] { Separate }));
    }

    [Test]
    public void ALaterRecipe_IsChosen_WhenOnlyItIsCovered()
    {
        var engine = Vessel(rock: 499, gas: 500, miner: true);

        var draft = PlanDraftEditor.Create(HundredMetal, engine);

        Assert.That(MetalRecipes(draft), Is.EqualTo(new[] { Synthesize }),
            "rock one short of two runs, gas enough for five, and a miner aboard does not change it");
    }

    [Test]
    public void CoverIsForTheWholeShortfall_NotForOneRun()
    {
        // Rock for one run of the two needed. With a miner aboard nothing is covered and the first
        // recipe stands; with none, the passive source's recipe is chosen, which it would not be if
        // one run's rock counted as cover.
        Assert.That(MetalRecipes(PlanDraftEditor.Create(HundredMetal, Vessel(rock: 250, miner: true))),
            Is.EqualTo(new[] { Separate }));
        Assert.That(MetalRecipes(PlanDraftEditor.Create(HundredMetal, Vessel(rock: 250))),
            Is.EqualTo(new[] { Synthesize }), "one run's rock is not cover for two");
    }

    [Test]
    public void WithNothingCovered_AndNoMiner_ThePassiveSourcesRecipe_IsChosen()
    {
        var engine = Vessel();

        var draft = PlanDraftEditor.Create(HundredMetal, engine);

        Assert.That(MetalRecipes(draft), Is.EqualTo(new[] { Synthesize }));
        Assert.That(MetalRow(draft).Work, Is.EqualTo(new DraftProduce(Synthesize, 5)));
        Assert.That(
            draft.Steps.Select(s => s.Work).OfType<DraftMove>().Where(m => m.Item == Gas),
            Is.EqualTo(new[] { new DraftMove(Gas, 500, Hold, ReactorBuffer) }),
            "the gas leg carries the whole need, which the extractor fills while the order waits");
    }

    [Test]
    public void WithNothingCovered_AndAMiner_TheFirstRecipe_IsChosen()
    {
        var engine = Vessel(miner: true);

        var draft = PlanDraftEditor.Create(HundredMetal, engine);

        Assert.That(MetalRecipes(draft), Is.EqualTo(new[] { Separate }));
    }

    [Test]
    public void StockSpentByAnEarlierRow_IsNotCountedTwice()
    {
        // Each part takes 50 metal: one run of separate (250 rock) or three of synthesize (300 gas).
        // The rock covers the first part's metal only.
        var engine = Vessel(rock: 250, gas: 300);

        var draft = PlanDraftEditor.Create(new ItemAmount(Kit, 1), engine);

        Assert.That(MetalRecipes(draft), Is.EqualTo(new[] { Separate, Synthesize }));
        Assert.That(draft.IsCommittable, Is.True, string.Join("; ", draft.Issues));
    }

    [Test]
    public void ADraftRefreshedAfterTheHoldChanged_ChoosesAgain_WithNoRowTwice()
    {
        var engine = Vessel();
        var draft = PlanDraftEditor.Create(HundredMetal, engine);
        Assert.That(MetalRecipes(draft), Is.EqualTo(new[] { Synthesize }));
        var rowId = MetalRow(draft).Id;

        AddToHold(engine, Rock, 500);
        var refreshed = PlanDraftEditor.Adjust(draft, engine, new WorldRefresh());

        Assert.That(MetalRecipes(refreshed), Is.EqualTo(new[] { Separate }));
        Assert.That(MetalRow(refreshed).Id, Is.EqualTo(rowId), "the row keeps its id, as its key does");
        Assert.That(refreshed.Steps.Select(s => s.Key), Is.Unique);
        Assert.That(refreshed.Steps.Select(s => s.Id), Is.Unique);
        Assert.That(refreshed.Steps.Select(s => s.Work).OfType<DraftMove>().Where(m => m.Item == Gas), Is.Empty,
            "the gas leg went with the recipe that needed it");
        Assert.That(refreshed.IsCommittable, Is.True, string.Join("; ", refreshed.Issues));
    }

    [Test]
    public void ALockedRow_KeepsItsRecipe_OnRefresh()
    {
        var engine = Vessel();
        var draft = PlanDraftEditor.Create(HundredMetal, engine);
        draft = PlanDraftEditor.Adjust(draft, engine, new SetLock(MetalRow(draft).Id, DraftField.Quantity, true));

        AddToHold(engine, Rock, 500);
        var refreshed = PlanDraftEditor.Adjust(draft, engine, new WorldRefresh());

        Assert.That(MetalRecipes(refreshed), Is.EqualTo(new[] { Synthesize }));
    }

    [Test]
    public void ARowWithItsExecutorLocked_KeepsItsRecipe_OnRefresh()
    {
        var engine = Vessel();
        var draft = PlanDraftEditor.Create(HundredMetal, engine);
        var row = MetalRow(draft);
        draft = PlanDraftEditor.Adjust(draft, engine, new SetLock(row.Id, DraftField.Executor, true));

        AddToHold(engine, Rock, 500);
        var refreshed = PlanDraftEditor.Adjust(draft, engine, new WorldRefresh());

        Assert.That(MetalRecipes(refreshed), Is.EqualTo(new[] { Synthesize }),
            "an executor lock pins the recipe as a quantity lock does, though rock now covers separation");
        Assert.That(MetalRow(refreshed).Id, Is.EqualTo(row.Id));
        Assert.That(MetalRow(refreshed).ExecutorLocked, Is.True);
    }

    [Test]
    public void ACommittedOrder_NeverChangesItsRecipe()
    {
        var engine = Vessel();
        var result = engine.Execute(new OrderGoal(HundredMetal));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        var plan = engine.Snapshot.Plans.Single();
        var tasks = plan.SpawnedTasks.Select(id => engine.State.Tasks.Task(id)!.Script.Action).ToList();
        Assert.That(tasks.OfType<Produce>().Select(p => p.Schematic), Is.EqualTo(new[] { Synthesize }));

        AddToHold(engine, Rock, 500);
        engine.Advance(50);

        Assert.That(
            engine.Snapshot.Plans.Single().SpawnedTasks.Select(id => engine.State.Tasks.Task(id)!.Script.Action),
            Is.EqualTo(tasks));
    }

    /// <summary>
    /// On the shipped vessel, a hold holding Scrap and no Matter Mix or Hydrogen: the one recipe for
    /// Basic Metals the hold could pay for is <c>recycle_scrap</c>, and a draft never takes it, because
    /// it is by request only (room programs spec, Decision 9). Chosen by the planner, it would spend
    /// Scrap the player never offered for an order of metal.
    /// </summary>
    [Test]
    public void ABasicMetalsDraft_NeverRecyclesScrap_EvenWhenScrapIsAllTheHoldCanPayWith()
    {
        var recycle = new SchematicId("recycle_scrap");
        var scenario = Shipped.DefaultVessel.WithHoldStock(new[] { new ItemAmount(new ItemId("scrap"), 100_000_000) });
        var engine = SimulationEngine.NewGame(Shipped.Catalog, scenario);
        Assert.That(engine.Catalog.Schematics.Get(recycle).ByRequestOnly, Is.True, "fixture: the shipped recycling");

        var draft = PlanDraftEditor.Create(new ItemAmount(DefaultVessel.BasicMetals, 720_000), engine);

        var recipes = draft.Steps.Select(s => s.Work).OfType<DraftProduce>().Select(p => p.Schematic).ToList();
        Assert.That(recipes, Is.Not.Empty, "fixture: the metal is planned from something");
        Assert.That(recipes, Has.None.EqualTo(recycle));
    }

    /// <summary>
    /// An item whose only recipe is by request is short of material, not locked: the recipe is
    /// unlocked, and what the player lacks is the item itself, which the planner will not make.
    /// <c>LockedSchematic</c> would tell them to unlock a recipe they already have.
    /// </summary>
    [Test]
    public void AnItemMadeOnlyByRequest_ReadsAsAMaterialShortage_NotALockedRecipe()
    {
        var scrap = new ItemId("scrap");
        var engine = new WorldBuilder()
            .Item(scrap)
            .Item(Metal)
            .Storage(Hold, StorageArchetype.FullHold, new ItemAmount(scrap, 10_000))
            .Storage(ReactorBuffer)
            .Schematic(new SchematicId("recycle"), new ItemAmount(Metal, 90), FacilityType.MatterReactor,
                byRequestOnly: true, inputs: new ItemAmount(scrap, 100))
            .Producer(Reactor, FacilityType.MatterReactor, null, storage: ReactorBuffer)
            .Transport(new ExecutorId("reactor_feed"), Hold, ReactorBuffer, throughputPerTick: 1_000)
            .Transport(new ExecutorId("reactor_return"), ReactorBuffer, Hold, throughputPerTick: 1_000)
            .Engine();

        var draft = PlanDraftEditor.Create(HundredMetal, engine);

        Assert.That(draft.Steps.Select(s => s.Work).OfType<DraftProduce>(), Is.Empty, "the recycling is never planned");
        Assert.That(
            draft.Issues.Where(i => i.Item == Metal).Select(i => i.Kind).ToList(),
            Is.EqualTo(new[] { DraftIssueKind.MaterialShortage, DraftIssueKind.GoalShortfall }),
            "short of metal, and so short of the goal; never a locked recipe");
    }
}
