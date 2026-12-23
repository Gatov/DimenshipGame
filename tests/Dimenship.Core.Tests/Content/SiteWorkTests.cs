using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// A site's work as the kernel derives it: a timed site's authored ticks, or a rock field's run, worked out from the
/// trip's seed and the crew's programs (seeded rock field spec). Nothing here is saved; it is a function of the site, the
/// pad and, for a field, the seed and the programs the mission keeps.
/// </summary>
public class SiteWorkTests
{
    private static readonly ItemId MatterMix = new("matter_mix");

    private static readonly ContentCatalog Field = FieldVessel.Builder().Catalog();

    private static StratumDefinition Rift => Field.Stratum(FieldVessel.Rift)!;

    private static StratumDefinition Archive() => new(
        new StratumId("archive"), "Archive", MissionKind.Investigation,
        Array.Empty<ItemAmount>(), new[] { new ItemAmount(MatterMix, 500) },
        TransitTicks: 20, WorkTicks: 200, EnergyCost: 0, HazardPermille: 0, BotLimit: 1);

    [Test]
    public void ATimedSite_KeepsItsWorkTicks_ForAnyCrew_AndLandsItsYields()
    {
        Assert.That(SiteWork.Of(Archive(), null, 1), Is.EqualTo(new SiteWork(200, null, 0)));
        Assert.That(SiteWork.Of(Archive(), null, 2).WorkTicks, Is.EqualTo(200));
        Assert.That(SiteWork.MostYields(Archive(), Dock(1)), Is.EqualTo(Archive().Yields));
    }

    [Test]
    public void AFieldSite_IsItsRun()
    {
        var run = FieldRun.Of(Rift, Dock(2),
            new[] { new CrewMember(FieldVessel.Miner, Field.Program(new ProgramId("nearest_rock"))!) }, Field, seed: 7);

        Assert.That(SiteWork.Of(Rift, run, 1), Is.EqualTo(new SiteWork(211, MatterMix, 8_000_000)));
    }

    [Test]
    public void AFieldSite_HoldsRoomForTheMostItCanLand()
    {
        Assert.That(SiteWork.MostYields(Rift, Dock(2)), Is.EqualTo(new[] { new ItemAmount(MatterMix, 8_000_000) }));
        Assert.That(SiteWork.MostYields(Rift, null), Is.EqualTo(new[] { new ItemAmount(MatterMix, 16_000_000) }));
    }

    private static FacilityArchetype Dock(int? bays) => new(
        new FacilityArchetypeId("dock"), "Dock", FacilityType.MissionDock, 0, 0, 0, 0, false, null, "A dock.",
        CraftHold: 8_000_000, CraftBays: bays);

    [Test]
    public void MostBots_IsTheLeastOfTheSitesLimitAndTheCraftsBays()
    {
        Assert.That(SiteWork.MostBots(Rift, Dock(4)), Is.EqualTo(2), "the site's botLimit is the lower");
        Assert.That(SiteWork.MostBots(Rift, Dock(2)), Is.EqualTo(2));
        Assert.That(SiteWork.MostBots(Rift, Dock(1)), Is.EqualTo(1), "the craft's one bay is the lower");
    }

    [Test]
    public void MostBots_IsOneForADockThatNeverAuthoredBays()
    {
        Assert.That(SiteWork.MostBots(Rift, Dock(null)), Is.EqualTo(1));
    }

    [Test]
    public void MostBots_IsOneAtASiteThatRequiresNoBot_WhateverTheBays()
    {
        var site = Archive() with { BotLimit = 3 };

        Assert.That(SiteWork.MostBots(site, Dock(4)), Is.EqualTo(1), "a second bay would carry nothing");
    }
}
