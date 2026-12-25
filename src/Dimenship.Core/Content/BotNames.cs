using System.Globalization;

namespace Dimenship.Core.Content;

/// <summary>
/// A bot's name, worked out from its kind's letter and its serial within the kind (bots are individuals spec, Decision 2):
/// <c>M4-B3</c> is the first Extraction Bot. The name is never saved, because state holds ids and never a label the catalog
/// can answer; a save holds the kind and the serial.
/// <para>
/// <b>The rule is as good as saved</b>: a change to the alphabet, the step or the start renames every bot in every
/// campaign under way, and the player knows their bots by these names. The serials are stepped through and not counted
/// off, so two bots built one after the other do not read as <c>M1-A1</c> and <c>M1-A2</c>, which are easy to mistake for
/// each other in a list.
/// </para>
/// </summary>
public static class BotNames
{
    /// <summary>
    /// How many five-character names a kind has: 9 first digits, 24 letters and 10 last digits. A bot past them gains a
    /// letter at the end.
    /// </summary>
    public const int ShortNames = 9 * 24 * 10;

    /// <summary>No <c>I</c> and no <c>O</c>, which read as a one and a zero beside digits.</summary>
    private const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ";

    /// <summary>Shares no factor with <see cref="ShortNames"/>, so stepping by it meets every short name once before any again.</summary>
    private const int Step = 1117;

    private const int Start = 733;

    /// <summary>
    /// The name of a kind's <paramref name="serial"/>th bot, counted from 1. Every serial has its own up to the 54,000th,
    /// after which the added letter comes round again. That is left unguarded: no campaign builds so many of one kind.
    /// </summary>
    public static string Of(char letter, long serial)
    {
        if (serial < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(serial), serial, "A kind's serials are counted from 1.");
        }

        var k = (int)(((serial - 1) % ShortNames * Step + Start) % ShortNames);
        var cycle = (serial - 1) / ShortNames;
        var name = string.Create(CultureInfo.InvariantCulture, $"{letter}{1 + k / 240}-{Letters[k / 10 % 24]}{k % 10}");
        return cycle == 0 ? name : name + Letters[(int)((cycle - 1) % 24)];
    }
}
