using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.ShellModel.Programs;

/// <summary>
/// One block the player can drop into a program: its cap (<c>IF</c>, <c>JOB</c>, <c>LOAD</c>, <c>UNLOAD</c>), the
/// rest of its words with what is picked in brackets, the one kind of rule that takes it or null for every kind
/// its facility has, and the step that is dropped. A question is the <c>if</c> that asks it with nothing under it:
/// a block of its own shape for one would leave every place that drops it to build the same <c>if</c>.
/// </summary>
public sealed record ProgramBlock(string Words, RuleKind? Kind, RuleStep Step)
{
    public string Keyword => ProgramBlocks.Keyword(Step);
}

/// <summary>What a control on a block picks.</summary>
public enum SlotUse
{
    Item,
    Comparison,
    Amount,
    Batches,
    Percent,
    Size,

    /// <summary>Which rock a target takes: nearest or farthest.</summary>
    Rock,

    /// <summary>Whether a target filters by locks: the toggle that shows or hides the two controls after it.</summary>
    Filter,

    /// <summary>How many other bots' locks a target compares with, 0 to <see cref="ProgramCheck.MostLocks"/>.</summary>
    Locks,
}

/// <summary>One thing a list offers: what it is stored as, and what the player reads.</summary>
public sealed record SlotOption(string Id, string Label);

/// <summary>
/// One control on a block. A list when <paramref name="Options"/> has any, of which <paramref name="Value"/> is
/// the one picked, and otherwise the whole number <paramref name="Number"/> between <paramref name="Min"/> and
/// <paramref name="Max"/>, in <paramref name="Unit"/>. <paramref name="Lead"/> and <paramref name="Trail"/> are
/// the words either side, so a block reads as its line of the program's text does.
/// </summary>
public sealed record BlockSlot(
    SlotUse Use, string Lead, string Trail, string Value, long Number, long Min, long Max, string? Unit, IReadOnlyList<SlotOption> Options);

/// <summary>
/// The blocks each type of facility, or of bot, has, and the controls on each (facility programs spec, Decisions 6 and
/// 9; mining bot programs spec, Decision 7).
/// Written from what <see cref="ProgramCheck"/> allows, so the screen offers nothing the vessel would refuse, and
/// each control is found by its place among <see cref="Uses"/>, which reading and changing both go by: two lists
/// of a block's controls would one day put a number where a product was picked.
/// </summary>
public static class ProgramBlocks
{
    private static readonly IReadOnlyList<SlotOption> NoOptions = Array.Empty<SlotOption>();

    private static readonly IReadOnlyList<SlotOption> Comparisons =
        Enum.GetValues<Comparison>().Select(c => new SlotOption(c.ToString(), RuleText.Symbol(c))).ToList();

    private static readonly IReadOnlyList<SlotOption> Rocks =
        Enum.GetValues<RockSelector>().Select(r => new SlotOption(r.ToString(), r.ToString().ToLowerInvariant())).ToList();

    /// <summary>The filter's toggle: off, or on with the comparison and count after it.</summary>
    private static readonly IReadOnlyList<SlotOption> Filters = new[] { new SlotOption(NoFilter, "any rock"), new SlotOption(LocksOn, "with locks") };

    private const string NoFilter = "None";
    private const string LocksOn = "Locks";

    /// <summary>
    /// The blocks for a type of facility or bot, questions first, each filled in with values that can run. A bot is
    /// offered its own three questions and two actions and nothing of a facility's, which the kernel would refuse.
    /// </summary>
    public static IReadOnlyList<ProgramBlock> For(ProgramFor program, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        if (program.IsBot)
        {
            return new[]
            {
                new ProgramBlock("this has no target", null, Asking(Fact.HasNoTarget)),
                new ProgramBlock("this carries cargo", null, Asking(Fact.CarriesCargo)),
                new ProgramBlock("this is at the craft", null, Asking(Fact.AtCraft)),
                new ProgramBlock("= [nearest|farthest] rock [with locks [cmp] [n]]", RuleKind.Target, new SetTarget(RockSelector.Nearest, null)),
                new ProgramBlock("to craft", RuleKind.Return, new ReturnToCraft()),
            };
        }

        var type = program.Facility!.Value;
        var blocks = new List<ProgramBlock>();
        var kinds = ProgramCheck.Rules(type);
        var makes = Products(type, snapshot, catalog);
        var takes = Inputs(type, snapshot, catalog);
        var stored = Stored(catalog);

        Ask("this has no job", new FactHolds(Fact.HasNoJob));
        Ask("this has ordered work", new FactHolds(Fact.HasOrderedWork));
        if (makes.Count > 0)
        {
            Ask("need [item]", new NeedIs(makes[0], Comparison.GreaterThan, 0));
        }

        Ask("job needs material", new FactHolds(Fact.JobNeedsMaterial));
        Ask("job is ordered work", new FactHolds(Fact.JobIsOrderedWork));
        if (takes.Count > 0)
        {
            Ask("storage has [item] for [n] batches", new StockCovers(takes[0], 1));
        }

        if (stored.Count > 0)
        {
            Ask("storage has [item]", new StockIs(stored[0], Comparison.GreaterThan, 0));
        }

        Ask("storage is [n] % full", new StorageFillIs(Comparison.LessThan, 80));
        if (makes.Count > 0)
        {
            Do("= [product], [size]", new SetJob(makes[0], new JobSize(SizeKind.UpToNeed, 1)));
        }

        Do("= next ordered work, [size]", new TakeOrderedWork(new JobSize(SizeKind.Batches, 1)));
        Do("what job needs", new LoadJob(null));
        if (takes.Count > 0)
        {
            Do("[item] for job", new LoadJob(takes[0]));
        }

        Do("this", new UnloadThis());
        return blocks;

        void Ask(string words, RuleCondition condition)
        {
            var fits = kinds.Where(k => ProgramCheck.Fits(condition, k)).ToList();
            if (fits.Count > 0)
            {
                blocks.Add(new ProgramBlock(words, fits.Count == kinds.Count ? null : fits[0], new Branch(condition, Array.Empty<RuleStep>(), null)));
            }
        }

        void Do(string words, RuleStep step)
        {
            if (ProgramCheck.RuleOf(step) is { } kind && kinds.Contains(kind))
            {
                blocks.Add(new ProgramBlock(words, kind, step));
            }
        }
    }

    private static Branch Asking(Fact fact) => new(new FactHolds(fact), Array.Empty<RuleStep>(), null);

    /// <summary>The cap of a step's block.</summary>
    public static string Keyword(RuleStep step) => ProgramCheck.RuleOf(step) is { } kind ? RuleText.Word(kind) : "IF";

    /// <summary>The words after the cap of a block with no controls, and empty for one whose controls carry them.</summary>
    public static string Plain(RuleStep step, ContentCatalog catalog) => step switch
    {
        Branch { If: FactHolds fact } => RuleText.Words(fact, catalog),
        LoadJob { Item: null } => "what job needs",
        UnloadThis => "this",
        ReturnToCraft => "to craft",
        _ => string.Empty,
    };

    /// <summary>The controls of a step, an <c>if</c>'s being its question's, in the order they are read.</summary>
    public static IReadOnlyList<BlockSlot> Slots(RuleStep step, ProgramFor program, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);

        // Only a facility's steps name its products and inputs; a bot's never reach the lines that ask.
        var type = program.Facility ?? default;
        return Uses(step).Select(use => (step, use) switch
        {
            (SetTarget target, SlotUse.Rock) =>
                new BlockSlot(use, "=", "rock", target.Selector.ToString(), 0, 0, 0, null, Rocks),
            (SetTarget target, SlotUse.Filter) =>
                new BlockSlot(use, "", "", target.Locks is null ? NoFilter : LocksOn, 0, 0, 0, null, Filters),
            (SetTarget { Locks: { } locks }, SlotUse.Comparison) => Compare("", locks.Compare),
            (SetTarget { Locks: { } locks }, _) =>
                new BlockSlot(use, "", "", "", locks.Count, 0, ProgramCheck.MostLocks, null, NoOptions),
            (Branch { If: NeedIs need }, SlotUse.Item) => Item("need", "", need.Item, Products(type, snapshot, catalog)),
            (Branch { If: NeedIs need }, SlotUse.Comparison) => Compare("", need.Compare),
            (Branch { If: NeedIs need }, _) => Amount(need.Item, need.Amount),
            (Branch { If: StockIs stock }, SlotUse.Item) => Item("storage has", "", stock.Item, Stored(catalog)),
            (Branch { If: StockIs stock }, SlotUse.Comparison) => Compare("", stock.Compare),
            (Branch { If: StockIs stock }, _) => Amount(stock.Item, stock.Amount),
            (Branch { If: StockCovers covers }, SlotUse.Item) => Item("storage has", "", covers.Item, Inputs(type, snapshot, catalog)),
            (Branch { If: StockCovers covers }, _) => Batches("for", covers.Batches == 1 ? "batch" : "batches", covers.Batches),
            (Branch { If: StorageFillIs fill }, SlotUse.Comparison) => Compare("storage is", fill.Compare),
            (Branch { If: StorageFillIs fill }, _) =>
                new BlockSlot(use, "", "% full", "", fill.Percent, 0, ProgramCheck.MostPercent, null, NoOptions),
            (SetJob job, SlotUse.Item) => Item("=", ",", job.Product, Products(type, snapshot, catalog)),
            (SetJob job, SlotUse.Size) => Size("", job.Size, SizeKind.UpToNeed),
            (SetJob job, _) => Batches("", job.Size.Kind == SizeKind.UpToNeed ? ")" : "", job.Size.Batches),
            (TakeOrderedWork work, SlotUse.Size) => Size("= next ordered work,", work.Size, SizeKind.All),
            (TakeOrderedWork work, _) => Batches("", "", work.Size.Batches),
            (LoadJob { Item: { } item }, _) => Item("", "for job", item, Inputs(type, snapshot, catalog)),
            _ => throw new InvalidOperationException($"No control picks the {use} of {step}."),
        }).ToList();

        // What a program already names is offered even when nothing new may name it, such as a product whose recipe
        // is locked in this campaign: a list without it would show the player another item than the program has.
        BlockSlot Item(string lead, string trail, ItemId value, IReadOnlyList<ItemId> offered) => new(
            SlotUse.Item, lead, trail, value.Value, 0, 0, 0, null,
            (offered.Contains(value) ? offered : offered.Prepend(value)).Select(i => new SlotOption(i.Value, RuleText.Name(i, catalog))).ToList());

        BlockSlot Amount(ItemId item, long milliUnits) => new(
            SlotUse.Amount, "", "", "", milliUnits / Units.MilliPerUnit, 0, ProgramCheck.MostAmount / Units.MilliPerUnit,
            catalog.Item(item)?.Unit == ItemUnit.Kilogram ? "kg" : null, NoOptions);

        static BlockSlot Compare(string lead, Comparison value) =>
            new(SlotUse.Comparison, lead, "", value.ToString(), 0, 0, 0, null, Comparisons);

        static BlockSlot Batches(string lead, string trail, int value) =>
            new(SlotUse.Batches, lead, trail, "", value, 1, ProgramCheck.MostBatches, null, NoOptions);

        static BlockSlot Size(string lead, JobSize size, SizeKind other) => new(
            SlotUse.Size, lead, "", size.Kind.ToString(), 0, 0, 0, null,
            new[] { SizeKind.Batches, other }.Select(k => new SlotOption(k.ToString(), SizeWords(k))).ToList());
    }

    /// <summary>
    /// The step with one control changed: to <paramref name="value"/> for a list, or to <paramref name="number"/>,
    /// brought into the control's range, for a number. Amounts are in whole units, as the player sees them.
    /// </summary>
    public static RuleStep With(RuleStep step, int slot, string? value, long number)
    {
        var use = Uses(step)[slot];
        return step switch
        {
            Branch branch => branch with { If = Asked(branch.If) },
            SetJob job when use == SlotUse.Item => job with { Product = Picked() },
            SetJob job => job with { Size = Sized(job.Size) },
            TakeOrderedWork work => work with { Size = Sized(work.Size) },
            LoadJob load => load with { Item = Picked() },
            SetTarget target => Targeted(target),
            _ => throw new InvalidOperationException($"{step} has no controls."),
        };

        // The filter's toggle keeps a filter's numbers while it is on, and starts one at "nobody else is here".
        SetTarget Targeted(SetTarget target) => use switch
        {
            SlotUse.Rock => target with { Selector = Enum.Parse<RockSelector>(value ?? throw new ArgumentNullException(nameof(value))) },
            SlotUse.Filter => target with
            {
                Locks = value == LocksOn ? target.Locks ?? new LocksFilter(Comparison.LessThan, 1) : null,
            },
            SlotUse.Comparison => target with { Locks = target.Locks!.Value with { Compare = Compared() } },
            _ => target with { Locks = target.Locks!.Value with { Count = (int)Math.Clamp(number, 0, ProgramCheck.MostLocks) } },
        };

        RuleCondition Asked(RuleCondition condition) => (condition, use) switch
        {
            (NeedIs need, SlotUse.Item) => need with { Item = Picked() },
            (NeedIs need, SlotUse.Comparison) => need with { Compare = Compared() },
            (NeedIs need, _) => need with { Amount = MilliUnits() },
            (StockIs stock, SlotUse.Item) => stock with { Item = Picked() },
            (StockIs stock, SlotUse.Comparison) => stock with { Compare = Compared() },
            (StockIs stock, _) => stock with { Amount = MilliUnits() },
            (StockCovers covers, SlotUse.Item) => covers with { Item = Picked() },
            (StockCovers covers, _) => covers with { Batches = Batches() },
            (StorageFillIs fill, SlotUse.Comparison) => fill with { Compare = Compared() },
            (StorageFillIs fill, _) => fill with { Percent = (int)Math.Clamp(number, 0, ProgramCheck.MostPercent) },
            _ => throw new InvalidOperationException($"{condition} has no controls."),
        };

        ItemId Picked() => new(value ?? throw new ArgumentNullException(nameof(value)));
        Comparison Compared() => Enum.Parse<Comparison>(value ?? throw new ArgumentNullException(nameof(value)));
        long MilliUnits() => Math.Clamp(number, 0, ProgramCheck.MostAmount / Units.MilliPerUnit) * Units.MilliPerUnit;
        int Batches() => (int)Math.Clamp(number, 1, ProgramCheck.MostBatches);

        JobSize Sized(JobSize size)
        {
            if (use == SlotUse.Batches)
            {
                return size with { Batches = Batches() };
            }

            // "all" has no number, so one picked after it starts at the least there is.
            var kind = Enum.Parse<SizeKind>(value ?? throw new ArgumentNullException(nameof(value)));
            return new JobSize(kind, kind == SizeKind.All ? 0 : Math.Max(1, size.Batches));
        }
    }

    /// <summary>What each control of a step picks, in the order they are read.</summary>
    private static IReadOnlyList<SlotUse> Uses(RuleStep step) => step switch
    {
        Branch { If: NeedIs or StockIs } => new[] { SlotUse.Item, SlotUse.Comparison, SlotUse.Amount },
        Branch { If: StockCovers } => new[] { SlotUse.Item, SlotUse.Batches },
        Branch { If: StorageFillIs } => new[] { SlotUse.Comparison, SlotUse.Percent },
        SetJob => new[] { SlotUse.Item, SlotUse.Size, SlotUse.Batches },
        TakeOrderedWork { Size.Kind: SizeKind.All } => new[] { SlotUse.Size },
        TakeOrderedWork => new[] { SlotUse.Size, SlotUse.Batches },
        LoadJob { Item: not null } => new[] { SlotUse.Item },
        SetTarget { Locks: null } => new[] { SlotUse.Rock, SlotUse.Filter },
        SetTarget => new[] { SlotUse.Rock, SlotUse.Filter, SlotUse.Comparison, SlotUse.Locks },
        _ => Array.Empty<SlotUse>(),
    };

    /// <summary>How a size is picked, with its number, if it has one, in the control after it.</summary>
    private static string SizeWords(SizeKind kind) => kind switch
    {
        SizeKind.Batches => "exactly",
        SizeKind.UpToNeed => "min(need,",
        SizeKind.All => "all",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A job's size with no words."),
    };

    private static IReadOnlyList<ItemId> Products(FacilityType type, WorldSnapshot snapshot, ContentCatalog catalog) =>
        ProgramCheck.Products(type, catalog.Items, Unlocked(snapshot, catalog));

    private static IReadOnlyList<ItemId> Inputs(FacilityType type, WorldSnapshot snapshot, ContentCatalog catalog) =>
        ProgramCheck.Inputs(type, catalog.Items, Unlocked(snapshot, catalog));

    /// <summary>What Resource Storage can hold, which is everything but a bot.</summary>
    private static IReadOnlyList<ItemId> Stored(ContentCatalog catalog) => catalog.Items.Where(i => !i.Bot).Select(i => i.Id).ToList();

    private static IReadOnlyList<SchematicDefinition> Unlocked(WorldSnapshot snapshot, ContentCatalog catalog) =>
        catalog.Schematics.All.Where(s => snapshot.UnlockedRecipes.Contains(s.Id)).ToList();
}
