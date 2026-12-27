using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Programs;

/// <summary>
/// What an action sets (named rules spec, Decision 3): a room's job and its load, a launch pad's unloading, and where a bot
/// goes. Not saved and named by no rule: a program's rules have no kind since the named rules spec, and this is only how
/// the check knows which actions a type of program has. A later action that sets the same thing overwrites the earlier one.
/// <para>
/// It replaced the rule kinds (JOB, LOAD, UNLOAD, TARGET, RETURN) of the facility and mining bot programs specs: every action
/// already said which of them it answered, the heading only repeated it, and its fixed order hid programs the player should
/// be able to write, such as a bot that goes home in the cycle its pick found nothing.
/// </para>
/// </summary>
public enum Sets
{
    /// <summary>The facility's job: <c>job =</c>.</summary>
    Job,

    /// <summary>What is loaded for the job: <c>load</c>.</summary>
    Load,

    /// <summary>A launch pad's unloading: <c>unload this</c>.</summary>
    Unload,

    /// <summary>Where a bot goes: a target, or home (<c>target =</c>, <c>return to craft</c>).</summary>
    Course,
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
/// One rule: a name the player writes and the steps under it (named rules spec, Decision 1). Every rule is run each cycle,
/// in the order listed, its steps like statements; the name says what the rule is for, and is unique in its program so a
/// report or the editor can point at one. What a rule sets is said by its actions, never by a kind.
/// </summary>
public sealed record ProgramRule(string Name, IReadOnlyList<RuleStep> Body);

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

/// <summary><c>job = next queued work, size</c>: the first by rank of what orders ask of this facility, never skipped.</summary>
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

/// <summary>
/// <c>exit</c>: ends the program's run for this cycle (named rules spec, Decision 4). What was set above it stands, and
/// nothing below it, in its rule or any later one, is run. It never touches work in progress: a room runs its program only
/// while empty and a bot only between flights and cuts. Named exit and not stop, because stop reads as halting the room.
/// </summary>
public sealed record ExitProgram : RuleStep;

/// <summary>How a job's number of batches is said.</summary>
public enum SizeKind
{
    /// <summary>This many.</summary>
    Batches,

    /// <summary><c>min(need, n)</c>: what is needed, turned into batches and rounded up, and at most this many.</summary>
    UpToNeed,

    /// <summary>Everything left of the queued work.</summary>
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
    /// How many lots of queued work this is, of those the order has <paramref name="left"/>. The call and the
    /// inspector both ask it, so the job a room waits to load reads as much as it will call for.
    /// </summary>
    public int OfOrdered(int left, RunShape shape) => Kind == SizeKind.All ? left : Math.Min(Lots(shape), left);

    /// <summary>The lots of so many full runs, held at the most a job can have: a run may be of any number.</summary>
    public int Lots(RunShape shape) => (int)Math.Min(int.MaxValue, (long)Batches * shape.FullRun);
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

    /// <summary>A bot holds a cut rock's load, or a launch pad's own hold has something free to unload.</summary>
    CarriesCargo,

    /// <summary>A bot is docked at its craft.</summary>
    AtCraft,

    /// <summary>
    /// There is a job, and what is set aside for its task is less than one run (tasks book their material spec, Decision 6).
    /// One run and not the whole task, because one run is what a load needs to start: a facility with several queued makes
    /// the one it has the parts for before the parts of the rest.
    /// </summary>
    JobLacksMaterial,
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
/// <c>cargo is &gt;= n % full</c>: how full a bot is, of what it can carry (seeded rock field spec, Decision 7). A percent
/// and not an amount, so a program that fills its bot up still does when a better bot carries more; and beside
/// <see cref="Fact.CarriesCargo"/>, which is all a bot could ask when every rock was a whole load.
/// </summary>
public sealed record CargoFillIs(Comparison Compare, int Percent) : RuleCondition;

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

    /// <summary>What <see cref="CargoFillIs"/> compares, rounded down, so only a full bot reads 100. 0 for any facility.</summary>
    int CargoPercentFull { get; }

    /// <summary>
    /// Whether enough is free for this many batches of the job made from the item: false for a job it cannot be made from,
    /// and null while there is no job, which reads false and is not something the facility lacks.
    /// </summary>
    bool? StockCovers(ItemId item, int batches);
}

/// <summary>
/// One cycle of a program as the runner runs it (named rules spec, Decision 2): the readings, and <see cref="Do"/>, which
/// applies an action where it is reached, so the conditions below read what it did. A room's cycle applies to the call it is
/// working out and never to the world; a bot's to the bot. The runner hands it every action reached, never a
/// <see cref="Branch"/> or an <see cref="ExitProgram"/>; what an action comes to, and which overwrites which, is the cycle's.
/// </summary>
public interface IProgramCycle : IRuleReadings
{
    void Do(RuleStep action);
}
