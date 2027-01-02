using Dimenship.Core.Programs;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using Dimenship.Core.Trips;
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
    private static readonly ItemId Hauler = new("hauler");
    private static readonly ItemId Surveyor = new("surveyor");

    /// <summary>The launch screen's model opened over <paramref name="vessel"/>, or over a new one with an empty hangar.</summary>
    private static LaunchComposer Composer(ExecutorId pad, Vessel? vessel = null) =>
        new(Vessel.Catalog, (vessel ?? new Vessel()).Engine.Snapshot, pad);

    /// <summary>The bots of a vessel, by the order it was given them.</summary>
    private static readonly BotId First = new(1);

    private static readonly BotId Second = new(2);
    private static readonly BotId Third = new(3);

    /// <summary>A launch to the Rift from Pad 1 with these bots, in bays 1 up, as the screen sends it.</summary>
    private static LaunchExpedition RiftLaunch(params BotId[] bots) => new(DockA, Rift, bots);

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

    /// <summary>Takes the last <paramref name="bot"/> out of the hangar's state and off the roster, as a test writes a crew.</summary>
    private static void TakeFromHangar(Vessel vessel, ItemId bot)
    {
        var hangar = vessel.Engine.State.Vessel.Storages.Single(s => s.Id == Vessel.Hangar);
        var at = hangar.Stock.FindIndex(i => i.Item == bot);
        hangar.Stock[at] = hangar.Stock[at] with { Amount = hangar.Stock[at].Amount - 1_000 };
        vessel.Engine.State.Bots.Bots.Remove(vessel.Engine.State.Bots.Bots.Last(b => b.Kind == bot && b.Hangar == Vessel.Hangar));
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
        Assert.That(Composer(DockA).Kinds, Is.EqualTo(new[] { MissionKind.Mining, MissionKind.Investigation, MissionKind.Combat }));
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
        var vessel = VesselWith(Hauler);
        var composer = Composer(DockA, vessel);

        Assert.That(composer.OpenBays, Is.EqualTo(2));
        Assert.That(composer.Bays.Select(b => b.Number), Is.EqualTo(new[] { 1, 2 }));
        Assert.That(composer.Bays.Select(b => b.Open), Is.EqualTo(new[] { true, true }));
    }

    [Test]
    public void TheDayBehind_ClosesBayTwo_WithItsLimit()
    {
        var vessel = VesselWith(Surveyor, Surveyor);
        var composer = Composer(DockA, vessel);

        composer.ChooseKind(MissionKind.Investigation);

        Assert.That(composer.OpenBays, Is.EqualTo(1));
        Assert.That(composer.Bays.Count, Is.EqualTo(2));
        Assert.That(composer.Bays[0].Open, Is.True);
        Assert.That(composer.Bays[1], Is.EqualTo(new LaunchBay(2, false, null, "CLOSED · SITE LIMIT 1")));
        Assert.That(LaunchComposer.ClosedSiteLimit(1), Is.EqualTo("CLOSED · SITE LIMIT 1"));
        Assert.That(composer.Fill(2, Second), Is.False, "a closed bay takes no bot");
    }

    [Test]
    public void TheFirstLaunch_FillsOneBay_EvenWithTwoFree()
    {
        var vessel = VesselWith(Hauler, Hauler);
        var composer = Composer(DockA, vessel);

        Assert.That(composer.Bays.Select(b => b.Bot), Is.EqualTo(new BotId?[] { First, null }));
        Assert.That(composer.Crew, Is.EqualTo(1));
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(First)));
    }

    [Test]
    public void AfterATwoBotRiftTrip_TheScreenOpensWithTwo()
    {
        var vessel = VesselWith(Hauler, Hauler);
        var composer = Composer(DockA, vessel);
        Assert.That(composer.Fill(2, Second), Is.True);

        var launch = vessel.Engine.Execute(composer.Command!);
        Assert.That(launch, Is.InstanceOf<CommandAccepted>(), (launch as CommandRefused)?.Reason);
        RunHome(vessel);

        var next = Composer(DockA, vessel);

        Assert.That(next.Bays.Select(b => b.Bot), Is.EqualTo(new BotId?[] { First, Second }));
        Assert.That(next.Command, Is.EqualTo(RiftLaunch(First, Second)));
    }

    /// <summary>
    /// A trip called back still says what the player meant to send, and its field was never seen: the crew is read from
    /// the bays it stood in, which the launch chose, and not from the work.
    /// </summary>
    [Test]
    public void AfterATwoBotTripCalledBack_TheScreenOpensWithTwo()
    {
        var vessel = VesselWith(Hauler, Hauler);
        var composer = Composer(DockA, vessel);
        composer.Fill(2, Second);
        Assert.That(vessel.Engine.Execute(composer.Command!), Is.InstanceOf<CommandAccepted>());
        Assert.That(vessel.Engine.Execute(new CancelExpedition(vessel.Engine.Snapshot.Missions.Single().Id)), Is.InstanceOf<CommandAccepted>());

        var next = Composer(DockA, vessel);

        Assert.That(next.Command, Is.EqualTo(RiftLaunch(First, Second)));
    }

    [Test]
    public void TheRemembered_IsClippedToTheFreeBots()
    {
        var vessel = VesselWith(Hauler, Hauler);
        var composer = Composer(DockA, vessel);
        composer.Fill(2, Second);
        vessel.Engine.Execute(composer.Command!);
        RunHome(vessel);

        TakeFromHangar(vessel, Hauler);
        vessel.Engine.Advance(1);
        var next = Composer(DockA, vessel);

        Assert.That(next.Crew, Is.EqualTo(1));
        Assert.That(next.Command, Is.EqualTo(RiftLaunch(First)));
    }

    [Test]
    public void FillingBayTwo_SendsTwo_AndSavesTheDifferenceOfTheMiddles()
    {
        var vessel = VesselWith(Hauler, Hauler);
        var composer = Composer(DockA, vessel);
        Assert.That(composer.Estimate.Saving, Is.EqualTo(0), "one bot saves nothing against one bot");

        Assert.That(composer.Fill(2, Second), Is.True);

        Assert.That(composer.Command!.Bots, Has.Count.EqualTo(2));
        Assert.That(composer.Estimate.Total, Is.EqualTo(182), "two bots on Nearest Rock, the middle sample");
        Assert.That(composer.Estimate.OneBotTotal, Is.EqualTo(261));
        Assert.That(composer.Estimate.Saving, Is.EqualTo(79));
        Assert.That(composer.Estimate.Typical, Is.EqualTo(new TripRange(163, 182, 248)));
        Assert.That(composer.Bays[1].Note, Is.Null, "a second bot fetches rocks the first would have, so it saves time");
    }

    [Test]
    public void BayTwo_CannotTakeABotThatIsNotFree()
    {
        var vessel = VesselWith(Hauler);
        var composer = Composer(DockA, vessel);
        var bays = composer.Bays;

        Assert.That(composer.Fill(2, Second), Is.False);

        Assert.That(composer.Bays, Is.EqualTo(bays));
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(First)));
    }

    [Test]
    public void ABayThePlayerEmptied_StaysEmpty_PerBay()
    {
        var vessel = VesselWith(Hauler, Hauler);
        var composer = Composer(DockA, vessel);
        composer.Fill(2, Second);

        Assert.That(composer.Fill(1, null), Is.True);
        vessel.PutInHangar(Hauler);
        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays.Select(b => b.Bot), Is.EqualTo(new BotId?[] { null, Second }));
        Assert.That(composer.Bays[0].Note, Is.Null, "an emptied bay says nothing is missing");
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(Second) with { Bays = new[] { 2 } }), "the bot flies from the bay it sits in");

        Assert.That(composer.Fill(1, First), Is.True);
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(First, Second)));
    }

    [Test]
    public void ABotLeavingWhileTwoAreAboard_EmptiesTheSecondBay_AndTheCommandSendsOne()
    {
        var vessel = VesselWith(Hauler, Hauler);
        var composer = Composer(DockA, vessel);
        composer.Fill(2, Second);

        TakeFromHangar(vessel, Hauler);
        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays.Select(b => b.Bot), Is.EqualTo(new BotId?[] { First, null }));
        Assert.That(composer.Bays[1].Note, Is.EqualTo(LaunchComposer.AssembleOne));
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(First)));

        vessel.PutInHangar(Hauler);
        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(First, Third)), "the bay fills again, with the bot just made");
    }

    [Test]
    public void SwitchingFromTheRiftWithTwo_ToTheDayBehind_SendsOne()
    {
        var vessel = VesselWith(Hauler, Hauler, Surveyor, Surveyor);
        var composer = Composer(DockA, vessel);
        composer.Fill(2, Second);
        Assert.That(composer.Crew, Is.EqualTo(2));

        composer.ChooseKind(MissionKind.Investigation);

        Assert.That(composer.Bays.Select(b => b.Bot), Is.EqualTo(new BotId?[] { Third, null }));
        Assert.That(composer.Command, Is.EqualTo(new LaunchExpedition(DockA, DayBehind, new[] { Third })));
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
        Roster.Put(engine.State, catalog, Vessel.Hangar, Hauler, 3);
        engine.Advance(1);
        var composer = new LaunchComposer(catalog, engine.Snapshot, DockA);

        Assert.That(composer.Fill(2, Second), Is.True);
        Assert.That(composer.Fill(3, Third), Is.True);

        // On Nearest Rock a third bot shortens the middle sample's 132 ticks of work to 110, so it is not marked.
        Assert.That(composer.Estimate.Work, Is.EqualTo(110));
        Assert.That(composer.Bays.Select(b => b.Note), Is.EqualTo(new string?[] { null, null, null }));

        // On a program that goes for no rock the field has, it stays at the craft and the two work as they would alone.
        var idle = engine.Execute(new AddProgram(ProgramFor.OfPurpose(Runs.Mining), "Giants Only", new[]
        {
            new ProgramRule("Find", new RuleStep[]
            {
                new SetTarget(new TargetKindId("rock"), new TargetStage[] { new WhereNumber("load", Comparison.GreaterThan, 9_000_000) }),
            }),
        }));
        composer.Refresh(engine.Snapshot);
        engine.Execute(composer.ChooseProgram(3, ((CommandAccepted)idle).Program!.Value)!);
        composer.Refresh(engine.Snapshot);
        Assert.That(composer.Estimate.Work, Is.EqualTo(132));
        Assert.That(composer.Bays.Select(b => b.Note), Is.EqualTo(new string?[] { null, null, "SAVES NO TIME" }));
        Assert.That(LaunchComposer.SavesNoTime, Is.EqualTo("SAVES NO TIME"));
        Assert.That(engine.Execute(composer.Command!), Is.InstanceOf<CommandAccepted>(), "the kernel takes three");
    }

    [Test]
    public void WithAFreeBotInTheHangar_TheFirstBayIsFilled_AndTheCommandIsTheLaunch()
    {
        var vessel = VesselWith(Hauler);
        var composer = Composer(DockA, vessel);

        Assert.That(composer.Bays[0].Bot, Is.EqualTo(First));
        Assert.That(composer.Bays[0].Note, Is.Null);
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(First)));
    }

    [Test]
    public void WithNoneOfTheSitesBot_TheBayAsksForOne_AndThereIsNoCommand()
    {
        var vessel = VesselWith(Surveyor);
        var composer = Composer(DockA, vessel);

        Assert.That(composer.Bays[0].Bot, Is.Null);
        Assert.That(composer.Bays[0].Note, Is.EqualTo("ASSEMBLE ONE IN ROBOTICS"));
        Assert.That(composer.Command, Is.Null);
    }

    [Test]
    public void TheStock_IsARowABot_InRosterOrder_SayingWhichAreInABay()
    {
        var vessel = VesselWith(Hauler, Surveyor, Hauler);
        var composer = Composer(DockA, vessel);

        Assert.That(composer.Stock, Is.EqualTo(new[]
        {
            new HangarBot(First, "HM-K8", Hauler, NearestRock, Aboard: true, Lack: null, Refused: false) { Picture = "loadouts/frames/hauler_frame.svg+loadouts/tools/mining_laser_mk1.svg" },
            new HangarBot(Second, "SE-K8", Surveyor, null, Aboard: false, Lack: null, Refused: true) { Picture = "loadouts/frames/surveyor_frame.camouflaged.svg+loadouts/tools/high_res_evidence_camera.svg" },
            new HangarBot(Third, "HM-B3", Hauler, NearestRock, Aboard: false, Lack: null, Refused: false) { Picture = "loadouts/frames/hauler_frame.svg+loadouts/tools/mining_laser_mk1.svg" },
        }));
    }

    /// <summary>
    /// A site takes what a tool is for, so a surveyor with a laser fills a bay at the Rift beside a hauler, and a hauler with
    /// a camera or with no tool fills none.
    /// </summary>
    [Test]
    public void ACrew_IsPickedByWhatTheToolsAreFor_AndNotByFrame()
    {
        var vessel = VesselWith();
        vessel.PutInHangar(Runs.Set(Runs.Evidence, Hauler));
        vessel.PutInHangar(Vessel.Bare(Hauler));
        vessel.PutInHangar(Runs.Set(Runs.Mining, Surveyor));
        vessel.PutInHangar(Runs.Set(Runs.Mining, Hauler));
        vessel.Engine.Advance(1);
        var composer = Composer(DockA, vessel);

        Assert.That(composer.Stock.Select(b => (b.Name, b.Refused)),
            Is.EqualTo(new[] { ("HE-K8", true), ("H-K8", true), ("SM-K8", false), ("HM-K8", false) }));
        Assert.That(composer.BotsFor(2).Select(b => b.Name), Is.EqualTo(new[] { "HM-K8" }), "bay 1 holds the surveyor");
        Assert.That(composer.ProgramsFor(1).Select(p => p.Id), Is.EqualTo(new[] { NearestRock }), "a program for mining, on either frame");
    }

    [Test]
    public void ABaysPicker_ListsTheFreeBotsOfTheSitesKind_ByName()
    {
        var vessel = VesselWith(Surveyor, Hauler, Hauler);
        vessel.Commission(DockB);
        vessel.Engine.Advance(1);
        Assert.That(vessel.Engine.Execute(new LaunchExpedition(DockB, Rift, new[] { Second })), Is.InstanceOf<CommandAccepted>());
        var composer = Composer(DockA, vessel);

        Assert.That(composer.BotsFor(1).Select(b => b.Name), Is.EqualTo(new[] { "HM-B3" }),
            "neither the Evidence Bot nor the miner that is away");
    }

    // Bots that cannot work (bot equipment spec, Decision 6).

    private static readonly BotBuild Grounded = Runs.MinerBuild.With("thruster", null);

    /// <summary>The camera and a thruster, which the Surveyor's own power does not run.</summary>
    private static readonly BotBuild Dim = Runs.Set(Runs.Evidence, Surveyor).With("thruster", new FittingId("standard_thruster"));

    private static Vessel VesselOf(params BotBuild[] bots)
    {
        var vessel = VesselWith();
        foreach (var bot in bots)
            vessel.PutInHangar(bot);
        vessel.Engine.Advance(1);
        return vessel;
    }

    [Test]
    public void ThePicker_ListsABotThatCannotWork_WithItsReason_AndGreysItAtATimedSite()
    {
        var vessel = VesselOf(Runs.MinerBuild, Grounded, Dim, Runs.Set(Runs.Evidence, Surveyor));
        var composer = Composer(DockA, vessel);

        Assert.That(composer.BotsFor(1).Select(b => (b.Name, b.Lack, b.Refused)),
            Is.EqualTo(new[] { ("HM-K8", null, false), ("HM-B3", "NO THRUSTER", false) }));
        Assert.That(composer.Fill(1, Second), Is.True, "a field takes it");
        Assert.That(composer.Bays[0], Is.EqualTo(new LaunchBay(1, true, Second, "NO THRUSTER", NearestRock)));
        Assert.That(vessel.Engine.Execute(composer.Command!), Is.InstanceOf<CommandAccepted>());

        composer.ChooseKind(MissionKind.Investigation);

        Assert.That(composer.BotsFor(1).Select(b => (b.Name, b.Lack, b.Refused)),
            Is.EqualTo(new[] { ("SE-K8", "SHORT OF POWER", true), ("SE-B3", null, false) }),
            "and the one with no thruster lacks nothing at a site with nowhere to fly to");
        Assert.That(composer.Fill(1, Third), Is.False);
    }

    /// <summary>The reason a row gives is about the site chosen: a camera's bot is not for mining, whatever else it is without.</summary>
    [Test]
    public void TheStock_SaysNoTool_AndNothingOfABotForOtherWork()
    {
        var composer = Composer(DockA, VesselOf(Vessel.Bare(Hauler), Dim));

        Assert.That(composer.Stock.Select(b => (b.Name, b.Lack, b.Refused)),
            Is.EqualTo(new[] { ("H-K8", "NO TOOL", true), ("SE-K8", null, true) }));
    }

    /// <summary>
    /// A bot whose refit is ordered is still in the hangar, and the kernel launches it no more. The bay lets go of it by
    /// itself, takes the next that can go, and neither offers it again nor lets it be put there.
    /// </summary>
    [Test]
    public void ABayHoldingABotWhoseRefitIsOrdered_LetsItGo()
    {
        var vessel = VesselWith(Hauler, Hauler);
        var composer = Composer(DockA, vessel);
        Assert.That(composer.Bays[0].Bot, Is.EqualTo(First), "fixture");

        OrderARefitOfTheFirst(vessel);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(vessel.Engine.Snapshot.Bots[0].Hangar, Is.EqualTo(Vessel.Hangar), "fixture: it is still there");
        Assert.That(composer.Bays[0].Bot, Is.EqualTo(Second));
        Assert.That(composer.BotsFor(1).Select(b => b.Id), Is.EqualTo(new[] { Second }));
        Assert.That(composer.Fill(1, First), Is.False);
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(Second)));
    }

    /// <summary>
    /// The hangar's rail lists every bot there, so it says what no bay's picker does. The refit comes before anything of the
    /// site's: a bot of other work with a refit ordered would be refused for the refit too.
    /// </summary>
    [Test]
    public void TheStock_SaysABotIsWaitingForItsRefit_WhateverTheSite()
    {
        var vessel = VesselWith(Hauler, Hauler);
        OrderARefitOfTheFirst(vessel);
        var composer = Composer(DockA, vessel);

        Assert.That(composer.Stock.Select(b => (b.Id, b.Lack, b.Refused)),
            Is.EqualTo(new[] { (First, (string?)"WAITING FOR REFIT", true), (Second, null, false) }));

        composer.ChooseKind(MissionKind.Investigation);
        Assert.That(composer.Stock.Select(b => (b.Id, b.Lack, b.Refused)),
            Is.EqualTo(new[] { (First, (string?)"WAITING FOR REFIT", true), (Second, null, true) }));

        vessel.Engine.Execute(new CancelOrder(vessel.Engine.Snapshot.Bots[0].RefitOrder!.Value));
        composer.Refresh(vessel.Engine.Snapshot);
        composer.ChooseKind(MissionKind.Mining);
        Assert.That(composer.Stock.Select(b => (b.Lack, b.Refused)), Is.All.EqualTo(((string?)null, false)));
    }

    /// <summary>Orders a refit with nothing of its material aboard, so that no factory can load it and the bot stays in the hangar.</summary>
    private static void OrderARefitOfTheFirst(Vessel vessel)
    {
        var smaller = Runs.MinerBuild.With("power", null).With("thruster", new FittingId("compact_thruster"));
        var metal = vessel.Engine.State.Vessel.Storages.Single(s => s.Id == vessel.Engine.State.Vessel.Hold).Stock;
        metal.RemoveAll(s => s.Item == new ItemId("basic_metals"));
        var placed = vessel.Engine.Execute(new PlaceOrder(vessel.Engine.PlanOrder(BotOrder.Refit(vessel.Engine.Snapshot, First, smaller))));
        Assert.That(placed, Is.InstanceOf<CommandAccepted>(), (placed as CommandRefused)?.Reason);
    }

    [Test]
    public void ABay_IsNotFilledByItself_WithABotTheSiteWouldRefuse()
    {
        var vessel = VesselOf(Dim);
        var composer = Composer(DockA, vessel);
        composer.ChooseKind(MissionKind.Investigation);

        Assert.That(composer.Bays[0], Is.EqualTo(new LaunchBay(1, true, null, LaunchComposer.AssembleOne)));
        Assert.That(composer.Command, Is.Null);

        vessel.PutInHangar(Surveyor);
        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Command!.Bots, Is.EqualTo(new[] { Second }), "the first the site would take");
    }

    [Test]
    public void TheEstimate_ReadsEachBaysOwnBuild()
    {
        var light = Runs.Set(Runs.Mining, Surveyor);
        var composer = Composer(DockA, VesselOf(Runs.MinerBuild, light, Grounded));
        TripRange Flown(params (BotBuild Build, int Bay)[] crew) => TripSamples.Fly(
            Runs.Rift, Runs.Dock, crew.Select(m => new CrewMember(m.Build, Runs.NearestRock, m.Bay)).ToList(), Vessel.Catalog);

        composer.Fill(2, Second);
        Assert.That(composer.Estimate.Typical, Is.EqualTo(Flown((Runs.MinerBuild, 1), (light, 2))));

        composer.Fill(1, Third);
        var alone = Flown((light, 2));
        Assert.That(composer.Estimate.Typical, Is.EqualTo(alone), "the bot in bay 2 does it all");
        Assert.That(composer.Estimate.Saving, Is.Zero, "one bot works, so there is nothing for it to save against");
        Assert.That(composer.Bays.Select(b => b.Note), Is.EqualTo(new[] { "NO THRUSTER", null }), "and it is not the one that saves no time");

        composer.Fill(2, null);
        Assert.That(composer.Estimate, Is.EqualTo(new TripEstimate(10, 20, 0, 20, 50, new TripRange(50, 50, 50), Sampled: true)), "the way there and back");
    }

    [Test]
    public void ABotAlreadyInAnotherBay_IsNotOfferedTwice()
    {
        var vessel = VesselWith(Hauler, Hauler, Hauler);
        var composer = Composer(DockA, vessel);

        Assert.That(composer.BotsFor(1).Select(b => b.Id), Is.EqualTo(new[] { First, Second, Third }), "its own bot stands in its list");
        Assert.That(composer.BotsFor(2).Select(b => b.Id), Is.EqualTo(new[] { Second, Third }));
        Assert.That(composer.Fill(2, First), Is.False, "nor taken from bay 1 behind the player's back");
        Assert.That(composer.BotsFor(3), Is.Empty, "a bay the craft does not have");
    }

    [Test]
    public void ABay_TakesTheBotThePlayerPicks_AndKeepsIt()
    {
        var vessel = VesselWith(Hauler, Hauler, Hauler);
        var composer = Composer(DockA, vessel);

        Assert.That(composer.Fill(1, Third), Is.True);
        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(Third)));
        Assert.That(composer.Fill(2, First), Is.True);
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(Third, First)));
    }

    [Test]
    public void ABay_StartsOnTheBotThatLastFlewItToThisKindOfSite_WhenItIsHome()
    {
        var vessel = VesselWith(Hauler, Hauler, Hauler, Surveyor);
        Assert.That(vessel.Engine.Execute(RiftLaunch(Third, Second)), Is.InstanceOf<CommandAccepted>());
        RunHome(vessel);
        Assert.That(vessel.Engine.Execute(new LaunchExpedition(DockA, DayBehind, new[] { new BotId(4) })), Is.InstanceOf<CommandAccepted>());
        RunHome(vessel);

        var composer = Composer(DockA, vessel);

        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(Third, Second)), "the trip to the archive says nothing of the Rift");
    }

    /// <summary>Another pad's craft is another craft: who flew its bay 1 is not who flew this one's.</summary>
    [Test]
    public void ABay_RemembersItsOwnPadsBot()
    {
        var vessel = VesselWith(Hauler, Hauler, Hauler);
        vessel.Commission(DockB);
        vessel.Engine.Advance(1);
        Assert.That(vessel.Engine.Execute(RiftLaunch(Third)), Is.InstanceOf<CommandAccepted>());
        Assert.That(vessel.Engine.Execute(new LaunchExpedition(DockB, Rift, new[] { Second })), Is.InstanceOf<CommandAccepted>());
        RunHome(vessel);

        Assert.That(Composer(DockA, vessel).Command!.Bots, Is.EqualTo(new[] { Third }));
        Assert.That(Composer(DockB, vessel).Command!.Bots, Is.EqualTo(new[] { Second }));
    }

    [Test]
    public void ABayWhoseRememberedBotIsAway_StartsOnTheFirstFreeBot_InRosterOrder()
    {
        var vessel = VesselWith(Hauler, Hauler, Hauler);
        vessel.Commission(DockB);
        vessel.Engine.Advance(1);
        Assert.That(vessel.Engine.Execute(RiftLaunch(Third, First)), Is.InstanceOf<CommandAccepted>());
        RunHome(vessel);
        Assert.That(vessel.Engine.Execute(new LaunchExpedition(DockB, Rift, new[] { Third })), Is.InstanceOf<CommandAccepted>());

        var composer = Composer(DockA, vessel);

        // The crew is as big as the last one sent, which was the other pad's one bot.
        Assert.That(composer.Command!.Bots, Is.EqualTo(new[] { First }));
    }

    /// <summary>
    /// How many the latest trip took is for a screen that opens. On one already open a crew that shrank because the other pad sent one bot would
    /// leave a craft half full under a player who touched nothing.
    /// </summary>
    [Test]
    public void ACrewAlreadyAboard_StandsWhenTheOtherPadSendsASmallerOne()
    {
        var vessel = VesselWith(Hauler, Hauler, Hauler);
        vessel.Commission(DockB);
        vessel.Engine.Advance(1);
        Assert.That(vessel.Engine.Execute(RiftLaunch(First, Second)), Is.InstanceOf<CommandAccepted>());
        RunHome(vessel);
        var composer = Composer(DockA, vessel);
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(First, Second)), "fixture: two aboard, and the player filled neither bay");

        Assert.That(vessel.Engine.Execute(new LaunchExpedition(DockB, Rift, new[] { Third })), Is.InstanceOf<CommandAccepted>());
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(First, Second)));
        Assert.That(Composer(DockA, vessel).Crew, Is.EqualTo(1), "a screen opened now goes by the latest crew");
    }

    /// <summary>What a bay keeps is its bot, not its place in the crew: with that bot gone it is filled as the latest crew says, which is one.</summary>
    [Test]
    public void ABayWhoseBotTheOtherPadSends_GoesByTheLatestCrewAgain()
    {
        var vessel = VesselWith(Hauler, Hauler, Hauler);
        vessel.Commission(DockB);
        vessel.Engine.Advance(1);
        Assert.That(vessel.Engine.Execute(RiftLaunch(First, Second)), Is.InstanceOf<CommandAccepted>());
        RunHome(vessel);
        var composer = Composer(DockA, vessel);

        Assert.That(vessel.Engine.Execute(new LaunchExpedition(DockB, Rift, new[] { Second })), Is.InstanceOf<CommandAccepted>());
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays.Select(b => b.Bot), Is.EqualTo(new BotId?[] { First, null }));
    }

    /// <summary>A bot bay 2 remembers is not spent on bay 1, whose own is away.</summary>
    [Test]
    public void ABayWithNobodyRememberedHome_LeavesAnotherBaysBotToIt()
    {
        var vessel = VesselWith(Hauler, Hauler, Hauler, Hauler);
        Assert.That(vessel.Engine.Execute(RiftLaunch(new BotId(4), First)), Is.InstanceOf<CommandAccepted>());
        RunHome(vessel);
        TakeFromHangar(vessel, Hauler);
        vessel.Engine.Advance(1);

        Assert.That(Composer(DockA, vessel).Command, Is.EqualTo(RiftLaunch(Second, First)));
    }

    [Test]
    public void TheFirstTripOfAKind_FillsOneBay_WithTheFirstFreeBot()
    {
        var composer = Composer(DockA, VesselWith(Surveyor, Hauler, Hauler));

        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(Second)));
        composer.ChooseKind(MissionKind.Investigation);
        Assert.That(composer.Command, Is.EqualTo(new LaunchExpedition(DockA, DayBehind, new[] { First })));
    }

    [Test]
    public void LeavingTheBayEmpty_LeavesNoCommand_AndARefreshDoesNotRefillIt()
    {
        var vessel = VesselWith(Hauler);
        var composer = Composer(DockA, vessel);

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
        var vessel = VesselWith(Hauler);
        var composer = Composer(DockA, vessel);
        composer.Fill(1, null);

        vessel.PutInHangar(Hauler);
        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.BotsFor(1), Has.Count.EqualTo(2));
        Assert.That(composer.Bays[0].Bot, Is.Null);
        Assert.That(composer.Command, Is.Null);

        Assert.That(composer.Fill(1, First), Is.True);
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(First)));
    }

    [Test]
    public void ABayEmptiedBecauseItsBotLeft_RefillsWhenABotIsFreeAgain()
    {
        var vessel = VesselWith(Hauler);
        vessel.Commission(DockB);
        vessel.Engine.Advance(1);
        var composer = Composer(DockA, vessel);
        Assert.That(composer.Bays[0].Bot, Is.EqualTo(First));

        var launch = vessel.Engine.Execute(new LaunchExpedition(DockB, Rift, new[] { First }));
        Assert.That(launch, Is.InstanceOf<CommandAccepted>(), (launch as CommandRefused)?.Reason);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays[0].Bot, Is.Null);
        Assert.That(composer.Bays[0].Note, Is.EqualTo(LaunchComposer.AssembleOne));

        vessel.PutInHangar(Hauler);
        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays[0].Bot, Is.EqualTo(Second));
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(Second)));
    }

    [Test]
    public void ABotTheSiteDoesNotTake_CannotFillTheBay()
    {
        var vessel = VesselWith(Hauler, Surveyor);
        var composer = Composer(DockA, vessel);
        var bays = composer.Bays;
        var command = composer.Command;

        Assert.That(composer.Fill(1, Second), Is.False);

        Assert.That(composer.Bays, Is.EqualTo(bays));
        Assert.That(composer.Command, Is.EqualTo(command));
    }

    [Test]
    public void ABotTheHangarHasNoneOf_CannotFillTheBay()
    {
        var vessel = VesselWith(Surveyor);
        var composer = Composer(DockA, vessel);

        Assert.That(composer.Fill(1, new BotId(9)), Is.False, "nobody aboard has that name");
        Assert.That(composer.Bays[0].Note, Is.EqualTo(LaunchComposer.AssembleOne));
    }

    [Test]
    public void ABotThatLeavesTheHangarWhileOpen_EmptiesItsBay()
    {
        var vessel = VesselWith(Hauler);
        var composer = Composer(DockA, vessel);
        Assert.That(composer.Bays[0].Bot, Is.EqualTo(First));

        TakeFromHangar(vessel, Hauler);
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
        var vessel = VesselWith(Hauler);
        var composer = Composer(DockA, vessel);

        var result = vessel.Engine.Execute(composer.Command!);

        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        Assert.That(vessel.Engine.Available(Vessel.Hangar, Hauler), Is.EqualTo(0));
    }

    [Test]
    public void TheCommand_IsAcceptedByTheKernel_WithTwo()
    {
        var vessel = VesselWith(Hauler, Hauler);
        var composer = Composer(DockA, vessel);
        composer.Fill(2, Second);

        var result = vessel.Engine.Execute(composer.Command!);

        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        Assert.That(vessel.Engine.Available(Vessel.Hangar, Hauler), Is.EqualTo(0));
        Assert.That(vessel.Engine.Snapshot.Missions.Single().Bays, Is.EqualTo(new[] { 1, 2 }));
    }

    [Test]
    public void AnEvidenceLaunch_SaysItsMissionIsUploaded_AndWhatTheBotPassesFor_WhileABotIsAboard()
    {
        var vessel = VesselWith(Surveyor);
        var composer = Composer(DockA);
        composer.ChooseKind(MissionKind.Investigation);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.MissionNote, Is.EqualTo("MISSION IS UPLOADED · CAMOUFLAGE: CEILING LIGHT"));
        Assert.That(composer.Command, Is.Not.Null);

        composer.Fill(1, null);
        Assert.That(composer.MissionNote, Is.Null, "with nobody aboard there is nobody to have uploaded it to");

        composer.Fill(1, First);
        Assert.That(composer.MissionNote, Is.EqualTo("MISSION IS UPLOADED · CAMOUFLAGE: CEILING LIGHT"));
    }

    [Test]
    public void AMiningLaunch_HasNoMissionNote()
    {
        var vessel = VesselWith(Hauler);
        var composer = Composer(DockA, vessel);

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
        vessel.PutInHangar(Hauler);
        vessel.Engine.Advance(1);
        return vessel;
    }

    [Test]
    public void WithStoryLocks_InvestigationIsLocked_WithTheLawyersReason_AndCannotBeChosen()
    {
        var vessel = CampaignVessel();
        var composer = new LaunchComposer(Vessel.Catalog, vessel.Engine.Snapshot, DockA);

        Assert.That(composer.Kinds, Is.EqualTo(new[] { MissionKind.Mining, MissionKind.Investigation }), "a locked kind is still shown");
        Assert.That(composer.KindLock(MissionKind.Mining), Is.Null);
        Assert.That(composer.KindLock(MissionKind.Investigation)?.Reason, Is.EqualTo("Opens when the lawyer asks for evidence."));
        Assert.That(composer.SiteLock(Rift), Is.Null);
        Assert.That(composer.SiteLock(DayBehind)?.Reason, Is.EqualTo("Opens when the lawyer asks for evidence."));

        Assert.That(composer.ChooseKind(MissionKind.Investigation), Is.False);
        Assert.That(composer.Kind, Is.EqualTo(MissionKind.Mining));
        Assert.That(composer.Site.Id, Is.EqualTo(Rift));
        Assert.That(composer.Command, Is.EqualTo(RiftLaunch(First)));
    }

    /// <summary>The ship wreck's bots cannot be built or named in a campaign that has not reached it, so its type of mission is not listed at all.</summary>
    [Test]
    public void WithStoryLocks_AFightIsNotListed_UntilTheStoryReachesIt()
    {
        var vessel = CampaignVessel();
        Assert.That(new LaunchComposer(Vessel.Catalog, vessel.Engine.Snapshot, DockA).Kinds, Has.None.EqualTo(MissionKind.Combat));

        Assert.That(vessel.Engine.Execute(new RecordStoryFlag("ship_wreck")), Is.InstanceOf<CommandAccepted>());
        var told = new LaunchComposer(Vessel.Catalog, vessel.Engine.Snapshot, DockA);

        Assert.That(told.Kinds, Has.One.EqualTo(MissionKind.Combat));
        Assert.That(told.KindLock(MissionKind.Combat)?.Tag, Is.EqualTo("NO COORDINATES"), "the story holds it back no more, and it has still to be found");
    }

    private static readonly PurposeId Fighting = new("combat");

    private static readonly StratumId ShipWreck = new("ship_wreck");

    /// <summary>Scans played from press to find until one is the Ship Wreck's, which is how a player comes by its location: scans find the sites in turn.</summary>
    private static void Scan(Vessel vessel)
    {
        for (var scan = 0; scan == 0 || (scan < 2 && vessel.Engine.Snapshot.Location?.Site != ShipWreck); scan++)
        {
            Assert.That(vessel.Engine.Execute(new StartScan()), Is.InstanceOf<CommandAccepted>());
            vessel.Engine.Advance(Vessel.Catalog.Computer(vessel.Engine.Snapshot.Computer!.Model)!.Scan!.WorkTicks);
        }

        Assert.That(vessel.Engine.Snapshot.Location?.Site, Is.EqualTo(ShipWreck), "fixture");
        Assert.That(vessel.Engine.Snapshot.Location?.Standing, Is.EqualTo(LocationStanding.Good), "fixture: the scan stood still");
    }

    private static LaunchComposer AtTheShipWreck(params BotBuild[] bots)
    {
        var vessel = VesselOf(bots);
        Scan(vessel);
        var composer = Composer(DockA, vessel);
        Assert.That(composer.ChooseKind(MissionKind.Combat), Is.True, "fixture");
        return composer;
    }

    private static readonly LaunchLock NotFound = new("NO COORDINATES", "The Ship Wreck has not been found. Scan for it on Central Computing.");
    private static readonly LaunchLock Obsolete = new("NO COORDINATES", "The coordinates of the Ship Wreck are obsolete. Scan again.");
    private static readonly LaunchLock Taken = new("NO COORDINATES", "A craft is already on its way to the Ship Wreck.");

    /// <summary>Both pads built, three fighters in the hangar and the Ship Wreck found, with the screen open on Pad 1 and two of them aboard.</summary>
    private static (Vessel Vessel, LaunchComposer Composer) TwoFightersAboard()
    {
        var vessel = new Vessel(Vessel.ReadyHull);
        vessel.Commission(DockA);
        vessel.Commission(DockB);
        for (var i = 0; i < 3; i++)
            vessel.PutInHangar(Runs.Set(Fighting, Hauler));
        vessel.Engine.Advance(1);
        Scan(vessel);
        var composer = Composer(DockA, vessel);
        Assert.That(composer.ChooseKind(MissionKind.Combat), Is.True, "fixture");
        Assert.That(composer.Fill(2, Second), Is.True, "fixture");
        Assert.That(composer.Command, Is.EqualTo(new LaunchExpedition(DockA, ShipWreck, new[] { First, Second }, new[] { 1, 2 })), "fixture");
        return (vessel, composer);
    }

    /// <summary>The screen as it stands over a site that closed under it: what the player set is there, and nothing can be sent.</summary>
    private static void AssertHeld(LaunchComposer composer, IReadOnlyList<LaunchBay> bays, LaunchLock why)
    {
        Assert.That((composer.Kind, composer.Site.Id), Is.EqualTo((MissionKind.Combat, ShipWreck)));
        Assert.That(composer.Bays, Is.EqualTo(bays));
        Assert.That((composer.Command, composer.Ready), Is.EqualTo(((LaunchExpedition?)null, false)));
        Assert.That((composer.KindLock(MissionKind.Combat), composer.SiteLock(ShipWreck)), Is.EqualTo((why, why)));
        Assert.That(composer.ExpiresIn(ShipWreck), Is.Null);
    }

    [Test]
    public void ASiteNobodyFound_IsListed_AndCannotBeChosen_AndSaysWhy()
    {
        var composer = Composer(DockA, VesselOf(Runs.Set(Fighting, Hauler)));

        Assert.That(composer.Kinds, Has.One.EqualTo(MissionKind.Combat));
        Assert.That(composer.KindLock(MissionKind.Combat), Is.EqualTo(NotFound));
        Assert.That(composer.SiteLock(ShipWreck), Is.EqualTo(NotFound));
        Assert.That(composer.ExpiresIn(ShipWreck), Is.Null);

        Assert.That(composer.ChooseKind(MissionKind.Combat), Is.False);
        Assert.That((composer.Kind, composer.Site.Id), Is.EqualTo((MissionKind.Mining, Rift)));
    }

    [Test]
    public void ASiteTheStoryHoldsBack_KeepsItsTagAndReason()
    {
        var composer = Composer(DockA, CampaignVessel());
        var awaited = new LaunchLock("AWAITING A REQUEST", "Opens when the lawyer asks for evidence.");

        Assert.That(composer.KindLock(MissionKind.Investigation), Is.EqualTo(awaited));
        Assert.That(composer.SiteLock(DayBehind), Is.EqualTo(awaited));
    }

    /// <summary>
    /// As the kernel tells them (computer scans spec, Decision 8): a player sent to scan for a site the story keeps closed would find it and
    /// still be refused. With nothing open anywhere the press goes through, so that the kernel is there to say so.
    /// </summary>
    [Test]
    public void ASiteTheStoryHoldsBack_ThatNobodyFound_SaysTheStorysReason_AndLeavesTheRefusalToTheKernel()
    {
        var shipped = Vessel.Catalog;
        var catalog = shipped with { Strata = new[] { shipped.Stratum(ShipWreck)! with { Unlock = "later" } } };
        var snapshot = VesselOf(Runs.Set(Fighting, Hauler)).Engine.Snapshot with { StoryLocks = true, StoryFlags = new[] { "ship_wreck" } };

        var composer = new LaunchComposer(catalog, snapshot, DockA);

        Assert.That(composer.SiteLock(ShipWreck), Is.EqualTo(new LaunchLock("AWAITING A REQUEST", "Opens later in the story.")));
        Assert.That(composer.Command, Is.EqualTo(new LaunchExpedition(DockA, ShipWreck, new[] { First })));
    }

    [Test]
    public void WithTheFirstKindsSiteNotFound_TheScreenOpensOnTheFirstOpenOne()
    {
        var shipped = Vessel.Catalog;
        var catalog = shipped with
        {
            Strata = shipped.Strata.Select(s => s.Id == Rift ? s with { Scan = new SiteScan(100) } : s).ToList(),
        };

        var composer = new LaunchComposer(catalog, VesselWith(Surveyor).Engine.Snapshot with { SitesToFind = new[] { Rift } }, DockA);

        Assert.That(composer.KindLock(MissionKind.Mining)?.Tag, Is.EqualTo("NO COORDINATES"), "fixture");
        Assert.That((composer.Kind, composer.Site.Id), Is.EqualTo((MissionKind.Investigation, DayBehind)));
        Assert.That(composer.Bays[0].Bot, Is.EqualTo(First));
    }

    [Test]
    public void AFoundSite_CanBeChosen_AndSaysHowLongItIsGood()
    {
        var vessel = VesselOf(Runs.Set(Fighting, Hauler));
        Scan(vessel);
        var composer = Composer(DockA, vessel);
        var good = Vessel.Catalog.Stratum(ShipWreck)!.Scan!.GoodForTicks;

        Assert.That((composer.KindLock(MissionKind.Combat), composer.SiteLock(ShipWreck)), Is.EqualTo(((LaunchLock?)null, (LaunchLock?)null)));
        Assert.That(composer.ChooseKind(MissionKind.Combat), Is.True);
        Assert.That(composer.ChooseSite(ShipWreck), Is.True);
        Assert.That(composer.ExpiresIn(ShipWreck), Is.EqualTo(good));
        Assert.That(composer.ExpiresIn(Rift), Is.Null, "a site that is always there");
        Assert.That(composer.Ready, Is.True);

        vessel.Engine.Advance(50);
        composer.Refresh(vessel.Engine.Snapshot);

        var snapshot = vessel.Engine.Snapshot;
        Assert.That(composer.ExpiresIn(ShipWreck), Is.EqualTo(good - 50).And.EqualTo(snapshot.Location!.ExpiresAtTick - snapshot.Tick));
    }

    /// <summary>A screen that let go of the site would throw away the crew the player was setting up, and put another trip under the same button.</summary>
    [Test]
    public void WhenTheCoordinatesExpire_WithTheScreenOpen_TheCrewStays_AndNothingCanBeSent()
    {
        var (vessel, composer) = TwoFightersAboard();
        var bays = composer.Bays;

        vessel.Engine.Advance(composer.ExpiresIn(ShipWreck)!.Value - 1);
        composer.Refresh(vessel.Engine.Snapshot);
        Assert.That((composer.Ready, composer.ExpiresIn(ShipWreck)), Is.EqualTo((true, 1)), "its last tick");

        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        AssertHeld(composer, bays, Obsolete);
        Assert.That(composer.ChooseSite(ShipWreck), Is.False);
        AssertHeld(composer, bays, Obsolete);
    }

    [Test]
    public void WhenTheOtherPadTakesIt_TheSameHolds()
    {
        var (vessel, composer) = TwoFightersAboard();
        var bays = composer.Bays;

        Assert.That(vessel.Engine.Execute(new LaunchExpedition(DockB, ShipWreck, new[] { Third })), Is.InstanceOf<CommandAccepted>());
        composer.Refresh(vessel.Engine.Snapshot);

        AssertHeld(composer, bays, Taken);
    }

    /// <summary>
    /// The line beside CANCEL is the one with room for the whole reason. Left at what the launch would do, it would promise that the bots leave
    /// beside a button that is off.
    /// </summary>
    [Test]
    public void TheLineBesideCancel_SaysWhyTheChosenSiteIsClosed_WhileItIs()
    {
        var (vessel, composer) = TwoFightersAboard();
        var promise = new LaunchNote("On confirm the bots leave the hangar and the craft lifts off from Pad 1.", LaunchNoteKind.Consequence);
        Assert.That(LaunchNote.Of(composer), Is.EqualTo(promise));

        vessel.Engine.Advance(composer.ExpiresIn(ShipWreck)!.Value);
        composer.Refresh(vessel.Engine.Snapshot);
        Assert.That(LaunchNote.Of(composer), Is.EqualTo(new LaunchNote(Obsolete.Reason, LaunchNoteKind.Held)));

        Scan(vessel);
        composer.Refresh(vessel.Engine.Snapshot);
        Assert.That(LaunchNote.Of(composer), Is.EqualTo(promise));
    }

    /// <summary>A mission that is uploaded goes nowhere while its site is closed, so the reason is said and not the upload.</summary>
    [Test]
    public void TheLineBesideCancel_SaysTheMissionIsUploaded_AndTheLockBeforeThat()
    {
        var snapshot = VesselWith(Surveyor).Engine.Snapshot;
        var composer = new LaunchComposer(Vessel.Catalog, snapshot, DockA);
        composer.ChooseKind(MissionKind.Investigation);
        Assert.That(LaunchNote.Of(composer), Is.EqualTo(new LaunchNote(composer.MissionNote!, LaunchNoteKind.Mission)));

        composer.Refresh(snapshot with { StoryLocks = true });

        Assert.That(composer.MissionNote, Is.Not.Null, "fixture: the bot is still aboard");
        Assert.That(LaunchNote.Of(composer), Is.EqualTo(new LaunchNote("Opens when the lawyer asks for evidence.", LaunchNoteKind.Held)));
    }

    [Test]
    public void WhenANewLocationIsFound_TheScreenCanSendAgain_WithNoPress()
    {
        var (vessel, composer) = TwoFightersAboard();
        var command = composer.Command;
        vessel.Engine.Advance(composer.ExpiresIn(ShipWreck)!.Value);
        composer.Refresh(vessel.Engine.Snapshot);
        Assert.That(composer.Ready, Is.False, "fixture");

        Scan(vessel);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.SiteLock(ShipWreck), Is.Null);
        Assert.That(composer.Command, Is.EqualTo(command));
        Assert.That(vessel.Engine.Execute(composer.Command!), Is.InstanceOf<CommandAccepted>());
    }

    /// <summary>The player's own launch takes the location as any other does, and calling it back gives it back.</summary>
    [Test]
    public void ItsOwnLaunch_ClosesTheSite_AndCallingItBackOpensItAgain()
    {
        var (vessel, composer) = TwoFightersAboard();

        Assert.That(vessel.Engine.Execute(composer.Command!), Is.InstanceOf<CommandAccepted>());
        composer.Refresh(vessel.Engine.Snapshot);
        Assert.That((composer.SiteLock(ShipWreck), composer.Command), Is.EqualTo((Taken, (LaunchExpedition?)null)));

        Assert.That(vessel.Engine.Execute(new CancelExpedition(vessel.Engine.Snapshot.Missions.Single().Id)), Is.InstanceOf<CommandAccepted>());
        composer.Refresh(vessel.Engine.Snapshot);
        Assert.That((composer.SiteLock(ShipWreck), composer.Ready), Is.EqualTo(((LaunchLock?)null, true)));
        Assert.That(vessel.Engine.Execute(composer.Command!), Is.InstanceOf<CommandAccepted>());
    }

    /// <summary>
    /// A field's lengths are twenty sample trips, and twenty sample fights are twenty simulations behind the glass (drone swarm spec, Decision
    /// 17): two crews with two estimates would tell which of them wins.
    /// </summary>
    [Test]
    public void AFight_IsMeasuredByItsLimit_TheSameForEveryCrew()
    {
        var hauler = Runs.Set(Fighting, Hauler);
        var one = AtTheShipWreck(hauler);
        var two = AtTheShipWreck(hauler.With("tool", new FittingId("rail_gun_mk1")), Runs.Set(Fighting, Surveyor));
        two.Fill(2, Second);
        var limit = one.Site.Field!.WorkLimit;
        var length = 50 + limit;

        Assert.That(two.Crew, Is.EqualTo(2), "fixture");
        Assert.That(one.Estimate, Is.EqualTo(new TripEstimate(10, 20, limit, 20, length, new TripRange(length, length, length), Sampled: false, ByLimit: true)));
        Assert.That(two.Estimate, Is.EqualTo(one.Estimate));
        Assert.That(two.Estimate.Saving, Is.Zero);
    }

    /// <summary>Of two alike the second makes the middle sample no shorter, which at a rock field is worth a note and here would say how the fight goes.</summary>
    [Test]
    public void NoFighter_IsSaidToSaveNoTime()
    {
        var alike = AtTheShipWreck(Runs.Set(Fighting, Hauler), Runs.Set(Fighting, Hauler));
        alike.Fill(2, Second);

        Assert.That(alike.Crew, Is.EqualTo(2), "fixture");
        Assert.That(alike.Bays.Select(b => b.Note), Is.All.Null);
    }

    /// <summary>
    /// The limit is when the craft calls its bots back, and one that is far out flies home after it. A number called the most would be broken by
    /// a trip, which the program here makes: it flies off from the drones and never turns home of itself.
    /// </summary>
    [Test]
    public void ATripToAFight_MayRunPastItsLimit_SoTheLimitIsNotCalledTheMost()
    {
        var stays = Fights.Fighter with
        {
            Id = new ProgramId("user:9"),
            Label = "Stays",
            Rules = new[]
            {
                Fights.Fighter.Rules.Single(r => r.Name == "Fight"),
                new ProgramRule("Fly", new RuleStep[]
                {
                    new SetTactics(Vessel.Catalog.Tactic(Maneuver.BreakDistance)!.Id),
                }),
            },
        };
        var crew = new[] { new CrewMember(Runs.Set(Fighting, Surveyor).With("tool", new FittingId("rail_gun_mk1")), stays, 1) };
        var works = Enumerable.Range(1, 3).Select(seed => Fights.Fly((ulong)seed, crew).WorkTicks).ToList();

        Assert.That(works.Max(), Is.GreaterThan(Fights.Site.Field!.WorkLimit));
    }

    [Test]
    public void AFight_IsNamedByItsRangeOfDrones_AndNoAmountOfScrap()
    {
        var composer = AtTheShipWreck(Runs.Set(Fighting, Hauler));
        var trip = composer.Estimate;
        var swarm = composer.Site.Field!.Swarm!;

        Assert.That(TripWords.Caption(trip), Is.EqualTo("RECALLED AFTER"));
        Assert.That(TripWords.Length(trip), Is.EqualTo("10:00"));
        Assert.That(TripWords.Work(trip), Is.EqualTo("RECALLED AT 10:00"));
        Assert.That(TripWords.Fast(trip, 5), Is.EqualTo("2:00 AT ×5"));
        Assert.That(
            TripWords.FightLine("1 BOT", trip, swarm, "SCRAP"),
            Is.EqualTo("1 BOT · DANGEROUS · 3 DRONES · RECALLED AFTER 10:00 · HAUL WHAT SCRAP IT CAN"));
        Assert.That(TripWords.FightDetail(swarm, "SCRAP", 10_200), Is.EqualTo("3 DRONES\nEXPIRES IN 2:50:00"));
        Assert.That(TripWords.FightDetail(swarm, "SCRAP", null), Is.EqualTo("3 DRONES\nHAULS SCRAP"));
    }

    [Test]
    public void AFieldAndATimedSite_AreWordedAsTheyWere()
    {
        var composer = Composer(DockA);
        Assert.That((TripWords.Caption(composer.Estimate), TripWords.Length(composer.Estimate), TripWords.Work(composer.Estimate)),
            Is.EqualTo(("TYPICAL TRIP", "3:56 TO 5:17", "WORK TYPICALLY 3:31")));
        Assert.That(TripWords.Fast(composer.Estimate, 5), Is.EqualTo("TYPICALLY 0:52 AT ×5"));

        composer.ChooseKind(MissionKind.Investigation);
        Assert.That((TripWords.Caption(composer.Estimate), TripWords.Length(composer.Estimate), TripWords.Work(composer.Estimate)),
            Is.EqualTo(("TRIP AT ×1", "4:10", "WORK 3:20")));
    }

    /// <summary>
    /// The kernel sends out a fighter whose weapon is broken, or that has no hold left (drone swarm spec, Decision 7), so a bay that said it
    /// stays aboard would be believed and wrong. One that cannot fly does stay.
    /// </summary>
    [Test]
    public void WhatKeepsAFighterAboard_IsWhatTheKernelAsks()
    {
        var whole = Runs.Set(Fighting, Hauler);
        string? NoteOf(BotBuild build) => AtTheShipWreck(build).Bays[0].Note;

        Assert.That(NoteOf(whole.WithBroken("tool")), Is.Null);
        Assert.That(NoteOf(whole.WithBroken("defense")), Is.Null);
        Assert.That(NoteOf(whole.WithBroken("thruster")), Is.EqualTo("BROKEN THRUSTER"));
        Assert.That(NoteOf(whole.With("thruster", null)), Is.EqualTo("NO THRUSTER"));
    }

    [Test]
    public void OnlyABotWithAWeapon_IsTakenToAFight()
    {
        var composer = AtTheShipWreck(Runs.MinerBuild, Runs.Set(Fighting, Hauler));

        Assert.That(composer.BotsFor(1).Select(b => b.Id), Is.EqualTo(new[] { Second }));
        Assert.That(composer.Command!.Bots, Is.EqualTo(new[] { Second }));
    }

    [Test]
    public void WithTheFirstKindLocked_TheScreenOpensOnTheFirstOpenOne_WithItsBaysFilled()
    {
        var shipped = Vessel.Catalog;
        var catalog = shipped with
        {
            Strata = shipped.Strata.Select(s => s with { Unlock = s.Id == Rift ? "lawyer_request" : null }).ToList(),
        };

        var composer = new LaunchComposer(catalog, VesselWith(Surveyor).Engine.Snapshot with { StoryLocks = true }, DockA);

        Assert.That(composer.KindLock(MissionKind.Mining), Is.Not.Null, "fixture");
        Assert.That(composer.Kind, Is.EqualTo(MissionKind.Investigation));
        Assert.That(composer.Site.Id, Is.EqualTo(DayBehind));
        Assert.That(composer.Bays[0].Bot, Is.EqualTo(First));
    }

    [Test]
    public void WithStoryLocks_AfterTheFlag_ANewComposerOpensInvestigation()
    {
        var vessel = CampaignVessel();
        var result = vessel.Engine.Execute(new RecordStoryFlag("lawyer_request"));
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        var composer = new LaunchComposer(Vessel.Catalog, vessel.Engine.Snapshot, DockA);

        Assert.That(composer.KindLock(MissionKind.Investigation), Is.Null);
        Assert.That(composer.SiteLock(DayBehind), Is.Null);
        Assert.That(composer.ChooseKind(MissionKind.Investigation), Is.True);
        Assert.That(composer.Site.Id, Is.EqualTo(DayBehind));
        Assert.That(composer.ChooseSite(DayBehind), Is.True);
    }

    [Test]
    public void InSandbox_NothingIsLocked_OnceTheShipWreckIsFound()
    {
        var vessel = VesselWith(Hauler);
        Scan(vessel);
        var composer = Composer(DockA, vessel);

        Assert.That(composer.Kinds.Select(composer.KindLock), Is.All.Null);
        Assert.That(Vessel.Catalog.Strata.Where(s => composer.SiteLock(s.Id) is not null).Select(s => s.Id.Value), Is.EqualTo(new[] { "lost_freighter" }), "the next scan's");
        Assert.That(composer.ChooseKind(MissionKind.Investigation), Is.True);
        Assert.That(composer.Site.Id, Is.EqualTo(DayBehind));
    }

    /// <summary>A place nobody has heard of: a row that said it has to be found would send a player to scan for what no scan finds yet.</summary>
    [Test]
    public void ASiteNoScanCanFindYet_IsNotListed_AndIsOnceItCan()
    {
        var vessel = VesselOf(Runs.Set(Fighting, Hauler));
        Scan(vessel);
        var composer = Composer(DockA, vessel);
        composer.ChooseKind(MissionKind.Combat);
        Assert.That(composer.Sites.Select(s => s.Id.Value), Is.EqualTo(new[] { "ship_wreck", "lost_freighter" }), "in Sandbox both may be found");

        composer.Refresh(vessel.Engine.Snapshot with { SitesToFind = new[] { ShipWreck } });
        Assert.That(composer.Sites.Select(s => s.Id), Is.EqualTo(new[] { ShipWreck }));
    }

    // A program per bay (mining bot programs spec, Decision 7).

    private static readonly ProgramId NearestRock = new("nearest_rock");

    /// <summary>Writes Spread Out for the miners on <paramref name="vessel"/> and answers its id.</summary>
    private static ProgramId WriteSpreadOut(Vessel vessel)
    {
        var result = vessel.Engine.Execute(new AddProgram(ProgramFor.OfPurpose(Runs.Mining), "Spread Out", Runs.SpreadOut.Rules));
        return ((CommandAccepted)result).Program!.Value;
    }

    /// <summary>A composer at the Rift with two miners aboard.</summary>
    private static LaunchComposer TwoAboard(Vessel vessel)
    {
        var composer = Composer(DockA, vessel);
        Assert.That(composer.Fill(2, Second), Is.True, "fixture: two aboard");
        return composer;
    }

    /// <summary>Another program for a bay's bot, sent as the view sends it.</summary>
    private static void Give(Vessel vessel, LaunchComposer composer, int bay, ProgramId program)
    {
        var result = vessel.Engine.Execute(composer.ChooseProgram(bay, program)!);
        Assert.That(result, Is.InstanceOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        composer.Refresh(vessel.Engine.Snapshot);
    }

    [Test]
    public void ABay_ShowsTheProgramItsBotKeeps()
    {
        var vessel = VesselWith(Hauler, Hauler);
        var composer = TwoAboard(vessel);

        Assert.That(composer.Bays.Select(b => b.Program), Is.EqualTo(new ProgramId?[] { NearestRock, NearestRock }));

        var spread = WriteSpreadOut(vessel);
        vessel.Engine.Execute(new SetNewBotProgram(Runs.Mining, spread));
        vessel.Engine.Execute(new SetBotProgram(Second, spread));
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays.Select(b => b.Program), Is.EqualTo(new ProgramId?[] { NearestRock, spread }),
            "its own, and not what a new bot would start on");
        Assert.That(composer.ProgramsFor(1).Select(p => p.Id), Is.EqualTo(new[] { NearestRock, spread }), "built-ins first");
    }

    [Test]
    public void TheDefault_InBothBays_EstimatesWork132()
    {
        var composer = TwoAboard(VesselWith(Hauler, Hauler));

        Assert.That(composer.Estimate.Work, Is.EqualTo(132));
        Assert.That(composer.Estimate.OneBotTotal, Is.EqualTo(261));
    }

    [Test]
    public void ChoosingSpreadOut_InBothBays_EstimatesWork115()
    {
        var vessel = VesselWith(Hauler, Hauler);
        var spread = WriteSpreadOut(vessel);
        var composer = TwoAboard(vessel);

        Give(vessel, composer, 1, spread);
        Assert.That(composer.Bays.Select(b => b.Program), Is.EqualTo(new ProgramId?[] { spread, NearestRock }), "one bot at a time");
        Give(vessel, composer, 2, spread);

        Assert.That(composer.Bays.Select(b => b.Program), Is.EqualTo(new ProgramId?[] { spread, spread }));
        Assert.That(composer.Estimate.Work, Is.EqualTo(115));
    }

    /// <summary>The program is the bot's and not the bay's, so it goes where the bot goes and stays when the screen closes.</summary>
    [Test]
    public void ChoosingAProgramInABay_IsASetBotProgram_ForThatBaysBot()
    {
        var vessel = VesselWith(Hauler, Hauler);
        var spread = WriteSpreadOut(vessel);
        var composer = Composer(DockA, vessel);
        composer.Fill(1, Second);

        Assert.That(composer.ChooseProgram(1, spread), Is.EqualTo(new SetBotProgram(Second, spread)));
        Give(vessel, composer, 1, spread);
        composer.Fill(1, null);
        composer.Fill(2, Second);

        Assert.That(composer.Bays[1].Program, Is.EqualTo(spread));
        Assert.That(vessel.Engine.Snapshot.Bots.Select(b => b.Program), Is.EqualTo(new ProgramId?[] { NearestRock, spread }));
    }

    [Test]
    public void AProgramForAnotherKind_AndAnEmptyBay_AreNoChange()
    {
        var composer = Composer(DockA, VesselWith(Hauler));

        Assert.That(composer.ChooseProgram(1, new ProgramId("basic")), Is.Null, "a factory's program");
        Assert.That(composer.ChooseProgram(2, NearestRock), Is.Null, "bay 2 is empty");
        Assert.That(composer.ChooseProgram(1, new ProgramId("user:99")), Is.Null, "no such program");
    }

    [Test]
    public void TheCommand_NamesTheBotsInTheBays_AndNoPrograms()
    {
        var vessel = VesselWith(Hauler, Hauler);
        var spread = WriteSpreadOut(vessel);
        var composer = TwoAboard(vessel);
        Give(vessel, composer, 2, spread);

        Assert.That(composer.Command, Is.EqualTo(new LaunchExpedition(DockA, Rift, new[] { First, Second }, new[] { 1, 2 })));
        Assert.That(vessel.Engine.Execute(composer.Command!), Is.InstanceOf<CommandAccepted>());
        Assert.That(vessel.Engine.Snapshot.Missions.Single().Crew.Select(p => p.Label), Is.EqualTo(new[] { "Nearest Rock", "Spread Out" }),
            "each flies what it keeps");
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
        Roster.Put(engine.State, catalog, Vessel.Hangar, Hauler, 2);
        var spread = ((CommandAccepted)engine.Execute(new AddProgram(ProgramFor.OfPurpose(Runs.Mining), "Spread Out", Runs.SpreadOut.Rules))).Program!.Value;
        engine.Advance(1);
        var composer = new LaunchComposer(catalog, engine.Snapshot, DockA);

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

        Assert.That(composer.Fill(2, Second), Is.True);
        flown = FlownAgain("another bay");
        engine.Execute(composer.ChooseProgram(2, spread)!);
        flown = FlownAgain("another program");
        Assert.That(composer.ChooseSite(elsewhere), Is.True);
        flown = FlownAgain("another site");

        engine.Execute(composer.ChooseProgram(1, spread)!);
        flown = Draw();
        var edited = engine.Execute(new ChangeProgram(spread, new[] { Runs.SpreadOut.Rules[1] }));
        Assert.That(edited, Is.InstanceOf<CommandAccepted>(), (edited as CommandRefused)?.Reason);
        flown = FlownAgain("the same program, another text");

        // The estimate is of the bots aboard as they are fitted, so a refit is another crew and never the range kept for the last one.
        var refitted = engine.State.Bots.Find(composer.Bays[0].Bot!.Value)!;
        refitted.Build = refitted.Build.With("thruster", new FittingId("compact_thruster"));
        engine.Advance(1);
        Assert.That(FlownAgain("the same bot, another build"), Is.Not.EqualTo(flown));
    }

    [Test]
    public void AnEvidenceBay_HasNoProgram_AndNoChoice()
    {
        var vessel = VesselWith(Surveyor);
        var composer = Composer(DockA, vessel);
        composer.ChooseKind(MissionKind.Investigation);

        Assert.That(composer.Bays[0].Bot, Is.EqualTo(First));
        Assert.That(composer.Bays[0].Program, Is.Null);
        Assert.That(composer.ProgramsFor(1), Is.Empty);
        Assert.That(composer.ChooseProgram(1, NearestRock), Is.Null);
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
        var vessel = VesselWith(Hauler, Hauler);
        var composer = Composer(DockA, vessel);
        if (bots == 2)
            composer.Fill(2, Second);
        if (spread)
        {
            var id = WriteSpreadOut(vessel);
            composer.Refresh(vessel.Engine.Snapshot);
            for (var bay = 1; bay <= bots; bay++)
                Give(vessel, composer, bay, id);
        }

        var program = spread ? Runs.SpreadOut : Runs.NearestRock;
        Assert.That(composer.Estimate.Typical, Is.EqualTo(TripSamples.Fly(
            composer.Site, composer.Dock, Enumerable.Repeat(new CrewMember(Runs.MinerBuild, program), bots).ToList(), Vessel.Catalog)));
        Assert.That(vessel.Engine.Execute(composer.Command!), Is.InstanceOf<CommandAccepted>());
        RunHome(vessel);

        var mission = vessel.Engine.Snapshot.Missions.Single();
        Assert.That(mission.FieldSeed, Is.GreaterThan((ulong)TripSamples.Count), "no sample is the field flown");
        Assert.That(mission.Run, Is.EqualTo(Runs.Of(bots, spread, mission.FieldSeed!.Value)));
    }

    [Test]
    public void TheEstimate_OfATimedSite_EqualsTheTripFlown()
    {
        var vessel = VesselWith(Surveyor);
        var composer = Composer(DockA, vessel);
        composer.ChooseKind(MissionKind.Investigation);
        var launchedAt = vessel.Engine.State.Clock.Tick;

        Assert.That(vessel.Engine.Execute(composer.Command!), Is.InstanceOf<CommandAccepted>());
        RunHome(vessel);

        Assert.That(vessel.Engine.State.Clock.Tick - launchedAt, Is.EqualTo(composer.Estimate.Total));
    }

    /// <summary>
    /// The screen draws any setup it is handed (trip simulation spec, Decision 7), so what it says about launching is the
    /// launch's to give it: these are the words the screen held itself, and a launch must read as it did.
    /// </summary>
    [Test]
    public void ALaunchsWords_AreTheScreensOwn()
    {
        ILaunchSetup setup = Composer(DockA);
        var words = setup.Words;

        Assert.That(words.Confirm, Is.EqualTo("CONFIRM LAUNCH"));
        Assert.That(words.Consequence(1), Is.EqualTo("On confirm the bot leaves the hangar and the craft lifts off from Pad 1."));
        Assert.That(words.Consequence(2), Is.EqualTo("On confirm the bots leave the hangar and the craft lifts off from Pad 1."));
        Assert.That(words.AddABot, Is.EqualTo("ADD A BOT"));
        Assert.That(words.NoneToAdd, Is.EqualTo(LaunchComposer.AssembleOne));
        Assert.That(words.NoBotFree, Is.EqualTo("NO BOT FREE"));
        Assert.That(words.Headline, Is.EqualTo("Send the craft to the Shallow Rift"));
        Assert.That(words.Stock, Is.EqualTo("IN HANGAR"));
        Assert.That(words.NoStock, Is.EqualTo("NO BOT IN THE HANGAR"));
        Assert.That(words.NothingAboard, Is.EqualTo("NO BOT ABOARD · FILL BAY 1 TO LAUNCH"));
        Assert.That(Composer(DockB).Words.Consequence(1), Does.EndWith("from Pad 2."));
    }

    [Test]
    public void ChoosingAProgram_AnswersTheCommandThatGivesIt()
    {
        var vessel = VesselWith(Hauler, Hauler);
        var spread = WriteSpreadOut(vessel);
        var composer = TwoAboard(vessel);
        ILaunchSetup setup = composer;

        Assert.That(setup.ChooseProgram(1, spread), Is.EqualTo(new SetBotProgram(First, spread)));
        Assert.That(setup.ChooseProgram(2, spread), Is.EqualTo(new SetBotProgram(Second, spread)));
        Assert.That(setup.ChooseProgram(1, new ProgramId("user:99")), Is.Null, "no such program");
        Assert.That(composer.Bays.Select(b => b.Program), Is.EqualTo(new ProgramId?[] { NearestRock, NearestRock }),
            "the command is the view's to send: asking for it changes nothing");
    }

    [Test]
    public void ALaunch_IsReady_WhenItHasACommand()
    {
        var composer = Composer(DockA, VesselWith(Hauler));
        ILaunchSetup setup = composer;

        Assert.That(composer.Command, Is.Not.Null, "fixture: the bay is filled");
        Assert.That(setup.Ready, Is.True);

        composer.Fill(1, null);

        Assert.That(composer.Command, Is.Null);
        Assert.That(setup.Ready, Is.False);
    }

    /// <summary>A launch's bots are all in its hangar, so a row has no place to say.</summary>
    [Test]
    public void ALaunchsBots_SayNoPlace()
    {
        ILaunchSetup setup = Composer(DockA, VesselWith(Hauler, Hauler, Surveyor));

        Assert.That(setup.Stock, Has.Count.EqualTo(3), "fixture");
        Assert.That(setup.BotsFor(2), Is.Not.Empty, "fixture");
        Assert.That(setup.Stock.Concat(setup.BotsFor(1)).Concat(setup.BotsFor(2)).Select(b => b.Where), Is.All.Null);
    }
}
