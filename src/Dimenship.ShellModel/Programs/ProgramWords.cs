using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Programs;

/// <summary>
/// One word of the program language as the list shows it: how it reads on a block, what it means, and a few lines of a program that says it.
/// <paramref name="Shows"/> is the step those lines print, kept so that what the player copies can be held to what a program may say.
/// </summary>
public sealed record ProgramWord(string Word, string Means, RuleStep Shows, IReadOnlyList<string> Example);

/// <summary>The words under one heading of the list.</summary>
public sealed record ProgramWordGroup(string Title, IReadOnlyList<ProgramWord> Words);

/// <summary>
/// What each word of the program language means, in the player's words: the WORDS list of the Programs screen and what a block says under the
/// pointer (<c>docs/superpowers/specs/2026-12-31-program-words-design.md</c>). The palette shows how a word reads and nothing said what it does, so
/// <c>need</c> read as what storage is short of, and <c>min</c> stood only inside a list the player had to open first.
/// <para>
/// The list is read off <see cref="ProgramBlocks"/> and is no list of its own, so a word is on it exactly when a program of the kind may say it, and
/// one the vessel has yet to find is on neither. A word of the language with no sentence throws here, and a kind or a property of content with none
/// reads empty; a test over the whole language and the shipped catalog turns either into a failure before a player meets it.
/// </para>
/// <para>
/// An example is a program's own steps, printed by <see cref="RuleText"/> and held by a test to what <see cref="ProgramCheck"/> takes: written out as
/// text, it would go on teaching a spelling the language had dropped.
/// </para>
/// </summary>
public static class ProgramWords
{
    /// <summary>What a rule is, for its heading.</summary>
    public const string Rule = "A name of your own, and the steps under it. All the rules are run in order, from top to bottom.";

    /// <summary>What an <c>else</c> is, for its block, which is no step and so has nothing <see cref="Means"/> could be asked of.</summary>
    public const string Else = "Its steps are run when the if above it, and every else if, was false.";

    private const string If = "Its steps are run when its question is true, and skipped when it is not.";
    private const string ElseIf = "Asked only when the if above it, and every else if before it, was false.";

    /// <summary>What a question or an action does, whatever is picked in it. An <c>if</c> says what its question asks.</summary>
    public static string Means(RuleStep step, ProgramFor program) => step switch
    {
        Branch branch => Asks(branch.If, program),
        SetJob => "Makes this product the job, asked for or not. A job set further down replaces it.",
        TakeOrderedWork => "Makes the first work in the queue the job. Work on hold is passed over. A job set further down replaces it.",
        LoadJob { Item: null } =>
            "Loads everything the job is made from. For a product that can be made from different things, name the one to use instead.",
        LoadJob => "Loads for the job, making it from this item. This is how to choose, for a product that can be made from different things.",
        UnloadThis => "Sends everything in the launch pad's hold to Resource Storage.",
        SetTarget =>
            "Picks one thing of this kind for the bot to go to, by the where and sort by lines under it. A bot that has a target already keeps that one.",
        DropTarget => "Lets the bot's target go, so that a target line further down picks again.",
        ReturnToCraft => "Lets the target go and flies home to unload. A target picked further down calls it off, so an exit is often put after it.",
        SetTactics => "How the bot flies at its target. The last one reached counts. When none is reached, the bot flies head on.",
        ExitProgram => "Ends this run of the program. What was set above it stands, and nothing below it is read until the next run.",
        WhereNumber or WhereTag => "Leaves out everything that does not pass. Every where comes before the first sort by.",
        SortBy => "Puts what is left in order, and the first is picked. A second sort by decides between things the first finds equal.",
        _ => throw new ArgumentOutOfRangeException(nameof(step), step, "A step nobody has explained."),
    };

    /// <summary>
    /// What a block in a program says under the pointer: the word's own sentence, then one for each word picked in its lists. The sentence of
    /// <c>min(need, n)</c> is on the very line that says it, where the player who reads it wants to know.
    /// </summary>
    /// <param name="slots">The block's controls (<see cref="ProgramBlocks.Slots"/>), which alone say what is picked on it: a second look through the step's fields would miss a new one.</param>
    public static string About(RuleStep step, ProgramFor program, IReadOnlyList<BlockSlot> slots, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(slots);
        return string.Join("\n\n", slots.Select(s => Picked(s, catalog)).Where(said => said.Length > 0).Prepend(Means(step, program)));
    }

    /// <summary>What is picked in a list, with its word before it, or empty for a control that needs none (<see cref="Means(SlotUse, string, ContentCatalog)"/>).</summary>
    public static string Picked(BlockSlot slot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(slot);
        return Means(slot.Use, slot.Value, catalog) is { Length: > 0 } means
            ? $"{Word(slot.Use, slot.Options.First(o => o.Id == slot.Value))}: {means}"
            : string.Empty;
    }

    /// <summary>
    /// What one choice in a list means, or empty where there is nothing to say: an item has a name of its own, a number is a number, and what a
    /// comparison or an order does is read off it. The one place that says so, for the list and for every block.
    /// </summary>
    public static string Means(SlotUse use, string choice, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return use switch
        {
            SlotUse.Size => Means(Enum.Parse<SizeKind>(choice)),
            SlotUse.Unit => Means(Enum.Parse<SizeUnit>(choice)),
            SlotUse.Kind => OfKind(choice),
            SlotUse.Property => OfProperty(choice),
            SlotUse.Tactic => catalog.Tactic(new TacticId(choice)) is { } tactic ? Means(tactic.Maneuver) : string.Empty,
            SlotUse.Range =>
                "How far off the tactic is flown, as a share of the weapon's best range, which is the furthest a whole shot lands. At best range is the same as 100 %.",
            SlotUse.Item or SlotUse.Comparison or SlotUse.Amount or SlotUse.Number or SlotUse.Percent or SlotUse.Order or SlotUse.Tag => string.Empty,
            _ => throw new ArgumentOutOfRangeException(nameof(use), use, "A control nobody has explained."),
        };
    }

    /// <summary>
    /// How a choice is written on the list. As its option reads, but for the ones that read as part of a line: <c>min(need,</c> has its number and its
    /// bracket in the controls after it.
    /// </summary>
    public static string Word(SlotUse use, SlotOption choice)
    {
        ArgumentNullException.ThrowIfNull(choice);
        return use switch
        {
            SlotUse.Size when choice.Id == nameof(SizeKind.UpToNeed) => $"{choice.Label} n)",
            SlotUse.Unit => Word(Enum.Parse<SizeUnit>(choice.Id)),
            SlotUse.Range => RangeWord,
            _ => choice.Label,
        };
    }

    private const string RangeWord = $"at [n] {RuleText.OfBestRange}";

    private static string Word(SizeUnit unit) => unit == SizeUnit.FullRuns ? RuleText.FullRuns(1) : "pieces or kg";

    /// <summary>What a kind of target is, or empty for one of content nobody has explained.</summary>
    private static string OfKind(string kind) => kind switch
    {
        "rock" => "A rock of the field with something left to cut.",
        "enemy" => "A drone that is not down yet.",
        "scrap" => "What a drone that went down left behind. Any bot that can carry cargo loads it, and no tool is needed.",
        _ => string.Empty,
    };

    /// <summary>
    /// What a property of a target is, or empty for one of content nobody has explained. By its id and in code, as the engine works each of them
    /// out by its id in code: what a property means is what is worked out, and no catalog edit changes that.
    /// </summary>
    private static string OfProperty(string property) => property switch
    {
        "distance" => "How far it is from the bot, in metres.",
        "locks" => "How many other bots of the crew have it as their target. 0 is one that nobody else is going for.",
        "load" => "How much it has left to bring home, in kilograms.",
        "strength" => "How much damage it can still take.",
        "aims" => "Whom it has as its target: 'this' is the bot that asks, 'friend' another bot of the crew, and 'nobody' no one at all.",
        _ => string.Empty,
    };

    /// <summary>
    /// Every word a program of this kind may say now, in the order a program is written in. Items are left out: each has a name of its own, and
    /// the language has nothing to add to it.
    /// </summary>
    public static IReadOnlyList<ProgramWordGroup> For(ProgramFor program, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        return new Listing(program, snapshot, catalog).Groups();
    }

    private static string Asks(RuleCondition condition, ProgramFor program) => condition switch
    {
        FactHolds { Fact: Fact.HasNoJob } => "True when nothing is loaded or being made here, and no line above has set a job.",
        FactHolds { Fact: Fact.HasOrderedWork } => "True when there is unfinished work in the queue here. Work on hold does not count.",
        FactHolds { Fact: Fact.JobNeedsMaterial } => "True when a line above has set a job, and nothing is loaded for it yet.",
        FactHolds { Fact: Fact.JobLacksMaterial } => "True when a job is set and storage has too little set aside for its first run. It is the place to make what is missing.",
        FactHolds { Fact: Fact.JobIsOrderedWork } => "True when the job was taken from the queue, and false when a line named its product.",
        FactHolds { Fact: Fact.HasNoTarget } => "True when the bot has nothing picked to go to.",
        FactHolds { Fact: Fact.CarriesCargo } => program.IsBot
            ? "True when the bot carries any cargo at all."
            : "True when there is anything in the launch pad's own hold to unload.",
        FactHolds { Fact: Fact.AtCraft } => "True while the bot is docked at its craft.",
        FactHolds { Fact: Fact.CannotFire } => "True when the bot's weapon is broken, or the bot is short of the power to fire it.",
        NeedIs => "How much of the item all the tasks aboard still lack, less what is being made or on its way. What storage has already set aside for them is not counted.",
        StockIs => "How much of the item is free in Resource Storage. What is set aside for another task does not count.",
        StockCovers => "True when enough of the item is free in Resource Storage for so many full runs of the job, or for all of the job when it is smaller. False while no job is set.",
        StorageFillIs => "How full Resource Storage is.",
        CargoFillIs => "How full the bot is, of all that it can carry.",
        ArmourIs => "How much is left of the bot's armour. A bot with none fitted reads 0 %.",
        TargetDistanceIs => "How far the bot is from its target, in metres. Never true while it has no target.",
        AnyMatches => "True when one thing of this kind passes every where line under it. With no where line, true when there is one at all.",
        _ => throw new ArgumentOutOfRangeException(nameof(condition), condition, "A question nobody has explained."),
    };

    private static string Means(SizeKind size) => size switch
    {
        SizeKind.Exactly => "This much, needed or not. Of queued work, never more than is left of it.",
        SizeKind.UpToNeed =>
            "What is needed, and never more than n. With n at 10 full runs: if 3 are needed it makes 3, and if 20 are needed it makes 10. If nothing is needed, no job is set.",
        SizeKind.All => "All that is left of the queued work.",
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, "A size nobody has explained."),
    };

    private static string Means(SizeUnit unit) => unit switch
    {
        SizeUnit.FullRuns => "As much of the product as the machine makes in one run. A smaller run takes just as long.",
        SizeUnit.Amount => "The product itself, counted or weighed, in place of full runs.",
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "A unit nobody has explained."),
    };

    /// <summary>What a tactic of this maneuver does.</summary>
    public static string Means(Maneuver maneuver) => maneuver switch
    {
        Maneuver.HeadOn => "Closes to the weapon's best range and holds it there.",
        Maneuver.Circle => "Flies round the target at the weapon's best range.",
        Maneuver.BreakDistance => "Flies straight away from the target, and keeps it as the target.",
        Maneuver.Retreat => "Flies to the craft and stays aboard. Once it is there, its program is off for the rest of the trip.",
        _ => throw new ArgumentOutOfRangeException(nameof(maneuver), maneuver, "A maneuver nobody has explained."),
    };

    /// <summary>
    /// One kind of program's list, from the blocks it is offered and the lists on them. The steps the examples are made of are looked for among those same
    /// blocks, so an example names no product the vessel cannot make and no word it has yet to find.
    /// </summary>
    private sealed class Listing(ProgramFor program, WorldSnapshot snapshot, ContentCatalog catalog)
    {
        private readonly IReadOnlyList<ProgramBlock> _blocks = ProgramBlocks.For(program, snapshot, catalog);
        private readonly IReadOnlyList<TargetKind> _kinds = ProgramBlocks.KindsFor(program, catalog);

        /// <summary>Every control on the blocks. A fresh block's lists offer all that may be picked in them, so the words nobody sees until a list is opened are here.</summary>
        private IReadOnlyList<BlockSlot> Controls => _controls ??= _blocks.SelectMany(b => ProgramBlocks.Slots(b.Step, program, snapshot, catalog)).ToList();

        private IReadOnlyList<BlockSlot>? _controls;

        public IReadOnlyList<ProgramWordGroup> Groups()
        {
            var groups = new List<ProgramWordGroup>();
            Add("THE PROGRAM", Frame());
            Add("QUESTIONS", _blocks.Where(b => b.Step is Branch).Select(Of));
            Add("ACTIONS", _blocks.Where(b => b.Step is not (Branch or TargetStage or ExitProgram)).Select(Of));
            Add("SIZES", Sizes());
            Add("PICKING A TARGET", _blocks.Where(b => b.Step is TargetStage).Select(Of)
                .Concat(Choices(SlotUse.Kind, kind => Nearest(new TargetKindId(kind)))).Concat(Properties()));
            Add("TACTICS", Choices(SlotUse.Tactic, tactic => new SetTactics(new TacticId(tactic))).Concat(Range()));
            Add("COMPARING", new[]
            {
                Word(string.Join("  ", Enum.GetValues<Comparison>().Select(RuleText.Symbol)), "Less than, at most, equal to, not equal to, at least, more than.", Full()),
            });
            return groups;

            void Add(string title, IEnumerable<ProgramWord> words)
            {
                var list = words.ToList();
                if (list.Count > 0)
                {
                    groups.Add(new ProgramWordGroup(title, list));
                }
            }
        }

        private IEnumerable<ProgramWord> Frame()
        {
            var first = program.IsBot ? When(new FactHolds(Fact.CarriesCargo), new ReturnToCraft()) : When(Asked(), Act());
            var second = program.IsBot ? When(new FactHolds(Fact.HasNoTarget), Act()) : Next();
            yield return new ProgramWord("rule", Rule, first, Printed(first));
            yield return Word("if", If, first);
            yield return Word("else if", ElseIf, first with { Else = new[] { second } });
            yield return Word("else", Else, first with { Else = second.Then });
            yield return Of(_blocks.Single(b => b.Step is ExitProgram));
        }

        private ProgramWord Of(ProgramBlock block) => Word(
            block.Step is Branch ? block.Words : $"{block.Keyword.ToLowerInvariant()} {block.Words}".TrimEnd(),
            Means(block.Step, program),
            Shown(block.Step));

        /// <summary>What the lists of one sort offer, each choice once.</summary>
        private IEnumerable<ProgramWord> Choices(SlotUse use, Func<string, RuleStep> shows) => Controls
            .Where(c => c.Use == use)
            .SelectMany(c => c.Options)
            .DistinctBy(o => o.Id)
            .Select(o => Word(ProgramWords.Word(use, o), Means(use, o.Id, catalog), shows(o.Id)));

        private IEnumerable<ProgramWord> Sizes()
        {
            foreach (var size in Choices(SlotUse.Size, id => Enum.Parse<SizeKind>(id) switch
            {
                SizeKind.All => new TakeOrderedWork(JobSize.All),
                SizeKind.UpToNeed => Make(new JobSize(SizeKind.UpToNeed, SizeUnit.FullRuns, 10)),
                _ => Make(JobSize.FullRuns(2)),
            }))
            {
                yield return size;
            }

            // Not off the lists: queued work is sized in full runs too, and with no list to pick another unit from.
            if (_blocks.Any(b => b.Step is TakeOrderedWork))
            {
                yield return Word(ProgramWords.Word(SizeUnit.FullRuns), Means(SizeUnit.FullRuns), new TakeOrderedWork(JobSize.FullRuns(1)));
            }

            if (Product is { } made)
            {
                yield return Word(ProgramWords.Word(SizeUnit.Amount), Means(SizeUnit.Amount), Make(new JobSize(SizeKind.Exactly, SizeUnit.Amount, Some(made))));
            }
        }

        /// <summary>What the vessel may ask of each kind it may name, each once: a rock and a heap of scrap have one load between them.</summary>
        private IEnumerable<ProgramWord> Properties() => _kinds
            .SelectMany(k => ProgramBlocks.PropertiesFor(k, snapshot, catalog).Select(p => (Kind: k, Property: p)))
            .DistinctBy(p => p.Property.Id)
            .Select(p => Word(p.Property.Label, OfProperty(p.Property.Id), new SetTarget(p.Kind.Id, new[] { Asking(p.Property) })));

        private static TargetStage Asking(TargetProperty property) =>
            property.Type == PropertyType.Tag ? new WhereTag(property.Id, Comparison.Equal, property.Values[0])
            : property.Id == TargetProperties.Locks.Id ? new WhereNumber(property.Id, Comparison.LessThan, 1)
            : new SortBy(property.Id, property.Unit == "kg" ? SortOrder.High : SortOrder.Low);

        /// <summary>The number on a tactic, once it may be said. From the tactics and not off the lists: a fresh block has the first tactic, which need not hold a range.</summary>
        private IEnumerable<ProgramWord> Range()
        {
            if (ProgramBlocks.MaySay(ProgramFinds.TacticRange, snapshot, catalog) && Tactics.FirstOrDefault(t => t.Range is not null) is { Range: { } range } held)
            {
                yield return Word(RangeWord, Means(SlotUse.Range, ProgramBlocks.AtAShareOfIt, catalog), new SetTactics(held.Id, range.Least));
            }
        }

        private IEnumerable<TacticDefinition> Tactics =>
            ProgramBlocks.TacticsFor(program, catalog).Where(t => ProgramBlocks.MaySay(ProgramFinds.Of(t.Id), snapshot, catalog));

        private ItemId? Product => _blocks.Select(b => b.Step).OfType<SetJob>().FirstOrDefault()?.Product;

        /// <summary>The steps that show a block at work: a question with something to do, and an action under the question it usually answers.</summary>
        private RuleStep Shown(RuleStep step) => step switch
        {
            Branch { If: var asked } => asked switch
            {
                NeedIs need => When(need, new SetJob(need.Item, new JobSize(SizeKind.UpToNeed, SizeUnit.FullRuns, 1))),
                StockCovers covers => When(covers, new LoadJob(covers.Item)),
                StockIs stock => Product is { } made
                    ? When(new StockIs(made, Comparison.LessThan, Some(made)), new SetJob(made, JobSize.FullRuns(1)))
                    : When(stock with { Compare = Comparison.LessThan, Amount = Some(stock.Item) }, Act()),
                FactHolds { Fact: Fact.JobNeedsMaterial or Fact.JobIsOrderedWork } => When(asked, new LoadJob(null)),
                FactHolds { Fact: Fact.JobLacksMaterial } => When(asked, Make(new JobSize(SizeKind.UpToNeed, SizeUnit.FullRuns, 1))),
                FactHolds { Fact: Fact.CarriesCargo } or CargoFillIs => When(asked, program.IsBot ? new ReturnToCraft() : Act()),
                ArmourIs or FactHolds { Fact: Fact.CannotFire } or AnyMatches => When(asked, Leave()),
                TargetDistanceIs => When(asked, _blocks.Any(b => b.Step is DropTarget) ? new DropTarget() : Leave()),
                _ => When(asked, Act()),
            },
            LoadJob { Item: null } => When(new FactHolds(Fact.JobNeedsMaterial), step),
            LoadJob { Item: { } item } => When(new StockCovers(item, 1), step),
            UnloadThis => When(new FactHolds(Fact.CarriesCargo), step),
            ReturnToCraft => When(new FactHolds(Fact.CarriesCargo), step, new ExitProgram()),
            DropTarget when _blocks.FirstOrDefault(b => b.Step is Branch { If: TargetDistanceIs }) is { Step: Branch far } => far with { Then = new[] { step } },
            ExitProgram => Full(),
            WhereNumber or SortBy => new SetTarget(_kinds[0].Id, new[] { (TargetStage)step, new SortBy(TargetProperties.Distance.Id, SortOrder.Low) }),
            _ => step,
        };

        /// <summary>The plainest thing a program of this kind does.</summary>
        private RuleStep Act() =>
            program.IsBot ? _kinds is [var kind, ..] ? Nearest(kind.Id) : new ReturnToCraft()
            : program.Facility == FacilityType.MissionDock ? new UnloadThis()
            : new TakeOrderedWork(JobSize.FullRuns(1));

        private RuleCondition Asked() => new FactHolds(program.Facility == FacilityType.MissionDock ? Fact.CarriesCargo : Fact.HasOrderedWork);

        /// <summary>What a program stops for: a full bot goes home, and a facility leaves a full storage alone.</summary>
        private Branch Full() => program.IsBot
            ? When(new CargoFillIs(Comparison.GreaterOrEqual, 100), new ReturnToCraft(), new ExitProgram())
            : When(new StorageFillIs(Comparison.GreaterOrEqual, 90), new ExitProgram());

        /// <summary>What a facility turns to when its first question was false.</summary>
        private Branch Next() => Product is { } made
            ? When(new NeedIs(made, Comparison.GreaterThan, 0), Make(new JobSize(SizeKind.UpToNeed, SizeUnit.FullRuns, 1)))
            : Full();

        /// <summary>How a bot leaves a fight: by the tactic for it where it may say one.</summary>
        private RuleStep Leave() =>
            Tactics.FirstOrDefault(t => t.Maneuver == Maneuver.Retreat) is { } retreat
                ? new SetTactics(retreat.Id)
                : new ReturnToCraft();

        /// <summary>A job for the first product, or queued work where the vessel can make none yet.</summary>
        private RuleStep Make(JobSize size) => Product is { } made ? new SetJob(made, size) : new TakeOrderedWork(JobSize.FullRuns(1));

        /// <summary>A plausible amount of an item, in its own unit.</summary>
        private long Some(ItemId item) => (catalog.Item(item)?.Unit == ItemUnit.Kilogram ? 200 : 4) * Units.MilliPerUnit;

        private static SetTarget Nearest(TargetKindId kind) => new(kind, new TargetStage[] { new SortBy(TargetProperties.Distance.Id, SortOrder.Low) });

        private static Branch When(RuleCondition asked, params RuleStep[] then) => new(asked, then, null);

        private IReadOnlyList<string> Printed(RuleStep step) => RuleText.Lines(
            new FacilityProgram(new ProgramId("example"), "Example", program, new[] { new ProgramRule("My rule", new[] { step }) }), catalog)
            .Select(l => l.Text).ToList();

        /// <summary>A word with its example, without the rule the steps would stand in.</summary>
        private ProgramWord Word(string word, string means, RuleStep shows) => new(word, means, shows, Printed(shows).Skip(1).ToList());
    }
}
