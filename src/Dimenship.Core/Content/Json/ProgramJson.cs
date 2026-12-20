using System.Text.Json.Serialization;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content.Json;

/// <summary>One rule, as written: its kind (<c>job</c>, <c>load</c> or <c>unload</c>) and its steps.</summary>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RuleDto
{
    public string? Rule { get; init; }

    public IReadOnlyList<RuleStepDto>? Body { get; init; }
}

/// <summary>
/// One step, as written: exactly one verb, <c>if</c> (with <c>then</c> and an optional <c>else</c>),
/// <c>job</c>, <c>load</c> or <c>unload</c>, and the operands that verb's word takes.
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
    public string? Return { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Item { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Compare { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? Amount { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Size { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? Batches { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? Percent { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public long? Locks { get; init; }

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
    private static readonly (string Name, RuleKind Value)[] Kinds =
        { ("job", RuleKind.Job), ("load", RuleKind.Load), ("unload", RuleKind.Unload), ("target", RuleKind.Target), ("return", RuleKind.Return) };

    private static readonly (string Name, Fact Value)[] Facts =
    {
        ("no_job", Fact.HasNoJob), ("ordered_work", Fact.HasOrderedWork),
        ("job_needs_material", Fact.JobNeedsMaterial), ("job_is_ordered_work", Fact.JobIsOrderedWork),
        ("no_target", Fact.HasNoTarget), ("carries_cargo", Fact.CarriesCargo), ("at_craft", Fact.AtCraft),
    };

    private static readonly (string Name, RockSelector Value)[] Selectors =
        { ("nearest", RockSelector.Nearest), ("farthest", RockSelector.Farthest) };

    private static readonly (string Name, SizeKind Value)[] Sizes =
        { ("batches", SizeKind.Batches), ("up_to_need", SizeKind.UpToNeed), ("all", SizeKind.All) };

    private static readonly (string Name, Comparison Value)[] Compares =
        Enum.GetValues<Comparison>().Select(c => (RuleText.Symbol(c), c)).ToArray();

    private const string Need = "need";
    private const string Stock = "stock";
    private const string StockFor = "stock_for";
    private const string StorageFill = "storage_fill";
    private const string Product = "product";
    private const string OrderedWork = "ordered_work";
    private const string JobNeeds = "job_needs";
    private const string ItemWord = "item";
    private const string This = "this";
    private const string Craft = "craft";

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
        return reader.Refused ? null : read.OfType<ProgramRule>().ToList();
    }

    public static IReadOnlyList<RuleDto> Write(IReadOnlyList<ProgramRule> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        return rules.Select(rule => new RuleDto { Rule = Name(Kinds, rule.Kind), Body = Write(rule.Body) }).ToList();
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
        SetTarget target => new RuleStepDto
        {
            Target = Name(Selectors, target.Selector),
            Compare = target.Locks is { } filter ? Name(Compares, filter.Compare) : null,
            Locks = target.Locks?.Count,
        },
        ReturnToCraft => new RuleStepDto { Return = Craft },
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, "A step with no written form."),
    };

    private static RuleStepDto Write(RuleCondition condition) => condition switch
    {
        FactHolds fact => new RuleStepDto { If = Name(Facts, fact.Fact) },
        NeedIs need => new RuleStepDto { If = Need, Item = need.Item.Value, Compare = Name(Compares, need.Compare), Amount = need.Amount },
        StockIs stock => new RuleStepDto { If = Stock, Item = stock.Item.Value, Compare = Name(Compares, stock.Compare), Amount = stock.Amount },
        StockCovers covers => new RuleStepDto { If = StockFor, Item = covers.Item.Value, Batches = covers.Batches },
        StorageFillIs fill => new RuleStepDto { If = StorageFill, Compare = Name(Compares, fill.Compare), Percent = fill.Percent },
        _ => throw new ArgumentOutOfRangeException(nameof(condition), condition, "A condition with no written form."),
    };

    private static RuleStepDto Sized(RuleStepDto step, JobSize size) =>
        step with { Size = Name(Sizes, size.Kind), Batches = size.Kind == SizeKind.All ? null : size.Batches };

    private static string Name<T>((string Name, T Value)[] words, T value) where T : struct, Enum =>
        words.First(w => EqualityComparer<T>.Default.Equals(w.Value, value)).Name;

    /// <summary>Reads one program, reporting as it goes. A class, so that "was anything refused" is asked of one place.</summary>
    private sealed class Reader(Action<string, string> report)
    {
        public bool Refused { get; private set; }

        public void Refuse(string path, string message)
        {
            Refused = true;
            report(path, message);
        }

        public ProgramRule? Rule(RuleDto rule, string at)
        {
            var kind = Word(Kinds, rule.Rule, $"{at}.rule");
            var body = Steps(rule.Body, ProgramPath.List(at, ProgramPath.Body));
            return kind is { } of && body is not null ? new ProgramRule(of, body) : null;
        }

        private IReadOnlyList<RuleStep>? Steps(IReadOnlyList<RuleStepDto>? steps, string at)
        {
            if (steps is null)
            {
                Refuse(at, "is required.");
                return null;
            }

            var read = steps.Select((step, i) => Step(step, ProgramPath.At(at, i))).ToList();
            return read.Contains(null) ? null : read.OfType<RuleStep>().ToList();
        }

        private RuleStep? Step(RuleStepDto dto, string at)
        {
            var verbs = new[] { ("if", dto.If), ("job", dto.Job), ("load", dto.Load), ("unload", dto.Unload), ("target", dto.Target), ("return", dto.Return) }
                .Where(v => v.Item2 is not null)
                .Select(v => v.Item1)
                .ToList();
            if (verbs.Count != 1)
            {
                Refuse(at, verbs.Count == 0
                    ? "names no verb; a step is one of if, job, load, unload, target or return."
                    : $"names {string.Join(" and ", verbs)}; a step is exactly one of if, job, load, unload, target or return.");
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
                "return" => Return(dto, at),
                _ => Unload(dto, at),
            };
        }

        private Branch? If(RuleStepDto dto, string at)
        {
            var condition = Condition(dto, at);
            var then = Steps(dto.Then, ProgramPath.List(at, ProgramPath.Then));
            var otherwise = dto.Else is null ? null : Steps(dto.Else, ProgramPath.List(at, ProgramPath.Else));
            return condition is not null && then is not null && (dto.Else is null || otherwise is not null)
                ? new Branch(condition, then, otherwise)
                : null;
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
                    Only(dto, at, dto.If, "item", "batches");
                    return Item(dto, at) is { } from && Whole(dto.Batches, $"{at}.batches") is { } batches ? new StockCovers(from, batches) : null;
                case StorageFill:
                    Only(dto, at, dto.If, "compare", "percent");
                    return Compare(dto, at) is { } full && Whole(dto.Percent, $"{at}.percent") is { } percent ? new StorageFillIs(full, percent) : null;
                default:
                    foreach (var (name, fact) in Facts)
                    {
                        if (name == dto.If)
                        {
                            Only(dto, at, name);
                            return new FactHolds(fact);
                        }
                    }

                    Refuse($"{at}.if", $"'{dto.If}' is no condition; it is one of {List(Facts.Select(f => f.Name).Concat(new[] { Need, Stock, StockFor, StorageFill }))}.");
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
            Only(dto, at, dto.Job, new[] { "size", product ? "item" : null, numbered ? "batches" : null }.OfType<string>().ToArray());
            var item = product ? Item(dto, at) : null;
            var batches = !numbered ? 0 : Whole(dto.Batches, $"{at}.batches");
            return kind is not { } size || batches is not { } number || (product && item is null) ? null
                : item is { } made ? new SetJob(made, new JobSize(size, number))
                : new TakeOrderedWork(new JobSize(size, number));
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

        private RuleStep? Unload(RuleStepDto dto, string at)
        {
            Only(dto, at, "unload");
            if (dto.Unload == This)
            {
                return new UnloadThis();
            }

            Refuse($"{at}.unload", $"'{dto.Unload}' is nothing to unload; it is '{This}'.");
            return null;
        }

        /// <summary>
        /// Refuses every operand but those named. One beside a word that does not read it would look like part
        /// of the step and change nothing.
        /// </summary>
        private RuleStep? Target(RuleStepDto dto, string at)
        {
            var filtered = dto.Compare is not null || dto.Locks is not null;
            Only(dto, at, "target", filtered ? new[] { "compare", "locks" } : Array.Empty<string>());
            var selector = Word(Selectors, dto.Target, $"{at}.target");
            if (!filtered)
            {
                return selector is { } plain ? new SetTarget(plain, null) : null;
            }

            var compare = Compare(dto, at);
            var count = Whole(dto.Locks, $"{at}.locks");
            return selector is { } chosen && compare is { } by && count is { } n ? new SetTarget(chosen, new LocksFilter(by, n)) : null;
        }

        private RuleStep? Return(RuleStepDto dto, string at)
        {
            Only(dto, at, "return");
            if (dto.Return == Craft)
            {
                return new ReturnToCraft();
            }

            Refuse($"{at}.return", $"'{dto.Return}' is nowhere to return to; it is '{Craft}'.");
            return null;
        }

        private void Only(RuleStepDto dto, string at, string word, params string[] fields)
        {
            foreach (var (name, value) in new (string, object?)[]
                     {
                         ("item", dto.Item), ("compare", dto.Compare), ("amount", dto.Amount),
                         ("size", dto.Size), ("batches", dto.Batches), ("percent", dto.Percent), ("locks", dto.Locks),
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
