namespace Dimenship.Core.Programs;

/// <summary>
/// One thing a picker may choose: its number in the site (rock 1 is 1), and the values of its properties, numbers and
/// tags apart, as the site's engine reads them at the moment the bot picks.
/// </summary>
public sealed record TargetCandidate(int Number, IReadOnlyDictionary<string, long> Numbers, IReadOnlyDictionary<string, string> Tags);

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
        IEnumerable<TargetCandidate> left = candidates;
        foreach (var stage in stages)
        {
            left = stage switch
            {
                WhereNumber where => left.Where(c => c.Numbers.TryGetValue(where.Property, out var value)
                    && RuleRunner.Compares(value, where.Compare, where.Amount)),
                WhereTag tag => left.Where(c => c.Tags.TryGetValue(tag.Property, out var value)
                    && (tag.Compare == Comparison.Equal ? value == tag.Value : tag.Compare == Comparison.NotEqual && value != tag.Value)),
                SortBy sort => left.Where(c => c.Numbers.ContainsKey(sort.Property)),
                _ => left,
            };
        }

        var sorts = stages.OfType<SortBy>().ToList();
        var ordered = left.OrderBy(_ => 0);
        foreach (var sort in sorts)
        {
            ordered = sort.Order == SortOrder.Low
                ? ordered.ThenBy(c => c.Numbers[sort.Property])
                : ordered.ThenByDescending(c => c.Numbers[sort.Property]);
        }

        return ordered.ThenBy(c => c.Number).Select(c => (int?)c.Number).FirstOrDefault();
    }
}
