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
    internal ProgramId AddProgram(ProgramFor type, string name, IReadOnlyList<ProgramRule> rules)
    {
        if (Catalog.FirstProgramFor(type) is null)
        {
            throw new ArgumentException("No program is for this kind of facility.");
        }

        RequireOpen(type);

        RequireName(name, type, except: null);
        RequireRules(type, rules);

        var program = new FacilityProgram(State.Programs.MintWritten(), name, type, rules.ToArray());
        State.Programs.Write(program);
        Snapshot = AfterCommand();
        return program.Id;
    }

    /// <summary>
    /// Copies a program under the next free name (<see cref="ProgramNames.ForCopy"/>) and answers the copy's id (<see cref="Simulation.CloneProgram"/>).
    /// A target that ran the source runs the copy, so the player who clones the program of the facility in front
    /// of them goes on to change that facility alone.
    /// </summary>
    internal ProgramId CloneProgram(ProgramId source, ExecutorId? target)
    {
        var program = RequireProgram(source);
        var facility = target is { } id
            ? _resolve.Facility(id) ?? throw new ArgumentException($"No facility '{id}' aboard.")
            : null;

        var name = ProgramNames.ForCopy(program, NamesFor(program.For, except: null));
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
    internal void ChangeProgram(ProgramId id, IReadOnlyList<ProgramRule> rules)
    {
        var program = RequireWritten(id);
        RequireRules(program.For, rules);
        State.Programs.Write(program with { Rules = rules.ToArray() });
        Snapshot = AfterCommand();
    }

    /// <summary>Gives one of the player's programs another name (<see cref="Simulation.RenameProgram"/>).</summary>
    internal void RenameProgram(ProgramId id, string name)
    {
        var program = RequireWritten(id);
        RequireName(name, program.For, except: id);
        State.Programs.Write(program with { Label = name });
        Snapshot = AfterCommand();
    }

    /// <summary>
    /// Forgets one of the player's programs (<see cref="Simulation.DeleteProgram"/>). Refused while a facility
    /// runs it, built or not, or a bot keeps it, home or away: choosing another in its place would be the kernel deciding
    /// what that facility or that bot does. The setting for new bots holds nothing back, since it names no machine there
    /// is: a kind that starts on the program goes back to its first shipped one.
    /// </summary>
    internal void DeleteProgram(ProgramId id)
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

        if (State.Bots.Bots.Find(b => b.Program == id) is { } keeper)
        {
            throw new ArgumentException($"'{program.Label}' is kept by {keeper.Name}.");
        }

        // A trip away flies its own copy, so it never holds a program back.
        State.Programs.Forget(id);
        foreach (var purpose in State.NewBotPrograms.Where(p => p.Value == id).Select(p => p.Key).ToList())
        {
            State.NewBotPrograms.Remove(purpose);
        }

        Snapshot = AfterCommand();
    }

    /// <summary>
    /// Sets what a new bot whose tool is for <paramref name="purpose"/> starts on (<see cref="Simulation.SetNewBotProgram"/>).
    /// Refused for a purpose the catalog lacks, one no program is for, and a program for anything else; a refusal changes
    /// nothing. Setting the shipped default is held like any other choice.
    /// </summary>
    internal void SetNewBotProgram(PurposeId purpose, ProgramId id)
    {
        if (Catalog.Purpose(purpose) is not { } work)
        {
            throw new ArgumentException($"There is no purpose '{purpose}'.");
        }

        RequireOpen(ProgramFor.OfPurpose(purpose));

        if (State.AllPrograms(Catalog).All(p => p.For != ProgramFor.OfPurpose(purpose)))
        {
            throw new ArgumentException($"No program is for {work.Label.ToLowerInvariant()}.");
        }

        var program = RequireProgram(id);
        if (program.For != ProgramFor.OfPurpose(purpose))
        {
            throw new ArgumentException(NotFor(program, purpose));
        }

        State.NewBotPrograms[purpose] = id;
        Snapshot = AfterCommand();
    }

    /// <summary><c>'Basic' is no program for mining rocks.</c></summary>
    private string NotFor(FacilityProgram program, PurposeId purpose) =>
        $"'{program.Label}' is no program for {Catalog.Purpose(purpose)!.Label.ToLowerInvariant()}.";

    /// <summary>
    /// The program of this id, refused when there is none, when the story keeps back the work it is for, and when it uses a word the vessel has not found: a shipped
    /// program that does is not listed, and one copied or given to a bot would put the word in the player's hands all the same.
    /// </summary>
    private FacilityProgram RequireProgram(ProgramId id)
    {
        var program = State.ProgramOf(Catalog, id) ?? throw new ArgumentException($"There is no program '{id}'.");
        RequireOpen(program.For);
        RequireFound(program.Rules);
        return program;
    }

    /// <summary>Refuses a command about work the story has not reached (<see cref="StoryLock"/>), by the work's name.</summary>
    private void RequireOpen(ProgramFor type)
    {
        if (StoryLock.ClosedBy(type, Catalog, State.StoryLocks, State.StoryFlags) is not null)
        {
            throw new ArgumentException(StoryLock.Refusal(Catalog.Purpose(type.Purpose!.Value)!.Label));
        }
    }

    private FacilityProgram RequireWritten(ProgramId id)
    {
        var program = RequireProgram(id);
        return id.IsWritten ? program : throw new ArgumentException($"{program.Label} is built in. Clone it to change it.");
    }

    private IEnumerable<string> NamesFor(ProgramFor type, ProgramId? except) =>
        State.AllPrograms(Catalog).Where(p => p.For == type && p.Id != except).Select(p => p.Label);

    private void RequireName(string name, ProgramFor type, ProgramId? except)
    {
        if (ProgramCheck.NameFault(name, NamesFor(type, except)) is { } fault)
        {
            throw new ArgumentException(fault);
        }
    }

    private void RequireRules(ProgramFor type, IReadOnlyList<ProgramRule> rules)
    {
        if (ProgramCheck.Faults(type, rules, Catalog).FirstOrDefault() is { } fault)
        {
            throw new ArgumentException($"{fault.Path}: {fault.Message}");
        }

        RequireFound(rules);
    }

    /// <summary>Refuses rules that say what the vessel has yet to find (<see cref="WorldState.MayUse"/>), by the first thing that is.</summary>
    private void RequireFound(IReadOnlyList<ProgramRule> rules)
    {
        if (ProgramFinds.Lacking(rules, State.MayUse(Catalog), Catalog) is [var lacked, ..])
        {
            throw new ArgumentException(ProgramFinds.Refusal(lacked, Catalog));
        }
    }
}
