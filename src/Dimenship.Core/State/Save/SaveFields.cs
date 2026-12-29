namespace Dimenship.Core.State.Save;

/// <summary>
/// Reads one save field at a time and reports the ones that are not there. This is what makes
/// "every DTO field is nullable" mean something: a nullable field read through <c>?? 0</c> is a
/// missing field turned into a silent default, and a stock amount defaulted to zero is a vessel
/// that quietly lost material across a load, which is the outcome the belt-drift check exists to
/// report. A save once read 94 of its fields that way.
/// <para>
/// Each call answers a usable placeholder as well as reporting, so restore can keep building the
/// world and report every gap in one load rather than stopping at the first. The placeholder never
/// reaches a running world: <see cref="WorldSave.Read"/> fails the whole load when any error was
/// collected, before the drift checks run.
/// </para>
/// <para>
/// A field the state itself holds as optional (a name override, a configured schematic, a current
/// task) is not read through here. It is absent because it is null, and absent is its value.
/// </para>
/// <para>
/// The content loader has a reader of its own (<c>ContentFields</c>). The two were not merged: a content
/// error carries a file as well as a path, a refused content field is answered with null and not with a
/// placeholder, and content has words of its own for an enum's members, where the save writes their names.
/// A shared reader would be thin wrappers over two different error shapes.
/// </para>
/// </summary>
internal sealed class SaveFields(List<SaveError> errors)
{
    /// <summary>Where every gap is reported, for a reader that finds a fault in a field that is there.</summary>
    public List<SaveError> Errors { get; } = errors;

    /// <summary>A required number or flag.</summary>
    public T Value<T>(T? value, string path) where T : struct
    {
        if (value is { } present)
        {
            return present;
        }

        Missing(path);
        return default;
    }

    /// <summary>A required string. Empty is a value; an id that resolves to nothing is drift, reported later.</summary>
    public string Text(string? value, string path)
    {
        if (value is not null)
        {
            return value;
        }

        Missing(path);
        return string.Empty;
    }

    /// <summary>A required list. Written even when empty, so absent is never the same as empty.</summary>
    public IReadOnlyList<T> List<T>(IReadOnlyList<T>? value, string path)
    {
        if (value is not null)
        {
            return value;
        }

        Missing(path);
        return Array.Empty<T>();
    }

    /// <summary>The same, each entry with the path it is at, so that no reader counts for itself and names another's.</summary>
    public IEnumerable<(T Entry, string At)> Each<T>(IReadOnlyList<T>? value, string path) =>
        WorldSave.Entries(List(value, path), path);

    /// <summary>A required branch of the tree: an object every save writes.</summary>
    public T? Branch<T>(T? value, string path) where T : class
    {
        if (value is null)
        {
            Missing(path);
        }

        return value;
    }

    /// <summary>
    /// A required enum, written by name. Only a declared member's exact name is accepted:
    /// <see cref="System.Enum.TryParse{TEnum}(string, out TEnum)"/> alone would also take
    /// <c>"42"</c>, or a comma-joined list of names, and give back a value no member has.
    /// <see cref="System.Enum.Parse{TEnum}(string)"/> throws instead, out of a loader whose contract
    /// is to report problems, not throw them.
    /// </summary>
    public TEnum Enum<TEnum>(string? name, string path) where TEnum : struct, Enum
    {
        if (name is null)
        {
            Missing(path);
            return default;
        }

        return Named<TEnum>(name, path) ?? default;
    }

    /// <summary>An optional enum: absent is null, and present must name a declared member.</summary>
    public TEnum? OptionalEnum<TEnum>(string? name, string path) where TEnum : struct, Enum =>
        name is null ? null : Named<TEnum>(name, path);

    /// <summary>The member an exact declared name names, or null after reporting it.</summary>
    private TEnum? Named<TEnum>(string name, string path) where TEnum : struct, Enum
    {
        if (System.Enum.IsDefined(typeof(TEnum), name) && System.Enum.TryParse<TEnum>(name, out var member))
        {
            return member;
        }

        Errors.Add(path, $"'{name}' is not a {typeof(TEnum).Name}.");
        return null;
    }

    private void Missing(string path) => Errors.Add(path, "is required.");
}
