using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;

namespace Dimenship.ShellModel.Programs;

/// <summary>
/// One block the player can drop into a program: its cap (<c>IF</c>, <c>JOB</c>, <c>LOAD</c>, <c>UNLOAD</c>), the
/// rest of its words with what is picked in brackets, and the step that is dropped. Any rule of the program takes it: a
/// rule has no kind (named rules spec), and a block the type has no use for is not offered at all. A question is the <c>if</c> that asks it with nothing under it:
/// a block of its own shape for one would leave every place that drops it to build the same <c>if</c>.
/// </summary>
public sealed record ProgramBlock(string Words, RuleStep Step)
{
    public string Keyword => ProgramBlocks.Keyword(Step);
}

/// <summary>What a control on a block picks.</summary>
public enum SlotUse
{
    Item,
    Comparison,
    Amount,

    /// <summary>A count of runs, or the number of a job's size in whichever unit it is said in (<see cref="Unit"/>).</summary>
    Number,

    Percent,
    Size,

    /// <summary>The kind of thing a target takes, of those the bot's item lists (target picker spec, Decision 2).</summary>
    Kind,

    /// <summary>What a stage asks of the thing: the engine's distance and locks, then the kind's own.</summary>
    Property,

    /// <summary>Which end of a sort comes first: low or high.</summary>
    Order,

    /// <summary>The value a tag is compared with, of those its property lists.</summary>
    Tag,

    /// <summary>What the number of a job's size counts: full runs, or the product's own pieces or kilograms.</summary>
    Unit,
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
    SlotUse Use, string Lead, string Trail, string Value, long Number, long Min, long Max, string? Unit, IReadOnlyList<SlotOption> Options)
{
    /// <summary>
    /// What the block's number comes to, after its last control: <c>2 full runs = 32</c>. Apart from <see cref="Trail"/>, since
    /// it changes with every number and a block drawn again for each would lose the arrow being held.
    /// </summary>
    public string Hint { get; init; } = string.Empty;
}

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

    /// <summary>A tag has no order, so it is compared by = and != alone.</summary>
    private static readonly IReadOnlyList<SlotOption> TagComparisons =
        new[] { Comparison.Equal, Comparison.NotEqual }.Select(c => new SlotOption(c.ToString(), RuleText.Symbol(c))).ToList();

    private static readonly IReadOnlyList<SlotOption> Orders = new[]
    {
        new SlotOption(nameof(SortOrder.Low), "low first"), new SlotOption(nameof(SortOrder.High), "high first"),
    };

    /// <summary>
    /// What a fresh target picks, so a target dropped as it comes flies as Nearest Rock does (target picker spec,
    /// Decision 4): with no sort it would take the lowest-numbered thing, which reads as no choice at all.
    /// </summary>
    public static IReadOnlyList<TargetStage> FreshStages => new TargetStage[] { new SortBy(TargetProperties.Distance.Id, SortOrder.Low) };

    /// <summary>The kinds a program's purpose lists, in its order, which its TARGET offers and nothing else.</summary>
    public static IReadOnlyList<TargetKind> KindsFor(ProgramFor program, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return program.Purpose is { } purpose && catalog.Purpose(purpose) is { } work
            ? work.Targets.Select(catalog.TargetKind).OfType<TargetKind>().ToList()
            : Array.Empty<TargetKind>();
    }

    /// <summary>
    /// The blocks for a type of facility or bot, questions first, each filled in with values that can run. A bot is
    /// offered its own four questions and two actions and nothing of a facility's, which the kernel would refuse. What a fight
    /// asks (<see cref="ArmourIs"/>, <see cref="Fact.CannotFire"/>) is offered to bots whose tool is a weapon and to no other: the kernel takes both in any
    /// bot's program, and a miner's would read a question that is always answered one way. A program that has them is shown and edited as any other.
    /// </summary>
    public static IReadOnlyList<ProgramBlock> For(ProgramFor program, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        if (program.IsBot)
        {
            var bot = new List<ProgramBlock>
            {
                new("this has no target", Asking(Fact.HasNoTarget)),
                new("this carries cargo", Asking(Fact.CarriesCargo)),
                new("this is at the craft", Asking(Fact.AtCraft)),

                // Dropped as it comes it asks for a full bot: put for "this carries cargo" in Nearest Rock, it is the
                // whole of the improvement a field of small rocks asks for (seeded rock field spec, Decision 7).
                new("cargo is [n] % full", new Branch(new CargoFillIs(Comparison.GreaterOrEqual, 100), Array.Empty<RuleStep>(), null)),
            };
            if (catalog.Fittings.Any(f => f.Tool is { Weapon: not null } tool && tool.Purpose == program.Purpose))
            {
                // As the shipped fighter asks them: armour nearly gone, and the weapon out of use.
                bot.Add(new ProgramBlock("armour is [n] %", new Branch(new ArmourIs(Comparison.LessThan, 30), Array.Empty<RuleStep>(), null)));
                bot.Add(new ProgramBlock("this cannot fire", Asking(Fact.CannotFire)));
            }

            if (KindsFor(program, catalog) is [var first, ..])
            {
                bot.Add(new ProgramBlock("= [kind]", new SetTarget(first.Id, FreshStages)));

                // The stages of the lesson (target picker spec, Decision 4): a where that skips a taken thing, and the sort
                // that prefers a free one, each a block of its own dropped into a target's stages.
                bot.Add(new ProgramBlock("[property] [cmp] [n]",
                    new WhereNumber(TargetProperties.Locks.Id, Comparison.LessThan, 1)));
                bot.Add(new ProgramBlock("[property] [low|high] first",
                    new SortBy(TargetProperties.Locks.Id, SortOrder.Low)));
            }

            bot.Add(new ProgramBlock("to craft", new ReturnToCraft()));
            bot.Add(new ProgramBlock(string.Empty, new ExitProgram()));
            return bot;
        }

        var type = program.Facility!.Value;
        var blocks = new List<ProgramBlock>();
        var makes = Products(type, snapshot, catalog);
        var takes = Inputs(type, snapshot, catalog);
        var stored = Stored(catalog);

        if (type == FacilityType.MissionDock)
        {
            // The pad's first question, and the first lesson's (demo teaches the miners spec, Decision 1).
            Ask("this carries cargo", new FactHolds(Fact.CarriesCargo));
        }

        Ask("this has no job", new FactHolds(Fact.HasNoJob));
        Ask("this has queued work", new FactHolds(Fact.HasOrderedWork));
        if (makes.Count > 0)
        {
            Ask("need [item]", new NeedIs(makes[0], Comparison.GreaterThan, 0));
        }

        Ask("job needs material", new FactHolds(Fact.JobNeedsMaterial));
        Ask("job lacks material", new FactHolds(Fact.JobLacksMaterial));
        Ask("job is queued work", new FactHolds(Fact.JobIsOrderedWork));
        if (takes.Count > 0)
        {
            Ask("storage has [item] for [n] runs", new StockCovers(takes[0], 1));
        }

        if (stored.Count > 0)
        {
            Ask("storage has [item]", new StockIs(stored[0], Comparison.GreaterThan, 0));
        }

        Ask("storage is [n] % full", new StorageFillIs(Comparison.LessThan, 80));
        if (makes.Count > 0)
        {
            Do("= [product], [size]", new SetJob(makes[0], new JobSize(SizeKind.UpToNeed, SizeUnit.FullRuns, 1)));
        }

        Do("= next queued work, [size]", new TakeOrderedWork(JobSize.FullRuns(1)));
        Do("what job needs", new LoadJob(null));
        if (takes.Count > 0)
        {
            Do("[item] for job", new LoadJob(takes[0]));
        }

        Do("this", new UnloadThis());
        blocks.Add(new ProgramBlock(string.Empty, new ExitProgram()));
        return blocks;

        void Ask(string words, RuleCondition condition)
        {
            if (ProgramCheck.Fits(condition, program))
            {
                blocks.Add(new ProgramBlock(words, new Branch(condition, Array.Empty<RuleStep>(), null)));
            }
        }

        void Do(string words, RuleStep step)
        {
            if (ProgramCheck.Takes(program, step))
            {
                blocks.Add(new ProgramBlock(words, step));
            }
        }
    }

    private static Branch Asking(Fact fact) => new(new FactHolds(fact), Array.Empty<RuleStep>(), null);

    /// <summary>The cap of a step's block: its verb, a stage's its own and not its target's, and <c>IF</c> for a question.</summary>
    public static string Keyword(RuleStep step) => step switch
    {
        WhereNumber or WhereTag => "WHERE",
        SortBy => "SORT BY",
        Branch => "IF",
        _ => RuleText.Verb(step),
    };

    /// <summary>
    /// The kind of the target a stage stands under, which its controls offer the properties of, or null for a path that
    /// is no stage of a target the catalog knows.
    /// </summary>
    public static TargetKind? Within(IReadOnlyList<ProgramRule> rules, string stagePath, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return ProgramPath.Split(stagePath) is { } at && at.List.EndsWith("." + ProgramPath.Stages, StringComparison.Ordinal)
            && ProgramPath.Step(rules, ProgramPath.OwnerOf(at.List)) is SetTarget target
                ? catalog.TargetKind(target.Kind)
                : null;
    }

    /// <summary>
    /// The properties a stage may ask, the engine's first and then the kind's, as a list: every one for a where, the
    /// numbers only for a sort. Without a kind, only the engine's, which every kind has.
    /// </summary>
    private static IReadOnlyList<TargetProperty> PropertiesOf(TargetKind? kind, bool numbersOnly) =>
        TargetProperties.Derived.Concat(kind?.Properties ?? Array.Empty<TargetProperty>())
            .Where(p => !numbersOnly || p.Type == PropertyType.Number)
            .ToList();

    private static TargetProperty? PropertyOf(string id, TargetKind? kind) =>
        kind?.Property(id) ?? TargetProperties.Derived.FirstOrDefault(p => p.Id == id);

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
    public static IReadOnlyList<BlockSlot> Slots(
        RuleStep step, ProgramFor program, WorldSnapshot snapshot, ContentCatalog catalog, TargetKind? within = null)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);

        // Only a facility's steps name its products and inputs; a bot's never reach the lines that ask.
        var type = program.Facility ?? default;
        return Uses(step).Select(use => (step, use) switch
        {
            (SetTarget target, _) => new BlockSlot(use, "=", "", target.Kind.Value, 0, 0, 0, null, Kinds(target.Kind)),
            (WhereNumber where, SlotUse.Property) => Property(where.Property, numbersOnly: false),
            (WhereNumber where, SlotUse.Comparison) => Compare("", where.Compare),
            (WhereNumber where, _) => StageAmount(where),
            (WhereTag tag, SlotUse.Property) => Property(tag.Property, numbersOnly: false),
            (WhereTag tag, SlotUse.Comparison) => new BlockSlot(use, "", "", tag.Compare.ToString(), 0, 0, 0, null, TagComparisons),
            (WhereTag tag, _) => new BlockSlot(use, "", "", tag.Value, 0, 0, 0, null,
                (PropertyOf(tag.Property, within)?.Values ?? Array.Empty<string>()).Select(v => new SlotOption(v, v)).ToList()),
            (SortBy sort, SlotUse.Property) => Property(sort.Property, numbersOnly: true),
            (SortBy sort, _) => new BlockSlot(use, "", "", sort.Order.ToString(), 0, 0, 0, null, Orders),
            (Branch { If: NeedIs need }, SlotUse.Item) => Item("need", "", need.Item, Products(type, snapshot, catalog)),
            (Branch { If: NeedIs need }, SlotUse.Comparison) => Compare("", need.Compare),
            (Branch { If: NeedIs need }, _) => Amount(need.Item, need.Amount),
            (Branch { If: StockIs stock }, SlotUse.Item) => Item("storage has", "", stock.Item, Stored(catalog)),
            (Branch { If: StockIs stock }, SlotUse.Comparison) => Compare("", stock.Compare),
            (Branch { If: StockIs stock }, _) => Amount(stock.Item, stock.Amount),
            (Branch { If: StockCovers covers }, SlotUse.Item) => Item("storage has", "", covers.Item, Inputs(type, snapshot, catalog)),
            (Branch { If: StockCovers covers }, _) => Runs("for", covers.Runs == 1 ? "run" : "runs", covers.Runs),
            (Branch { If: StorageFillIs fill }, SlotUse.Comparison) => Compare("storage is", fill.Compare),
            (Branch { If: StorageFillIs fill }, _) =>
                new BlockSlot(use, "", "% full", "", fill.Percent, 0, ProgramCheck.MostPercent, null, NoOptions),
            (Branch { If: CargoFillIs fill }, SlotUse.Comparison) => Compare("cargo is", fill.Compare),
            (Branch { If: CargoFillIs fill }, _) =>
                new BlockSlot(use, "", "% full", "", fill.Percent, 0, ProgramCheck.MostPercent, null, NoOptions),
            (Branch { If: ArmourIs armour }, SlotUse.Comparison) => Compare("armour is", armour.Compare),
            (Branch { If: ArmourIs armour }, _) =>
                new BlockSlot(use, "", "%", "", armour.Percent, 0, ProgramCheck.MostPercent, null, NoOptions),
            (SetJob job, SlotUse.Item) => Item("=", ",", job.Product, Products(type, snapshot, catalog)),
            (SetJob job, SlotUse.Size) => Size("", job.Size, SizeKind.UpToNeed),
            (SetJob job, SlotUse.Unit) => UnitOf(job),
            (SetJob { Size.Unit: SizeUnit.Amount } job, _) => new BlockSlot(use, "", "", "",
                job.Size.Number / Units.MilliPerUnit, 1, ProgramCheck.MostAmount / Units.MilliPerUnit, null, NoOptions),
            (SetJob job, _) => Runs("", "", job.Size.Number),
            (TakeOrderedWork work, SlotUse.Size) => Size("= next queued work,", work.Size, SizeKind.All),
            (TakeOrderedWork work, _) => Runs("", RuleText.FullRuns(work.Size.Number), work.Size.Number),
            (LoadJob { Item: { } item }, _) => Item("", "for job", item, Inputs(type, snapshot, catalog)),
            _ => throw new InvalidOperationException($"No control picks the {use} of {step}."),
        }).ToList();

        // What a program already names is offered even when nothing new may name it, such as a product whose recipe
        // is locked in this campaign: a list without it would show the player another item than the program has.
        BlockSlot Item(string lead, string trail, ItemId value, IReadOnlyList<ItemId> offered) => new(
            SlotUse.Item, lead, trail, value.Value, 0, 0, 0, null,
            (offered.Contains(value) ? offered : offered.Prepend(value)).Select(i => new SlotOption(i.Value, RuleText.Name(i, catalog))).ToList());

        // What a stage already asks is offered even when its kind has no such property, as an item is above.
        BlockSlot Property(string named, bool numbersOnly)
        {
            var offered = PropertiesOf(within, numbersOnly).Select(p => new SlotOption(p.Id, p.Label)).ToList();
            return new BlockSlot(SlotUse.Property, "", "", named, 0, 0, 0, null,
                offered.Any(o => o.Id == named) ? offered : offered.Prepend(new SlotOption(named, named)).ToList());
        }

        // Locks are a plain count of a crew's bots; a property in kg or m is boxed in whole units, as an amount is.
        BlockSlot StageAmount(WhereNumber where)
        {
            var property = PropertyOf(where.Property, within);
            var milli = property?.Milli ?? false;
            var max = where.Property == TargetProperties.Locks.Id ? ProgramCheck.MostLocks : ProgramCheck.MostAmount / Units.MilliPerUnit;
            return new BlockSlot(SlotUse.Amount, "", "", "", milli ? where.Amount / Units.MilliPerUnit : where.Amount, 0, max,
                milli ? property!.Unit : null, NoOptions);
        }

        // What the target already names is offered even when the bot no longer lists it, as an item is above.
        IReadOnlyList<SlotOption> Kinds(TargetKindId named)
        {
            var offered = KindsFor(program, catalog).Select(k => new SlotOption(k.Id.Value, k.Label.ToLowerInvariant())).ToList();
            return offered.Any(o => o.Id == named.Value) ? offered : offered.Prepend(new SlotOption(named.Value, named.Value)).ToList();
        }

        BlockSlot Amount(ItemId item, long milliUnits) => new(
            SlotUse.Amount, "", "", "", milliUnits / Units.MilliPerUnit, 0, ProgramCheck.MostAmount / Units.MilliPerUnit,
            catalog.Item(item)?.Unit == ItemUnit.Kilogram ? "kg" : null, NoOptions);

        BlockSlot UnitOf(SetJob job)
        {
            var good = catalog.Item(job.Product);
            var own = good?.Unit == ItemUnit.Kilogram ? "kg" : RuleText.Name(job.Product, catalog);
            var runs = job.Size is { Unit: SizeUnit.FullRuns, Number: var number } ? number : 0;
            return new BlockSlot(
                SlotUse.Unit, "", job.Size.Kind == SizeKind.UpToNeed ? ")" : "", job.Size.Unit.ToString(), 0, 0, 0, null,
                new[] { new SlotOption(nameof(SizeUnit.FullRuns), RuleText.FullRuns(runs)), new SlotOption(nameof(SizeUnit.Amount), own) })
            {
                Hint = runs > 0 && good is not null && FullRunOf(step, program, snapshot, catalog) is { } each
                    ? $"{runs} {RuleText.FullRuns(runs)} = {ItemQuantity.Plain(good, runs * each)}"
                    : string.Empty,
            };
        }

        static BlockSlot Compare(string lead, Comparison value) =>
            new(SlotUse.Comparison, lead, "", value.ToString(), 0, 0, 0, null, Comparisons);

        static BlockSlot Runs(string lead, string trail, long value) =>
            new(SlotUse.Number, lead, trail, "", value, 1, ProgramCheck.MostRuns, null, NoOptions);

        static BlockSlot Size(string lead, JobSize size, SizeKind other) => new(
            SlotUse.Size, lead, "", size.Kind.ToString(), 0, 0, 0, null,
            new[] { SizeKind.Exactly, other }.Select(k => new SlotOption(k.ToString(), SizeWords(k))).ToList());
    }

    /// <summary>
    /// What a full run of a job line's product makes, in milli-units, or null where that cannot be said: for any other step, and
    /// for a product with no recipe or with several, since which one a facility takes is chosen when it loads.
    /// </summary>
    public static long? FullRunOf(RuleStep step, ProgramFor program, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        return step is SetJob job && program.Facility is { } type
            && Unlocked(snapshot, catalog)
                .Where(s => s.Output.Item == job.Product && s.RequiredFacilityType == type && !s.ByRequestOnly).ToList() is [var recipe]
            && catalog.Facilities.FirstOrDefault(f => f.Type == type)?.Run is { } run
                ? run.Of(recipe).FullRun * recipe.Output.Quantity
                : null;
    }

    /// <summary>
    /// The step with one control changed: to <paramref name="value"/> for a list, or to <paramref name="number"/>,
    /// brought into the control's range, for a number. Amounts are in whole units, as the player sees them.
    /// <paramref name="fullRun"/> is <see cref="FullRunOf"/> the step, by which a size keeps its meaning when its unit changes.
    /// </summary>
    public static RuleStep With(RuleStep step, int slot, string? value, long number, TargetKind? within = null, long? fullRun = null)
    {
        var use = Uses(step)[slot];
        return step switch
        {
            WhereNumber or WhereTag when use == SlotUse.Property => Asking(Named()),
            WhereNumber where when use == SlotUse.Comparison => where with { Compare = Compared() },
            WhereNumber where => where with { Amount = Counted(where.Property) },
            WhereTag tag when use == SlotUse.Comparison => tag with { Compare = Compared() },
            WhereTag tag => tag with { Value = value ?? throw new ArgumentNullException(nameof(value)) },
            SortBy sort when use == SlotUse.Property => sort with { Property = Named() },
            SortBy sort => sort with { Order = Enum.Parse<SortOrder>(value ?? throw new ArgumentNullException(nameof(value))) },
            Branch branch => branch with { If = Asked(branch.If) },
            // An amount was of the old product, and 48 Components are 48 Bulkheads only by accident.
            SetJob job when use == SlotUse.Item => job with
            {
                Product = Picked(), Size = job.Size.Unit == SizeUnit.Amount ? new JobSize(job.Size.Kind, SizeUnit.FullRuns, 1) : job.Size,
            },
            SetJob job when use == SlotUse.Unit => job with { Size = Converted(job.Size) },
            SetJob job => job with { Size = Sized(job.Size) },
            TakeOrderedWork work => work with { Size = Sized(work.Size) },
            LoadJob load => load with { Item = Picked() },
            SetTarget target => Targeted(target),
            _ => throw new InvalidOperationException($"{step} has no controls."),
        };

        SetTarget Targeted(SetTarget target) =>
            target with { Kind = new TargetKindId(value ?? throw new ArgumentNullException(nameof(value))) };

        RuleCondition Asked(RuleCondition condition) => (condition, use) switch
        {
            (NeedIs need, SlotUse.Item) => need with { Item = Picked() },
            (NeedIs need, SlotUse.Comparison) => need with { Compare = Compared() },
            (NeedIs need, _) => need with { Amount = MilliUnits() },
            (StockIs stock, SlotUse.Item) => stock with { Item = Picked() },
            (StockIs stock, SlotUse.Comparison) => stock with { Compare = Compared() },
            (StockIs stock, _) => stock with { Amount = MilliUnits() },
            (StockCovers covers, SlotUse.Item) => covers with { Item = Picked() },
            (StockCovers covers, _) => covers with { Runs = Runs() },
            (StorageFillIs fill, SlotUse.Comparison) => fill with { Compare = Compared() },
            (StorageFillIs fill, _) => fill with { Percent = Percent() },
            (CargoFillIs fill, SlotUse.Comparison) => fill with { Compare = Compared() },
            (CargoFillIs fill, _) => fill with { Percent = Percent() },
            (ArmourIs armour, SlotUse.Comparison) => armour with { Compare = Compared() },
            (ArmourIs armour, _) => armour with { Percent = Percent() },
            _ => throw new InvalidOperationException($"{condition} has no controls."),
        };

        // A where asking another property starts over, since the old amount was in another unit: a tag at its first value,
        // a number at >= 0, which lets every thing through until the player sets it. "< 0" would let nothing through, and
        // a bot applied on it would never leave.
        TargetStage Asking(string property) => PropertyOf(property, within) is { Type: PropertyType.Tag, Values: [var first, ..] }
            ? new WhereTag(property, Comparison.Equal, first)
            : new WhereNumber(property, Comparison.GreaterOrEqual, 0);

        long Counted(string property)
        {
            if (property == TargetProperties.Locks.Id)
            {
                return Math.Clamp(number, 0, ProgramCheck.MostLocks);
            }

            var whole = Math.Clamp(number, 0, ProgramCheck.MostAmount / Units.MilliPerUnit);
            return PropertyOf(property, within)?.Milli ?? false ? whole * Units.MilliPerUnit : whole;
        }

        ItemId Picked() => new(Named());
        string Named() => value ?? throw new ArgumentNullException(nameof(value));
        Comparison Compared() => Enum.Parse<Comparison>(value ?? throw new ArgumentNullException(nameof(value)));
        long MilliUnits() => Math.Clamp(number, 0, ProgramCheck.MostAmount / Units.MilliPerUnit) * Units.MilliPerUnit;
        int Runs() => (int)Math.Clamp(number, 1, ProgramCheck.MostRuns);
        int Percent() => (int)Math.Clamp(number, 0, ProgramCheck.MostPercent);

        // The same size said in the other unit, rounded up as a load is, and one of it where a full run is not known.
        JobSize Converted(JobSize size)
        {
            var unit = Enum.Parse<SizeUnit>(value ?? throw new ArgumentNullException(nameof(value)));
            if (unit == size.Unit)
            {
                return size;
            }

            var most = ProgramCheck.MostAmount / Units.MilliPerUnit;
            return size with
            {
                Unit = unit,
                Number = unit == SizeUnit.FullRuns
                    ? Math.Clamp(fullRun is { } each ? IntMath.CeilDiv(size.Number, each) : 1, 1, ProgramCheck.MostRuns)
                    : Math.Clamp(fullRun is { } made ? IntMath.CeilDiv(size.Number * made, Units.MilliPerUnit) : 1, 1, most) * Units.MilliPerUnit,
            };
        }

        JobSize Sized(JobSize size)
        {
            if (use == SlotUse.Number)
            {
                return size with { Number = size.Unit == SizeUnit.Amount ? Math.Max(Units.MilliPerUnit, MilliUnits()) : Runs() };
            }

            // "all" has no number, so one picked after it starts at the least there is.
            var kind = Enum.Parse<SizeKind>(value ?? throw new ArgumentNullException(nameof(value)));
            return kind == SizeKind.All ? JobSize.All : new JobSize(kind, size.Unit, Math.Max(1, size.Number));
        }
    }

    /// <summary>What each control of a step picks, in the order they are read.</summary>
    private static IReadOnlyList<SlotUse> Uses(RuleStep step) => step switch
    {
        Branch { If: NeedIs or StockIs } => new[] { SlotUse.Item, SlotUse.Comparison, SlotUse.Amount },
        Branch { If: StockCovers } => new[] { SlotUse.Item, SlotUse.Number },
        Branch { If: StorageFillIs or CargoFillIs or ArmourIs } => new[] { SlotUse.Comparison, SlotUse.Percent },
        SetJob => new[] { SlotUse.Item, SlotUse.Size, SlotUse.Number, SlotUse.Unit },
        TakeOrderedWork { Size.Kind: SizeKind.All } => new[] { SlotUse.Size },
        TakeOrderedWork => new[] { SlotUse.Size, SlotUse.Number },
        LoadJob { Item: not null } => new[] { SlotUse.Item },
        SetTarget => new[] { SlotUse.Kind },
        WhereNumber => new[] { SlotUse.Property, SlotUse.Comparison, SlotUse.Amount },
        WhereTag => new[] { SlotUse.Property, SlotUse.Comparison, SlotUse.Tag },
        SortBy => new[] { SlotUse.Property, SlotUse.Order },
        _ => Array.Empty<SlotUse>(),
    };

    /// <summary>How a size is picked, with its number, if it has one, in the control after it.</summary>
    private static string SizeWords(SizeKind kind) => kind switch
    {
        SizeKind.Exactly => "exactly",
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
