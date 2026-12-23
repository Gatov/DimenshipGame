using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Core.Tests.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Presentation;

/// <summary>
/// The table of what a room's wait means (issue #104). It is asked for every member of <see cref="RoomWait"/>, so a
/// wait added without a row fails here by name and not in play, on the first tick a room reports it.
/// </summary>
public class RoomWaitTableTests
{
    [Test]
    public void EveryWait_HasARow([Values] RoomWait wait)
    {
        Assert.That(() => RoomWaitTable.Of(wait), Throws.Nothing);
        Assert.That(RoomWaitTable.Of(wait).Words, Is.Not.Empty);
    }

    /// <summary>A row may only name a subject the wait alone can point at; the sentence of any other is worded with it.</summary>
    [Test]
    public void EveryWait_CanBeRead_OffASnapshot([Values] RoomWait wait)
    {
        var snapshot = Shipped.Engine().Snapshot;
        var waiting = WaitTextTests.WithRooms(snapshot,
            (DefaultVessel.FactoryA, new RoomState(new ProgramId("basic"), wait, null, false, null)));

        Assert.That(WaitText.Reading(waiting, Shipped.Catalog, DefaultVessel.FactoryA).Text, Is.Not.Empty);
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
