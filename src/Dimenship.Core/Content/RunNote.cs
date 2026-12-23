using System.Globalization;
using Dimenship.Core.Simulation;

// Beside SiteRun's notes of the same names, which stay in Dimenship.Core.Content until SiteRun goes.
namespace Dimenship.Core.Content.Fields;

/// <summary>What a line of a field trip's report is about (seeded rock field spec, Decision 8).</summary>
public enum RunNoteKind
{
    NeverLeft,
    HeldCargo,
    Short,
    HoldFull,
    WorkLimit,
    KeptAtCraft,
    NeverMatched,
    NoRockMatched,

    /// <summary>Bots that had each cut some of a rock were at it as it ran out, and one of them left with room to spare.</summary>
    Split,

    /// <summary>A bot came to a rock another had cut out while it flew, or took the last of as it began.</summary>
    FoundGone,
}

/// <summary>What the bot of one bay took of a rock it split with others, in milli-units, in the cut that ended it.</summary>
public readonly record struct BotShare(int Bay, long Amount);

/// <summary>
/// One line of a field trip's report: what a program made a bot do that the player may want to change, or why the trip
/// ended. Bays and rocks are numbered from 1; a number a note does not use is 0. <see cref="Untargeted"/> is a short
/// trip's rocks no bot ever targeted and <see cref="Shares"/> a split rock's shares in bay order, and each is null on
/// any other note. A split's <see cref="Bay"/> is the first of its bays, which is where it stands in the report.
/// </summary>
public sealed record RunNote(
    RunNoteKind Kind, int Bay, int Rock, int OtherBay, long Ticks, long Amount, IReadOnlyList<int>? Untargeted = null,
    IReadOnlyList<BotShare>? Shares = null)
{
    /// <summary>
    /// The line as the Missions panel shows it: <c>BOTS 1 AND 2 SPLIT ROCK 3: 350 KG EACH</c>. A field's rocks are
    /// weighed, so an amount reads in kilograms.
    /// </summary>
    public static string Text(RunNote note)
    {
        ArgumentNullException.ThrowIfNull(note);
        return note.Kind switch
        {
            RunNoteKind.NeverLeft => $"BOT {note.Bay} NEVER LEFT: NO RULE GAVE IT A TARGET",
            RunNoteKind.HeldCargo => $"BOT {note.Bay} HELD CARGO {note.Ticks} S: NO RULE RETURNS IT",
            RunNoteKind.Short => note.Untargeted is { Count: > 0 } rocks
                ? $"{Number(note.Amount)} KG SHORT: NO BOT TARGETED {RocksWords(rocks)}"
                : $"{Number(note.Amount)} KG SHORT",
            RunNoteKind.HoldFull => "THE HOLD IS FULL",
            RunNoteKind.WorkLimit => "RECALLED AT THE WORK LIMIT",
            RunNoteKind.KeptAtCraft => $"BOT {note.Bay} NEVER LEFT: RETURN TO CRAFT KEPT IT AT THE CRAFT",
            RunNoteKind.NeverMatched => $"BOT {note.Bay} NEVER LEFT: NO ROCK MATCHED ITS TARGET",
            RunNoteKind.NoRockMatched =>
                $"BOT {note.Bay} WAITED {note.Ticks} S {(note.Rock == 0 ? "AT THE CRAFT" : $"AT ROCK {note.Rock}")}: NO ROCK MATCHED ITS TARGET",
            RunNoteKind.Split => SplitWords(note.Rock, note.Shares ?? Array.Empty<BotShare>()),
            RunNoteKind.FoundGone => $"BOT {note.Bay} FOUND ROCK {note.Rock} GONE: BOT {note.OtherBay} HAD CUT IT",
            _ => throw new ArgumentOutOfRangeException(nameof(note), note.Kind, "A note the report does not word."),
        };
    }

    /// <summary>Equal when every number is equal and the rocks and shares listed are the same, so two runs compare.</summary>
    public bool Equals(RunNote? other) =>
        other is not null && Kind == other.Kind && Bay == other.Bay && Rock == other.Rock && OtherBay == other.OtherBay
        && Ticks == other.Ticks && Amount == other.Amount
        && (Untargeted ?? Array.Empty<int>()).SequenceEqual(other.Untargeted ?? Array.Empty<int>())
        && (Shares ?? Array.Empty<BotShare>()).SequenceEqual(other.Shares ?? Array.Empty<BotShare>());

    public override int GetHashCode() => HashCode.Combine(Kind, Bay, Rock, OtherBay, Ticks, Amount);

    /// <summary>Kilograms, without the word: a list of shares says it once, at its end.</summary>
    private static string Number(long milliUnits)
    {
        var whole = milliUnits / Units.MilliPerUnit;
        var fraction = milliUnits % Units.MilliPerUnit;
        var digits = whole.ToString("N0", CultureInfo.InvariantCulture);
        return fraction == 0 ? digits : $"{digits}.{fraction.ToString("000", CultureInfo.InvariantCulture).TrimEnd('0')}";
    }

    private static string SplitWords(int rock, IReadOnlyList<BotShare> shares)
    {
        var bots = List(shares.Select(s => $"{s.Bay}").ToList());
        var amounts = shares.Select(s => s.Amount).Distinct().Count() == 1
            ? $"{Number(shares[0].Amount)} KG EACH"
            : $"{List(shares.Select(s => Number(s.Amount)).ToList())} KG";
        return $"BOTS {bots} SPLIT ROCK {rock}: {amounts}";
    }

    /// <summary><c>ROCK 5</c>, <c>ROCKS 5 TO 8</c>, <c>ROCKS 2, 5 TO 6 AND 8</c>: runs of numbers, in order.</summary>
    private static string RocksWords(IReadOnlyList<int> rocks)
    {
        var runs = new List<string>();
        for (var i = 0; i < rocks.Count;)
        {
            var j = i;
            while (j + 1 < rocks.Count && rocks[j + 1] == rocks[j] + 1)
            {
                j++;
            }

            runs.Add(j == i ? $"{rocks[i]}" : $"{rocks[i]} TO {rocks[j]}");
            i = j + 1;
        }

        return rocks.Count == 1 ? $"ROCK {List(runs)}" : $"ROCKS {List(runs)}";
    }

    /// <summary><c>1</c>, <c>1 AND 2</c>, <c>1, 2 AND 3</c>.</summary>
    private static string List(IReadOnlyList<string> words) =>
        words.Count == 1 ? words[0] : $"{string.Join(", ", words.Take(words.Count - 1))} AND {words[^1]}";
}
