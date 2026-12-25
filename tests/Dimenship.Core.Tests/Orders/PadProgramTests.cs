using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Programs;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;
using static Dimenship.Core.Tests.Content.DefaultVessel;
using static Dimenship.Core.Tests.Orders.OrderEngine;

namespace Dimenship.Core.Tests.Orders;

/// <summary>
/// A Launch Pad's program at work (facility programs spec, Decision 6): its one action is the UNLOAD the player
/// presses, taken by the same hauls and under the same conditions. The shipped program has no rules, so nothing
/// moves until the player presses or writes the one the tutorial will ask for.
/// </summary>
public class PadProgramTests
{
    private const long Kg = 1_000;

    /// <summary>Launch Pad 1 built, with this much Matter Mix in its hold and this much in storage, which holds 200,000 kg of it.</summary>
    private static SimulationEngine PadHolding(long onPad, long inStorage)
    {
        var state = ScenarioSeeder.Seed(Shipped.Catalog, Shipped.ReadyHull.WithHoldStock(new[] { new ItemAmount(MatterMix, inStorage) }));
        state.Vessel.Facilities.Single(f => f.Id == DockA).Built = true;
        if (onPad > 0)
        {
            state.Vessel.Storages.Single(s => s.Id == DockAHold).Stock.Add(new StoredItem(MatterMix, onPad));
        }

        return new SimulationEngine(Shipped.Catalog, state);
    }

    private static void UnloadsBelow80(SimulationEngine engine) =>
        Run(engine, DockA, "Unload below 80", SpecPrograms.UnloadBelow80.Rules.ToArray());

    [Test]
    public void ALandedCraftsYield_ReachesStorage_WithNoCommand()
    {
        var engine = PadHolding(onPad: 0, inStorage: 1_000 * Kg);
        Roster.Put(engine.State, Shipped.Catalog, Hangar, ExtractionBot, 1);
        UnloadsBelow80(engine);
        Assert.That(engine.Execute(new LaunchExpedition(DockA, ShallowRift)), Is.TypeOf<CommandAccepted>());

        new MaterialLedger(engine).AdvanceUntil(() => InHold(engine, MatterMix) == 9_000 * Kg, 600, "the yield is in storage");

        Assert.That(engine.Available(DockAHold, MatterMix), Is.Zero);
    }

    [Test]
    public void AtEightyPercent_NothingIsSent_UntilStorageIsBelowIt()
    {
        var engine = PadHolding(onPad: 1_000 * Kg, inStorage: 160_000 * Kg);
        UnloadsBelow80(engine);
        var ledger = new MaterialLedger(engine);

        ledger.Advance(50);
        Assert.That(Hauls(engine, HaulPurpose.Unload), Is.Empty);

        Assert.That(engine.Execute(new EjectStock(MatterMix, 2_000 * Kg)), Is.TypeOf<CommandAccepted>());
        ledger.Rebase();
        ledger.AdvanceUntil(() => engine.Available(DockAHold, MatterMix) == 0 && Hauls(engine, HaulPurpose.Unload).Count == 0, 100, "the pad is empty");
        Assert.That(InHold(engine, MatterMix), Is.EqualTo(159_000 * Kg));
    }

    /// <summary>
    /// The question the campaign's first lesson asks (demo teaches the miners spec, Decision 1), and it is the pad's own
    /// hold it reads: storage is empty of the ore here, so <c>if storage has Matter Mix</c> would leave the cargo standing.
    /// </summary>
    [Test]
    public void APadAsksWhetherItCarriesCargo_AndReadsItsOwnHold()
    {
        var engine = PadHolding(onPad: 1_000 * Kg, inStorage: 0);
        Run(engine, DockA, "Unload cargo", new ProgramRule("Unload", new RuleStep[]
        {
            new Branch(new FactHolds(Fact.CarriesCargo), new RuleStep[] { new UnloadThis() }, null),
        }));

        new MaterialLedger(engine).AdvanceUntil(() => InHold(engine, MatterMix) == 1_000 * Kg, 100, "the cargo is in storage");
    }

    [Test]
    public void APadAlreadyUnloading_GetsNoSecondHaul()
    {
        var engine = PadHolding(onPad: 5_000 * Kg, inStorage: 0);
        UnloadsBelow80(engine);

        engine.Advance(1);
        var haul = Hauls(engine, HaulPurpose.Unload).Single();
        engine.Advance(1);

        Assert.That(Hauls(engine, HaulPurpose.Unload), Is.EqualTo(new[] { haul }));
        Assert.That(((CommandRefused)engine.Execute(new UnloadPad(DockA))).Reason, Is.EqualTo("'Launch Pad 1' is being unloaded already."));
    }

    [Test]
    public void WithTheShippedProgram_NothingMoves_UntilThePlayerUnloads()
    {
        var engine = PadHolding(onPad: 1_000 * Kg, inStorage: 0);

        engine.Advance(50);
        Assert.That(engine.Available(DockAHold, MatterMix), Is.EqualTo(1_000 * Kg));

        Assert.That(engine.Execute(new UnloadPad(DockA)), Is.TypeOf<CommandAccepted>());
        engine.Advance(50);
        Assert.That(InHold(engine, MatterMix), Is.EqualTo(1_000 * Kg));
    }

    /// <summary>A rule cannot do what the press is refused, and a refused rule is not a fault.</summary>
    [Test]
    public void WithNoLineHome_TheProgramDoesNothing()
    {
        var engine = PadHolding(onPad: 1_000 * Kg, inStorage: 0);
        engine.State.Vessel.Transports.Single(t => t.Id == DockAReturn).Built = false;
        UnloadsBelow80(engine);

        engine.Advance(5);

        Assert.That(engine.Available(DockAHold, MatterMix), Is.EqualTo(1_000 * Kg));
    }
}
