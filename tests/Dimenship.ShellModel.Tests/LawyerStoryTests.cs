using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.State.Save;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Story;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The lawyer's request (launch holoscreen spec, step C): one copy of the plate, which the demo and
/// a campaign with story locks both show, and the pure rule that says when the campaign's plate is due. The
/// rule is driven over a real engine on the shipped content, a mining trip flown home, because
/// "a mining trip was delivered" is a reading of the snapshot and nothing a test should write by hand.
/// </summary>
public class LawyerStoryTests
{
    private static readonly ExecutorId DockA = new("dock_a");
    private static readonly StratumId Rift = new("shallow_rift");
    private static readonly StratumId DayBehind = new("native_day_behind");
    private static readonly ItemId ExtractionBot = new("extraction_bot");

    private static Beat DemoLawyer => PublisherDemo.Beats.Single(b => b.Id == "lawyer");

    /// <summary>A built pad with an extraction bot in the hangar, on a new game of <paramref name="scenario"/>.</summary>
    private static Vessel Crewed(Scenario scenario)
    {
        var vessel = new Vessel(scenario);
        vessel.Commission(DockA);
        vessel.PutInHangar(ExtractionBot);
        vessel.Engine.Advance(1);
        return vessel;
    }

    private static MissionId LaunchToTheRift(Vessel vessel)
    {
        var result = vessel.Engine.Execute(new LaunchExpedition(DockA, Rift));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return vessel.Engine.Snapshot.Missions.Last().Id;
    }

    private static void RunHome(Vessel vessel)
    {
        for (var i = 0; i < 1_000 && vessel.Engine.Snapshot.Missions.Any(m => m.Phase != MissionPhase.Delivered); i++)
            vessel.Engine.Advance(1);
        Assert.That(vessel.Engine.Snapshot.Missions.Select(m => m.Phase), Is.All.EqualTo(MissionPhase.Delivered));
    }

    [Test]
    public void TheDemosLawyerPlate_IsTheCampaignsPlate()
    {
        Assert.That(DemoLawyer.Body, Is.EqualTo(StoryPlates.Lawyer.Body.Select(p => p.Text)));
        Assert.That(StoryPlates.Lawyer.Body.Select(p => p.Art), Has.All.Not.Null);
        Assert.That(DemoLawyer.Art, Is.EqualTo(StoryPlates.Lawyer.Body.Select(p => StoryArt.PathOf(p.Art!))));
    }

    [Test]
    public void TheLawyersSentence_IsTheStorys()
    {
        // docs/Story v0.1.md, section 2, "Beat 4 — the lawyer": the one sentence, word for word.
        Assert.That(StoryPlates.Lawyer.Body.Select(p => p.Text), Is.EqualTo(new[]
        {
            "A message, stretched thin across the strata, from Mara Quell, my lawyer: “They close the case at dawn, home time. Bring me something real.”",
        }));
        Assert.That(StoryPlates.Lawyer.Body.Select(p => p.Art), Is.EqualTo(new[] { "lawyer" }));
        Assert.That(StoryPlates.Lawyer.Kicker, Is.EqualTo("A MESSAGE FROM HOME"));
        Assert.That(StoryPlates.Lawyer.Title, Is.EqualTo("Mara Quell"));
    }

    [Test]
    public void ThePlate_FitsThePanelAnIntroFits()
    {
        var plate = StoryPlates.Lawyer;

        Assert.That(plate.Kicker.Length, Is.LessThanOrEqualTo(ScenarioIntro.MaxKickerLength));
        Assert.That(plate.Title.Length, Is.LessThanOrEqualTo(ScenarioIntro.MaxTitleLength));
        Assert.That(plate.Body.Count, Is.InRange(1, ScenarioIntro.MaxParagraphs));
        Assert.That(plate.Body.Select(p => p.Text.Length), Has.All.LessThanOrEqualTo(ScenarioIntro.MaxParagraphLength));
    }

    [Test]
    public void TheFlagTheShellRecords_IsTheOneTheDayBehindWaitsFor()
    {
        Assert.That(LawyerRequest.Flag, Is.EqualTo(Vessel.Catalog.Strata.Single(s => s.Id == DayBehind).Unlock));
    }

    [Test]
    public void TheReason_NamesTheLawyer_ForHerFlag_AndTheStoryForAnyOther()
    {
        Assert.That(LawyerRequest.Reason(LawyerRequest.Flag), Is.EqualTo("Opens when the lawyer asks for evidence."));
        Assert.That(LawyerRequest.Reason("some_later_flag"), Is.EqualTo("Opens later in the story."));
        Assert.That(LawyerRequest.Awaiting, Is.EqualTo("AWAITING A REQUEST"));
    }

    [Test]
    public void Due_IsFalse_InFreePlay_EvenAfterAMiningTripLands()
    {
        var vessel = Crewed(Vessel.Scenario);
        LaunchToTheRift(vessel);
        RunHome(vessel);

        Assert.That(LawyerRequest.Due(vessel.Engine.Snapshot), Is.False);
    }

    [Test]
    public void Due_IsTrue_WithStoryLocks_OnceAMiningTripIsDelivered_AndNotBefore()
    {
        var vessel = Crewed(Vessel.Campaign);
        Assert.That(LawyerRequest.Due(vessel.Engine.Snapshot), Is.False, "before any trip");

        LaunchToTheRift(vessel);
        for (var i = 0; i < 1_000 && vessel.Engine.Snapshot.Missions.Single().Phase != MissionPhase.Delivered; i++)
        {
            Assert.That(LawyerRequest.Due(vessel.Engine.Snapshot), Is.False, $"while {vessel.Engine.Snapshot.Missions.Single().Phase}");
            vessel.Engine.Advance(1);
        }

        Assert.That(vessel.Engine.Snapshot.Missions.Single().Phase, Is.EqualTo(MissionPhase.Delivered));
        Assert.That(LawyerRequest.Due(vessel.Engine.Snapshot), Is.True);
    }

    [Test]
    public void Due_IsFalse_OnceTheFlagIsRecorded()
    {
        var vessel = Crewed(Vessel.Campaign);
        LaunchToTheRift(vessel);
        RunHome(vessel);

        var result = vessel.Engine.Execute(new RecordStoryFlag(LawyerRequest.Flag));

        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        Assert.That(LawyerRequest.Due(vessel.Engine.Snapshot), Is.False);
    }

    private static SimulationEngine SavedAndLoaded(SimulationEngine engine)
    {
        var text = WorldSave.Write(Vessel.Catalog, engine.State);
        var load = WorldSave.Read(text, Vessel.Catalog, new[] { Vessel.Campaign });
        Assert.That(load.Succeeded, Is.True, string.Join("; ", load.Errors));
        return new SimulationEngine(Vessel.Catalog, load.State!);
    }

    [Test]
    public void TheLawyersRequest_SurvivesASaveAndLoad_DueUntilTheFlagIsRecorded_ThenTheDayBehindIsOpen()
    {
        var vessel = Crewed(Vessel.Campaign);
        LaunchToTheRift(vessel);
        RunHome(vessel);

        var loaded = SavedAndLoaded(vessel.Engine);
        Assert.That(LawyerRequest.Due(loaded.Snapshot), Is.True, "a trip delivered and no flag, across a load");

        var result = loaded.Execute(new RecordStoryFlag(LawyerRequest.Flag));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        var reloaded = SavedAndLoaded(loaded);

        Assert.That(LawyerRequest.Due(reloaded.Snapshot), Is.False, "the flag is saved with the world");
        var composer = new LaunchComposer(Vessel.Catalog, Vessel.Campaign, DockA);
        composer.Refresh(reloaded.Snapshot);
        Assert.That(composer.KindLock(MissionKind.Investigation), Is.Null);
    }

    [Test]
    public void Due_IgnoresACancelledMiningTrip()
    {
        var vessel = Crewed(Vessel.Campaign);
        var mission = LaunchToTheRift(vessel);

        var result = vessel.Engine.Execute(new CancelExpedition(mission));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        vessel.Engine.Advance(50);

        Assert.That(vessel.Engine.Snapshot.Missions.Single().Phase, Is.EqualTo(MissionPhase.Cancelled));
        Assert.That(LawyerRequest.Due(vessel.Engine.Snapshot), Is.False);
    }
}
