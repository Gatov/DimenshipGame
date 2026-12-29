using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

public class StoryLockTests
{
    private static StratumDefinition Site(string? unlock) => new(
        new StratumId("archive"), "Archive", MissionKind.Investigation,
        Purpose: null, Yields: Array.Empty<ItemAmount>(),
        TransitTicks: 20, WorkTicks: 200, EnergyCost: 0, HazardPermille: 0, BotLimit: 1)
    {
        Unlock = unlock,
    };

    [Test]
    public void WithNoLocks_ASiteIsOpen_WhateverTheFlags()
    {
        var site = Site("lawyer_request");

        Assert.That(StoryLock.ClosedBy(site, false, Array.Empty<string>()), Is.Null);
        Assert.That(StoryLock.IsOpen(site, false, Array.Empty<string>()), Is.True);
    }

    [Test]
    public void WithLocks_ASiteWithNoUnlock_IsOpen()
    {
        Assert.That(StoryLock.ClosedBy(Site(null), true, Array.Empty<string>()), Is.Null);
        Assert.That(StoryLock.IsOpen(Site(null), true, Array.Empty<string>()), Is.True);
    }

    [Test]
    public void WithLocks_ASiteWhoseFlagIsNotHeld_NamesTheFlag()
    {
        var flags = new[] { "something_else" };

        Assert.That(StoryLock.ClosedBy(Site("lawyer_request"), true, flags), Is.EqualTo("lawyer_request"));
        Assert.That(StoryLock.IsOpen(Site("lawyer_request"), true, flags), Is.False);
    }

    [Test]
    public void WithLocks_ASiteWhoseFlagIsHeld_IsOpen()
    {
        var flags = new[] { "lawyer_request" };

        Assert.That(StoryLock.ClosedBy(Site("lawyer_request"), true, flags), Is.Null);
        Assert.That(StoryLock.IsOpen(Site("lawyer_request"), true, flags), Is.True);
    }

    private static readonly PurposeId Work = new("combat");

    /// <summary>The shipped catalog, whose fight waits for one flag and whose mining for none.</summary>
    private static string? Closed(FittingId fitting, params string[] flags) =>
        StoryLock.ClosedBy(Shipped.Catalog.Fitting(fitting)!, Shipped.Catalog, true, flags);

    [Test]
    public void AToolIsClosedWithItsPurpose_AndArmourByAFlagOfItsOwn()
    {
        Assert.That(Shipped.Catalog.Fitting(new FittingId("rail_gun_mk1"))!.Unlock, Is.Null);
        Assert.That(Closed(new FittingId("rail_gun_mk1")), Is.EqualTo("ship_wreck"));
        Assert.That(Closed(new FittingId("armour_plate_mk1")), Is.EqualTo("ship_wreck"));
        Assert.That(Closed(new FittingId("rail_gun_mk1"), "ship_wreck"), Is.Null);
        Assert.That(Closed(new FittingId("armour_plate_mk1"), "ship_wreck"), Is.Null);
        Assert.That(Closed(new FittingId("mining_laser_mk1")), Is.Null);
        Assert.That(Closed(new FittingId("high_res_evidence_camera")), Is.Null, "its site waits and it does not");
    }

    [Test]
    public void AProgramIsClosedWithItsPurpose_AndAFacilitysNever()
    {
        Assert.That(StoryLock.ClosedBy(ProgramFor.OfPurpose(Work), Shipped.Catalog, true, Array.Empty<string>()), Is.EqualTo("ship_wreck"));
        Assert.That(StoryLock.ClosedBy(FacilityType.Factory, Shipped.Catalog, true, Array.Empty<string>()), Is.Null);
    }

    [Test]
    public void NothingIsClosed_WithoutStoryLocks()
    {
        var set = Shipped.Catalog.Purpose(Work)!.BasicSet(DefaultVessel.Hauler)!;

        Assert.That(StoryLock.FirstClosed(set, Shipped.Catalog, false, Array.Empty<string>()), Is.Null);
        Assert.That(StoryLock.FirstClosed(set, Shipped.Catalog, true, Array.Empty<string>())?.Id.Value, Is.EqualTo("pulse_gun_mk1"));
        Assert.That(StoryLock.ClosedBy(Shipped.Catalog.Purpose(Work)!, false, Array.Empty<string>()), Is.Null);
    }
}
