using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The shipped Introduction: the shipped vessel with the campaign intro, offered first
/// (<c>docs/superpowers/specs/2026-12-12-projection-panel-and-campaign-intro-design.md</c>,
/// Decisions 16 and 17). That its intro is the story's, word for word and drawing for drawing, is
/// held in the ShellModel suite, which can see the demo's intro plate it must match.
/// </summary>
public class ShippedIntroductionTests
{
    private static Scenario Introduction => Shipped.Scenarios.Single(s => s.Id == "introduction");

    [Test]
    public void TheIntroduction_IsOfferedFirst_AndFreePlaySecond()
    {
        Assert.That(
            Shipped.Scenarios.Select(s => (s.Id, s.Label)),
            Is.EqualTo(new[] { ("introduction", "Introduction"), ("default_vessel", "Free play") }));
    }

    [Test]
    public void TheIntroduction_IsTheShippedVessel_WithAnIntro_AndFreePlayHasNone()
    {
        Assert.That(Introduction.Intro, Is.Not.Null);
        Assert.That(Shipped.DefaultVessel.Intro, Is.Null);
        Assert.That(Introduction.Facilities, Is.SameAs(Shipped.DefaultVessel.Facilities));
        Assert.That(Introduction.Routes, Is.SameAs(Shipped.DefaultVessel.Routes));
        Assert.That(Introduction.Storages, Is.SameAs(Shipped.DefaultVessel.Storages));
    }
}
