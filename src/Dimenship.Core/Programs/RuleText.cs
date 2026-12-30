using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Programs;

/// <summary>A line of a program's text and the place of the step it writes. An <c>else</c> is no step and has an empty path.</summary>
public sealed record ProgramLine(string Text, string Path);

/// <summary>
/// A program as the player reads it, one line per step and two spaces per level (facility programs spec,
/// <i>The built-in programs</i>). Printed from the tree <see cref="RuleRunner"/> runs and from nothing else,
/// so what is shown is what runs. Everything that limits a job is in these lines: no note beside them
/// explains what a word does in addition (Anti-goals).
/// </summary>
public static class RuleText
{
    private const string Indent = "  ";

    /// <summary>What a program with no rules reads as.</summary>
    public const string NoRules = "(no rules)";

    public static IReadOnlyList<ProgramLine> Lines(FacilityProgram program, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(catalog);
        if (program.Rules.Count == 0)
        {
            return new[] { new ProgramLine(NoRules, string.Empty) };
        }

        var lines = new List<ProgramLine>();
        for (var i = 0; i < program.Rules.Count; i++)
        {
            var rule = program.Rules[i];
            var at = ProgramPath.Rule(i);
            lines.Add(new ProgramLine(rule.Name.ToUpperInvariant(), at));
            Write(rule.Body, ProgramPath.List(at, ProgramPath.Body), string.Empty, catalog, lines);
        }

        return lines;
    }

    /// <summary>
    /// The index in <paramref name="lines"/>, the program's own <see cref="Lines"/>, of the line a job came from: the
    /// first that sets <paramref name="product"/>, or the first that takes queued work when it is null. Null when no line
    /// does, as when the program was changed while the job it set is finished.
    /// </summary>
    public static int? LineOfJob(FacilityProgram program, IReadOnlyList<ProgramLine> lines, ItemId? product)
    {
        ArgumentNullException.ThrowIfNull(program);
        ArgumentNullException.ThrowIfNull(lines);
        var path = ProgramPath.All(program.Rules)
            .Where(s => product is { } made ? s.Step is SetJob set && set.Product == made : s.Step is TakeOrderedWork)
            .Select(s => s.Path)
            .FirstOrDefault();
        for (var i = 0; path is not null && i < lines.Count; i++)
        {
            if (lines[i].Path == path)
            {
                return i;
            }
        }

        return null;
    }

    /// <summary>The kind of facility a program is for, in the player's words: <c>a factory</c>.</summary>
    public static string Kind(ProgramFor type) =>
        type.IsBot ? "a bot" : type.Facility is { } facility ? Kind(facility)
        : throw new ArgumentOutOfRangeException(nameof(type), type, "A program for nothing.");

    public static string Kind(FacilityType type) => type switch
    {
        FacilityType.Factory => "a factory",
        FacilityType.MatterReactor => "a reactor",
        FacilityType.MissionDock => "a launch pad",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "No program is for this kind of facility."),
    };

    /// <summary>An action's verb in capitals, as a refusal names it (<c>There is no JOB line for a bot.</c>).</summary>
    public static string Verb(RuleStep action) => action switch
    {
        SetJob or TakeOrderedWork => "JOB",
        LoadJob => "LOAD",
        UnloadThis => "UNLOAD",
        SetTarget or TargetStage => "TARGET",
        DropTarget => "DROP TARGET",
        SetTactics => "TACTICS",
        ReturnToCraft => "RETURN",
        ExitProgram => "EXIT",
        _ => throw new ArgumentOutOfRangeException(nameof(action), action, "No action, so no verb."),
    };

    /// <summary>What the number of a tactic is of, after it: <c>tactics = circle at 110 % of best range</c>.</summary>
    public const string OfBestRange = "% of best range";

    /// <summary>A comparison as it is written between its two sides.</summary>
    public static string Symbol(Comparison compare) => compare switch
    {
        Comparison.LessThan => "<",
        Comparison.LessOrEqual => "<=",
        Comparison.Equal => "=",
        Comparison.NotEqual => "!=",
        Comparison.GreaterOrEqual => ">=",
        Comparison.GreaterThan => ">",
        _ => throw new ArgumentOutOfRangeException(nameof(compare), compare, "A comparison with no symbol."),
    };

    /// <summary>
    /// An item as a program names it, in the catalog's own case: <c>Matter Mix</c>, and <c>Components</c> for
    /// one that is counted, since a program speaks of some of them and never of one.
    /// </summary>
    public static string Name(ItemId id, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return catalog.Item(id) is not { } item ? id.Value
            : item.Unit == ItemUnit.Kilogram || item.Label.EndsWith('s') ? item.Label
            : item.Label + "s";
    }

    /// <summary>A condition in words, without the <c>if</c>. The where lines of an <c>if any</c> are lines of their own.</summary>
    public static string Words(RuleCondition condition, ContentCatalog catalog) => condition switch
    {
        FactHolds { Fact: Fact.HasNoJob } => "this has no job",
        FactHolds { Fact: Fact.HasOrderedWork } => "this has queued work",
        FactHolds { Fact: Fact.JobNeedsMaterial } => "job needs material",
        FactHolds { Fact: Fact.JobLacksMaterial } => "job lacks material",
        FactHolds { Fact: Fact.JobIsOrderedWork } => "job is queued work",
        FactHolds { Fact: Fact.HasNoTarget } => "this has no target",
        FactHolds { Fact: Fact.CarriesCargo } => "this carries cargo",
        FactHolds { Fact: Fact.AtCraft } => "this is at the craft",
        FactHolds { Fact: Fact.CannotFire } => "this cannot fire",
        NeedIs need => $"need {Name(need.Item, catalog)} {Symbol(need.Compare)} {Amount(need.Item, need.Amount, catalog)}",
        StockIs stock => $"storage has {Name(stock.Item, catalog)} {Symbol(stock.Compare)} {Amount(stock.Item, stock.Amount, catalog)}",
        StockCovers covers => $"storage has {Name(covers.Item, catalog)} for {Number(covers.Runs)} {(covers.Runs == 1 ? "run" : "runs")}",
        StorageFillIs fill => $"storage is {Symbol(fill.Compare)} {Number(fill.Percent)} % full",
        CargoFillIs cargo => $"cargo is {Symbol(cargo.Compare)} {Number(cargo.Percent)} % full",
        ArmourIs armour => $"armour is {Symbol(armour.Compare)} {Number(armour.Percent)} %",
        TargetDistanceIs far => $"target distance is {Symbol(far.Compare)} {Amount(far.Amount, TargetProperties.Distance)}",
        AnyMatches any => $"any {any.Kind}",
        _ => throw new ArgumentOutOfRangeException(nameof(condition), condition, "A condition with no words."),
    };

    /// <summary>A step in words, an <c>if</c> by its first line.</summary>
    public static string Words(RuleStep step, ContentCatalog catalog) => step switch
    {
        SetJob job => $"job = {Name(job.Product, catalog)}, {Words(job.Size, job.Product, catalog)}",
        TakeOrderedWork work => $"job = next queued work, {Words(work.Size, null, catalog)}",
        LoadJob { Item: { } item } => $"load {Name(item, catalog)} for job",
        LoadJob => "load what job needs",
        UnloadThis => "unload this",
        SetTarget target => Words(target),
        TargetStage stage => Words(stage, null),
        DropTarget => "drop target",
        SetTactics tactics =>
            $"tactics = {catalog.Tactic(tactics.Tactic)?.Label ?? tactics.Tactic.Value}{(tactics.RangePercent is { } percent ? $" at {Number(percent)} {OfBestRange}" : "")}",
        ReturnToCraft => "return to craft",
        ExitProgram => "exit",
        Branch branch => $"if {Words(branch.If, catalog)}",
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, "A step with no words."),
    };

    /// <summary><c>target = rock</c>: the kind alone, by its id, which is the program's word for it. Its stages are lines of their own.</summary>
    public static string Words(SetTarget target)
    {
        ArgumentNullException.ThrowIfNull(target);
        return $"target = {target.Kind}";
    }

    /// <summary>
    /// A stage in words: <c>where load &gt; 1,000 kg</c>, <c>where role != repair</c>, <c>sort by locks low first</c>. A
    /// number is written in its property's unit, which <paramref name="kind"/> says; without one only the engine's own
    /// properties have a unit to give, and any other amount is written as the bare number it is.
    /// </summary>
    public static string Words(TargetStage stage, TargetKind? kind)
    {
        ArgumentNullException.ThrowIfNull(stage);
        return stage switch
        {
            WhereNumber where => $"where {where.Property} {Symbol(where.Compare)} {Amount(where.Amount, TargetProperties.Find(kind, where.Property))}",
            WhereTag tag => $"where {tag.Property} {Symbol(tag.Compare)} {tag.Value}",
            SortBy sort => $"sort by {sort.Property} {(sort.Order == SortOrder.Low ? "low" : "high")} first",
            _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "A stage with no words."),
        };
    }

    private static string Amount(long amount, TargetProperty? property) =>
        property is { Milli: true, Unit: { } unit }
            ? $"{(amount / Units.MilliPerUnit).ToString("N0", CultureInfo.InvariantCulture)} {unit}"
            : Number(amount);

    /// <summary>What a size in runs is counted in. The program editor words its controls by this too, or its block and the program's text could differ.</summary>
    public static string FullRuns(long number) => number == 1 ? "full run" : "full runs";

    /// <summary>
    /// A job's size in words: <c>1 full run</c>, <c>4</c> or <c>4 kg</c> in the unit of what it makes, <c>min(need, 10 full
    /// runs)</c>, or <c>all</c>.
    /// </summary>
    public static string Words(JobSize size, ItemId? product, ContentCatalog catalog)
    {
        var number = size.Unit == SizeUnit.FullRuns ? $"{Number(size.Number)} {FullRuns(size.Number)}"
            : product is { } made ? Amount(made, size.Number, catalog)
            : Number(size.Number / Units.MilliPerUnit);
        return size.Kind switch
        {
            SizeKind.Exactly => number,
            SizeKind.UpToNeed => $"min(need, {number})",
            SizeKind.All => "all",
            _ => throw new ArgumentOutOfRangeException(nameof(size), size.Kind, "A job's size with no words."),
        };
    }

    private static void Write(
        IReadOnlyList<RuleStep> steps, string list, string indent, ContentCatalog catalog, List<ProgramLine> lines)
    {
        for (var i = 0; i < steps.Count; i++)
        {
            var at = ProgramPath.At(list, i);
            if (steps[i] is Branch branch)
            {
                WriteIf(branch, at, "if", indent, catalog, lines);
            }
            else if (steps[i] is SetTarget target)
            {
                lines.Add(new ProgramLine(indent + Words(target), at));
                WriteStages(target, at, indent + Indent, catalog, lines);
            }
            else
            {
                lines.Add(new ProgramLine(indent + Words(steps[i], catalog), at));
            }
        }
    }

    private static void WriteStages(RuleStep step, string at, string indent, ContentCatalog catalog, List<ProgramLine> lines)
    {
        if (ProgramPath.Weighs(step) is not { } weighs)
        {
            return;
        }

        var kind = catalog.TargetKind(weighs.Kind);
        var list = ProgramPath.List(at, ProgramPath.Stages);
        for (var i = 0; i < weighs.Stages.Count; i++)
        {
            lines.Add(new ProgramLine(indent + Words(weighs.Stages[i], kind), ProgramPath.At(list, i)));
        }
    }

    /// <summary>
    /// An <c>if</c> and its <c>else</c>. The where lines of an <c>if any</c> stand a step further in than what is done, or the first of them
    /// would read as an action. An <c>else</c> holding one <c>if</c> is written <c>else if</c> at the
    /// same depth, which is what it means: choices tried in turn would otherwise march off the panel.
    /// </summary>
    private static void WriteIf(
        Branch branch, string at, string opening, string indent, ContentCatalog catalog, List<ProgramLine> lines)
    {
        lines.Add(new ProgramLine($"{indent}{opening} {Words(branch.If, catalog)}", at));
        WriteStages(branch, at, indent + Indent + Indent, catalog, lines);
        Write(branch.Then, ProgramPath.List(at, ProgramPath.Then), indent + Indent, catalog, lines);
        var otherwise = ProgramPath.List(at, ProgramPath.Else);
        if (branch.ElseIf is { } next)
        {
            WriteIf(next, ProgramPath.At(otherwise, 0), "else if", indent, catalog, lines);
        }
        else if (branch.Else is { } steps)
        {
            lines.Add(new ProgramLine(indent + "else", string.Empty));
            Write(steps, otherwise, indent + Indent, catalog, lines);
        }
    }

    /// <summary>
    /// An amount in the item's own unit: <c>500 kg</c>, <c>10</c> of a counted item, whose name stands just
    /// before it and whose multiplication sign would read as part of the comparison, and <c>0</c> of either.
    /// </summary>
    private static string Amount(ItemId id, long milliUnits, ContentCatalog catalog) =>
        milliUnits == 0 || catalog.Item(id) is not { } item
            ? Number(milliUnits / Units.MilliPerUnit)
            : ItemQuantity.Plain(item, milliUnits);

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
