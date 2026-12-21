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
    public const int MostBatches = 99;
    public const int MostPercent = 100;

    /// <summary>The largest amount a condition compares with, in milli-units: a million units, past what any storage holds.</summary>
    public const long MostAmount = 1_000_000_000;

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

    /// <summary>
    /// Everything wrong with the rules, in the order the program is written; empty for one that can run.
    /// <paramref name="kinds"/> are the catalog's kinds of target, which a target and its stages are checked against.
    /// </summary>
    public static IReadOnlyList<ProgramFault> Faults(
        ProgramFor type, IReadOnlyList<ProgramRule> rules, IReadOnlyList<ItemDefinition> items, IReadOnlyList<SchematicDefinition> recipes,
        IReadOnlyList<TargetKind> kinds)
    {
        ArgumentNullException.ThrowIfNull(rules);
        var check = new Check(type, items, recipes, kinds);
        for (var i = 0; i < rules.Count; i++)
        {
            check.Rule(rules[i], i);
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
    /// The kinds of rule a program for this has, in the order they are read: a bot's RETURN rules before its TARGET
    /// rules, so a bot told to go home does not choose a rock that tick.
    /// </summary>
    public static IReadOnlyList<RuleKind> Rules(ProgramFor type) =>
        type.IsBot ? new[] { RuleKind.Return, RuleKind.Target }
        : type.Facility is { } facility ? Rules(facility)
        : Array.Empty<RuleKind>();

    /// <summary>The kinds of rule a type of facility has, in the order they are read.</summary>
    public static IReadOnlyList<RuleKind> Rules(FacilityType type) => type switch
    {
        FacilityType.Factory or FacilityType.MatterReactor => new[] { RuleKind.Job, RuleKind.Load },
        FacilityType.MissionDock => new[] { RuleKind.Unload },
        _ => Array.Empty<RuleKind>(),
    };

    /// <summary>Whether a type of facility runs programs at all. The extractor does not: the player cannot command it.</summary>
    public static bool HasPrograms(FacilityType type) => Rules(type).Count > 0;

    /// <summary>The kind of rule an action belongs in, or null for an <c>if</c>, which any rule takes.</summary>
    public static RuleKind? RuleOf(RuleStep step) => step switch
    {
        SetJob or TakeOrderedWork => RuleKind.Job,
        LoadJob => RuleKind.Load,
        UnloadThis => RuleKind.Unload,
        SetTarget or TargetStage => RuleKind.Target,
        ReturnToCraft => RuleKind.Return,
        Branch => null,
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, "A step no rule takes."),
    };

    /// <summary>
    /// Whether a condition can be asked in a rule of this kind. A JOB rule is read while no job is chosen, so
    /// what asks about the job has no answer there; a launch pad has no job, no orders and no need at all.
    /// </summary>
    public static bool Fits(RuleCondition condition, RuleKind rule) => rule switch
    {
        RuleKind.Target or RuleKind.Return => condition is FactHolds { Fact: Fact.HasNoTarget or Fact.CarriesCargo or Fact.AtCraft },
        _ when condition is FactHolds { Fact: Fact.HasNoTarget or Fact.CarriesCargo or Fact.AtCraft } => false,
        RuleKind.Unload => condition is StockIs or StorageFillIs,
        RuleKind.Job => condition is not (StockCovers or FactHolds { Fact: Fact.JobNeedsMaterial or Fact.JobIsOrderedWork }),
        _ => true,
    };

    private sealed class Check
    {
        private readonly ProgramFor _type;
        private readonly HashSet<ItemId> _items;
        private readonly HashSet<ItemId> _products;
        private readonly HashSet<ItemId> _inputs;
        private readonly IReadOnlyList<TargetKind> _kinds;
        private readonly ItemDefinition? _bot;
        private readonly List<ProgramFault> _faults = new();
        private int _steps;

        public Check(
            ProgramFor type, IReadOnlyList<ItemDefinition> items, IReadOnlyList<SchematicDefinition> recipes, IReadOnlyList<TargetKind> kinds)
        {
            ArgumentNullException.ThrowIfNull(items);
            ArgumentNullException.ThrowIfNull(recipes);
            ArgumentNullException.ThrowIfNull(kinds);
            _type = type;
            _kinds = kinds;
            _bot = type.Bot is { } bot ? items.FirstOrDefault(i => i.Id == bot) : null;
            _items = items.Select(i => i.Id).ToHashSet();
            _products = type.Facility is { } facility ? Products(facility, items, recipes).ToHashSet() : new HashSet<ItemId>();
            _inputs = type.Facility is { } made ? Inputs(made, items, recipes).ToHashSet() : new HashSet<ItemId>();
        }

        public IReadOnlyList<ProgramFault> Faults => _faults;

        public void Rule(ProgramRule rule, int index)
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

            if (!Rules(_type).Contains(rule.Kind))
            {
                Refuse(at, "rule", $"There is no {RuleText.Word(rule.Kind)} rule for {RuleText.Kind(_type)}.");
                return;
            }

            Steps(rule.Body, at, ProgramPath.Body, rule.Kind, 1);
        }

        private void Steps(IReadOnlyList<RuleStep> steps, string owner, string name, RuleKind rule, int depth)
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

                Step(steps[i], at, rule, depth);
            }
        }

        private void Step(RuleStep step, string at, RuleKind rule, int depth)
        {
            if (depth > MostDepth)
            {
                Refuse(at, null, $"Steps can stand at most {MostDepth} deep.");
                return;
            }

            if (RuleOf(step) is { } kind && kind != rule)
            {
                Refuse(at, null, $"This belongs in {Article(kind)} {RuleText.Word(kind)} rule.");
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
                    Condition(branch.If, at, rule);
                    Steps(branch.Then, at, ProgramPath.Then, rule, depth + 1);
                    if (branch.Else is { } otherwise)
                    {
                        Steps(otherwise, at, ProgramPath.Else, rule, branch.ElseIf is null ? depth + 1 : depth);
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
                    Size(work.Size, SizeKind.All, at, "The size of ordered work is a number or all.");
                    break;
                case LoadJob { Item: { } item }:
                    Input(item, at);
                    break;
                case SetTarget target:
                    Target(target, at);
                    break;
            }
        }

        /// <summary>
        /// A target names a kind the catalog has and the bot's item lists, and its stages ask what that kind has:
        /// numbers compared and sorted, tags compared by = and != with a value the tag lists, every where above every
        /// sort, and at most <see cref="MostStages"/> of them.
        /// </summary>
        private void Target(SetTarget target, string at)
        {
            var kind = _kinds.FirstOrDefault(k => k.Id == target.Kind);
            if (kind is null)
            {
                Refuse(at, "target", $"There is no kind of target '{target.Kind}'.");
                return;
            }

            if (_bot is { } bot && !(bot.Targets?.Contains(kind.Id) ?? false))
            {
                Refuse(at, "target", $"{bot.Label} cannot target {kind.Label.ToLowerInvariant()}.");
            }

            var sorted = false;
            for (var i = 0; i < target.Stages.Count; i++)
            {
                var stageAt = ProgramPath.At(ProgramPath.List(at, ProgramPath.Stages), i);
                if (i >= MostStages)
                {
                    Refuse(stageAt, null, $"A target has at most {MostStages} stages.");
                    return;
                }

                var stage = target.Stages[i];
                if (stage is SortBy)
                {
                    sorted = true;
                }
                else if (sorted)
                {
                    Refuse(stageAt, null, "Every where comes before the first sort.");
                    continue;
                }

                Stage(stage, kind, stageAt);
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
                    if (where.Amount is < 0 or > MostAmount / Units.MilliPerUnit)
                    {
                        Refuse(at, "amount", $"A count is 0 to {MostAmount / Units.MilliPerUnit}.");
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

        private void Condition(RuleCondition condition, string at, RuleKind rule)
        {
            if (!Fits(condition, rule))
            {
                var article = Article(rule);
                Refuse(at, "if", $"{char.ToUpperInvariant(article[0])}{article[1..]} {RuleText.Word(rule)} rule cannot ask this.");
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
                    Batches(covers.Batches, at);
                    break;
                case StorageFillIs { Percent: < 0 or > MostPercent } fill:
                    Refuse(at, "percent", $"A percent is 0 to {MostPercent}, not {fill.Percent}.");
                    break;
            }
        }

        private void Size(JobSize size, SizeKind other, string at, string words)
        {
            if (size.Kind != SizeKind.Batches && size.Kind != other)
            {
                Refuse(at, "size", words);
            }
            else if (size.Kind != SizeKind.All)
            {
                Batches(size.Batches, at);
            }
        }

        private void Batches(int batches, string at)
        {
            if (batches is < 1 or > MostBatches)
            {
                Refuse(at, "batches", $"A number of batches is 1 to {MostBatches}, not {batches}.");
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
                Refuse(at, "amount", $"An amount is 0 to {MostAmount / Units.MilliPerUnit}.");
            }
            else if (amount % Units.MilliPerUnit != 0)
            {
                Refuse(at, "amount", "An amount is a whole number.");
            }
        }

        private void Refuse(string step, string? field, string message) => _faults.Add(new ProgramFault(step, field, message));

        private static string Article(RuleKind kind) => kind == RuleKind.Unload ? "an" : "a";
    }
}
