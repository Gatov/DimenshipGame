namespace Dimenship.Core.Content;

/// <summary>
/// What a property of a target holds. Appended to, never reordered.
/// </summary>
public enum PropertyType
{
    /// <summary>A whole number, compared and sorted.</summary>
    Number,

    /// <summary>One of the ids its property lists, compared with <c>=</c> and <c>!=</c> only and never sorted.</summary>
    Tag,
}

/// <summary>
/// One thing a picker can ask of a target (target picker spec, Decision 2): a number in a unit, or a tag from a list.
/// <para>
/// A number's <see cref="Unit"/> is <c>kg</c> or <c>m</c>, whose values are milli-units as every quantity in the kernel
/// is, or <c>count</c>, a plain count. A tag has no unit and lists its <see cref="Values"/>; a number lists none. Kept
/// apart rather than one free-form value, so a program comparing a role with 500 is refused where it is written and
/// not found out by a bot that never picks anything.
/// </para>
/// </summary>
public sealed record TargetProperty(string Id, string Label, PropertyType Type, string? Unit, IReadOnlyList<string> Values)
{
    /// <summary>The units a number property may be in.</summary>
    public static readonly IReadOnlyList<string> Units = new[] { "kg", "m", "count" };

    /// <summary>
    /// Whether a vessel has to find it before a program of the player's may ask for it (<c>find</c> in the file; fighter programs spec, Decision 20;
    /// <see cref="Programs.ProgramFinds"/>).
    /// </summary>
    public bool ToFind { get; init; }

    /// <summary>Whether its values are milli-units, shown to the player in whole ones.</summary>
    public bool Milli => Unit is "kg" or "m";
}

/// <summary>
/// The properties the engine works out for every kind, which content never declares: where a thing is from the bot
/// and how many other bots of the crew have it as their target. Declared by a kind, either would be a second value the
/// engine's could disagree with, so the loader refuses one.
/// </summary>
public static class TargetProperties
{
    /// <summary>From the bot, where it stands when it picks, in millimetres.</summary>
    public static readonly TargetProperty Distance = new("distance", "distance", PropertyType.Number, "m", Array.Empty<string>());

    /// <summary>How many other bots of the crew target it; a bot alone on a thing reads 0.</summary>
    public static readonly TargetProperty Locks = new("locks", "locks", PropertyType.Number, "count", Array.Empty<string>());

    /// <summary>Every property the engine works out, in the order the editor offers them.</summary>
    public static readonly IReadOnlyList<TargetProperty> Derived = new[] { Distance, Locks };

    /// <summary>
    /// What may be asked of a target, in the order the editor offers it: the engine's properties and then the kind's own, or
    /// the engine's alone for no kind, since every kind has those.
    /// </summary>
    public static IEnumerable<TargetProperty> Of(TargetKind? kind) => Derived.Concat(kind?.Properties ?? Array.Empty<TargetProperty>());

    /// <summary>One of them by its id, the kind's own asked first, or null for one neither has.</summary>
    public static TargetProperty? Find(TargetKind? kind, string id) =>
        kind?.Properties.FirstOrDefault(p => p.Id == id) ?? Derived.FirstOrDefault(p => p.Id == id);
}

/// <summary>
/// A kind of thing a bot can target, with the properties a picker may ask of it (target picker spec, Decision 2).
/// Content and not an enum, so a scavenging mission's salvage or a combat site's enemies are a catalog edit, and no
/// word in a program's grammar names a kind.
/// </summary>
public sealed record TargetKind(TargetKindId Id, string Label, IReadOnlyList<TargetProperty> Properties)
{
    /// <summary>A property a target of this kind has, its own or the engine's (<see cref="TargetProperties.Find"/>).</summary>
    public TargetProperty? Property(string id) => TargetProperties.Find(this, id);
}
