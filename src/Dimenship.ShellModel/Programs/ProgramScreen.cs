using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Programs;

/// <summary>
/// The Programs screen: whose program is looked at, which program is shown, and the drafts not applied yet
/// (facility programs spec, Decisions 8 and 9).
/// <para>
/// Two choices and not one. Picking a facility shows the program it runs; showing a program changes no facility.
/// One choice for both would put a program on a factory because the player wanted to read it.
/// </para>
/// <para>
/// The shell keeps it across a view change, since the view is freed on each one and a half-written program must
/// not go with it. It belongs to one campaign: a program's id means nothing in another.
/// </para>
/// </summary>
public sealed class ProgramScreen
{
    private readonly ContentCatalog _catalog;
    private readonly Func<Command, CommandResult> _execute;
    private readonly Dictionary<ProgramId, ProgramEditor> _drafts = new();
    private readonly Dictionary<FacilityType, ProgramEditor> _new = new();
    private WorldSnapshot? _snapshot;

    public ProgramScreen(ContentCatalog catalog, Func<Command, CommandResult> execute)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(execute);
        _catalog = catalog;
        _execute = execute;
    }

    /// <summary>The Evidence Bot is picked. Its program is no facility's, and nothing else here speaks of it.</summary>
    public bool OnBot { get; private set; }

    /// <summary>The facility picked.</summary>
    public ExecutorId? Target { get; private set; }

    /// <summary>The kind of facility whose programs are listed.</summary>
    public FacilityType? Type { get; private set; }

    /// <summary>The program shown, or null for the new one of <see cref="Type"/> the vessel does not have yet.</summary>
    public ProgramId? Shown { get; private set; }

    /// <summary>The draft on screen, the program's own rules while nothing is changed. Null with the bot picked.</summary>
    public ProgramEditor? Draft { get; private set; }

    /// <summary>Why the last press did nothing, until the next press.</summary>
    public CommandRefused? Refused { get; private set; }

    /// <summary>Whether the program shown came with the game, and so is copied by the first edit and never changed.</summary>
    public bool BuiltIn => Shown is { IsWritten: false };

    /// <summary>Whether a new program of this kind is waiting to be applied.</summary>
    public bool HasNew => Type is { } type && _new.ContainsKey(type);

    /// <summary>The name of the new program waiting to be applied.</summary>
    public string? NewName => Type is { } type && _new.TryGetValue(type, out var draft) ? draft.Name : null;

    public bool TargetRunsShown => Shown is { } shown && Facility?.Program == shown;

    /// <summary>
    /// The step the target's job came from (<see cref="ProgramPath"/>), while it runs the program shown and the draft
    /// is that program unchanged. On a changed draft the line would be one the facility has never read.
    /// </summary>
    public string? JobStep
    {
        get
        {
            if (!TargetRunsShown || Draft!.Changed || RoomReport.For(_snapshot!, _catalog, Target!.Value)?.CurrentLine is not { } line)
            {
                return null;
            }

            return RuleText.Lines(_snapshot!.Program(Shown!.Value)!, _catalog)[line].Path;
        }
    }

    private ExecutorState? Facility => Target is { } target ? _snapshot?.Executors.FirstOrDefault(e => e.Id == target) : null;

    /// <summary>Whether a program has changes that were not applied.</summary>
    public bool IsEdited(ProgramId program) => _drafts.TryGetValue(program, out var draft) && draft.Changed;

    /// <summary>
    /// Takes the vessel as it is now. The first one picks the first facility listed that is built, and a program that is gone gives
    /// way to the one the target runs.
    /// </summary>
    public void See(WorldSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        _snapshot = snapshot;
        foreach (var gone in _drafts.Keys.Where(id => snapshot.Program(id) is null).ToList())
        {
            _drafts.Remove(gone);
        }

        if (OnBot)
        {
            return;
        }

        if (Facility is null)
        {
            // In the list's order and not the vessel's, so the one picked is the one at the top.
            var first = ProgramTargets.Of(snapshot, _catalog).SelectMany(g => g.Targets).FirstOrDefault(t => t is { Built: true, Facility: not null });
            if (first?.Facility is { } facility)
            {
                Pick(facility);
            }
        }
        else if (Shown is { } shown && snapshot.Program(shown) is null)
        {
            Pick(Target!.Value);
        }
    }

    public void PickBot()
    {
        Refused = null;
        OnBot = true;
        Target = null;
        Type = null;
        Shown = null;
        Draft = null;
    }

    /// <summary>Picks a facility and shows the program it runs. Nothing for one that is not built or runs none.</summary>
    public void Pick(ExecutorId facility)
    {
        if (_snapshot?.Executors.FirstOrDefault(e => e.Id == facility) is not { Built: true, Program: { } program } state)
        {
            return;
        }

        OnBot = false;
        Target = facility;
        Type = state.Type;
        Show(program);
    }

    /// <summary>Shows a program of the kind listed, and its draft if it has one. No facility is changed.</summary>
    public void Show(ProgramId program)
    {
        if (_snapshot?.Program(program) is not { } found || found.For != Type)
        {
            return;
        }

        Refused = null;
        Shown = program;
        if (!_drafts.TryGetValue(program, out var draft))
        {
            draft = ProgramEditor.For(found);
            if (program.IsWritten)
            {
                _drafts.Add(program, draft);
            }
        }

        Draft = draft;
    }

    /// <summary>Shows the new program of the kind listed, starting one if there is none.</summary>
    public void New()
    {
        if (Type is not { } type)
        {
            return;
        }

        Refused = null;
        if (!_new.TryGetValue(type, out var draft))
        {
            draft = ProgramEditor.New(type, Names(type));
            _new.Add(type, draft);
        }

        Shown = null;
        Draft = draft;
    }

    /// <summary>
    /// Makes one change to the draft; false when it changed nothing. The first change to a built-in program copies
    /// it and is made to the copy, which the target runs from then on if it ran the original (Decision 8). It is
    /// tried first, so that a block dropped where it cannot stand does not leave a copy behind.
    /// </summary>
    public bool Edit(Action<ProgramEditor> change)
    {
        ArgumentNullException.ThrowIfNull(change);
        Refused = null;
        if (Draft is not { } draft)
        {
            return false;
        }

        if (!BuiltIn)
        {
            var before = draft.Rules;
            change(draft);
            return !ReferenceEquals(before, draft.Rules);
        }

        var source = _snapshot!.Program(Shown!.Value)!;
        var trial = ProgramEditor.For(source);
        change(trial);
        if (!trial.Changed || !Send(new CloneProgram(source.Id, Target), out var accepted))
        {
            return false;
        }

        var copy = ProgramEditor.For(source with { Id = accepted!.Program!.Value });
        change(copy);
        Open(copy);
        return true;
    }

    /// <summary>Gives the draft to the vessel. The facilities running it read it when they next have no job.</summary>
    public bool Apply()
    {
        Refused = null;
        if (Draft is not { } draft || draft.Apply() is not { } command || !Send(command, out var accepted))
        {
            return false;
        }

        if (draft.Id is { } id)
        {
            draft.Applied(id);
            return true;
        }

        _new.Remove(draft.Type);
        draft.Applied(accepted!.Program!.Value);
        Open(draft);
        return true;
    }

    /// <summary>Sets the target to run the program shown.</summary>
    public bool Run()
    {
        Refused = null;
        return Target is { } target && Shown is { } shown && Send(new SetRoomProgram(target, shown), out _);
    }

    /// <summary>Copies the program shown, as the vessel has it, and shows the copy.</summary>
    public bool Clone()
    {
        Refused = null;
        if (Shown is not { } shown || _snapshot?.Program(shown) is not { } source || !Send(new CloneProgram(shown, Target), out var accepted))
        {
            return false;
        }

        Open(ProgramEditor.For(source with { Id = accepted!.Program!.Value }));
        return true;
    }

    /// <summary>Renames the program shown, at once and whatever its draft holds; a new one only once it is applied.</summary>
    public bool Rename(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        Refused = null;
        name = name.Trim();
        if (Shown is { } shown)
        {
            return Send(new RenameProgram(shown, name), out _);
        }

        if (Draft is not { } draft)
        {
            return false;
        }

        if (ProgramCheck.NameFault(name, Names(draft.Type)) is { } fault)
        {
            Refused = new CommandRefused(new AddProgram(draft.Type, name, draft.Rules), fault);
            return false;
        }

        draft.Name = name;
        return true;
    }

    /// <summary>Forgets the program shown, or throws away the new one, and goes back to what the target runs.</summary>
    public bool Delete()
    {
        Refused = null;
        if (Draft is not { } draft)
        {
            return false;
        }

        if (Shown is { } shown)
        {
            if (!Send(new DeleteProgram(shown), out _))
            {
                return false;
            }

            _drafts.Remove(shown);
        }
        else
        {
            _new.Remove(draft.Type);
        }

        Pick(Target!.Value);
        return true;
    }

    private void Open(ProgramEditor draft)
    {
        _drafts[draft.Id!.Value] = draft;
        Shown = draft.Id;
        Draft = draft;
    }

    private IEnumerable<string> Names(FacilityType type) => _snapshot!.Programs.Where(p => p.For == type).Select(p => p.Label);

    private bool Send(Command command, out CommandAccepted? accepted)
    {
        var result = _execute(command);
        accepted = result as CommandAccepted;
        Refused = result as CommandRefused;
        return accepted is not null;
    }
}
