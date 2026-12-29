using Dimenship.Core.Production;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.Core.Content;

/// <summary>
/// Everything static, linked and validated: the rulebook, with no campaign in it.
/// <para>
/// It is loaded <b>once per process</b>, is immutable, and is shared by every save opened during
/// that run. It is never copied into a save and never varies per save — a save references it by
/// <see cref="ContentVersion"/> and by ids, and by nothing else.
/// </para>
/// <para>
/// That is the strong form of "static", and it is worth naming because the weak form — a catalog
/// that is merely a separate object, but is constructed per world and can carry per-save fields —
/// is what <see cref="SchematicCatalog"/> was, and is how the unlock set came to live in it.
/// </para>
/// <para>
/// <see cref="Programs"/> are the programs <c>catalog/programs.json</c> ships, in file order
/// (room programs spec, Decision 10). The first is every room's starting program, so the loader
/// refuses a file with none: a room with nothing to run would call no material, and wait for good.
/// </para>
/// </summary>
public sealed record ContentCatalog(
    string ContentVersion,
    SchematicCatalog Schematics,
    IReadOnlyList<ItemDefinition> Items,
    IReadOnlyList<StorageArchetype> Storages,
    IReadOnlyList<FacilityArchetype> Facilities,
    IReadOnlyList<TransportArchetype> Transports,
    IReadOnlyList<PowerSinkDefinition> Sinks,
    IReadOnlyList<ReactorArchetype> Reactors,
    IReadOnlyList<StratumDefinition> Strata,
    IReadOnlyList<FacilityProgram> Programs)
{
    /// <summary>
    /// The pattern every catalog id matches. The colon in the authored tier's <c>user:</c> prefix
    /// is unrepresentable here, which is what makes the two id spaces provably disjoint rather
    /// than disjoint by convention: a save can never smuggle a redefinition of a shipped schematic
    /// past the catalog by minting an id that collides with one.
    /// </summary>
    public const string IdPattern = "^[a-z][a-z0-9_]*$";

    /// <summary>
    /// The item half-made work becomes (room programs spec, Decision 9): the one item
    /// <c>items.json</c> marks <c>"scrap": true</c>, or null when none is. The loader refuses two,
    /// because a cancelled run would then have to choose which to leave, and a catalog that named
    /// Scrap by a shipped id instead would be content the kernel could not be tested without.
    /// </summary>
    public ItemId? Scrap { get; init; }

    /// <summary>
    /// The kinds of thing a bot can target (<c>catalog/targets.json</c>, target picker spec, Decision 2), in file order.
    /// An init property rather than a parameter, as <see cref="Scrap"/> is, because a catalog with no bot needs none.
    /// </summary>
    public IReadOnlyList<TargetKind> TargetKinds { get; init; } = Array.Empty<TargetKind>();

    public TargetKind? TargetKind(TargetKindId id) => TargetKinds.FirstOrDefault(k => k.Id == id);

    /// <summary>
    /// What goes in a bot's sockets (<c>catalog/fittings.json</c>, bot equipment spec, Decision 1), in file order. An init
    /// property as <see cref="TargetKinds"/> is, and for its reason.
    /// </summary>
    public IReadOnlyList<FittingDefinition> Fittings { get; init; } = Array.Empty<FittingDefinition>();

    /// <summary>The work a bot's tool can be for (<c>catalog/purposes.json</c>), in file order.</summary>
    public IReadOnlyList<PurposeDefinition> Purposes { get; init; } = Array.Empty<PurposeDefinition>();

    /// <summary>What camouflage can pass for (<c>catalog/patterns.json</c>), in file order.</summary>
    public IReadOnlyList<PatternDefinition> Patterns { get; init; } = Array.Empty<PatternDefinition>();

    /// <summary>
    /// The programs swarms run (drone swarm spec, Decision 10), in file order and apart from <see cref="Programs"/>: every
    /// list the player reads and every default is built from that one, so a program nobody has found is in none of them.
    /// </summary>
    public IReadOnlyList<FacilityProgram> SwarmPrograms { get; init; } = Array.Empty<FacilityProgram>();

    /// <summary>
    /// The computers a vessel may have (<c>catalog/computers.json</c>; micro-cores spec, Decision 2), in file order. An init
    /// property as <see cref="TargetKinds"/> is, because a vessel may have no computer.
    /// </summary>
    public IReadOnlyList<ComputerDefinition> Computers { get; init; } = Array.Empty<ComputerDefinition>();

    public ComputerDefinition? Computer(ComputerId id) => Computers.FirstOrDefault(c => c.Id == id);

    public FacilityProgram? SwarmProgram(ProgramId id) => SwarmPrograms.FirstOrDefault(p => p.Id == id);

    public FittingDefinition? Fitting(FittingId id) => Fittings.FirstOrDefault(f => f.Id == id);

    public PatternDefinition? Pattern(PatternId id) => Patterns.FirstOrDefault(p => p.Id == id);

    public PurposeDefinition? Purpose(PurposeId id) => Purposes.FirstOrDefault(p => p.Id == id);

    public FacilityArchetype? Facility(FacilityArchetypeId id)
    {
        foreach (var archetype in Facilities)
        {
            if (archetype.Id == id)
            {
                return archetype;
            }
        }

        return null;
    }

    public TransportArchetype? Transport(TransportArchetypeId id)
    {
        foreach (var archetype in Transports)
        {
            if (archetype.Id == id)
            {
                return archetype;
            }
        }

        return null;
    }

    public StorageArchetype? Storage(StorageArchetypeId id)
    {
        foreach (var archetype in Storages)
        {
            if (archetype.Id == id)
            {
                return archetype;
            }
        }

        return null;
    }

    public ReactorArchetype? Reactor(ReactorArchetypeId id)
    {
        foreach (var archetype in Reactors)
        {
            if (archetype.Id == id)
            {
                return archetype;
            }
        }

        return null;
    }

    /// <summary>
    /// The one site a scan finds, or null where no site has to be found. One and not a list, since which of several a scan would find is a
    /// choice nothing makes yet; the loader refuses a second.
    /// </summary>
    public StratumDefinition? SiteToFind => Strata.FirstOrDefault(s => s.Scan is not null);

    public StratumDefinition? Stratum(StratumId id)
    {
        foreach (var stratum in Strata)
        {
            if (stratum.Id == id)
            {
                return stratum;
            }
        }

        return null;
    }

    public FacilityProgram? Program(ProgramId id)
    {
        foreach (var program in Programs)
        {
            if (program.Id == id)
            {
                return program;
            }
        }

        return null;
    }

    /// <summary>
    /// The program a kind of facility starts on: the first in file order written for it (reactor program
    /// spec, Decision 8), or null for a kind no program is for, which is the extractor's. The loader refuses
    /// content whose commandable factory, reactor or pad has none.
    /// </summary>
    public FacilityProgram? FirstProgramFor(ProgramFor type)
    {
        foreach (var program in Programs)
        {
            if (program.For == type)
            {
                return program;
            }
        }

        return null;
    }

    public ItemDefinition? Item(ItemId id)
    {
        foreach (var item in Items)
        {
            if (item.Id == id)
            {
                return item;
            }
        }

        return null;
    }
}
