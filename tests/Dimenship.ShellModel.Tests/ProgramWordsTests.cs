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

    private static readonly ProgramFor[] Types =
        { FacilityType.Factory, FacilityType.MatterReactor, FacilityType.MissionDock, ProgramFor.OfPurpose(Runs.Mining), Fighters };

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
    public void EveryBlockOffered_AndEveryWordInItsLists_IsOnTheList(ProgramFor program)
    {
        var named = Words(program, Sandbox).Select(w => w.Word).ToList();
        var kind = program.Purpose is { } purpose ? Catalog.TargetKind(Catalog.Purpose(purpose)!.Targets[0]) : null;
        foreach (var block in ProgramBlocks.For(program, Sandbox, Catalog))
        {
            Assert.That(named.Any(w => w.EndsWith(block.Words.Length > 0 ? block.Words : block.Keyword.ToLowerInvariant(), StringComparison.Ordinal)),
                $"{block.Keyword} {block.Words}");
            foreach (var slot in ProgramBlocks.Slots(block.Step, program, Sandbox, Catalog, kind))
            {
                var wanted = slot.Use switch
                {
                    SlotUse.Kind or SlotUse.Tactic or SlotUse.Property => slot.Options.Select(o => o.Label),
                    SlotUse.Size => slot.Options.Select(o => o.Label.TrimEnd(',')),
                    SlotUse.Unit => new[] { "full run", "pieces or kg" },
                    SlotUse.Range => new[] { "% of best range" },
                    SlotUse.Comparison => slot.Options.Select(o => o.Label),
                    _ => Array.Empty<string>(),
                };
                foreach (var word in wanted)
                {
                    Assert.That(named.Any(w => w.Contains(word, StringComparison.Ordinal)), $"{block.Keyword} {block.Words}: {word}");
                }
            }
        }
    }

    /// <summary>
    /// Every step, question, fact, size, tactic and kind the kernel has, and not only what is offered today: a word added to the language throws or reads
    /// empty here before any screen shows it.
    /// </summary>
    [Test]
    public void EveryWordTheLanguageHas_IsExplained()
    {
        foreach (var fact in Enum.GetValues<Fact>())
        {
            Assert.That(ProgramWords.Means(new Branch(new FactHolds(fact), Array.Empty<RuleStep>(), null), Fighters), Is.Not.Empty);
        }

        foreach (var kind in Catalog.TargetKinds)
        {
            Assert.That(ProgramWords.Means(kind.Id), Is.Not.Empty, kind.Label);
            foreach (var property in TargetProperties.Of(kind))
            {
                Assert.That(ProgramWords.OfProperty(property.Id), Is.Not.Empty, property.Label);
                Assert.That(property.Values.Where(v => !ProgramWords.OfProperty(property.Id).Contains(v)), Is.Empty, $"the values of {property.Label}");
            }
        }

        foreach (var tactic in Catalog.Tactics)
        {
            Assert.That(ProgramWords.About(new SetTactics(tactic.Id), Fighters, Catalog), Does.Contain($"{tactic.Label}: "));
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
        var job = ProgramWords.About(new SetJob(new("component"), new JobSize(SizeKind.UpToNeed, SizeUnit.FullRuns, 10)), FacilityType.Factory, Catalog);
        Assert.That(job, Does.Contain("Makes this product the job").And.Contain("min(need, n): What is needed"));

        var sort = ProgramWords.About(new SortBy("locks", SortOrder.Low), Fighters, Catalog);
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
