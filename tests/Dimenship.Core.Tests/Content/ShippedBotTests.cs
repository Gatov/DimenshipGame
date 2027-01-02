using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The frames, fittings and basic sets that ship (bot equipment spec, Decision 12): the two bots the demo builds cost and fly
/// as they did when each was an item with a recipe, whose figures these are.
/// </summary>
public class ShippedBotTests
{
    private static readonly PurposeId Mining = new("mining");
    private static readonly PurposeId Evidence = new("evidence");
    private static readonly PurposeId Fighting = new("combat");
    private static readonly ItemId BasicMetals = new("basic_metals");
    private static readonly ItemId TechnicalMaterials = new("technical_materials");

    private static ContentCatalog Catalog => Shipped.Catalog;

    private static BotBuild BasicSet(PurposeId purpose, ItemId frame) =>
        Catalog.Purpose(purpose)!.BasicSets.Single(s => s.Frame == frame);

    /// <summary>What the build takes, by its own sum: the frame's figures and every fitting's.</summary>
    private static (Dictionary<ItemId, long> Cost, long Energy) Bill(BotBuild build)
    {
        var frame = Catalog.Item(build.Frame)!.Frame!;
        var fittings = build.Sockets.Where(s => s.Fitting is not null).Select(s => Catalog.Fitting(s.Fitting!.Value)!).ToList();
        var cost = frame.Cost.Concat(fittings.SelectMany(f => f.Cost))
            .GroupBy(c => c.Item).ToDictionary(g => g.Key, g => g.Sum(c => c.Quantity));
        return (cost, frame.Energy.Value + fittings.Sum(f => f.Energy.Value));
    }

    private static void AssertCosts(BotBuild build, Dictionary<ItemId, long> cost, long energy)
    {
        var bill = Bill(build);
        Assert.That(bill.Cost, Is.EquivalentTo(cost));
        Assert.That(bill.Energy, Is.EqualTo(energy));
    }

    [Test]
    public void TheHaulersMiningSet_CostsAndFliesAsTheExtractionBotDoes()
    {
        var build = BasicSet(Mining, DefaultVessel.Hauler);
        AssertCosts(build, new() { [BasicMetals] = 300_000 }, 4800);

        var reading = BotReading.Of(Catalog, build);
        Assert.That(
            (reading.Hold, reading.CutsPerTick, reading.Acceleration, reading.TurnTicks),
            Is.EqualTo((1_600_000L, 200_000L, 10_000L, 4L)));
        Assert.That(reading.Power, Is.EqualTo(170_000));
    }

    /// <summary>
    /// The corridor asks for the camera and the camouflage and for no engine, so a bot with those two goes there. The set has the hover
    /// engine too, and all three run on the Surveyor's own power: with none to spare, so a fourth that draws needs a core.
    /// </summary>
    [Test]
    public void TheSurveyorsSet_IsTheCameraTheCamouflageAndTheHoverEngine_AndNeedsNoCore()
    {
        var build = BotBuilds.Empty(Catalog, DefaultVessel.Surveyor).With("tool", new FittingId("high_res_evidence_camera"))
            .With("defense", new FittingId("camouflage"));

        var set = build.With("thruster", new FittingId("hover_engine"));

        Assert.That(BasicSet(Evidence, DefaultVessel.Surveyor), Is.EqualTo(set));
        AssertCosts(build, new() { [BasicMetals] = 85_000, [TechnicalMaterials] = 35_000 }, 7800);
        AssertCosts(set, new() { [BasicMetals] = 100_000, [TechnicalMaterials] = 35_000 }, 8400);

        var (without, with) = (BotReading.Of(Catalog, build), BotReading.Of(Catalog, set));
        Assert.That((without.Purpose, without.Power, without.Acceleration, without.Lack(atField: false)), Is.EqualTo(((PurposeId?)Evidence, 100_000L, 0L, BotLack.None)));
        Assert.That((with.Purpose, with.Power, with.Lack(atField: false)), Is.EqualTo(((PurposeId?)Evidence, 0L, BotLack.None)));
        Assert.That(with.Acceleration, Is.Positive);
    }

    [Test]
    public void EveryBasicSet_LacksNothing()
    {
        // Mining is done at a field, and the story's trips are to timed sites.
        foreach (var purpose in Catalog.Purposes)
        {
            foreach (var set in purpose.BasicSets)
            {
                var reading = BotReading.Of(Catalog, set);
                Assert.That(reading.Purpose, Is.EqualTo(purpose.Id), $"{purpose.Id} on {set.Frame}");
                Assert.That(reading.Lack(atField: purpose.Id == Mining), Is.EqualTo(BotLack.None), $"{purpose.Id} on {set.Frame}");
                Assert.That(reading.LackAtItsWork(Catalog), Is.EqualTo(BotLack.None), $"{purpose.Id} on {set.Frame}");
            }
        }

        Assert.That(
            Catalog.Purposes.SelectMany(p => p.BasicSets.Select(s => (p.Id, s.Frame))),
            Is.EqualTo(new[]
            {
                (Mining, DefaultVessel.Hauler), (Evidence, DefaultVessel.Surveyor), (Fighting, DefaultVessel.Hauler),
            }));
    }

    [Test]
    public void ALargeThruster_FliesFasterAndCarriesLess_ThanASmallOne()
    {
        var set = BasicSet(Mining, DefaultVessel.Hauler);
        var large = BotReading.Of(Catalog, set.With("thruster", new FittingId("heavy_thruster")));
        var small = BotReading.Of(Catalog, set.With("thruster", new FittingId("compact_thruster")));

        Assert.That(large.Acceleration, Is.GreaterThan(small.Acceleration));
        Assert.That(large.Hold, Is.LessThan(small.Hold));
        Assert.That(large.Lack(atField: true), Is.EqualTo(BotLack.None));
        Assert.That(small.Lack(atField: true), Is.EqualTo(BotLack.None));
    }

    [Test]
    public void ThePurposesLetters_AreM_E_AndF() =>
        Assert.That(Catalog.Purposes.Select(p => (p.Id, p.Letter)), Is.EqualTo(new[] { (Mining, 'M'), (Evidence, 'E'), (Fighting, 'F') }));

    [Test]
    public void TheFramesLetters_AreHAndS() =>
        Assert.That(
            Catalog.Items.Where(i => i.Bot).Select(i => (i.Id, i.Frame!.Letter)),
            Is.EqualTo(new[] { (DefaultVessel.Hauler, 'H'), (DefaultVessel.Surveyor, 'S') }));
}
