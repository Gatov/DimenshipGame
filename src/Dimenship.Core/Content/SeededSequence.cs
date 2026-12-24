namespace Dimenship.Core.Content;

/// <summary>
/// The numbers that follow from a seed: SplitMix64's finaliser over a counter. Written here rather than taken from
/// <c>System.Random</c>, whose sequence a runtime update is free to change, which would move every trip already saved
/// under the player. What it gives for a seed is therefore part of the save format.
/// <para>
/// The counter's increment is deliberately not SplitMix64's own. <see cref="State.RandomState.FromSeed"/> spaces the
/// domains' first states by that one, so with it each domain would be the next domain's sequence, one number late: a
/// salvage draw would be the hazard draw the player had just seen.
/// </para>
/// </summary>
public sealed class SeededSequence(ulong seed)
{
    private ulong _state = seed;

    /// <summary>The next number of the sequence.</summary>
    public ulong Next() => Step(ref _state);

    /// <summary>
    /// A whole number from 0 up to, not including, <paramref name="count"/>: the high half of the next number times the
    /// count. A count under 1 is refused, because there is no number to give and a 0 handed back would read as a draw.
    /// </summary>
    public long Below(long count)
    {
        if (count < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(count), count, "A count to draw below is 1 or more.");
        }

        return (long)Math.BigMul(Next(), (ulong)count, out _);
    }

    /// <summary>
    /// Advances a state held elsewhere and gives its number. Static so a saved stream can be drawn from where it lies:
    /// an object made over a copy would leave the saved state behind and repeat the draw after a load.
    /// </summary>
    public static ulong Step(ref ulong state)
    {
        unchecked
        {
            state += 0xD1342543DE82EF95UL;
            var z = state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }
}
