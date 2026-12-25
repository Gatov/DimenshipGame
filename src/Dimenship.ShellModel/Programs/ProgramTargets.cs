using Dimenship.Core.Programs;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Programs;

/// <summary>
/// One thing that runs a program: a facility, with the program it is on, or the bots of a <paramref name="Purpose"/>,
/// whatever their frame, with the program a new one starts on (bot equipment spec, Decision 11). A purpose no program is
/// for, the story's missions, has <paramref name="Runs"/> null: it is here to say that its bots' mission is uploaded, which
/// the kernel does not know (demo wins Mara over spec, Decision 1).
/// </summary>
public sealed record ProgramTarget(ExecutorId? Facility, string Name, ProgramId? Runs, bool Built, PurposeId? Purpose = null);

/// <summary>Targets of one type, under their heading. <paramref name="Type"/> is null for bots, whose purposes differ.</summary>
public sealed record TargetGroup(string Title, ProgramFor? Type, IReadOnlyList<ProgramTarget> Targets);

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
    /// <summary>The purpose whose bots' mission is uploaded, so the panel that says so names it from the catalog as its row does.</summary>
    public static readonly PurposeId Evidence = new("evidence");

    /// <summary>What a bot program reads as run by when it is what a new bot of its purpose starts on.</summary>
    public const string NewBots = "NEW BOTS";

    /// <summary>
    /// Everything with a program, by type and in the vessel's own order. A facility no program may touch, the
    /// Dust Collector, carries none and so is not here. The bots are every purpose some program is for, in the
    /// catalog's order and by its label, and then the one whose mission is uploaded.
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
        var bots = catalog.Purposes.Where(p => snapshot.NewBotPrograms.ContainsKey(p.Id))
            .Select(p => new ProgramTarget(null, p.Label, snapshot.NewBotPrograms[p.Id], true, p.Id)).ToList();
        if (catalog.Purpose(Evidence) is { } evidence)
        {
            bots.Add(new ProgramTarget(null, evidence.Label, null, true, Evidence));
        }

        if (bots.Count > 0)
        {
            groups.Add(new TargetGroup("BOTS", null, bots));
        }

        return groups;

        TargetGroup Facilities(string title, FacilityType type) => new(title, type, snapshot.Executors
            .Where(e => e.Type == type && e.Program is not null)
            .Select(e => new ProgramTarget(e.Id, e.Label, e.Program, e.Built)).ToList());
    }

    /// <summary>The programs a type of facility, or the bots of a purpose, can run, the shipped ones first.</summary>
    public static IReadOnlyList<ProgramRow> Programs(WorldSnapshot snapshot, ProgramFor type)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Programs.Where(p => p.For == type)
            .Select(p => new ProgramRow(p.Id, p.Label, !p.Id.IsWritten, RunBy(snapshot, p.Id))).ToList();
    }

    /// <summary>
    /// The names of everything that runs a program, slots not built yet included, because the kernel keeps a program
    /// for those too and refuses to delete it. The list and the editor beside it both show this one. A bot program is
    /// run by <see cref="NewBots"/> while a new bot of the purpose starts on it, and by each bot that keeps it, by name and
    /// wherever it is. The bays of a trip under way are not listed: each flies what its bot keeps, or a copy of what it
    /// kept, which nothing done here can reach.
    /// </summary>
    public static IReadOnlyList<string> RunBy(WorldSnapshot snapshot, ProgramId program)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var names = snapshot.Executors.Where(e => e.Program == program).Select(e => e.Label).ToList();
        if (snapshot.NewBotPrograms.Values.Contains(program))
        {
            names.Add(NewBots);
        }

        names.AddRange(snapshot.Bots.Where(b => b.Program == program).Select(b => b.Name));
        return names;
    }
}
