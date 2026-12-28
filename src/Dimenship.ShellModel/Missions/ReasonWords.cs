using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Programs;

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

    private const string AtTheCraft = "AT THE CRAFT";

    public static string Sentence(string name, string doing, string cause) => $"{name}{Dot}{doing}{Dot}{cause}";

    /// <summary>A flight: <c>FLYING TO ROCK 5</c>, or <c>FLYING HOME</c> for <paramref name="rock"/> 0, the craft.</summary>
    public static string Flying(int rock) => rock == 0 ? $"{ReplayWords.Flying} HOME" : $"{ReplayWords.Flying} TO ROCK {Number(rock)}";

    public static string Cutting(int rock) => $"{ReplayWords.Cutting} ROCK {Number(rock)}";

    public static string Unloading => ReplayWords.Unloading;

    /// <summary>A stand of any kind, and where: <c>WAITING AT ROCK 3</c>, <c>HOLDING CARGO AT THE CRAFT</c>, <c>IDLE AT THE CRAFT</c>.</summary>
    public static string Standing(LaneKind kind, int rock) => $"{ReplayWords.Of(kind)} {(rock == 0 ? AtTheCraft : $"AT ROCK {Number(rock)}")}";

    /// <summary>
    /// A pick: the rule, the line that ordered the rocks (the first sort, or the target itself where nothing sorts), and
    /// how many rocks it chose among.
    /// </summary>
    public static string Picked(string rule, string line, int among) => $"{Heading(rule)}: {line}, first of {Number(among)}";

    /// <summary>A pick that found nothing because one stage refused every rock.</summary>
    public static string Refused(string rule, string stage, int rocks) => $"{Heading(rule)}: {stage} refused {Rocks(rocks)}";

    /// <summary>A pick that found nothing, the rocks refused by more than one stage between them.</summary>
    public static string Filtered(string rule, int rocks) => $"{Heading(rule)}: its filters refused {Rocks(rocks)}";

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

    /// <summary>A rock a pick weighed: its number, its readings, and what became of it.</summary>
    public static string Row(int rock, IEnumerable<string> readings, string outcome) =>
        string.Join(Dot, readings.Prepend($"ROCK {Number(rock)}").Append(outcome));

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
    public static string More(int rocks) => $"+ {Number(rocks)} MORE {(rocks == 1 ? "ROCK" : "ROCKS")}";

    /// <summary>A rule's name as the program's text heads it.</summary>
    private static string Heading(string rule) => rule.ToUpperInvariant();

    private static string Rocks(int rocks) => rocks == 1 ? "the only rock left" : $"all {Number(rocks)} rocks left";

    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
