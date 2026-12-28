using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The hangar's loader rules. The tree adds one mission dock to <see cref="ContentTree"/>, with a
/// hangar of its own and a hold of its own, and each test breaks exactly one thing about it.
/// </summary>
public class HangarLoaderTests
{
    private const string HangarLine = "\"hangar\": \"hangar\",";

    internal static MemoryContentFileSystem Tree(string hangarLine = HangarLine) =>
        ContentTree.Valid()
            .Edit(ContentTree.Facilities, "\"facilities\": [", """
                "facilities": [
                    {
                      "id": "pad",
                      "label": "Pad",
                      "type": "mission_dock",
                      "standingPowerDraw": 100,
                      "switchOverTicks": 30,
                      "bufferPermille": 25,
                      "coresStanding": 50,
                      "coresWorking": 0,
                      "commandable": false,
                      "constructionUnit": null,
                      "purpose": "Test dock.",
                      "craftHold": 100000,
                      "craftBays": 2
                    },
                """)
            .Edit(ContentTree.Storages, "\"storages\": [", """
                "storages": [
                    { "id": "hangar_store", "label": "Hangar", "capacityPermille": 30 },
                """)
            .Edit(ContentTree.Scenario, "\"storages\": [", """
                "storages": [
                    {
                      "id": "pad_hold",
                      "archetype": "facility_buffer",
                      "nameOverride": "Pad Hold",
                      "initial": []
                    },
                    {
                      "id": "hangar",
                      "archetype": "hangar_store",
                      "nameOverride": "Hangar",
                      "initial": [],
                      "placement": { "column": 3, "row": 1, "badge": "H" }
                    },
                """)
            .Edit(ContentTree.Scenario, "\"facilities\": [", $$"""
                "facilities": [
                    {
                      "id": "pad_a",
                      "archetype": "pad",
                      "nameOverride": "Pad Alpha",
                      "localStorage": "pad_hold",
                      "initialSchematic": null,
                      "builtAtStart": true,
                      {{hangarLine}}
                      "placement": { "column": 2, "row": 1, "badge": "3" }
                    },
                """);

    private static string Report(ContentLoadResult result) =>
        string.Join("\n", result.Errors.Select(e => e.ToString()));

    private static bool Names(ContentLoadResult result, string path, string text) =>
        result.Errors.Any(e => e.File == ContentTree.Scenario && e.Path == path && e.Message.Contains(text));

    [Test]
    public void AMissionDockNamingAHangar_Loads_AndKeepsIt()
    {
        var result = Tree().Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        var scenario = result.Scenarios.Single();
        Assert.That(scenario.Facilities[0].Hangar, Is.EqualTo(new Dimenship.Core.Simulation.StorageId("hangar")));
        Assert.That(scenario.Facilities[1].Hangar, Is.Null);
    }

    [Test]
    public void AMissionDockWithoutAHangar_IsRejected()
    {
        var result = Tree(hangarLine: "").Load();

        Assert.That(Names(result, "facilities[0].hangar", "is required"), Is.True, Report(result));
    }

    [Test]
    public void AHangarOnAFacilityThatIsNotAMissionDock_IsRejected()
    {
        var result = Tree()
            .Edit(ContentTree.Scenario, "\"nameOverride\": \"Refinery Alpha\",", "\"nameOverride\": \"Refinery Alpha\", \"hangar\": \"hangar\",")
            .Load();

        Assert.That(Names(result, "facilities[1].hangar", "only a mission_dock"), Is.True, Report(result));
    }

    [Test]
    public void AHangarNamingNoStorageInTheScenario_IsRejected()
    {
        var result = Tree("\"hangar\": \"nowhere\",").Load();

        Assert.That(Names(result, "facilities[0].hangar", "no storage 'nowhere'"), Is.True, Report(result));
    }

    [TestCase("hold", "is the hold")]
    [TestCase("refinery_buffer", "is a facility's local storage")]
    [TestCase("pad_hold", "is a facility's local storage")]
    public void AHangarThatIsTheHold_OrAFacilitysLocalStorage_IsRejected(string storage, string reason)
    {
        var result = Tree($"\"hangar\": \"{storage}\",").Load();

        Assert.That(Names(result, "facilities[0].hangar", reason), Is.True, Report(result));
    }

    [Test]
    public void TheShippedVessel_HasOneHangar_ThatBothPadsName_WithRoomForSixBots()
    {
        var vessel = Shipped.DefaultVessel;

        var pads = vessel.Facilities.Where(f => f.Archetype.Value == "mission_dock").ToList();
        Assert.That(pads.Select(p => p.Id), Is.EqualTo(new[] { DefaultVessel.DockA, DefaultVessel.DockB }));
        Assert.That(pads.Select(p => p.Hangar), Has.All.EqualTo(DefaultVessel.Hangar));

        var hangar = vessel.Storages.Single(s => s.Id == DefaultVessel.Hangar);
        var archetype = Shipped.Catalog.Storage(hangar.Archetype)!;
        var bot = Shipped.Catalog.Item(DefaultVessel.Hauler)!;
        Assert.That(bot.HoldCapacity * archetype.CapacityPermille / 1000, Is.EqualTo(6000));
        Assert.That(hangar.Placement, Is.Not.Null, "the hangar belongs to no card, so it needs its own cell");
    }

    [Test]
    public void TheShippedHangarLines_RunFromEachFactoryToTheHangar_AndOnlyAlphasIsBuilt()
    {
        var lines = new[] { DefaultVessel.FactoryAHangar, DefaultVessel.FactoryBHangar, DefaultVessel.FactoryCHangar }
            .Select(id => Shipped.DefaultVessel.Routes.Single(r => r.Id == id))
            .ToList();

        Assert.That(
            lines.Select(r => r.From),
            Is.EqualTo(new[] { DefaultVessel.FactoryABuffer, DefaultVessel.FactoryBBuffer, DefaultVessel.FactoryCBuffer }));
        Assert.That(lines.Select(r => r.To), Has.All.EqualTo(DefaultVessel.Hangar));
        Assert.That(lines.Select(r => r.BuiltAtStart), Is.EqualTo(new[] { true, false, false }));
    }

    /// <summary>A bot goes to its refit by the line back, so a factory that can build a bot and not be sent one would refuse every refit.</summary>
    [Test]
    public void EachShippedHangarLine_HasALineBack_AsLong_AndBuiltWhenItIs()
    {
        foreach (var (home, back) in new[]
        {
            (DefaultVessel.FactoryAHangar, DefaultVessel.HangarFactoryA),
            (DefaultVessel.FactoryBHangar, DefaultVessel.HangarFactoryB),
            (DefaultVessel.FactoryCHangar, DefaultVessel.HangarFactoryC),
        })
        {
            var (there, here) = (Shipped.DefaultVessel.Routes.Single(r => r.Id == home), Shipped.DefaultVessel.Routes.Single(r => r.Id == back));
            Assert.That((here.From, here.To, here.LengthTicks, here.BuiltAtStart, here.Archetype),
                Is.EqualTo((there.To, there.From, there.LengthTicks, there.BuiltAtStart, there.Archetype)), back.Value);
        }
    }
}
