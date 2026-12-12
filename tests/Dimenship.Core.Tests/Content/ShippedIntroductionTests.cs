using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The shipped Introduction: the shipped vessel with the campaign intro, offered first
/// (<c>docs/superpowers/specs/2026-12-12-projection-panel-and-campaign-intro-design.md</c>,
/// Decisions 12, 16 and 17).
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

    /// <summary>
    /// The intro's second paragraph says the vessel "wakes thin: one extractor, one reactor, one
    /// factory". The copy and the vessel are in two files, so this holds the claim: change the
    /// opening build, and rewrite the paragraph in <c>scenarios/introduction.json</c> with it.
    /// </summary>
    [Test]
    public void TheIntroductionsCopy_DescribesTheVesselItIsBasedOn()
    {
        var built = Introduction.Facilities
            .Where(f => f.BuiltAtStart)
            .Select(f => f.Archetype.ToString())
            .OrderBy(a => a, StringComparer.Ordinal);

        Assert.That(
            built,
            Is.EqualTo(new[] { "factory", "hydrogen_extractor", "matter_reactor" }),
            "the opening build changed; rewrite the intro's second paragraph to match it");
        Assert.That(Introduction.Intro!.Body[1], Does.StartWith("It wakes thin: one extractor, one reactor, one factory"));
    }
}
