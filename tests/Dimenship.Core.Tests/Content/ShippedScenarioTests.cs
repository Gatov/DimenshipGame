using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The shipped scenarios, as the start screen offers them after Campaign
/// (<c>docs/superpowers/specs/2026-12-14-start-screen-design.md</c>, Decision 1). Free play is the
/// only one. The Introduction it once stood beside was Free play's vessel with the story's four
/// sentences in front of it, which is what Campaign's first plate already shows, so it was a second
/// copy of the opening and a choice a new player could not make well.
/// <para>
/// No shipped scenario carries an <c>intro</c>. The field, <c>basedOn</c> and the campaign intro that
/// shows it stay, held by the loader's own tests over an in-memory tree, for the guided scenario a
/// later design may want; a shipped one would bring a test back here.
/// </para>
/// </summary>
public class ShippedScenarioTests
{
    [Test]
    public void FreePlay_IsTheOneShippedScenario()
    {
        Assert.That(
            Shipped.Scenarios.Select(s => (s.Id, s.Label)),
            Is.EqualTo(new[] { ("default_vessel", "Free play") }));
    }

    [Test]
    public void FreePlay_HasNoIntro_BecauseCampaignTellsTheStory()
    {
        Assert.That(Shipped.DefaultVessel.Intro, Is.Null);
    }
}
