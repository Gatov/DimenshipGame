using Dimenship.Core.Content;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Programs;

/// <summary>
/// What a program is for: one type of facility, or the bots of one purpose (bot equipment spec, Decision 4). A
/// program speaks about whatever runs it, so the words it may use, the rules it may have and the programs a
/// screen lists beside it all follow from this one value.
/// <para>
/// A purpose and not a frame, because one tool may go on several frames, and a program written for a frame could not be given
/// to a bot that does the same work on the other. It converts from <see cref="FacilityType"/> so the facilities' code
/// still says <c>program.For == FacilityType.Factory</c>.
/// </para>
/// </summary>
public readonly record struct ProgramFor(FacilityType? Facility, PurposeId? Purpose)
{
    public static ProgramFor Of(FacilityType type) => new(type, null);

    public static ProgramFor OfPurpose(PurposeId purpose) => new(null, purpose);

    /// <summary>Whether a bot runs it, and no facility.</summary>
    public bool IsBot => Purpose is not null;

    public static implicit operator ProgramFor(FacilityType type) => Of(type);

    /// <summary>
    /// The facility type's own name (<c>Factory</c>), as the save writes an enum, or the purpose's id. The two
    /// never meet: a catalog id is lower case.
    /// </summary>
    public override string ToString() => Purpose is { } purpose ? purpose.Value : Facility?.ToString() ?? string.Empty;
}
