using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The frames, fittings and basic sets that ship (bot equipment spec, Decision 12): the two bots the demo builds cost and fly
/// as they did when each was an item with a recipe. Compared with that recipe for as long as
/// the content still has it, and with the numbers themselves, which outlast it.
/// </summary>
public class ShippedBotTests
{
    private static readonly PurposeId Mining = new("mining");
    private static readonly PurposeId Evidence = new("evidence");
    private static readonly ItemId BasicMetals = new("basic_metals");
    private static readonly ItemId TechnicalMaterials = new("technical_materials");

    private static ContentCatalog Catalog => Shipped.Catalog;

    private static BotBuild BasicSet(PurposeId purpose, ItemId frame) =>
        Catalog.Purpose(purpose)!.BasicSets.Single(s => s.Frame == frame);

    /// <summary>What the build takes, by its own sum: the frame's figures and every fitting's.</summary>
    private static (Dictionary<ItemId, long> Cost, long Work, long Energy) Bill(BotBuild build)
    {
        var frame = Catalog.Item(build.Frame)!.Frame!;
        var fittings = build.Sockets.Where(s => s.Fitting is not null).Select(s => Catalog.Fitting(s.Fitting!.Value)!).ToList();
        var cost = frame.Cost.Concat(fittings.SelectMany(f => f.Cost))
            .GroupBy(c => c.Item).ToDictionary(g => g.Key, g => g.Sum(c => c.Quantity));
        return (cost, frame.Work.Value + fittings.Sum(f => f.Work.Value), frame.Energy.Value + fittings.Sum(f => f.Energy.Value));
    }

    private static void AssertCosts(BotBuild build, SchematicId recipe, Dictionary<ItemId, long> cost, long work, long energy)
    {
        var bill = Bill(build);
        Assert.That(bill.Cost, Is.EquivalentTo(cost));
        Assert.That((bill.Work, bill.Energy), Is.EqualTo((work, energy)));

        var schematic = Catalog.Schematics.Get(recipe);
        Assert.That(schematic.Output.Item, Is.EqualTo(build.Frame));
        Assert.That(bill.Cost, Is.EquivalentTo(schematic.Inputs.ToDictionary(i => i.Item, i => i.Quantity)));
        Assert.That((bill.Work, bill.Energy), Is.EqualTo((schematic.EffortPerRun.Value, schematic.EnergyPerRun.Value)));
    }

    [Test]
    public void TheHaulersMiningSet_CostsAndFliesAsTheExtractionBotDoes()
    {
        var build = BasicSet(Mining, DefaultVessel.Hauler);
        AssertCosts(build, DefaultVessel.AssembleExtractionBot, new() { [BasicMetals] = 300_000 }, 1600, 4800);

        var reading = BotReading.Of(Catalog, build);
        Assert.That(
            (reading.Hold, reading.CutsPerTick, reading.Acceleration, reading.TurnTicks),
            Is.EqualTo((1_600_000L, 200_000L, 10_000L, 4L)));
        Assert.That(reading.Power, Is.EqualTo(170_000));
    }

    [Test]
    public void TheSurveyorsCameraAlone_CostsAsTheEvidenceBotDoes_AndHasPowerForIt()
    {
        var build = BotBuilds.Empty(Catalog, DefaultVessel.Surveyor).With("tool", new FittingId("high_res_evidence_camera"));

        Assert.That(BasicSet(Evidence, DefaultVessel.Surveyor), Is.EqualTo(build));
        AssertCosts(
            build, DefaultVessel.AssembleEvidenceBot,
            new() { [BasicMetals] = 65_000, [TechnicalMaterials] = 35_000 }, 2400, 7200);

        var reading = BotReading.Of(Catalog, build);
        Assert.That(reading.Purpose, Is.EqualTo(Evidence));
        Assert.That(reading.Power, Is.GreaterThanOrEqualTo(0));
        Assert.That(reading.Lack(atField: false), Is.EqualTo(BotLack.None));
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
            }
        }

        Assert.That(
            Catalog.Purposes.SelectMany(p => p.BasicSets.Select(s => (p.Id, s.Frame))),
            Is.EqualTo(new[]
            {
                (Mining, DefaultVessel.Hauler), (Mining, DefaultVessel.Surveyor),
                (Evidence, DefaultVessel.Surveyor), (Evidence, DefaultVessel.Hauler),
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

    /// <summary>What a bot off the line is until an order names a design: a hauler that mines and a surveyor with the camera.</summary>
    [Test]
    public void TheFirstSetOfEachPurpose_IsOnTheFrameItsBotIsBuiltOn() =>
        Assert.That(
            Catalog.Purposes.Select(p => (p.Id, p.Letter, p.BasicSets[0].Frame)),
            Is.EqualTo(new[] { (Mining, 'M', DefaultVessel.Hauler), (Evidence, 'E', DefaultVessel.Surveyor) }));

    [Test]
    public void TheFramesLetters_AreHAndS() =>
        Assert.That(
            Catalog.Items.Where(i => i.Bot).Select(i => (i.Id, i.Frame!.Letter)),
            Is.EqualTo(new[] { (DefaultVessel.Hauler, 'H'), (DefaultVessel.Surveyor, 'S') }));
}
