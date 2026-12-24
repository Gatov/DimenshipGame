using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.Tests.Content;
using Dimenship.Core.Tests.Presentation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// The table of what a room's wait means (issue #104). It is asked for every member of <see cref="RoomWait"/>, so a
/// wait added without a row fails here by name and not in play, on the first tick a room reports it.
/// </summary>
public class RoomWaitTableTests
{
    /// <summary>
    /// Read off a snapshot, so it holds the row's subject too: a row may only name one the wait alone can point at.
    /// </summary>
    [Test]
    public void EveryWait_HasARow([Values] RoomWait wait)
    {
        var snapshot = WaitTextTests.WithRooms(Shipped.Engine().Snapshot, (DefaultVessel.FactoryA, WaitTextTests.Room(wait)));

        Assert.That(WaitText.Reading(snapshot, Shipped.Catalog, DefaultVessel.FactoryA).Text, Is.Not.Empty);
    }

    /// <summary>
    /// The last two are the trap: only the player can end them, and such a room may still make what its own lines ask
    /// for (<c>RoomTests.ARoomThatTakesNoOrderedWork_IsStillHelp_ForWhatItsOwnLinesMake</c>).
    /// </summary>
    [TestCase(RoomWait.RecipeLocked, true)]
    [TestCase(RoomWait.NoLoadRule, true)]
    [TestCase(RoomWait.SourceNotNamed, true)]
    [TestCase(RoomWait.NoOrderedWorkRule, false)]
    [TestCase(RoomWait.OrdersHeld, false)]
    public void AWaitStopsHelp_OnlyWhereTheRoomMakesNothingUntilThePlayerActs(RoomWait wait, bool stops) =>
        Assert.That(RoomWaitTable.Of(wait).StopsHelp, Is.EqualTo(stops));
}
