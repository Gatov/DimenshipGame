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

    [TestCase(RoomWait.RecipeLocked)]
    [TestCase(RoomWait.NoLoadRule)]
    [TestCase(RoomWait.SourceNotNamed)]
    [TestCase(RoomWait.NoOrderedWorkRule)]
    public void AWaitOnlyAProgramCanEnd_IsNeverDrawnAtRest(RoomWait wait) =>
        Assert.That(StageIcons.For(wait), Is.EqualTo(new StageIcon("status", "blocked")));
}
