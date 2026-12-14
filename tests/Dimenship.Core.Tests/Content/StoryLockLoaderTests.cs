using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// A site's optional <c>unlock</c> and a scenario's <c>storyLocks</c> (launch holoscreen spec, step C).
/// Each loader test takes the valid tree and changes one thing; the two fidelity tests read the
/// shipped content, which is where the lock is actually authored.
/// </summary>
public class StoryLockLoaderTests
{
    private const string Guided = "scenarios/guided.json";

    private static IReadOnlyList<string> Messages(ContentLoadResult result) =>
        result.Errors.Select(e => e.ToString()).ToList();

    private static string Site(string extra) => $$"""
        {
          "strata": [
            {
              "id": "shelf",
              "label": "Shelf",
              "kind": "mining",
              "requires": [],
              "yields": [ { "item": "alloy", "quantity": 500 } ],
              "transitTicks": 5,
              "workTicks": 10,
              "botLimit": 1,
              {{extra}}
              "energyCost": 0,
              "hazardPermille": 0
            }
          ]
        }
        """;

    private static MemoryContentFileSystem WithGuided(string body) =>
        ContentTree.Valid()
            .Edit(ContentTree.Manifest, "\"scenarios\": [ \"vessel.json\" ]", "\"scenarios\": [ \"guided.json\", \"vessel.json\" ]")
            .Write(Guided, "{ " + body + " }");

    [Test]
    public void AnUnlock_MustMatchTheIdPattern()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site("\"unlock\": \"Lawyer Request\",")).Load();

        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Count(e => e.File == ContentTree.Strata && e.Path == "strata[0].unlock"),
            Is.EqualTo(1), string.Join("\n", Messages(result)));
    }

    [Test]
    public void AnUnlock_IsOptional()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site("")).Load();

        Assert.That(Messages(result), Is.Empty);
        Assert.That(result.Catalog!.Stratum(new StratumId("shelf"))!.Unlock, Is.Null);
    }

    [Test]
    public void AnUnlock_LoadsOntoItsSite()
    {
        var result = ContentTree.Valid().Write(ContentTree.Strata, Site("\"unlock\": \"lawyer_request\",")).Load();

        Assert.That(Messages(result), Is.Empty);
        Assert.That(result.Catalog!.Stratum(new StratumId("shelf"))!.Unlock, Is.EqualTo("lawyer_request"));
    }

    [Test]
    public void StoryLocks_IsAcceptedBesideBasedOn()
    {
        var result = WithGuided("\"id\": \"guided\", \"label\": \"Guided\", \"basedOn\": \"vessel\", \"storyLocks\": true").Load();

        Assert.That(Messages(result), Is.Empty);
        var guided = result.Scenarios.Single(s => s.Id == "guided");
        var vessel = result.Scenarios.Single(s => s.Id == "vessel");
        Assert.That(guided.StoryLocks, Is.True);
        Assert.That(vessel.StoryLocks, Is.False, "the base keeps its own, which is none");
        Assert.That(guided.Facilities, Is.SameAs(vessel.Facilities));
    }

    [Test]
    public void StoryLocks_IsAcceptedOnAScenarioWithItsOwnVessel()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"label\": \"Test Vessel\",", "\"label\": \"Test Vessel\", \"storyLocks\": true,")
            .Load();

        Assert.That(Messages(result), Is.Empty);
        Assert.That(result.Scenarios.Single().StoryLocks, Is.True);
    }

    [Test]
    public void StoryLocks_DefaultsToFalse()
    {
        Assert.That(ContentTree.Valid().Load().Scenarios.Single().StoryLocks, Is.False);
    }

    [Test]
    public void StoryLocks_RefusesAFractionalOrNonBoolean()
    {
        var result = ContentTree.Valid()
            .Edit(ContentTree.Scenario, "\"label\": \"Test Vessel\",", "\"label\": \"Test Vessel\", \"storyLocks\": 1,")
            .Load();

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.Any(e => e.File == ContentTree.Scenario), Is.True, string.Join("\n", Messages(result)));
    }

    [Test]
    public void TheShippedArchive_WaitsForTheLawyersRequest()
    {
        Assert.That(Shipped.Catalog.Stratum(new StratumId("native_archive"))!.Unlock, Is.EqualTo("lawyer_request"));
        Assert.That(Shipped.Catalog.Stratum(new StratumId("shallow_rift"))!.Unlock, Is.Null);
    }

    [Test]
    public void NoShippedScenario_HasStoryLocks_SinceTheIntroductionWasRemoved()
    {
        // The locks stay, held by the tests over in-memory trees and a test-built scenario, for a
        // guided campaign a later design may want (start screen spec, Decision 1).
        Assert.That(Shipped.Scenarios.Where(s => s.StoryLocks).Select(s => s.Id), Is.Empty);
    }
}
