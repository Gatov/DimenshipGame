using System.Runtime.CompilerServices;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Programs;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// What each word of the program language means (<c>docs/superpowers/specs/2026-12-31-program-words-design.md</c>): every word a block or a list offers is explained,
/// none that is not offered is, and the examples are programs that can run.
/// </summary>
public class ProgramWordsTests
{
    private static readonly ContentCatalog Catalog = Vessel.Catalog;
    private static readonly ProgramFor Fighters = ProgramFor.OfPurpose(Fights.Fighting);

    /// <summary>Every kind of program there is, a new purpose's with them.</summary>
    private static readonly ProgramFor[] Types = Enum.GetValues<FacilityType>().Where(ProgramCheck.HasPrograms).Select(t => (ProgramFor)t)
        .Concat(Catalog.Purposes.Where(p => p.Targets.Count > 0).Select(p => ProgramFor.OfPurpose(p.Id))).ToArray();

    /// <summary>Sandbox, where every word may be said.</summary>
    private static readonly WorldSnapshot Sandbox = new Vessel().Engine.Snapshot;

    private static WorldSnapshot Campaign(params FindId[] finds) => Sandbox with { StoryLocks = true, Finds = finds };

    private static IReadOnlyList<ProgramWord> Words(ProgramFor program, WorldSnapshot snapshot) =>
        ProgramWords.For(program, snapshot, Catalog).SelectMany(g => g.Words).ToList();

    private static string Named(ProgramFor program, WorldSnapshot snapshot) => string.Join("\n", Words(program, snapshot).Select(w => w.Word));

    [TestCaseSource(nameof(Types))]
    public void EveryWord_IsExplainedOnce_WithAnExample(ProgramFor program)
    {
        var words = Words(program, Sandbox);

        Assert.Multiple(() =>
        {
            Assert.That(words.Select(w => w.Word), Is.Unique);
            Assert.That(words.Where(w => string.IsNullOrWhiteSpace(w.Means)).Select(w => w.Word), Is.Empty, "no meaning");
            Assert.That(words.Where(w => w.Example.Count == 0).Select(w => w.Word), Is.Empty, "no example");
        });
    }

    /// <summary>
    /// The words inside the lists are the ones nobody sees before the list is opened, and a new choice in one would be missed with nothing to say so.
    /// </summary>
    [TestCaseSource(nameof(Types))]
    public void EveryBlockOffered_AndEveryChoiceInItsLists_IsOnTheList(ProgramFor program)
    {
        var words = Words(program, Sandbox).ToDictionary(w => w.Word, w => w.Means);
        var kind = program.Purpose is { } purpose ? Catalog.TargetKind(Catalog.Purpose(purpose)!.Targets[0]) : null;
        foreach (var block in ProgramBlocks.For(program, Sandbox, Catalog))
        {
            Assert.That(words.Values, Does.Contain(ProgramWords.Means(block.Step, program)), $"{block.Keyword} {block.Words}");
            foreach (var slot in ProgramBlocks.Slots(block.Step, program, Sandbox, Catalog, kind))
            {
                foreach (var option in slot.Options.Where(o => ProgramWords.Means(slot.Use, o.Id, Catalog).Length > 0))
                {
                    Assert.That(words.GetValueOrDefault(ProgramWords.Word(slot.Use, option)), Is.EqualTo(ProgramWords.Means(slot.Use, option.Id, Catalog)),
                        $"{block.Keyword} {block.Words}: {option.Label}");
                }
            }
        }
    }

    /// <summary>The members of a closed set of records, made with nothing in them, since a sentence is of the word and not of what is picked.</summary>
    private static IEnumerable<T> Every<T>() => typeof(T).Assembly.GetTypes()
        .Where(t => t.IsSubclassOf(typeof(T)) && !t.IsAbstract).Select(t => (T)RuntimeHelpers.GetUninitializedObject(t));

    /// <summary>
    /// Every word the kernel has, and not only what is offered today: a program may say one no palette offers, and drawing it would throw.
    /// </summary>
    [Test]
    public void EveryWordTheLanguageHas_IsExplained()
    {
        var questions = Every<RuleCondition>().Where(c => c is not FactHolds).Concat(Enum.GetValues<Fact>().Select(f => new FactHolds(f)));
        var steps = Every<RuleStep>().Where(s => s is not Branch).Concat(questions.Select(q => new Branch(q, Array.Empty<RuleStep>(), null)));
        Assert.Multiple(() =>
        {
            Assert.That(steps.Select(s => ProgramWords.Means(s, Fighters)), Has.All.Not.Empty);
            Assert.That(Enum.GetNames<SizeKind>().Select(s => ProgramWords.Means(SlotUse.Size, s, Catalog)), Has.All.Not.Empty);
            Assert.That(Enum.GetNames<SizeUnit>().Select(u => ProgramWords.Means(SlotUse.Unit, u, Catalog)), Has.All.Not.Empty);
            Assert.That(Enum.GetValues<Maneuver>().Select(m => ProgramWords.Means(m)), Has.All.Not.Empty);
        });
    }

    /// <summary>What content names is explained in code, so a catalog edit can outrun it.</summary>
    [Test]
    public void EveryKindAndPropertyOfTheCatalog_IsExplained()
    {
        foreach (var kind in Catalog.TargetKinds)
        {
            Assert.That(ProgramWords.Means(SlotUse.Kind, kind.Id.Value, Catalog), Is.Not.Empty, kind.Label);
            foreach (var property in TargetProperties.Of(kind))
            {
                var means = ProgramWords.Means(SlotUse.Property, property.Id, Catalog);
                Assert.That(means, Is.Not.Empty, property.Label);
                Assert.That(property.Values.Where(v => !means.Contains(v)), Is.Empty, $"the values of {property.Label}");
            }
        }
    }

    /// <summary>An example the vessel would refuse teaches a mistake.</summary>
    [TestCaseSource(nameof(Types))]
    public void EveryExample_IsAProgramThatCanRun(ProgramFor program)
    {
        foreach (var word in Words(program, Sandbox))
        {
            Assert.That(ProgramCheck.Faults(program, new[] { new ProgramRule("Example", new[] { word.Shows }) }, Catalog), Is.Empty, word.Word);
        }
    }

    [Test]
    public void AFactorysWords_SayWhatNeedAndMinAre()
    {
        var words = Words(FacilityType.Factory, Sandbox);

        Assert.That(words.Single(w => w.Word == "need [item]").Means, Does.StartWith("How much of the item all the tasks aboard still lack"));
        var min = words.Single(w => w.Word == "min(need, n)");
        Assert.That(min.Means, Does.StartWith("What is needed, and never more than n."));
        Assert.That(min.Example.Single(), Does.Contain("min(need, 10 full runs)"));
    }

    [Test]
    public void WhatWasNotFound_IsNotOnTheList()
    {
        var before = Named(Fighters, Campaign());
        foreach (var hidden in new[] { "circle", "break distance", "any [kind]", "drop target", "aims", "best range" })
        {
            Assert.That(before, Does.Not.Contain(hidden));
            Assert.That(Named(Fighters, Campaign(ProgramFinds.All(Catalog).ToArray())), Does.Contain(hidden));
        }

        var said = string.Join("\n", Words(Fighters, Campaign()).SelectMany(w => w.Example));
        Assert.That(said, Does.Not.Contain("circle").And.Not.Contain("drop target").And.Not.Contain("if any").And.Not.Contain("aims"), "nor in an example");
    }

    [Test]
    public void ABlockInAProgram_ExplainsWhatIsPickedInItToo()
    {
        string About(RuleStep step, ProgramFor program, TargetKind? within = null) =>
            ProgramWords.About(step, program, ProgramBlocks.Slots(step, program, Sandbox, Catalog, within), Catalog);

        var job = About(new SetJob(new("component"), new JobSize(SizeKind.UpToNeed, SizeUnit.FullRuns, 10)), FacilityType.Factory);
        Assert.That(job, Does.StartWith("Makes this product the job").And.Contain("min(need, n): What is needed").And.Contain("full run: As much"));

        var sort = About(new SortBy("locks", SortOrder.Low), Fighters, Catalog.TargetKind(new("enemy")));
        Assert.That(sort, Does.Contain("locks: How many other bots"));
    }

    /// <summary>A pad's cargo and a bot's are asked by the same words and are not the same thing.</summary>
    [Test]
    public void CarriesCargo_SaysWhoseCargoItIs()
    {
        string Of(ProgramFor program) => Words(program, Sandbox).Single(w => w.Word == "this carries cargo").Means;

        Assert.That(Of(FacilityType.MissionDock), Does.Contain("launch pad's own hold"));
        Assert.That(Of(ProgramFor.OfPurpose(Runs.Mining)), Does.Contain("the bot carries"));
    }

    /// <summary>A vessel that can make nothing yet still has a list, with no product to name in its examples.</summary>
    [Test]
    public void WithNoRecipeUnlocked_TheListIsStillThere()
    {
        var bare = Sandbox with { UnlockedRecipes = Array.Empty<SchematicId>() };
        foreach (var program in Types)
        {
            Assert.That(Words(program, bare), Is.Not.Empty);
        }

        Assert.That(Named(FacilityType.Factory, bare), Does.Not.Contain("need [item]"));
    }
}
