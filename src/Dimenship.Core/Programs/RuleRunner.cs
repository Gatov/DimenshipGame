namespace Dimenship.Core.Programs;

/// <summary>
/// How a program's run for one cycle ended: whether an <c>exit</c> ended it, and every <see cref="StockCovers"/> that read
/// false on the way, in the order read (what a room says it lacks when no source could be loaded: the runner alone knows which lines were read, and a second walk to find out could answer for one that never was).
/// </summary>
public sealed record RunEnd(bool Exited, IReadOnlyList<StockCovers> Unmet);

/// <summary>
/// Told where each action of a run stands in its program, as a <see cref="ProgramPath"/>, just before the cycle is
/// handed it (trip simulation spec, Decision 16). A cycle is handed the step and not its place, and two steps of one
/// program may be equal, a <c>return to craft</c> in each of two rules, so whoever is to say which action set a thing
/// has to be told the place. An <c>exit</c> is no action and is never told.
/// </summary>
public interface IRunWatch
{
    void Reaching(string path);
}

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
    public static RunEnd Run(FacilityProgram program, IProgramCycle cycle) => Run(program, cycle, null);

    /// <summary>
    /// The same run, with a <paramref name="watch"/> told the path of each action reached. It is the one walk and not a
    /// second beside it: a watched walk of its own would one day take a branch the run did not. Paths are written only
    /// while somebody watches, so a room's call and a trip nobody asks about write none.
    /// </summary>
    public static RunEnd Run(FacilityProgram program, IProgramCycle cycle, IRunWatch? watch)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(cycle);
        var unmet = new List<StockCovers>();
        for (var rule = 0; rule < program.Rules.Count; rule++)
        {
            var body = watch is null ? null : ProgramPath.List(ProgramPath.Rule(rule), ProgramPath.Body);
            if (!Run(program.Rules[rule].Body, cycle, unmet, watch, body))
            {
                return new RunEnd(true, unmet);
            }
        }

        return new RunEnd(false, unmet);
    }

    /// <summary>False when an <c>exit</c> ended the run. <paramref name="list"/> is the path of these steps, and null while nobody watches.</summary>
    private static bool Run(IReadOnlyList<RuleStep> steps, IProgramCycle cycle, List<StockCovers> unmet, IRunWatch? watch, string? list)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            var step = steps[i];
            switch (step)
            {
                case ExitProgram:
                    return false;
                case Branch branch:
                    var holds = Holds(branch.If, cycle, unmet);
                    var taken = holds ? branch.Then : branch.Else;
                    var under = list is null ? null : ProgramPath.List(ProgramPath.At(list, i), holds ? ProgramPath.Then : ProgramPath.Else);
                    if (taken is not null && !Run(taken, cycle, unmet, watch, under))
                    {
                        return false;
                    }

                    break;
                default:
                    watch?.Reaching(ProgramPath.At(list!, i));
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
            case ArmourIs armour:
                return Compares(readings.ArmourPercent, armour.Compare, armour.Percent);
            case StockCovers covers:
                switch (readings.StockCovers(covers.Item, covers.Runs))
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
