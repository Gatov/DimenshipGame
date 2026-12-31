using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;
using Dimenship.Shell;
using Dimenship.ShellModel.Robotics;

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
public sealed class ProgramScreen : IParked
{
    public static ParkedLifetime Lifetime => ParkedLifetime.World;

    private readonly Func<Command, CommandResult> _execute;
    private readonly Dictionary<ProgramId, ProgramEditor> _drafts = new();
    private readonly Dictionary<ProgramFor, ProgramEditor> _new = new();
    private WorldSnapshot? _snapshot;
    private (FacilityProgram Program, int Home, IReadOnlyList<string> Lines)? _record;

    public ProgramScreen(ContentCatalog catalog, Func<Command, CommandResult> execute)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(execute);
        Catalog = catalog;
        _execute = execute;
    }

    /// <summary>The rulebook the programs here are checked against, for the views that draw them: one of their own could offer a block this refuses.</summary>
    public ContentCatalog Catalog { get; }

    /// <summary>Whether the column beside the rules shows what the words mean and not the blocks to drag. Here with the rest of what is picked, or a look at the vessel would close the list.</summary>
    public bool ShowsWords { get; set; }

    /// <summary>
    /// A purpose no program is for is picked, the story's missions. Its bots' mission is uploaded, and nothing else here
    /// speaks of it.
    /// </summary>
    public bool OnBot { get; private set; }

    /// <summary>The facility picked.</summary>
    public ExecutorId? Target { get; private set; }

    /// <summary>
    /// The purpose picked whose programs are listed, mining. This screen speaks of what bots are for, whatever their frame,
    /// and never of one bot (bot equipment spec, Decision 11): RUN gives a program to every bot of the purpose at home and to
    /// new ones, and an edited built-in's copy takes its place with each that kept it, as a facility's copy does on the facility.
    /// </summary>
    public PurposeId? Purpose { get; private set; }

    /// <summary>The kind of facility, or the bots' purpose, whose programs are listed.</summary>
    public ProgramFor? Type { get; private set; }

    /// <summary>The program shown, or null for the new one of <see cref="Type"/> the vessel does not have yet.</summary>
    public ProgramId? Shown { get; private set; }

    /// <summary>The draft on screen, the program's own rules while nothing is changed. Null while <see cref="OnBot"/>.</summary>
    public ProgramEditor? Draft { get; private set; }

    /// <summary>Why the last press did nothing, until the next press.</summary>
    public CommandRefused? Refused { get; private set; }

    /// <summary>Whether the program shown came with the game, and so is copied by the first edit and never changed.</summary>
    public bool BuiltIn => Shown is { IsWritten: false };

    /// <summary>The name of the new program of this kind waiting to be applied, or null when none is.</summary>
    public string? NewName => Type is { } type && _new.TryGetValue(type, out var draft) ? draft.Name : null;

    /// <summary>
    /// Whether the facility picked runs the program shown, or, for a purpose, whether giving it would change nothing:
    /// new bots start on it and every bot of the purpose at home keeps it.
    /// </summary>
    public bool TargetRunsShown => Shown is { } shown && (Purpose is { } purpose
        ? NewBotProgram(purpose) == shown && !AtHomeWithout(purpose, shown).Any()
        : Facility?.Program == shown);

    /// <summary>
    /// How a bot flies that no rule tells, for a purpose that has tactics, and empty for any other (fighter programs spec, Decision 17). A default
    /// that stands in no line of the program has to be said beside it, or a player looks for the rule that made the bot fly straight in. That a tactic
    /// lasts no longer than its rule is said too: beside the target, under <c>if this has no target</c>, it is flown for one tick and no more.
    /// </summary>
    public string TacticsNote => Type is { } type && ProgramBlocks.TacticsFor(type, Catalog).FirstOrDefault(t => t.Maneuver == Maneuver.HeadOn) is { } unsaid
        ? $"A tactic lasts while a rule sets it. With none set, a bot flies {unsaid.Label.ToLowerInvariant()}."
        : string.Empty;

    /// <summary>Whether somebody runs the program shown or starts on it, and DELETE is off.</summary>
    public bool Held => Shown is { } shown && _snapshot is not null && ProgramTargets.RunBy(_snapshot, shown).Count > 0;

    /// <summary>
    /// The bots of the purpose picked that are in no hangar and keep another program than the one shown, a line each, by where
    /// Robotics says each is: <c>HM-B3 IS AWAY · PAD 1 AND KEEPS NEAREST ROCK</c>. A bot takes a program only in the hangar (the
    /// owner, 2026-12-25), so RUN passes these by, and without the line it would read as having reached them.
    /// </summary>
    public IReadOnlyList<string> KeptAway =>
        Purpose is { } purpose && Shown is { } shown && _snapshot is { } snapshot
            ? snapshot.Bots.Where(b => b.Purpose == purpose && b.Hangar is null && b.Program is { } kept && kept != shown)
                .Select(b => $"{b.Name} IS {BotPlace.Of(b, snapshot)} AND KEEPS {snapshot.Program(b.Program!.Value)?.Label.ToUpperInvariant()}").ToList()
            : Array.Empty<string>();

    /// <summary>
    /// The step the target's job came from (<see cref="ProgramPath"/>), while it runs the program shown and the draft
    /// is that program unchanged. On a changed draft the line would be one the facility has never read.
    /// </summary>
    public string? JobStep =>
        Target is { } target && TargetRunsShown && !Draft!.Changed
        && RoomReport.For(_snapshot!, Catalog, target) is { CurrentLine: { } line } report
            ? report.ProgramLines[line].Path
            : null;

    /// <summary>
    /// How the fights of the program shown came out (<see cref="ProgramRecord"/>), and nothing for one no fight flew. Of the program as it is
    /// applied and never of the draft, which has flown nothing: an edit half made would otherwise empty the record it is judged by.
    /// <para>
    /// Kept until the program or the trips that are home change. The view asks on every snapshot, and the answer walks every trip of the campaign.
    /// </para>
    /// </summary>
    public IReadOnlyList<string> RecordLines
    {
        get
        {
            if (Shown is not { } shown || _snapshot is not { } snapshot || snapshot.Program(shown) is not { } program)
            {
                return Array.Empty<string>();
            }

            var home = snapshot.Missions.Count(m => MissionPhases.IsHome(m.Phase));
            if (_record is not { } kept || kept.Home != home || kept.Program.Id != program.Id || !ProgramEditor.SameSteps(kept.Program.Rules, program.Rules))
            {
                _record = kept = (program, home, ProgramRecord.Of(snapshot, Catalog, program)?.Lines(Catalog) ?? Array.Empty<string>());
            }

            return kept.Lines;
        }
    }

    private ExecutorState? Facility => Target is { } target ? _snapshot?.Executor(target) : null;

    /// <summary>Whether a program has changes that were not applied.</summary>
    public bool IsEdited(ProgramId program) => _drafts.TryGetValue(program, out var draft) && draft.Changed;

    /// <summary>
    /// Takes the vessel as it is now. The first one picks the first facility listed that is built, and a program that is gone gives
    /// way to the one the target runs, or a new bot starts on.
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

        if (Purpose is null && Facility is null)
        {
            // In the list's order and not the vessel's, so the one picked is the one at the top.
            var first = ProgramTargets.Of(snapshot, Catalog).SelectMany(g => g.Targets).FirstOrDefault(t => t is { Built: true, Facility: not null });
            if (first?.Facility is { } facility)
            {
                Pick(facility);
            }
        }
        else if (Shown is { } shown && snapshot.Program(shown) is null)
        {
            Back();
        }
    }

    /// <summary>
    /// Picks a purpose and shows the program a new bot of it starts on; one no program is for, the story's missions, is
    /// picked with nothing to show (<see cref="OnBot"/>).
    /// </summary>
    public void PickPurpose(PurposeId purpose)
    {
        Refused = null;
        Target = null;
        if (NewBotProgram(purpose) is not { } program)
        {
            OnBot = true;
            Purpose = null;
            Type = null;
            Shown = null;
            Draft = null;
            return;
        }

        OnBot = false;
        Purpose = purpose;
        Type = ProgramFor.OfPurpose(purpose);
        Show(program);
    }

    /// <summary>Picks a facility and shows the program it runs. Nothing for one that is not built or runs none.</summary>
    public void Pick(ExecutorId facility)
    {
        if (_snapshot?.Executor(facility) is not { Built: true, Program: { } program } state)
        {
            return;
        }

        OnBot = false;
        Purpose = null;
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

        Adopt(source.Id, accepted!.Program!.Value);
        var copy = ProgramEditor.For(source with { Id = accepted.Program!.Value });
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

    /// <summary>
    /// Sets the target to run the program shown, or gives it to the bots of a purpose (GIVE TO ALL): to new ones and to each at
    /// home. A bot that is away is sent nothing (<see cref="KeptAway"/>).
    /// </summary>
    public bool Run()
    {
        Refused = null;
        if (Shown is not { } shown)
        {
            return false;
        }

        if (Purpose is not { } purpose)
        {
            return Target is { } target && Send(new SetRoomProgram(target, shown), out _);
        }

        return Send(new SetNewBotProgram(purpose, shown), out _)
            && AtHomeWithout(purpose, shown).ToList().All(bot => Send(new SetBotProgram(bot.Id, shown), out _));
    }

    /// <summary>The bots of <paramref name="purpose"/> in a hangar that keep another program than <paramref name="program"/>.</summary>
    private IEnumerable<BotState> AtHomeWithout(PurposeId purpose, ProgramId program) =>
        _snapshot!.Bots.Where(b => b.Purpose == purpose && b.Hangar is not null && b.Program != program);

    /// <summary>Copies the program shown, as the vessel has it, and shows the copy.</summary>
    public bool Clone()
    {
        Refused = null;
        if (Shown is not { } shown || _snapshot?.Program(shown) is not { } source || !Send(new CloneProgram(shown, Target), out var accepted))
        {
            return false;
        }

        Adopt(shown, accepted!.Program!.Value);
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

        Back();
        return true;
    }

    /// <summary>Back to what the facility runs, or a new bot starts on.</summary>
    private void Back()
    {
        if (Purpose is { } purpose)
        {
            PickPurpose(purpose);
        }
        else
        {
            Pick(Target!.Value);
        }
    }

    /// <summary>
    /// Every bot at home that kept the original keeps the copy, and new bots start on it when they started on the original
    /// (bots are individuals spec, Decision 5), as <see cref="CloneProgram"/> sets a facility running the copy of what it
    /// ran; the kernel's command for a copy names a facility only, so the bots' are commands of their own. Without the bots
    /// themselves, an edit of a shipped program would be flown by nobody until another bot was made. A bot that is away
    /// stays on the original: the kernel changes no program of a bot that is not in the hangar.
    /// </summary>
    private void Adopt(ProgramId source, ProgramId copy)
    {
        if (Purpose is not { } purpose)
        {
            return;
        }

        foreach (var bot in _snapshot!.Bots.Where(b => b.Purpose == purpose && b.Program == source && b.Hangar is not null))
        {
            Send(new SetBotProgram(bot.Id, copy), out _);
        }

        if (NewBotProgram(purpose) == source)
        {
            Send(new SetNewBotProgram(purpose, copy), out _);
        }
    }

    private ProgramId? NewBotProgram(PurposeId purpose) =>
        _snapshot is not null && _snapshot.NewBotPrograms.TryGetValue(purpose, out var program) ? program : null;

    private void Open(ProgramEditor draft)
    {
        _drafts[draft.Id!.Value] = draft;
        Shown = draft.Id;
        Draft = draft;
    }

    private IEnumerable<string> Names(ProgramFor type) => _snapshot!.Programs.Where(p => p.For == type).Select(p => p.Label);

    private bool Send(Command command, out CommandAccepted? accepted)
    {
        var result = _execute(command);
        accepted = result as CommandAccepted;
        Refused = result as CommandRefused;
        return accepted is not null;
    }
}
