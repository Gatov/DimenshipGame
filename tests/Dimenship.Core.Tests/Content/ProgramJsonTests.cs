using System.Text.Json;
using Dimenship.Core.Content.Json;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Programs;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The written form of a facility's program (facility programs spec, Decision 8), which the shipped file
/// and a save share: everything the tree can hold comes back as it was, and what cannot be read is refused
/// at its place.
/// </summary>
public class ProgramJsonTests
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>One rule holding every condition and every action the language has, whether or not they could run.</summary>
    private static readonly ProgramRule Everything = new("Everything", new RuleStep[]
    {
        SpecPrograms.If(new StockIs(DefaultVessel.MatterMix, Comparison.LessOrEqual, 500_000), new RuleStep[] { new UnloadThis() }, Array.Empty<RuleStep>()),
        SpecPrograms.If(new StorageFillIs(Comparison.NotEqual, 80), new RuleStep[] { new TakeOrderedWork(SpecPrograms.All) }),
        SpecPrograms.If(new StockCovers(DefaultVessel.Hydrogen, 3), new RuleStep[] { new SetJob(DefaultVessel.Component, SpecPrograms.FullRuns(2)) }),
        new SetJob(DefaultVessel.Component, SpecPrograms.Amount(4_000)),
        new SetJob(DefaultVessel.BasicMetals, SpecPrograms.UpToNeedAmount(250_000)),
    });

    [Test]
    public void WhatIsWritten_IsReadBackAsItWas() => Assert.Multiple(() =>
    {
        foreach (var rules in new[]
                 {
                     SpecPrograms.Basic.Rules, SpecPrograms.FullLoad.Rules, SpecPrograms.BasicReactor.Rules, SpecPrograms.Empty.Rules,
                     SpecPrograms.UnloadBelow80.Rules, SpecPrograms.MakesItsParts, new[] { Everything },
                 })
        {
            var text = JsonSerializer.Serialize(ProgramJson.Write(rules), Options);

            var read = Read(text, out var refused);

            Assert.That(refused, Is.Empty);
            Assert.That(JsonSerializer.Serialize(ProgramJson.Write(read!), Options), Is.EqualTo(text));
            Assert.That(Text(read!), Is.EqualTo(Text(rules)));
        }
    });

    [Test]
    public void ItIsWritten_WithoutTheFieldsAStepDoesNotUse() =>
        Assert.That(
            JsonSerializer.Serialize(ProgramJson.Write(new[] { SpecPrograms.Job(new SetJob(DefaultVessel.Component, SpecPrograms.UpToNeed(5))) }), Options),
            Is.EqualTo("""[{"name":"Choose a job","body":[{"job":"product","item":"component","size":"up_to_need","fullRuns":5}]}]"""));

    [TestCase("""{ "job": "product", "load": "job_needs" }""", "rules[0].body[0]")]
    [TestCase("""{ }""", "rules[0].body[0]")]
    [TestCase("""{ "if": "no_job", "item": "component", "then": [] }""", "rules[0].body[0].item")]
    [TestCase("""{ "if": "hungry", "then": [] }""", "rules[0].body[0].if")]
    [TestCase("""{ "if": "need", "item": "component", "compare": "=>", "amount": 0, "then": [] }""", "rules[0].body[0].compare")]
    [TestCase("""{ "if": "need", "item": "component", "compare": ">", "then": [] }""", "rules[0].body[0].amount")]
    [TestCase("""{ "if": "storage_fill", "compare": "<", "then": [] }""", "rules[0].body[0].percent")]
    [TestCase("""{ "if": "no_job" }""", "rules[0].body[0].then")]
    [TestCase("""{ "job": "product", "size": "exactly", "fullRuns": 1 }""", "rules[0].body[0].item")]
    [TestCase("""{ "job": "ordered_work", "size": "all", "fullRuns": 1 }""", "rules[0].body[0].fullRuns")]
    [TestCase("""{ "job": "product", "item": "component", "size": "exactly", "fullRuns": 1, "amount": 4000 }""", "rules[0].body[0].amount")]
    [TestCase("""{ "job": "product", "item": "component", "size": "exactly" }""", "rules[0].body[0].fullRuns")]
    [TestCase("""{ "job": "ordered_work", "fullRuns": 1 }""", "rules[0].body[0].size")]
    [TestCase("""{ "if": "stock_for", "item": "matter_mix", "runs": 99999999999, "then": [] }""", "rules[0].body[0].runs")]
    [TestCase("""{ "job": "anything", "size": "all" }""", "rules[0].body[0].job")]
    [TestCase("""{ "load": "item" }""", "rules[0].body[0].item")]
    [TestCase("""{ "load": "job_needs", "then": [] }""", "rules[0].body[0].then")]
    [TestCase("""{ "unload": "that" }""", "rules[0].body[0].unload")]
    public void WhatCannotBeRead_IsRefusedAtItsPlace(string step, string path)
    {
        var read = Read($$"""[ { "name": "Choose a job", "body": [ {{step}} ] } ]""", out var refused);

        Assert.That(read, Is.Null);
        Assert.That(refused, Is.EqualTo(new[] { path }));
    }

    [TestCase("""[ { "body": [] } ]""", "rules[0].name")]
    [TestCase("""[ { "name": "Choose a job" } ]""", "rules[0].body")]
    [TestCase("null", "rules")]
    public void ARuleThatCannotBeRead_IsRefusedAtItsPlace(string rules, string path)
    {
        Assert.That(Read(rules, out var refused), Is.Null);
        Assert.That(refused, Is.EqualTo(new[] { path }));
    }

    private static IReadOnlyList<ProgramRule>? Read(string json, out List<string> refused)
    {
        var paths = new List<string>();
        var rules = ProgramJson.Read(JsonSerializer.Deserialize<IReadOnlyList<RuleDto>>(json, Options), (path, _) => paths.Add(path));
        refused = paths;
        return rules;
    }

    private static IEnumerable<string> Text(IReadOnlyList<ProgramRule> rules) =>
        RuleText.Lines(new FacilityProgram(new ProgramId("t"), "T", FacilityType.Factory, rules), Shipped.Catalog).Select(l => l.Text);
}
