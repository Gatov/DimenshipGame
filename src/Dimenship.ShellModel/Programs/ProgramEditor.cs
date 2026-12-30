using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Programs;

/// <summary>
/// One draft of a facility's program, changed block by block (facility programs spec, Decisions 8 and 9).
/// Nothing reaches the vessel until <see cref="Apply"/>'s command is sent.
/// <para>
/// It holds the kernel's own rules and no form of its own. The rules are immutable, so an edit replaces them and
/// the earlier ones are the undo. A mutable copy for the editor would have to be turned into rules at the end,
/// and the two could then say different things.
/// </para>
/// <para>
/// Places are <see cref="ProgramPath"/>s, the ones a fault and a line of the text carry, so the block marked is
/// always the block meant.
/// </para>
/// </summary>
public sealed class ProgramEditor
{
    /// <summary>How many edits can be taken back.</summary>
    public const int MostUndos = 64;

    private IReadOnlyList<ProgramRule> _given;
    private readonly List<IReadOnlyList<ProgramRule>> _undo = new();
    private readonly List<IReadOnlyList<ProgramRule>> _redo = new();

    private ProgramEditor(ProgramId? id, ProgramFor type, string name, IReadOnlyList<ProgramRule> rules)
    {
        Id = id;
        Type = type;
        Name = name;
        _given = rules;
        Rules = rules;
    }

    /// <summary>A draft of a program there is.</summary>
    public static ProgramEditor For(FacilityProgram program)
    {
        ArgumentNullException.ThrowIfNull(program);
        return new ProgramEditor(program.Id, program.For, program.Label, program.Rules);
    }

    /// <summary>
    /// A new program: an empty rule for what the facility does and, where it makes things, one that loads for it,
    /// since a job with nothing to load it is the one mistake every first program would make. A bot's starts with
    /// GO HOME, <c>if this carries cargo / return to craft / exit</c>, and an empty FIND, for the same reason: a bot that
    /// never came home would cut one rock and fly about with it until its time ran out (mining bot programs spec,
    /// Decision 7), and without the exit a FIND below would pick a rock for it and overwrite the return (named rules spec,
    /// Decision 8). <paramref name="taken"/> are the names of the others of its type.
    /// </summary>
    public static ProgramEditor New(ProgramFor type, IEnumerable<string> taken)
    {
        ArgumentNullException.ThrowIfNull(taken);
        IReadOnlyList<ProgramRule> rules = type.IsBot
            ? new[]
            {
                new ProgramRule("Go home", new RuleStep[]
                {
                    new Branch(new FactHolds(Fact.CarriesCargo), new RuleStep[] { new ReturnToCraft(), new ExitProgram() }, null),
                }),
                new ProgramRule("Find", Array.Empty<RuleStep>()),
            }
            : type.Facility switch
            {
                FacilityType.MissionDock => new[] { new ProgramRule("Unload", Array.Empty<RuleStep>()) },
                FacilityType.Factory or FacilityType.MatterReactor => new[]
                {
                    new ProgramRule("Choose a job", Array.Empty<RuleStep>()),
                    new ProgramRule("Load for it", new RuleStep[] { new LoadJob(null) }),
                },
                _ => Array.Empty<ProgramRule>(),
            };
        return new ProgramEditor(null, type, ProgramNames.NextFree(ProgramNames.NewProgram, taken), rules);
    }

    /// <summary>The program this is a draft of, or null for one the vessel has not been given yet.</summary>
    public ProgramId? Id { get; private set; }

    public ProgramFor Type { get; }

    /// <summary>
    /// The name a new program is added under. One there is already is renamed by its own command, at once and
    /// outside the draft.
    /// </summary>
    public string Name { get; set; }

    public IReadOnlyList<ProgramRule> Rules { get; private set; }

    /// <summary>Whether there is anything to apply: always for a new program, and otherwise when the rules read differently.</summary>
    public bool Changed => Id is null || !SameRules(_given, Rules);

    /// <summary>
    /// Whether <see cref="Insert"/> would take it: not for a list that is not there, nor for a step, or anything
    /// under it, that the program's type does not take. The screen asks this and the two below while a block is over a
    /// place, so what it offers to take is what the drop then does.
    /// </summary>
    public bool CanInsert(string bodyPath, int index, RuleStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        return HasPlace(bodyPath, index) && Takes(step) && StandsIn(bodyPath, step)
            && Lands(step, Inserted(ProgramPath.Steps(Rules, bodyPath)!, index, step));
    }

    /// <summary>
    /// Whether <see cref="Move"/> would move it: not a step into itself, nor a stage out
    /// of a target's stages or anything else into them, nor a where below a sort.
    /// </summary>
    public bool CanMove(string stepPath, string bodyPath, int index)
    {
        if (ProgramPath.Step(Rules, stepPath) is not { } step || !HasPlace(bodyPath, index)
            || ProgramPath.IsUnder(bodyPath, stepPath) || !StandsIn(bodyPath, step))
        {
            return false;
        }

        // The list is asked for while the stand-in still holds the step's old place: taking that out moves what stands below it
        // up by one, and the path would then name another if's list, or none.
        var (placed, hole) = Placed(stepPath, bodyPath, index);
        return Lands(step, ProgramPath.Steps(placed, bodyPath)!.Where(s => !ReferenceEquals(s, hole)).ToList());
    }

    /// <summary>Whether the <c>if</c> at a place can be given this question (<see cref="SetCondition"/>).</summary>
    public bool CanAsk(string branchPath, RuleCondition condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return ProgramPath.Step(Rules, branchPath) is Branch && ProgramCheck.Fits(condition, Type);
    }

    /// <summary>Puts a step into a list before <paramref name="index"/>. False, changing nothing, where <see cref="CanInsert"/> says no.</summary>
    public bool Insert(string bodyPath, int index, RuleStep step)
    {
        if (!CanInsert(bodyPath, index, step))
        {
            return false;
        }

        Edit(ProgramPath.WithBody(Rules, bodyPath, Inserted(ProgramPath.Steps(Rules, bodyPath)!, index, step)));
        return true;
    }

    /// <summary>
    /// Moves a step, with everything under it, into a list before <paramref name="index"/>, counted while the step
    /// is still where it was, which is how the player sees the gap they drop it into. False, changing nothing,
    /// where <see cref="CanMove"/> says no.
    /// </summary>
    public bool Move(string stepPath, string bodyPath, int index)
    {
        if (!CanMove(stepPath, bodyPath, index))
        {
            return false;
        }

        Edit(Moved(stepPath, bodyPath, index));
        return true;
    }

    /// <summary>
    /// The rules with a step in its new place and a stand-in in its old one, which keeps every path true: taking the step out first
    /// would move the list it is going into. A stage's stand-in is a stage, since a target's stages hold nothing else.
    /// </summary>
    private (IReadOnlyList<ProgramRule> Rules, RuleStep Hole) Placed(string stepPath, string bodyPath, int index)
    {
        var step = ProgramPath.Step(Rules, stepPath)!;
        RuleStep hole = step is TargetStage ? new SortBy(string.Empty, SortOrder.Low) : new UnloadThis();
        var held = ProgramPath.WithStep(Rules, stepPath, hole);
        return (ProgramPath.WithBody(held, bodyPath, Inserted(ProgramPath.Steps(held, bodyPath)!, index, step)), hole);
    }

    /// <summary>The rules with a step moved. The stand-in is found by being itself, since the step's arrival may have moved it.</summary>
    private IReadOnlyList<ProgramRule> Moved(string stepPath, string bodyPath, int index)
    {
        var (moved, hole) = Placed(stepPath, bodyPath, index);
        var left = ProgramPath.All(moved).First(s => ReferenceEquals(s.Step, hole)).Path;
        var alone = ProgramPath.Steps(moved, ProgramPath.Split(left)!.Value.List)!.Count == 1;
        return alone && IsElseIf(Rules, stepPath) ? WithElse(moved, Owner(left), null) : Without(moved, left);
    }

    /// <summary>
    /// Takes out a step with everything under it, a whole rule, or the whole <c>else</c> when the path is that list. Taking out
    /// an <c>else if</c> leaves the choices after it, which were never part of it as the player reads them.
    /// </summary>
    public void Remove(string path)
    {
        if (ProgramPath.Step(Rules, path) is { } step)
        {
            Edit(step is Branch branch && IsElseIf(Rules, path) ? WithElse(Rules, Owner(path), branch.Else) : Without(Rules, path));
        }
        else if (ProgramPath.IsElse(path) && ProgramPath.Steps(Rules, path) is not null)
        {
            Edit(WithElse(Rules, ProgramPath.OwnerOf(path), null));
        }
        else if (ProgramPath.RuleOf(path) is { } rule && path == ProgramPath.Rule(rule))
        {
            RemoveRule(rule);
        }
    }

    /// <summary>Puts another step in a step's place. Throws for one the program's type does not take.</summary>
    public void Replace(string stepPath, RuleStep step)
    {
        ArgumentNullException.ThrowIfNull(step);
        if (ProgramPath.Step(Rules, stepPath) is null || !Takes(step)
            || !StandsIn(ProgramPath.Split(stepPath)!.Value.List, step))
        {
            throw new ArgumentException($"That cannot stand at '{stepPath}'.", nameof(stepPath));
        }

        Edit(ProgramPath.WithStep(Rules, stepPath, step));
    }

    /// <summary>
    /// Gives a target, or an <c>if any</c>, another kind, in one edit, keeping the stages the new kind can answer and dropping the rest: a
    /// stage asking what the new kind lacks would be a fault the player did not make. Undo brings them back with the kind.
    /// </summary>
    public void SetKind(string targetPath, TargetKindId kind, ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var to = catalog.TargetKind(kind) ?? throw new ArgumentException($"There is no kind of target '{kind}'.", nameof(kind));
        Edit(ProgramPath.WithStep(Rules, targetPath, ProgramPath.Step(Rules, targetPath) switch
        {
            SetTarget target => target with { Kind = kind, Stages = Kept(target.Stages) },
            Branch { If: AnyMatches any } branch => branch with { If = any with { Kind = kind, Where = Kept(any.Where) } },
            _ => throw new ArgumentException($"There is no target at '{targetPath}'.", nameof(targetPath)),
        }));

        IReadOnlyList<TargetStage> Kept(IReadOnlyList<TargetStage> stages) => stages.Where(s => Answers(to, s)).ToList();
    }

    private static bool Answers(TargetKind kind, TargetStage stage) => stage switch
    {
        WhereNumber where => kind.Property(where.Property) is { Type: PropertyType.Number },
        WhereTag tag => kind.Property(tag.Property) is { Type: PropertyType.Tag } property && property.Values.Contains(tag.Value),
        SortBy sort => kind.Property(sort.Property) is { Type: PropertyType.Number },
        _ => false,
    };

    /// <summary>Gives an <c>if</c> another question, keeping what is under it.</summary>
    public void SetCondition(string branchPath, RuleCondition condition) =>
        Replace(branchPath, BranchAt(Rules, branchPath) with { If = condition });

    /// <summary>Adds an <c>else if</c> after the last one, before the plain <c>else</c> when there is one.</summary>
    public void AddElseIf(string branchPath)
    {
        var last = LastChoice(branchPath);
        RuleCondition question = Type.IsBot ? new FactHolds(Fact.HasNoTarget)
            : Type.Facility == FacilityType.MissionDock ? new StorageFillIs(Comparison.LessThan, 80)
            : new FactHolds(Fact.HasOrderedWork);
        Edit(WithElse(Rules, last, new RuleStep[] { new Branch(question, Array.Empty<RuleStep>(), BranchAt(Rules, last).Else) }));
    }

    /// <summary>Adds an empty <c>else</c> after the last <c>else if</c>. Nothing when there is one.</summary>
    public void AddElse(string branchPath)
    {
        var last = LastChoice(branchPath);
        if (BranchAt(Rules, last).Else is null)
        {
            Edit(WithElse(Rules, last, Array.Empty<RuleStep>()));
        }
    }

    /// <summary>
    /// Changes an <c>else if</c>'s place with the choice above it, each keeping what it does, since the order of the
    /// choices is the program's order of importance. False for anything else.
    /// </summary>
    public bool MoveChoiceUp(string path)
    {
        if (ProgramPath.Step(Rules, path) is not Branch lower || !IsElseIf(Rules, path))
        {
            return false;
        }

        var above = Owner(path);
        var upper = BranchAt(Rules, above);
        Replace(above, new Branch(lower.If, lower.Then, new RuleStep[] { new Branch(upper.If, upper.Then, lower.Else) }));
        return true;
    }

    /// <summary>
    /// Adds an empty rule at the end, named <c>RULE n</c> by the first n no rule has in any case, for the player to rename
    /// (named rules spec, Decision 6): a name is required, and one the player has to type before the rule exists would
    /// stand between them and the block they meant to drop.
    /// </summary>
    public void AddRule() =>
        Edit(Rules.Append(new ProgramRule(ProgramNames.NextFree("RULE", Rules.Select(r => r.Name.Trim())), Array.Empty<RuleStep>())).ToList());

    /// <summary>
    /// Renames a rule, trimmed, an edit like any other, and answers null. For a name
    /// <see cref="ProgramCheck.RuleNameFault"/> refuses (one another rule has in any case, or one no rule may have) it
    /// changes nothing and answers the check's words, which the screen shows.
    /// </summary>
    public string? RenameRule(int index, string name)
    {
        if (index < 0 || index >= Rules.Count)
        {
            return $"There is no rule {index + 1}.";
        }

        if (ProgramCheck.RuleNameFault(name, Rules.Where((_, i) => i != index).Select(r => r.Name)) is { } refused)
        {
            return refused;
        }

        Edit(Rules.Select((r, i) => i == index ? r with { Name = name.Trim() } : r).ToList());
        return null;
    }

    public void RemoveRule(int index) => Edit(Rules.Where((_, i) => i != index).ToList());

    /// <summary>Moves a rule to another place in the list, counted without it.</summary>
    public void MoveRule(int from, int to)
    {
        if (from < 0 || from >= Rules.Count || to < 0 || to >= Rules.Count)
        {
            return;
        }

        var rules = Rules.ToList();
        var rule = rules[from];
        rules.RemoveAt(from);
        rules.Insert(to, rule);
        Edit(rules);
    }

    public bool Undo() => Step(_undo, _redo);

    public bool Redo() => Step(_redo, _undo);

    /// <summary>Back to the rules this was given. An edit like any other, so a revert pressed by mistake can be undone.</summary>
    public void Revert() => Edit(_given);

    /// <summary>What stops the draft from running, each at its block; empty when it can be applied.</summary>
    public IReadOnlyList<ProgramFault> Faults(ContentCatalog catalog) => ProgramCheck.Faults(Type, Rules, catalog);

    /// <summary>The command that gives the draft to the vessel, or null when there is nothing to give.</summary>
    public Command? Apply() =>
        Id is not { } id ? new AddProgram(Type, Name, Rules) : Changed ? new ChangeProgram(id, Rules) : null;

    /// <summary>
    /// The vessel took <see cref="Apply"/>'s command: the draft is now of this program as it stands. The edits before
    /// it can still be undone, since a player most wants the way back just after trying a change.
    /// </summary>
    public void Applied(ProgramId id)
    {
        Id = id;
        _given = Rules;
    }

    private void Edit(IReadOnlyList<ProgramRule> rules)
    {
        if (SameRules(rules, Rules))
        {
            return;
        }

        _redo.Clear();
        Push(_undo);
        Rules = rules;
    }

    private bool Step(List<IReadOnlyList<ProgramRule>> from, List<IReadOnlyList<ProgramRule>> to)
    {
        if (from.Count == 0)
        {
            return false;
        }

        Push(to);
        Rules = from[^1];
        from.RemoveAt(from.Count - 1);
        return true;
    }

    private void Push(List<IReadOnlyList<ProgramRule>> list)
    {
        list.Add(Rules);
        if (list.Count > MostUndos)
        {
            list.RemoveAt(0);
        }
    }

    /// <summary>
    /// Whether two programs' rules are the same. Not the records' own equality, which compares the lists in them by
    /// reference: a draft edited and edited back would then read as changed.
    /// </summary>
    private static bool SameRules(IReadOnlyList<ProgramRule> one, IReadOnlyList<ProgramRule> other) =>
        one.Select(r => r.Name).SequenceEqual(other.Select(r => r.Name)) && SameSteps(one, other);

    /// <summary>Whether two programs do the same, whatever their rules are called: a renamed rule is a change to apply, and flies as it did.</summary>
    public static bool SameSteps(IReadOnlyList<ProgramRule> one, IReadOnlyList<ProgramRule> other) =>
        ReferenceEquals(one, other) || ProgramPath.All(one).Select(Own).SequenceEqual(ProgramPath.All(other).Select(Own));

    /// <summary>A step without what stands under it, which <see cref="ProgramPath.All"/> lists by its own path.</summary>
    private static (string Path, object Step, bool Else) Own((string Path, RuleStep Step) at) =>
        at.Step switch
        {
            Branch { If: AnyMatches any } asks => (at.Path, any.Kind, asks.Else is not null),
            Branch branch => (at.Path, branch.If, branch.Else is not null),
            SetTarget target => (at.Path, target.Kind, false),
            _ => (at.Path, at.Step, false),
        };

    private bool Takes(RuleStep step) =>
        ProgramPath.All(new[] { new ProgramRule(string.Empty, new[] { step }) }).All(s => s.Step is Branch branch
            ? ProgramCheck.Fits(branch.If, Type)
            : ProgramCheck.Takes(Type, s.Step));

    /// <summary>
    /// A stage stands in a target's stages or an <c>if any</c>'s and nowhere else, and nothing else stands there. An <c>if any</c> takes no sort: it asks whether there is
    /// one, and which comes first is nothing to it.
    /// </summary>
    private bool StandsIn(string listPath, RuleStep step) =>
        ProgramPath.IsStages(listPath) == step is TargetStage
        && (step is not SortBy || ProgramPath.Step(Rules, ProgramPath.OwnerOf(listPath)) is SetTarget);

    /// <summary>
    /// Whether a list as a drop would leave it is one the check takes: nothing in it after an exit (named rules spec,
    /// Decision 4), and of a target's stages no where below a sort and at most six.
    /// </summary>
    private static bool Lands(RuleStep step, IReadOnlyList<RuleStep> after) =>
        !Enumerable.Range(0, after.Count).Any(i =>
            ProgramCheck.AfterExit(after, i) || (step is TargetStage && ProgramCheck.BelowSort(after, i)))
        && (step is not TargetStage || after.Count <= ProgramCheck.MostStages);

    private bool HasPlace(string bodyPath, int index) =>
        ProgramPath.Steps(Rules, bodyPath) is { } steps && index >= 0 && index <= steps.Count;

    private static Branch BranchAt(IReadOnlyList<ProgramRule> rules, string path) =>
        ProgramPath.Step(rules, path) as Branch ?? throw new ArgumentException($"There is no if at '{path}'.", nameof(path));

    /// <summary>The last <c>else if</c> of the choices an <c>if</c> opens, or the <c>if</c> itself.</summary>
    private string LastChoice(string path)
    {
        while (BranchAt(Rules, path).ElseIf is not null)
        {
            path = ProgramPath.At(ProgramPath.List(path, ProgramPath.Else), 0);
        }

        return path;
    }

    /// <summary>Whether the step is written <c>else if</c>: an <c>if</c> that is all its <c>else</c> holds.</summary>
    private static bool IsElseIf(IReadOnlyList<ProgramRule> rules, string path) =>
        ProgramPath.Split(path) is { } at && ProgramPath.IsElse(at.List) && BranchAt(rules, ProgramPath.OwnerOf(at.List)).ElseIf is not null;

    /// <summary>The <c>if</c> whose <c>then</c> or <c>else</c> a step stands in.</summary>
    private static string Owner(string path) => ProgramPath.OwnerOf(ProgramPath.Split(path)!.Value.List);

    private static IReadOnlyList<ProgramRule> WithElse(IReadOnlyList<ProgramRule> rules, string branchPath, IReadOnlyList<RuleStep>? steps) =>
        ProgramPath.WithStep(rules, branchPath, BranchAt(rules, branchPath) with { Else = steps });

    private static IReadOnlyList<ProgramRule> Without(IReadOnlyList<ProgramRule> rules, string path)
    {
        var at = ProgramPath.Split(path)!.Value;
        return ProgramPath.WithBody(rules, at.List, ProgramPath.Steps(rules, at.List)!.Where((_, i) => i != at.Index).ToList());
    }

    private static IReadOnlyList<RuleStep> Inserted(IReadOnlyList<RuleStep> steps, int index, RuleStep step)
    {
        var list = steps.ToList();
        list.Insert(index, step);
        return list;
    }
}
