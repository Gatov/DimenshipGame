using System.Text.Json.Serialization;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content.Json;

/// <summary>
/// One rule, as written: its <c>name</c> and its steps (named rules spec, Decision 7). A rule once had a kind,
/// <c>"rule": "job"</c>; that field is no longer known, so an old file is refused at it rather than half-read.
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RuleDto
{
    public string? Name { get; init; }

    public IReadOnlyList<RuleStepDto>? Body { get; init; }
}

/// <summary>
/// One step, as written: exactly one verb, <c>if</c> (with <c>then</c> and an optional <c>else</c>),
/// <c>job</c>, <c>load</c>, <c>unload</c>, <c>target</c> (with its <c>stages</c>), <c>drop</c>, <c>tactics</c>, <c>return</c> or <c>exit</c>, and the operands that
/// verb's word takes. A target's stage, or an <c>if any</c>'s, is one too, in its <c>stages</c> list only: <c>where</c> (with <c>compare</c> and an
/// <c>amount</c> or a <c>tag</c>) or <c>sort</c> (with <c>order</c>, <c>low</c> or <c>high</c>).
/// <para>
/// One record with every field rather than a polymorphic shape, so that a step naming two verbs, or a branch
/// beside the wrong one, reaches <see cref="ProgramJson.Read"/> and is refused there by path, rather than one
/// of the two being dropped by a discriminator that read only the first. A field a step does not use is not
/// written, because a save with ten nulls to a line could not be read by whoever has to.
/// </para>
/// </summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RuleStepDto
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? If { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Job { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Load { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Unload { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Target { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Drop { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Tactics { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Return { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Exit { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Item { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Compare { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? Amount { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Size { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? FullRuns { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? Runs { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? Percent { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Where { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Sort { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Order { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Tag { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Kind { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<RuleStepDto>? Stages { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<RuleStepDto>? Then { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<RuleStepDto>? Else { get; init; }
}

/// <summary>
/// A program's one written form, read and written for the shipped file and for a save alike (facility
/// programs spec, Decision 8). One form, so that a program the player wrote can be moved into the shipped
/// file as it stands, and so that a word added for the one cannot be forgotten in the other.
/// <para>
/// It reads words and shapes only: which verb, which operands, which known word. Whether the program they
/// make can run is <see cref="ProgramCheck"/>'s to say, for the file, the save and the editor at once.
/// </para>
/// </summary>
public static class ProgramJson
{

    private static readonly (string Name, Fact Value)[] Facts =
    {
        ("no_job", Fact.HasNoJob), ("ordered_work", Fact.HasOrderedWork),
        ("job_needs_material", Fact.JobNeedsMaterial), ("job_lacks_material", Fact.JobLacksMaterial),
        ("job_is_ordered_work", Fact.JobIsOrderedWork),
        ("no_target", Fact.HasNoTarget), ("carries_cargo", Fact.CarriesCargo), ("at_craft", Fact.AtCraft),
        ("cannot_fire", Fact.CannotFire),
    };

    private static readonly (string Name, SortOrder Value)[] Orders = { ("low", SortOrder.Low), ("high", SortOrder.High) };

    private static readonly (string Name, SizeKind Value)[] Sizes =
        { ("exactly", SizeKind.Exactly), ("up_to_need", SizeKind.UpToNeed), ("all", SizeKind.All) };

    private static readonly (string Name, Comparison Value)[] Compares =
        Enum.GetValues<Comparison>().Select(c => (RuleText.Symbol(c), c)).ToArray();

    private const string Need = "need";
    private const string Stock = "stock";
    private const string StockFor = "stock_for";
    private const string StorageFill = "storage_fill";
    private const string CargoFill = "cargo_fill";
    private const string Armour = "armour";
    private const string TargetDistance = "target_distance";
    private const string Any = "any";
    private const string TargetWord = "target";
    private const string Product = "product";
    private const string OrderedWork = "ordered_work";
    private const string JobNeeds = "job_needs";
    private const string ItemWord = "item";
    private const string This = "this";
    private const string Craft = "craft";
    private const string Here = "here";

    /// <summary>
    /// The rules as written, or null when anything was refused. Every refusal goes to
    /// <paramref name="report"/> with its path from <c>rules</c> on, all of them and not the first.
    /// </summary>
    public static IReadOnlyList<ProgramRule>? Read(IReadOnlyList<RuleDto>? rules, Action<string, string> report)
    {
        ArgumentNullException.ThrowIfNull(report);
        var reader = new Reader(report);
        if (rules is null)
        {
            reader.Refuse("rules", "is required; a program with no rules says so with an empty list.");
            return null;
        }

        var read = rules.Select((rule, i) => reader.Rule(rule, ProgramPath.Rule(i))).ToList();
        return reader.Refused ? null : read;
    }

    public static IReadOnlyList<RuleDto> Write(IReadOnlyList<ProgramRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.Select(rule => new RuleDto { Name = rule.Name, Body = Write(rule.Body) }).ToList();
    }

    private static IReadOnlyList<RuleStepDto> Write(IReadOnlyList<RuleStep> steps) => steps.Select(Write).ToList();

    private static RuleStepDto Write(RuleStep step) => step switch
    {
        Branch branch => Write(branch.If) with { Then = Write(branch.Then), Else = branch.Else is { } steps ? Write(steps) : null },
        SetJob job => Sized(new RuleStepDto { Job = Product, Item = job.Product.Value }, job.Size),
        TakeOrderedWork work => Sized(new RuleStepDto { Job = OrderedWork }, work.Size),
        LoadJob { Item: { } item } => new RuleStepDto { Load = ItemWord, Item = item.Value },
        LoadJob => new RuleStepDto { Load = JobNeeds },
        UnloadThis => new RuleStepDto { Unload = This },
        SetTarget target => new RuleStepDto { Target = target.Kind.Value, Stages = target.Stages.Select(Write).ToList() },
        DropTarget => new RuleStepDto { Drop = TargetWord },
        SetTactics tactics => new RuleStepDto { Tactics = tactics.Tactic.Value, Percent = tactics.RangePercent },
        WhereNumber where => new RuleStepDto { Where = where.Property, Compare = Name(Compares, where.Compare), Amount = where.Amount },
        WhereTag tag => new RuleStepDto { Where = tag.Property, Compare = Name(Compares, tag.Compare), Tag = tag.Value },
        SortBy sort => new RuleStepDto { Sort = sort.Property, Order = Name(Orders, sort.Order) },
        ReturnToCraft => new RuleStepDto { Return = Craft },
        ExitProgram => new RuleStepDto { Exit = Here },
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, "A step with no written form."),
    };

    private static RuleStepDto Write(RuleCondition condition) => condition switch
    {
        FactHolds fact => new RuleStepDto { If = Name(Facts, fact.Fact) },
        NeedIs need => new RuleStepDto { If = Need, Item = need.Item.Value, Compare = Name(Compares, need.Compare), Amount = need.Amount },
        StockIs stock => new RuleStepDto { If = Stock, Item = stock.Item.Value, Compare = Name(Compares, stock.Compare), Amount = stock.Amount },
        StockCovers covers => new RuleStepDto { If = StockFor, Item = covers.Item.Value, Runs = covers.Runs },
        StorageFillIs fill => new RuleStepDto { If = StorageFill, Compare = Name(Compares, fill.Compare), Percent = fill.Percent },
        CargoFillIs cargo => new RuleStepDto { If = CargoFill, Compare = Name(Compares, cargo.Compare), Percent = cargo.Percent },
        ArmourIs armour => new RuleStepDto { If = Armour, Compare = Name(Compares, armour.Compare), Percent = armour.Percent },
        TargetDistanceIs far => new RuleStepDto { If = TargetDistance, Compare = Name(Compares, far.Compare), Amount = far.Amount },
        AnyMatches any => new RuleStepDto { If = Any, Kind = any.Kind.Value, Stages = any.Where.Select(Write).ToList() },
        _ => throw new ArgumentOutOfRangeException(nameof(condition), condition, "A condition with no written form."),
    };

    private static RuleStepDto Sized(RuleStepDto step, JobSize size) =>
        step with
        {
            Size = Name(Sizes, size.Kind),
            FullRuns = size is { Kind: not SizeKind.All, Unit: SizeUnit.FullRuns } ? size.Number : null,
            Amount = size is { Kind: not SizeKind.All, Unit: SizeUnit.Amount } ? size.Number : null,
        };

    private static string Name<T>((string Name, T Value)[] words, T value) where T : struct, Enum =>
        words.First(w => EqualityComparer<T>.Default.Equals(w.Value, value)).Name;

    /// <summary>
    /// Reads one program, reporting as it goes. A class, so that "was anything refused" is asked of one place: a list leaves out
    /// what was refused in it and says no more, since <see cref="ProgramJson.Read"/> gives nothing of such a program.
    /// </summary>
    private sealed class Reader(Action<string, string> report)
    {
        public bool Refused { get; private set; }

        public void Refuse(string path, string message)
        {
            Refused = true;
            report(path, message);
        }

        public ProgramRule Rule(RuleDto rule, string at)
        {
            if (rule.Name is null)
            {
                Refuse($"{at}.{ProgramPath.Name}", "is required.");
            }

            return new ProgramRule(rule.Name ?? string.Empty, Steps(rule.Body, ProgramPath.List(at, ProgramPath.Body)));
        }

        private IReadOnlyList<RuleStep> Steps(IReadOnlyList<RuleStepDto>? steps, string at)
        {
            if (steps is null)
            {
                Refuse(at, "is required.");
                return Array.Empty<RuleStep>();
            }

            return steps.Select((step, i) => Step(step, ProgramPath.At(at, i))).OfType<RuleStep>().ToList();
        }

        /// <summary>
        /// The verbs a step may name. Asked by a step, which names one, and by a stage, which names none, so that a verb added
        /// here is refused in a stage too.
        /// </summary>
        private static (string Name, object? Value)[] Verbs(RuleStepDto dto) => new (string, object?)[]
        {
            ("if", dto.If), ("job", dto.Job), ("load", dto.Load), ("unload", dto.Unload), ("target", dto.Target),
            ("drop", dto.Drop), ("tactics", dto.Tactics), ("return", dto.Return), ("exit", dto.Exit),
        };

        private RuleStep? Step(RuleStepDto dto, string at)
        {
            var verbs = Verbs(dto).Where(v => v.Value is not null).Select(v => v.Name).ToList();
            if (verbs.Count == 0 && (dto.Where ?? dto.Sort) is not null)
            {
                Refuse(at, "is a where or a sort, which stands in the stages of a target or of an if any.");
                return null;
            }

            if (verbs.Count != 1)
            {
                Refuse(at, verbs.Count == 0
                    ? "names no verb; a step is one of if, job, load, unload, target, drop, tactics, return or exit."
                    : $"names {string.Join(" and ", verbs)}; a step is exactly one of if, job, load, unload, target, drop, tactics, return or exit.");
                return null;
            }

            if (verbs[0] != "if")
            {
                Stray(dto.Then, $"{at}.then", "only an if has then.");
                Stray(dto.Else, $"{at}.else", "only an if has else.");
            }

            return verbs[0] switch
            {
                "if" => If(dto, at),
                "job" => Job(dto, at),
                "load" => Load(dto, at),
                "target" => Target(dto, at),
                "drop" => OneWord(dto, at, "drop", dto.Drop, TargetWord, "nothing to drop", new DropTarget()),
                "tactics" => Tactics(dto, at),
                "return" => OneWord(dto, at, "return", dto.Return, Craft, "nowhere to return to", new ReturnToCraft()),
                "exit" => OneWord(dto, at, "exit", dto.Exit, Here, "no exit", new ExitProgram()),
                _ => OneWord(dto, at, "unload", dto.Unload, This, "nothing to unload", new UnloadThis()),
            };
        }

        private Branch? If(RuleStepDto dto, string at)
        {
            var condition = Condition(dto, at);
            var then = Steps(dto.Then, ProgramPath.List(at, ProgramPath.Then));
            var otherwise = dto.Else is null ? null : Steps(dto.Else, ProgramPath.List(at, ProgramPath.Else));
            return condition is null ? null : new Branch(condition, then, otherwise);
        }

        private RuleCondition? Condition(RuleStepDto dto, string at)
        {
            switch (dto.If)
            {
                case Need or Stock:
                    Only(dto, at, dto.If, "item", "compare", "amount");
                    return Item(dto, at) is { } item && Compare(dto, at) is { } compare && Number(dto.Amount, $"{at}.amount") is { } amount
                        ? dto.If == Need ? new NeedIs(item, compare, amount) : new StockIs(item, compare, amount)
                        : null;
                case StockFor:
                    Only(dto, at, dto.If, "item", "runs");
                    return Item(dto, at) is { } from && Whole(dto.Runs, $"{at}.runs") is { } runs ? new StockCovers(from, runs) : null;
                case StorageFill or CargoFill or Armour:
                    Only(dto, at, dto.If, "compare", "percent");
                    return Compare(dto, at) is { } full && Whole(dto.Percent, $"{at}.percent") is { } percent
                        ? dto.If switch
                        {
                            StorageFill => new StorageFillIs(full, percent),
                            CargoFill => new CargoFillIs(full, percent),
                            _ => new ArmourIs(full, percent),
                        }
                        : null;
                case TargetDistance:
                    Only(dto, at, dto.If, "compare", "amount");
                    return Compare(dto, at) is { } far && Number(dto.Amount, $"{at}.amount") is { } metres ? new TargetDistanceIs(far, metres) : null;
                case Any:
                    Only(dto, at, dto.If, "kind", "stages");
                    var where = Stages(dto, at);
                    if (!string.IsNullOrEmpty(dto.Kind))
                    {
                        return new AnyMatches(new TargetKindId(dto.Kind), where);
                    }

                    Refuse($"{at}.kind", "is required: the kind of thing there may be any of.");
                    return null;
                default:
                    foreach (var (name, fact) in Facts)
                    {
                        if (name == dto.If)
                        {
                            Only(dto, at, name);
                            return new FactHolds(fact);
                        }
                    }

                    Refuse($"{at}.if", $"'{dto.If}' is no condition; it is one of {List(Facts.Select(f => f.Name).Concat(new[] { Need, Stock, StockFor, StorageFill, CargoFill, Armour, TargetDistance, Any }))}.");
                    return null;
            }
        }

        private RuleStep? Job(RuleStepDto dto, string at)
        {
            if (dto.Job is not (Product or OrderedWork))
            {
                Refuse($"{at}.job", $"'{dto.Job}' is no job; it is one of {List(new[] { Product, OrderedWork })}.");
                return null;
            }

            var product = dto.Job == Product;
            var kind = Word(Sizes, dto.Size, $"{at}.size");
            var numbered = kind != SizeKind.All;
            var item = product ? Item(dto, at) : null;

            // One number in one of two units. Both would leave which counts to whoever reads it, so the second is refused.
            var unit = dto.Amount is not null && dto.FullRuns is null ? SizeUnit.Amount : SizeUnit.FullRuns;
            var field = unit == SizeUnit.Amount ? "amount" : "fullRuns";
            Only(dto, at, dto.Job, new[] { "size", product ? "item" : null, numbered ? field : null }.OfType<string>().ToArray());
            var number = !numbered ? 0 : Number(unit == SizeUnit.Amount ? dto.Amount : dto.FullRuns, $"{at}.{field}");
            if (kind is not { } known || number is not { } count || (product && item is null))
            {
                return null;
            }

            var size = new JobSize(known, unit, count);
            return item is { } made ? new SetJob(made, size) : new TakeOrderedWork(size);
        }

        private RuleStep? Load(RuleStepDto dto, string at)
        {
            switch (dto.Load)
            {
                case JobNeeds:
                    Only(dto, at, dto.Load);
                    return new LoadJob(null);
                case ItemWord:
                    Only(dto, at, dto.Load, "item");
                    return Item(dto, at) is { } item ? new LoadJob(item) : null;
                default:
                    Refuse($"{at}.load", $"'{dto.Load}' is nothing to load; it is one of {List(new[] { JobNeeds, ItemWord })}.");
                    return null;
            }
        }

        /// <summary>A step whose verb takes one word and nothing else. <paramref name="wrong"/> is what any other word <paramref name="said"/> is.</summary>
        private RuleStep? OneWord(RuleStepDto dto, string at, string verb, string? said, string word, string wrong, RuleStep step)
        {
            Only(dto, at, verb);
            if (said == word)
            {
                return step;
            }

            Refuse($"{at}.{verb}", $"'{said}' is {wrong}; it is '{word}'.");
            return null;
        }

        /// <summary>
        /// <c>target</c> names a kind and lists its stages, none when absent; which kinds there are, and what each
        /// stage may ask of one, is <see cref="ProgramCheck"/>'s to say, since only the catalog knows.
        /// </summary>
        private RuleStep? Target(RuleStepDto dto, string at)
        {
            Only(dto, at, "target", "stages");
            if (string.IsNullOrEmpty(dto.Target))
            {
                Refuse($"{at}.target", "is required: the kind of thing to target.");
                return null;
            }

            return new SetTarget(new TargetKindId(dto.Target), Stages(dto, at));
        }

        private IReadOnlyList<TargetStage> Stages(RuleStepDto dto, string at)
        {
            var list = ProgramPath.List(at, ProgramPath.Stages);
            return (dto.Stages ?? Array.Empty<RuleStepDto>()).Select((stage, i) => Stage(stage, ProgramPath.At(list, i))).OfType<TargetStage>().ToList();
        }

        /// <summary>
        /// <c>tactics</c> names a tactic, and may give the <c>percent</c> of the weapon's best range to fly it at; which there are, whose programs may set
        /// it and which take a percent is <see cref="ProgramCheck"/>'s to say.
        /// </summary>
        private RuleStep? Tactics(RuleStepDto dto, string at)
        {
            Only(dto, at, "tactics", "percent");
            if (!string.IsNullOrEmpty(dto.Tactics))
            {
                return dto.Percent is null ? new SetTactics(new TacticId(dto.Tactics))
                    : Whole(dto.Percent, $"{at}.percent") is { } percent ? new SetTactics(new TacticId(dto.Tactics), percent) : null;
            }

            Refuse($"{at}.tactics", "is required: the tactic to fly.");
            return null;
        }

        /// <summary>One stage: exactly one of <c>where</c> and <c>sort</c>, and nothing a step of a rule says.</summary>
        private TargetStage? Stage(RuleStepDto dto, string at)
        {
            foreach (var (name, value) in Verbs(dto).Concat(new (string, object?)[] { ("then", dto.Then), ("else", dto.Else), ("stages", dto.Stages) }))
            {
                Stray(value, $"{at}.{name}", "a stage is a where or a sort, and says nothing else.");
            }

            if ((dto.Where is null) == (dto.Sort is null))
            {
                Refuse(at, dto.Where is null ? "names no stage; a stage is where or sort." : "names where and sort; a stage is exactly one.");
                return null;
            }

            if (dto.Sort is { } sorted)
            {
                Only(dto, at, "sort", "sort", "order");
                return Word(Orders, dto.Order, $"{at}.order") is { } order ? new SortBy(sorted, order) : null;
            }

            var tagged = dto.Tag is not null;
            Only(dto, at, "where", "where", "compare", tagged ? "tag" : "amount");
            var compare = Compare(dto, at);
            if (tagged)
            {
                return compare is { } by ? new WhereTag(dto.Where!, by, dto.Tag!) : null;
            }

            return compare is { } than && Number(dto.Amount, $"{at}.amount") is { } amount ? new WhereNumber(dto.Where!, than, amount) : null;
        }

        private void Only(RuleStepDto dto, string at, string word, params string[] fields)
        {
            foreach (var (name, value) in new (string, object?)[]
                     {
                         ("item", dto.Item), ("compare", dto.Compare), ("amount", dto.Amount),
                         ("size", dto.Size), ("fullRuns", dto.FullRuns), ("runs", dto.Runs), ("percent", dto.Percent),
                         ("where", dto.Where), ("sort", dto.Sort), ("order", dto.Order), ("tag", dto.Tag), ("kind", dto.Kind), ("stages", dto.Stages),
                     })
            {
                if (!fields.Contains(name))
                {
                    Stray(value, $"{at}.{name}", $"{word} has no {name}.");
                }
            }
        }

        private void Stray(object? value, string path, string message)
        {
            if (value is not null)
            {
                Refuse(path, message);
            }
        }

        private ItemId? Item(RuleStepDto dto, string at)
        {
            if (!string.IsNullOrEmpty(dto.Item))
            {
                return new ItemId(dto.Item);
            }

            Refuse($"{at}.item", "is required.");
            return null;
        }

        private Comparison? Compare(RuleStepDto dto, string at) => Word(Compares, dto.Compare, $"{at}.compare");

        private long? Number(long? value, string path)
        {
            if (value is null)
            {
                Refuse(path, "is required.");
            }

            return value;
        }

        private int? Whole(long? value, string path)
        {
            if (Number(value, path) is not { } number)
            {
                return null;
            }

            if (number is >= int.MinValue and <= int.MaxValue)
            {
                return (int)number;
            }

            Refuse(path, $"is {number}, which is out of range.");
            return null;
        }

        private T? Word<T>((string Name, T Value)[] words, string? word, string path) where T : struct, Enum
        {
            foreach (var (name, value) in words)
            {
                if (name == word)
                {
                    return value;
                }
            }

            Refuse(path, word is null ? "is required." : $"'{word}' is not one of {List(words.Select(w => w.Name))}.");
            return null;
        }

        private static string List(IEnumerable<string> names) => string.Join(", ", names);
    }
}
