using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The loader's two phases, and every link rule as a test. Each starts from a tree that loads
/// clean and breaks exactly one thing, so a failure names the rule rather than the fixture.
/// </summary>
public class ContentLoaderTests
{
    private static IReadOnlyList<string> Messages(ContentLoadResult result) =>
        result.Errors.Select(e => e.ToString()).ToList();

    [Test]
    public void AValidTree_LoadsWithNoErrors()
    {
        var result = ContentTree.Valid().Load();

        Assert.That(Messages(result), Is.Empty);
        Assert.That(result.Succeeded, Is.True);
        Assert.That(result.Catalog!.ContentVersion, Is.EqualTo("test-1"));
        Assert.That(result.Scenarios, Has.Count.EqualTo(1));
    }

    [Test]
    public void ElevenDanglingItemIds_AreElevenErrorsInOnePass()
    {
        // The whole reason errors are collected rather than thrown. A content author fixing eleven
        // references should see eleven messages, not eleven runs.
        var rows = string.Join(",\n", Enumerable.Range(0, 11).Select(i => $$"""
            {
              "id": "s{{i}}",
              "output": { "item": "alloy", "quantity": 1 },
              "inputs": [ { "item": "unobtanium_{{i}}", "quantity": 1 } ],
              "effortPerRun": 100,
              "energyPerRun": 0,
              "requiredFacilityType": "matter_reactor"
            }
            """));

        var result = ContentTree.Valid()
            .Write(ContentTree.Schematics, $$"""{ "schematics": [ {{rows}} ] }""")
            .Load();

        var dangling = result.Errors.Where(e => e.Message.Contains("unobtanium")).ToList();

        Assert.That(dangling, Has.Count.EqualTo(11), string.Join("\n", Messages(result)));
        Assert.That(dangling[0].File, Is.EqualTo(ContentTree.Schematics));
        Assert.That(dangling[0].Path, Is.EqualTo("schematics[0].inputs[0].item"));
    }

    [Test]
    public void AnUnknownField_IsALoadError()
    {
        // A typo must not silently become a default. This is the rule that makes the whole format
        // safe to hand to an author: a field that does nothing is reported as one.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, "\"holdCapacity\": 1000000", "\"holdCapasity\": 1000000")
            .Load();

        Assert.That(Messages(result), Is.Not.Empty);
        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Items && e.Message.Contains("holdCapasity")),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AFractionalNumber_IsALoadError()
    {
        // Every number is an integer in milli-units, which is what lets the parser reject this
        // outright rather than rounding it somewhere nobody looks.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Schematics, "\"effortPerRun\": 1600", "\"effortPerRun\": 1600.5")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Schematics),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AnUnknownEnumName_IsALoadError_ThatNamesTheOnesThatWouldHaveWorked()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Schematics, "\"requiredFacilityType\": \"matter_reactor\"",
                "\"requiredFacilityType\": \"refinery\"")
            .Load();

        var error = result.Errors.Single(e => e.Path == "schematics[0].requiredFacilityType");

        Assert.That(error.Message, Does.Contain("matter_reactor"));
        Assert.That(error.Message, Does.Contain("mission_dock"));
    }

    [Test]
    public void AnIdWithAColon_IsRejected_WhichIsWhatKeepsTheTwoIdSpacesDisjoint()
    {
        // The authored tier mints ids with a "user:" prefix. A colon is unrepresentable under the
        // catalog's pattern, so a save can never smuggle a redefinition of a shipped schematic
        // past the catalog — disjoint by construction rather than by convention.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Schematics, "\"id\": \"smelt\"", "\"id\": \"user:smelt\"")
            .Load();

        var error = result.Errors.First(e => e.Path == "schematics[0].id");

        Assert.That(error.Message, Does.Contain(ContentCatalog.IdPattern));
    }

    [Test]
    public void ADuplicateIdWithinAFile_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, "\"id\": \"alloy\"", "\"id\": \"ore\"")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Message.Contains("declared twice")),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void ASchematicThatEatsItsOwnOutput_IsRejected()
    {
        // Longer cycles stay the planner's business — it already reports a cyclic-schematic
        // shortage. This is the one case no plan can route around.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Schematics, "{ \"item\": \"ore\", \"quantity\": 400 }",
                "{ \"item\": \"alloy\", \"quantity\": 400 }")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Message.Contains("consumes its own output")),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AFacilityThatDoesNoWorkPerTick_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Facilities, "\"workRatePerTick\": 100,\n      \"standingPowerDraw\": 150,\n      \"switchOverTicks\": 30,\n      \"bufferPermille\": 25,\n      \"commandable\": true,\n      \"constructionUnit\": null",
                "\"workRatePerTick\": 0,\n      \"standingPowerDraw\": 150,\n      \"switchOverTicks\": 30,\n      \"bufferPermille\": 25,\n      \"commandable\": true,\n      \"constructionUnit\": null")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Path == "facilities[0].workRatePerTick"),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AFacilityMissingConstructionUnit_IsRejected()
    {
        // Required so null is an authored choice, not a silent default when the key is forgotten.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Facilities, ",\n      \"constructionUnit\": null", "")
            .Load();

        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Any(e =>
                e.File == ContentTree.Facilities
                && e.Message.Contains("constructionUnit", StringComparison.OrdinalIgnoreCase)),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AFacilityMissingPurpose_IsRejected()
    {
        // Required so a blank PURPOSE row is a reported content error, not a silent gap the
        // inspector and the construction preview would both show to the player.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Facilities, ",\n      \"purpose\": \"Test facility.\"", "")
            .Load();

        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Any(e =>
                e.File == ContentTree.Facilities
                && e.Message.Contains("purpose", StringComparison.OrdinalIgnoreCase)),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AConstructionUnitThatNamesNoItem_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(
                ContentTree.Facilities,
                "\"commandable\": true,\n      \"constructionUnit\": null",
                "\"commandable\": true,\n      \"constructionUnit\": \"unobtanium_dock\"")
            .Load();

        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Any(e =>
                e.Path == "facilities[0].constructionUnit"
                && e.Message.Contains("no item 'unobtanium_dock'")),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void ALineThatMovesNothingPerTick_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Transports, "\"throughputPerTick\": 100", "\"throughputPerTick\": 0")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Path == "transports[0].throughputPerTick"),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AHoldThatIsNotOneOfTheScenariosStorages_IsRejected()
    {
        // The storage every plan routes material through. Today the engine takes the first one
        // declared, which is a convention a content author breaks by reordering an array.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"hold\": \"hold\"", "\"hold\": \"resource_storage\"")
            .Load();

        var error = result.Errors.Single(e => e.Path == "hold");

        Assert.That(error.Message, Does.Contain("resource_storage"));
    }

    [Test]
    public void AFacilityConfiguredForASchematicItCannotRun_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"archetype\": \"refinery\"", "\"archetype\": \"collector\"")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Path == "facilities[0].initialSchematic"),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void OpeningStockThatDoesNotFit_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"quantity\": 1000 }", "\"quantity\": 9000000 }")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Message.Contains("holds at most")),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void StandingDrawAboveCapacity_IsRejected()
    {
        // 4,000 of sink, 150 of idle facility and 200×2 of idle lines, against a capacity of 300.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"energyCapacity\": 10000", "\"energyCapacity\": 300")
            .Load();

        var error = result.Errors.Single(e => e.Path == "energyCapacity");

        Assert.That(error.Message, Does.Contain("4550"));
    }

    /// <summary>
    /// A scenario authors two vessels: the one it opens with and the one it can reach. An unbuilt
    /// line draws nothing today and 200 the moment it is built, so a capacity that fits only the
    /// opening is a campaign the player can build their way out of powering.
    /// </summary>
    [Test]
    public void AVesselThatAuthorsMoreLinesThanItCanPower_IsRejected()
    {
        // The unbuilt line is the subject; the capacity is only what makes it visible. 4,550 built
        // against 4,750 authored, with room for the first and not the second.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"energyCapacity\": 10000", "\"energyCapacity\": 4600")
            .Edit(
                ContentTree.Scenario,
                """
                    {
                      "id": "refinery_to_hold",
                """,
                """
                    {
                      "id": "spare_feed",
                      "archetype": "feed",
                      "nameOverride": "Spare Feed",
                      "from": "hold",
                      "to": "refinery_buffer",
                      "builtAtStart": false
                    },
                    {
                      "id": "refinery_to_hold",
                """)
            .Load();

        var error = result.Errors.Single(e => e.Path == "energyCapacity");

        Assert.That(error.Message, Does.Contain("4550"), string.Join("\n", Messages(result)));
        Assert.That(error.Message, Does.Contain("4750"));
    }

    /// <summary>
    /// The hold-leg rule asks whether a built route exists, not whether exactly one does, and it
    /// asks per facility. A second leg is redundant content, not an error.
    /// </summary>
    [Test]
    public void TheHoldLegRule_AcceptsASecondLeg()
    {
        var result = ContentTree.Valid()
            .Edit(
                ContentTree.Scenario,
                """
                    {
                      "id": "refinery_to_hold",
                """,
                """
                    {
                      "id": "second_feed",
                      "archetype": "feed",
                      "nameOverride": "Second Feed",
                      "from": "hold",
                      "to": "refinery_buffer",
                      "builtAtStart": true
                    },
                    {
                      "id": "refinery_to_hold",
                """)
            .Load();

        Assert.That(Messages(result), Is.Empty);
    }

    /// <summary>
    /// The per-facility flags reset. A second commandable facility with no legs at all is caught
    /// even though the first one's legs were found first — flags hoisted out of the loop would
    /// leave every facility after the first one unchecked.
    /// </summary>
    [Test]
    public void TheHoldLegRule_ChecksEveryFacility_NotOnlyTheFirst()
    {
        var result = ContentTree.Valid()
            .Edit(
                ContentTree.Scenario,
                """
                    {
                      "id": "refinery_buffer",
                      "archetype": "facility_buffer",
                      "nameOverride": "Refinery Buffer",
                      "initial": []
                    }
                """,
                """
                    {
                      "id": "refinery_buffer",
                      "archetype": "facility_buffer",
                      "nameOverride": "Refinery Buffer",
                      "initial": []
                    },
                    {
                      "id": "annex_buffer",
                      "archetype": "facility_buffer",
                      "nameOverride": "Annex Buffer",
                      "initial": []
                    }
                """)
            .Edit(
                ContentTree.Scenario,
                """
                      "placement": { "column": 0, "row": 0, "badge": "2" }
                    }
                  ],
                """,
                """
                      "placement": { "column": 0, "row": 0, "badge": "2" }
                    },
                    {
                      "id": "refinery_b",
                      "archetype": "refinery",
                      "nameOverride": "Refinery Beta",
                      "localStorage": "annex_buffer",
                      "initialSchematic": "smelt",
                      "builtAtStart": true,
                      "placement": { "column": 3, "row": 0, "badge": "3" }
                    }
                  ],
                """)
            .Load();

        var error = result.Errors.Single(e => e.Path == "facilities[1]");

        Assert.That(error.Message, Does.Contain("refinery_b"));
        Assert.That(
            result.Errors.Any(e => e.Path == "facilities[0]"),
            Is.False,
            "the first facility has both legs and must not be flagged");
    }

    [Test]
    public void AnUnlockedSchematicThatDoesNotExist_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"unlockedSchematics\": [ \"smelt\" ]",
                "\"unlockedSchematics\": [ \"smetl\" ]")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Path == "unlockedSchematics[0]"),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void TwoNodesInOneCell_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"column\": 1, \"row\": 0, \"badge\": \"1\"",
                "\"column\": 0, \"row\": 0, \"badge\": \"1\"")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Message.Contains("both sit at column 0, row 0")),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AStorageNothingWouldDraw_IsRejected()
    {
        // Neither placed nor any facility's buffer. BaseGraphNodes returns nothing for one of
        // these rather than guessing, so it would vanish from the graph in silence.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"nameOverride\": \"Refinery Buffer\"",
                "\"nameOverride\": \"Orphan\"")
            .Edit(ContentTree.Scenario, "\"localStorage\": \"refinery_buffer\"",
                "\"localStorage\": \"hold\"")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Message.Contains("nothing would draw it")),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void ARouteNoTicksLong_IsRejected()
    {
        // A belt with no slots has nowhere to put anything, so it is a line that moves nothing,
        // and it is refused for the same reason a throughput of zero is.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"to\": \"refinery_buffer\",\n      \"builtAtStart\"",
                "\"to\": \"refinery_buffer\",\n      \"lengthTicks\": 0,\n      \"builtAtStart\"")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Message.Contains("at least one tick long")),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void ARouteWithoutALength_IsOneTickLong()
    {
        // The default is the floor rather than an invented distance: a scenario that says nothing
        // about how far a line runs gets the shortest belt there is.
        var result = ContentTree.Valid().Load();

        Assert.That(result.Errors, Is.Empty, string.Join("\n", Messages(result)));
        Assert.That(
            result.Scenarios.Single().Routes.Select(r => r.LengthTicks),
            Is.All.EqualTo(1));
    }

    [Test]
    public void ARouteMayBeLongerThanOneTick()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"to\": \"refinery_buffer\",\n      \"builtAtStart\"",
                "\"to\": \"refinery_buffer\",\n      \"lengthTicks\": 6,\n      \"builtAtStart\"")
            .Load();

        Assert.That(result.Errors, Is.Empty, string.Join("\n", Messages(result)));
        Assert.That(
            result.Scenarios.Single().Routes.Single(r => r.Id.Value == "hold_to_refinery").LengthTicks,
            Is.EqualTo(6));
    }

    [Test]
    public void ARouteThatBeginsAndEndsInOnePlace_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"to\": \"refinery_buffer\",\n      \"builtAtStart\"",
                "\"to\": \"hold\",\n      \"builtAtStart\"")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Message.Contains("to itself")),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void ATransferOnALineThatCannotMakeTheJourney_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario,
                "{ \"item\": \"ore\", \"from\": \"hold\", \"to\": \"refinery_buffer\", \"executor\": \"hold_to_refinery\" }",
                "{ \"item\": \"ore\", \"from\": \"refinery_buffer\", \"to\": \"hold\", \"executor\": \"hold_to_refinery\" }")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Message.Contains("not 'refinery_buffer' to 'hold'")),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void ACatalogFileTheManifestDoesNotList_IsALoadError()
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Manifest, """
                {
                  "contentVersion": "test-1",
                  "catalog": [
                    "items.json", "schematics.json", "facilities.json", "transports.json",
                    "storages.json", "sinks.json", "reactors.json", "programs.json"
                  ],
                  "scenarios": [ "vessel.json" ]
                }
                """)
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Message.Contains("'strata.json' is not listed")),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AListedFileThatIsNotThere_IsALoadError()
    {
        var result = ContentTree.Valid().Remove(ContentTree.Strata).Load();

        Assert.That(
            result.Errors.Any(e => e.Message.Contains("listed but not present")),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void MalformedJson_IsOneErrorAgainstTheFileThatHasIt()
    {
        var result = ContentTree.Valid().Write(ContentTree.Items, "{ \"items\": [ ").Load();

        Assert.That(result.Errors, Has.Count.EqualTo(1));
        Assert.That(result.Errors[0].File, Is.EqualTo(ContentTree.Items));
    }

    [Test]
    public void AScenarioThatStillQueuesTasks_IsRejected_RatherThanLoadedWithoutThem()
    {
        // Initial tasks went with the old plans (room programs plan, Task 12): rooms make what orders
        // ask for. A scenario written before still naming them is told so, not run without its tasks.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"initialTransfers\": [",
                "\"initialTasks\": [ { \"schematic\": \"smelt\", \"executor\": \"refinery_a\" } ],\n  \"initialTransfers\": [")
            .Load();

        Assert.That(result.Errors.Select(e => e.Message), Has.Some.Contains("initialTasks"), string.Join("\n", Messages(result)));
    }

    [Test]
    public void ATransferQueuedOnAnUnbuiltLine_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(
                ContentTree.Scenario,
                "\"nameOverride\": \"Refinery Feed\",\n      \"from\": \"hold\",\n      \"to\": \"refinery_buffer\",\n      \"builtAtStart\": true",
                "\"nameOverride\": \"Refinery Feed\",\n      \"from\": \"hold\",\n      \"to\": \"refinery_buffer\",\n      \"builtAtStart\": false")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Path == "initialTransfers[0].executor" && e.Message.Contains("unbuilt")),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void ACommandableFacilityMissingABuiltHoldFeed_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(
                ContentTree.Scenario,
                "\"nameOverride\": \"Refinery Feed\",\n      \"from\": \"hold\",\n      \"to\": \"refinery_buffer\",\n      \"builtAtStart\": true",
                "\"nameOverride\": \"Refinery Feed\",\n      \"from\": \"hold\",\n      \"to\": \"refinery_buffer\",\n      \"builtAtStart\": false")
            .Edit(
                ContentTree.Scenario,
                "{ \"item\": \"ore\", \"from\": \"hold\", \"to\": \"refinery_buffer\", \"executor\": \"hold_to_refinery\" }",
                "{ \"item\": \"alloy\", \"from\": \"refinery_buffer\", \"to\": \"hold\", \"executor\": \"refinery_to_hold\" }")
            .Load();

        Assert.That(
            result.Errors.Any(e =>
                e.Path.StartsWith("facilities[", StringComparison.Ordinal)
                && e.Message.Contains("built route", StringComparison.Ordinal)),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void ACommandableFacilityMissingABuiltHoldReturn_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(
                ContentTree.Scenario,
                "\"nameOverride\": \"Refinery Return\",\n      \"from\": \"refinery_buffer\",\n      \"to\": \"hold\",\n      \"builtAtStart\": true",
                "\"nameOverride\": \"Refinery Return\",\n      \"from\": \"refinery_buffer\",\n      \"to\": \"hold\",\n      \"builtAtStart\": false")
            .Load();

        Assert.That(
            result.Errors.Any(e =>
                e.Path.StartsWith("facilities[", StringComparison.Ordinal)
                && e.Message.Contains("built route", StringComparison.Ordinal)),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AFailedLoad_ReturnsNoCatalog()
    {
        // A partially linked catalog is worse than none: everything downstream would treat it as
        // complete.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"hold\": \"hold\"", "\"hold\": \"nowhere\"")
            .Load();

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Catalog, Is.Null);
        Assert.That(result.Scenarios, Is.Empty);
    }
    /// <summary>
    /// A site crewed by nobody: the tree has no bot, and a site's one requirement must be a whole
    /// bot (launch holoscreen spec Decision 7), so a test about anything else asks for nothing.
    /// </summary>
    private const string NoCrew = "[]";

    /// <summary>One stratum <c>shelf</c> of the given kind and requirements; null omits the field, so a test can drop or break either.</summary>
    private static string Site(
        string? kind, string? requires, long? transit = 5, long? work = 10, string extra = "",
        string? sortie = null, string yields = """[ { "item": "alloy", "quantity": 500 } ]""", long? botLimit = 1,
        string? field = null) => $$"""
        {
          "strata": [
            {
              "id": "shelf",
              "label": "Shelf",
              {{(kind is null ? "" : $"\"kind\": \"{kind}\",")}}
              {{(requires is null ? "" : "\"requires\": " + requires + ",")}}
              "yields": {{yields}},
              {{(transit is null ? "" : $"\"transitTicks\": {transit},")}}
              {{(work is null ? "" : $"\"workTicks\": {work},")}}
              {{(sortie is null ? "" : "\"sortie\": " + sortie + ",")}}
              {{(field is null ? "" : "\"field\": " + field + ",")}}
              {{(botLimit is null ? "" : $"\"botLimit\": {botLimit},")}}
              {{extra}}
              "energyCost": 0,
              "hazardPermille": 0
            }
          ]
        }
        """;

    [Test]
    public void AStratum_LoadsItsKind_AndWhatItRequires()
    {
        // Alloy made a bot, so the site may ask for one; it yields ore, because a bot is no yield.
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items,
                "\"holdCapacity\": 500000, \"bot\": false",
                "\"holdCapacity\": 500000, \"bot\": true")
            .Write(ContentTree.Strata, Site("mining", """[ { "item": "alloy", "quantity": 1000 } ]""",
                yields: """[ { "item": "ore", "quantity": 500 } ]"""))
            .Load();

        Assert.That(Messages(result), Is.Empty);
        var site = result.Catalog!.Stratum(new StratumId("shelf"))!;
        Assert.That(site.Kind, Is.EqualTo(MissionKind.Mining));
        Assert.That(site.Requires, Is.EqualTo(new[] { new ItemAmount(new ItemId("alloy"), 1000) }));
        Assert.That(result.Catalog.Stratum(new StratumId("elsewhere")), Is.Null);
    }

    [Test]
    public void AStratumWithoutAKind_IsRejected()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site(null, NoCrew)).Load();

        Assert.That(result.Errors.Any(e => e.File == ContentTree.Strata && e.Path == "strata[0].kind"), Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AStratumKindThatIsNotAMissionKind_IsRejected_NamingTheKnownOnes()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site("raid", NoCrew)).Load();

        Assert.That(
            result.Errors.Any(e => e.Path == "strata[0].kind" && e.Message.Contains("mining, scavenging, investigation")),
            Is.True, string.Join("\n", Messages(result)));
    }

    [Test]
    public void AStratumWithoutRequires_IsRejected()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site("mining", null)).Load();

        Assert.That(result.Errors.Any(e => e.File == ContentTree.Strata && e.Path == "strata[0].requires"), Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AStratumThatRequiresNothing_Loads_BecauseASiteMayAskForNothing()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site("scavenging", "[]")).Load();

        Assert.That(Messages(result), Is.Empty);
        Assert.That(result.Catalog!.Stratum(new StratumId("shelf"))!.Requires, Is.Empty);
    }

    [Test]
    public void AStratum_LoadsItsTransitTime_AndItsWorkTime()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site("mining", NoCrew, 5, 10)).Load();

        Assert.That(Messages(result), Is.Empty);
        var site = result.Catalog!.Stratum(new StratumId("shelf"))!;
        Assert.That(site.TransitTicks, Is.EqualTo(5));
        Assert.That(site.WorkTicks, Is.EqualTo(10));
    }

    [Test]
    public void AStratum_WithoutTransitTicks_IsRejected()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site("mining", NoCrew, transit: null)).Load();

        Assert.That(result.Errors.Any(e => e.File == ContentTree.Strata && e.Path == "strata[0].transitTicks"), Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AStratum_WithoutWorkTicks_IsRejected()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site("mining", NoCrew, work: null)).Load();

        Assert.That(result.Errors.Any(e => e.File == ContentTree.Strata && e.Path == "strata[0].workTicks"), Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AStratum_WithZeroWorkTicks_IsRejected()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site("mining", NoCrew, work: 0)).Load();

        Assert.That(result.Errors.Any(e => e.File == ContentTree.Strata && e.Path == "strata[0].workTicks"), Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void ASortieSite_LoadsItsLoadAndTicks_AndHasNoWorkTicks()
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Strata, Site("mining", NoCrew, work: null, sortie: """{ "load": 100, "ticks": 40 }"""))
            .Load();

        Assert.That(Messages(result), Is.Empty);
        var site = result.Catalog!.Stratum(new StratumId("shelf"))!;
        Assert.That(site.Sortie, Is.EqualTo(new SortiePlan(100, 40)));
        Assert.That(site.WorkTicks, Is.Null);
    }

    [Test]
    public void ASiteWithBothWorkTicksAndSortie_IsRejected()
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Strata, Site("mining", NoCrew, work: 10, sortie: """{ "load": 100, "ticks": 40 }"""))
            .Load();

        Assert.That(result.Errors.Any(e => e.File == ContentTree.Strata && e.Path == "strata[0].sortie"), Is.True,
            string.Join("\n", Messages(result)));
    }

    /// <summary>One rock of 500 at 60 m, the default site's whole yield of alloy.</summary>
    private const string OneRock = """{ "rocks": [ { "distance": 60, "load": 500 } ], "cutTicks": 16, "unloadTicks": 2, "workLimit": 600 }""";

    /// <summary>The tree with alloy a bot at 10 m a tick, so a field site may be crewed by it and yield ore.</summary>
    private static MemoryContentFileSystem WithFastAlloyBot(string speed = ", \"speed\": 10000") => ContentTree.Valid()
        .Edit(ContentTree.Items, "\"holdCapacity\": 500000, \"bot\": false", $"\"holdCapacity\": 500000, \"bot\": true{speed}");

    private static string CrewedField(string field) => Site("mining", """[ { "item": "alloy", "quantity": 1000 } ]""", work: null,
        yields: """[ { "item": "ore", "quantity": 500 } ]""", field: field, botLimit: 2);

    [Test]
    public void AFieldSite_LoadsItsRocks_InMillimetres_AndItsBotsSpeed()
    {
        var result = WithFastAlloyBot().Write(ContentTree.Strata, CrewedField(OneRock)).Load();

        Assert.That(Messages(result), Is.Empty);
        var site = result.Catalog!.Stratum(new StratumId("shelf"))!;
        Assert.That(site.Field!.Rocks, Is.EqualTo(new[] { new Rock(60000, 500) }));
        Assert.That((site.Field.CutTicks, site.Field.UnloadTicks, site.Field.WorkLimit), Is.EqualTo((16L, 2L, 600L)));
        Assert.That((site.WorkTicks, site.Sortie), Is.EqualTo(((long?)null, (SortiePlan?)null)));
        Assert.That(result.Catalog.Item(new ItemId("alloy"))!.Speed, Is.EqualTo(10000));
    }

    [Test]
    public void AFieldSite_WithMoreThanEightRocks_IsRefused()
    {
        var rocks = string.Join(", ", Enumerable.Range(1, 9).Select(i => $$"""{ "distance": {{i * 10}}, "load": 100 }"""));
        var result = WithFastAlloyBot()
            .Write(ContentTree.Strata, Site("mining", NoCrew, work: null, yields: """[ { "item": "ore", "quantity": 900 } ]""",
                field: $$"""{ "rocks": [ {{rocks}} ], "cutTicks": 16, "unloadTicks": 2, "workLimit": 600 }"""))
            .Load();

        AssertError(result, "strata[0].field.rocks");
    }

    [Test]
    public void AFieldSite_WhoseYieldIsNotItsRocksTotal_IsRefused()
    {
        var result = WithFastAlloyBot()
            .Write(ContentTree.Strata, Site("mining", NoCrew, work: null, yields: """[ { "item": "ore", "quantity": 400 } ]""", field: OneRock))
            .Load();

        AssertError(result, "strata[0].yields");
    }

    [Test]
    public void AFieldSite_WhoseRocksAreNotNearestFirst_IsRefused()
    {
        var result = WithFastAlloyBot()
            .Write(ContentTree.Strata, Site("mining", NoCrew, work: null, yields: """[ { "item": "ore", "quantity": 200 } ]""",
                field: """{ "rocks": [ { "distance": 60, "load": 100 }, { "distance": 50, "load": 100 } ], "cutTicks": 16, "unloadTicks": 2, "workLimit": 600 }"""))
            .Load();

        AssertError(result, "strata[0].field.rocks[1].distance");
    }

    [Test]
    public void AFieldSite_WhoseBotHasNoSpeed_IsRefused()
    {
        var result = WithFastAlloyBot(speed: "").Write(ContentTree.Strata, CrewedField(OneRock)).Load();

        AssertError(result, "strata[0].requires[0]");
    }

    [Test]
    public void ASite_AuthoringFieldAndWorkTicks_IsRefused()
    {
        var result = WithFastAlloyBot()
            .Write(ContentTree.Strata, Site("mining", NoCrew, work: 10, yields: """[ { "item": "ore", "quantity": 500 } ]""", field: OneRock))
            .Load();

        AssertError(result, "strata[0].field");
    }

    private static void AssertError(ContentLoadResult result, string path) =>
        Assert.That(result.Errors.Any(e => e.File == ContentTree.Strata && e.Path == path), Is.True, string.Join("\n", Messages(result)));

    [Test]
    public void ASiteWithNeitherWorkTicksNorSortie_IsRejected_NamingBoth()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site("mining", NoCrew, work: null)).Load();

        Assert.That(
            result.Errors.Any(e => e.Path == "strata[0].workTicks" && e.Message.Contains("sortie")),
            Is.True, string.Join("\n", Messages(result)));
    }

    [Test]
    public void ASortieWithoutALoad_OrWithZeroTicks_IsRejected()
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Strata, Site("mining", NoCrew, work: null, sortie: """{ "ticks": 0 }"""))
            .Load();

        Assert.That(result.Errors.Any(e => e.Path == "strata[0].sortie.load"), Is.True, string.Join("\n", Messages(result)));
        Assert.That(result.Errors.Any(e => e.Path == "strata[0].sortie.ticks"), Is.True, string.Join("\n", Messages(result)));
    }

    [Test]
    public void ASortieSiteYieldingTwoItems_IsRejected()
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Strata, Site("mining", NoCrew, work: null, sortie: """{ "load": 100, "ticks": 40 }""",
                yields: """[ { "item": "alloy", "quantity": 500 }, { "item": "ore", "quantity": 500 } ]"""))
            .Load();

        Assert.That(result.Errors.Any(e => e.Path == "strata[0].yields"), Is.True, string.Join("\n", Messages(result)));
    }

    [Test]
    public void ASortieSiteOfMoreThanEightSorties_IsRejected()
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Strata, Site("mining", NoCrew, work: null, sortie: """{ "load": 20, "ticks": 40 }"""))
            .Load();

        Assert.That(
            result.Errors.Any(e => e.Path == "strata[0].sortie.load" && e.Message.Contains("8")),
            Is.True, string.Join("\n", Messages(result)));
    }

    [Test]
    public void ACraftHold_OnAMissionDock_Loads()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Facilities, "\"type\": \"extractor\",", "\"type\": \"mission_dock\", \"craftHold\": 100000, \"craftBays\": 2,")
            .Load();

        Assert.That(Messages(result), Is.Empty);
        Assert.That(result.Catalog!.Facility(new FacilityArchetypeId("collector"))!.CraftHold, Is.EqualTo(100000));
        Assert.That(result.Catalog.Facility(new FacilityArchetypeId("collector"))!.CraftBays, Is.EqualTo(2));
    }

    [Test]
    public void AMissionDockWithoutACraftHold_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Facilities, "\"type\": \"extractor\",", "\"type\": \"mission_dock\", \"craftBays\": 2,")
            .Load();

        Assert.That(result.Errors.Any(e => e.File == ContentTree.Facilities && e.Path == "facilities[1].craftHold"), Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void ACraftHold_OnAFacilityThatIsNotADock_IsRejected()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Facilities, "\"type\": \"matter_reactor\",", "\"type\": \"matter_reactor\", \"craftHold\": 100000,")
            .Load();

        Assert.That(result.Errors.Any(e => e.File == ContentTree.Facilities && e.Path == "facilities[0].craftHold"), Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void ADockWithoutCraftBays_IsRefused_NamingTheArchetype()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Facilities, "\"type\": \"extractor\",", "\"type\": \"mission_dock\", \"craftHold\": 100000,")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Facilities && e.Path == "facilities[1].craftBays" && e.Message.Contains("required")),
            Is.True, string.Join("\n", Messages(result)));
        Assert.That(result.Succeeded, Is.False);
    }

    [Test]
    public void CraftBaysOnAnArchetypeThatIsNotADock_IsRefused()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Facilities, "\"type\": \"matter_reactor\",", "\"type\": \"matter_reactor\", \"craftBays\": 2,")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Facilities && e.Path == "facilities[0].craftBays" && e.Message.Contains("only a mission_dock")),
            Is.True, string.Join("\n", Messages(result)));
    }

    [Test]
    public void ACraftBaysOfZero_IsRefused()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Facilities, "\"type\": \"extractor\",", "\"type\": \"mission_dock\", \"craftHold\": 100000, \"craftBays\": 0,")
            .Load();

        Assert.That(result.Errors.Any(e => e.File == ContentTree.Facilities && e.Path == "facilities[1].craftBays"), Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void ASiteWithoutABotLimit_IsRefused_NamingTheSite()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site("mining", NoCrew, botLimit: null)).Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Strata && e.Path == "strata[0].botLimit" && e.Message.Contains("required")),
            Is.True, string.Join("\n", Messages(result)));
    }

    [Test]
    public void ABotLimitOfZero_IsRefused()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site("mining", NoCrew, botLimit: 0)).Load();

        Assert.That(result.Errors.Any(e => e.File == ContentTree.Strata && e.Path == "strata[0].botLimit"), Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void ABotLimit_LoadsOntoItsSite()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site("mining", NoCrew, botLimit: 3)).Load();

        Assert.That(Messages(result), Is.Empty);
        Assert.That(result.Catalog!.Stratum(new StratumId("shelf"))!.BotLimit, Is.EqualTo(3));
    }

    [Test]
    public void TheShippedVessel_AuthorsTwoBaysAndTheSitesLimits()
    {
        Assert.That(Shipped.Catalog.Facility(new FacilityArchetypeId("mission_dock"))!.CraftBays, Is.EqualTo(2));
        Assert.That(Shipped.Catalog.Stratum(new StratumId("shallow_rift"))!.BotLimit, Is.EqualTo(2));
        Assert.That(Shipped.Catalog.Stratum(new StratumId("native_day_behind"))!.BotLimit, Is.EqualTo(1));
    }

    [Test]
    public void AStratum_StillNamingTravelTicks_IsRejectedAsAnUnknownField()
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Strata, Site("mining", NoCrew, extra: "\"travelTicks\": 10,")).Load();

        Assert.That(result.Succeeded, Is.False, "a file still naming the round trip must not load");
        Assert.That(result.Errors.Any(e => e.File == ContentTree.Strata && e.Message.Contains("travelTicks")), Is.True,
            string.Join("\n", Messages(result)));
    }

    private static string Report(ContentLoadResult result) =>
        string.Join("\n", result.Errors.Select(e => e.ToString()));

    // Moved unchanged from WorkpieceLoaderTests when the workpiece tier went (room programs spec,
    // Decision 8): the unit rule they hold is still enforced.
    [Test]
    public void AnItemWithNoUnit_IsReported_NotDefaulted()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, ", \"unit\": \"kg\" },", " },")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Items && e.Path == "items[0].unit"),
            Is.True, Report(result));
    }

    [Test]
    public void AnItemWithAnUnknownUnit_IsReported()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Items, ", \"unit\": \"kg\" },", ", \"unit\": \"t\" },")
            .Load();

        Assert.That(
            result.Errors.Any(e => e.File == ContentTree.Items && e.Path == "items[0].unit"
                && e.Message.Contains("\"kg\"") && e.Message.Contains("\"count\"")),
            Is.True, Report(result));
    }
}
