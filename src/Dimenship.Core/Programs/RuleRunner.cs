namespace Dimenship.Core.Programs;

/// <summary>
/// What a program's rules of one kind came to: the first action reached, or null when none was, and every
/// <see cref="StockCovers"/> that read false on the way, in the order read.
/// <para>
/// <paramref name="Unmet"/> is how a facility says what it lacks when no source could be loaded: the runner
/// alone knows which lines were read, and a second walk to find out could answer for one that never was.
/// </para>
/// </summary>
public sealed record RuleOutcome(RuleStep? Step, IReadOnlyList<StockCovers> Unmet);

/// <summary>
/// Runs a program's rules of one kind against a facility's readings (facility programs spec, Decision 1).
/// It walks the tree <see cref="RuleText"/> prints, in order, and stops at the first action, which is what
/// makes the text the player reads the program that runs. It names no program id: one it treated apart
/// would be described by its text and governed from somewhere else.
/// <para>
/// A branch taken is never left for its <c>else</c> because it came to nothing. The steps after it and the
/// next rule of the kind are still read, since those were not the other side of that choice.
/// </para>
/// </summary>
public static class RuleRunner
{
    public static RuleOutcome Run(FacilityProgram program, RuleKind kind, IRuleReadings readings)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(readings);
        var unmet = new List<StockCovers>();
        foreach (var rule in program.Rules)
        {
            if (rule.Kind == kind && Walk(rule.Body, readings, unmet) is { } step)
            {
                return new RuleOutcome(step, unmet);
            }
        }

        return new RuleOutcome(null, unmet);
    }

    private static RuleStep? Walk(IReadOnlyList<RuleStep> steps, IRuleReadings readings, List<StockCovers> unmet)
    {
        foreach (var step in steps)
        {
            if (step is not Branch branch)
            {
                return step;
            }

            var taken = Holds(branch.If, readings, unmet) ? branch.Then : branch.Else;
            if (taken is not null && Walk(taken, readings, unmet) is { } reached)
            {
                return reached;
            }
        }

        return null;
    }

    private static bool Holds(RuleCondition condition, IRuleReadings readings, List<StockCovers> unmet)
    {
        switch (condition)
        {
            case FactHolds fact:
                return readings.Holds(fact.Fact);
            case NeedIs need:
                return Compares(readings.Need(need.Item), need.Compare, need.Amount);
            case StockIs stock:
                return Compares(readings.Stock(stock.Item), stock.Compare, stock.Amount);
            case StorageFillIs fill:
                return Compares(readings.StoragePercentFull, fill.Compare, fill.Percent);
            case StockCovers covers:
                if (readings.StockCovers(covers.Item, covers.Batches))
                {
                    return true;
                }

                unmet.Add(covers);
                return false;
            default:
                throw new InvalidOperationException($"A condition of type {condition.GetType().Name} has no meaning to the runner.");
        }
    }

    /// <summary>
    /// Whether <paramref name="reading"/> compares true with <paramref name="value"/>: the one meaning of a comparison,
    /// which the runner, a trip's locks filter and the campaign's lesson that asks what a filter lets through all read.
    /// </summary>
    public static bool Compares(long reading, Comparison compare, long value) => compare switch
    {
        Comparison.LessThan => reading < value,
        Comparison.LessOrEqual => reading <= value,
        Comparison.Equal => reading == value,
        Comparison.NotEqual => reading != value,
        Comparison.GreaterOrEqual => reading >= value,
        Comparison.GreaterThan => reading > value,
        _ => throw new ArgumentOutOfRangeException(nameof(compare), compare, "A comparison the runner does not know."),
    };
}
