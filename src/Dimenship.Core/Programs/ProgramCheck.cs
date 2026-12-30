using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Programs;

/// <summary>
/// One thing wrong with a program: the step or rule it is in (<see cref="ProgramPath"/>), the field of it
/// that is wrong, or null for the whole of it, and what to tell whoever wrote it.
/// <para>
/// The step apart from the field, because the editor marks a block and a file's author looks for a field,
/// and neither should have to take the other's spelling to pieces.
/// </para>
/// </summary>
public sealed record ProgramFault(string Step, string? Field, string Message)
{
    /// <summary>The place in full, as a refused file names it: <c>rules[0].body[0].item</c>.</summary>
    public string Path => Field is null ? Step : $"{Step}.{Field}";

    /// <summary>
    /// Whether it is a list left empty, a rule's body or a branch's then or else: something still to be filled in, and
    /// not something written wrong. The program still cannot run, so APPLY waits for it, but the editor draws it as
    /// unfinished rather than as an error, because + ADD RULE makes exactly this: a rule outlined in red the moment it
    /// was added read as the player's mistake before they had made one.
    /// </summary>
    public bool IsEmptyList => Field is ProgramPath.Body or ProgramPath.Then or ProgramPath.Else;
}

/// <summary>
/// What stops a program from running (facility programs spec, Decisions 1, 6 and 8). One judge for the
/// shipped file, a save and the player's draft: a rule that only the editor kept would let a save bring in
/// what no player could have written, and the engine would meet a step it has no answer for.
/// <para>
/// It refuses what has no meaning, and not what is merely useless: a program with no rules, one that fills
/// storage, or one whose recipe is still locked all pass, because those are the player's to find out.
/// </para>
/// </summary>
public static class ProgramCheck
{
    /// <summary>The most full runs a size or a question may name.</summary>
    public const int MostRuns = 99;
    public const int MostPercent = 100;

    /// <summary>The largest amount a condition compares with or a job is for, in milli-units: a million units, past what any storage holds.</summary>
    public const long MostAmount = 1_000_000_000;

    /// <summary>The same in whole units, as a player writes one, and the most a count is compared with.</summary>
    public const long MostUnits = MostAmount / Units.MilliPerUnit;

    public const int MostRules = 10;
    public const int MostSteps = 100;

    /// <summary>How deep an <c>if</c> may stand in another. A chain of <c>else if</c> is one level, as it is written.</summary>
    public const int MostDepth = 8;

    /// <summary>The longest name, which is what a button on a facility's card has room for.</summary>
    public const int LongestName = 24;

    /// <summary>
    /// What is wrong with a name for a program, or null. <paramref name="taken"/> are the names of the others for the
    /// same type of facility, the shipped ones too; letter case does not tell two apart, because the screens write
    /// every name in capitals.
    /// </summary>
    public static string? NameFault(string? name, IEnumerable<string> taken)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > LongestName || name != name.Trim())
        {
            return $"A program's name is 1 to {LongestName} characters.";
        }

        return taken.Any(t => string.Equals(t, name, StringComparison.OrdinalIgnoreCase))
            ? $"There is already a program named {name}."
            : null;
    }

    /// <summary>Everything wrong with the rules, in the order the program is written; empty for one that can run.</summary>
    public static IReadOnlyList<ProgramFault> Faults(ProgramFor type, IReadOnlyList<ProgramRule> rules, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return Faults(type, rules, catalog.Items, catalog.Schematics.All, catalog.TargetKinds, catalog.Purposes, catalog.Tactics);
    }

    /// <summary>
    /// The same over the lists the loader has before there is a catalog. <paramref name="kinds"/> are the kinds of target,
    /// which a target and its stages are checked against, and <paramref name="purposes"/> say which of the kinds a program for
    /// one may name. <paramref name="tactics"/> say what range each may be told to hold.
    /// </summary>
    internal static IReadOnlyList<ProgramFault> Faults(
        ProgramFor type, IReadOnlyList<ProgramRule> rules, IReadOnlyList<ItemDefinition> items, IReadOnlyList<SchematicDefinition> recipes,
        IReadOnlyList<TargetKind> kinds, IReadOnlyList<PurposeDefinition> purposes, IReadOnlyList<TacticDefinition> tactics)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var check = new Check(type, items, recipes, kinds, purposes, tactics);
        for (var i = 0; i < rules.Count; i++)
        {
            check.Rule(rules[i], i, rules.Take(i).Select(r => r.Name));
        }

        return check.Faults;
    }

    /// <summary>
    /// What a facility of this type can be given as a job's product, in the catalog's order. Bots are left
    /// out: one needs a place in the hangar, and only an order keeps one for it (Decision 6).
    /// </summary>
    public static IReadOnlyList<ItemId> Products(
        FacilityType type, IReadOnlyList<ItemDefinition> items, IReadOnlyList<SchematicDefinition> recipes) =>
        items.Where(i => !i.Bot && recipes.Any(r => r.RequiredFacilityType == type && r.Output.Item == i.Id)).Select(i => i.Id).ToList();

    /// <summary>What the recipes of this type of facility are made from, in the catalog's order.</summary>
    public static IReadOnlyList<ItemId> Inputs(
        FacilityType type, IReadOnlyList<ItemDefinition> items, IReadOnlyList<SchematicDefinition> recipes) =>
        items.Where(i => recipes.Any(r => r.RequiredFacilityType == type && r.Inputs.Any(input => input.Item == i.Id))).Select(i => i.Id).ToList();

    /// <summary>The most a <c>where locks</c> compares with: a craft has fewer bays than this.</summary>
    public const int MostLocks = 8;

    /// <summary>
    /// The most stages a target has (target picker spec, Decision 1): a few filters and a few keys say every picker the
    /// spec imagines, and a longer list would be a page of blocks under one action that nobody reads.
    /// </summary>
    public const int MostStages = 6;

    /// <summary>
    /// Whether a program for this type takes this step: an action only when it sets something the type sets, an
    /// <c>if</c> or an <c>exit</c> always (its question is <see cref="Fits(RuleCondition, ProgramFor)"/>'s to judge). The one
    /// answer for the check, the editor's drops and the palette, so none can offer what another refuses.
    /// </summary>
    public static bool Takes(ProgramFor type, RuleStep step) => SetsOf(step) is not { } sets || SetsFor(type).Contains(sets);

    /// <summary>
    /// Whether the step at <paramref name="index"/> stands after an exit in its list and so would never run (named rules
    /// spec, Decision 4). The check refuses it there, and the editor refuses a drop that would leave one.
    /// </summary>
    public static bool AfterExit(IReadOnlyList<RuleStep> steps, int index) => index > 0 && steps[index - 1] is ExitProgram;

    /// <summary>
    /// Whether the stage at <paramref name="index"/> is a where with a sort above it (target picker spec, Decision 1), which the
    /// check refuses and the editor refuses to drop, as with <see cref="AfterExit"/>.
    /// </summary>
    public static bool BelowSort(IReadOnlyList<RuleStep> stages, int index) =>
        stages[index] is not SortBy && stages.Take(index).Any(s => s is SortBy);

    /// <summary>
    /// What a program for this sets (named rules spec, Decision 3): a factory's or a reactor's job and load, a launch
    /// pad's unloading, a bot's course. An action that sets anything else is no line of this program.
    /// </summary>
    private static IReadOnlyList<Sets> SetsFor(ProgramFor type) => type switch
    {
        { IsBot: true } => new[] { Sets.Course, Sets.Tactics },
        { Facility: FacilityType.Factory or FacilityType.MatterReactor } => new[] { Sets.Job, Sets.Load },
        { Facility: FacilityType.MissionDock } => new[] { Sets.Unload },
        _ => Array.Empty<Sets>(),
    };

    /// <summary>Whether a type of facility runs programs at all. The extractor does not: the player cannot command it.</summary>
    public static bool HasPrograms(FacilityType type) => SetsFor(type).Count > 0;

    /// <summary>What an action sets, or null for an <c>if</c> or an <c>exit</c>, which any program has.</summary>
    private static Sets? SetsOf(RuleStep step) => step switch
    {
        SetJob or TakeOrderedWork => Sets.Job,
        LoadJob => Sets.Load,
        UnloadThis => Sets.Unload,
        SetTarget or TargetStage or DropTarget or ReturnToCraft => Sets.Course,
        SetTactics => Sets.Tactics,
        Branch or ExitProgram => null,
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, "A step no program takes."),
    };

    /// <summary>
    /// Whether a program for this can ask a condition: a bot's facts, cargo and armour in a bot's program only, a launch pad's
    /// storage and whether it carries cargo itself, and a room anything but a bot's. A pad asks its own cargo because
    /// <c>storage</c> is Resource Storage for every facility, so nothing else can ask whether there is anything to unload. What asks about the job is allowed anywhere in a room's: above every
    /// <c>job =</c> it reads false, which the text makes plain (named rules spec, Decision 5).
    /// </summary>
    public static bool Fits(RuleCondition condition, ProgramFor type)
    {
        var bots = condition is FactHolds { Fact: Fact.HasNoTarget or Fact.CarriesCargo or Fact.AtCraft or Fact.CannotFire }
            or CargoFillIs or ArmourIs or TargetDistanceIs or AnyMatches;
        return type.IsBot ? bots
            : type.Facility == FacilityType.MissionDock ? condition is StockIs or StorageFillIs or FactHolds { Fact: Fact.CarriesCargo }
            : !bots;
    }

    /// <summary>
    /// Whether a question is a fight's (fighter programs spec, Decision 21): asked only by a program of a purpose that lists tactics, as
    /// <c>drop target</c> is only its. A rock does not aim and does not slip away, so in a miner's program each would be a line that never
    /// says anything.
    /// </summary>
    public static bool IsOfAFight(RuleCondition condition) => condition is TargetDistanceIs or AnyMatches;

    /// <summary>The longest name of a rule, which the canvas's heading has room for.</summary>
    public const int LongestRuleName = 24;

    /// <summary>
    /// What is wrong with a rule's name, or null (named rules spec, Decision 1): 1 to <see cref="LongestRuleName"/>
    /// characters after trimming, of letters, digits, spaces and <c>- ' . , ! ?</c>, and none of <paramref name="others"/>
    /// in any case, since the heading is printed in capitals and a report must be able to point at one rule.
    /// </summary>
    public static string? RuleNameFault(string? name, IEnumerable<string> others)
    {
        ArgumentNullException.ThrowIfNull(others);
        var trimmed = name?.Trim() ?? string.Empty;
        if (trimmed.Length is 0 or > LongestRuleName)
        {
            return $"A rule's name is 1 to {LongestRuleName} characters.";
        }

        if (!trimmed.All(c => char.IsAsciiLetterOrDigit(c) || c is ' ' or '-' or '\'' or '.' or ',' or '!' or '?'))
        {
            return "A rule's name is letters, digits, spaces and - ' . , ! ?";
        }

        return others.Any(o => string.Equals(o.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
            ? $"There is already a rule named {trimmed}."
            : null;
    }

    private sealed class Check
    {
        private readonly ProgramFor _type;
        private readonly HashSet<ItemId> _items;
        private readonly HashSet<ItemId> _products;
        private readonly HashSet<ItemId> _inputs;
        private readonly IReadOnlyList<TargetKind> _kinds;
        private readonly PurposeDefinition? _purpose;
        private readonly IReadOnlyList<TacticDefinition> _tactics;
        private readonly List<ProgramFault> _faults = new();
        private int _steps;

        /// <summary>Whether a rule above holds an <c>exit</c> outside any <c>if</c>, so no rule below is ever run.</summary>
        private bool _exited;

        private const string NothingAfterExit = "Nothing after an exit is run.";

        public Check(
            ProgramFor type, IReadOnlyList<ItemDefinition> items, IReadOnlyList<SchematicDefinition> recipes, IReadOnlyList<TargetKind> kinds,
            IReadOnlyList<PurposeDefinition> purposes, IReadOnlyList<TacticDefinition> tactics)
        {
            ArgumentNullException.ThrowIfNull(items);
            ArgumentNullException.ThrowIfNull(recipes);
            ArgumentNullException.ThrowIfNull(kinds);
            ArgumentNullException.ThrowIfNull(purposes);
            ArgumentNullException.ThrowIfNull(tactics);
            _type = type;
            _kinds = kinds;
            _tactics = tactics;
            _purpose = purposes.FirstOrDefault(p => p.Id == type.Purpose);
            _items = items.Select(i => i.Id).ToHashSet();
            _products = type.Facility is { } facility ? Products(facility, items, recipes).ToHashSet() : new HashSet<ItemId>();
            _inputs = type.Facility is { } made ? Inputs(made, items, recipes).ToHashSet() : new HashSet<ItemId>();
        }

        public IReadOnlyList<ProgramFault> Faults => _faults;

        public void Rule(ProgramRule rule, int index, IEnumerable<string> above)
        {
            var at = ProgramPath.Rule(index);
            if (index >= MostRules)
            {
                if (index == MostRules)
                {
                    Refuse(at, null, $"A program has at most {MostRules} rules.");
                }

                return;
            }

            if (_exited)
            {
                Refuse(at, null, NothingAfterExit);
                return;
            }

            if (RuleNameFault(rule.Name, above) is { } wrong)
            {
                Refuse(at, ProgramPath.Name, wrong);
            }

            Steps(rule.Body, at, ProgramPath.Body, 1);
            _exited = rule.Body.Any(s => s is ExitProgram);
        }

        private void Steps(IReadOnlyList<RuleStep> steps, string owner, string name, int depth)
        {
            if (steps.Count == 0)
            {
                Refuse(owner, name, name switch
                {
                    ProgramPath.Body => "This rule is empty.",
                    ProgramPath.Then => "Nothing is done when this is true.",
                    _ => "Its else is empty.",
                });
                return;
            }

            for (var i = 0; i < steps.Count; i++)
            {
                var at = ProgramPath.At(ProgramPath.List(owner, name), i);
                if (++_steps > MostSteps)
                {
                    if (_steps == MostSteps + 1)
                    {
                        Refuse(at, null, $"A program has at most {MostSteps} steps.");
                    }

                    return;
                }

                if (AfterExit(steps, i))
                {
                    Refuse(at, null, NothingAfterExit);
                    continue;
                }

                Step(steps[i], at, depth);
            }
        }

        private void Step(RuleStep step, string at, int depth)
        {
            if (depth > MostDepth)
            {
                Refuse(at, null, $"Steps can stand at most {MostDepth} deep.");
                return;
            }

            if (!Takes(_type, step))
            {
                Refuse(at, null, $"There is no {RuleText.Verb(step)} line for {RuleText.Kind(_type)}.");
                return;
            }

            if (step is TargetStage)
            {
                Refuse(at, null, "A where or a sort stands under a target, in its stages.");
                return;
            }

            switch (step)
            {
                case Branch branch:
                    Condition(branch.If, at);
                    Steps(branch.Then, at, ProgramPath.Then, depth + 1);
                    if (branch.Else is { } otherwise)
                    {
                        Steps(otherwise, at, ProgramPath.Else, branch.ElseIf is null ? depth + 1 : depth);
                    }

                    break;
                case SetJob job:
                    if (!_products.Contains(job.Product))
                    {
                        Refuse(at, "item", $"A program cannot set '{job.Product}' as the job of {RuleText.Kind(_type)}.");
                    }

                    Size(job.Size, SizeKind.UpToNeed, at, "A product's size is a number or min(need, n).");
                    break;
                case TakeOrderedWork work:
                    Size(work.Size, SizeKind.All, at, "The size of queued work is a number or all.");
                    break;
                case LoadJob { Item: { } item }:
                    Input(item, at);
                    break;
                case SetTarget target:
                    Weighs(target.Kind, target.Stages, at, "target");
                    break;
                case DropTarget when _purpose is { Tactics.Count: 0 } purpose:
                    Refuse(at, null, $"There is no {RuleText.Verb(step)} line for a bot for {purpose.Label.ToLowerInvariant()}.");
                    break;
                case SetTactics tactics:
                    Tactics(tactics, at);
                    break;
            }
        }

        /// <summary>
        /// Which tactics there are is the purpose's to say (fighter programs spec, Decision 19): work that is no fight lists none, and a
        /// tactic in its program would be a line nothing ever reads. How far off one may be flown is the tactic's own (Decision 11).
        /// </summary>
        private void Tactics(SetTactics step, string at)
        {
            var tactic = step.Tactic;
            if (_purpose is not { } purpose || purpose.Tactics.Contains(tactic))
            {
                if (step.RangePercent is { } percent && _tactics.FirstOrDefault(t => t.Id == tactic) is { } flown && flown.Range?.Allow(percent) != true)
                {
                    Refuse(at, "percent", flown.Range is { } range
                        ? $"'{flown.Label}' is flown at {range.Least} to {range.Most} % of best range, not {percent}."
                        : $"'{flown.Label}' holds no range.");
                }

                return;
            }

            var work = purpose.Label.ToLowerInvariant();
            Refuse(at, "tactics", purpose.Tactics.Count == 0 ? $"A bot for {work} has no tactics." : $"There are no tactics '{tactic}' for {work}.");
        }

        /// <summary>
        /// A target names a kind the catalog has and the program's purpose lists, and its stages ask what that kind has:
        /// numbers compared and sorted, tags compared by = and != with a value the tag lists, every where above every
        /// sort, and at most <see cref="MostStages"/> of them. An <c>if any</c> is held to the same, with no sort at all.
        /// </summary>
        private void Weighs(TargetKindId of, IReadOnlyList<TargetStage> stages, string at, string field)
        {
            var kind = _kinds.FirstOrDefault(k => k.Id == of);
            if (kind is null)
            {
                Refuse(at, field, $"There is no kind of target '{of}'.");
                return;
            }

            if (_purpose is { } purpose && !purpose.Targets.Contains(kind.Id))
            {
                Refuse(at, field, $"A bot for {purpose.Label.ToLowerInvariant()} cannot target {kind.Label.ToLowerInvariant()}.");
            }

            var asking = field != "target";
            for (var i = 0; i < stages.Count; i++)
            {
                var stageAt = ProgramPath.At(ProgramPath.List(at, ProgramPath.Stages), i);
                if (i >= MostStages)
                {
                    Refuse(stageAt, null, asking ? $"An if any has at most {MostStages} where lines." : $"A target has at most {MostStages} stages.");
                    return;
                }

                if (asking && stages[i] is SortBy)
                {
                    Refuse(stageAt, null, "An if any asks whether there is one, so it has nothing to sort.");
                    continue;
                }

                if (BelowSort(stages, i))
                {
                    Refuse(stageAt, null, "Every where comes before the first sort.");
                    continue;
                }

                Stage(stages[i], kind, stageAt);
            }
        }

        private void Stage(TargetStage stage, TargetKind kind, string at)
        {
            var (name, field) = stage switch
            {
                WhereNumber where => (where.Property, "where"),
                WhereTag tag => (tag.Property, "where"),
                SortBy sort => (sort.Property, "sort"),
                _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "A stage no picker reads."),
            };
            if (kind.Property(name) is not { } property)
            {
                Refuse(at, field, $"{kind.Label} has no '{name}'.");
                return;
            }

            switch (stage)
            {
                case WhereNumber where when property.Type != PropertyType.Number:
                    Refuse(at, field, $"'{name}' is a tag: it is compared with a value, = or !=.");
                    break;
                case WhereNumber where when name == TargetProperties.Locks.Id:
                    if (where.Amount is < 0 or > MostLocks)
                    {
                        Refuse(at, "amount", $"A count of locks is 0 to {MostLocks}, not {where.Amount}.");
                    }

                    break;
                case WhereNumber where when property.Milli:
                    Amount(where.Amount, at);
                    break;
                case WhereNumber where:
                    if (where.Amount is < 0 or > MostUnits)
                    {
                        Refuse(at, "amount", $"A count is 0 to {MostUnits}.");
                    }

                    break;
                case WhereTag when property.Type != PropertyType.Tag:
                    Refuse(at, field, $"'{name}' is a number: it is compared with an amount.");
                    break;
                case WhereTag tag when tag.Compare is not (Comparison.Equal or Comparison.NotEqual):
                    Refuse(at, "compare", "A tag is compared with = or !=.");
                    break;
                case WhereTag tag when !property.Values.Contains(tag.Value):
                    Refuse(at, "tag", $"'{name}' is one of {string.Join(", ", property.Values)}, not '{tag.Value}'.");
                    break;
                case SortBy when property.Type != PropertyType.Number:
                    Refuse(at, field, $"'{name}' is a tag, and a tag has no order to sort by.");
                    break;
            }
        }

        private void Condition(RuleCondition condition, string at)
        {
            if (!Fits(condition, _type))
            {
                var kind = RuleText.Kind(_type);
                Refuse(at, "if", $"{char.ToUpperInvariant(kind[0])}{kind[1..]} cannot ask this.");
                return;
            }

            if (_purpose is { Tactics.Count: 0 } purpose && IsOfAFight(condition))
            {
                Refuse(at, "if", $"A bot for {purpose.Label.ToLowerInvariant()} cannot ask this.");
                return;
            }

            switch (condition)
            {
                case NeedIs need:
                    Item(need.Item, at);
                    Amount(need.Amount, at);
                    break;
                case StockIs stock:
                    Item(stock.Item, at);
                    Amount(stock.Amount, at);
                    break;
                case StockCovers covers:
                    Input(covers.Item, at);
                    Runs(covers.Runs, "runs", at);
                    break;
                case StorageFillIs fill:
                    Percent(fill.Percent, at);
                    break;
                case CargoFillIs cargo:
                    Percent(cargo.Percent, at);
                    break;
                case ArmourIs armour:
                    Percent(armour.Percent, at);
                    break;
                case TargetDistanceIs distance:
                    Amount(distance.Amount, at);
                    break;
                case AnyMatches any:
                    Weighs(any.Kind, any.Where, at, "kind");
                    break;
            }
        }

        private void Percent(int percent, string at)
        {
            if (percent is < 0 or > MostPercent)
            {
                Refuse(at, "percent", $"A percent is 0 to {MostPercent}, not {percent}.");
            }
        }

        private void Size(JobSize size, SizeKind other, string at, string words)
        {
            if (size.Kind != SizeKind.Exactly && size.Kind != other)
            {
                Refuse(at, "size", words);
            }
            else if (size.Kind == SizeKind.All)
            {
                return;
            }
            else if (size.Unit == SizeUnit.FullRuns)
            {
                Runs(size.Number, "fullRuns", at);
            }
            else if (other == SizeKind.All)
            {
                // The program does not know what the queue will hold, and "4" of a Bulkhead and of Basic Metals are different things.
                Refuse(at, "amount", "Queued work is sized in full runs or all: what is queued may be pieces or kilograms.");
            }
            else if (size.Number < Units.MilliPerUnit)
            {
                Refuse(at, "amount", $"A job is for 1 to {MostUnits}.");
            }
            else
            {
                Amount(size.Number, at);
            }
        }

        private void Runs(long runs, string field, string at)
        {
            if (runs is < 1 or > MostRuns)
            {
                Refuse(at, field, $"A number of runs is 1 to {MostRuns}, not {runs}.");
            }
        }

        private void Item(ItemId item, string at)
        {
            if (!_items.Contains(item))
            {
                Refuse(at, "item", $"There is no item '{item}'.");
            }
        }

        private void Input(ItemId item, string at)
        {
            if (!_inputs.Contains(item))
            {
                Refuse(at, "item", $"Nothing is made from '{item}' in {RuleText.Kind(_type)}.");
            }
        }

        private void Amount(long amount, string at)
        {
            if (amount is < 0 or > MostAmount)
            {
                Refuse(at, "amount", $"An amount is 0 to {MostUnits}.");
            }
            else if (amount % Units.MilliPerUnit != 0)
            {
                Refuse(at, "amount", "An amount is a whole number.");
            }
        }

        private void Refuse(string step, string? field, string message) => _faults.Add(new ProgramFault(step, field, message));
    }
}
