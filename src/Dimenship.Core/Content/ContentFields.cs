using System.Text.RegularExpressions;
using Dimenship.Core.Content.Json;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>
/// Reads one content file a field at a time and reports, at that file, the ones that are not there or may not be what they
/// are. A section of the loader is handed the reader of its file, so it says where in the file a fault is and never which file
/// that is, and none can report at another's.
/// <para>
/// A field that was refused is answered with null, and its section goes on to the next: what an author wrote wrong is told in
/// one load. A row is left out of what linked only for a fault its section says it is left out for, since what refers to a row
/// that was left out is told of it as well.
/// </para>
/// </summary>
internal sealed class ContentFields(string file, List<ContentError> errors)
{
    private static readonly Regex IdPattern = new(ContentCatalog.IdPattern, RegexOptions.Compiled);

    /// <summary>The file, by its path under the content root.</summary>
    public string File { get; } = file;

    /// <summary>
    /// How many faults the load has found so far, in every file. A section that compares it with what it was knows whether it
    /// has found one itself.
    /// </summary>
    public int Faults => errors.Count;

    public void Refuse(string at, string message) => errors.Add(new ContentError(File, at, message));

    /// <summary>
    /// The rows of a list, each with the path it is at, so that no section counts for itself and names another's. A list that
    /// is absent has none.
    /// </summary>
    public IEnumerable<(T Dto, string At)> Each<T>(IReadOnlyList<T>? rows, string at)
    {
        for (var i = 0; i < (rows?.Count ?? 0); i++)
        {
            yield return (rows![i], $"{at}[{i}]");
        }
    }

    /// <summary>Whether a word is written as an id is.</summary>
    public static bool IsId(string word) => IdPattern.IsMatch(word);

    /// <summary>The <c>id</c> of the row at <paramref name="at"/>, which no row before it has.</summary>
    public string? Id(string? value, string at, HashSet<string> seen)
    {
        var id = Required(value, $"{at}.id");
        if (id is null)
        {
            return null;
        }

        if (!IsId(id))
        {
            Refuse($"{at}.id", $"'{id}' does not match {ContentCatalog.IdPattern}.");
            return null;
        }

        if (!seen.Add(id))
        {
            Refuse($"{at}.id", $"'{id}' is declared twice.");
            return null;
        }

        return id;
    }

    /// <summary>A required word. An empty one is none.</summary>
    public string? Required(string? value, string at)
    {
        if (!string.IsNullOrEmpty(value))
        {
            return value;
        }

        Refuse(at, "is required.");
        return null;
    }

    /// <summary>A required flag, or a number any value of which is one.</summary>
    public T? Required<T>(T? value, string at) where T : struct
    {
        if (value is null)
        {
            Refuse(at, "is required.");
        }

        return value;
    }

    public long? Positive(long? value, string at)
    {
        if (Required(value, at) is <= 0)
        {
            Refuse(at, $"is {value}; it has to be positive.");
            return null;
        }

        return value;
    }

    /// <summary>
    /// A positive number that has a most, worded as <see cref="AtMost"/> words it. One past the most is reported and answered
    /// all the same, so that what is compared with it is still compared.
    /// </summary>
    public long? Positive(long? value, long most, string words, string at)
    {
        var positive = Positive(value, at);
        AtMost(positive, most, words, at);
        return positive;
    }

    public long? NonNegative(long? value, string at)
    {
        if (Required(value, at) is < 0)
        {
            Refuse(at, $"is {value}; it cannot be negative.");
            return null;
        }

        return value;
    }

    /// <summary>
    /// A positive count of things (bays, bots), read as an int because it is a count and no quantity,
    /// and refused past <see cref="int.MaxValue"/> rather than truncated: a limit that wrapped to a
    /// small or negative number would silently change how many a trip may carry.
    /// </summary>
    public int? Count(long? value, string at)
    {
        var positive = Positive(value, at);
        if (positive > int.MaxValue)
        {
            Refuse(at, $"is {positive}; it is a count and cannot pass {int.MaxValue}.");
            return null;
        }

        return (int?)positive;
    }

    /// <summary>
    /// Reports a number past the most it may be, worded <c>is 1000 ticks; a field's work lasts at most 900.</c> A missing one
    /// has been reported already.
    /// </summary>
    public void AtMost(long? value, long most, string words, string at)
    {
        if (value > most)
        {
            Refuse(at, $"is {value} {words} {most}.");
        }
    }

    /// <summary>
    /// A required JSON name looked up in one of the loader's enum tables, refused with every name
    /// the table knows. A table rather than <c>Enum.TryParse</c>, which accepts <c>"42"</c>.
    /// </summary>
    public T? Named<T>(IReadOnlyDictionary<string, T> table, string noun, string? value, string at) where T : struct, Enum
    {
        var name = Required(value, at);
        if (name is null)
        {
            return null;
        }

        if (!table.TryGetValue(name, out var found))
        {
            Refuse(at, $"'{name}' is not a {noun}. Known: {string.Join(", ", table.Keys)}.");
            return null;
        }

        return found;
    }

    /// <summary>
    /// What a required id names, refused as <c>no transport line 'x' in this scenario.</c> when it names nothing, with
    /// <paramref name="among"/> saying where it was looked for.
    /// </summary>
    public T? Known<T>(string? value, string noun, string at, Func<string, T?> find, string among = "") where T : class
    {
        var name = Required(value, at);
        if (name is null)
        {
            return null;
        }

        var found = find(name);
        if (found is null)
        {
            Refuse(at, $"no {noun} '{name}'{among}.");
        }

        return found;
    }

    /// <summary>An amount of an item, which is one of <paramref name="items"/> where they are given.</summary>
    public ItemAmount? Amount(ItemAmountDto? dto, string at, HashSet<ItemId>? items, bool mayBeNothing = false)
    {
        if (dto is null)
        {
            Refuse(at, "is required.");
            return null;
        }

        var item = Required(dto.Item, $"{at}.item");
        var quantity = mayBeNothing
            ? NonNegative(dto.Quantity, $"{at}.quantity")
            : Positive(dto.Quantity, $"{at}.quantity");
        if (item is null || quantity is null)
        {
            return null;
        }

        var id = new ItemId(item);
        if (items is not null && !items.Contains(id))
        {
            Refuse($"{at}.item", $"no item '{item}'.");
            return null;
        }

        return new ItemAmount(id, quantity.Value);
    }

    /// <summary>Whether a story flag content names could be one: null, or written as an id is.</summary>
    public bool StoryFlag(string? flag, string at)
    {
        if (flag is null || IsId(flag))
        {
            return true;
        }

        Refuse(at, $"'{flag}' does not match {ContentCatalog.IdPattern}; it names a story flag.");
        return false;
    }
}
