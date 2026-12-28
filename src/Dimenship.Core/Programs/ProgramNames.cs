using System.Globalization;
using System.Text.RegularExpressions;

namespace Dimenship.Core.Programs;

/// <summary>
/// The name a clone is given before the player names it: the source's, with the next free version. Written once
/// so the kernel names the clone and no screen has to guess which number the kernel will reach.
/// </summary>
public static class ProgramNames
{
    /// <summary>The stem a new program's name counts on from: <c>Program 1</c>, <c>Program 2</c>.</summary>
    public const string NewProgram = "Program";

    /// <summary>
    /// The name a copy of <paramref name="source"/> is given: the next version of its name (<see cref="NextClone"/>), or,
    /// for a program with no rules, the name a new program is given (<see cref="NextFree"/> over <see cref="NewProgram"/>).
    /// A copy of nothing is a new program and no version of one. A Launch Pad starts on the built-in <c>Empty</c>, and
    /// the player's first program, copied from it and given an unload rule, read <c>EMPTY V2</c> on the pad beside the
    /// very rule its name denied, for the rest of the publisher's demo.
    /// </summary>
    public static string ForCopy(FacilityProgram source, IEnumerable<string> taken)
    {
        ArgumentNullException.ThrowIfNull(source);
        return source.Rules.Count == 0 ? NextFree(NewProgram, taken) : NextClone(source.Label, taken);
    }

    /// <summary>
    /// <c>{stem} 1</c>, or the first number after it not in <paramref name="taken"/>, ignoring letter case: the name a
    /// new program (<c>Program 2</c>) or a new rule (<c>RULE 3</c>) is given before the player names it.
    /// </summary>
    public static string NextFree(string stem, IEnumerable<string> taken) =>
        FirstFree(1, number => string.Create(CultureInfo.InvariantCulture, $"{stem} {number}"), taken);

    private static readonly Regex Version = new(@"^(?<base>.+) v(?<number>[0-9]{1,9})$", RegexOptions.CultureInvariant);

    /// <summary>
    /// <c>F.A</c> gives <c>F.A v2</c> and <c>F.A v2</c> gives <c>F.A v3</c>: the first number not in
    /// <paramref name="taken"/>, ignoring letter case, counting on from the source's own. A name too long for it
    /// is cut, so a clone is never refused for its name.
    /// </summary>
    public static string NextClone(string name, IEnumerable<string> taken)
    {
        ArgumentNullException.ThrowIfNull(name);
        var match = Version.Match(name);
        var stem = match.Success ? match.Groups["base"].Value : name;
        var next = match.Success ? int.Parse(match.Groups["number"].Value, CultureInfo.InvariantCulture) + 1 : 2;
        return FirstFree(next, number =>
        {
            var suffix = string.Create(CultureInfo.InvariantCulture, $" v{number}");
            return stem[..Math.Min(stem.Length, ProgramCheck.LongestName - suffix.Length)].TrimEnd() + suffix;
        }, taken);
    }

    /// <summary>The first name, counting on from a number, that is not in <paramref name="taken"/>, ignoring letter case.</summary>
    private static string FirstFree(int from, Func<int, string> named, IEnumerable<string> taken)
    {
        ArgumentNullException.ThrowIfNull(taken);
        var used = new HashSet<string>(taken, StringComparer.OrdinalIgnoreCase);
        var number = from;
        while (used.Contains(named(number)))
        {
            number++;
        }

        return named(number);
    }
}
