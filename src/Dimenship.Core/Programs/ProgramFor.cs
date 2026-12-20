using Dimenship.Core.Content;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Programs;

/// <summary>
/// What a program is for: one type of facility, or one type of bot (mining bot programs spec, Decision 2). A
/// program speaks about whatever runs it, so the words it may use, the rules it may have and the programs a
/// screen lists beside it all follow from this one value.
/// <para>
/// A value of its own and not a <see cref="FacilityType"/> member for bots, because a bot is an item and not a
/// facility: an enum member <c>ExtractionBot</c> would be a facility type no archetype has, and the second bot
/// type with programs would need another. It converts from <see cref="FacilityType"/> so the facilities' code
/// still says <c>program.For == FacilityType.Factory</c>.
/// </para>
/// </summary>
public readonly record struct ProgramFor(FacilityType? Facility, ItemId? Bot)
{
    public static ProgramFor Of(FacilityType type) => new(type, null);

    public static ProgramFor OfBot(ItemId bot) => new(null, bot);

    public bool IsBot => Bot is not null;

    public static implicit operator ProgramFor(FacilityType type) => Of(type);

    /// <summary>
    /// The facility type's own name (<c>Factory</c>), as the save writes an enum, or the bot's item id. The two
    /// never meet: a catalog id is lower case.
    /// </summary>
    public override string ToString() => Bot is { } bot ? bot.Value : Facility?.ToString() ?? string.Empty;
}
