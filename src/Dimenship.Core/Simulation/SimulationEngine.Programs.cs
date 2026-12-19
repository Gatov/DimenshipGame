using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.State;

namespace Dimenship.Core.Simulation;

/// <summary>
/// The player's programs (facility programs spec, Decision 8): added, cloned, changed, renamed and deleted.
/// A program is shared by every facility set to it, so one change reaches them all, each when it next has no
/// job; the job in hand is finished as it was set. Nothing here touches a batch.
/// <para>
/// What the editor lets through is checked again here, by the same <see cref="ProgramCheck"/>, because a command
/// can come from a script or a later controller, and a program the runner has no answer for would stop the tick
/// and not the command.
/// </para>
/// </summary>
public sealed partial class SimulationEngine
{
    /// <summary>Keeps a program the player wrote and answers its id (<see cref="Simulation.AddProgram"/>).</summary>
    public ProgramId AddProgram(FacilityType type, string name, IReadOnlyList<ProgramRule> rules)
    {
        if (Catalog.FirstProgramFor(type) is null)
        {
            throw new ArgumentException("No program is for this kind of facility.");
        }

        RequireName(name, type, except: null);
        RequireRules(type, rules);

        var program = new FacilityProgram(State.Programs.MintWritten(), name, type, rules.ToArray());
        State.Programs.Write(program);
        Snapshot = AfterCommand();
        return program.Id;
    }

    /// <summary>
    /// Copies a program under the next free name and answers the copy's id (<see cref="Simulation.CloneProgram"/>).
    /// A target that ran the source runs the copy, so the player who clones the program of the facility in front
    /// of them goes on to change that facility alone.
    /// </summary>
    public ProgramId CloneProgram(ProgramId source, ExecutorId? target)
    {
        var program = RequireProgram(source);
        FacilityInstance? facility = null;
        if (target is { } id && !_facilitiesById.TryGetValue(id, out facility))
        {
            throw new ArgumentException($"No facility '{id}' aboard.");
        }

        var name = ProgramNames.NextClone(program.Label, NamesFor(program.For, except: null));
        var clone = program with { Id = State.Programs.MintWritten(), Label = name };
        State.Programs.Write(clone);
        if (facility is not null && facility.Program == source)
        {
            facility.Program = clone.Id;
        }

        Snapshot = AfterCommand();
        return clone.Id;
    }

    /// <summary>Gives one of the player's programs other rules (<see cref="Simulation.ChangeProgram"/>).</summary>
    public void ChangeProgram(ProgramId id, IReadOnlyList<ProgramRule> rules)
    {
        var program = RequireWritten(id);
        RequireRules(program.For, rules);
        State.Programs.Write(program with { Rules = rules.ToArray() });
        Snapshot = AfterCommand();
    }

    /// <summary>Gives one of the player's programs another name (<see cref="Simulation.RenameProgram"/>).</summary>
    public void RenameProgram(ProgramId id, string name)
    {
        var program = RequireWritten(id);
        RequireName(name, program.For, except: id);
        State.Programs.Write(program with { Label = name });
        Snapshot = AfterCommand();
    }

    /// <summary>
    /// Forgets one of the player's programs (<see cref="Simulation.DeleteProgram"/>). Refused while a facility
    /// runs it, built or not: choosing another in its place would be the kernel deciding what that facility does.
    /// </summary>
    public void DeleteProgram(ProgramId id)
    {
        var program = RequireProgram(id);
        if (!id.IsWritten)
        {
            throw new ArgumentException($"{program.Label} is built in and cannot be deleted.");
        }

        var runBy = State.Vessel.Facilities.Where(f => f.Program == id).Select(f => WorldState.NameOf(Catalog, f)).ToList();
        if (runBy.Count > 0)
        {
            throw new ArgumentException(runBy.Count == 1
                ? $"{runBy[0]} runs {program.Label}."
                : $"{string.Join(", ", runBy.SkipLast(1))} and {runBy[^1]} run {program.Label}.");
        }

        State.Programs.Forget(id);
        Snapshot = AfterCommand();
    }

    private FacilityProgram RequireProgram(ProgramId id) =>
        State.ProgramOf(Catalog, id) ?? throw new ArgumentException($"There is no program '{id}'.");

    private FacilityProgram RequireWritten(ProgramId id)
    {
        var program = RequireProgram(id);
        return id.IsWritten ? program : throw new ArgumentException($"{program.Label} is built in. Clone it to change it.");
    }

    private IEnumerable<string> NamesFor(FacilityType type, ProgramId? except) =>
        Catalog.Programs.Concat(State.Programs.Written).Where(p => p.For == type && p.Id != except).Select(p => p.Label);

    private void RequireName(string name, FacilityType type, ProgramId? except)
    {
        if (ProgramCheck.NameFault(name, NamesFor(type, except)) is { } fault)
        {
            throw new ArgumentException(fault);
        }
    }

    private void RequireRules(FacilityType type, IReadOnlyList<ProgramRule> rules)
    {
        if (ProgramCheck.Faults(type, rules, Catalog.Items, Catalog.Schematics.All).FirstOrDefault() is { } fault)
        {
            throw new ArgumentException($"{fault.Path}: {fault.Message}");
        }
    }
}
