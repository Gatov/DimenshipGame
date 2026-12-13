using Dimenship.Core.Content;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// A scenario's intro and <c>basedOn</c>
/// (<c>docs/superpowers/specs/2026-12-12-projection-panel-and-campaign-intro-design.md</c>,
/// Decisions 11 and 16). Each test takes the valid tree and changes one thing.
/// </summary>
public class ScenarioIntroLoaderTests
{
    private const string Guided = "scenarios/guided.json";

    private const string AnIntro = """
        "intro": {
            "kicker": "TEST STRATUM",
            "title": "A title that fits.",
            "body": [ { "text": "One paragraph.", "art": "first" }, { "text": "Another one." } ]
          },
        """;

    private static IReadOnlyList<string> Messages(ContentLoadResult result) =>
        result.Errors.Select(e => e.ToString()).ToList();

    private static MemoryContentFileSystem WithIntro(string intro) =>
        ContentTree.Valid().Edit(ContentTree.Scenario, "\"label\": \"Test Vessel\",", "\"label\": \"Test Vessel\",\n" + intro);

    /// <summary>The valid tree plus a second scenario based on its vessel, listed first.</summary>
    private static MemoryContentFileSystem WithGuided(string body) =>
        ContentTree.Valid()
            .Edit(ContentTree.Manifest, "\"scenarios\": [ \"vessel.json\" ]", "\"scenarios\": [ \"guided.json\", \"vessel.json\" ]")
            .Write(Guided, "{ " + body + " }");

    private static void AssertOneError(ContentLoadResult result, string file, string path, string fragment)
    {
        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Count(e => e.File == file && e.Path == path && e.Message.Contains(fragment)),
            Is.EqualTo(1),
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AScenarioWithoutAnIntro_OpensWithNone()
    {
        Assert.That(ContentTree.Valid().Load().Scenarios.Single().Intro, Is.Null);
    }

    [Test]
    public void AnIntro_IsCarriedOnTheScenario_AsWritten()
    {
        var result = WithIntro(AnIntro).Load();

        Assert.That(Messages(result), Is.Empty);
        var intro = result.Scenarios.Single().Intro!;
        Assert.That(intro.Kicker, Is.EqualTo("TEST STRATUM"));
        Assert.That(intro.Title, Is.EqualTo("A title that fits."));
        Assert.That(intro.Body, Is.EqualTo(new[] { new IntroParagraph("One paragraph.", "first"), new IntroParagraph("Another one.", null) }));
    }

    [Test]
    public void ATitleLongerThanThePanel_FailsAtLoad_NamingTheField()
    {
        var title = new string('x', ScenarioIntro.MaxTitleLength + 1);
        var result = WithIntro(AnIntro.Replace("A title that fits.", title)).Load();

        AssertOneError(result, ContentTree.Scenario, "intro.title", $"at most {ScenarioIntro.MaxTitleLength}");
    }

    [Test]
    public void AKickerOrParagraphLongerThanThePanel_FailsAtLoad_EachNamed()
    {
        var result = WithIntro(AnIntro
                .Replace("TEST STRATUM", new string('k', ScenarioIntro.MaxKickerLength + 1))
                .Replace("Another one.", new string('p', ScenarioIntro.MaxParagraphLength + 1)))
            .Load();

        AssertOneError(result, ContentTree.Scenario, "intro.kicker", "fit the panel");
        AssertOneError(result, ContentTree.Scenario, "intro.body[1].text", "fit the panel");
    }

    [Test]
    public void TextExactlyAtItsLimit_Fits()
    {
        var result = WithIntro(AnIntro.Replace("A title that fits.", new string('x', ScenarioIntro.MaxTitleLength))).Load();

        Assert.That(Messages(result), Is.Empty);
    }

    [Test]
    public void MoreParagraphsThanThePanelHolds_IsAnError()
    {
        var result = WithIntro(AnIntro.Replace("{ \"text\": \"Another one.\" }", "{ \"text\": \"Two.\" }, { \"text\": \"Three.\" }, { \"text\": \"Four.\" }, { \"text\": \"Five.\" }")).Load();

        AssertOneError(result, ContentTree.Scenario, "intro.body", "at most 4");
    }

    [Test]
    public void AnIntroWithNoBody_IsAnError()
    {
        var result = WithIntro(AnIntro.Replace("[ { \"text\": \"One paragraph.\", \"art\": \"first\" }, { \"text\": \"Another one.\" } ]", "[]")).Load();

        AssertOneError(result, ContentTree.Scenario, "intro.body", "one to 4");
    }

    [Test]
    public void ALineBreakInsideAParagraph_IsRefused_BecauseAParagraphIsOneEntry()
    {
        var result = WithIntro(AnIntro.Replace("One paragraph.", "One para-\\ngraph.")).Load();

        AssertOneError(result, ContentTree.Scenario, "intro.body[0].text", "a line break");
    }

    [Test]
    public void Markup_IsRefused_RatherThanShownLiterally()
    {
        var result = WithIntro(AnIntro.Replace("A title that fits.", "A [b]bold[/b] title")).Load();

        AssertOneError(result, ContentTree.Scenario, "intro.title", "no markup");
    }

    [Test]
    public void ArtNamedByPath_IsRefused_BecauseItNamesADrawingNotAFolder()
    {
        var result = WithIntro(AnIntro.Replace("\"art\": \"first\"", "\"art\": \"demo/first.svg\"")).Load();

        AssertOneError(result, ContentTree.Scenario, "intro.body[0].art", "names a drawing");
    }

    [Test]
    public void ABlankTitle_IsAnError()
    {
        var result = WithIntro(AnIntro.Replace("A title that fits.", "   ")).Load();

        AssertOneError(result, ContentTree.Scenario, "intro.title", "blank");
    }

    [Test]
    public void AnUnknownIntroField_IsALoadError()
    {
        var result = WithIntro(AnIntro.Replace("\"kicker\"", "\"subtitle\": \"x\", \"kicker\"")).Load();

        Assert.That(result.Errors.Any(e => e.File == ContentTree.Scenario && e.Message.Contains("subtitle")), Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AScenarioBasedOnAnother_TakesItsVesselWhole_AndKeepsItsOwnIdLabelAndIntro()
    {
        var result = WithGuided("\"id\": \"guided\", \"label\": \"Guided\", \"basedOn\": \"vessel\", " + AnIntro.TrimEnd().TrimEnd(',')).Load();

        Assert.That(Messages(result), Is.Empty);
        var guided = result.Scenarios.Single(s => s.Id == "guided");
        var vessel = result.Scenarios.Single(s => s.Id == "vessel");
        Assert.That(guided.Label, Is.EqualTo("Guided"));
        Assert.That(guided.Intro!.Title, Is.EqualTo("A title that fits."));
        Assert.That(vessel.Intro, Is.Null, "the base keeps its own intro, which is none");
        Assert.That(guided.Facilities, Is.SameAs(vessel.Facilities));
        Assert.That(guided.Routes, Is.SameAs(vessel.Routes));
        Assert.That(guided.Storages, Is.SameAs(vessel.Storages));
        Assert.That(guided.Hold, Is.EqualTo(vessel.Hold));
        Assert.That(guided.EnergyCapacity, Is.EqualTo(vessel.EnergyCapacity));
    }

    [Test]
    public void Scenarios_KeepManifestOrder_EvenThoughABasedOneLinksLast()
    {
        var result = WithGuided("\"id\": \"guided\", \"label\": \"Guided\", \"basedOn\": \"vessel\"").Load();

        Assert.That(result.Scenarios.Select(s => s.Id), Is.EqualTo(new[] { "guided", "vessel" }));
    }

    [Test]
    public void EachVesselFieldBesideBasedOn_IsItsOwnError()
    {
        var result = WithGuided(
                "\"id\": \"guided\", \"label\": \"Guided\", \"basedOn\": \"vessel\", \"energyCapacity\": 5, \"hold\": \"hold\"")
            .Load();

        AssertOneError(result, Guided, "energyCapacity", "beside basedOn");
        AssertOneError(result, Guided, "hold", "beside basedOn");
    }

    [Test]
    public void BasedOnAScenarioNotListed_IsAnError()
    {
        var result = WithGuided("\"id\": \"guided\", \"label\": \"Guided\", \"basedOn\": \"elsewhere\"").Load();

        AssertOneError(result, Guided, "basedOn", "no scenario 'elsewhere'");
    }

    [Test]
    public void BasedOnAScenarioThatIsItselfBased_IsRefused_OneLevelOnly()
    {
        var result = WithGuided("\"id\": \"guided\", \"label\": \"Guided\", \"basedOn\": \"vessel\"")
            .Edit(ContentTree.Manifest, "\"guided.json\", ", "\"guided.json\", \"twice.json\", ")
            .Write("scenarios/twice.json", "{ \"id\": \"twice\", \"label\": \"Twice\", \"basedOn\": \"guided\" }")
            .Load();

        AssertOneError(result, "scenarios/twice.json", "basedOn", "itself based");
    }

    [Test]
    public void ABaseThatFailsToLink_IsReportedOnce_NotAgainForTheScenarioBasedOnIt()
    {
        var result = WithGuided("\"id\": \"guided\", \"label\": \"Guided\", \"basedOn\": \"vessel\"")
            .Edit(ContentTree.Scenario, "\"energyCapacity\": 10000", "\"energyCapacity\": 0")
            .Load();

        Assert.That(result.Errors.Any(e => e.File == ContentTree.Scenario), Is.True);
        Assert.That(result.Errors.Any(e => e.File == Guided), Is.False, string.Join("\n", Messages(result)));
    }

    [Test]
    public void TwoScenariosWithOneId_IsAnError_BecauseASaveNamesItsScenarioById()
    {
        var result = WithGuided("\"id\": \"vessel\", \"label\": \"Guided\", \"basedOn\": \"vessel\"").Load();

        Assert.That(
            result.Errors.Any(e => e.Path == "id" && e.Message.Contains("also the id of")),
            Is.True,
            string.Join("\n", Messages(result)));
    }

    [Test]
    public void AGameOfABasedScenario_SavesUnderItsOwnId_AndLoadsBack()
    {
        var result = WithGuided("\"id\": \"guided\", \"label\": \"Guided\", \"basedOn\": \"vessel\"").Load();
        var guided = result.Scenarios.Single(s => s.Id == "guided");
        var state = ScenarioSeeder.Seed(result.Catalog!, guided);

        var written = WorldSave.Write(result.Catalog!, state);
        var loaded = WorldSave.Read(written, result.Catalog!, result.Scenarios);

        Assert.That(state.ScenarioId, Is.EqualTo("guided"));
        Assert.That(loaded.Errors, Is.Empty);
        Assert.That(WorldSave.Write(result.Catalog!, loaded.State!), Is.EqualTo(written));
    }
}
