using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Programs;

/// <summary>
/// What a rule decides (<c>docs/superpowers/specs/2026-12-18-facility-programs-design.md</c>, Decision 1).
/// A factory or a reactor has <see cref="Job"/> and <see cref="Load"/> rules, a launch pad
/// <see cref="Unload"/> ones, and a rule takes only its kind's actions.
/// <para>
/// Two kinds and not one list, because they answer two questions at two moments: what to do next, and
/// what to bring for it. A program that mixed them would have to say in every line which of the two it
/// was about, and the number a job is for would depend on where a load happened to stand.
/// </para>
/// </summary>
public enum RuleKind
{
    /// <summary>Sets the facility's job.</summary>
    Job,

    /// <summary>Loads for the job it has.</summary>
    Load,

    /// <summary>Unloads a launch pad.</summary>
    Unload,

    /// <summary>Chooses the rock a bot works (mining bot programs spec, Decision 2).</summary>
    Target,

    /// <summary>Sends a bot home to its craft, read before its TARGET rules.</summary>
    Return,
}

/// <summary>
/// The program one facility runs: a list of rules for one type of facility. It speaks of the facility
/// running it, <c>this</c>, and names no facility at all, which is what lets two factories share one.
/// <para>
/// The tree under it is the only form of a program there is. <see cref="RuleText"/> prints it,
/// <see cref="RuleRunner"/> runs it, the save and the content file write it, and the editor changes it: a
/// second form kept for any of those could say one thing while the vessel did another.
/// </para>
/// <para>
/// It may hold no rules. Such a program does nothing, and the facility running it says so; whether the
/// player should be warned is for the screens and not for this tree (the owner, 2026-12-19).
/// </para>
/// </summary>
public sealed record FacilityProgram(ProgramId Id, string Label, ProgramFor For, IReadOnlyList<ProgramRule> Rules)
{
    /// <summary>
    /// Whether any line takes work orders have for the facility. Without one an order placed here waits for ever, so
    /// the planner passes such a facility over, and the facility, the order and the plan say so by this one question.
    /// </summary>
    public bool TakesOrderedWork => ProgramPath.Any(Rules, step => step is TakeOrderedWork);
}

/// <summary>
/// One rule: steps of one kind, read in order until one of them acts. Rules of a kind are read in the
/// order listed, and the first action reached in any of them wins.
/// </summary>
public sealed record ProgramRule(RuleKind Kind, IReadOnlyList<RuleStep> Body);

/// <summary>
/// One step of a rule: a closed set of records, so that a step the tree can hold is one that the text,
/// the runner and the check all know.
/// </summary>
public abstract record RuleStep;

/// <summary>
/// <c>if condition</c>, and what is done when it is false. <paramref name="Else"/> is null for no
/// <c>else</c>; an empty one is an <c>else</c> the player has put down and not filled, which the editor
/// must be able to show and <see cref="ProgramCheck"/> refuses. An <c>else</c> holding one
/// <see cref="Branch"/> and nothing more is the text's <c>else if</c>.
/// </summary>
public sealed record Branch(RuleCondition If, IReadOnlyList<RuleStep> Then, IReadOnlyList<RuleStep>? Else) : RuleStep
{
    /// <summary>The <c>else if</c> this goes on to, or null: the one place that says when an <c>else</c> is read as one.</summary>
    public Branch? ElseIf => Else is [Branch next] ? next : null;
}

/// <summary><c>job = product, size</c>: this many batches of the product, whoever wants it.</summary>
public sealed record SetJob(ItemId Product, JobSize Size) : RuleStep;

/// <summary><c>job = next ordered work, size</c>: the first by rank of what orders ask of this facility, never skipped.</summary>
public sealed record TakeOrderedWork(JobSize Size) : RuleStep;

/// <summary>
/// <c>load item for job</c>, or <c>load what job needs</c> when <paramref name="Item"/> is null. For a
/// product made from several things the item named is what fixes the recipe, so the source is chosen here
/// and not in the rule that set the job.
/// </summary>
public sealed record LoadJob(ItemId? Item) : RuleStep;

/// <summary><c>unload this</c>: what the pad's UNLOAD button does.</summary>
public sealed record UnloadThis : RuleStep;

/// <summary>
/// <c>target = kind</c>, then the stages that pick one thing of that kind (target picker spec, Decision 1): its
/// <c>where</c>s filter, its <c>sort by</c>s order top to bottom, the engine breaks what is still tied by the lower
/// number, and the first that remains is the target (<see cref="TargetPicker"/>). It is the action reached even when
/// nothing is left: the bot then has no target, and the lines below are not read, as a facility's <c>job =</c> for
/// something it cannot make stops there (mining bot programs spec, Decision 2). The bot's fitting does the work on the
/// thing; no line says "cut".
/// <para>
/// It replaced <c>nearest|farthest rock with locks</c>: a fixed pair of words fitted mining and nothing else, while a
/// kind, filters and sort keys say focus fire and scavenging in the same blocks. Equality compares the stages by what
/// they say, as a record's own would compare the list by reference, so two programs written alike are alike.
/// </para>
/// </summary>
public sealed record SetTarget(TargetKindId Kind, IReadOnlyList<TargetStage> Stages) : RuleStep
{
    public bool Equals(SetTarget? other) =>
        other is not null && Kind == other.Kind && Stages.SequenceEqual(other.Stages);

    public override int GetHashCode() =>
        Stages.Aggregate(Kind.GetHashCode(), HashCode.Combine);
}

/// <summary><c>return to craft</c>: fly home and unload, dropping the target.</summary>
public sealed record ReturnToCraft : RuleStep;

/// <summary>How a job's number of batches is said.</summary>
public enum SizeKind
{
    /// <summary>This many.</summary>
    Batches,

    /// <summary><c>min(need, n)</c>: what is needed, turned into batches and rounded up, and at most this many.</summary>
    UpToNeed,

    /// <summary>Everything left of the ordered work.</summary>
    All,
}

/// <summary>
/// How many batches a job is for. <see cref="Batches"/> is 0 for <see cref="SizeKind.All"/>, which has no
/// number of its own. A job was once never made past what was needed whatever its program said;
/// <c>min(need, n)</c> now says it, so no limit here is one the player did not write (Decision 3).
/// </summary>
public readonly record struct JobSize(SizeKind Kind, int Batches)
{
    /// <summary>
    /// How many batches of ordered work this is, of the runs the order has <paramref name="left"/>. The call and the
    /// inspector both ask it, so the job a room waits to load reads as many batches as it will call for.
    /// </summary>
    public int OfOrdered(int left) => Kind == SizeKind.All ? left : Math.Min(Batches, left);
}

/// <summary>What a facility can say of itself that is true or false with nothing to name (Decision 6).</summary>
public enum Fact
{
    /// <summary>Nothing is loaded, being made or waiting to be put down.</summary>
    HasNoJob,

    /// <summary>An order that is not held has unfinished work here.</summary>
    HasOrderedWork,

    /// <summary>There is a job, and nothing has been loaded for it.</summary>
    JobNeedsMaterial,

    /// <summary>The job came from an order.</summary>
    JobIsOrderedWork,

    /// <summary>A bot has no rock as its target.</summary>
    HasNoTarget,

    /// <summary>A bot holds a cut rock's load.</summary>
    CarriesCargo,

    /// <summary>A bot is docked at its craft.</summary>
    AtCraft,
}

/// <summary>
/// What an <c>if</c> tests. Closed records again, so that the operand a word takes is part of the word:
/// one record with an optional item and an optional number could hold <c>need</c> with nothing needed.
/// </summary>
public abstract record RuleCondition;

/// <summary>A <see cref="Programs.Fact"/> holds.</summary>
public sealed record FactHolds(Fact Fact) : RuleCondition;

/// <summary><c>need item &gt; n</c>: how much of it is asked for and neither free, being made nor on its way, in milli-units.</summary>
public sealed record NeedIs(ItemId Item, Comparison Compare, long Amount) : RuleCondition;

/// <summary><c>storage has item &gt;= n</c>: how much of it is free in Resource Storage, in milli-units.</summary>
public sealed record StockIs(ItemId Item, Comparison Compare, long Amount) : RuleCondition;

/// <summary>
/// <c>storage has item for n batches</c> of the job. Its own word and not a <see cref="StockIs"/> with a
/// number, because how much a batch takes depends on the product: a number that was right for Basic Metals
/// would be wrong the day the same rule loaded for something else.
/// </summary>
public sealed record StockCovers(ItemId Item, int Batches) : RuleCondition;

/// <summary><c>storage is &lt; n % full</c>: how full Resource Storage is.</summary>
public sealed record StorageFillIs(Comparison Compare, int Percent) : RuleCondition;

/// <summary>
/// What a facility answers when its program asks. An interface and not the engine's state, so the language
/// is tested on readings alone, and the kernel decides in one place how a facility answers them.
/// </summary>
public interface IRuleReadings
{
    bool Holds(Fact fact);

    /// <summary>What <see cref="NeedIs"/> compares, in milli-units.</summary>
    long Need(ItemId item);

    /// <summary>What <see cref="StockIs"/> compares, in milli-units.</summary>
    long Stock(ItemId item);

    /// <summary>What <see cref="StorageFillIs"/> compares.</summary>
    int StoragePercentFull { get; }

    /// <summary>Whether enough is free for this many batches of the job made from the item. False for a job it cannot be made from.</summary>
    bool StockCovers(ItemId item, int batches);
}
