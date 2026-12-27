using Dimenship.Core.Presentation;

namespace Dimenship.Core.Content;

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

    /// <summary>
    /// A bot whose build cannot work a field, so that no program could have sent it out (bot equipment spec, Decision 6).
    /// </summary>
    StayedAboard,
}

/// <summary>What the bot of one bay took of a rock it split with others, in milli-units, in the cut that ended it.</summary>
public readonly record struct BotShare(int Bay, long Amount);

/// <summary>
/// One line of a field trip's report: what a program made a bot do that the player may want to change, or why the trip
/// ended. Bays and rocks are numbered from 1; a number a note does not use is 0. <see cref="Untargeted"/> is a short
/// trip's rocks no bot ever targeted and <see cref="Shares"/> a split rock's shares in bay order, and each is null on
/// any other note. A split's <see cref="Bay"/> is the first of its bays, which is where it stands in the report.
/// <see cref="Lack"/> is why a bot stayed aboard, and <see cref="Reading"/> what it could do as it flew: one lack is told in
/// two ways (<see cref="BotLackText"/>), and a report that looked the bot up would tell of what it is fitted with now. A
/// report is worked out again with its run and never saved.
/// <para>
/// <see cref="At"/> is the tick of the work the line is about, from 0 (trip simulation spec, Decision 14): a wait's
/// first tick, the first tick a bot stood loaded, the tick a rock was found gone, and the tick after the last cut of a
/// rock that was split. A line about the whole trip has none: why a bot never left, a short trip, the full hold, the
/// work limit. It is the tick the report is already ordered by, kept and not dropped, so a screen can lead from a line
/// to its moment without working the trip out a second time and disagreeing with it. It is part of a note's equality,
/// so two equal runs have every line at the same moment, and <see cref="Text"/> never reads it: the report's words say
/// how long and where, and when is the lane's to show.
/// </para>
/// </summary>
public sealed record RunNote(
    RunNoteKind Kind, int Bay = 0, int Rock = 0, int OtherBay = 0, long Ticks = 0, long Amount = 0,
    IReadOnlyList<int>? Untargeted = null, IReadOnlyList<BotShare>? Shares = null, BotLack Lack = BotLack.None, BotReading? Reading = null,
    long? At = null)
{
    /// <summary>
    /// The line as the Missions panel shows it: <c>HM-K8 AND HM-B3 SPLIT ROCK 3: 350 KG EACH</c>. A field's rocks are
    /// weighed, so an amount reads in kilograms. <paramref name="crew"/> is each bot's name by the bay it flew from
    /// (<see cref="CrewNames"/>): a note has only the bay, and a bay is not who.
    /// </summary>
    public static string Text(RunNote note, IReadOnlyDictionary<int, string> crew)
    {
        ArgumentNullException.ThrowIfNull(note);
        ArgumentNullException.ThrowIfNull(crew);
        return note.Kind switch
        {
            RunNoteKind.NeverLeft => $"{crew[note.Bay]} NEVER LEFT: NO RULE GAVE IT A TARGET",
            RunNoteKind.HeldCargo => $"{crew[note.Bay]} HELD CARGO {note.Ticks} S: NO RULE RETURNS IT",
            RunNoteKind.Short => note.Untargeted is { Count: > 0 } rocks
                ? $"{ItemQuantity.Digits(note.Amount)} KG SHORT: NO BOT TARGETED {RocksWords(rocks)}"
                : $"{ItemQuantity.Digits(note.Amount)} KG SHORT",
            RunNoteKind.HoldFull => "THE HOLD IS FULL",
            RunNoteKind.WorkLimit => "RECALLED AT THE WORK LIMIT",
            RunNoteKind.KeptAtCraft => $"{crew[note.Bay]} NEVER LEFT: RETURN TO CRAFT KEPT IT AT THE CRAFT",
            RunNoteKind.NeverMatched => $"{crew[note.Bay]} NEVER LEFT: NO ROCK MATCHED ITS TARGET",
            RunNoteKind.NoRockMatched =>
                $"{crew[note.Bay]} WAITED {note.Ticks} S {(note.Rock == 0 ? "AT THE CRAFT" : $"AT ROCK {note.Rock}")}: NO ROCK MATCHED ITS TARGET",
            RunNoteKind.Split => SplitWords(note.Rock, note.Shares ?? Array.Empty<BotShare>(), crew),
            RunNoteKind.FoundGone => $"{crew[note.Bay]} FOUND ROCK {note.Rock} GONE: {crew[note.OtherBay]} HAD CUT IT",
            RunNoteKind.StayedAboard => $"{crew[note.Bay]} STAYED ABOARD: {BotLackText.Of(note.Lack, note.Reading!)}",
            _ => throw new ArgumentOutOfRangeException(nameof(note), note.Kind, "A note the report does not word."),
        };
    }

    /// <summary>Equal when every number is equal and the rocks and shares listed are the same, so two runs compare.</summary>
    public bool Equals(RunNote? other) =>
        other is not null && Kind == other.Kind && Bay == other.Bay && Rock == other.Rock && OtherBay == other.OtherBay
        && Ticks == other.Ticks && Amount == other.Amount && Lack == other.Lack && Reading == other.Reading && At == other.At
        && (Untargeted ?? Array.Empty<int>()).SequenceEqual(other.Untargeted ?? Array.Empty<int>())
        && (Shares ?? Array.Empty<BotShare>()).SequenceEqual(other.Shares ?? Array.Empty<BotShare>());

    public override int GetHashCode() => HashCode.Combine(Kind, Bay, Rock, OtherBay, Ticks, Amount, Lack, At);

    private static string SplitWords(int rock, IReadOnlyList<BotShare> shares, IReadOnlyDictionary<int, string> crew)
    {
        var bots = List(shares.Select(s => crew[s.Bay]).ToList());
        var amounts = shares.Select(s => s.Amount).Distinct().Count() == 1
            ? $"{ItemQuantity.Digits(shares[0].Amount)} KG EACH"
            : $"{List(shares.Select(s => ItemQuantity.Digits(s.Amount)).ToList())} KG";
        return $"{bots} SPLIT ROCK {rock}: {amounts}";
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

    /// <summary><c>HM-K8</c>, <c>HM-K8 AND HM-B3</c>, <c>1, 2 AND 3</c>.</summary>
    private static string List(IReadOnlyList<string> words) =>
        words.Count == 1 ? words[0] : $"{string.Join(", ", words.Take(words.Count - 1))} AND {words[^1]}";
}
