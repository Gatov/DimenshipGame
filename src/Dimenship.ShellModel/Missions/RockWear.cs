using Dimenship.Core.Content;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Missions;

/// <summary>How far a worked rock has been mined away (rift mining animation spec, Decision 5).</summary>
public enum WearStage
{
    /// <summary>Untouched: until its cut starts.</summary>
    Whole,

    /// <summary>Cut in two, the pieces drifting apart: the first half of its cut.</summary>
    Split,

    /// <summary>Broken to shards, drifting into the collector: the second half of its cut.</summary>
    Shards,

    /// <summary>Collected: from the end of its cut to the end of the trip.</summary>
    Gone,
}

/// <summary>A rock's wear: its stage, and how far through that stage it is, in permille.</summary>
public readonly record struct RockStage(WearStage Stage, int Permille);

/// <summary>
/// The wear of a field's rocks at one moment, rock 1 first: the run's cuts read at one permille of the work (mining bot
/// programs spec, Decision 9). A rock is whole until its cut starts, splits for the first half of the cut, shards for
/// the second and is gone after, whichever bot cut it and when; a rock the run never cuts stays whole all trip.
/// <para>
/// <b>It is a pure function of the moment</b>, like the pose it is drawn beside, so a jump and a recording show the wear
/// of the moment they land on and a frame counter has no say. It reads the run's ticks at the permille by the comparison
/// the timeline's lanes and the header use (tick <c>t</c> is reached at <c>p</c> when <c>t × 1000 ≤ p × WorkTicks</c>),
/// so a rock goes as its bot is drawn turning for home and as the header counts it.
/// </para>
/// <para>
/// Rejected: the round's wear this replaced, which wore a round's rocks together because every bot flew the same
/// shares of a round. A run's bots cut when their programs bring them to a rock, so each rock keeps its own time.
/// </para>
/// </summary>
public sealed class RockWear : IEquatable<RockWear>
{
    private readonly RockStage[] _rocks;

    private RockWear(RockStage[] rocks) => _rocks = rocks;

    /// <summary>Every rock whole: a trip not yet working, a timed site, or a trip that never left.</summary>
    public static RockWear Untouched { get; } = new(Array.Empty<RockStage>());

    /// <summary>Rock <paramref name="rock"/>'s wear, numbered from 1; a rock this does not know of is whole.</summary>
    public RockStage Of(int rock) =>
        rock >= 1 && rock <= _rocks.Length ? _rocks[rock - 1] : new RockStage(WearStage.Whole, 0);

    /// <summary>The wear at <paramref name="workingPermille"/> of <paramref name="run"/>'s work.</summary>
    public static RockWear Of(SiteRun run, int workingPermille)
    {
        ArgumentNullException.ThrowIfNull(run);
        var cuts = run.Bots.SelectMany(legs => legs).Where(l => l.Kind == LegKind.Cut).ToList();
        if (cuts.Count == 0)
        {
            return Untouched;
        }

        var rocks = new RockStage[cuts.Max(c => c.To)];
        Array.Fill(rocks, new RockStage(WearStage.Whole, 0));

        // In thousandths of a tick, so the cut's middle needs no rounding and the permille is compared as the lanes
        // compare it: the moment is p × WorkTicks, and tick t is t × 1000.
        var now = (long)Math.Clamp(workingPermille, 0, 1000) * run.WorkTicks;
        foreach (var cut in cuts)
        {
            var (start, end) = (cut.Start * 1000, cut.End * 1000);
            var middle = (start + end) / 2;
            rocks[cut.To - 1] = now < start ? new RockStage(WearStage.Whole, 0)
                : now < middle ? new RockStage(WearStage.Split, Through(now, start, middle))
                : now < end ? new RockStage(WearStage.Shards, Through(now, middle, end))
                : new RockStage(WearStage.Gone, 1000);
        }

        return new RockWear(rocks);
    }

    /// <summary>
    /// The wear at <paramref name="drawn"/>, a moment on the kernel's clock: by the run while Working, every rock the run
    /// cuts gone once the craft has left, and none worn before it has landed or at a site with no run.
    /// </summary>
    public static RockWear At(TripMoment drawn, SiteRun? run) =>
        run is null ? Untouched
        : drawn.Phase switch
        {
            MissionPhase.Working => Of(run, drawn.PhasePermille),
            MissionPhase.Inbound or MissionPhase.Unloading or MissionPhase.Delivered => Of(run, 1000),
            _ => Untouched,
        };

    /// <summary>
    /// The rock each place the timeline cuts at stands for: <c>rock_k</c> is rock <c>k</c> of the field. A place no
    /// lane cuts is not in it, and its rock is scenery that is never worn.
    /// </summary>
    public static IReadOnlyDictionary<string, int> Worked(MissionTimeline timeline)
    {
        ArgumentNullException.ThrowIfNull(timeline);
        var worked = new Dictionary<string, int>();
        foreach (var cut in timeline.Lanes.SelectMany(lane => lane).Where(e => e.Kind == TimelineEventKind.Cut).OrderBy(e => e.Start))
        {
            if (cut.Faces.StartsWith("rock_", StringComparison.Ordinal)
                && int.TryParse(cut.Faces.AsSpan(5), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var rock))
            {
                worked.TryAdd(cut.Faces, rock);
            }
        }

        return worked;
    }

    private static int Through(long t, long from, long to) => (int)((t - from) * 1000 / (to - from));

    public bool Equals(RockWear? other) => other is not null && _rocks.AsSpan().SequenceEqual(other._rocks);

    public override bool Equals(object? obj) => Equals(obj as RockWear);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var rock in _rocks)
        {
            hash.Add(rock);
        }

        return hash.ToHashCode();
    }

    public static bool operator ==(RockWear? left, RockWear? right) => left?.Equals(right) ?? right is null;

    public static bool operator !=(RockWear? left, RockWear? right) => !(left == right);
}
