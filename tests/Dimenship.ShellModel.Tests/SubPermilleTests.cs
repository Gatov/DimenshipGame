using Dimenship.Core.Content;
using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The featured feed draws a trip every frame, and a permille of the Rift's work is about 45 ms at the demo's ×5: a pose read
/// only to the permille stood still for a frame in every few. These hold the finer reading to the moment's.
/// </summary>
public class SubPermilleTests
{
    private static readonly MissionTimeline Walk = new(
        Bot: new[]
        {
            new TimelineEvent(TimelineEventKind.Hold, "a", "a", 0, 100),
            new TimelineEvent(TimelineEventKind.Move, "a", "b", 100, 140),
            new TimelineEvent(TimelineEventKind.Hold, "b", "b", 140, 1000),
        },
        Patrol: new[] { new TimelineEvent(TimelineEventKind.Move, "p", "q", 0, 1000) });

    [Test]
    public void ABotBetweenTwoPermilles_StandsBetweenThem()
    {
        var at = Walk.LaneAt(0, 110)!.Value.Where.Permille;
        var next = Walk.LaneAt(0, 111)!.Value.Where.Permille;
        var between = Walk.LaneAt(0, 110, 500)!.Value.Where.Permille;

        Assert.That(next - at, Is.EqualTo(25), "a forty-permille move moves 25 of its thousand each permille");
        Assert.That(between, Is.EqualTo(at + 12));
    }

    [Test]
    public void NoSubPermille_IsThePermilleItself()
    {
        Assert.That(Walk.LaneAt(0, 120, 0)!.Value, Is.EqualTo(Walk.LaneAt(0, 120)!.Value));
        Assert.That(Walk.PatrolAt(333, 0), Is.EqualTo(Walk.PatrolAt(333)));
    }

    [Test]
    public void TheSubPermille_NeverCarriesTheMomentIntoTheNextEvent()
    {
        // 139 and nine hundred and ninety-nine thousandths is still the move, a hair short of its end.
        var (where, doing, _) = Walk.LaneAt(0, 139, 999)!.Value;

        Assert.That(doing, Is.EqualTo(TimelineEventKind.Move));
        Assert.That(where.Permille, Is.LessThan(1000));
    }

    [Test]
    public void ThePatrol_GlidesBetweenPermilles_Too()
    {
        Assert.That(Walk.PatrolAt(500, 0)!.Permille, Is.EqualTo(500));
        Assert.That(Walk.PatrolAt(500, 999)!.Permille, Is.EqualTo(500), "a thousand-permille walk moves one of its thousand each permille");
        Assert.That(Walk.PatrolAt(501, 0)!.Permille, Is.EqualTo(501));
    }

    [Test]
    public void TheClock_ReadsTheSubPermille_ThePermilleWasRoundedFrom()
    {
        var vessel = new Vessel();
        vessel.LaunchToTheDayBehind();
        var site = Vessel.Catalog.Strata.Single(s => s.Id.Value == "native_day_behind");

        for (var i = 0; i < 1_000 && vessel.Engine.Snapshot.Missions.Single().Phase != MissionPhase.Working; i++)
            vessel.Engine.Advance(1);

        var mission = vessel.Engine.Snapshot.Missions.Single();
        Assert.That(mission.Phase, Is.EqualTo(MissionPhase.Working));
        vessel.Engine.Advance(3);
        mission = vessel.Engine.Snapshot.Missions.Single();
        var tick = vessel.Engine.Snapshot.Tick;

        var length = mission.Work!.WorkTicks;
        var milliTicks = TripClock.PhaseMilliTicks(mission, site, tick, 400)!.Value;
        var moment = TripClock.Of(mission, site, tick, 400)!;

        Assert.That(moment.PhasePermille * 1000L + TripClock.PhaseSubPermille(mission, site, tick, 400),
            Is.EqualTo(milliTicks * 1000 / length));
    }
}
