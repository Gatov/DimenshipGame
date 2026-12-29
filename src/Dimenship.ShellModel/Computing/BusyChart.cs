using Dimenship.Shell;

namespace Dimenship.ShellModel.Computing;

/// <summary>
/// How busy the computer was over the last ten game minutes, in sixty bars of ten seconds
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 9): the card and the panel draw this one.
/// <para>
/// <b>It is the shell's own memory and nothing of the world's.</b> It is parked for the world's life, starts empty with each, and is never
/// saved: a past the kernel kept would be a save field for a drawing. It is told every new snapshot whatever is on screen, so
/// the card has its ten minutes when the player comes back to it.
/// </para>
/// <para>
/// It counts game ticks and never frames, so at thirty times the speed one frame fills three bars, and while the game is paused it
/// stands still.
/// </para>
/// </summary>
public sealed class BusyChart : IParked
{
    public const int Bars = 60;

    public const long TicksPerBar = 10;

    /// <summary>
    /// What a bar has summed: what was in use and what there was, over its <paramref name="Ticks"/>. Sums and not a height, so a bar
    /// that is still filling is always the average of what it has, and one bar may have ticks of two capacities.
    /// </summary>
    private readonly record struct Bar(long InUse, long Capacity, long Ticks);

    private readonly List<Bar> _bars = new(Bars + 1);
    private long? _tick;

    public static ParkedLifetime Lifetime => ParkedLifetime.World;

    /// <summary>Moves whenever a bar did, so a view that draws the bars is drawn again then and at no other time.</summary>
    public int Revision { get; private set; }

    /// <summary>
    /// Takes the computer as it stands at <paramref name="tick"/>. Every tick since the last one seen is filled with
    /// <paramref name="inUse"/>, so a frame that brings many ticks leaves no gap. The first tick seen fills nothing, since what was in use
    /// before it is not known, and an earlier one than the last starts the chart afresh.
    /// </summary>
    public void Observe(long tick, long inUse, long capacity)
    {
        if (_tick is not { } last || tick < last)
        {
            _tick = tick;
            _bars.Clear();
            Revision++;
            return;
        }

        if (tick == last)
        {
            return;
        }

        _tick = tick;
        Revision++;

        // What a long jump would push out again is left out, in whole bars, so that the newest bar ends where it would have.
        const long window = (Bars + 1) * TicksPerBar;
        var left = tick - last;
        if (left > window)
        {
            left = window + left % TicksPerBar;
        }

        while (left > 0)
        {
            if (_bars.Count == 0 || _bars[^1].Ticks == TicksPerBar)
            {
                _bars.Add(default);
            }

            var bar = _bars[^1];
            var ticks = Math.Min(left, TicksPerBar - bar.Ticks);
            _bars[^1] = new Bar(bar.InUse + inUse * ticks, bar.Capacity + capacity * ticks, bar.Ticks + ticks);
            left -= ticks;
        }

        _bars.RemoveRange(0, Math.Max(0, _bars.Count - Bars));
    }

    /// <summary>
    /// The bars there are, oldest first, each in permille of the capacity and never over 1000. The last one may still be filling, and a new
    /// world has none.
    /// </summary>
    public IReadOnlyList<int> Heights => _bars.Select(b => (int)Math.Min(1_000, b.InUse * 1_000 / b.Capacity)).ToArray();

    /// <summary>
    /// Whether <paramref name="bar"/> had more in use than there was, which happens because one room may always work. It is drawn full, and
    /// in the warning colour, or it could not be told from a computer exactly full.
    /// </summary>
    public bool IsOver(int bar) => _bars[bar].InUse > _bars[bar].Capacity;
}
