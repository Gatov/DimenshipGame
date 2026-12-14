using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The shipped scenarios (<c>docs/superpowers/specs/2026-12-14-start-screen-design.md</c>, Decision 1):
/// Free play, and Campaign's own, which the start screen's Campaign door starts and never offers as a
/// button of its own. Campaign is Free play's vessel with the story's locks on, so the Native Strata
/// Archive waits for the lawyer's request. The Introduction it once stood beside was Free play's vessel with the story's four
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
    public void FreePlay_AndCampaign_AreTheShippedScenarios()
    {
        Assert.That(
            Shipped.Scenarios.Select(s => (s.Id, s.Label)),
            Is.EqualTo(new[] { ("default_vessel", "Free play"), ("campaign", "Campaign") }));
    }

    [Test]
    public void Campaign_IsFreePlaysVessel_WithTheStorysLocksOn()
    {
        var campaign = Shipped.Scenarios.Single(s => s.Id == "campaign");
        var freePlay = Shipped.DefaultVessel;

        Assert.That(campaign.StoryLocks, Is.True);
        Assert.That(freePlay.StoryLocks, Is.False);
        Assert.That(campaign.Intro, Is.Null, "Campaign's intro is the director's plate, not a scenario intro");
        // basedOn takes the vessel whole: every node and its placement, and the opening's work.
        Assert.That(campaign.EnergyCapacity, Is.EqualTo(freePlay.EnergyCapacity));
        Assert.That(campaign.Hold, Is.EqualTo(freePlay.Hold));
        Assert.That(campaign.Storages, Is.EqualTo(freePlay.Storages));
        Assert.That(campaign.Facilities, Is.EqualTo(freePlay.Facilities));
        Assert.That(campaign.Routes, Is.EqualTo(freePlay.Routes));
        Assert.That(campaign.UnlockedSchematics, Is.EqualTo(freePlay.UnlockedSchematics));
        Assert.That(campaign.InitialTasks, Is.EqualTo(freePlay.InitialTasks));
        Assert.That(campaign.InitialTransfers, Is.EqualTo(freePlay.InitialTransfers));
    }

    [Test]
    public void FreePlay_HasNoIntro_BecauseCampaignTellsTheStory()
    {
        Assert.That(Shipped.DefaultVessel.Intro, Is.Null);
    }
}
