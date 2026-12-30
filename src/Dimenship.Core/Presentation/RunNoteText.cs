using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Trips;

namespace Dimenship.Core.Presentation;

/// <summary>
/// A line of a trip's report in the player's words. It stands apart from <see cref="RunNote"/>, which is what a trip found out: a trip
/// is flown whole at its launch by nothing but the rules, and how it is told of is no part of how it was flown.
/// </summary>
public static class RunNoteText
{
    /// <summary>
    /// The line as the Missions panel shows it: <c>HM-K8 AND HM-B3 SPLIT ROCK 3: 350 KG EACH</c>. A field's rocks are
    /// weighed, so an amount reads in kilograms. <paramref name="crew"/> is each bot's name by the bay it flew from
    /// (<see cref="CrewNames"/>): a note has only the bay, and a bay is not who.
    /// </summary>
    public static string Of(RunNote note, IReadOnlyDictionary<int, string> crew)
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
                $"{crew[note.Bay]} WAITED {note.Ticks} S {WaitPlace(note.Rock)}: NO ROCK MATCHED ITS TARGET",
            RunNoteKind.Split => SplitWords(note.Rock, note.Shares ?? Array.Empty<BotShare>(), crew),
            RunNoteKind.FoundGone => $"{crew[note.Bay]} FOUND ROCK {note.Rock} GONE: {crew[note.OtherBay]} HAD CUT IT",
            RunNoteKind.StayedAboard => $"{crew[note.Bay]} STAYED ABOARD: {BotLackText.Of(note.Lack, note.Reading!)}",
            RunNoteKind.ArmourLost => $"{crew[note.Bay]} LOST ITS ARMOUR",
            RunNoteKind.PartBroken => $"{crew[note.Bay]} LOST ITS {PartWord(note.Parts![0])}",
            RunNoteKind.BotDown => $"{crew[note.Bay]} IS DOWN: {PartWord(note.Parts![0])} BROKEN",
            RunNoteKind.DroneDown => $"DRONE {note.Drone} IS DOWN: {crew[note.Bay]}",
            RunNoteKind.CameHomeBroken => $"{crew[note.Bay]} CAME HOME WITH {BrokenWords(note.Parts!)}",
            RunNoteKind.EveryBotDown => "EVERY BOT IS DOWN: THE CRAFT CAME HOME EMPTY",
            RunNoteKind.EveryBotOutDown => "EVERY BOT THAT LEFT IS DOWN: THE CRAFT CAME HOME WITH NO CARGO",
            RunNoteKind.NothingMatched => $"{crew[note.Bay]} WAITED {note.Ticks} S {WaitPlace(note.Rock)}: NOTHING MATCHED ITS TARGET",
            RunNoteKind.NeverMatchedAnything => $"{crew[note.Bay]} NEVER LEFT: NOTHING MATCHED ITS TARGET",
            RunNoteKind.KeptByRetreat => $"{crew[note.Bay]} NEVER LEFT: RETREAT KEPT IT AT THE CRAFT",
            RunNoteKind.DroppedEveryTarget => $"{crew[note.Bay]} NEVER LEFT: ITS PROGRAM DROPPED EVERY TARGET IT PICKED",
            _ => throw new ArgumentOutOfRangeException(nameof(note), note.Kind, "A note the report does not word."),
        };
    }

    /// <summary>
    /// The line that says what a trip found (fighter programs spec, Decision 20): <c>FOUND IN THE DRONES' PROGRAM: CIRCLE</c>. No <see cref="RunNote"/>, since what was
    /// new to the vessel is the vessel's to know, and the same trip flown again would find nothing.
    /// </summary>
    public static string Found(IReadOnlyList<FindId> finds, ContentCatalog catalog) =>
        $"FOUND IN THE DRONES' PROGRAM: {string.Join(", ", finds.Select(id => ProgramFinds.Label(id, catalog).ToUpperInvariant()))}";

    private static string WaitPlace(int rock) => rock switch
    {
        BotLeg.OpenSpace => "IN OPEN SPACE",
        0 => "AT THE CRAFT",
        _ => $"AT ROCK {rock}",
    };

    /// <summary>A fitting by what a fight takes from its bot, not by its make: which make it was is on the bot's card.</summary>
    private static string PartWord(PartKind part) => part switch
    {
        PartKind.Armour => "ARMOUR",
        PartKind.Camouflage => "CAMOUFLAGE",
        PartKind.Tool => "WEAPON",
        PartKind.Sensor => "SENSOR",
        PartKind.Power => "POWER CORE",
        PartKind.Thruster => "THRUSTER",
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, "A part the report does not word."),
    };

    /// <summary><c>A BROKEN WEAPON</c>, <c>BROKEN ARMOUR</c>, <c>BROKEN ARMOUR, WEAPON AND THRUSTER</c>.</summary>
    private static string BrokenWords(IReadOnlyList<PartKind> parts) =>
        $"{(parts is [not (PartKind.Armour or PartKind.Camouflage)] ? "A BROKEN" : "BROKEN")} {List(parts.Select(PartWord).ToList())}";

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

    /// <summary><c>HM-K8</c>, <c>HM-K8 AND HM-B3</c>, <c>1, 2 AND 3</c>. Every list of a report is joined here, whoever words its line.</summary>
    public static string List(IReadOnlyList<string> words) =>
        words.Count == 1 ? words[0] : $"{string.Join(", ", words.Take(words.Count - 1))} AND {words[^1]}";
}
