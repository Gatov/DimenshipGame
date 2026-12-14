using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

public class StoryLockTests
{
    private static StratumDefinition Site(string? unlock) => new(
        new StratumId("archive"), "Archive", MissionKind.Investigation,
        Requires: Array.Empty<ItemAmount>(), Yields: Array.Empty<ItemAmount>(),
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
}
