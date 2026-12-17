using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// What half-made work leaves, and what went with the hardening of blanks
/// (<c>docs/superpowers/specs/2026-12-16-room-programs-design.md</c>, Decisions 8 and 9). Scrap is
/// an ordinary stored item that a reactor recycles at ninety percent when the player asks, the only
/// things that may be ejected are the raw materials, and nothing shipped names the workpiece tier
/// that was removed. Nothing makes Scrap yet: cancelling a run does, later.
/// </summary>
public class ScrapContentTests
{
    private static readonly ItemId Scrap = new("scrap");
    private static readonly SchematicId RecycleScrap = new("recycle_scrap");

    [Test]
    public void Scrap_GivesBackNinetyPercent()
    {
        var catalog = Shipped.Catalog;
        var recipe = catalog.Schematics.Get(RecycleScrap);

        Assert.That(catalog.Scrap, Is.EqualTo(Scrap), "the catalog names the one item marked scrap");
        Assert.That(recipe.Inputs, Is.EqualTo(new[] { new ItemAmount(Scrap, 80_000) }));
        Assert.That(recipe.Output, Is.EqualTo(new ItemAmount(DefaultVessel.BasicMetals, 72_000)));
        Assert.That(recipe.RequiredFacilityType, Is.EqualTo(FacilityType.MatterReactor));
        Assert.That(recipe.EffortPerRun, Is.EqualTo(new WorkAmount(800)));
        Assert.That(recipe.EnergyPerRun, Is.EqualTo(new EnergyAmount(2_400)));

        var scrap = catalog.Item(Scrap)!;
        Assert.That(scrap.Unit, Is.EqualTo(ItemUnit.Kilogram));
        Assert.That(scrap.HoldCapacity, Is.EqualTo(500_000_000));
        Assert.That(scrap.Bot, Is.False);
    }

    [Test]
    public void RecyclingScrap_IsByRequestOnly()
    {
        var catalog = Shipped.Catalog;

        Assert.That(
            catalog.Schematics.All.Where(s => s.ByRequestOnly).Select(s => s.Id),
            Is.EqualTo(new[] { RecycleScrap }),
            "planning never picks a recycle by itself, and nothing else is kept from it");

        foreach (var scenario in Shipped.Scenarios)
        {
            Assert.That(scenario.UnlockedSchematics, Does.Contain(RecycleScrap),
                $"{scenario.Id}: the player can always ask a reactor to recycle");
        }
    }

    [Test]
    public void OnlyRawMaterials_MayBeEjected()
    {
        Assert.That(
            Shipped.Catalog.Items.Where(i => i.Ejectable).Select(i => i.Id),
            Is.EqualTo(new[] { DefaultVessel.MatterMix, DefaultVessel.Hydrogen, DefaultVessel.BasicMetals }));
    }

    [Test]
    public void NothingShipped_NamesABlankOrATreatmentLine()
    {
        var catalog = Shipped.Catalog;

        Assert.That(catalog.Items.Select(i => i.Id.Value), Has.None.Contains("blank"));
        Assert.That(catalog.Schematics.All.Select(s => s.Id.Value), Has.None.Contains("blank"));
        Assert.That(catalog.Transports.Select(t => t.Id.Value), Has.None.Contains("treatment"));
        Assert.That(catalog.Facilities.Select(f => f.Purpose.ToLowerInvariant()),
            Has.None.Contains("workpiece").And.None.Contains("treat"));

        foreach (var scenario in Shipped.Scenarios)
        {
            Assert.That(scenario.Routes.Select(r => r.Id.Value), Has.None.Contains("treat"), scenario.Id);
            Assert.That(scenario.UnlockedSchematics.Select(s => s.Value), Has.None.Contains("blank"), scenario.Id);
        }
    }

    [Test]
    public void APieceIsWeighed_ByItsPieceWeight_AndAKilogramIsItsOwnWeight()
    {
        var catalog = Shipped.Catalog;

        Assert.That(catalog.Item(DefaultVessel.Component)!.WeightOf(4_000), Is.EqualTo(20_000), "four components, 5 kg each");
        Assert.That(catalog.Item(DefaultVessel.Module)!.WeightOf(4_000), Is.EqualTo(81_000), "four modules, 20.25 kg each");
        Assert.That(catalog.Item(DefaultVessel.BasicMetals)!.WeightOf(800_000), Is.EqualTo(800_000));
    }

    [Test]
    public void ACountedItemAFactoryUses_WithNoPieceWeight_IsRefused()
    {
        var result = WithACountedPart(pieceWeight: null).Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Items && e.Path == "items[2].pieceWeight"
                && e.Message.Contains("is required")),
            Is.True, Report(result));
    }

    [Test]
    public void ACountedItemAFactoryUses_WithAPieceWeight_Loads()
    {
        var result = WithACountedPart(pieceWeight: 5_000).Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        Assert.That(result.Catalog!.Item(new("part"))!.PieceWeight, Is.EqualTo(5_000));
    }

    [Test]
    public void APieceWeightThatIsNotPositive_IsRefused()
    {
        var result = WithACountedPart(pieceWeight: 0).Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Items && e.Path == "items[2].pieceWeight"),
            Is.True, Report(result));
    }

    [Test]
    public void APieceWeightOnAWeighedItem_IsRefused()
    {
        // A kilogram of ore already weighs a kilogram: a second weight would be a second answer.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, "\"unit\": \"kg\" },", "\"unit\": \"kg\", \"pieceWeight\": 1000 },")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Items && e.Path == "items[0].pieceWeight"),
            Is.True, Report(result));
    }

    [Test]
    public void TwoItemsMarkedScrap_AreRefused()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, "\"unit\": \"kg\" },", "\"unit\": \"kg\", \"scrap\": true },")
            .Edit(ContentTree.Items, "\"unit\": \"kg\" }\n", "\"unit\": \"kg\", \"scrap\": true }\n")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Items && e.Path == "items[1].scrap"),
            Is.True, Report(result));
    }

    [TestCase("\"bot\": false, \"unit\": \"count\", \"scrap\": true", "weighed item")]
    [TestCase("\"bot\": true, \"unit\": \"kg\", \"scrap\": true", "not a bot")]
    public void ScrapThatIsCountedOrABot_IsRefused(string fields, string says)
    {
        // A cancel adds the weight of a run's inputs to the room's scrap, in kilograms, and sends it
        // to storage: a counted scrap would make 820 kg into 820 pieces, and a bot scrap would have no
        // storage that takes it.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, "\"bot\": false, \"unit\": \"kg\" },", fields + " },")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Items && e.Path == "items[0].scrap" && e.Message.Contains(says)),
            Is.True, Report(result));
    }

    [Test]
    public void OneItemMarkedScrap_IsTheCatalogsScrap_AndNoneMarkedIsNone()
    {
        var marked = ContentTree.Valid()
            .Edit(ContentTree.Items, "\"unit\": \"kg\" },", "\"unit\": \"kg\", \"scrap\": true },")
            .Load();

        Assert.That(marked.Errors, Is.Empty, Report(marked));
        Assert.That(marked.Catalog!.Scrap, Is.EqualTo(new ItemId("ore")));
        Assert.That(ContentTree.Valid().Load().Catalog!.Scrap, Is.Null);
    }

    [Test]
    public void ARecipeByRequestOnly_IsRead_AndOtherwiseFalse()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Schematics, "\"energyPerRun\": 200,", "\"energyPerRun\": 200, \"byRequestOnly\": true,")
            .Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        Assert.That(result.Catalog!.Schematics.Get(new("smelt")).ByRequestOnly, Is.True);
        Assert.That(ContentTree.Valid().Load().Catalog!.Schematics.Get(new("smelt")).ByRequestOnly, Is.False);
    }

    [Test]
    public void TheWorkpieceField_IsNoLongerAWordTheLoaderKnows()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, "\"unit\": \"kg\" },", "\"unit\": \"kg\", \"workpiece\": false },")
            .Load();

        Assert.That(result.Errors, Is.Not.Empty, "a workpiece flag left in content is an unknown field, not a value read and ignored");
    }

    /// <summary>
    /// The tree with a counted part the reactor's one schematic also takes, under a test-built factory
    /// recipe: <c>part</c>, made from nothing anyone checks, and used by a factory.
    /// </summary>
    private static MemoryContentFileSystem WithACountedPart(long? pieceWeight)
    {
        var weight = pieceWeight is { } w ? $", \"pieceWeight\": {w}" : "";
        return ContentTree.Valid()
            .Edit(ContentTree.Items, "\"unit\": \"kg\" }\n",
                "\"unit\": \"kg\" },\n" +
                $"    {{ \"id\": \"part\", \"label\": \"Part\", \"holdCapacity\": 100000, \"bot\": false, \"unit\": \"count\"{weight} }}\n")
            .Edit(ContentTree.Schematics, "\"requiredFacilityType\": \"matter_reactor\"\n    }",
                "\"requiredFacilityType\": \"matter_reactor\"\n    },\n" +
                """
                    {
                      "id": "fit",
                      "output": { "item": "alloy", "quantity": 100 },
                      "inputs": [ { "item": "part", "quantity": 1000 } ],
                      "effortPerRun": 1600,
                      "energyPerRun": 200,
                      "requiredFacilityType": "factory"
                    }
                """);
    }

    private static string Report(ContentLoadResult result) =>
        string.Join("\n", result.Errors.Select(e => e.ToString()));
}
