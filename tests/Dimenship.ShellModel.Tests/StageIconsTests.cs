using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The icon of a room's wait (issue #104). A wait with no row is drawn as a room at rest, since a throw would take a
/// screen down mid-render, so nothing in play would say one was forgotten: this does.
/// </summary>
public class StageIconsTests
{
    [Test]
    public void EveryWait_HasAnIconOfItsOwn([Values] RoomWait wait) =>
        Assert.That(StageIcons.HasRow(wait), Is.True, $"{wait} would be drawn as a room at rest");

    [Test]
    public void AWaitWithNoRow_IsDrawnAtRest_AndThrowsNothing()
    {
        var unknown = (RoomWait)999;

        Assert.That(StageIcons.HasRow(unknown), Is.False);
        Assert.That(StageIcons.For(unknown), Is.EqualTo(new StageIcon("status", "idle")));
        Assert.That(StageIcons.ShortWord(unknown), Is.Null);
    }

    /// <summary>Both are throttled, and only the wait says which, so neither may be drawn as the other.</summary>
    [Test]
    public void AWaitForMicroCores_HasTheComputersIcon_AndNotPowers()
    {
        Assert.That(StageIcons.For(RoomWait.NoCores), Is.EqualTo(new StageIcon("facility", "computing")));
        Assert.That(StageIcons.ShortWord(RoomWait.NoCores), Is.EqualTo("MICRO-CORES"));
        Assert.That(StageIcons.For(RoomWait.NoPower), Is.EqualTo(new StageIcon("status", "energy")));
    }

    [TestCase(RoomWait.RecipeLocked)]
    [TestCase(RoomWait.NoLoadRule)]
    [TestCase(RoomWait.SourceNotNamed)]
    [TestCase(RoomWait.NoOrderedWorkRule)]
    public void AWaitOnlyAProgramCanEnd_IsNeverDrawnAtRest(RoomWait wait) =>
        Assert.That(StageIcons.For(wait), Is.EqualTo(new StageIcon("status", "blocked")));
}
