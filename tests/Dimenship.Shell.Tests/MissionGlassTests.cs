using NUnit.Framework;

namespace Dimenship.Shell.Tests;

/// <summary>The one glass every mission is shown on, and how what it holds gives way to it.</summary>
[TestFixture]
public class MissionGlassTests
{
    [Test]
    public void TheGlass_IsOneSize_WhereverThereIsRoomForIt()
    {
        Assert.That(MissionGlass.Size(1544, 934), Is.EqualTo((1280f, 800f)));
        Assert.That(MissionGlass.Size(3000, 2000), Is.EqualTo((1280f, 800f)));
    }

    [Test]
    public void ANarrowRoom_NarrowsTheGlass_AndKeepsItsShape() =>
        Assert.That(MissionGlass.Size(960, 934), Is.EqualTo((960f, 600f)));

    [Test]
    public void AShortRoom_ShortensTheGlass_AndKeepsItsWidth() =>
        Assert.That(MissionGlass.Size(1544, 700), Is.EqualTo((1280f, 700f)));

    [Test]
    public void AList_StandsInFull_WhileTheGlassHasRoomForIt() =>
        Assert.That(MissionGlass.ListHeight(glass: 800, rest: 600, full: 169, least: 103), Is.EqualTo(169));

    [Test]
    public void AList_GivesUpWhatTheRestNeeds_BeforeTheGlassGrows() =>
        Assert.That(MissionGlass.ListHeight(glass: 800, rest: 650, full: 169, least: 103), Is.EqualTo(150));

    [Test]
    public void AList_GivesUpNoMoreThanItsLeast() =>
        Assert.That(MissionGlass.ListHeight(glass: 800, rest: 790, full: 169, least: 103), Is.EqualTo(103));

    [Test]
    public void AShortList_IsNotStretchedToItsLeast() =>
        Assert.That(MissionGlass.ListHeight(glass: 800, rest: 790, full: 66, least: 103), Is.EqualTo(66));
}
