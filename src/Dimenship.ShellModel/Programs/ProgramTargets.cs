using Dimenship.Core.Programs;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Programs;

/// <summary>
/// One thing that runs a program: a facility, with the program it is on, or the Evidence Bot when
/// <paramref name="Facility"/> is null. The bot is here to say that its mission is
/// uploaded; it is no facility's program and the kernel does not know it (demo wins Mara over spec, Decision 1).
/// </summary>
public sealed record ProgramTarget(ExecutorId? Facility, string Name, ProgramId? Runs, bool Built);

/// <summary>Targets of one type, under their heading. <paramref name="Type"/> is null for bots.</summary>
public sealed record TargetGroup(string Title, FacilityType? Type, IReadOnlyList<ProgramTarget> Targets);

/// <summary>
/// One program of a type: whether it is built in, and the names of everything that runs it
/// (<see cref="ProgramTargets.RunBy"/>).
/// </summary>
public sealed record ProgramRow(ProgramId Id, string Name, bool BuiltIn, IReadOnlyList<string> RunBy);

/// <summary>
/// The two lists the Programs screen opens with: whose program, and which. Read off the snapshot each time and
/// never kept.
/// </summary>
public static class ProgramTargets
{
    /// <summary>The bot whose mission is uploaded, so the panel that says so names it from the catalog as its row does.</summary>
    public static readonly ItemId EvidenceBot = new("evidence_bot");

    /// <summary>
    /// Everything with a program, by type and in the vessel's own order. A facility no program may touch, the
    /// Hydrogen Extractor, carries none and so is not here.
    /// </summary>
    public static IReadOnlyList<TargetGroup> Of(WorldSnapshot snapshot, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(catalog);
        var groups = new List<TargetGroup>
        {
            Facilities("FACTORIES", FacilityType.Factory),
            Facilities("REACTORS", FacilityType.MatterReactor),
            Facilities("LAUNCH PADS", FacilityType.MissionDock),
        };
        if (catalog.Item(EvidenceBot) is { } bot)
        {
            groups.Add(new TargetGroup("BOTS", null, new[] { new ProgramTarget(null, bot.Label, null, true) }));
        }

        return groups;

        TargetGroup Facilities(string title, FacilityType type) => new(title, type, snapshot.Executors
            .Where(e => e.Type == type && e.Program is not null)
            .Select(e => new ProgramTarget(e.Id, e.Label, e.Program, e.Built)).ToList());
    }

    /// <summary>The programs a type of facility, or of bot, can run, the shipped ones first.</summary>
    public static IReadOnlyList<ProgramRow> Programs(WorldSnapshot snapshot, ProgramFor type)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Programs.Where(p => p.For == type)
            .Select(p => new ProgramRow(p.Id, p.Label, !p.Id.IsWritten, RunBy(snapshot, p.Id))).ToList();
    }

    /// <summary>
    /// The names of everything that runs a program, slots not built yet included, because the kernel keeps a program
    /// for those too and refuses to delete it. The list and the editor beside it both show this one.
    /// </summary>
    public static IReadOnlyList<string> RunBy(WorldSnapshot snapshot, ProgramId program)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Executors.Where(e => e.Program == program).Select(e => e.Label).ToList();
    }
}
