using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// <c>programs.json</c> read as the small tree a room runs (room programs spec, Decision 10). Each
/// test takes the valid tree and breaks one thing in it, and the error must name the path, because
/// an author who wrote a word the language does not have has to be told where.
/// </summary>
public class ProgramLoaderTests
{
    private static IReadOnlyList<string> Messages(ContentLoadResult result) =>
        result.Errors.Select(e => e.ToString()).ToList();

    private static ContentLoadResult WithBody(string body) =>
        ContentTree.Valid()
            .Write(ContentTree.Programs, $$"""
                { "programs": [ { "id": "basic", "label": "Basic", "body": [ {{body}} ] } ] }
                """)
            .Load();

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
        Assert.That(result.Catalog!.Programs.Select(p => p.Id.Value), Is.EqualTo(new[] { "basic", "full_load" }));
        Assert.That(result.Catalog.Programs[1].Label, Is.EqualTo("Full Load"));
        Assert.That(result.Catalog.Programs[1].Body, Has.Count.EqualTo(1));
        Assert.That(result.Catalog.Programs[1].Body[0], Is.InstanceOf<WhenStep>());
    }

    [Test]
    public void AnUnknownWord_IsRefused() =>
        AssertRefusedAt(
            WithBody("""{ "when": "room_is_empty", "do": [ { "get": "everything" } ] }"""),
            "programs[0].body[0].do[0].get");

    [Test]
    public void AnUnknownReading_IsRefused() =>
        AssertRefusedAt(
            WithBody("""{ "when": "room_is_tidy", "do": [ { "get": "batch" } ] }"""),
            "programs[0].body[0].when");

    [Test]
    public void AStepWithTwoVerbs_IsRefused() =>
        AssertRefusedAt(
            WithBody("""{ "when": "room_is_empty", "do": [ { "get": "batch", "if": "total_needed_fits_room" } ] }"""),
            "programs[0].body[0].do[0]");

    [Test]
    public void AStepWithNoVerb_IsRefused() =>
        AssertRefusedAt(WithBody("""{ "do": [ { "get": "batch" } ] }"""), "programs[0].body[0]");

    [Test]
    public void AWhenWithNothingToDo_IsRefused() =>
        AssertRefusedAt(WithBody("""{ "when": "room_is_empty", "do": [] }"""), "programs[0].body[0].do");

    [Test]
    public void AnIfWithoutAnElse_Loads()
    {
        var result = WithBody("""{ "if": "total_needed_fits_room", "then": [ { "get": "total_needed" } ] }""");

        Assert.That(Messages(result), Is.Empty);
        Assert.That(((IfStep)result.Catalog!.Programs[0].Body[0]).Else, Is.Empty);
    }

    [Test]
    public void AnElseWithNothingInIt_IsRefused() =>
        AssertRefusedAt(
            WithBody("""{ "if": "total_needed_fits_room", "then": [ { "get": "total_needed" } ], "else": [] }"""),
            "programs[0].body[0].else");

    [Test]
    public void TheReactorsWords_LoadAsTheyAreWritten()
    {
        var result = WithBody("""
            { "if": "need", "item": "alloy", "then": [
                { "if": "stock", "item": "ore", "atLeast": 250000,
                  "then": [ { "make": "recipe", "recipe": "smelt", "amount": "fill" } ],
                  "else": [ { "make": "recipe", "recipe": "smelt", "amount": "batch", "runs": 10 } ] } ],
              "else": [
                { "if": "stock_is_ordered", "then": [
                  { "make": "ordered_stock", "amount": "batch", "runs": 10 } ] } ] }
            """);

        Assert.That(Messages(result), Is.Empty);
        Assert.That(ProgramText.Lines(result.Catalog!.Programs[0], 1, result.Catalog), Is.EqualTo(new[]
        {
            "if need Alloy",
            "  if Ore >= 250 kg",
            "    make Alloy from Ore, fill",
            "  else",
            "    make Alloy from Ore, batch(10)",
            "else if stock is ordered",
            "  make ordered stock, batch(10)",
        }));
    }

    private const string Make = """{ "make": "recipe", "recipe": "smelt", "amount": "fill" }""";

    [TestCase("{ \"if\": \"need\", \"item\": \"gold\", \"then\": [ MAKE ] }", "item")]
    [TestCase("{ \"if\": \"need\", \"then\": [ MAKE ] }", "item")]
    [TestCase("{ \"if\": \"need\", \"item\": \"ore\", \"atLeast\": 5, \"then\": [ MAKE ] }", "atLeast")]
    [TestCase("{ \"if\": \"stock\", \"item\": \"ore\", \"atLeast\": 0, \"then\": [ MAKE ] }", "atLeast")]
    [TestCase("{ \"if\": \"stock\", \"item\": \"ore\", \"then\": [ MAKE ] }", "atLeast")]
    [TestCase("{ \"if\": \"stock_is_ordered\", \"item\": \"ore\", \"then\": [ MAKE ] }", "item")]
    [TestCase("{ \"make\": \"recipe\", \"recipe\": \"brew\", \"amount\": \"fill\" }", "recipe")]
    [TestCase("{ \"make\": \"recipe\", \"recipe\": \"smelt\" }", "amount")]
    [TestCase("{ \"make\": \"recipe\", \"recipe\": \"smelt\", \"amount\": \"batch\" }", "runs")]
    [TestCase("{ \"make\": \"recipe\", \"recipe\": \"smelt\", \"amount\": \"batch\", \"runs\": 0 }", "runs")]
    [TestCase("{ \"make\": \"recipe\", \"recipe\": \"smelt\", \"amount\": \"fill\", \"runs\": 3 }", "runs")]
    [TestCase("{ \"make\": \"ordered_stock\", \"recipe\": \"smelt\", \"amount\": \"fill\" }", "recipe")]
    [TestCase("{ \"make\": \"recipe\", \"recipe\": \"smelt\", \"amount\": \"fill\", \"then\": [ MAKE ] }", "then")]
    [TestCase("{ \"get\": \"batch\", \"amount\": \"fill\" }", "amount")]
    public void AWordLeftOut_WrongOrMisplaced_IsRefusedByPath(string step, string field) =>
        AssertRefusedAt(WithBody(step.Replace("MAKE", Make)), $"programs[0].body[0].{field}");

    [Test]
    public void ABranchOnAVerbThatHasNone_IsRefused() =>
        AssertRefusedAt(
            WithBody("""{ "get": "batch", "then": [ { "get": "batch" } ] }"""),
            "programs[0].body[0].then");

    [Test]
    public void AnUnknownField_IsRefused_WhenTheFileIsParsed()
    {
        var result = WithBody("""{ "unless": "room_is_empty", "do": [ { "get": "batch" } ] }""");

        Assert.That(result.Succeeded, Is.False);
        Assert.That(result.Errors.Any(e => e.File == ContentTree.Programs), Is.True, string.Join("\n", Messages(result)));
    }

    [Test]
    public void TwoProgramsWithOneId_AreRefused()
    {
        var result = ContentTree.Valid()
            .Write(ContentTree.Programs, """
                { "programs": [
                  { "id": "basic", "label": "Basic", "body": [ { "get": "batch" } ] },
                  { "id": "basic", "label": "Basic Again", "body": [ { "get": "batch" } ] }
                ] }
                """)
            .Load();

        AssertRefusedAt(result, "programs[1].id");
    }

    [Test]
    public void NoPrograms_IsRefused() =>
        AssertRefusedAt(ContentTree.Valid().Write(ContentTree.Programs, """{ "programs": [] }""").Load(), "programs");

    [Test]
    public void AProgramWithNoBody_IsRefused() =>
        AssertRefusedAt(
            ContentTree.Valid()
                .Write(ContentTree.Programs, """{ "programs": [ { "id": "basic", "label": "Basic", "body": [] } ] }""")
                .Load(),
            "programs[0].body");
}
