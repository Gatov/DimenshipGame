using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The computers a vessel may have (<c>catalog/computers.json</c>) and the micro-cores a facility takes of one
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decisions 1, 2 and 5). Each test breaks one thing of
/// <see cref="ContentTree.WithComputer"/>.
/// </summary>
public class ComputerCatalogTests
{
    private const string Sinks = "\"sinks\": [ \"stabilization_field\" ],";

    private const string Entry = "\"computing\": { \"column\": 3, \"row\": 0, \"badge\": \"C\", \"model\": \"thinker\" },";

    private static string Report(ContentLoadResult result) => string.Join("\n", result.Errors.Select(e => e.ToString()));

    private static void AssertOneError(ContentLoadResult result, string file, string path, string fragment)
    {
        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Count(e => e.File == file && e.Path == path && e.Message.Contains(fragment)), Is.EqualTo(1), Report(result));
    }

    [Test]
    public void TheShippedComputer_HasTheSpecsFigures()
    {
        Assert.That(Shipped.Catalog.Computers, Is.EqualTo(new[]
        {
            new ComputerDefinition(
                new ComputerId("central_computing_mk1"), "Central Computing Mk1", Capacity: 23_000, PowerDraw: 300, PowerPerCore: 20,
                PerProgramStep: 50, Simulation: 8_000, Research: 6_000,
                Scan: new ComputerScan(600, "recon")),
        }));
        Assert.That(Shipped.DefaultVessel.EnergyCapacity, Is.EqualTo(11_000));
    }

    [TestCase("matter_reactor", 1_000, 4_000)]
    [TestCase("factory", 1_000, 4_000)]
    [TestCase("mission_dock", 500, 0)]
    [TestCase("hydrogen_extractor", 500, 500)]
    public void AShippedFacility_HasTheSpecsShare(string id, long standing, long working)
    {
        var archetype = Shipped.Catalog.Facility(new FacilityArchetypeId(id))!;

        Assert.That((archetype.CoresStanding, archetype.CoresWorking), Is.EqualTo((standing, working)));
    }

    [Test]
    public void AComputer_IsReadIntoTheCatalog()
    {
        var result = ContentTree.WithComputer().Load();

        Assert.That(result.Errors, Is.Empty, Report(result));
        var thinker = new ComputerDefinition(new ComputerId("thinker"), "Thinker", 8_000, 250, 30, 40, 3_000, 2_000, new ComputerScan(70));
        Assert.That(result.Catalog!.Computers, Is.EqualTo(new[] { thinker }));
        Assert.That(result.Catalog.Computer(new ComputerId("thinker")), Is.EqualTo(thinker));
        Assert.That(result.Catalog.Computer(new ComputerId("abacus")), Is.Null);
    }

    [Test]
    public void AFacilitysShare_IsReadOntoItsArchetype()
    {
        var refinery = ContentTree.Valid().Load().Catalog!.Facility(new FacilityArchetypeId("refinery"))!;

        Assert.That((refinery.CoresStanding, refinery.CoresWorking), Is.EqualTo((100, 400)));
    }

    [TestCase("label", "\"label\": \"Thinker\", ")]
    [TestCase("capacity", "\"capacity\": 8000, ")]
    [TestCase("powerDraw", "\"powerDraw\": 250, ")]
    [TestCase("powerPerCore", "\"powerPerCore\": 30,")]
    [TestCase("perProgramStep", "\"perProgramStep\": 40, ")]
    [TestCase("simulation", "\"simulation\": 3000, ")]
    [TestCase("research", ", \"research\": 2000")]
    public void AComputer_WithoutAFigure_IsRefused(string figure, string text)
    {
        var result = ContentTree.WithComputer().Edit(ContentTree.Computers, text, string.Empty).Load();

        AssertOneError(result, ContentTree.Computers, $"computers[0].{figure}", "is required.");
    }

    /// <summary>A need or a capacity of nothing is a computer that does nothing; a draw or a step may cost nothing.</summary>
    [TestCase("capacity", 8000, 0, "has to be positive")]
    [TestCase("simulation", 3000, 0, "has to be positive")]
    [TestCase("research", 2000, 0, "has to be positive")]
    [TestCase("powerDraw", 250, -1, "cannot be negative")]
    [TestCase("powerPerCore", 30, -1, "cannot be negative")]
    [TestCase("perProgramStep", 40, -1, "cannot be negative")]
    public void AFigureOutOfRange_IsRefused(string figure, long from, long to, string fragment)
    {
        var result = ContentTree.WithComputer().Edit(ContentTree.Computers, $"\"{figure}\": {from}", $"\"{figure}\": {to}").Load();

        AssertOneError(result, ContentTree.Computers, $"computers[0].{figure}", fragment);
    }

    /// <summary>A simulation bigger than its computer would leave SIMULATE off for good, with a reason the player can do nothing about.</summary>
    [TestCase("simulation", 3000)]
    [TestCase("research", 2000)]
    public void ANeedNoComputerCouldMeet_IsRefused(string need, long from)
    {
        var result = ContentTree.WithComputer().Edit(ContentTree.Computers, $"\"{need}\": {from}", $"\"{need}\": 8001").Load();

        AssertOneError(result, ContentTree.Computers, $"computers[0].{need}", "needs 8001 and the computer has 8000");
    }

    [Test]
    public void TwoComputersOfOneId_AreRefused()
    {
        var one = "{ \"id\": \"thinker\", \"label\": \"Thinker\", \"capacity\": 8000, \"powerDraw\": 250, \"powerPerCore\": 30, "
            + "\"perProgramStep\": 40, \"simulation\": 3000, \"research\": 2000 }";
        var result = ContentTree.Valid().Write(ContentTree.Computers, $"{{ \"computers\": [ {one}, {one} ] }}").Load();

        AssertOneError(result, ContentTree.Computers, "computers[1].id", "is declared twice.");
    }

    [TestCase("coresStanding", "\"coresStanding\": 100,")]
    [TestCase("coresWorking", "\"coresWorking\": 400,")]
    public void AFacility_WithoutItsCores_IsRefused(string field, string text)
    {
        var result = ContentTree.Valid().Edit(ContentTree.Facilities, text, string.Empty).Load();

        AssertOneError(result, ContentTree.Facilities, $"facilities[0].{field}", "is required.");
    }

    [Test]
    public void AFactory_WithNoWorkingCores_IsRefused()
    {
        var result = ContentTree.Valid().Edit(ContentTree.Facilities, "\"coresWorking\": 400,", "\"coresWorking\": 0,").Load();

        AssertOneError(result, ContentTree.Facilities, "facilities[0].coresWorking", "has to be positive");
    }

    [Test]
    public void ANegativeStandingShare_IsRefused()
    {
        var result = ContentTree.Valid().Edit(ContentTree.Facilities, "\"coresStanding\": 100,", "\"coresStanding\": -1,").Load();

        AssertOneError(result, ContentTree.Facilities, "facilities[0].coresStanding", "cannot be negative");
    }

    /// <summary>A pad is never working, so a number here would be one nobody reads.</summary>
    [Test]
    public void AMissionDock_ThatClaimsWorkingCores_IsRefused()
    {
        MemoryContentFileSystem Dock(int working) => ContentTree.Valid().Edit(
            ContentTree.Facilities,
            "\"facilities\": [",
            "\"facilities\": [ { \"id\": \"dock\", \"label\": \"Dock\", \"type\": \"mission_dock\", \"standingPowerDraw\": 0, \"switchOverTicks\": 0, "
            + $"\"bufferPermille\": 25, \"coresStanding\": 50, \"coresWorking\": {working}, \"commandable\": true, \"constructionUnit\": null, "
            + "\"purpose\": \"Test dock.\", \"craftHold\": 1000, \"craftBays\": 1 },");

        Assert.That(Dock(0).Load().Errors, Is.Empty, Report(Dock(0).Load()));
        AssertOneError(Dock(1).Load(), ContentTree.Facilities, "facilities[0].coresWorking", "a mission_dock is never working");
    }

    /// <summary>
    /// The tree draws 4,550 standing; the computer 250 to be on and 240 more with every micro-core busy. A capacity between the two
    /// sums is a vessel whose idle computer fits and whose busy one does not.
    /// </summary>
    [Test]
    public void AFullComputer_CountsInTheStandingDraw()
    {
        MemoryContentFileSystem Vessel(long energy) => ContentTree.WithComputer()
            .Edit(ContentTree.Scenario, Sinks, $"{Entry}\n{Sinks}")
            .Edit(ContentTree.Scenario, "\"energyCapacity\": 10000", $"\"energyCapacity\": {energy}");

        AssertOneError(Vessel(5_039).Load(), ContentTree.Scenario, "energyCapacity", "standing draw is 5040");
        Assert.That(Vessel(5_040).Load().Errors, Is.Empty, Report(Vessel(5_040).Load()));
    }

    /// <summary>The second sum, of everything a campaign may ever build, counts it as the first does.</summary>
    [Test]
    public void AFullComputer_CountsInWhatTheCampaignMayBuild()
    {
        var result = ContentTree.WithComputer()
            .Edit(ContentTree.Scenario, Sinks, $"{Entry}\n{Sinks}")
            .Edit(ContentTree.Scenario, "\"energyCapacity\": 10000", "\"energyCapacity\": 5100")
            .Edit(
                ContentTree.Scenario, "\"routes\": [",
                "\"routes\": [ { \"id\": \"spare_feed\", \"archetype\": \"feed\", \"from\": \"hold\", \"to\": \"refinery_buffer\", \"builtAtStart\": false },")
            .Load();

        AssertOneError(result, ContentTree.Scenario, "energyCapacity", "5040 at the opening but 5240");
    }

    [Test]
    public void DrawAt_RoundsDown()
    {
        var computer = Shipped.Catalog.Computers.Single();

        Assert.That(computer.DrawAt(0), Is.EqualTo(300));
        Assert.That(computer.DrawAt(12_449), Is.EqualTo(548));
        Assert.That(computer.DrawAt(computer.Capacity), Is.EqualTo(760));
    }
}
