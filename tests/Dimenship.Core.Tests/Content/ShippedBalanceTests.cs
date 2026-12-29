using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The economy's aims, held on the shipped content (<c>docs/design/balance.md</c>, "What the numbers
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
        ShippedPads.AssembleBot(engine, DefaultVessel.Hauler);
        engine.Advance(1);

        Assert.That(engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.BasicMetals), Is.Zero,
            "the pad and the miner take every kilogram of the opening metal");
        Assert.That(engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.MatterMix), Is.EqualTo(1_000_000),
            "and leave 1,000 kg of rock, which a second miner can use after the first trip");

        Order(engine, DefaultVessel.Surveyor);
        Assert.That(Finishes(engine, DefaultVessel.Surveyor, 1_000, NotInAnHour), Is.False,
            "an evidence bot needs a trip: its Technical Materials are 7,000 kg of rock");
    }

    [Test]
    public void OneRiftTrip_PaysForTheEvidenceBot_AndNotForASecond()
    {
        var engine = Shipped.Engine();
        ShippedPads.Build(engine, DefaultVessel.DockA);
        ShippedPads.AssembleBot(engine, DefaultVessel.Hauler);

        FlyToTheRiftAndUnload(engine);

        Order(engine, DefaultVessel.Surveyor);
        Assert.That(Finishes(engine, DefaultVessel.Surveyor, 1_000, NotInAnHour), Is.True,
            "one trip's 8,000 kg and the 1,000 kg left over pay for the evidence bot's 7,500");

        Order(engine, DefaultVessel.Surveyor);
        Assert.That(Finishes(engine, DefaultVessel.Surveyor, 2_000, NotInAnHour), Is.False,
            "and the 1,500 kg left do not pay for a second");
    }

    [Test]
    public void AFirstSpace_CostsAboutThreeRiftTrips()
    {
        var catalog = Shipped.Catalog;
        var unfinished = Shipped.DefaultVessel.Unfinished!;
        var rift = catalog.Stratum(DefaultVessel.ShallowRift)!;
        // A trip lands the most the craft's hold carries home: the field holds twice that.
        var dock = catalog.Facility(new FacilityArchetypeId("mission_dock"));
        var trip = SiteWork.MostYields(rift, dock).Single(y => y.Item == DefaultVessel.MatterMix).Quantity;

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

        Order(engine, DefaultVessel.Hauler);
        Assert.That(Finishes(engine, DefaultVessel.Hauler, 1_000, 2 * Units.TicksPerHour), Is.True,
            "a vessel with no metal, no rock and no miner still gets one, from void dust");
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
        Assert.That(recipe.Energy, Is.EqualTo(new EnergyAmount(2_400)));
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

            var bots = catalog.Purposes.SelectMany(p => p.BasicSets).Select(set => JobRecipe.Of(catalog, new Assemble(new BotDesign(set, null))));
            foreach (var schematic in catalog.Schematics.All.Concat(bots).Where(s => s.RequiredFacilityType == archetype.Type))
            {
                var full = archetype.Run!.Value.Of(schematic).FullRun;
                var permille = schematic.Inputs.Append(schematic.Output).Sum(a => PermilleOfAHold(catalog, a with { Quantity = a.Quantity * full }));
                Assert.That(permille, Is.LessThanOrEqualTo(buffer.CapacityPermille),
                    $"{facility.Id} cannot hold one full run of {schematic.Id} beside its output: {permille} permille");
            }
        }
    }

    /// <summary>
    /// Decision 2's table (batch size spec), as the machines and the recipes work it out: what a full run makes and takes, and how
    /// long it is. No recipe says any of it, so an energy mistyped by a nought would only show as a factory ten times as fast.
    /// </summary>
    [TestCase("press_components", 16_000, 8, "basic_metals 80000")]
    [TestCase("assemble_modules", 4_000, 8, "component 16000, technical_materials 1000")]
    [TestCase("assemble_frames", 1_000, 8, "module 4000")]
    [TestCase("assemble_bulkheads", 1_000, 8, "basic_metals 800000, component 4000")]
    [TestCase("assemble_dock_unit", 1_000, 16, "basic_metals 6000000")]
    [TestCase("assemble_reactor_unit", 1_000, 16, "basic_metals 8000000")]
    [TestCase("assemble_factory_unit", 1_000, 16, "basic_metals 10000000")]
    [TestCase("separate_basic", 50_000, 8, "matter_mix 250000")]
    [TestCase("separate_technical", 1_250, 8, "matter_mix 250000")]
    [TestCase("synthesize_basic", 5_000, 8, "hydrogen 25000")]
    [TestCase("recycle_scrap", 72_000, 8, "scrap 80000")]
    [TestCase("extract_hydrogen", 20_000, 60, "")]
    public void EveryFullRunThatShips_IsTheTableInTheSpec(string id, long makes, long ticks, string takes)
    {
        var recipe = Shipped.Catalog.Schematics.Get(new(id));
        var shape = Shipped.Catalog.Facilities.First(f => f.Type == recipe.RequiredFacilityType).Run!.Value.Of(recipe);

        Assert.Multiple(() =>
        {
            Assert.That(shape.FullRun * recipe.Output.Quantity, Is.EqualTo(makes));
            Assert.That(shape.TicksOf(shape.FullRun), Is.EqualTo(ticks));
            Assert.That(string.Join(", ", recipe.Inputs.Select(i => $"{i.Item} {i.Quantity * shape.FullRun}")), Is.EqualTo(takes));
        });
    }

    /// <summary>Every recipe that ships has a row in the table above, so one added without is seen.</summary>
    [Test]
    public void EveryRecipeThatShips_HasItsRow() => Assert.That(Shipped.Catalog.Schematics.All, Has.Count.EqualTo(12));

    /// <summary>
    /// What a thing costs, whoever makes how much of it at a time: energy, and each input, for so much of the product. Written as
    /// the run of old, whose prices these are, because a recipe written for one lot must cost what it did.
    /// </summary>
    [TestCase("press_components", 16_000, 2_400, "basic_metals 80000")]
    [TestCase("assemble_modules", 4_000, 2_400, "component 16000, technical_materials 1000")]
    [TestCase("separate_basic", 50_000, 2_400, "matter_mix 250000")]
    [TestCase("separate_technical", 1_250, 2_400, "matter_mix 250000")]
    [TestCase("synthesize_basic", 20_000, 9_600, "hydrogen 100000")]
    [TestCase("recycle_scrap", 72_000, 2_400, "scrap 80000")]
    public void EveryPriceAndYield_IsWhatItWas(string id, long makes, long energy, string takes)
    {
        var recipe = Shipped.Catalog.Schematics.Get(new(id));
        var lots = recipe.LotsFor(makes);

        Assert.Multiple(() =>
        {
            Assert.That(lots * recipe.Output.Quantity, Is.EqualTo(makes));
            Assert.That(lots * recipe.Energy.Value, Is.EqualTo(energy));
            Assert.That(string.Join(", ", recipe.Inputs.Select(i => $"{i.Item} {i.Quantity * lots}")), Is.EqualTo(takes));
        });
    }

    private static long PermilleOfAHold(ContentCatalog catalog, ItemAmount amount)
    {
        var hold = catalog.Item(amount.Item)!.HoldCapacity;
        return (amount.Quantity * 1_000 + hold - 1) / hold;
    }

    private static void Order(SimulationEngine engine, ItemId bot)
    {
        var order = BotOrder.New(engine.Snapshot, new BotDesign(Shipped.BasicSet(bot), null));
        var result = engine.Execute(new PlaceOrder(engine.PlanOrder(order)));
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
        var launch = engine.Execute(Launches.Of(engine, DefaultVessel.DockA, DefaultVessel.ShallowRift));
        Assert.That(launch, Is.InstanceOf<CommandAccepted>(), (launch as CommandRefused)?.Reason);
        ShippedPads.AdvanceUntil(engine, () => engine.State.Missions.Missions.Single().Phase == MissionPhase.Delivered);

        var landed = engine.Available(DefaultVessel.DockAHold, DefaultVessel.MatterMix);
        Assert.That(landed, Is.EqualTo(8_000_000), "a Rift trip brings 8,000 kg");
        var home = engine.Available(DefaultVessel.ResourceStorage, DefaultVessel.MatterMix) + landed;
        Assert.That(engine.Execute(PadCargo.UnloadCommand(engine.Snapshot, DefaultVessel.DockA)!), Is.InstanceOf<CommandAccepted>());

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
