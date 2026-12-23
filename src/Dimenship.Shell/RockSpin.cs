namespace Dimenship.Shell;

/// <summary>
/// How a mission scene's rocks turn (<c>2026-12-14-rift-mining-animation-design.md</c>, Decision 6):
/// each slowly, about its centre, with its own period, direction and starting angle. All three come
/// from a fixed integer hash of the rock's index (<see cref="RockLook.Index"/>, made of its field's seed and its number), so
/// a rock turns the same way on every machine and in every replay of its trip, and nothing is authored per rock: a field is
/// grown for one trip, and nobody could tune the spins of rocks nobody has seen.
/// <para>
/// It answers an angle, which is a float, so it lives here and not beside the timeline in
/// <c>Dimenship.ShellModel</c>. Time is the scene's frame time (the sum of
/// <see cref="FrameClock.StepMs"/>) and never the trip's clock, which would spin the rocks five times
/// faster at the demo's ×5 and thirty times faster at ×30. Reduce motion is the caller's to apply,
/// by passing zero.
/// </para>
/// </summary>
public static class RockSpin
{
    /// <summary>The quickest and slowest a rock turns, in milliseconds a turn.</summary>
    public const long FastestPeriodMs = 30_000, SlowestPeriodMs = 90_000;

    /// <summary>The angle of rock <paramref name="index"/>, in radians, <paramref name="elapsedMs"/> after its scene was bound.</summary>
    public static double Angle(int index, long elapsedMs)
    {
        var (start, period, clockwise) = Of(index);
        var turned = (double)(elapsedMs % period) / period * 2d * Math.PI;
        return start + (clockwise ? turned : -turned);
    }

    /// <summary>
    /// Rock <paramref name="index"/>'s starting angle in radians, its period in milliseconds a turn,
    /// and whether it turns clockwise on the screen (y down).
    /// </summary>
    public static (double Start, long PeriodMs, bool Clockwise) Of(int index)
    {
        var hash = Mix((uint)index);
        var start = (hash & 0xFFFF) / 65536d * 2d * Math.PI;
        var period = FastestPeriodMs + (long)((hash >> 16) % (uint)(SlowestPeriodMs - FastestPeriodMs + 1));
        var clockwise = (Mix(hash) & 1) == 0;
        return (start, period, clockwise);
    }

    /// <summary>An integer finaliser (MurmurHash3's), so neighbouring indexes turn unlike each other.</summary>
    private static uint Mix(uint h)
    {
        h ^= h >> 16;
        h *= 0x85EBCA6B;
        h ^= h >> 13;
        h *= 0xC2B2AE35;
        h ^= h >> 16;
        return h + 0x9E3779B9;
    }
}
