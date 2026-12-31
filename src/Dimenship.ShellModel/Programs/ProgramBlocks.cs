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

    /// <summary>
    /// What is new on this block: <c>NEW</c> for a word the vessel has found, <c>NEW: CIRCLE</c> for what one of its lists has gained, and empty for the rest
    /// (fighter programs spec, Decision 20). It is new until a program of the player's says it, which is read off the programs and remembered nowhere: a mark that went
    /// away once the block was seen would be gone before the player had tried it.
    /// </summary>
    public string New { get; init; } = string.Empty;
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

    /// <summary>The kind of thing a target takes, of those the program's purpose lists (target picker spec, Decision 2).</summary>
    Kind,

    /// <summary>How a bot flies at its enemy, of the tactics the program's purpose lists (fighter programs spec, Decision 19).</summary>
    Tactic,

    /// <summary>What a stage asks of the thing: the engine's distance and locks, then the kind's own.</summary>
    Property,

    /// <summary>Which end of a sort comes first: low or high.</summary>
    Order,

    /// <summary>The value a tag is compared with, of those its property lists.</summary>
    Tag,

    /// <summary>What the number of a job's size counts: full runs, or the product's own pieces or kilograms.</summary>
    Unit,

    /// <summary>Whether a tactic says how far off it is flown, or flies at the weapon's best range (fighter programs spec, Decision 11).</summary>
    Range,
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
/// each control is found by its place among <see cref="Slots"/>.
/// </summary>
public static class ProgramBlocks
{
    private static readonly IReadOnlyList<SlotOption> NoOptions = Array.Empty<SlotOption>();

    private static readonly IReadOnlyList<SlotOption> Comparisons =
        Enum.GetValues<Comparison>().Select(c => new SlotOption(c.ToString(), RuleText.Symbol(c))).ToList();

    /// <summary>A tag has no order, so it is compared by = and != alone.</summary>
    private static readonly IReadOnlyList<SlotOption> TagComparisons =
        new[] { Comparison.Equal, Comparison.NotEqual }.Select(c => new SlotOption(c.ToString(), RuleText.Symbol(c))).ToList();

    internal const string AtBestRange = "best";
    internal const string AtAShareOfIt = "share";

    private static readonly IReadOnlyList<SlotOption> Ranges = new[] { new SlotOption(AtBestRange, "at best range"), new SlotOption(AtAShareOfIt, "at") };

    private static readonly IReadOnlyList<SlotOption> Orders = new[]
    {
        new SlotOption(nameof(SortOrder.Low), "low first"), new SlotOption(nameof(SortOrder.High), "high first"),
    };

    /// <summary>The kinds a program's purpose lists, in its order, which its TARGET offers and nothing else.</summary>
    internal static IReadOnlyList<TargetKind> KindsFor(ProgramFor program, ContentCatalog catalog) =>
        program.Purpose is { } purpose && catalog.Purpose(purpose) is { } work
            ? work.Targets.Select(catalog.TargetKind).OfType<TargetKind>().ToList()
            : Array.Empty<TargetKind>();

    /// <summary>The tactics a program's purpose lists, in its order; none for a miner or a facility, which are offered no such block.</summary>
    public static IReadOnlyList<TacticDefinition> TacticsFor(ProgramFor program, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return program.Purpose is { } purpose && catalog.Purpose(purpose) is { } work
            ? work.Tactics.Select(catalog.Tactic).OfType<TacticDefinition>().ToList()
            : Array.Empty<TacticDefinition>();
    }

    /// <summary>Whether a program may say it now: it needs no finding, or the vessel has found it.</summary>
    internal static bool MaySay(FindId id, WorldSnapshot snapshot, ContentCatalog catalog) =>
        snapshot.Finds.Contains(id) || !ProgramFinds.All(catalog).Contains(id);

    /// <summary>What a stage may ask of a kind now: the engine's properties and the kind's own, less what is still to be found. For no kind, the engine's alone.</summary>
    internal static IEnumerable<TargetProperty> PropertiesFor(TargetKind? kind, WorldSnapshot snapshot, ContentCatalog catalog) =>
        TargetProperties.Of(kind).Where(p => kind is null || MaySay(ProgramFinds.Of(kind.Id, p.Id), snapshot, catalog));

    /// <summary>What the vessel has found and no program of the player's says yet. None without story locks, where nothing was ever found.</summary>
    private static IReadOnlyList<FindId> Untried(WorldSnapshot snapshot, ContentCatalog catalog) =>
        snapshot.StoryLocks && snapshot.Finds.Count > 0
            ? snapshot.Finds.Except(snapshot.Programs.Where(p => p.Id.IsWritten).SelectMany(p => ProgramFinds.UsedBy(p.Rules, catalog))).ToList()
            : Array.Empty<FindId>();

    /// <summary>
    /// The blocks for a type of facility or bot, questions first, each filled in with values that can run, and none the kernel would
    /// refuse: what has to be found is offered once it is (fighter programs spec, Decision 20). What a fight asks (<see cref="ArmourIs"/>, <see cref="Fact.CannotFire"/>) is offered to bots whose tool is a weapon and to no other: the kernel takes both in any
    /// bot's program, and a miner's would read a question that is always answered one way. A program that has them is shown and edited as any other.
    /// </summary>
    public static IReadOnlyList<ProgramBlock> For(ProgramFor program, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        var blocks = new List<ProgramBlock>();
        var untried = Untried(snapshot, catalog);
        if (program.IsBot)
        {
            var kinds = KindsFor(program, catalog);
            Ask(new FactHolds(Fact.HasNoTarget));
            Ask(new FactHolds(Fact.CarriesCargo));
            Ask(new FactHolds(Fact.AtCraft));

            // Dropped as it comes it asks for a full bot: put for "this carries cargo" in Nearest Rock, it is the
            // whole of the improvement a field of small rocks asks for (seeded rock field spec, Decision 7).
            Ask(new CargoFillIs(Comparison.GreaterOrEqual, 100), "cargo is [n] % full");
            if (catalog.Fittings.Any(f => f.Tool is { Weapon: not null } tool && tool.Purpose == program.Purpose))
            {
                // As the shipped fighter asks them: armour nearly gone, and the weapon out of use.
                Ask(new ArmourIs(Comparison.LessThan, 30), "armour is [n] %");
                Ask(new FactHolds(Fact.CannotFire));
            }

            if (kinds is [var first, ..])
            {
                // A fight's own two questions, for a purpose with tactics (ProgramCheck.Fits says so), each with a distance of the ring's sort: a question that comes
                // as "< 0 m" would never hold, and read as broken.
                Word(ProgramFinds.IfAny, "any [kind]", new Branch(
                    new AnyMatches(first.Id, new TargetStage[] { new WhereNumber(TargetProperties.Distance.Id, Comparison.LessThan, 60 * Units.MilliPerUnit) }),
                    Array.Empty<RuleStep>(), null));
                Word(ProgramFinds.TargetDistance, "target distance is [n] m", new Branch(
                    new TargetDistanceIs(Comparison.GreaterThan, 90 * Units.MilliPerUnit), Array.Empty<RuleStep>(), null));

                // A target dropped as it comes flies as Nearest Rock does (target picker spec, Decision 4): with no sort it
                // would take the lowest-numbered thing, which reads as no choice at all.
                Do(new SetTarget(first.Id, new TargetStage[] { new SortBy(TargetProperties.Distance.Id, SortOrder.Low) }), "= [kind]");

                // The stages of the lesson (target picker spec, Decision 4): a where that skips a taken thing, and the sort
                // that prefers a free one, each a block of its own dropped into a target's stages.
                Do(new WhereNumber(TargetProperties.Locks.Id, Comparison.LessThan, 1), "[property] [cmp] [n]",
                    NewIn(kinds.SelectMany(k => k.Properties.Select(p => ProgramFinds.Of(k.Id, p.Id)))));
                Do(new SortBy(TargetProperties.Locks.Id, SortOrder.Low), "[property] [low|high] first");
                Word(ProgramFinds.DropTarget, null, new DropTarget());
            }

            var tactics = TacticsFor(program, catalog).Where(t => MaySay(ProgramFinds.Of(t.Id), snapshot, catalog)).ToList();
            if (tactics is [var tactic, ..])
            {
                Do(new SetTactics(tactic.Id), "= [tactic]", NewIn(
                    tactics.Select(t => ProgramFinds.Of(t.Id)).Concat(tactics.Where(t => t.Range is not null).Select(_ => ProgramFinds.TacticRange))));
            }

            Do(new ReturnToCraft());
            Do(new ExitProgram());
            return blocks;
        }

        var type = program.Facility!.Value;
        var makes = Products(type, snapshot, catalog);
        var takes = Inputs(type, snapshot, catalog);
        var stored = Stored(catalog);

        // The pad's first question, and the first lesson's (demo teaches the miners spec, Decision 1). No other facility can ask it.
        Ask(new FactHolds(Fact.CarriesCargo));
        Ask(new FactHolds(Fact.HasNoJob));
        Ask(new FactHolds(Fact.HasOrderedWork));
        if (makes.Count > 0)
        {
            Ask(new NeedIs(makes[0], Comparison.GreaterThan, 0), "need [item]");
        }

        Ask(new FactHolds(Fact.JobNeedsMaterial));
        Ask(new FactHolds(Fact.JobLacksMaterial));
        Ask(new FactHolds(Fact.JobIsOrderedWork));
        if (takes.Count > 0)
        {
            Ask(new StockCovers(takes[0], 1), "storage has [item] for [n] runs");
        }

        if (stored.Count > 0)
        {
            Ask(new StockIs(stored[0], Comparison.GreaterThan, 0), "storage has [item]");
        }

        Ask(new StorageFillIs(Comparison.LessThan, 80), "storage is [n] % full");
        if (makes.Count > 0)
        {
            Do(new SetJob(makes[0], new JobSize(SizeKind.UpToNeed, SizeUnit.FullRuns, 1)), "= [product], [size]");
        }

        Do(new TakeOrderedWork(JobSize.FullRuns(1)), "= next queued work, [size]");
        Do(new LoadJob(null));
        if (takes.Count > 0)
        {
            Do(new LoadJob(takes[0]), "[item] for job");
        }

        Do(new UnloadThis());
        Do(new ExitProgram());
        return blocks;

        void Ask(RuleCondition condition, string? words = null)
        {
            if (ProgramCheck.Fits(condition, program))
            {
                Do(new Branch(condition, Array.Empty<RuleStep>(), null), words);
            }
        }

        // A block with controls is given its words, with what is picked in brackets. One with none has them already.
        void Do(RuleStep step, string? words = null, string fresh = "")
        {
            if (ProgramCheck.Takes(program, step))
            {
                blocks.Add(new ProgramBlock(words ?? Plain(step, catalog), step) { New = fresh });
            }
        }

        // A word of a fight: for a purpose with tactics, as the check has it, and once it may be said.
        void Word(FindId id, string? words, RuleStep step)
        {
            if (TacticsFor(program, catalog).Count > 0 && MaySay(id, snapshot, catalog))
            {
                Do(step, words, untried.Contains(id) ? "NEW" : string.Empty);
            }
        }

        // What a block's lists have gained, by name: the block itself the player has had all along.
        string NewIn(IEnumerable<FindId> offered)
        {
            var names = offered.Where(untried.Contains).Select(id => ProgramFinds.Label(id, catalog).ToUpperInvariant()).Distinct().ToList();
            return names.Count == 0 ? string.Empty : $"NEW: {string.Join(", ", names)}";
        }
    }

    /// <summary>The cap of a step's block: its verb, a stage's its own and not its target's, and <c>IF</c> for a question.</summary>
    public static string Keyword(RuleStep step) => step switch
    {
        WhereNumber or WhereTag => "WHERE",
        SortBy => "SORT BY",
        Branch => "IF",
        DropTarget => "DROP",
        _ => RuleText.Verb(step),
    };

    /// <summary>
    /// The kind of the target, or of the <c>if any</c>, a stage stands under, which its controls offer the properties of, or null for a path that
    /// is no stage of a kind the catalog knows.
    /// </summary>
    public static TargetKind? Within(IReadOnlyList<ProgramRule> rules, string stagePath, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return ProgramPath.Split(stagePath) is { } at && ProgramPath.IsStages(at.List)
            && ProgramPath.Weighs(ProgramPath.Step(rules, ProgramPath.OwnerOf(at.List))) is { } weighs
                ? catalog.TargetKind(weighs.Kind)
                : null;
    }

    /// <summary>The words after the cap of a block with no controls, and empty for one whose controls carry them.</summary>
    public static string Plain(RuleStep step, ContentCatalog catalog) => step switch
    {
        Branch { If: FactHolds fact } => RuleText.Words(fact, catalog),
        LoadJob { Item: null } => "what job needs",
        UnloadThis => "this",
        ReturnToCraft => "to craft",
        DropTarget => "target",
        _ => string.Empty,
    };

    /// <summary>The controls of a step, an <c>if</c>'s being its question's, in the order they are read.</summary>
    public static IReadOnlyList<BlockSlot> Slots(
        RuleStep step, ProgramFor program, WorldSnapshot snapshot, ContentCatalog catalog, TargetKind? within = null)
    {
        var walk = new Walk(program, snapshot, catalog, within, picked: -1, value: null, number: 0);
        walk.Over(step);
        return walk.Slots;
    }

    /// <summary>
    /// The step with one control of <see cref="Slots"/> changed: to <paramref name="value"/> for a list, or to
    /// <paramref name="number"/>, brought into the control's range, for a number. Amounts are in whole units, as the player sees them.
    /// </summary>
    public static RuleStep With(
        RuleStep step, int slot, string? value, long number,
        ProgramFor program, WorldSnapshot snapshot, ContentCatalog catalog, TargetKind? within = null)
    {
        var walk = new Walk(program, snapshot, catalog, within, slot, value, number);
        var changed = walk.Over(step);

        // Throws for a place where the step has no control, or it would come back as it was and a press be lost in silence.
        _ = walk.Slots[slot];
        return changed;
    }

    /// <summary>
    /// One step taken control by control: each is a call that puts the control on <see cref="Slots"/> and answers what stands in its
    /// place, which is what the step has, or what was picked for the control at <paramref name="picked"/>. Reading a block and
    /// changing it are this one walk, since two lists of a block's controls would one day put a number where a product was picked.
    /// <para>
    /// The step is made again from the answers, and a record's values are worked out in the order they are written, so that is the
    /// order of the controls.
    /// </para>
    /// </summary>
    private sealed class Walk(
        ProgramFor program, WorldSnapshot snapshot, ContentCatalog catalog, TargetKind? within, int picked, string? value, long number)
    {
        private readonly List<BlockSlot> _slots = new();

        public IReadOnlyList<BlockSlot> Slots => _slots;

        // Only a facility's steps name its products and inputs; a bot's never reach the lines that ask.
        private FacilityType Type => program.Facility ?? default;

        public RuleStep Over(RuleStep step)
        {
            ArgumentNullException.ThrowIfNull(snapshot);
            ArgumentNullException.ThrowIfNull(catalog);
            return step switch
            {
                Branch branch => branch with { If = Question(branch.If) },
                SetJob job => Job(job),
                TakeOrderedWork work => new TakeOrderedWork(Ordered(work.Size)),
                LoadJob { Item: { } item } => new LoadJob(Item("", item, Inputs(Type, snapshot, catalog), "for job")),
                SetTarget target => target with { Kind = Kind("=", target.Kind) },
                SetTactics tactics => Tactics(tactics),
                WhereNumber where => Where(new WhereNumber(Property(where.Property), Compare("", where.Compare), StageAmount(where))),
                WhereTag tag => Where(new WhereTag(
                    Property(tag.Property),
                    Pick(SlotUse.Comparison, "", tag.Compare, TagComparisons),
                    Pick(SlotUse.Tag, "", tag.Value,
                        (TargetProperties.Find(within, tag.Property)?.Values ?? Array.Empty<string>()).Select(v => new SlotOption(v, v)).ToList()))),
                SortBy sort => new SortBy(Property(sort.Property, numbersOnly: true), Pick(SlotUse.Order, "", sort.Order, Orders)),
                _ => step,
            };
        }

        private RuleCondition Question(RuleCondition condition) => condition switch
        {
            NeedIs need => new NeedIs(
                Item("need", need.Item, Products(Type, snapshot, catalog)), Compare("", need.Compare), Amount(need.Item, need.Amount)),
            StockIs stock => new StockIs(
                Item("storage has", stock.Item, Stored(catalog)), Compare("", stock.Compare), Amount(stock.Item, stock.Amount)),
            StockCovers covers => new StockCovers(
                Item("storage has", covers.Item, Inputs(Type, snapshot, catalog)), (int)Runs("for", covers.Runs == 1 ? "run" : "runs", covers.Runs)),
            StorageFillIs fill => new StorageFillIs(Compare("storage is", fill.Compare), Percent(fill.Percent, "% full")),
            CargoFillIs fill => new CargoFillIs(Compare("cargo is", fill.Compare), Percent(fill.Percent, "% full")),
            ArmourIs armour => new ArmourIs(Compare("armour is", armour.Compare), Percent(armour.Percent, "%")),
            TargetDistanceIs far => new TargetDistanceIs(
                Compare("target distance is", far.Compare),
                Number(SlotUse.Amount, "", "", far.Amount, 0, ProgramCheck.MostUnits, TargetProperties.Distance.Unit, Units.MilliPerUnit)),
            AnyMatches any => any with { Kind = Kind("any", any.Kind) },
            _ => condition,
        };

        // The number is of the weapon's best range and of no tactic, so it goes over to another that holds one and is brought within that one's limits. On one that
        // holds none it would be refused at APPLY, for a word no control shows.
        private SetTactics Tactics(SetTactics now)
        {
            var tactic = new TacticId(Pick(SlotUse.Tactic, "=", now.Tactic.Value,
                Offering(now.Tactic.Value, TacticsFor(program, catalog)
                    .Where(t => MaySay(ProgramFinds.Of(t.Id), snapshot, catalog)).Select(t => new SlotOption(t.Id.Value, t.Label.ToLowerInvariant())))));
            if (catalog.Tactic(tactic)?.Range is not { } limits)
            {
                return new SetTactics(tactic);
            }

            var percent = now.RangePercent is { } said ? Math.Clamp(said, limits.Least, limits.Most) : (int?)null;
            if (percent is null && !MaySay(ProgramFinds.TacticRange, snapshot, catalog))
            {
                return new SetTactics(tactic);
            }

            if (Pick(SlotUse.Range, "", percent is null ? AtBestRange : AtAShareOfIt, Ranges) == AtBestRange)
            {
                return new SetTactics(tactic);
            }

            // It comes at the most there is: at 100 % it would change nothing, and read as broken.
            return new SetTactics(tactic, percent is { } share
                ? (int)Number(SlotUse.Percent, "", RuleText.OfBestRange, share, limits.Least, limits.Most)
                : limits.Most);
        }

        // A where asking another property starts over, since the old amount was in another unit: a tag at its first value,
        // a number at >= 0, which lets every thing through until the player sets it. "< 0" would let nothing through, and
        // a bot applied on it would never leave.
        private TargetStage Where(TargetStage asked)
        {
            if (picked != 0)
            {
                return asked;
            }

            var property = Picked();
            return TargetProperties.Find(within, property) is { Type: PropertyType.Tag, Values: [var first, ..] }
                ? new WhereTag(property, Comparison.Equal, first)
                : new WhereNumber(property, Comparison.GreaterOrEqual, 0);
        }

        private SetJob Job(SetJob job)
        {
            var product = Item("=", job.Product, Products(Type, snapshot, catalog), ",");

            // An amount was of the old product, and 48 Components are 48 Bulkheads only by accident.
            var size = Size(
                "", picked == 0 && job.Size.Unit == SizeUnit.Amount ? new JobSize(job.Size.Kind, SizeUnit.FullRuns, 1) : job.Size, SizeKind.UpToNeed);
            size = size with
            {
                Number = size.Unit == SizeUnit.Amount
                    ? Number(SlotUse.Number, "", "", size.Number, 1, ProgramCheck.MostUnits, null, Units.MilliPerUnit)
                    : Runs("", "", size.Number),
            };
            return new SetJob(product, InUnit(size, job.Product));
        }

        private JobSize Ordered(JobSize now)
        {
            var size = Size("= next queued work,", now, SizeKind.All);
            return size.Kind == SizeKind.All ? size : size with { Number = Runs("", RuleText.FullRuns(size.Number), size.Number) };
        }

        private JobSize Size(string lead, JobSize now, SizeKind other)
        {
            var kind = Pick(SlotUse.Size, lead, now.Kind,
                new[] { SizeKind.Exactly, other }.Select(k => new SlotOption(k.ToString(), SizeWords(k))).ToList());

            // "all" has no number, so one picked after it starts at the least there is.
            return kind == now.Kind ? now : kind == SizeKind.All ? JobSize.All : new JobSize(kind, now.Unit, Math.Max(1, now.Number));
        }

        private JobSize InUnit(JobSize size, ItemId product)
        {
            var good = catalog.Item(product);
            var own = good?.Unit == ItemUnit.Kilogram ? "kg" : RuleText.Name(product, catalog);
            var runs = size.Unit == SizeUnit.FullRuns ? size.Number : 0;
            var slot = new BlockSlot(
                SlotUse.Unit, "", size.Kind == SizeKind.UpToNeed ? ")" : "", size.Unit.ToString(), 0, 0, 0, null,
                new[] { new SlotOption(nameof(SizeUnit.FullRuns), RuleText.FullRuns(runs)), new SlotOption(nameof(SizeUnit.Amount), own) })
            {
                Hint = runs > 0 && good is not null && FullRunOf(product) is { } each
                    ? $"{runs} {RuleText.FullRuns(runs)} = {ItemQuantity.Plain(good, runs * each)}"
                    : string.Empty,
            };
            var unit = Put(slot) ? Enum.Parse<SizeUnit>(Picked()) : size.Unit;
            if (unit == size.Unit)
            {
                return size;
            }

            // The same size said in the other unit, rounded up as a load is, and one of it where a full run is not known.
            var full = FullRunOf(product);
            return size with
            {
                Unit = unit,
                Number = unit == SizeUnit.FullRuns
                    ? Math.Clamp(full is { } one ? IntMath.CeilDiv(size.Number, one) : 1, 1, ProgramCheck.MostRuns)
                    : Math.Clamp(full is { } made ? IntMath.CeilDiv(size.Number * made, Units.MilliPerUnit) : 1, 1, ProgramCheck.MostUnits) * Units.MilliPerUnit,
            };
        }

        /// <summary>
        /// What a full run makes of a product, in milli-units, or null where that cannot be said: with no recipe or with several, since
        /// which one a facility takes is chosen when it loads.
        /// </summary>
        private long? FullRunOf(ItemId product) =>
            program.Facility is { } type
            && Unlocked(snapshot, catalog)
                .Where(s => s.Output.Item == product && s.RequiredFacilityType == type && !s.ByRequestOnly).ToList() is [var recipe]
            && catalog.Facilities.FirstOrDefault(f => f.Type == type)?.Run is { } run
                ? run.Of(recipe).FullRun * recipe.Output.Quantity
                : null;

        // What a program already names is offered even when nothing new may name it, such as a product whose recipe is locked
        // in this campaign: a list without it would show the player another item than the program has.
        private ItemId Item(string lead, ItemId now, IReadOnlyList<ItemId> offered, string trail = "") => new(Pick(
            SlotUse.Item, lead, now.Value,
            (offered.Contains(now) ? offered : offered.Prepend(now)).Select(i => new SlotOption(i.Value, RuleText.Name(i, catalog))).ToList(), trail));

        private TargetKindId Kind(string lead, TargetKindId now) => new(Pick(
            SlotUse.Kind, lead, now.Value, Offering(now.Value, KindsFor(program, catalog).Select(k => new SlotOption(k.Id.Value, k.Label.ToLowerInvariant())))));

        // Every property for a where that may be asked now, and the numbers only for a sort.
        private string Property(string now, bool numbersOnly = false) => Pick(
            SlotUse.Property, "", now,
            Offering(now, PropertiesFor(within, snapshot, catalog)
                .Where(p => !numbersOnly || p.Type == PropertyType.Number).Select(p => new SlotOption(p.Id, p.Label))));

        // Locks are a plain count of a crew's bots; a property in kg or m is boxed in whole units, as an amount is.
        private long StageAmount(WhereNumber where)
        {
            var property = TargetProperties.Find(within, where.Property);
            var milli = property?.Milli ?? false;
            return Number(
                SlotUse.Amount, "", "", where.Amount, 0,
                where.Property == TargetProperties.Locks.Id ? ProgramCheck.MostLocks : ProgramCheck.MostUnits,
                milli ? property!.Unit : null, milli ? Units.MilliPerUnit : 1);
        }

        private long Amount(ItemId item, long now) => Number(
            SlotUse.Amount, "", "", now, 0, ProgramCheck.MostUnits, catalog.Item(item)?.Unit == ItemUnit.Kilogram ? "kg" : null, Units.MilliPerUnit);

        private long Runs(string lead, string trail, long now) => Number(SlotUse.Number, lead, trail, now, 1, ProgramCheck.MostRuns);

        private int Percent(int now, string trail) => (int)Number(SlotUse.Percent, "", trail, now, 0, ProgramCheck.MostPercent);

        private Comparison Compare(string lead, Comparison now) => Pick(SlotUse.Comparison, lead, now, Comparisons);

        // A property its kind has not, or a kind the bot no longer lists, is offered where a stage or a target names it, as an item is.
        private static IReadOnlyList<SlotOption> Offering(string now, IEnumerable<SlotOption> options)
        {
            var offered = options.ToList();
            return offered.Any(o => o.Id == now) ? offered : offered.Prepend(new SlotOption(now, now)).ToList();
        }

        private string Pick(SlotUse use, string lead, string now, IReadOnlyList<SlotOption> options, string trail = "") =>
            Put(new BlockSlot(use, lead, trail, now, 0, 0, 0, null, options)) ? Picked() : now;

        private T Pick<T>(SlotUse use, string lead, T now, IReadOnlyList<SlotOption> options) where T : struct, Enum =>
            Put(new BlockSlot(use, lead, "", now.ToString(), 0, 0, 0, null, options)) ? Enum.Parse<T>(Picked()) : now;

        // A number is shown in whole units and kept in units of 1 / scale.
        private long Number(SlotUse use, string lead, string trail, long now, long min, long max, string? unit = null, long scale = 1) =>
            Put(new BlockSlot(use, lead, trail, "", now / scale, min, max, unit, NoOptions)) ? Math.Clamp(number, min, max) * scale : now;

        /// <summary>Puts a control on the list, and says whether it is the one being changed.</summary>
        private bool Put(BlockSlot slot)
        {
            _slots.Add(slot);
            return _slots.Count - 1 == picked;
        }

        private string Picked() => value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>How a size is picked, with its number, if it has one, in the control after it.</summary>
    internal static string SizeWords(SizeKind kind) => kind switch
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
