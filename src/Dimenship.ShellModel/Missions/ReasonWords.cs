using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Trips;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// Every word of a replay's reasons (trip simulation spec, Decision 17), in one place, as <see cref="ReplayWords"/> holds
/// the lanes': the sentence <c>{NAME} · {DOING} · {CAUSE}</c> and the rows that follow it at VERBOSE. It takes no
/// decision; <see cref="ReplayReasons"/> finds the span, the leg and the entry and asks here for the words.
/// <para>
/// A doing begins with the word the lane's legend has for its span (<see cref="ReplayWords.Of"/>), so the sentence and
/// the colour under the pointer name one thing one way. A rule's own line is never written here: a condition, a stage
/// and a target are handed in as <see cref="RuleText"/> printed them, because a second wording of a program's line
/// would be the one that read differently from the editor the day a word changed.
/// </para>
/// </summary>
public static class ReasonWords
{
    /// <summary>What stands between the parts of the sentence and of a row.</summary>
    public const string Dot = " · ";

    public const string NoTargetLine = "NO RULE GAVE IT A TARGET";

    /// <summary>A bot brought down in a fight, from there to the end.</summary>
    public const string Down = "IT IS DOWN";

    /// <summary>A bot aboard after a retreat, whose program nothing runs again (fighter programs spec, Decision 18).</summary>
    public const string SwitchedOff = "IT RETREATED, AND ITS PROGRAM IS OFF";

    private const string AtTheCraft = "AT THE CRAFT";

    public static string Sentence(string name, string doing, string cause) => $"{name}{Dot}{doing}{Dot}{cause}";

    /// <summary>A drone's sentence, which has no cause.</summary>
    public static string Told(string name, string doing) => $"{name}{Dot}{doing}";

    /// <summary>
    /// A flight: <c>FLYING TO ROCK 5</c>, <c>FLYING TO SCRAP 3</c>, or <c>FLYING HOME</c> for <paramref name="number"/> 0, which is the craft.
    /// </summary>
    public static string Flying(int number, TargetNoun what = TargetNoun.Rock) => $"{ReplayWords.Flying} {(number == 0 ? "HOME" : $"TO {One(what, number)}")}";

    public static string Cutting(int rock) => $"{ReplayWords.Cutting} {One(TargetNoun.Rock, rock)}";

    /// <summary>A fight, by who with, <c>FIGHTING DRONE 3</c>, or our bot by its name for a drone, and how it is flown: <c>CIRCLE BY FIGHT</c>.</summary>
    public static string Fighting(string whom, string flown) => $"{ReplayWords.Of(LaneKind.Fighting, whom)}{Dot}{flown}";

    /// <summary>
    /// A tactic with the rule that set it, or with the plain news that none did. A bot that flies head on because nobody told it otherwise is
    /// what a player looks for in their program, and a bare HEAD ON would send them to find a line that is not there. <paramref name="percent"/> is the share of
    /// its best range the line said, null where it said none: <c>HEAD ON AT 120 % BY HOLD</c>.
    /// </summary>
    public static string Flown(string tactic, int? percent, string? rule) =>
        $"{Flown(tactic)}{(percent is { } share ? $" AT {share} %" : "")}{(rule is null ? ", NO RULE SETS ONE" : $" BY {Heading(rule)}")}";

    /// <summary>A tactic alone, which is all that is said of a drone's: its number is a find, and is to be seen in how it flies.</summary>
    public static string Flown(string tactic) => tactic.ToUpperInvariant();

    /// <summary>A retreat, and from whom while the bot still has an enemy to shoot at on the way: <c>RETREATING FROM DRONE 3</c>.</summary>
    public static string Retreating(string? whom) => ReplayWords.Of(LaneKind.Retreating, whom);

    /// <summary>
    /// What a flier's last shot was worth, and what took the rest: <c>LAST SHOT FOR 20: RANGE TOOK 50 %, TURNING 50 % OF THE REST</c>.
    /// <para>
    /// It is <i>for</i> 20 and never <i>did</i> 20: another shot of the same tick may have felled the target first, and this one then did nothing to it.
    /// Turning comes second because the gun follows what range has left it, so the two are no sum; and where range took everything there is
    /// nothing left to say it of.
    /// </para>
    /// </summary>
    public static string LastShot(Shot shot)
    {
        var (range, turning) = (Whole - shot.Shares.Range, Whole - shot.Shares.Following);
        var took = (range, turning) switch
        {
            (0, 0) => "NOTHING LOST",
            (0, _) => $"TURNING TOOK {Percent(turning)}",
            (_, 0) or (Whole, _) => $"RANGE TOOK {Percent(range)}",
            _ => $"RANGE TOOK {Percent(range)}, TURNING {Percent(turning)} OF THE REST",
        };
        return $"LAST SHOT FOR {Number(shot.Damage)}: {took}";
    }

    /// <summary>All of a shot, in the permille its shares are in.</summary>
    private const long Whole = 1000;

    /// <summary>A permille in percent, with its tenth only where it has one: <c>40 %</c>, <c>74.5 %</c>.</summary>
    private static string Percent(long permille) => $"{Number(permille / 10)}{(permille % 10 == 0 ? "" : $".{Number(permille % 10)}")} %";

    /// <summary>Scrap going aboard, by the drone it was: <c>LOADING SCRAP 3</c>.</summary>
    public static string Loading(int drone) => $"{ReplayWords.Loading} {Number(drone)}";

    /// <summary>One thing a target may be, by its number: <c>ROCK 5</c>, <c>DRONE 3</c>, and <c>SCRAP 3</c> for what drone 3 left.</summary>
    public static string One(TargetNoun what, int number) => $"{Noun(what)} {Number(number)}";

    public static string Unloading => ReplayWords.Unloading;

    /// <summary>A drone with nobody to fight, on its circle round the ship.</summary>
    public static string Patrolling => $"{ReplayWords.Patrolling} THE SHIP";

    /// <summary>
    /// A stand of any kind, and where: <c>WAITING AT ROCK 3</c>, <c>HOLDING CARGO AT THE CRAFT</c>, <c>IDLE IN OPEN SPACE</c>. A bot that is
    /// down lies in open space or at whatever it fell beside, and a drone at home is <paramref name="atHome"/>, its own place and no craft.
    /// </summary>
    public static string Standing(LaneKind kind, int number, TargetNoun what = TargetNoun.Rock, bool atHome = false) => $"{ReplayWords.Of(kind)} " + number switch
    {
        0 => atHome ? "AT ITS POST" : AtTheCraft,
        BotLeg.OpenSpace => "IN OPEN SPACE",
        _ => $"AT {One(what, number)}",
    };

    /// <summary>
    /// A pick: the rule, the line that ordered the rocks (the first sort, or the target itself where nothing sorts), and
    /// how many rocks it chose among.
    /// </summary>
    public static string Picked(string rule, string line, int among) => $"{Heading(rule)}: {line}, first of {Number(among)}";

    /// <summary>A pick that found nothing because one stage refused every rock.</summary>
    public static string Refused(string rule, string stage, int rocks, TargetNoun what = TargetNoun.Rock) => $"{Heading(rule)}: {stage} refused {AllLeft(what, rocks)}";

    /// <summary>A pick that found nothing, the rocks refused by more than one stage between them.</summary>
    public static string Filtered(string rule, int rocks, TargetNoun what = TargetNoun.Rock) => $"{Heading(rule)}: its filters refused {AllLeft(what, rocks)}";

    /// <summary>A target of a kind the field has, with none of it left for a filter to refuse: <c>FIGHT: there is no drone left</c>.</summary>
    public static string NoneLeft(string rule, TargetNoun what) => $"{Heading(rule)}: there is no {Plain(what)} left";

    /// <summary>A target of a kind the field has none of.</summary>
    public static string MatchesNothing(string rule, string target) => $"{Heading(rule)}: {target} matches nothing here";

    /// <summary>A return under an <c>if</c>, by its condition.</summary>
    public static string ReturnedIf(string rule, string condition) => $"{Heading(rule)}: if {condition}";

    /// <summary>A return under an <c>else</c>, by the condition that was false.</summary>
    public static string ReturnedElse(string rule, string condition) => $"{Heading(rule)}: else, after if {condition}";

    /// <summary>A return under no <c>if</c> at all, by its own line.</summary>
    public static string Returned(string rule, string line) => $"{Heading(rule)}: {line}";

    public static string Recalled(RecallCause cause) => "THE CRAFT RECALLED IT: " + cause switch
    {
        RecallCause.HoldFull => "THE HOLD IS FULL",
        RecallCause.Cleared => "THE FIELD IS CLEARED",
        RecallCause.WorkLimit => "THE WORK LIMIT IS REACHED",
        RecallCause.AllDown => "EVERY BOT THAT LEFT IS DOWN",
        _ => throw new ArgumentOutOfRangeException(nameof(cause), cause, "A recall with no words."),
    };

    /// <summary>A bot that stays aboard, with what it lacks as <c>BotLackText</c> says it.</summary>
    public static string CannotWork(string lack) => $"IT CANNOT WORK THE FIELD: {lack}";

    /// <summary>
    /// The first verbose row: the tick on screen, the tick the decision in force was made, and for a target kept the
    /// tick it was picked. All from the launch, as the replay's clock and its marks count.
    /// </summary>
    public static string Decided(long tick, long decided, long? picked) =>
        $"TICK {Number(tick)}{Dot}DECIDED AT TICK {Number(decided)}" + (picked is { } at ? $"{Dot}PICKED AT TICK {Number(at)}" : "");

    /// <summary>A rock, or whatever else a pick weighed: its number, its readings, and what became of it.</summary>
    public static string Row(int number, IEnumerable<string> readings, string outcome, TargetNoun what = TargetNoun.Rock) =>
        string.Join(Dot, readings.Prepend(One(what, number)).Append(outcome));

    /// <summary>
    /// One reading of a rock in its property's unit: <c>120 M</c>, <c>1,400 KG</c>, and a count by its label,
    /// <c>1 LOCK</c>, <c>0 LOCKS</c>. <paramref name="amount"/> is the number as <see cref="RuleText"/> writes one of
    /// that property, unit and all.
    /// </summary>
    public static string Reading(TargetProperty property, long value, string amount)
    {
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(amount);
        if (property.Milli)
        {
            return amount.ToUpperInvariant();
        }

        var label = property.Label.ToUpperInvariant();
        return $"{amount} {(value == 1 && label.EndsWith('S') ? label[..^1] : label)}";
    }

    /// <summary>A tag of what a pick weighed: <c>AIMS: FRIEND</c>.</summary>
    public static string Reading(TargetProperty property, string value)
    {
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(value);
        return $"{property.Label.ToUpperInvariant()}: {value.ToUpperInvariant()}";
    }

    /// <summary>A target let go, and the rule that did it: <c>DROPPED DRONE 2 BY LET GO</c>.</summary>
    public static string LetGo(TargetNoun what, int number, string rule) => $"DROPPED {One(what, number)} BY {Heading(rule)}";

    /// <summary>What became of a rock a stage left out, by that stage's line.</summary>
    public static string RefusedBy(string stage) => $"REFUSED BY {stage}";

    /// <summary>A rock's place among those left: <c>1ST</c>, <c>2ND</c>, <c>3RD</c>, <c>11TH</c>, <c>21ST</c>.</summary>
    public static string Place(int place)
    {
        var suffix = (place % 100) is >= 11 and <= 13
            ? "TH"
            : (place % 10) switch { 1 => "ST", 2 => "ND", 3 => "RD", _ => "TH" };
        return Number(place) + suffix;
    }

    /// <summary>The last cell of rows a view is too short to show whole: how many rocks it left out.</summary>
    public static string More(int rocks, TargetNoun what = TargetNoun.Rock) => $"+ {Number(rocks)} MORE {(rocks == 1 ? Plain(what) : Many(what)).ToUpperInvariant()}";

    /// <summary>A rule's name as the program's text heads it.</summary>
    private static string Heading(string rule) => rule.ToUpperInvariant();

    private static string AllLeft(TargetNoun what, int count) => count == 1 ? $"the only {Plain(what)} left" : $"all {Number(count)} {Many(what)} left";

    private static string Noun(TargetNoun what) => what switch
    {
        TargetNoun.Rock => "ROCK",
        TargetNoun.Drone => "DRONE",
        TargetNoun.Scrap => "SCRAP",
        _ => throw new ArgumentOutOfRangeException(nameof(what), what, "A target with no word."),
    };

    /// <summary>One of them in a sentence. Scrap is no countable word, so what a drone left is a heap of it.</summary>
    private static string Plain(TargetNoun what) => what == TargetNoun.Scrap ? "heap of scrap" : Noun(what).ToLowerInvariant();

    private static string Many(TargetNoun what) => what == TargetNoun.Scrap ? "heaps of scrap" : $"{Plain(what)}s";

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}

/// <summary>
/// What sort of thing a pick weighed, for the word it goes by. A program names a kind by its id and a field gives the kinds their meaning, so
/// a reader that called every number a rock would have a fighter fly to <c>ROCK 3</c> in a field with none.
/// </summary>
public enum TargetNoun
{
    Rock,

    /// <summary>A flier of the swarm.</summary>
    Drone,

    /// <summary>What a fallen drone left, by that drone's number.</summary>
    Scrap,
}
