namespace Dimenship.Core.Programs;

/// <summary>
/// One thing a picker may choose: its number in the site (rock 1 is 1), and the values of its properties, numbers and
/// tags apart, as the site's engine reads them at the moment the bot picks.
/// </summary>
public sealed record TargetCandidate(int Number, IReadOnlyDictionary<string, long> Numbers, IReadOnlyDictionary<string, string> Tags);

/// <summary>
/// One candidate as a pick left it (trip simulation spec, Decision 16): its number, the numbers and tags it was weighed by, and
/// either the stage that left it out, by its place in the stages from 0, or its place among those left, from 1.
/// Exactly one of the two is set.
/// <para>
/// The stage is named by its place and not by its words: two stages of one target may read alike, and the place is
/// what <see cref="ProgramPath"/> addresses, so a reader finds the very line.
/// </para>
/// </summary>
public sealed record Weighed(int Number, IReadOnlyDictionary<string, long> Numbers, IReadOnlyDictionary<string, string> Tags, int? RefusedBy, int? Place);

/// <summary>
/// A pick with its working shown: what was chosen, and every candidate in number order, whatever order they came in.
/// The candidate placed first is the one chosen, and with nothing left nothing is.
/// </summary>
public sealed record Weighing(int? Chosen, IReadOnlyList<Weighed> Candidates);

/// <summary>
/// The picker (target picker spec, Decision 1): every <c>where</c> filters, the <c>sort</c>s order top to bottom, the
/// engine breaks what is still tied by the lower number, and the first that remains is the target.
/// <para>
/// A pure function of the stages and the candidates, apart from any site, so it is tested with kinds no shipped site
/// has and so the run, its estimate and a future SIMULATE cannot each pick differently. The final tiebreak is the
/// engine's and not the player's: without it two things with equal keys would be taken in whatever order the site
/// listed them, and a change of listing would change a trip.
/// </para>
/// <para>
/// A candidate that lacks a property a stage asks is left out, never read as 0: a value made up for it would let a
/// program pick a thing by a property it does not have. <see cref="ProgramCheck"/> refuses a stage naming a property
/// its kind lacks, so on a checked program this only guards the engine.
/// </para>
/// </summary>
public static class TargetPicker
{
    /// <summary>The number of the thing chosen, or null when nothing is left.</summary>
    public static int? Pick(IReadOnlyList<TargetStage> stages, IReadOnlyList<TargetCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(candidates);
        return Ordered(stages, candidates.Where(c => RefusedBy(stages, c) < 0)).FirstOrDefault()?.Number;
    }

    /// <summary>
    /// Whether anything passes every stage: what an <c>if any</c> asks (fighter programs spec, Decision 9). It asks the one question the
    /// pick asks of a stage, or a program could be told there is one and then find none by the same lines.
    /// </summary>
    public static bool Any(IReadOnlyList<TargetStage> stages, IReadOnlyList<TargetCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(candidates);
        return candidates.Any(c => RefusedBy(stages, c) < 0);
    }

    /// <summary>
    /// The same pick, saying what it did with every candidate: for one that is asked why a bot went where it did (trip
    /// simulation spec, Decision 16). A candidate is refused by the first stage that leaves it out, which is a
    /// <c>where</c> that reads false or names a property it lacks, or a <c>sort</c> by a property it lacks; those left
    /// are placed as the sorts order them and then by the lower number.
    /// <para>
    /// It is a second reading beside <see cref="Pick"/> and not a replacement for it, so a trip that nobody asks about
    /// builds no list a rock a tick. The two ask one question of a stage (<see cref="RefusedBy"/>) and order what is
    /// left by one rule (<see cref="Ordered"/>), and a test holds them to one choice over the cases of both and seeded
    /// random ones: a reading that chose otherwise would explain a pick that was not made.
    /// </para>
    /// </summary>
    public static Weighing Weigh(IReadOnlyList<TargetStage> stages, IReadOnlyList<TargetCandidate> candidates)
    {
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(candidates);
        var judged = candidates.Select(c => (Candidate: c, By: RefusedBy(stages, c))).ToList();
        var placed = Ordered(stages, judged.Where(j => j.By < 0).Select(j => j.Candidate)).ToList();
        var weighed = placed.Select((c, i) => new Weighed(c.Number, c.Numbers, c.Tags, null, i + 1))
            .Concat(judged.Where(j => j.By >= 0).Select(j => new Weighed(j.Candidate.Number, j.Candidate.Numbers, j.Candidate.Tags, j.By, null)))
            .OrderBy(w => w.Number)
            .ToList();
        return new Weighing(placed.Count > 0 ? placed[0].Number : null, weighed);
    }

    /// <summary>The first stage that leaves a candidate out, from 0, or -1 when every stage keeps it.</summary>
    private static int RefusedBy(IReadOnlyList<TargetStage> stages, TargetCandidate candidate)
    {
        for (var i = 0; i < stages.Count; i++)
        {
            if (!Keeps(stages[i], candidate))
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>What the stages left, as the sorts order it in their own order and then by the lower number.</summary>
    private static IEnumerable<TargetCandidate> Ordered(IReadOnlyList<TargetStage> stages, IEnumerable<TargetCandidate> left)
    {
        var ordered = left.OrderBy(_ => 0);
        foreach (var sort in stages.OfType<SortBy>())
        {
            ordered = sort.Order == SortOrder.Low
                ? ordered.ThenBy(c => c.Numbers[sort.Property])
                : ordered.ThenByDescending(c => c.Numbers[sort.Property]);
        }

        return ordered.ThenBy(c => c.Number);
    }

    /// <summary>Whether a stage leaves a candidate in. A sort leaves out only one that lacks what it sorts by.</summary>
    private static bool Keeps(TargetStage stage, TargetCandidate candidate) => stage switch
    {
        WhereNumber where => candidate.Numbers.TryGetValue(where.Property, out var value) && RuleRunner.Compares(value, where.Compare, where.Amount),
        WhereTag tag => candidate.Tags.TryGetValue(tag.Property, out var value)
            && (tag.Compare == Comparison.Equal ? value == tag.Value : tag.Compare == Comparison.NotEqual && value != tag.Value),
        SortBy sort => candidate.Numbers.ContainsKey(sort.Property),
        _ => true,
    };
}
