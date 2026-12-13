using Dimenship.Core.Content;
using Dimenship.ShellModel.Demo;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The Introduction's intro is the story's intro: the four sentences and four drawings of
/// <c>docs/Story v0.1.md</c> section 2, which the demo's intro plate shows too. The text is in two
/// places (the scenario, read by the campaign intro, and <see cref="PublisherDemo"/>, read by the
/// demo), so this holds them together: a sentence rewritten in one and not the other would tell a
/// player and a publisher two different openings of one story.
/// </summary>
public class IntroductionStoryTests
{
    private static readonly ContentLoadResult Content =
        new JsonContentSource(new DirectoryContentFileSystem(Path.Combine(AppContext.BaseDirectory, "content"))).Load();

    private static ScenarioIntro Intro =>
        Content.Scenarios.Single(s => s.Id == "introduction").Intro
        ?? throw new InvalidOperationException("the Introduction has no intro");

    private static Beat DemoIntro => PublisherDemo.Beats.Single(b => b.Id == "intro");

    [Test]
    public void TheIntroduction_TellsTheStorysIntro_SentenceForSentence()
    {
        Assert.That(Intro.Body.Select(p => p.Text), Is.EqualTo(DemoIntro.Body));
    }

    [Test]
    public void TheIntroduction_DrawsTheStorysIntro_DrawingForDrawing()
    {
        Assert.That(Intro.Body.Select(p => p.Art), Has.All.Not.Null);
        Assert.That(Intro.Body.Select(p => StoryArt.PathOf(p.Art!)), Is.EqualTo(DemoIntro.Art));
    }

    /// <summary>
    /// The drawings themselves are held by <see cref="DemoArtTests"/>, which traces every path a
    /// beat names; this says the convention lands on a shipped file, so the two tests above cannot
    /// both pass over a rule that points at a folder with nothing in it.
    /// </summary>
    [Test]
    public void EveryDrawingTheIntroNames_IsShipped()
    {
        foreach (var art in Intro.Body.Select(p => p.Art!))
        {
            var file = Path.Combine(AppContext.BaseDirectory, "assets", StoryArt.PathOf(art));
            Assert.That(File.Exists(file), Is.True, StoryArt.PathOf(art));
        }
    }
}
