namespace Dimenship.Core.Content;

/// <summary>What is wrong with a name the player typed, the first fault only, so the box that asks can say one thing.</summary>
public enum NameProblem
{
    /// <summary>The name can be used.</summary>
    None,

    /// <summary>Nothing is left once the spaces are taken away.</summary>
    Empty,

    /// <summary>More than <see cref="BotDesignation.MaxLength"/> characters.</summary>
    TooLong,

    /// <summary>A character that is not a letter, a digit, a space or a hyphen.</summary>
    BadCharacter,
}

/// <summary>
/// The names bots go by: the one a new bot is given, and the rules for one the player types.
/// <para>
/// A new bot's name is the letter of its frame, the letter of its tool as first built, a hyphen, and two characters that
/// rhyme when read aloud, <c>HM-K8</c>. It is made <b>once</b> and is the bot's own from then on. A name worked out again
/// from the equipment would change under the player at every refit, and an old trip's record would name a bot that no
/// longer seems to exist.
/// </para>
/// <para>
/// It is pure and holds nothing: which names are in use is the caller's to say, and nothing is drawn at random, so the
/// same campaign played again names its bots alike.
/// </para>
/// </summary>
public static class BotDesignation
{
    /// <summary>The most characters a typed name may have, so that it fits where a bot is listed.</summary>
    public const int MaxLength = 16;

    private const int LetterCount = 26;
    private const int DigitCount = 10;
    private const int PairCount = LetterCount * DigitCount;

    /// <summary>
    /// How far apart two pairs that follow each other are, counting A0, A1 up to Z9. It shares no factor with 260, so
    /// the walk meets every pair before it meets one again; a step that shared one would come round early and never give
    /// the rest. Of the steps that qualify it is one that moves the letter by about ten and the digit by seven, so
    /// neighbours look unlike each other.
    /// </summary>
    private const int PairStep = 107;

    /// <summary>
    /// The pairs whose letter and digit share a vowel when read aloud in English (Z3 with the American "zee"), which are
    /// given first. A list and not a rule, because rhyme is a matter of sound that no arithmetic on characters knows.
    /// </summary>
    private static readonly string[] RhymingPairs =
    [
        "K8", "B3", "Q2", "T3", "Y5", "D3", "A8", "G3", "U2", "P3", "I5", "C3", "J8", "V3", "E3", "Z3",
    ];

    // Below RhymingPairs on purpose: static fields are set in the order they are written, and this one reads that one.
    private static readonly string[] Pairs = OrderPairs();

    /// <summary>
    /// The name a new bot is given: the first candidate not taken, starting from the <paramref name="serial"/>-th.
    /// <para>
    /// It takes a serial, a count from 1 that never goes back, and not simply the first free name. A scrapped bot frees
    /// its name, and the first free name would hand it to the next bot built, whose record would then hold the old one's
    /// trips.
    /// </para>
    /// </summary>
    /// <param name="frame">The frame's letter, <c>A</c> to <c>Z</c>.</param>
    /// <param name="tool">The letter of the tool as first built, or null for a bot built without one.</param>
    /// <param name="serial">Which bot this is in the caller's count, from 1.</param>
    /// <param name="taken">Whether a name is in use. It should ask <see cref="Same"/>, or a player's <c>hm-b3</c> would
    /// not keep <c>HM-B3</c> from a second bot. It must be false for some name, or the search does not end.</param>
    public static string For(char frame, char? tool, long serial, Func<string, bool> taken)
    {
        ArgumentNullException.ThrowIfNull(taken);
        if (serial < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(serial), serial, "A bot's serial is 1 or more.");
        }

        var index = serial - 1;
        var name = Candidate(frame, tool, index);
        while (taken(name))
        {
            index++;
            name = Candidate(frame, tool, index);
        }

        return name;
    }

    /// <summary>
    /// The <paramref name="index"/>-th name for these letters, from 0: the endless sequence <see cref="For"/> walks.
    /// The rhyming pairs come first, then every other pair of a letter and a digit, once each. After those 260 the pairs
    /// come round again with letters behind them that number the round, <c>HM-K8A</c>, so no two indexes share a name and
    /// a long campaign never runs out.
    /// <para>
    /// The letters I and O are used like any other. A serial number leaves them out because they pass for 1 and 0, but
    /// here a letter always stands before a digit, so the place tells them apart.
    /// </para>
    /// </summary>
    public static string Candidate(char frame, char? tool, long index)
    {
        RequireCapital(frame, nameof(frame));
        if (tool is { } fitted)
        {
            RequireCapital(fitted, nameof(tool));
        }

        if (index < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(index), index, "A candidate's index is 0 or more.");
        }

        return $"{frame}{tool}-{Pairs[index % PairCount]}{RoundLetters(index / PairCount)}";
    }

    /// <summary>
    /// A player's name as it is kept: no space at either end, and one space where there were several. Spaces that cannot
    /// be seen would otherwise make two names that look alike and are not.
    /// </summary>
    public static string Tidy(string? name) =>
        name is null
            ? string.Empty
            : string.Join(' ', name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>Whether a name is one a bot can have been left with: nothing wrong with it, and no space to mend.</summary>
    public static bool IsKept(string name) => Check(name) == NameProblem.None && name == Tidy(name);

    /// <summary>
    /// What is wrong with a name the player typed, judged after <see cref="Tidy"/>, so a stray space is mended and not
    /// refused. A letter of any alphabet will do: the player's own language is not a strange character.
    /// </summary>
    public static NameProblem Check(string? name)
    {
        var tidy = Tidy(name);
        if (tidy.Length == 0)
        {
            return NameProblem.Empty;
        }

        if (tidy.Length > MaxLength)
        {
            return NameProblem.TooLong;
        }

        return tidy.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-') ? NameProblem.None : NameProblem.BadCharacter;
    }

    /// <summary>
    /// Whether two names are the same bot name. Case is ignored because the player reads and says a name without it: a
    /// <c>Kitty</c> and a <c>kitty</c> in one hangar could not be told apart in talk. The comparison is ordinal, since
    /// one that followed the machine's language would call two names the same on one computer and different on another.
    /// </summary>
    public static bool Same(string? a, string? b) =>
        string.Equals(Tidy(a), Tidy(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>The rhyming pairs, then the rest by the walk <see cref="PairStep"/> describes: pair 107, 214, 61 (which
    /// is 321 less 260) and so on, passing over the ones that rhyme.</summary>
    private static string[] OrderPairs()
    {
        var pairs = new List<string>(RhymingPairs);
        for (var turn = 1; turn <= PairCount; turn++)
        {
            var place = turn * PairStep % PairCount;
            var pair = $"{(char)('A' + place / DigitCount)}{(char)('0' + place % DigitCount)}";
            if (!RhymingPairs.Contains(pair))
            {
                pairs.Add(pair);
            }
        }

        return pairs.ToArray();
    }

    /// <summary>The letters that number a round: none for round 0, then A to Z, AA, AB and on. No letter means zero, so
    /// one is taken off before each division; were A to stand for zero, a leading A would say nothing and AA would be A.</summary>
    private static string RoundLetters(long round)
    {
        var letters = string.Empty;
        while (round > 0)
        {
            round--;
            letters = (char)('A' + round % LetterCount) + letters;
            round /= LetterCount;
        }

        return letters;
    }

    private static void RequireCapital(char letter, string parameter)
    {
        if (letter is < 'A' or > 'Z')
        {
            throw new ArgumentOutOfRangeException(parameter, letter, "A bot's name is made from capital letters A to Z.");
        }
    }
}
