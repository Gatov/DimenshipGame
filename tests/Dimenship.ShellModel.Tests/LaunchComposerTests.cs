using Dimenship.Core.Programs;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The launch holoscreen's model on the shipped vessel, driven the way the screen drives it: a
/// choice, then a refresh against the latest snapshot.
/// </summary>
public class LaunchComposerTests
{
    private static readonly ExecutorId DockA = new("dock_a");
    private static readonly ExecutorId DockB = new("dock_b");
    private static readonly StratumId Rift = new("shallow_rift");
    private static readonly StratumId DayBehind = new("native_day_behind");
    private static readonly ItemId ExtractionBot = new("extraction_bot");
    private static readonly ItemId EvidenceBot = new("evidence_bot");

    private static LaunchComposer Composer(ExecutorId pad) => new(Vessel.Catalog, Vessel.Scenario, pad);

    /// <summary>A launch to the Rift from Pad 1 with <paramref name="bots"/> bots, every bay on Nearest Rock, as the screen sends it.</summary>
    private static LaunchExpedition RiftLaunch(int bots) =>
        new(DockA, Rift, bots, Enumerable.Repeat(new ProgramId("nearest_rock"), bots).ToList());

    /// <summary>A built pad with <paramref name="bots"/> in the hangar, and a fresh snapshot.</summary>
    private static Vessel VesselWith(params ItemId[] bots)
    {
        var vessel = new Vessel();
        vessel.Commission(DockA);
        foreach (var bot in bots)
            vessel.PutInHangar(bot);
        vessel.Engine.Advance(1);
        return vessel;
    }

    private static void RunHome(Vessel vessel)
    {
        for (var i = 0; i < 1_000 && vessel.Engine.Snapshot.Missions.Any(m => m.Phase != MissionPhase.Delivered); i++)
            vessel.Engine.Advance(1);
        Assert.That(vessel.Engine.Snapshot.Missions.Select(m => m.Phase), Is.All.EqualTo(MissionPhase.Delivered));
    }

    /// <summary>Takes one <paramref name="bot"/> out of the hangar's state, as a test writes a crew.</summary>
    private static void TakeFromHangar(Vessel vessel, ItemId bot)
    {
        var hangar = vessel.Engine.State.Vessel.Storages.Single(s => s.Id == Vessel.Hangar);
        var at = hangar.Stock.FindIndex(i => i.Item == bot);
        hangar.Stock[at] = hangar.Stock[at] with { Amount = hangar.Stock[at].Amount - 1_000 };
    }

    [Test]
    public void TheTitle_NamesThePadByItsPlaceAmongThePads()
    {
        Assert.That(Composer(DockA).Title, Is.EqualTo("LAUNCH · PAD 1"));
        Assert.That(Composer(DockB).Title, Is.EqualTo("LAUNCH · PAD 2"));
        Assert.That(Composer(DockA).Hangar, Is.EqualTo(Vessel.Hangar));
    }

    [Test]
    public void TheTypes_AreTheKindsTheCatalogHasSitesFor()
    {
        Assert.That(Composer(DockA).Kinds, Is.EqualTo(new[] { MissionKind.Mining, MissionKind.Investigation }));
    }

    [Test]
    public void ItOpensOnMining_AtTheShallowRift()
    {
        var composer = Composer(DockA);

        Assert.That(composer.Kind, Is.EqualTo(MissionKind.Mining));
        Assert.That(composer.Site.Id, Is.EqualTo(Rift));
        Assert.That(composer.Sites.Select(s => s.Id), Is.EqualTo(new[] { Rift }));
    }

    [Test]
    public void ChoosingInvestigation_ChoosesTheDayBehind()
    {
        var composer = Composer(DockA);

        composer.ChooseKind(MissionKind.Investigation);

        Assert.That(composer.Kind, Is.EqualTo(MissionKind.Investigation));
        Assert.That(composer.Site.Id, Is.EqualTo(DayBehind));
        Assert.That(composer.Sites.Select(s => s.Id), Is.EqualTo(new[] { DayBehind }));
    }

    [Test]
    public void TheRift_OpensBothOfTheCraftsBays()
    {
        var vessel = VesselWith(ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.OpenBays, Is.EqualTo(2));
        Assert.That(composer.Bays.Select(b => b.Number), Is.EqualTo(new[] { 1, 2 }));
        Assert.That(composer.Bays.Select(b => b.Open), Is.EqualTo(new[] { true, true }));
    }

    [Test]
    public void TheDayBehind_ClosesBayTwo_WithItsLimit()
    {
        var vessel = VesselWith(EvidenceBot, EvidenceBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);

        composer.ChooseKind(MissionKind.Investigation);

        Assert.That(composer.OpenBays, Is.EqualTo(1));
        Assert.That(composer.Bays.Count, Is.EqualTo(2));
        Assert.That(composer.Bays[0].Open, Is.True);
        Assert.That(composer.Bays[1], Is.EqualTo(new LaunchBay(2, false, null, "CLOSED · SITE LIMIT 1")));
        Assert.That(LaunchComposer.ClosedSiteLimit(1), Is.EqualTo("CLOSED · SITE LIMIT 1"));
        Assert.That(composer.Fill(2, EvidenceBot), Is.False, "a closed bay takes no bot");
    }

    [Test]
    public void TheFirstLaunch_FillsOneBay_EvenWithTwoFree()
    {
        var vessel = VesselWith(ExtractionBot, ExtractionBot);
        var composer = Composer(DockA);

        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays.Select(b => b.Bot), Is.EqualTo(new ItemId?[] { ExtractionBot, null }));
        Assert.That(composer.Crew, Is.EqualTo(1));
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(1)));
    }

    [Test]
    public void AfterATwoBotRiftTrip_TheScreenOpensWithTwo()
    {
        var vessel = VesselWith(ExtractionBot, ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        Assert.That(composer.Fill(2, ExtractionBot), Is.True);

        var launch = vessel.Engine.Execute(composer.Command!);
        Assert.That(launch, Is.InstanceOf<CommandAccepted>(), (launch as CommandRefused)?.Reason);
        RunHome(vessel);

        var next = Composer(DockA);
        next.Refresh(vessel.Engine.Snapshot);

        Assert.That(next.Bays.Select(b => b.Bot), Is.EqualTo(new ItemId?[] { ExtractionBot, ExtractionBot }));
        Assert.That(next.Command, Is.EqualTo(RiftLaunch(2)));
    }

    /// <summary>
    /// A trip called back still says what the player meant to send, and its field was never seen: the crew is read from
    /// the bays it stood in, which the launch chose, and not from the work.
    /// </summary>
    [Test]
    public void AfterATwoBotTripCalledBack_TheScreenOpensWithTwo()
    {
        var vessel = VesselWith(ExtractionBot, ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        composer.Fill(2, ExtractionBot);
        Assert.That(vessel.Engine.Execute(composer.Command!), Is.InstanceOf<CommandAccepted>());
        Assert.That(vessel.Engine.Execute(new CancelExpedition(vessel.Engine.Snapshot.Missions.Single().Id)), Is.InstanceOf<CommandAccepted>());

        var next = Composer(DockA);
        next.Refresh(vessel.Engine.Snapshot);

        Assert.That(next.Command, Is.EqualTo(RiftLaunch(2)));
    }

    [Test]
    public void TheRemembered_IsClippedToTheFreeBots()
    {
        var vessel = VesselWith(ExtractionBot, ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        composer.Fill(2, ExtractionBot);
        vessel.Engine.Execute(composer.Command!);
        RunHome(vessel);

        TakeFromHangar(vessel, ExtractionBot);
        vessel.Engine.Advance(1);
        var next = Composer(DockA);
        next.Refresh(vessel.Engine.Snapshot);

        Assert.That(next.Crew, Is.EqualTo(1));
        Assert.That(next.Command, Is.EqualTo(RiftLaunch(1)));
    }

    [Test]
    public void FillingBayTwo_SendsTwo_AndSavesTheDifferenceOfTheMiddles()
    {
        var vessel = VesselWith(ExtractionBot, ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        Assert.That(composer.Estimate.Saving, Is.EqualTo(0), "one bot saves nothing against one bot");

        Assert.That(composer.Fill(2, ExtractionBot), Is.True);

        Assert.That(composer.Command!.Bots, Is.EqualTo(2));
        Assert.That(composer.Estimate.Total, Is.EqualTo(182), "two bots on Nearest Rock, the middle sample");
        Assert.That(composer.Estimate.OneBotTotal, Is.EqualTo(261));
        Assert.That(composer.Estimate.Saving, Is.EqualTo(79));
        Assert.That(composer.Estimate.Typical, Is.EqualTo(new TripRange(163, 182, 248)));
        Assert.That(composer.Bays[1].Note, Is.Null, "a second bot fetches rocks the first would have, so it saves time");
    }

    [Test]
    public void BayTwo_CannotTakeABotThatIsNotFree()
    {
        var vessel = VesselWith(ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        var bays = composer.Bays;

        Assert.That(composer.Fill(2, ExtractionBot), Is.False);

        Assert.That(composer.Bays, Is.EqualTo(bays));
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(1)));
    }

    [Test]
    public void ABayThePlayerEmptied_StaysEmpty_PerBay()
    {
        var vessel = VesselWith(ExtractionBot, ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        composer.Fill(2, ExtractionBot);

        Assert.That(composer.Fill(1, null), Is.True);
        vessel.PutInHangar(ExtractionBot);
        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays.Select(b => b.Bot), Is.EqualTo(new ItemId?[] { null, ExtractionBot }));
        Assert.That(composer.Bays[0].Note, Is.Null, "an emptied bay says nothing is missing");
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(1) with { Bays = new[] { 2 } }), "the bot flies from the bay it sits in");

        Assert.That(composer.Fill(1, ExtractionBot), Is.True);
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(2)));
    }

    [Test]
    public void ABotLeavingWhileTwoAreAboard_EmptiesTheSecondBay_AndTheCommandSendsOne()
    {
        var vessel = VesselWith(ExtractionBot, ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        composer.Fill(2, ExtractionBot);

        TakeFromHangar(vessel, ExtractionBot);
        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays.Select(b => b.Bot), Is.EqualTo(new ItemId?[] { ExtractionBot, null }));
        Assert.That(composer.Bays[1].Note, Is.EqualTo(LaunchComposer.AssembleOne));
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(1)));

        vessel.PutInHangar(ExtractionBot);
        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(2)), "the bay fills again");
    }

    [Test]
    public void SwitchingFromTheRiftWithTwo_ToTheDayBehind_SendsOne()
    {
        var vessel = VesselWith(ExtractionBot, ExtractionBot, EvidenceBot, EvidenceBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        composer.Fill(2, ExtractionBot);
        Assert.That(composer.Crew, Is.EqualTo(2));

        composer.ChooseKind(MissionKind.Investigation);

        Assert.That(composer.Bays.Select(b => b.Bot), Is.EqualTo(new ItemId?[] { EvidenceBot, null }));
        Assert.That(composer.Command, Is.EqualTo(new LaunchExpedition(DockA, DayBehind, 1)));
    }

    [Test]
    public void AThirdBotThatSpeedsNothingUp_SavesNoTime()
    {
        var shipped = Vessel.Catalog;
        var catalog = shipped with
        {
            Strata = shipped.Strata.Select(s => s.Id == Rift ? s with { BotLimit = 3 } : s).ToList(),
            Facilities = shipped.Facilities.Select(f => f.Type == FacilityType.MissionDock ? f with { CraftBays = 3 } : f).ToList(),
        };
        var engine = SimulationEngine.NewGame(catalog, Vessel.Scenario);
        engine.State.Vessel.Facilities.Single(f => f.Id == DockA).Built = true;
        engine.State.Vessel.Storages.Single(s => s.Id == Vessel.Hangar).Stock.Add(new StoredItem(ExtractionBot, 3_000));
        engine.Advance(1);
        var composer = new LaunchComposer(catalog, Vessel.Scenario, DockA);
        composer.Refresh(engine.Snapshot);

        Assert.That(composer.Fill(2, ExtractionBot), Is.True);
        Assert.That(composer.Fill(3, ExtractionBot), Is.True);

        // On Nearest Rock a third bot shortens the middle sample's 132 ticks of work to 110, so it is not marked.
        Assert.That(composer.Estimate.Work, Is.EqualTo(110));
        Assert.That(composer.Bays.Select(b => b.Note), Is.EqualTo(new string?[] { null, null, null }));

        // On a program that goes for no rock the field has, it stays at the craft and the two work as they would alone.
        var idle = engine.Execute(new AddProgram(ProgramFor.OfBot(ExtractionBot), "Giants Only", new[]
        {
            new ProgramRule("Find", new RuleStep[]
            {
                new SetTarget(new TargetKindId("rock"), new TargetStage[] { new WhereNumber("load", Comparison.GreaterThan, 9_000_000) }),
            }),
        }));
        composer.Refresh(engine.Snapshot);
        Assert.That(composer.ChooseProgram(3, ((CommandAccepted)idle).Program!.Value), Is.True);
        Assert.That(composer.Estimate.Work, Is.EqualTo(132));
        Assert.That(composer.Bays.Select(b => b.Note), Is.EqualTo(new string?[] { null, null, "SAVES NO TIME" }));
        Assert.That(LaunchComposer.SavesNoTime, Is.EqualTo("SAVES NO TIME"));
        Assert.That(engine.Execute(composer.Command!), Is.InstanceOf<CommandAccepted>(), "the kernel takes three");
    }

    [Test]
    public void WithAFreeBotInTheHangar_TheFirstBayIsFilled_AndTheCommandIsTheLaunch()
    {
        var vessel = VesselWith(ExtractionBot);
        var composer = Composer(DockA);

        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays[0].Bot, Is.EqualTo(ExtractionBot));
        Assert.That(composer.Bays[0].Note, Is.Null);
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(1)));
    }

    [Test]
    public void WithNoneOfTheSitesBot_TheBayAsksForOne_AndThereIsNoCommand()
    {
        var vessel = VesselWith(EvidenceBot);
        var composer = Composer(DockA);

        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays[0].Bot, Is.Null);
        Assert.That(composer.Bays[0].Note, Is.EqualTo("ASSEMBLE ONE IN ROBOTICS"));
        Assert.That(composer.Command, Is.Null);
    }

    [Test]
    public void TheStock_ListsEveryBot_GreyingOnesTheSiteDoesNotTake()
    {
        var vessel = VesselWith(ExtractionBot);
        var composer = Composer(DockA);

        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Stock, Is.EqualTo(new[]
        {
            new HangarBot(ExtractionBot, 1, true, null),
            new HangarBot(EvidenceBot, 0, false, "NOT FOR MINING"),
        }));
    }

    [Test]
    public void LeavingTheBayEmpty_LeavesNoCommand_AndARefreshDoesNotRefillIt()
    {
        var vessel = VesselWith(ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Fill(1, null), Is.True);
        Assert.That(composer.Bays[0].Bot, Is.Null);
        Assert.That(composer.Command, Is.Null);

        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays[0].Bot, Is.Null);
        Assert.That(composer.Command, Is.Null);
    }

    [Test]
    public void ABayThePlayerEmptied_StaysEmpty_WhenBotsAreFree()
    {
        var vessel = VesselWith(ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        composer.Fill(1, null);

        vessel.PutInHangar(ExtractionBot);
        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Stock[0].Free, Is.EqualTo(2));
        Assert.That(composer.Bays[0].Bot, Is.Null);
        Assert.That(composer.Command, Is.Null);

        Assert.That(composer.Fill(1, ExtractionBot), Is.True);
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(1)));
    }

    [Test]
    public void ABayEmptiedBecauseItsBotLeft_RefillsWhenABotIsFreeAgain()
    {
        var vessel = VesselWith(ExtractionBot);
        vessel.Commission(DockB);
        vessel.Engine.Advance(1);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        Assert.That(composer.Bays[0].Bot, Is.EqualTo(ExtractionBot));

        var launch = vessel.Engine.Execute(new LaunchExpedition(DockB, Rift));
        Assert.That(launch, Is.InstanceOf<CommandAccepted>(), (launch as CommandRefused)?.Reason);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays[0].Bot, Is.Null);
        Assert.That(composer.Bays[0].Note, Is.EqualTo(LaunchComposer.AssembleOne));

        vessel.PutInHangar(ExtractionBot);
        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays[0].Bot, Is.EqualTo(ExtractionBot));
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(1)));
    }

    [Test]
    public void ABotTheSiteDoesNotTake_CannotFillTheBay()
    {
        var vessel = VesselWith(ExtractionBot, EvidenceBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        var bays = composer.Bays;
        var command = composer.Command;

        Assert.That(composer.Fill(1, EvidenceBot), Is.False);

        Assert.That(composer.Bays, Is.EqualTo(bays));
        Assert.That(composer.Command, Is.EqualTo(command));
    }

    [Test]
    public void ABotTheHangarHasNoneOf_CannotFillTheBay()
    {
        var vessel = VesselWith(EvidenceBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Fill(1, ExtractionBot), Is.False);
        Assert.That(composer.Bays[0].Note, Is.EqualTo(LaunchComposer.AssembleOne));
    }

    [Test]
    public void ABotThatLeavesTheHangarWhileOpen_EmptiesItsBay()
    {
        var vessel = VesselWith(ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        Assert.That(composer.Bays[0].Bot, Is.EqualTo(ExtractionBot));

        TakeFromHangar(vessel, ExtractionBot);
        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays[0].Bot, Is.Null);
        Assert.That(composer.Bays[0].Note, Is.EqualTo(LaunchComposer.AssembleOne));
        Assert.That(composer.Command, Is.Null);
    }

    [Test]
    public void TheEstimate_IsTheMiddleSample_OrATimedSitesOwn()
    {
        var composer = Composer(DockA);

        Assert.That(composer.Estimate, Is.EqualTo(new TripEstimate(10, 20, 211, 20, 261, new TripRange(236, 261, 317), Sampled: true)));
        Assert.That(composer.Estimate.Total, Is.EqualTo(261));

        composer.ChooseKind(MissionKind.Investigation);

        Assert.That(composer.Estimate, Is.EqualTo(new TripEstimate(10, 20, 200, 20, 250, new TripRange(250, 250, 250), Sampled: false)));
        Assert.That(composer.Estimate.Total, Is.EqualTo(250));
        Assert.That(composer.Estimate.Total, Is.EqualTo(TripClock.TripLength(composer.Site, SiteWork.Of(composer.Site, null))));
    }

    [Test]
    public void TheCommand_IsAcceptedByTheKernel()
    {
        var vessel = VesselWith(ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);

        var result = vessel.Engine.Execute(composer.Command!);

        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        Assert.That(vessel.Engine.Available(Vessel.Hangar, ExtractionBot), Is.EqualTo(0));
    }

    [Test]
    public void TheCommand_IsAcceptedByTheKernel_WithTwo()
    {
        var vessel = VesselWith(ExtractionBot, ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        composer.Fill(2, ExtractionBot);

        var result = vessel.Engine.Execute(composer.Command!);

        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        Assert.That(vessel.Engine.Available(Vessel.Hangar, ExtractionBot), Is.EqualTo(0));
        Assert.That(vessel.Engine.Snapshot.Missions.Single().Bays, Is.EqualTo(new[] { 1, 2 }));
    }

    [Test]
    public void AnEvidenceLaunch_SaysItsMissionIsUploaded_WhileABotIsAboard()
    {
        var vessel = VesselWith(EvidenceBot);
        var composer = Composer(DockA);
        composer.ChooseKind(MissionKind.Investigation);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.MissionNote, Is.EqualTo("MISSION IS UPLOADED"));
        Assert.That(composer.Command, Is.Not.Null);

        composer.Fill(1, null);
        Assert.That(composer.MissionNote, Is.Null, "with nobody aboard there is nobody to have uploaded it to");

        composer.Fill(1, EvidenceBot);
        Assert.That(composer.MissionNote, Is.EqualTo("MISSION IS UPLOADED"));
    }

    [Test]
    public void AMiningLaunch_HasNoMissionNote()
    {
        var vessel = VesselWith(ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Command, Is.Not.Null);
        Assert.That(composer.MissionNote, Is.Null);
    }

    [Test]
    public void NotFor_NamesTheKindTheBotIsNotFor()
    {
        Assert.That(LaunchComposer.NotFor(MissionKind.Mining), Is.EqualTo("NOT FOR MINING"));
        Assert.That(LaunchComposer.NotFor(MissionKind.Investigation), Is.EqualTo("NOT FOR INVESTIGATION"));
    }

    /// <summary>A built pad with an extraction bot in the hangar, on a new Campaign, whose story locks are on.</summary>
    private static Vessel CampaignVessel()
    {
        var vessel = new Vessel(Vessel.Campaign);
        vessel.Commission(DockA);
        vessel.PutInHangar(ExtractionBot);
        vessel.Engine.Advance(1);
        return vessel;
    }

    [Test]
    public void WithStoryLocks_InvestigationIsLocked_WithTheLawyersReason_AndCannotBeChosen()
    {
        var vessel = CampaignVessel();
        var composer = new LaunchComposer(Vessel.Catalog, Vessel.Campaign, DockA);
        Assert.That(composer.KindLock(MissionKind.Investigation), Is.Null, "nothing is locked before the first refresh");

        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Kinds, Is.EqualTo(new[] { MissionKind.Mining, MissionKind.Investigation }), "a locked kind is still shown");
        Assert.That(composer.KindLock(MissionKind.Mining), Is.Null);
        Assert.That(composer.KindLock(MissionKind.Investigation), Is.EqualTo("Opens when the lawyer asks for evidence."));
        Assert.That(composer.SiteLock(Rift), Is.Null);
        Assert.That(composer.SiteLock(DayBehind), Is.EqualTo("Opens when the lawyer asks for evidence."));

        Assert.That(composer.ChooseKind(MissionKind.Investigation), Is.False);
        Assert.That(composer.Kind, Is.EqualTo(MissionKind.Mining));
        Assert.That(composer.Site.Id, Is.EqualTo(Rift));
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(1)));
    }

    [Test]
    public void WithStoryLocks_AChoiceMadeBeforeTheFirstRefresh_MovesToTheFirstOpenKind_OnceItReadsLocked()
    {
        var vessel = CampaignVessel();
        var composer = new LaunchComposer(Vessel.Catalog, Vessel.Campaign, DockA);
        Assert.That(composer.ChooseKind(MissionKind.Investigation), Is.True, "nothing is locked before the first refresh");

        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Kind, Is.EqualTo(MissionKind.Mining));
        Assert.That(composer.Site.Id, Is.EqualTo(Rift));
        Assert.That(composer.Bays[0].Bot, Is.EqualTo(ExtractionBot), "the bays are filled for the site it moved to");
    }

    [Test]
    public void WithStoryLocks_AfterTheFlag_ANewComposerOpensInvestigation()
    {
        var vessel = CampaignVessel();
        var result = vessel.Engine.Execute(new RecordStoryFlag("lawyer_request"));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        var composer = new LaunchComposer(Vessel.Catalog, Vessel.Campaign, DockA);

        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.KindLock(MissionKind.Investigation), Is.Null);
        Assert.That(composer.SiteLock(DayBehind), Is.Null);
        Assert.That(composer.ChooseKind(MissionKind.Investigation), Is.True);
        Assert.That(composer.Site.Id, Is.EqualTo(DayBehind));
        Assert.That(composer.ChooseSite(DayBehind), Is.True);
    }

    [Test]
    public void InSandbox_NothingIsLocked()
    {
        var vessel = VesselWith(ExtractionBot);
        var composer = Composer(DockA);

        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Kinds.Select(composer.KindLock), Is.All.Null);
        Assert.That(Vessel.Catalog.Strata.Select(s => composer.SiteLock(s.Id)), Is.All.Null);
        Assert.That(composer.ChooseKind(MissionKind.Investigation), Is.True);
        Assert.That(composer.Site.Id, Is.EqualTo(DayBehind));
    }

    // A program per bay (mining bot programs spec, Decision 7).

    private static readonly ProgramId NearestRock = new("nearest_rock");

    /// <summary>Writes Spread Out for the Extraction Bot on <paramref name="vessel"/> and answers its id.</summary>
    private static ProgramId WriteSpreadOut(Vessel vessel)
    {
        var result = vessel.Engine.Execute(new AddProgram(ProgramFor.OfBot(ExtractionBot), "Spread Out", Runs.SpreadOut.Rules));
        return ((CommandAccepted)result).Program!.Value;
    }

    /// <summary>A composer at the Rift with two Extraction Bots aboard.</summary>
    private static LaunchComposer TwoAboard(Vessel vessel)
    {
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        Assert.That(composer.Fill(2, ExtractionBot), Is.True, "fixture: two aboard");
        return composer;
    }

    [Test]
    public void ABay_StartsOnTheLaunchProgram()
    {
        var vessel = VesselWith(ExtractionBot, ExtractionBot);
        var composer = TwoAboard(vessel);

        Assert.That(composer.Bays.Select(b => b.Program), Is.EqualTo(new ProgramId?[] { NearestRock, NearestRock }));

        var spread = WriteSpreadOut(vessel);
        vessel.Engine.Execute(new SetLaunchProgram(ExtractionBot, spread));
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays.Select(b => b.Program), Is.EqualTo(new ProgramId?[] { spread, spread }),
            "a bay nobody chose for follows the launch program");
        Assert.That(composer.ProgramsFor(1).Select(p => p.Id), Is.EqualTo(new[] { NearestRock, spread }), "built-ins first");
    }

    [Test]
    public void TheDefault_InBothBays_EstimatesWork132()
    {
        var composer = TwoAboard(VesselWith(ExtractionBot, ExtractionBot));

        Assert.That(composer.Estimate.Work, Is.EqualTo(132));
        Assert.That(composer.Estimate.OneBotTotal, Is.EqualTo(261));
    }

    [Test]
    public void ChoosingSpreadOut_InBothBays_EstimatesWork115()
    {
        var vessel = VesselWith(ExtractionBot, ExtractionBot);
        var spread = WriteSpreadOut(vessel);
        var composer = TwoAboard(vessel);

        Assert.That(composer.ChooseProgram(1, spread), Is.True);
        Assert.That(composer.Bays.Select(b => b.Program), Is.EqualTo(new ProgramId?[] { spread, NearestRock }), "one bay at a time");
        Assert.That(composer.ChooseProgram(2, spread), Is.True);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays.Select(b => b.Program), Is.EqualTo(new ProgramId?[] { spread, spread }), "a choice survives a refresh");
        Assert.That(composer.Estimate.Work, Is.EqualTo(115));
    }

    [Test]
    public void AChoice_IsForgotten_WhenItsBayIsEmptied()
    {
        var vessel = VesselWith(ExtractionBot, ExtractionBot);
        var spread = WriteSpreadOut(vessel);
        var composer = TwoAboard(vessel);
        composer.ChooseProgram(2, spread);

        composer.Fill(2, null);
        composer.Fill(2, ExtractionBot);

        Assert.That(composer.Bays[1].Program, Is.EqualTo(NearestRock));
    }

    [Test]
    public void ChooseProgram_RefusesAProgramForAnotherType_AndAnEmptyBay()
    {
        var vessel = VesselWith(ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.ChooseProgram(1, new ProgramId("basic")), Is.False, "a factory's program");
        Assert.That(composer.ChooseProgram(2, NearestRock), Is.False, "bay 2 is empty");
        Assert.That(composer.ChooseProgram(1, new ProgramId("user:99")), Is.False, "no such program");
        Assert.That(composer.Bays[0].Program, Is.EqualTo(NearestRock));
    }

    [Test]
    public void TheCommand_CarriesEachBaysProgram_InBayOrder()
    {
        var vessel = VesselWith(ExtractionBot, ExtractionBot);
        var spread = WriteSpreadOut(vessel);
        var composer = TwoAboard(vessel);
        composer.ChooseProgram(2, spread);

        Assert.That(composer.Command!.Programs, Is.EqualTo(new[] { NearestRock, spread }));
        Assert.That(composer.Command.Bots, Is.EqualTo(2));
    }

    [Test]
    public void ATickOnTheClock_FliesNoSampleAgain()
    {
        var shipped = Vessel.Catalog;
        var elsewhere = new StratumId("deeper_rift");
        var catalog = shipped with
        {
            Strata = shipped.Strata.Append(shipped.Stratum(Rift)! with { Id = elsewhere }).ToList(),
        };
        var engine = SimulationEngine.NewGame(catalog, Vessel.Scenario);
        engine.State.Vessel.Facilities.Single(f => f.Id == DockA).Built = true;
        engine.State.Vessel.Storages.Single(s => s.Id == Vessel.Hangar).Stock.Add(new StoredItem(ExtractionBot, 2_000));
        var spread = ((CommandAccepted)engine.Execute(new AddProgram(ProgramFor.OfBot(ExtractionBot), "Spread Out", Runs.SpreadOut.Rules))).Program!.Value;
        engine.Advance(1);
        var composer = new LaunchComposer(catalog, Vessel.Scenario, DockA);

        // What the screen reads on every snapshot.
        TripRange Draw()
        {
            composer.Refresh(engine.Snapshot);
            _ = composer.Bays;
            return composer.Estimate.Typical;
        }

        // A range that was kept is the very object; one flown again is another, even with the same numbers in it.
        var flown = Draw();
        for (var i = 0; i < 100; i++)
        {
            engine.Advance(1);
            Assert.That(Draw(), Is.SameAs(flown), "only the tick moved");
        }

        TripRange FlownAgain(string why)
        {
            var now = Draw();
            Assert.That(now, Is.Not.SameAs(flown), why);
            return now;
        }

        Assert.That(composer.Fill(2, ExtractionBot), Is.True);
        flown = FlownAgain("another bay");
        Assert.That(composer.ChooseProgram(2, spread), Is.True);
        flown = FlownAgain("another program");
        Assert.That(composer.ChooseSite(elsewhere), Is.True);
        flown = FlownAgain("another site");

        Assert.That(composer.ChooseProgram(1, spread), Is.True);
        flown = Draw();
        var edited = engine.Execute(new ChangeProgram(spread, new[] { Runs.SpreadOut.Rules[1] }));
        Assert.That(edited, Is.InstanceOf<CommandAccepted>(), (edited as CommandRefused)?.Reason);
        FlownAgain("the same program, another text");
    }

    [Test]
    public void AnEvidenceBay_HasNoProgram_AndNoChoice()
    {
        var vessel = VesselWith(EvidenceBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        composer.ChooseKind(MissionKind.Investigation);

        Assert.That(composer.Bays[0].Bot, Is.EqualTo(EvidenceBot));
        Assert.That(composer.Bays[0].Program, Is.Null);
        Assert.That(composer.ProgramsFor(1), Is.Empty);
        Assert.That(composer.ChooseProgram(1, NearestRock), Is.False);
        Assert.That(composer.Command!.Programs, Is.Null, "the corridor takes no programs");
    }

    /// <summary>
    /// The estimate and the launch are of one crew on one set of programs, by one set of rules. Only the field differs:
    /// the estimate's are the samples and the trip's its own, so the trip's length is not promised.
    /// </summary>
    [TestCase(1, false)]
    [TestCase(2, false)]
    [TestCase(2, true)]
    public void TheEstimatesCrew_IsTheOneTheLaunchSends(int bots, bool spread)
    {
        var vessel = VesselWith(ExtractionBot, ExtractionBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        if (bots == 2)
            composer.Fill(2, ExtractionBot);
        if (spread)
        {
            var id = WriteSpreadOut(vessel);
            composer.Refresh(vessel.Engine.Snapshot);
            for (var bay = 1; bay <= bots; bay++)
                composer.ChooseProgram(bay, id);
        }

        var program = spread ? Runs.SpreadOut : Runs.NearestRock;
        Assert.That(composer.Estimate.Typical, Is.EqualTo(TripSamples.Fly(
            composer.Site, composer.Dock, Enumerable.Repeat(new CrewMember(ExtractionBot, program), bots).ToList(), Vessel.Catalog)));
        Assert.That(vessel.Engine.Execute(composer.Command!), Is.InstanceOf<CommandAccepted>());
        RunHome(vessel);

        var mission = vessel.Engine.Snapshot.Missions.Single();
        Assert.That(mission.FieldSeed, Is.GreaterThan((ulong)TripSamples.Count), "no sample is the field flown");
        Assert.That(mission.Run, Is.EqualTo(Runs.Of(bots, spread, mission.FieldSeed!.Value)));
    }

    [Test]
    public void TheEstimate_OfATimedSite_EqualsTheTripFlown()
    {
        var vessel = VesselWith(EvidenceBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        composer.ChooseKind(MissionKind.Investigation);
        var launchedAt = vessel.Engine.State.Clock.Tick;

        Assert.That(vessel.Engine.Execute(composer.Command!), Is.InstanceOf<CommandAccepted>());
        RunHome(vessel);

        Assert.That(vessel.Engine.State.Clock.Tick - launchedAt, Is.EqualTo(composer.Estimate.Total));
    }
}
