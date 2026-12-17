using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The economy's aims, held on the shipped content (<c>docs/Dimenship Balance.md</c>, "What the numbers
/// are for"; <c>docs/superpowers/specs/2026-12-16-kilogram-economy-design.md</c>, "Tests that pin the
/// balance"). Each plays the real opening through <see cref="SimulationEngine.Execute"/> and
/// <see cref="SimulationEngine.Advance"/>, as the player would, rather than adding prices up, because a
/// price that adds up and cannot be fed through a buffer, or is planned on the wrong recipe, is the
/// failure these exist to catch.
/// <para>
/// A failure here is a wrong number in content or a fault in the kernel. It is never answered by
/// moving a price until the test passes: the balance document says why each price is what it is, and
/// a retune changes that document and these tests in one commit.
/// </para>
/// </summary>
public class ShippedBalanceTests
{
    /// <summary>How long an order that should not finish is given to prove it does not.</summary>
    private const long NotInAnHour = Units.TicksPerHour;

    [Test]
    public void TheOpeningStock_PaysForOnePadAndOneMiner_AndNotForAnEvidenceBot()
    {
        var engine = Shipped.Engine();

        ShippedPads.Build(engine, DefaultVessel.DockA);
        ShippedPads.AssembleBot(engine, DefaultVessel.ExtractionBot);
        engine.Advance(1);

        Assert.That(engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.BasicMetals), Is.Zero,
            "the pad and the miner take every kilogram of the opening metal");
        Assert.That(engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.MatterMix), Is.EqualTo(1_000_000),
            "and leave 1,000 kg of rock, which a second miner can use after the first trip");

        Order(engine, DefaultVessel.EvidenceBot);
        Assert.That(Finishes(engine, DefaultVessel.EvidenceBot, 1_000, NotInAnHour), Is.False,
            "an evidence bot needs a trip: its Technical Materials are 7,000 kg of rock");
    }

    [Test]
    public void OneRiftTrip_PaysForTheEvidenceBot_AndNotForASecond()
    {
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);
        ShippedPads.AssembleBot(engine, DefaultVessel.ExtractionBot);

        FlyToTheRiftAndUnload(engine);

        Order(engine, DefaultVessel.EvidenceBot);
        Assert.That(Finishes(engine, DefaultVessel.EvidenceBot, 1_000, NotInAnHour), Is.True,
            "one trip's 8,000 kg and the 1,000 kg left over pay for the evidence bot's 7,500");

        Order(engine, DefaultVessel.EvidenceBot);
        Assert.That(Finishes(engine, DefaultVessel.EvidenceBot, 2_000, NotInAnHour), Is.False,
            "and the 1,500 kg left do not pay for a second");
    }

    [Test]
    public void TheUnfinishedOpening_PaysForOnePadAndOneMiner_AndNothingElse()
    {
        var engine = SimulationEngine.NewGame(Shipped.Catalog, Shipped.Unfinished);

        ShippedPads.Build(engine, DefaultVessel.DockA);
        ShippedPads.AssembleBot(engine, DefaultVessel.ExtractionBot);
        engine.Advance(1);

        Assert.That(engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.BasicMetals), Is.Zero);
        Assert.That(engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.MatterMix), Is.Zero);
        Assert.That(engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.Hydrogen), Is.GreaterThanOrEqualTo(1_500_000),
            "the hydrogen for one miner more is untouched, and the extractor has added to it");
    }

    [Test]
    public void AFirstSpace_CostsAboutThreeRiftTrips()
    {
        var catalog = Shipped.Catalog;
        var unfinished = Shipped.Unfinished.Unfinished!;
        var rift = catalog.Stratum(DefaultVessel.ShallowRift)!;
        var trip = rift.Yields.Single(y => y.Item == DefaultVessel.MatterMix).Quantity;

        var rock = InMatterMix(catalog, unfinished.Material, Fraction.Of(unfinished.Prices[0]));

        // between 2.5 and 3.5 trips: 2 x rock >= 5 x trip and 2 x rock <= 7 x trip
        TestContext.Out.WriteLine($"first space: {rock.Numerator}/{rock.Denominator} milli-units of Matter Mix, one trip {trip}");
        Assert.That(rock.Numerator * 2, Is.GreaterThanOrEqualTo(trip * 5 * rock.Denominator), "under two and a half trips");
        Assert.That(rock.Numerator * 2, Is.LessThanOrEqualTo(trip * 7 * rock.Denominator), "over three and a half trips");
    }

    [Test]
    public void WithAPadAndNothingElse_OneOrder_MakesAMiner_In75To90GameMinutes()
    {
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);
        foreach (var storage in new[] { DefaultVessel.ResourceStorage, DefaultVessel.ExtractorBuffer })
        {
            engine.State.Vessel.Storages.Single(s => s.Id == storage).Stock.Clear();
        }

        engine.Advance(1);
        var ordered = engine.State.Clock.Tick;

        Order(engine, DefaultVessel.ExtractionBot);
        Assert.That(Finishes(engine, DefaultVessel.ExtractionBot, 1_000, 2 * Units.TicksPerHour), Is.True,
            "a vessel with no metal, no rock and no miner still gets one, from hydrogen");
        var took = engine.State.Clock.Tick - ordered;

        TestContext.Out.WriteLine($"the miner was in the hangar {took} ticks after the order");
        Assert.That(took, Is.InRange(75 * Units.TicksPerMinute, 90 * Units.TicksPerMinute));
    }

    /// <summary>
    /// A bulkhead lost its hardening (room programs spec, Decision 8): one factory run of metal and
    /// components, still about 820 kg, so a slot's price in Rift trips did not move with it.
    /// </summary>
    [Test]
    public void ABulkhead_IsOneFactoryRecipe_AndStillWeighsAbout820Kilograms()
    {
        var recipe = Shipped.Catalog.Schematics.Get(new("assemble_bulkheads"));
        Assert.That(recipe.Inputs, Is.EqualTo(new[]
        {
            new ItemAmount(DefaultVessel.BasicMetals, 800_000), new ItemAmount(DefaultVessel.Component, 4_000),
        }));
        Assert.That(recipe.RequiredFacilityType, Is.EqualTo(FacilityType.Factory));
        Assert.That(recipe.EffortPerRun, Is.EqualTo(new WorkAmount(800)));
        Assert.That(recipe.Inputs.Sum(i => Shipped.Catalog.Item(i.Item)!.WeightOf(i.Quantity)), Is.EqualTo(820_000));
    }

    [Test]
    public void EverySchematic_FitsTheBufferOfEveryFacilityThatRunsIt()
    {
        var catalog = Shipped.Catalog;
        var vessel = Shipped.DefaultVessel;

        foreach (var facility in vessel.Facilities)
        {
            var archetype = catalog.Facility(facility.Archetype)!;
            var buffer = catalog.Storage(vessel.Storages.Single(s => s.Id == facility.LocalStorage).Archetype)!;
            Assert.That(archetype.BufferPermille, Is.EqualTo(buffer.CapacityPermille),
                $"{facility.Id}: the buffer's size is written twice and the two agree");

            foreach (var schematic in catalog.Schematics.All.Where(s => s.RequiredFacilityType == archetype.Type))
            {
                var permille = schematic.Inputs.Append(schematic.Output).Sum(a => PermilleOfAHold(catalog, a));
                Assert.That(permille, Is.LessThanOrEqualTo(buffer.CapacityPermille),
                    $"{facility.Id} cannot hold one run of {schematic.Id} beside its output: {permille} permille");
            }
        }
    }

    private static long PermilleOfAHold(ContentCatalog catalog, ItemAmount amount)
    {
        var hold = catalog.Item(amount.Item)!.HoldCapacity;
        return (amount.Quantity * 1_000 + hold - 1) / hold;
    }

    private static void Order(SimulationEngine engine, ItemId bot)
    {
        var order = RecipeOrder.For(engine.Catalog, Shipped.DefaultVessel, bot)!.Order;
        var result = engine.Execute(order);
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
    }

    /// <summary>Advances until the hangar holds <paramref name="count"/> of the bot free, or the time is up.</summary>
    private static bool Finishes(SimulationEngine engine, ItemId bot, long count, long within)
    {
        var until = engine.State.Clock.Tick + within;
        while (engine.State.Clock.Tick < until)
        {
            if (engine.Free(DefaultVessel.Hangar, bot) >= count)
            {
                return true;
            }

            engine.Advance(1);
        }

        return engine.Free(DefaultVessel.Hangar, bot) >= count;
    }

    private static void FlyToTheRiftAndUnload(SimulationEngine engine)
    {
        var launch = engine.Execute(new LaunchExpedition(DefaultVessel.DockA, DefaultVessel.ShallowRift));
        Assert.That(launch, Is.InstanceOf<CommandAccepted>(), (launch as CommandRefused)?.Reason);
        ShippedPads.AdvanceUntil(engine, () => engine.State.Missions.Missions.Single().Phase == MissionPhase.Delivered);

        var landed = engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix);
        Assert.That(landed, Is.EqualTo(8_000_000), "a Rift trip brings 8,000 kg");
        var home = engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.MatterMix) + landed;
        foreach (var task in PadCargo.Unload(engine.Snapshot, Shipped.DefaultVessel, DefaultVessel.DockAHold))
        {
            Assert.That(engine.Execute(task), Is.InstanceOf<CommandAccepted>());
        }

        ShippedPads.AdvanceUntil(engine, () => engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.MatterMix) == home);
    }

    /// <summary>
    /// What <paramref name="amount"/> of an item costs in Matter Mix, by the first recipe for each item
    /// in declaration order, as the planner chooses when the hold can pay; fractions of a run are kept,
    /// because a price is an average and not an order.
    /// </summary>
    private static Fraction InMatterMix(ContentCatalog catalog, ItemId item, Fraction amount)
    {
        if (item == DefaultVessel.MatterMix)
        {
            return amount;
        }

        var recipe = catalog.Schematics.ForOutput(item)[0];
        var runs = amount.Over(recipe.Output.Quantity);
        var total = Fraction.Of(0);
        foreach (var input in recipe.Inputs)
        {
            total = total.Plus(InMatterMix(catalog, input.Item, runs.Times(input.Quantity)));
        }

        return total;
    }

    /// <summary>An exact fraction, so a price walked back through a chain of recipes loses nothing to rounding.</summary>
    private readonly record struct Fraction(long Numerator, long Denominator)
    {
        public static Fraction Of(long whole) => new(whole, 1);

        public Fraction Times(long factor) => Reduce(Numerator * factor, Denominator);

        public Fraction Over(long divisor) => Reduce(Numerator, Denominator * divisor);

        public Fraction Plus(Fraction other) =>
            Reduce(Numerator * other.Denominator + other.Numerator * Denominator, Denominator * other.Denominator);

        private static Fraction Reduce(long numerator, long denominator)
        {
            var gcd = Gcd(Math.Abs(numerator), denominator);
            return gcd == 0 ? new Fraction(0, 1) : new Fraction(numerator / gcd, denominator / gcd);
        }

        private static long Gcd(long a, long b) => b == 0 ? a : Gcd(b, a % b);
    }
}
