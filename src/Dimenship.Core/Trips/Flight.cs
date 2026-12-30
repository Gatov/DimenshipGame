using Dimenship.Core.Content;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Trips;

/// <summary>What a bot in flight is doing, in the order it does them.</summary>
public enum FlightStage
{
    TurnOut,
    Burn,
    Flip,
    Brake,
    TurnIn,
}

/// <summary>
/// A bot's flight from rest to rest (seeded rock field spec, Decision 4): how long it takes, and where the bot is at any
/// moment of it. The kernel's run and the drawing both ask here, so that a bot is never drawn somewhere the kernel does
/// not have it; a second copy of these sums on the screen's side would drift from this one by a rounding.
/// <para>
/// Distances are in millimetres, thrust in millimetres per tick per tick, and a moment in milli-ticks from the flight's
/// start. A flight is its turning ticks and a thrust time, half burning and half braking. The turning is split in three:
/// turning out, flipping (the bot coasts at its top speed meanwhile) and turning in. Every division rounds down, and the
/// turn in takes what the rounding leaves. The brake is the burn mirrored, so a bot arrives at rest and exactly there.
/// </para>
/// <para>
/// The products are taken in <see cref="long"/>. The largest is a distance times the square of the milli-ticks of half
/// the thrust time: a kilometre flown at a thrust of one millimetre is 1,000,000 by 1,000,000 squared, 10^18, which
/// fits. The longest flight a field allows (<see cref="FieldRules.LongestDistance"/>) is under 2,240 metres, which at that
/// thrust comes to 5 × 10^18 and fits as well; a longer one needs this looked at.
/// </para>
/// </summary>
public static class Flight
{
    /// <summary>
    /// The ticks a flight takes: the turning, plus the least whole time t with thrust × t² at least 4 × distance, which
    /// is half of it burning and half braking. The coast of the flip is not counted on, so no bot needs more than its
    /// thrust. At least one, because a leg of no ticks would never be found to have ended.
    /// </summary>
    public static long Ticks(long distance, long thrust, long turnTicks)
    {
        var square = IntMath.CeilDiv(4 * distance, thrust);
        var time = FieldPoint.Root(square);
        if (time * time < square)
        {
            time++;
        }

        return Math.Max(1, turnTicks + time);
    }

    /// <summary>
    /// How far along the flight the bot is: 0 until the burn begins, <paramref name="distance"/> once the brake has
    /// ended. A moment before the flight is its start and one past it its end. A flight too short to have any thrust
    /// time has nowhere to move, so its bot is at the start until the flight is over.
    /// </summary>
    public static long Travelled(long distance, long ticks, long turnTicks, long milliTick)
    {
        var (turn, half) = Timing(ticks, turnTicks);
        if (half == 0)
        {
            return milliTick >= ticks * Units.MilliPerTick ? distance : 0;
        }

        // s = h + f: how long the whole distance would take at the top speed, and so the divisor that makes
        // the burn, the flip and the brake add up to it. The brake ends 2s after the flight starts.
        var atTopSpeed = half + turn;
        var burnt = milliTick - turn;
        var left = 2 * atTopSpeed - milliTick;

        if (burnt <= 0)
        {
            return 0;
        }

        if (left <= 0)
        {
            return distance;
        }

        if (burnt < half)
        {
            return distance * burnt * burnt / (2 * half * atTopSpeed);
        }

        if (left < half)
        {
            return distance - distance * left * left / (2 * half * atTopSpeed);
        }

        return distance * (half + 2 * (burnt - half)) / (2 * atTopSpeed);
    }

    /// <summary>
    /// The stage a moment falls in and the way through it, 0 to 1000. A stage of no length (the burn of a flight that
    /// goes nowhere, the turns of a bot that needs none) is never answered, so the drawing does not puff a thruster for
    /// a turn that takes no time. A moment outside the flight is its start or its end.
    /// </summary>
    public static (FlightStage Stage, int Permille) StageAt(long ticks, long turnTicks, long milliTick)
    {
        var (turn, half) = Timing(ticks, turnTicks);
        var total = ticks * Units.MilliPerTick;
        ReadOnlySpan<long> ends =
        [
            turn,
            turn + half,
            2 * turn + half,
            2 * turn + 2 * half,
            total,
        ];

        var last = FlightStage.TurnIn;
        long start = 0;
        for (var stage = 0; stage < ends.Length; stage++)
        {
            var end = Math.Min(ends[stage], total);
            if (end <= start)
            {
                continue;
            }

            if (milliTick < end)
            {
                var into = Math.Max(milliTick, start) - start;
                return ((FlightStage)stage, (int)(into * Units.MilliPerTick / (end - start)));
            }

            last = (FlightStage)stage;
            start = end;
        }

        return (last, (int)Units.MilliPerTick);
    }

    /// <summary>
    /// The bot's place on the straight line between two stops. Each axis is cut by the share of the distance travelled,
    /// rounding toward <paramref name="from"/> in either direction, so a flight back is the flight there mirrored.
    /// </summary>
    public static FieldPoint Place(FieldPoint from, FieldPoint to, long ticks, long turnTicks, long milliTick)
    {
        var distance = from.DistanceTo(to);
        if (distance == 0)
        {
            return from;
        }

        var travelled = Travelled(distance, ticks, turnTicks, milliTick);
        return new FieldPoint(
            from.X + (to.X - from.X) * travelled / distance,
            from.Y + (to.Y - from.Y) * travelled / distance);
    }

    /// <summary>One turn of the three, and half the thrust time, in milli-ticks.</summary>
    private static (long Turn, long Half) Timing(long ticks, long turnTicks) =>
        (turnTicks * Units.MilliPerTick / 3, Math.Max(0, ticks - turnTicks) * Units.MilliPerTick / 2);
}
