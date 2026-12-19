using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Programs;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A facility's program drawn as a ladder of blocks, every block at its <see cref="ProgramPath"/> (facility programs
/// spec, Decision 9). It holds no program: each control and each drop is one change given to
/// <see cref="ProgramScreen.Edit"/>, and what is drawn is the rules that come back.
/// <para>
/// It is drawn again only when the rules are others than the ones on screen. A number is the exception: its own box
/// already shows it, and drawing again would take the box from under the hand that is still pressing its arrow.
/// </para>
/// </summary>
public sealed partial class FacilityCanvas : ScrollContainer
{
    /// <summary>How near the top or the bottom of an <c>if</c> a question is dropped beside it and not in its place.</summary>
    private const float Edge = 0.25f;

    private readonly ProgramScreen _screen;
    private readonly Dictionary<string, (BlockView View, int Number)> _blocks = new();

    /// <summary>What a row shows only while one of these paths is selected: the way to take it out, and to add choices.</summary>
    private readonly List<(Control Control, HashSet<string> Paths)> _tools = new();

    private VBoxContainer _ladder = null!;
    private WorldSnapshot? _snapshot;
    private IReadOnlyList<ProgramRule>? _drawn;
    private string? _selected;

    /// <summary>The draft <see cref="_selected"/> is a place in.</summary>
    private ProgramEditor? _of;

    private int _number;

    public FacilityCanvas(ProgramScreen screen) => _screen = screen;

    /// <summary>The draft was changed, or a press was refused.</summary>
    public required Action Edited { get; init; }

    /// <summary>A number is being typed and not given yet.</summary>
    public required Action Typing { get; init; }

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        _ladder = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };

        // Zero, so a branch's vertical rule is continuous down its body.
        _ladder.AddThemeConstantOverride("separation", 0);
        AddChild(_ladder);
    }

    /// <summary>Draws the draft on screen if it is not drawn already, or whatever it is when <paramref name="afresh"/>.</summary>
    public void Refresh(WorldSnapshot snapshot, bool afresh)
    {
        _snapshot = snapshot;
        if (!ReferenceEquals(_screen.Draft, _of))
        {
            // A place in one program names something else in another, and DELETE would take out what nobody picked.
            _of = _screen.Draft;
            Select(null);
        }

        if (_screen.Draft is not { } draft || (!afresh && ReferenceEquals(draft.Rules, _drawn)))
        {
            return;
        }

        _drawn = draft.Rules;
        _blocks.Clear();
        _tools.Clear();
        _number = 1;
        foreach (var child in _ladder.GetChildren())
        {
            _ladder.RemoveChild(child);
            child.QueueFree();
        }

        if (draft.Rules.Count == 0)
        {
            _ladder.AddChild(ShellTheme.Text("NO RULES: this program does nothing.", ShellTheme.Note));
        }

        for (var i = 0; i < draft.Rules.Count; i++)
        {
            EmitRule(draft.Rules[i], i);
        }

        Select(_selected is { } kept && _blocks.ContainsKey(kept) ? kept : null);
    }

    /// <summary>Marks what is wrong, and answers the first as a sentence with its line's number; null when nothing is.</summary>
    public string? ShowFaults(IReadOnlyList<ProgramFault> faults)
    {
        var at = new Dictionary<string, string>();
        foreach (var fault in faults)
        {
            // An empty else is the branch's fault by its path, and the player looks for it at the ELSE.
            var otherwise = ProgramPath.List(fault.Step, ProgramPath.Else);
            at.TryAdd(fault.Field == ProgramPath.Else && _blocks.ContainsKey(otherwise) ? otherwise : fault.Step, fault.Message);
        }

        foreach (var (path, block) in _blocks)
        {
            block.View.SetFault(at.GetValueOrDefault(path));
        }

        if (faults.Count == 0)
        {
            return null;
        }

        var (first, message) = at.First();
        return _blocks.TryGetValue(first, out var found) ? $"LINE {found.Number}: {message}" : message;
    }

    /// <summary>Marks the line the facility's job came from, or none.</summary>
    public void MarkJob(string? step)
    {
        foreach (var (path, block) in _blocks)
        {
            block.View.SetMarked(path == step);
        }
    }

    /// <summary>Takes out the selected block with everything under it, or the selected rule. False with none selected.</summary>
    public bool DeleteSelection()
    {
        if (_selected is not { } path)
        {
            return false;
        }

        Change(e => TakeOut(e, path));
        return true;
    }

    private static void TakeOut(ProgramEditor editor, string path)
    {
        for (var i = 0; i < editor.Rules.Count; i++)
        {
            if (ProgramPath.Rule(i) == path)
            {
                editor.RemoveRule(i);
                return;
            }
        }

        editor.Remove(path);
    }

    private void Change(Action<ProgramEditor> change)
    {
        Give(change);
        Edited();
    }

    /// <summary>One change to the draft. The first to a built-in program goes to a copy, where the selection still holds.</summary>
    private bool Give(Action<ProgramEditor> change)
    {
        var changed = _screen.Edit(change);
        _of = _screen.Draft;
        return changed;
    }

    private void EmitRule(ProgramRule rule, int index)
    {
        var path = ProgramPath.Rule(index);
        var body = ProgramPath.List(path, ProgramPath.Body);
        var header = new BlockView(BlockKind.Control, $"RULE {index + 1}", Array.Empty<Control>(), words: RuleText.Word(rule.Kind))
        {
            Drops = (data, _) => Into(data, body, 0, rule.Kind, DropHint.After),
            OnSelected = () => Select(path),
        };

        var tools = new List<Control>();
        if (index > 0)
        {
            tools.Add(Ladder.SmallButton("MOVE UP", () => Change(e => e.MoveRule(index, index - 1))));
        }

        tools.Add(Ladder.SmallButton("REMOVE RULE", () => Change(e => e.RemoveRule(index))));
        Add(path, header, 0, null, Tools(new[] { path }, tools));
        EmitBody(body, rule.Kind, 1, new List<Guide> { new(0, ShellPalette.BlockControl) });
    }

    private void EmitBody(string list, RuleKind rule, int depth, List<Guide> guides)
    {
        var steps = ProgramPath.Steps(_drawn!, list)!;
        for (var i = 0; i < steps.Count; i++)
        {
            if (steps[i] is Branch)
            {
                EmitBranch(list, i, rule, depth, guides);
            }
            else
            {
                EmitAction(steps[i], list, i, rule, depth, guides);
            }
        }

        var strip = new BlockDropStrip(data => Into(data, list, steps.Count, rule, DropHint.Before)?.Land, empty: steps.Count == 0);
        _ladder.AddChild(Ladder.Row(strip, depth, guides, null));
    }

    private void EmitAction(RuleStep step, string list, int index, RuleKind rule, int depth, List<Guide> guides)
    {
        var path = ProgramPath.At(list, index);
        var view = new BlockView(BlockKind.Action, ProgramBlocks.Keyword(step), Slots(step, path), words: Words(step))
        {
            Drag = () => new BlockDragData { Path = path, Rule = rule },
            Drops = (data, down) => down > 0.5f
                ? Into(data, list, index + 1, rule, DropHint.After)
                : Into(data, list, index, rule, DropHint.Before),
            OnSelected = () => Select(path),
        };
        Add(path, view, depth, guides, Remove(path));
    }

    /// <summary>
    /// A whole <c>IF</c>, <c>ELSE IF</c>, <c>ELSE</c>. Only the leading <c>IF</c> can be picked up, and it carries the
    /// whole of it: an <c>ELSE IF</c> dragged out with the choices after it would move what the player did not grab.
    /// </summary>
    private void EmitBranch(string list, int index, RuleKind rule, int depth, List<Guide> guides)
    {
        var lead = ProgramPath.At(list, index);
        var chain = new HashSet<string>();
        var path = lead;
        while (true)
        {
            var at = path;
            var branch = (Branch)ProgramPath.Step(_drawn!, at)!;
            var leads = at == lead;
            var kind = leads ? BlockKind.Control : BlockKind.Branch;
            var then = ProgramPath.List(at, ProgramPath.Then);
            var header = new BlockView(kind, leads ? "IF" : "ELSE IF", Slots(branch, at), words: Words(branch))
            {
                Drag = leads ? () => new BlockDragData { Path = at, Rule = rule } : null,
                Drops = (data, down) => data.Block?.Condition is { } question && (!leads || down is > Edge and < 1 - Edge)
                    ? ProgramCheck.Fits(question, rule)
                        ? new BlockDrop(DropHint.Replace, () => Change(e => e.SetCondition(at, question)))
                        : null
                    : leads && down <= 0.5f
                        ? Into(data, list, index, rule, DropHint.Before)
                        : Into(data, then, 0, rule, DropHint.After),
                OnSelected = () => Select(at),
            };
            Add(at, header, depth, guides, leads ? Remove(at) : Tools(new[] { at }, new[]
            {
                Ladder.SmallButton("MOVE UP", () => Change(e => e.MoveChoiceUp(at))),
                Ladder.SmallButton("REMOVE", () => Change(e => e.Remove(at))),
            }));
            chain.Add(at);
            EmitBody(then, rule, depth + 1, Ladder.With(guides, depth, Colour(kind)));

            var otherwise = ProgramPath.List(at, ProgramPath.Else);
            if (branch.Else is [Branch])
            {
                path = ProgramPath.At(otherwise, 0);
                continue;
            }

            if (branch.Else is not null)
            {
                var plain = new BlockView(BlockKind.Branch, "ELSE", Array.Empty<Control>())
                {
                    Drops = (data, _) => Into(data, otherwise, 0, rule, DropHint.After),
                    OnSelected = () => Select(otherwise),
                };
                Add(otherwise, plain, depth, guides, Remove(otherwise));
                chain.Add(otherwise);
                EmitBody(otherwise, rule, depth + 1, Ladder.With(guides, depth, ShellPalette.BlockBranch));
            }

            var tools = new List<Control> { Ladder.SmallButton("+ ELSE IF", () => Change(e => e.AddElseIf(lead))) };
            if (branch.Else is null)
            {
                tools.Add(Ladder.SmallButton("+ ELSE", () => Change(e => e.AddElse(lead))));
            }

            // The whole row is what hides, or its gutter would hold an empty line open under every if.
            var buttons = Tools(chain, tools);
            buttons.Visible = true;
            var row = Ladder.Row(buttons, depth, guides, null);
            _tools[^1] = (row, chain);
            _ladder.AddChild(row);
            return;
        }
    }

    /// <summary>
    /// A drag put into a list before <paramref name="index"/>, or null where it cannot stand: a block of another kind
    /// of rule, or a step into itself.
    /// </summary>
    private BlockDrop? Into(BlockDragData data, string list, int index, RuleKind rule, DropHint hint)
    {
        if (data.Block is { } block)
        {
            var step = block.Step ?? new Branch(block.Condition!, Array.Empty<RuleStep>(), null);
            return block.Kind is { } kind && kind != rule ? null : new BlockDrop(hint, () => Change(e => e.Insert(list, index, step)));
        }

        return data.Path is { } path && data.Rule == rule && !list.StartsWith(path + ".", StringComparison.Ordinal)
            ? new BlockDrop(hint, () => Change(e => e.Move(path, list, index)))
            : null;
    }

    private IReadOnlyList<Control> Slots(RuleStep step, string path)
    {
        var slots = Read(step);
        return slots.Select((slot, i) => SlotControl.Build(
            slot,
            (value, number) => Pick(path, i, value, number),
            Typing)).ToList();
    }

    private void Pick(string path, int slot, string? value, long number)
    {
        // Off the rules as they are now: earlier numbers on this block were given without drawing it again.
        var before = Words();
        var changed = Give(e => e.Replace(path, ProgramBlocks.With(ProgramPath.Step(e.Rules, path)!, slot, value, number)));
        if (!changed)
        {
            _drawn = null;
        }
        else if (value is null && Words().SequenceEqual(before))
        {
            _drawn = _screen.Draft!.Rules;
        }

        Edited();

        // "for 1 batch" and "for 2 batches" are drawn differently, and only then is a number worth drawing for.
        List<(string, string)> Words() =>
            Read(ProgramPath.Step(_screen.Draft!.Rules, path)!).Select(s => (s.Lead, s.Trail)).ToList();
    }

    private IReadOnlyList<BlockSlot> Read(RuleStep step) => ProgramBlocks.Slots(step, _screen.Type!.Value, _snapshot!, ShellContent.Catalog);

    private static string? Words(RuleStep step) =>
        ProgramBlocks.Plain(step, ShellContent.Catalog) is { Length: > 0 } words ? words : null;

    private Control Remove(string path) =>
        Tools(new[] { path }, new[] { Ladder.SmallButton("REMOVE", () => Change(e => e.Remove(path))) });

    private Control Tools(IEnumerable<string> paths, IEnumerable<Control> buttons)
    {
        var row = new HBoxContainer { Visible = false };
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        foreach (var button in buttons)
        {
            row.AddChild(button);
        }

        _tools.Add((row, paths.ToHashSet()));
        return row;
    }

    private void Add(string path, BlockView view, int depth, List<Guide>? guides, Control tools)
    {
        _blocks.Add(path, (view, _number));
        _ladder.AddChild(Ladder.Row(view, depth, guides, _number++, tools));
    }

    private void Select(string? path)
    {
        _selected = path;
        foreach (var (at, block) in _blocks)
        {
            block.View.SetSelected(at == path);
        }

        foreach (var (control, paths) in _tools)
        {
            control.Visible = path is not null && paths.Contains(path);
        }
    }

    private static Color Colour(BlockKind kind) => kind == BlockKind.Control ? ShellPalette.BlockControl : ShellPalette.BlockBranch;
}
