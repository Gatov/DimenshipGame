using Dimenship.Core.Programs;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Programs;

/// <summary>
/// One thing that runs a program: a facility, with the program it is on, or a type of bot, <paramref name="Bot"/>,
/// with the program its bays launch on (mining bot programs spec, Decision 7). A bot with no program for it, the
/// Evidence Bot, has <paramref name="Runs"/> null: it is here to say that its mission is uploaded, which the kernel
/// does not know (demo wins Mara over spec, Decision 1).
/// </summary>
public sealed record ProgramTarget(ExecutorId? Facility, string Name, ProgramId? Runs, bool Built, ItemId? Bot = null);

/// <summary>Targets of one type, under their heading. <paramref name="Type"/> is null for bots, whose types differ.</summary>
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
    /// <summary>The bot whose mission is uploaded, so the panel that says so names it from the catalog as its row does.</summary>
    public static readonly ItemId EvidenceBot = new("evidence_bot");

    /// <summary>What a bot program reads as run by when it is what a type of bot launches on.</summary>
    public const string LaunchDefault = "LAUNCH DEFAULT";

    /// <summary>
    /// Everything with a program, by type and in the vessel's own order. A facility no program may touch, the
    /// Hydrogen Extractor, carries none and so is not here. The bots are every type some program is for, in the
    /// catalog's order, and then the Evidence Bot.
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
        var bots = catalog.Items.Where(i => snapshot.LaunchPrograms.ContainsKey(i.Id))
            .Select(i => new ProgramTarget(null, i.Label, snapshot.LaunchPrograms[i.Id], true, i.Id)).ToList();
        if (catalog.Item(EvidenceBot) is { } evidence)
        {
            bots.Add(new ProgramTarget(null, evidence.Label, null, true, EvidenceBot));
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

    /// <summary>The programs a type of facility, or of bot, can run, the shipped ones first.</summary>
    public static IReadOnlyList<ProgramRow> Programs(WorldSnapshot snapshot, ProgramFor type)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        return snapshot.Programs.Where(p => p.For == type)
            .Select(p => new ProgramRow(p.Id, p.Label, !p.Id.IsWritten, RunBy(snapshot, p.Id))).ToList();
    }

    /// <summary>
    /// The names of everything that runs a program, slots not built yet included, because the kernel keeps a program
    /// for those too and refuses to delete it. The list and the editor beside it both show this one. A bot program is
    /// run by <see cref="LaunchDefault"/> while a type of bot launches on it, and by each bay of a trip under way
    /// that flies it, <c>PAD 1 · BAY 2</c>, the pad numbered by its place among the pads as the launch screen numbers it.
    /// </summary>
    public static IReadOnlyList<string> RunBy(WorldSnapshot snapshot, ProgramId program)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var names = snapshot.Executors.Where(e => e.Program == program).Select(e => e.Label).ToList();
        if (snapshot.LaunchPrograms.Values.Contains(program))
        {
            names.Add(LaunchDefault);
        }

        var pads = snapshot.Executors.Where(e => e.Type == FacilityType.MissionDock).Select(e => e.Id).ToList();
        foreach (var mission in snapshot.Missions.Where(m => MissionPhases.IsUnderWay(m.Phase)))
        {
            // A bay by the number the launch screen gave it, which the run keeps: one bot sent from bay 2 is BAY 2.
            var crew = mission.Crew ?? Array.Empty<FacilityProgram>();
            for (var i = 0; i < crew.Count; i++)
            {
                if (crew[i].Id == program)
                {
                    var bay = mission.Run is { } run && i < run.Bays.Count ? run.Bays[i] : i + 1;
                    names.Add($"PAD {pads.IndexOf(mission.Dock) + 1} · BAY {bay}");
                }
            }
        }

        return names;
    }
}
