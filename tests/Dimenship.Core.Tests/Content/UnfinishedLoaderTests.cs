using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// A scenario's <c>openingStock</c> and <c>unfinished</c> (unfinished vessel spec, Decision 6). The
/// tree here adds two unbuilt works to the valid vessel, each with a construction unit and a line
/// from the hold, and a second scenario based on that vessel that opens both as bare hull with a
/// stock of its own. Each test breaks exactly one thing and asserts the field named.
/// </summary>
public class UnfinishedLoaderTests
{
    private const string Unfinished = "scenarios/unfinished.json";

    private const string Works = """
        {
          "id": "works",
          "label": "Works",
          "type": "factory",
          "workRatePerTick": 100,
          "standingPowerDraw": 150,
          "switchOverTicks": 30,
          "bufferPermille": 25,
          "commandable": true,
          "constructionUnit": "alloy",
          "purpose": "Test facility built in a slot that opens bare."
        }
        """;

    /// <summary>
    /// The valid vessel with two unbuilt works beside the refinery, each fed and returned through
    /// the hold, and one line between the refinery and the first that preparation leaves unbuilt.
    /// </summary>
    private const string Vessel = """
        {
          "id": "vessel",
          "label": "Test Vessel",
          "energyCapacity": 10000,
          "hold": "hold",
          "storages": [
            { "id": "hold", "archetype": "global_hold", "nameOverride": null, "initial": [ { "item": "ore", "quantity": 1000 } ], "placement": { "column": 1, "row": 0, "badge": "1" } },
            { "id": "refinery_buffer", "archetype": "facility_buffer", "nameOverride": null, "initial": [] },
            { "id": "works_a_buffer", "archetype": "facility_buffer", "nameOverride": null, "initial": [] },
            { "id": "works_b_buffer", "archetype": "facility_buffer", "nameOverride": null, "initial": [] }
          ],
          "facilities": [
            { "id": "refinery_a", "archetype": "refinery", "nameOverride": null, "localStorage": "refinery_buffer", "initialSchematic": "smelt", "builtAtStart": true, "placement": { "column": 0, "row": 0, "badge": "2" } },
            { "id": "works_a", "archetype": "works", "nameOverride": null, "localStorage": "works_a_buffer", "initialSchematic": null, "builtAtStart": false, "placement": { "column": 3, "row": 0, "badge": "3" } },
            { "id": "works_b", "archetype": "works", "nameOverride": null, "localStorage": "works_b_buffer", "initialSchematic": null, "builtAtStart": false, "placement": { "column": 4, "row": 0, "badge": "4" } }
          ],
          "routes": [
            { "id": "hold_to_refinery", "archetype": "feed", "nameOverride": null, "from": "hold", "to": "refinery_buffer", "builtAtStart": true },
            { "id": "refinery_to_hold", "archetype": "feed", "nameOverride": null, "from": "refinery_buffer", "to": "hold", "builtAtStart": true },
            { "id": "hold_to_works_a", "archetype": "feed", "nameOverride": null, "from": "hold", "to": "works_a_buffer", "builtAtStart": true },
            { "id": "works_a_to_hold", "archetype": "feed", "nameOverride": null, "from": "works_a_buffer", "to": "hold", "builtAtStart": true },
            { "id": "hold_to_works_b", "archetype": "feed", "nameOverride": null, "from": "hold", "to": "works_b_buffer", "builtAtStart": true },
            { "id": "works_b_to_hold", "archetype": "feed", "nameOverride": null, "from": "works_b_buffer", "to": "hold", "builtAtStart": true },
            { "id": "works_link", "archetype": "feed", "nameOverride": null, "from": "refinery_buffer", "to": "works_a_buffer", "builtAtStart": false }
          ],
          "power": { "column": 2, "row": 0, "badge": "P" },
          "sinks": [ "stabilization_field" ],
          "unlockedSchematics": [ "smelt" ],
          "initialTransfers": [
            { "item": "ore", "from": "hold", "to": "refinery_buffer", "executor": "hold_to_refinery" }
          ]
        }
        """;

    /// <summary>The two campaign fields, as they sit in a scenario after its label.</summary>
    private const string CampaignFields = """
          "openingStock": [
            { "storage": "hold", "initial": [ { "item": "alloy", "quantity": 2000 } ] }
          ],
          "unfinished": {
            "material": "plate",
            "prices": [ 6000, 10000 ],
            "linesLeftUnbuilt": [ "works_link" ],
            "slots": [
              { "facility": "works_a", "supplyLine": "hold_to_works_a", "history": "Gutted." },
              { "facility": "works_b", "supplyLine": "hold_to_works_b", "history": "Never plated." }
            ]
          },
        """;

    private static MemoryContentFileSystem Tree() =>
        ContentTree.Valid()
            .Edit(ContentTree.Manifest, "\"scenarios\": [ \"vessel.json\" ]", "\"scenarios\": [ \"vessel.json\", \"unfinished.json\" ]")
            .Edit(
                ContentTree.Items,
                """{ "id": "alloy", "label": "Alloy", "holdCapacity": 500000, "bot": false, "unit": "kg" }""",
                """
                { "id": "alloy", "label": "Alloy", "holdCapacity": 500000, "bot": false, "unit": "kg" },
                { "id": "plate", "label": "Plate", "holdCapacity": 100000, "bot": false, "unit": "kg" },
                { "id": "drone", "label": "Drone", "holdCapacity": 100000, "bot": true, "unit": "count" }
                """)
            .Write(ContentTree.Schematics, """
                {
                  "schematics": [
                    { "id": "smelt", "output": { "item": "alloy", "quantity": 100 }, "inputs": [ { "item": "ore", "quantity": 400 } ], "effortPerRun": 1600, "energyPerRun": 200, "requiredFacilityType": "matter_reactor" },
                    { "id": "form", "output": { "item": "drone", "quantity": 100 }, "inputs": [ { "item": "ore", "quantity": 100 } ], "effortPerRun": 100, "energyPerRun": 0, "requiredFacilityType": "matter_reactor" },
                    { "id": "finish", "output": { "item": "plate", "quantity": 100 }, "inputs": [ { "item": "drone", "quantity": 100 } ], "effortPerRun": 100, "energyPerRun": 0, "requiredFacilityType": "matter_reactor" }
                  ]
                }
                """)
            .Edit(ContentTree.Facilities, "\"facilities\": [", "\"facilities\": [\n" + Works + ",")
            .Write(ContentTree.Scenario, Vessel)
            .Write(Unfinished, """
                {
                  "id": "unfinished",
                  "label": "Unfinished",
                  "basedOn": "vessel",
                """ + "\n" + CampaignFields + """

                  "notes": "Two works open bare."
                }
                """);

    private static string Report(ContentLoadResult result) =>
        string.Join("\n", result.Errors.Select(e => e.ToString()));

    private static void AssertRefused(ContentLoadResult result, string file, string path, string fragment)
    {
        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Count(e => e.File == file && e.Path == path && e.Message.Contains(fragment)),
            Is.EqualTo(1),
            Report(result));
    }

    /// <summary>The unfinished scenario's file with one fragment replaced, loaded.</summary>
    private static ContentLoadResult Breaking(string find, string replace) =>
        Tree().Edit(Unfinished, find, replace).Load();

    [Test]
    public void AnUnfinishedScenario_Loads_WithItsMaterialPricesLinesAndSlots()
    {
        var result = Tree().Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        var unfinished = result.Scenarios.Single(s => s.Id == "unfinished").Unfinished!;
        Assert.That(unfinished.Material, Is.EqualTo(new ItemId("plate")));
        Assert.That(unfinished.Prices, Is.EqualTo(new long[] { 6000, 10000 }));
        Assert.That(unfinished.LinesLeftUnbuilt, Is.EqualTo(new[] { new ExecutorId("works_link") }));
        Assert.That(
            unfinished.Slots,
            Is.EqualTo(new[]
            {
                new BareSlot(new ExecutorId("works_a"), new ExecutorId("hold_to_works_a"), "Gutted."),
                new BareSlot(new ExecutorId("works_b"), new ExecutorId("hold_to_works_b"), "Never plated."),
            }));
        Assert.That(result.Scenarios.Single(s => s.Id == "vessel").Unfinished, Is.Null, "the base stays whole");
    }

    [Test]
    public void OpeningStock_ReplacesAllOfTheBases()
    {
        var result = Breaking(
            """{ "storage": "hold", "initial": [ { "item": "alloy", "quantity": 2000 } ] }""",
            """{ "storage": "refinery_buffer", "initial": [ { "item": "ore", "quantity": 500 } ] }""")
            .Scenarios.Single(s => s.Id == "unfinished");

        Assert.That(result.Storages.Single(s => s.Id.Value == "hold").Initial, Is.Empty, "a storage not listed opens empty");
        Assert.That(
            result.Storages.Single(s => s.Id.Value == "refinery_buffer").Initial,
            Is.EqualTo(new[] { new ItemAmount(new ItemId("ore"), 500) }));
    }

    [Test]
    public void OpeningStock_LeavesTheBasesOwnStockAlone()
    {
        var result = Tree().Load();

        Assert.That(
            result.Scenarios.Single(s => s.Id == "vessel").Storages.Single(s => s.Id.Value == "hold").Initial,
            Is.EqualTo(new[] { new ItemAmount(new ItemId("ore"), 1000) }));
        Assert.That(
            result.Scenarios.Single(s => s.Id == "unfinished").Storages.Single(s => s.Id.Value == "hold").Initial,
            Is.EqualTo(new[] { new ItemAmount(new ItemId("alloy"), 2000) }));
    }

    [Test]
    public void AScenarioWithAVesselOfItsOwn_MayCarryBothFields()
    {
        var result = Tree()
            .Edit(ContentTree.Manifest, "\"vessel.json\", \"unfinished.json\"", "\"vessel.json\"")
            .Remove(Unfinished)
            .Edit(ContentTree.Scenario, "\"label\": \"Test Vessel\",", "\"label\": \"Test Vessel\",\n" + CampaignFields)
            .Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        var vessel = result.Scenarios.Single();
        Assert.That(vessel.Unfinished!.Slots, Has.Count.EqualTo(2));
        Assert.That(vessel.Storages.Single(s => s.Id.Value == "hold").Initial, Is.EqualTo(new[] { new ItemAmount(new ItemId("alloy"), 2000) }));
    }

    [Test]
    public void ASlotBuiltAtStart_IsRefused_BecauseThereIsNothingLeftToPrepare()
    {
        var result = Tree()
            .Edit(ContentTree.Scenario, "\"initialSchematic\": null, \"builtAtStart\": false, \"placement\": { \"column\": 3", "\"initialSchematic\": null, \"builtAtStart\": true, \"placement\": { \"column\": 3")
            .Load();

        AssertRefused(result, Unfinished, "unfinished.slots[0].facility", "built at start");
    }

    [Test]
    public void ASlotWithNoConstructionUnit_IsRefused_BecauseItCouldNeverBeBuiltOncePrepared()
    {
        var result = Tree().Edit(ContentTree.Facilities, "\"constructionUnit\": \"alloy\"", "\"constructionUnit\": null").Load();

        AssertRefused(result, Unfinished, "unfinished.slots[0].facility", "construction unit");
    }

    [Test]
    public void ASupplyLineThatDoesNotRunFromTheHoldToTheSlotsBuffer_IsRefused()
    {
        var backwards = Breaking("\"supplyLine\": \"hold_to_works_a\"", "\"supplyLine\": \"works_a_to_hold\"");
        var elsewhere = Breaking("\"supplyLine\": \"hold_to_works_a\"", "\"supplyLine\": \"hold_to_refinery\"");

        AssertRefused(backwards, Unfinished, "unfinished.slots[0].supplyLine", "runs 'works_a_buffer' to 'hold'");
        AssertRefused(elsewhere, Unfinished, "unfinished.slots[0].supplyLine", "runs 'hold' to 'refinery_buffer'");
    }

    [Test]
    public void APriceCountDifferentFromTheSlotCount_IsRefused()
    {
        var result = Breaking("\"prices\": [ 6000, 10000 ]", "\"prices\": [ 6000 ]");

        AssertRefused(result, Unfinished, "unfinished.prices", "one price per bare slot");
    }

    [Test]
    public void APriceOfZero_IsRefused()
    {
        var result = Breaking("\"prices\": [ 6000, 10000 ]", "\"prices\": [ 0, 10000 ]");

        AssertRefused(result, Unfinished, "unfinished.prices[0]", "positive");
    }

    [Test]
    public void APriceThatIsNotAWholeNumberOfUnits_IsRefused()
    {
        var result = Breaking("\"prices\": [ 6000, 10000 ]", "\"prices\": [ 6500, 10000 ]");

        AssertRefused(result, Unfinished, "unfinished.prices[0]", "whole number");
    }

    [Test]
    public void APriceLowerThanTheOneBefore_IsRefused_WhileAnEqualOneLoads()
    {
        var lower = Breaking("\"prices\": [ 6000, 10000 ]", "\"prices\": [ 10000, 6000 ]");
        var equal = Breaking("\"prices\": [ 6000, 10000 ]", "\"prices\": [ 6000, 6000 ]");

        AssertRefused(lower, Unfinished, "unfinished.prices[1]", "lower than");
        Assert.That(equal.Errors, Is.Empty, Report(equal));
    }

    [Test]
    public void AMaterialTheSlotsBufferDoesNotAccept_IsRefused_NamingTheBuffer()
    {
        var result = Breaking("\"material\": \"plate\"", "\"material\": \"drone\"");

        AssertRefused(result, Unfinished, "unfinished.material", "'works_a_buffer'");
        AssertRefused(result, Unfinished, "unfinished.material", "'works_b_buffer'");
    }

    [Test]
    public void AnUnknownStorage_IsRefused()
    {
        var result = Breaking("{ \"storage\": \"hold\"", "{ \"storage\": \"nowhere\"");

        AssertRefused(result, Unfinished, "openingStock[0].storage", "no storage 'nowhere'");
    }

    [Test]
    public void AnUnknownFacility_IsRefused()
    {
        var result = Breaking("\"facility\": \"works_a\"", "\"facility\": \"works_z\"");

        AssertRefused(result, Unfinished, "unfinished.slots[0].facility", "no facility 'works_z'");
    }

    [Test]
    public void AnUnknownLine_IsRefused_AsASupplyLine_OrALineLeftUnbuilt()
    {
        var supply = Breaking("\"supplyLine\": \"hold_to_works_a\"", "\"supplyLine\": \"no_line\"");
        var left = Breaking("\"linesLeftUnbuilt\": [ \"works_link\" ]", "\"linesLeftUnbuilt\": [ \"no_line\" ]");

        AssertRefused(supply, Unfinished, "unfinished.slots[0].supplyLine", "no transport line 'no_line'");
        AssertRefused(left, Unfinished, "unfinished.linesLeftUnbuilt[0]", "no transport line 'no_line'");
    }

    [Test]
    public void AnUnknownItem_IsRefused_AsTheMaterial_OrInTheOpeningStock()
    {
        var material = Breaking("\"material\": \"plate\"", "\"material\": \"unobtainium\"");
        var stock = Breaking("{ \"item\": \"alloy\", \"quantity\": 2000 }", "{ \"item\": \"unobtainium\", \"quantity\": 2000 }");

        AssertRefused(material, Unfinished, "unfinished.material", "no item 'unobtainium'");
        AssertRefused(stock, Unfinished, "openingStock[0].initial[0].item", "no item 'unobtainium'");
    }

    [Test]
    public void OpeningStockMoreThanTheStorageHolds_IsRefused()
    {
        var result = Breaking("{ \"item\": \"alloy\", \"quantity\": 2000 }", "{ \"item\": \"alloy\", \"quantity\": 500001 }");

        AssertRefused(result, Unfinished, "openingStock[0].initial[0]", "holds at most 500000");
    }

    [Test]
    public void AStorageListedTwiceInTheOpeningStock_IsRefused()
    {
        var result = Breaking(
            """{ "storage": "hold", "initial": [ { "item": "alloy", "quantity": 2000 } ] }""",
            """{ "storage": "hold", "initial": [] }, { "storage": "hold", "initial": [] }""");

        AssertRefused(result, Unfinished, "openingStock[1].storage", "listed twice");
    }

    [Test]
    public void ASlotListedTwice_IsRefused()
    {
        var result = Breaking(
            "{ \"facility\": \"works_b\", \"supplyLine\": \"hold_to_works_b\"",
            "{ \"facility\": \"works_a\", \"supplyLine\": \"hold_to_works_a\"");

        AssertRefused(result, Unfinished, "unfinished.slots[1].facility", "listed twice");
    }

    [Test]
    public void AnEmptyHistory_IsRefused()
    {
        var empty = Breaking("\"history\": \"Gutted.\"", "\"history\": \"\"");
        var blank = Breaking("\"history\": \"Gutted.\"", "\"history\": \"   \"");

        AssertRefused(empty, Unfinished, "unfinished.slots[0].history", "is required");
        AssertRefused(blank, Unfinished, "unfinished.slots[0].history", "blank");
    }

    [Test]
    public void ALineLeftUnbuilt_ThatIsAuthoredBuilt_IsRefused()
    {
        var result = Breaking("\"linesLeftUnbuilt\": [ \"works_link\" ]", "\"linesLeftUnbuilt\": [ \"hold_to_refinery\" ]");

        AssertRefused(result, Unfinished, "unfinished.linesLeftUnbuilt[0]", "built at start");
    }

    [Test]
    public void AnInitialTransferOfTheMaterialIntoABareSlot_IsRefused_BecauseItWouldBypassTheSurplusCheck()
    {
        var withTransfer = Tree()
            .Edit(
                ContentTree.Scenario,
                "\"initialTransfers\": [",
                "\"initialTransfers\": [\n    { \"item\": \"plate\", \"from\": \"hold\", \"to\": \"works_a_buffer\", \"executor\": \"hold_to_works_a\" },");

        var own = withTransfer
            .Edit(ContentTree.Manifest, "\"vessel.json\", \"unfinished.json\"", "\"vessel.json\"")
            .Remove(Unfinished)
            .Edit(ContentTree.Scenario, "\"label\": \"Test Vessel\",", "\"label\": \"Test Vessel\",\n" + CampaignFields)
            .Load();
        AssertRefused(own, ContentTree.Scenario, "initialTransfers[0]", "'works_a_buffer'");

        var inherited = Tree()
            .Edit(
                ContentTree.Scenario,
                "\"initialTransfers\": [",
                "\"initialTransfers\": [\n    { \"item\": \"plate\", \"from\": \"hold\", \"to\": \"works_a_buffer\", \"executor\": \"hold_to_works_a\" },")
            .Load();
        AssertRefused(inherited, Unfinished, "initialTransfers[0]", "'vessel'");
        Assert.That(inherited.Errors.Any(e => e.File == ContentTree.Scenario), Is.False, "the base, whole, is not bare anywhere");
    }

    /// <summary>
    /// A scenario that gives neither field opens as its base does, so the default vessel's bare slots are
    /// written once; one that gives only a stock keeps the base's slots.
    /// </summary>
    [Test]
    public void ABasesBareSlotsAndOpeningStock_AreTakenWithItsVessel_UnlessTheScenarioGivesItsOwn()
    {
        var bare = Tree().Edit(ContentTree.Scenario, "\"label\": \"Test Vessel\",", "\"label\": \"Test Vessel\",\n" + CampaignFields);

        var plain = bare.Write(Unfinished, """{ "id": "unfinished", "label": "Unfinished", "basedOn": "vessel" }""").Load();
        Assert.That(plain.Succeeded, Is.True, Report(plain));
        Assert.That(plain.Scenarios[0].Unfinished!.Slots, Has.Count.EqualTo(2));
        Assert.That(plain.Scenarios[1].Unfinished, Is.EqualTo(plain.Scenarios[0].Unfinished));
        Assert.That(plain.Scenarios[1].Storages, Is.EqualTo(plain.Scenarios[0].Storages));

        var stocked = bare.Write(Unfinished, """{ "id": "unfinished", "label": "Unfinished", "basedOn": "vessel", "openingStock": [] }""").Load();
        Assert.That(stocked.Succeeded, Is.True, Report(stocked));
        Assert.That(stocked.Scenarios[1].Unfinished, Is.EqualTo(stocked.Scenarios[0].Unfinished));
        Assert.That(stocked.Scenarios[1].Storages.SelectMany(s => s.Initial), Is.Empty);
    }

    [Test]
    public void AnInitialTransferOfAnythingOnALineTouchingABareSlot_IsRefused_BecauseThatLineOpensUnbuilt()
    {
        var result = Tree()
            .Edit(
                ContentTree.Scenario,
                "\"initialTransfers\": [",
                "\"initialTransfers\": [\n    { \"item\": \"ore\", \"from\": \"works_b_buffer\", \"to\": \"hold\", \"executor\": \"works_b_to_hold\" },")
            .Load();

        AssertRefused(result, Unfinished, "initialTransfers[0]", "'works_b_buffer'");
    }
}
