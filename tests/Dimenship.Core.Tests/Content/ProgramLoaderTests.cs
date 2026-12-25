using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// <c>programs.json</c> read as the rules a facility runs (facility programs spec, Decisions 1 and 8). Each test
/// takes the valid tree and breaks one thing in it, and the error must name the path, because an author who
/// wrote a word the language does not have has to be told where. Every word of the written form is
/// <c>ProgramJsonTests</c>' and every rule of what may be said <c>FacilityProgramTests</c>'; what is here is that
/// the loader asks both, and what only a file of programs can get wrong.
/// </summary>
public class ProgramLoaderTests
{
    private const string Job = """{ "job": "product", "item": "alloy", "size": "up_to_need", "batches": 5 }""";

    private const string Reactors = $$"""{ "id": "basic_reactor", "label": "Basic Reactor", "for": "matter_reactor", "rules": [ { "name": "Choose a job", "body": [ {{Job}} ] } ] }""";

    private static IReadOnlyList<string> Messages(ContentLoadResult result) =>
        result.Errors.Select(e => e.ToString()).ToList();

    private static ContentLoadResult With(params string[] programs) =>
        ContentTree.Valid().Write(ContentTree.Programs, $$"""{ "programs": [ {{string.Join(", ", programs)}} ] }""").Load();

    /// <summary>
    /// One program of the given rules first, and after it the program the tree's one commandable facility, a
    /// reactor, starts on: without it every program here would be refused for a reason that is not its own.
    /// </summary>
    private static ContentLoadResult WithRules(string rules, string kind = "matter_reactor") =>
        With($$"""{ "id": "tried", "label": "Tried", "for": "{{kind}}", "rules": [ {{rules}} ] }""", Reactors);

    private static void AssertRefusedAt(ContentLoadResult result, string path)
    {
        Assert.That(result.Succeeded, Is.False);
        Assert.That(
            result.Errors.Count(e => e.File == ContentTree.Programs && e.Path == path),
            Is.EqualTo(1), string.Join("\n", Messages(result)));
    }

    [Test]
    public void TheValidTree_ReadsItsPrograms_InFileOrder()
    {
        var result = ContentTree.Valid().Load();

        Assert.That(Messages(result), Is.Empty);
        Assert.That(result.Catalog!.Programs.Select(p => p.Id.Value), Is.EqualTo(new[] { "basic", "full_load", "basic_reactor", "empty" }));
        Assert.That(result.Catalog.Programs[1].Label, Is.EqualTo("Full Load"));
        Assert.That(RuleText.Lines(result.Catalog.Programs[2], result.Catalog).Select(l => l.Text), Is.EqualTo(new[]
        {
            "CHOOSE A JOB",
            "if this has no job",
            "  if this has queued work",
            "    job = next queued work, 10",
            "LOAD FOR IT",
            "if job needs material",
            "  load what job needs",
        }));
    }

    // A word that cannot be read, a value that cannot run, and a word of another kind of facility or rule.
    [TestCase("""{ "name": "Choose a job", "body": [ { "job": "everything" } ] }""", "matter_reactor", "rules[0].body[0].job")]
    [TestCase("""{ "name": "Choose a job", "body": [ { "if": "no_job", "then": [ JOB, { } ] } ] }""", "matter_reactor", "rules[0].body[0].then[1]")]
    [TestCase("""{ "name": "Choose a job", "body": [ { "if": "no_job", "then": [] } ] }""", "matter_reactor", "rules[0].body[0].then")]
    [TestCase("""{ "name": "Choose a job", "body": [ { "job": "product", "item": "gold", "size": "up_to_need", "batches": 5 } ] }""", "matter_reactor", "rules[0].body[0].item")]
    [TestCase("""{ "name": "Choose a job", "body": [ { "job": "product", "item": "alloy", "size": "batches", "batches": 100 } ] }""", "matter_reactor", "rules[0].body[0].batches")]
    [TestCase("""{ "name": "Choose a job", "body": [ JOB ] }""", "factory", "rules[0].body[0].item")]
    [TestCase("""{ "name": "Choose a job", "body": [ JOB ] }""", "mission_dock", "rules[0].body[0]")]
    [TestCase("""{ "name": "Unload", "body": [ { "unload": "this" } ] }""", "factory", "rules[0].body[0]")]
    [TestCase("""{ "name": "Find", "body": [ { "target": "rock" } ] }""", "matter_reactor", "rules[0].body[0]")]
    [TestCase("""{ "name": "Find", "body": [ { "exit": "here" }, JOB ] }""", "matter_reactor", "rules[0].body[1]")]
    public void WhatCannotBeReadOrRun_IsRefusedByPath(string rule, string kind, string at) =>
        AssertRefusedAt(WithRules(rule.Replace("JOB", Job), kind), $"programs[0].{at}");

    [Test]
    public void AProgramOfAnyKind_MayHaveNoRules_ButMustSaySo()
    {
        Assert.That(WithRules(string.Empty, "factory").Catalog!.Programs[0].Rules, Is.Empty);
        AssertRefusedAt(With("""{ "id": "empty", "label": "Empty", "for": "mission_dock" }""", Reactors), "programs[0].rules");
    }

    [TestCase("extractor")]
    [TestCase("kitchen")]
    public void AProgramForAFacilityThatRunsNone_IsRefused(string kind) =>
        AssertRefusedAt(WithRules(string.Empty, kind), "programs[0].for");

    [Test]
    public void AProgramThatSaysNotWhatItIsFor_IsRefused() =>
        AssertRefusedAt(With("""{ "id": "basic", "label": "Basic", "rules": [] }""", Reactors), "programs[0].for");

    [Test]
    public void AKindOfFacilityWithNoProgramToStartOn_IsRefused()
    {
        var result = With("""{ "id": "basic", "label": "Basic", "for": "factory", "rules": [] }""");

        AssertRefusedAt(result, "programs");
        Assert.That(string.Join("\n", Messages(result)), Does.Contain("Refinery"));
    }

    [Test]
    public void AProductItsFacilityCannotMake_IsRefused()
    {
        var tree = ContentTree.Valid();
        tree.Write(ContentTree.Schematics, tree.ReadAllText(ContentTree.Schematics)
            .Replace("\"requiredFacilityType\": \"matter_reactor\"", "\"requiredFacilityType\": \"factory\""))
            .Write(ContentTree.Programs, $$"""{ "programs": [ {{Reactors}} ] }""");

        Assert.That(
            tree.Load().Errors.Any(e => e.File == ContentTree.Programs && e.Path.EndsWith(".item", StringComparison.Ordinal)),
            Is.True);
    }

    private static readonly string BotItems = $$"""
        {
          "items": [
            { "id": "ore", "label": "Ore", "holdCapacity": 1000000, "bot": false, "unit": "kg" },
            { "id": "alloy", "label": "Alloy", "holdCapacity": 500000, "bot": false, "unit": "kg" },
            { "id": "digger", "label": "Digger", "holdCapacity": 200000, "bot": true, "letters": "D", {{ContentTree.Frame('D')}}, "unit": "count", "targets": [ "rock" ] }
          ]
        }
        """;

    private const string BotRules =
        """[ { "name": "Go home", "body": [ { "if": "carries_cargo", "then": [ { "return": "craft" } ] } ] }, { "name": "Find", "body": [ { "if": "no_target", "then": [ { "target": "rock", "stages": [ { "where": "locks", "compare": "<", "amount": 1 }, { "sort": "distance", "order": "low" } ] } ] } ] } ]""";

    private static ContentLoadResult WithBotProgram(string kind) =>
        ContentTree.Valid()
            .Write(ContentTree.Items, BotItems)
            .Write(ContentTree.Programs, $$"""{ "programs": [ { "id": "spread", "label": "Spread", "for": "{{kind}}", "rules": {{BotRules}} }, {{Reactors}} ] }""")
            .Load();

    [Test]
    public void ABotProgram_Loads_ForAnItemThatIsABot()
    {
        // The tree makes no digger, which the items file is refused for; the programs file has nothing wrong with it.
        var result = WithBotProgram("digger");

        Assert.That(result.Errors.Where(e => e.File == ContentTree.Programs).Select(e => e.ToString()), Is.Empty);
    }

    /// <summary>The form before the target picker: a locks filter has no field to be read into, so the file does not parse.</summary>
    [Test]
    public void TheOldLocksFilter_IsRefused_WhenTheFileIsParsed()
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Items, BotItems)
            .Write(ContentTree.Programs, $$"""{ "programs": [ { "id": "spread", "label": "Spread", "for": "digger", "rules": [ { "name": "Find", "body": [ { "target": "nearest", "compare": "<", "locks": 1 } ] } ] }, {{Reactors}} ] }""")
            .Load();

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.Any(e => e.File == ContentTree.Programs && e.Message.Contains("locks")), Is.True, string.Join("\n", Messages(result)));
    }

    /// <summary><c>nearest</c> is no kind of target, so the old word is refused at its place and not read as a rock.</summary>
    [Test]
    public void TheOldNearestWord_IsRefused_AsNoKindOfTarget()
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Items, BotItems)
            .Write(ContentTree.Programs, $$"""{ "programs": [ { "id": "near", "label": "Near", "for": "digger", "rules": [ { "name": "Find", "body": [ { "target": "nearest" } ] } ] }, {{Reactors}} ] }""")
            .Load();

        AssertRefusedAt(result, "programs[0].rules[0].body[0].target");
    }

    [Test]
    public void AProgramFor_AnItemThatIsNoBot_IsRefused() => AssertRefusedAt(WithBotProgram("ore"), "programs[0].for");

    [Test]
    public void AProgramFor_AnUnknownWord_IsRefused() => AssertRefusedAt(WithBotProgram("spaceship"), "programs[0].for");

    [Test]
    public void ATargetRule_IsRefused_OnAFactoryProgram() =>
        AssertRefusedAt(WithRules("""{ "name": "Find", "body": [ { "target": "rock" } ] }""", "factory"), "programs[0].rules[0].body[0]");

    [Test]
    public void AnUnknownField_IsRefused_WhenTheFileIsParsed()
    {
        var result = WithRules("""{ "name": "Choose a job", "unless": "no_job", "body": [] }""");

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.Any(e => e.File == ContentTree.Programs), Is.True, string.Join("\n", Messages(result)));
    }

    [Test]
    public void TwoProgramsWithOneId_AreRefused() =>
        AssertRefusedAt(With(Reactors, Reactors.Replace("Basic Reactor", "Basic Again")), "programs[1].id");

    [Test]
    public void NoPrograms_IsRefused() => AssertRefusedAt(With(), "programs");
}
