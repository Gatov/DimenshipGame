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
    private static readonly StratumId Archive = new("native_archive");
    private static readonly ItemId ExtractionBot = new("extraction_bot");
    private static readonly ItemId EvidenceBot = new("evidence_bot");

    private static LaunchComposer Composer(ExecutorId pad) => new(Vessel.Catalog, Vessel.Scenario, pad);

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
    public void ChoosingInvestigation_ChoosesTheArchive()
    {
        var composer = Composer(DockA);

        composer.ChooseKind(MissionKind.Investigation);

        Assert.That(composer.Kind, Is.EqualTo(MissionKind.Investigation));
        Assert.That(composer.Site.Id, Is.EqualTo(Archive));
        Assert.That(composer.Sites.Select(s => s.Id), Is.EqualTo(new[] { Archive }));
    }

    [Test]
    public void TwoBaysAreDrawn_AndTheSecondIsClosed_OneBotPerTrip_AtEverySite()
    {
        var vessel = VesselWith(ExtractionBot, EvidenceBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);

        foreach (var kind in composer.Kinds)
        {
            composer.ChooseKind(kind);

            Assert.That(composer.Bays.Count, Is.EqualTo(LaunchComposer.DrawnBays).And.EqualTo(2), kind.ToString());
            Assert.That(composer.Bays[0].Open, Is.True, kind.ToString());
            Assert.That(composer.Bays[1].Open, Is.False, kind.ToString());
            Assert.That(composer.Bays[1].Note, Is.EqualTo("CLOSED · ONE BOT PER TRIP"), kind.ToString());
            Assert.That(composer.Bays.Select(b => b.Number), Is.EqualTo(new[] { 1, 2 }), kind.ToString());
        }
    }

    [Test]
    public void WithAFreeBotInTheHangar_TheFirstBayIsFilled_AndTheCommandIsTheLaunch()
    {
        var vessel = VesselWith(ExtractionBot);
        var composer = Composer(DockA);

        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Bays[0].Bot, Is.EqualTo(ExtractionBot));
        Assert.That(composer.Bays[0].Note, Is.Null);
        Assert.That(composer.Command, Is.EqualTo(new LaunchExpedition(DockA, Rift)));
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

        Assert.That(composer.Fill(null), Is.True);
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
        composer.Fill(null);

        vessel.PutInHangar(ExtractionBot);
        vessel.Engine.Advance(1);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Stock[0].Free, Is.EqualTo(2));
        Assert.That(composer.Bays[0].Bot, Is.Null);
        Assert.That(composer.Command, Is.Null);

        Assert.That(composer.Fill(ExtractionBot), Is.True);
        Assert.That(composer.Command, Is.EqualTo(new LaunchExpedition(DockA, Rift)));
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
        Assert.That(composer.Command, Is.EqualTo(new LaunchExpedition(DockA, Rift)));
    }

    [Test]
    public void ABotTheSiteDoesNotTake_CannotFillTheBay()
    {
        var vessel = VesselWith(ExtractionBot, EvidenceBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);
        var bays = composer.Bays;
        var command = composer.Command;

        Assert.That(composer.Fill(EvidenceBot), Is.False);

        Assert.That(composer.Bays, Is.EqualTo(bays));
        Assert.That(composer.Command, Is.EqualTo(command));
    }

    [Test]
    public void ABotTheHangarHasNoneOf_CannotFillTheBay()
    {
        var vessel = VesselWith(EvidenceBot);
        var composer = Composer(DockA);
        composer.Refresh(vessel.Engine.Snapshot);

        Assert.That(composer.Fill(ExtractionBot), Is.False);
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
    public void TheEstimate_IsTheTripTheKernelWillFly()
    {
        var composer = Composer(DockA);
        var craftHold = Vessel.Catalog.Facility(Vessel.Scenario.Facilities.Single(f => f.Id == DockA).Archetype)!.CraftHold;

        Assert.That(composer.Estimate, Is.EqualTo(new TripEstimate(10, 20, 160, 20, 4)));
        Assert.That(composer.Estimate.Total, Is.EqualTo(210));
        Assert.That(composer.Estimate.Total, Is.EqualTo(TripClock.TripLength(composer.Site, SiteWork.Of(composer.Site, craftHold))));

        composer.ChooseKind(MissionKind.Investigation);

        Assert.That(composer.Estimate, Is.EqualTo(new TripEstimate(10, 20, 200, 20, 1)));
        Assert.That(composer.Estimate.Total, Is.EqualTo(250));
        Assert.That(composer.Estimate.Total, Is.EqualTo(TripClock.TripLength(composer.Site, SiteWork.Of(composer.Site, craftHold))));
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
    public void NotFor_NamesTheKindTheBotIsNotFor()
    {
        Assert.That(LaunchComposer.NotFor(MissionKind.Mining), Is.EqualTo("NOT FOR MINING"));
        Assert.That(LaunchComposer.NotFor(MissionKind.Investigation), Is.EqualTo("NOT FOR INVESTIGATION"));
    }
}
