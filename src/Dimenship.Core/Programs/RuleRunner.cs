namespace Dimenship.Core.Programs;

/// <summary>
/// How a program's run for one cycle ended: whether an <c>exit</c> ended it, and every <see cref="StockCovers"/> that read
/// false on the way, in the order read (what a room says it lacks when no source could be loaded: the runner alone knows which lines were read, and a second walk to find out could answer for one that never was).
/// </summary>
public sealed record RunEnd(bool Exited, IReadOnlyList<StockCovers> Unmet);

/// <summary>
/// Runs a program (named rules spec, Decision 2). It walks the tree <see cref="RuleText"/> prints, every rule in order and
/// each rule's steps like statements, and hands each action it reaches to the cycle, which applies it, so the conditions
/// below read what it did; an <c>exit</c> ends the run. That is what makes the text the player reads the program that runs.
/// It names no program id: one it treated apart would be described by its text and governed from somewhere else.
/// <para>
/// A branch taken is never left for its <c>else</c> because it came to nothing. The steps after it and the
/// rules below are still run, since those were not the other side of that choice.
/// </para>
/// </summary>
public static class RuleRunner
{
    /// <summary>Runs every rule of the program once, in order, against the cycle, until the end or an <c>exit</c>.</summary>
    public static RunEnd Run(FacilityProgram program, IProgramCycle cycle)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(cycle);
        var unmet = new List<StockCovers>();
        foreach (var rule in program.Rules)
        {
            if (!Run(rule.Body, cycle, unmet))
            {
                return new RunEnd(true, unmet);
            }
        }

        return new RunEnd(false, unmet);
    }

    /// <summary>False when an <c>exit</c> ended the run.</summary>
    private static bool Run(IReadOnlyList<RuleStep> steps, IProgramCycle cycle, List<StockCovers> unmet)
    {
        foreach (var step in steps)
        {
            switch (step)
            {
                case ExitProgram:
                    return false;
                case Branch branch:
                    var taken = Holds(branch.If, cycle, unmet) ? branch.Then : branch.Else;
                    if (taken is not null && !Run(taken, cycle, unmet))
                    {
                        return false;
                    }

                    break;
                default:
                    cycle.Do(step);
                    break;
            }
        }

        return true;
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
            case CargoFillIs cargo:
                return Compares(readings.CargoPercentFull, cargo.Compare, cargo.Percent);
            case StockCovers covers:
                switch (readings.StockCovers(covers.Item, covers.Batches))
                {
                    case true:
                        return true;
                    case false:
                        unmet.Add(covers);
                        return false;
                    default:
                        return false;
                }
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
