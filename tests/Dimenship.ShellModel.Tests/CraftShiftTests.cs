using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>Rift mining animation spec, Decision 7: the craft shifts in and shifts out.</summary>
public class CraftShiftTests
{
    /// <summary>The Rift's transit, 20 ticks.</summary>
    private const int Transit = 20;

    private const int AtOne = 1000, AtFive = 200, AtThirty = 33;

    private static CraftShift Paced(MissionPhase phase, long milliTicks, int msPerTick) =>
        CraftShift.At(new TripMoment(phase, (int)(milliTicks / Transit), 0, 1000), Transit, milliTicks, msPerTick);

    [TestCase(AtOne)]
    [TestCase(AtFive)]
    public void AShiftIn_TakesShiftMsOfRealTime_AtTheEndOfTheTransit(int msPerTick)
    {
        var transitMs = Transit * msPerTick;
        var shifting = 0;

        for (var ms = 0; ms < transitMs; ms++)
        {
            var shift = Paced(MissionPhase.Outbound, ms * 1000L / msPerTick, msPerTick);
            if (shift.Presence == CraftPresence.ShiftingIn)
            {
                shifting++;
            }
            else
            {
                Assert.That(shift.Presence, Is.EqualTo(CraftPresence.Awaited), $"{ms} ms");
            }
        }

        Assert.That(shifting, Is.InRange(CraftShift.ShiftMs - msPerTick, CraftShift.ShiftMs + 1));
    }

    [TestCase(AtOne)]
    [TestCase(AtFive)]
    public void AShiftOut_TakesShiftMsOfRealTime_AtTheStartOfTheTransit_ThenTheStationFades(int msPerTick)
    {
        var transitMs = Transit * msPerTick;
        var shifting = 0;
        var fade = -1;

        for (var ms = 0; ms < transitMs; ms++)
        {
            var shift = Paced(MissionPhase.Inbound, ms * 1000L / msPerTick, msPerTick);
            if (shift.Presence == CraftPresence.ShiftingOut)
            {
                Assert.That(fade, Is.EqualTo(-1), "a shift out after the station began to fade");
                shifting++;
            }
            else
            {
                Assert.That(shift.Presence, Is.EqualTo(CraftPresence.Departed), $"{ms} ms");
                Assert.That(shift.Permille, Is.GreaterThanOrEqualTo(fade));
                fade = shift.Permille;
            }
        }

        Assert.That(shifting, Is.InRange(CraftShift.ShiftMs - msPerTick, CraftShift.ShiftMs + 1));
    }

    [TestCase(MissionPhase.Outbound)]
    [TestCase(MissionPhase.Inbound)]
    public void AShift_NeverGoesBack_AsTheTransitGoesOn(MissionPhase phase)
    {
        foreach (var msPerTick in new[] { 0, AtOne, AtFive, AtThirty })
        {
            var previous = (Presence: -1, Permille: -1);
            for (var milliTicks = 0L; milliTicks < Transit * 1000; milliTicks += 10)
            {
                var shift = Paced(phase, milliTicks, msPerTick);
                var now = ((int)shift.Presence, shift.Permille);
                Assert.That(now.Item1 > previous.Presence || (now.Item1 == previous.Presence && now.Item2 >= previous.Permille), Is.True,
                    $"{milliTicks} milli-ticks at {msPerTick} ms a tick");
                previous = now;
            }
        }
    }

    [TestCase(0)]
    [TestCase(AtThirty)]
    public void WithNoRealTime_OrATransitTooShortToHoldAShift_ItTakesThreeHundredPermille(int msPerTick)
    {
        Assert.That(Paced(MissionPhase.Outbound, 13_900, msPerTick).Presence, Is.EqualTo(CraftPresence.Awaited));
        Assert.That(Paced(MissionPhase.Outbound, 14_000, msPerTick), Is.EqualTo(new CraftShift(CraftPresence.ShiftingIn, 0)));
        Assert.That(Paced(MissionPhase.Outbound, 17_000, msPerTick), Is.EqualTo(new CraftShift(CraftPresence.ShiftingIn, 500)));
        Assert.That(Paced(MissionPhase.Inbound, 3_000, msPerTick), Is.EqualTo(new CraftShift(CraftPresence.ShiftingOut, 500)));
        Assert.That(Paced(MissionPhase.Inbound, 6_000, msPerTick), Is.EqualTo(new CraftShift(CraftPresence.Departed, 0)));
    }

    [Test]
    public void AtTheDemosSpeed_TheFallbackIsTheSameShiftMs()
    {
        // ×5 is 200 ms a tick: a 20-tick transit is 4 s, and 300 permille of it is the 1.2 s a campaign takes.
        Assert.That(Transit * AtFive * CraftShift.FallbackPermille / 1000, Is.EqualTo(CraftShift.ShiftMs));
    }

    [TestCase(0)]
    [TestCase(AtOne)]
    public void TheCraft_IsPresent_ThroughAllOfTheWork(int msPerTick)
    {
        for (var p = 0; p <= 1000; p += 10)
        {
            var shift = CraftShift.At(new TripMoment(MissionPhase.Working, p, 0, 1000), Transit, p * 160L, msPerTick);
            Assert.That(shift, Is.EqualTo(new CraftShift(CraftPresence.Present, 0)), $"p={p}");
            Assert.That(shift.Shown, Is.True);
        }
    }

    [TestCase(MissionPhase.Preparing)]
    [TestCase(MissionPhase.Unloading)]
    [TestCase(MissionPhase.Delivered)]
    public void BeforeTheLaunchAndAfterTheLanding_TheStationIsDark(MissionPhase phase)
    {
        var shift = CraftShift.Of(new TripMoment(phase, 500, 500, 1000));

        Assert.That(shift.Presence, Is.EqualTo(CraftPresence.Absent));
        Assert.That(shift.Shown, Is.False);
        Assert.That(shift.StationAwake, Is.False);
    }
}
