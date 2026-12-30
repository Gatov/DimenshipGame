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

    /// <summary>How a bot flies a fight: <c>tactics =</c>. Apart from <see cref="Course"/>, so that a pick below leaves the tactic above it standing.</summary>
    Tactics,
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

/// <summary><c>job = product, size</c>: this much of the product, whoever wants it.</summary>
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

/// <summary>
/// <c>tactics = circle</c>: how the bot flies at the enemy it has as its target (fighter programs spec, Decisions 15 to 18). Beside the
/// target and never instead of it, and it changes nothing about shooting. The last one a run reaches is flown until the next run, and with
/// none reached the bot flies <see cref="Maneuver.HeadOn"/>: a tactic kept from an earlier tick would be a reason nobody can read off the
/// program.
/// <para>
/// <paramref name="RangePercent"/> is the distance a tactic that holds one is flown at, in percent of the weapon's best range (Decision 11), or null
/// for the best range itself. A share and no length, so that one program serves a gun of 25 m and one of 60. Said by the program and by nothing
/// else: a bot told to stay further off than its gun reaches stays there and hits nothing.
/// </para>
/// </summary>
public sealed record SetTactics(TacticId Tactic, int? RangePercent = null) : RuleStep;

/// <summary>
/// <c>drop target</c>: from this line on the flier has no target, so a pick below it in the same cycle picks again (fighter programs spec,
/// Decision 22). An action of its own and not a limit on the pick, because a target is kept until it is gone: without it a bot chases one
/// that got away while another shoots at it, and no question about distance could change that. With no target it does nothing.
/// </summary>
public sealed record DropTarget : RuleStep;

/// <summary><c>return to craft</c>: fly home and unload, dropping the target.</summary>
public sealed record ReturnToCraft : RuleStep;

/// <summary>
/// <c>exit</c>: ends the program's run for this cycle (named rules spec, Decision 4). What was set above it stands, and
/// nothing below it, in its rule or any later one, is run. It never touches work in progress: a room runs its program only
/// while empty and a bot only between flights and cuts. Named exit and not stop, because stop reads as halting the room.
/// </summary>
public sealed record ExitProgram : RuleStep;

/// <summary>How a job's size is said. It is written by its word (<see cref="Content.Json.ProgramJson"/>) and never by its number.</summary>
public enum SizeKind
{
    /// <summary>This much.</summary>
    Exactly,

    /// <summary><c>min(need, n)</c>: what is needed, and at most this much.</summary>
    UpToNeed,

    /// <summary>Everything left of the queued work.</summary>
    All,
}

/// <summary>What a size's number counts (batch size spec, Decision 4).</summary>
public enum SizeUnit
{
    /// <summary>Full runs of the machine on whatever the job is, so the size grows when the machine is upgraded.</summary>
    FullRuns,

    /// <summary>The product itself, in milli-units: pieces or kilograms. Only a line that names a product can say it.</summary>
    Amount,
}

/// <summary>
/// How much a job is for (batch size spec, Decision 4). <see cref="Number"/> is 0 for <see cref="SizeKind.All"/>, which has no
/// number of its own, and in <see cref="SizeUnit.FullRuns"/> or milli-units otherwise.
/// <para>
/// Both units are wanted. A reactor's program does not know its source until it loads, and ten full runs is another weight from
/// each, so an amount cannot say "look again after ten runs". And four Components is no number of runs at all. A job was once
/// never made past what was needed whatever its program said; <c>min(need, n)</c> now says it, so no limit here is one the
/// player did not write.
/// </para>
/// </summary>
public readonly record struct JobSize(SizeKind Kind, SizeUnit Unit, long Number)
{
    /// <summary>All of the queued work.</summary>
    public static JobSize All => new(SizeKind.All, SizeUnit.FullRuns, 0);

    /// <summary>So many full runs.</summary>
    public static JobSize FullRuns(int runs) => new(SizeKind.Exactly, SizeUnit.FullRuns, runs);

    /// <summary>
    /// The lots this comes to, by one recipe on one machine, rounded up. <paramref name="need"/> is what is needed of the
    /// product, and <paramref name="left"/> the lots left of the queued work it is for, or null for a product.
    /// <para>
    /// The call, its unmet sources and the inspector all ask it, so the job a facility waits to load reads as much as it will
    /// call for. Held at the most a job can have, since a full run may be of any number.
    /// </para>
    /// </summary>
    public int Lots(SchematicDefinition recipe, RunShape shape, long need, int? left)
    {
        var number = Unit == SizeUnit.FullRuns ? Number * shape.FullRun : recipe.LotsFor(Number);
        var lots = Kind switch
        {
            SizeKind.All => left ?? throw new InvalidOperationException("Only queued work has an all."),
            SizeKind.UpToNeed => Math.Min(number, recipe.LotsFor(need)),
            _ => left is { } most ? Math.Min(number, most) : number,
        };
        return (int)Math.Min(int.MaxValue, lots);
    }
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

    /// <summary>
    /// A bot's weapon is broken, or it is short of the power for it (drone swarm spec, Decision 13). A bot with no weapon cannot
    /// fire either.
    /// </summary>
    CannotFire,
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
/// <c>storage has item for n runs</c> of the job: for so many full runs, or for all of the job when it is smaller. Its own
/// word and not a <see cref="StockIs"/> with a number, because how much a run takes depends on the product: a number that was
/// right for Basic Metals would be wrong the day the same rule loaded for something else.
/// </summary>
public sealed record StockCovers(ItemId Item, int Runs) : RuleCondition;

/// <summary><c>storage is &lt; n % full</c>: how full Resource Storage is.</summary>
public sealed record StorageFillIs(Comparison Compare, int Percent) : RuleCondition;

/// <summary>
/// <c>cargo is &gt;= n % full</c>: how full a bot is, of what it can carry (seeded rock field spec, Decision 7). A percent
/// and not an amount, so a program that fills its bot up still does when a better bot carries more; and beside
/// <see cref="Fact.CarriesCargo"/>, which is all a bot could ask when every rock was a whole load.
/// </summary>
public sealed record CargoFillIs(Comparison Compare, int Percent) : RuleCondition;

/// <summary>
/// <c>armour is &lt; n %</c>: what is left of a bot's armour, of what it left with (drone swarm spec, Decision 13). A percent, as
/// <see cref="CargoFillIs"/> is, so that a retreat written for one plate still holds for a heavier. A bot with none fitted reads
/// 0, so a program that retreats on it keeps a bare bot at the craft.
/// </summary>
public sealed record ArmourIs(Comparison Compare, int Percent) : RuleCondition;

/// <summary>
/// <c>target distance is &gt; n m</c>: how far the flier's target is from it, in milli-metres (fighter programs spec, Decision 22). False
/// whatever it compares with while there is no target, which has no distance: read as 0 it would call nothing near.
/// </summary>
public sealed record TargetDistanceIs(Comparison Compare, long Amount) : RuleCondition;

/// <summary>
/// <c>if any kind</c>, then the where lines one thing has to pass, each and all of them (fighter programs spec, Decision 9). It is true of one
/// thing that passes every line, and never of two that pass one each. With no line it asks whether there is any at all.
/// <para>
/// No count, no comparison and no sort: it asks whether, and a target's stages ask which. The lines are a target's own, so one that has
/// learned to say which enemy to go for can say which to be wary of. Its list may hold a sort all the same, which
/// <see cref="ProgramCheck"/> refuses, so that a file with one is told so by path. Equality compares the lines by what they say, as
/// <see cref="SetTarget"/>'s does.
/// </para>
/// </summary>
public sealed record AnyMatches(TargetKindId Kind, IReadOnlyList<TargetStage> Where) : RuleCondition
{
    public bool Equals(AnyMatches? other) =>
        other is not null && Kind == other.Kind && Where.SequenceEqual(other.Where);

    public override int GetHashCode() =>
        Where.Aggregate(Kind.GetHashCode(), HashCode.Combine);
}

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

    /// <summary>What <see cref="ArmourIs"/> compares, rounded down, so only armour with no mark on it reads 100. 0 for any facility.</summary>
    int ArmourPercent { get; }

    /// <summary>What <see cref="TargetDistanceIs"/> compares, in milli-metres, or null with no target. Null for any facility.</summary>
    long? TargetDistance { get; }

    /// <summary>Whether <see cref="AnyMatches"/> holds: some thing of the kind passes every line. False for any facility.</summary>
    bool Any(TargetKindId kind, IReadOnlyList<TargetStage> where);

    /// <summary>
    /// Whether enough is free for this many full runs of the job made from the item, or for all of it when it is smaller: false for a job it cannot be made from,
    /// and null while there is no job, which reads false and is not something the facility lacks.
    /// </summary>
    bool? StockCovers(ItemId item, int runs);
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
