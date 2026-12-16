using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// <see cref="EmergencySynthesis"/> on the shipped unfinished vessel: the reactor's way back when
/// the opening metals are misspent and there is no Matter Mix to separate
/// (<c>docs/superpowers/specs/2026-12-15-unfinished-vessel-design.md</c>, Decision 7).
/// </summary>
public class EmergencySynthesisTests
{
    private static readonly StorageId Hold = DefaultVessel.ResourceStorage;

    private static SimulationEngine Unfinished() => SimulationEngine.NewGame(Shipped.Catalog, Shipped.Unfinished);

    private static EmergencySynthesis? For(SimulationEngine engine, ExecutorId reactor) =>
        EmergencySynthesis.For(Shipped.Catalog, Shipped.Unfinished, engine.Snapshot, reactor);

    private static ItemStock StockOf(SimulationEngine engine, StorageId storage, ItemId item) =>
        engine.Snapshot.Storages.Single(s => s.Id == storage).Items.Single(i => i.Id == item);

    private static long FreeIn(SimulationEngine engine, StorageId storage, ItemId item)
    {
        var stock = StockOf(engine, storage, item);
        return stock.Amount - stock.Held;
    }

    /// <summary>Sets the hold's stock of one item, then lets one tick rebuild the snapshot.</summary>
    private static void SetHold(SimulationEngine engine, ItemId item, long amount)
    {
        var hold = engine.State.Vessel.Storages.Single(s => s.Id == Hold);
        hold.Stock.RemoveAll(s => s.Item == item);
        if (amount > 0)
        {
            hold.Stock.Add(new StoredItem(item, amount));
        }

        engine.Advance(1);
    }

    private static PlanId Accept(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return ((CommandAccepted)result).Plan!.Value;
    }

    [Test]
    public void TheOpeningHold_OffersOneMinersWorth()
    {
        var synthesis = For(Unfinished(), DefaultVessel.ReactorA)!;

        Assert.That(synthesis, Is.Not.Null);
        Assert.That(synthesis.Takes, Is.EqualTo(new ItemAmount(DefaultVessel.Hydrogen, 15_000)));
        Assert.That(synthesis.Makes, Is.EqualTo(new ItemAmount(DefaultVessel.BasicMetals, 2_000)));
        Assert.That(synthesis.Order, Is.Not.Null);
        Assert.That(synthesis.UnderWay, Is.False);
        Assert.That(synthesis.Reason, Is.EqualTo(SynthesisReason.Available));
        Assert.That(synthesis.PerRun, Is.EqualTo(new ItemAmount(DefaultVessel.Hydrogen, 1_500)));
    }

    [Test]
    public void TheOrder_CarriesTheHydrogenIn_Synthesizes_AndCarriesTheMetalsHome()
    {
        var plan = For(Unfinished(), DefaultVessel.ReactorA)!.Order!.Plan;

        Assert.That(plan.Goal, Is.EqualTo(new ItemAmount(DefaultVessel.BasicMetals, 2_000)));
        Assert.That(plan.Destination, Is.Null);
        Assert.That(plan.Unplannable, Is.Empty);
        Assert.That(plan.Tasks.Select(t => (t.Script.Action, t.Executor)), Is.EqualTo(new (TaskAction, ExecutorId)[]
        {
            (new Transfer(DefaultVessel.Hydrogen, 15_000, Hold, DefaultVessel.ReactorABuffer), DefaultVessel.ReactorAFeed),
            (new Produce(DefaultVessel.SynthesizeBasic, 10), DefaultVessel.ReactorA),
            (new Transfer(DefaultVessel.BasicMetals, 2_000, DefaultVessel.ReactorABuffer, Hold), DefaultVessel.ReactorAReturn),
        }));
        Assert.That(plan.Tasks.All(t => t.Script.Conditions.Count == 0), Is.True);
    }

    [Test]
    public void MisspentMetals_AreRecovered_ThroughTheButtonAlone()
    {
        var engine = Unfinished();
        var catalog = Shipped.Catalog;
        var scenario = Shipped.Unfinished;
        var handQueuedAtStart = PlanlessTasks(engine);

        // Every opening metal goes into components, which is the misspend the button exists for.
        Accept(engine, new OrderGoal(new ItemAmount(DefaultVessel.Component, 1_200)));
        Assume.That(FreeIn(engine, Hold, DefaultVessel.BasicMetals), Is.Zero);

        var dock = engine.Snapshot.Executors.Single(e => e.Id == DefaultVessel.DockA);
        var dockArchetype = catalog.Facility(
            engine.State.Vessel.Facilities.Single(f => f.Id == DefaultVessel.DockA).Archetype)!;
        var build = ConstructionOrder.For(dockArchetype, DefaultVessel.DockA, dock.LocalStorage)!;
        var miner = RecipeOrder.For(catalog, scenario, DefaultVessel.ExtractionBot)!;
        var unitCost = catalog.Schematics.Get(DefaultVessel.AssembleDockUnit).Inputs.Single().Quantity;
        var minerCost = miner.Recipe.Inputs.Single().Quantity;

        PlanId? padPlan = null;
        PlanId? minerPlan = null;
        var synthesisOrders = 0;
        var bound = Units.TicksPerHour * 3;
        for (var tick = 0L; tick < bound; tick++)
        {
            if (For(engine, DefaultVessel.ReactorA)?.Order is { } order)
            {
                Accept(engine, order);
                synthesisOrders++;
            }

            // The pad and the miner are ordered only from metals free in the hold, so neither order
            // is planned through separate_basic and left waiting on Matter Mix that never comes.
            var free = FreeIn(engine, Hold, DefaultVessel.BasicMetals);
            if (padPlan is null && free >= unitCost)
            {
                padPlan = Accept(engine, new OrderGoal(build.Goal, build.Destination, build.Slot));
                free -= unitCost;
            }

            if (minerPlan is null && free >= minerCost)
            {
                minerPlan = Accept(engine, miner.Order);
            }

            Assert.That(engine.ClaimInvariantViolations(), Is.Empty, $"at tick {engine.Snapshot.Tick}");

            if (Recovered(engine))
            {
                break;
            }

            engine.Advance(1);
        }

        Assert.That(Recovered(engine), Is.True,
            $"no built Pad 1 and free miner within {bound} ticks ({synthesisOrders} synthesis orders committed)");
        Assert.That(synthesisOrders, Is.GreaterThanOrEqualTo(1));
        Assert.That(PlanlessTasks(engine), Is.SubsetOf(handQueuedAtStart), "nothing was queued by hand");
    }

    /// <summary>Pad 1 stands and a miner is in the hangar, free and no plan's.</summary>
    private static bool Recovered(SimulationEngine engine) =>
        engine.Snapshot.Executors.Single(e => e.Id == DefaultVessel.DockA).Built
        && FreeIn(engine, DefaultVessel.Hangar, DefaultVessel.ExtractionBot) >= SimulationEngine.WholeConstructionUnit;

    /// <summary>Every task no plan spawned: the scenario's own standing transfer, and anything queued by hand.</summary>
    private static IReadOnlyList<TaskId> PlanlessTasks(SimulationEngine engine)
    {
        var spawned = engine.Snapshot.Plans.SelectMany(p => p.SpawnedTasks).ToHashSet();
        return engine.Snapshot.Tasks.Select(t => t.Id).Where(id => !spawned.Contains(id)).ToList();
    }

    [Test]
    public void PressedTwice_OrdersOnce()
    {
        var engine = Unfinished();
        Accept(engine, For(engine, DefaultVessel.ReactorA)!.Order!);

        var again = For(engine, DefaultVessel.ReactorA)!;

        Assert.That(again.Order, Is.Null, "a second press would order a second synthesis");
        Assert.That(again.UnderWay, Is.True);
        Assert.That(again.Reason, Is.EqualTo(SynthesisReason.UnderWay),
            "under way, though the hydrogen it claimed leaves the hold short of a run");
    }

    [Test]
    public void WithNoBuiltLineToTheReactor_TheReasonIsTheLine()
    {
        var engine = Unfinished();
        engine.State.Vessel.Transports.Single(t => t.Id == DefaultVessel.ReactorAFeed).Built = false;
        engine.Advance(1);

        var synthesis = For(engine, DefaultVessel.ReactorA)!;

        Assert.That(synthesis.Order, Is.Null);
        Assert.That(synthesis.Takes, Is.EqualTo(new ItemAmount(DefaultVessel.Hydrogen, 15_000)), "the hold covers a run");
        Assert.That(synthesis.Reason, Is.EqualTo(SynthesisReason.LineNotBuilt));
    }

    [Test]
    public void ShortOfOneRun_OffersNoOrder()
    {
        var engine = Unfinished();
        SetHold(engine, DefaultVessel.Hydrogen, 1_499);

        var synthesis = For(engine, DefaultVessel.ReactorA)!;

        Assert.That(synthesis, Is.Not.Null, "the reactor still has the button, disabled");
        Assert.That(synthesis.Order, Is.Null);
        Assert.That(synthesis.Takes, Is.EqualTo(new ItemAmount(DefaultVessel.Hydrogen, 0)));
        Assert.That(synthesis.Makes, Is.EqualTo(new ItemAmount(DefaultVessel.BasicMetals, 0)));
        Assert.That(synthesis.UnderWay, Is.False);
        Assert.That(synthesis.Reason, Is.EqualTo(SynthesisReason.ShortOfARun));
        Assert.That(synthesis.PerRun, Is.EqualTo(new ItemAmount(DefaultVessel.Hydrogen, 1_500)),
            "what one run needs, which the disabled button says it is waiting for");
    }

    [Test]
    public void TheTarget_IsCutToWhatTheFreeHydrogenCovers()
    {
        var engine = Unfinished();
        SetHold(engine, DefaultVessel.Hydrogen, 4_600);

        var synthesis = For(engine, DefaultVessel.ReactorA)!;

        Assert.That(synthesis.Takes, Is.EqualTo(new ItemAmount(DefaultVessel.Hydrogen, 4_500)));
        Assert.That(synthesis.Makes, Is.EqualTo(new ItemAmount(DefaultVessel.BasicMetals, 600)));
        Assert.That(synthesis.Order!.Plan.Tasks[1].Script.Action, Is.EqualTo(new Produce(DefaultVessel.SynthesizeBasic, 3)));
    }

    [Test]
    public void WithMatterMixAboard_ThereIsNoButton()
    {
        var engine = Unfinished();
        SetHold(engine, DefaultVessel.MatterMix, 1);

        Assert.That(For(engine, DefaultVessel.ReactorA), Is.Null);
    }

    [Test]
    public void AnUnbuiltReactor_HasNoButton()
    {
        var engine = Unfinished();
        Assume.That(engine.Snapshot.Executors.Single(e => e.Id == DefaultVessel.ReactorB).Built, Is.False);

        Assert.That(For(engine, DefaultVessel.ReactorB), Is.Null);
    }

    [Test]
    public void AnotherFacility_HasNoButton()
    {
        Assert.That(For(Unfinished(), DefaultVessel.FactoryA), Is.Null);
    }

    [Test]
    public void AMinerCanBeRemade_FromTheExtractorAlone()
    {
        var engine = Unfinished();
        engine.State.Vessel.Storages.Single(s => s.Id == Hold).Stock.Clear();

        // The spec's 3,750 ticks is the extractor's work alone, 62.5 runs of 60 ticks. The hold sees
        // whole runs carried home: 62 runs make 14,880, so the 63rd must finish (tick 3,780), and the
        // 120 still wanted take 24 ticks at the output line's 5 a tick and 2 more down its belt, which
        // is tick 3,806. The bound leaves a few ticks over that, about an hour and four minutes.
        engine.Advance(3_810);

        Assert.That(StockOf(engine, Hold, DefaultVessel.Hydrogen).Amount, Is.GreaterThanOrEqualTo(15_000));
        var synthesis = For(engine, DefaultVessel.ReactorA)!;
        Assert.That(synthesis.Takes, Is.EqualTo(new ItemAmount(DefaultVessel.Hydrogen, 15_000)));
        Assert.That(synthesis.Order, Is.Not.Null);
    }
}
