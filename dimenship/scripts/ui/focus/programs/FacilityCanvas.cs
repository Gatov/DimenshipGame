using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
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
    private readonly Dictionary<string, IReadOnlyList<Control>> _slots = new();

    /// <summary>What a row shows only while one of these paths is selected: the way to take it out, and to add choices.</summary>
    private readonly List<(Control Control, HashSet<string> Paths)> _tools = new();

    private VBoxContainer _ladder = null!;
    private WorldSnapshot? _snapshot;
    private IReadOnlyList<ProgramRule>? _drawn;
    private string? _selected;

    /// <summary>The draft <see cref="_selected"/> is a place in.</summary>
    private ProgramEditor? _of;

    public FacilityCanvas(ProgramScreen screen) => _screen = screen;

    /// <summary>The draft was changed, or a press was refused.</summary>
    public required Action Edited { get; init; }

    /// <summary>A number is being typed and not given yet.</summary>
    public required Action Typing { get; init; }

    /// <summary>
    /// Why the last rename of a rule was refused, in <see cref="ProgramCheck.RuleNameFault"/>'s words, until the next
    /// change: the name is not taken, so nothing on the canvas is wrong, and the editor's reason line is where it is said.
    /// </summary>
    public string? Said { get; private set; }

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;

        // Down the whole canvas, so what stands on an empty one stands in the middle of it.
        _ladder = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };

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
        _slots.Clear();
        _tools.Clear();
        ShellTheme.Clear(_ladder);

        if (draft.Rules.Count == 0)
        {
            _ladder.AddChild(new EmptyPrompt("NO RULES: this program does nothing.", FacilityEditor.AddRuleText, () => Change(e => e.AddRule())));
        }

        for (var i = 0; i < draft.Rules.Count; i++)
        {
            EmitRule(draft.Rules[i], i);
        }

        Select(_selected is { } kept && _blocks.ContainsKey(kept) ? kept : null);
    }

    /// <summary>
    /// Marks what is wrong, and answers the first as a sentence with its line's number; null when nothing is. A list
    /// left empty is marked as unfinished (<see cref="ProgramFault.IsEmptyList"/>), and anything written wrong is
    /// answered before it, so the sentence beside APPLY is the one that needs fixing and not the rule still being filled.
    /// </summary>
    public string? ShowFaults(IReadOnlyList<ProgramFault> faults)
    {
        var at = new Dictionary<string, ProgramFault>();
        foreach (var fault in faults.OrderBy(f => f.IsEmptyList))
        {
            // An empty else is the branch's fault by its path, and the player looks for it at the ELSE.
            var otherwise = ProgramPath.List(fault.Step, ProgramPath.Else);
            at.TryAdd(fault.Field == ProgramPath.Else && _blocks.ContainsKey(otherwise) ? otherwise : fault.Step, fault);
        }

        foreach (var (path, block) in _blocks)
        {
            var fault = at.GetValueOrDefault(path);
            block.View.SetFault(fault?.Message, fault?.IsEmptyList ?? false);
        }

        if (faults.Count == 0)
        {
            return null;
        }

        var (first, shown) = at.First();
        return _blocks.TryGetValue(first, out var found) ? $"LINE {found.Number}: {shown.Message}" : shown.Message;
    }

    /// <summary>
    /// Scrolls to the end, where a new rule goes: the command that adds one stands over the rules, so in a long program it would seem to do nothing.
    /// A frame later, since a rule just drawn has no height yet.
    /// </summary>
    public async void ShowLast()
    {
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        if (IsInstanceValid(this))
        {
            ScrollVertical = (int)GetVScrollBar().MaxValue;
        }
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

        Change(e => e.Remove(path));
        return true;
    }

    private void Change(Action<ProgramEditor> change)
    {
        Give(change);
        Edited();
    }

    /// <summary>
    /// Lays a box over a rule's heading holding its name (named rules spec, Decision 6). Enter or leaving the box renames
    /// the rule; a name the draft refuses keeps the old one and is said in the reason line, and Escape keeps it silently.
    /// </summary>
    private void BeginRename(BlockView header, int index, string name)
    {
        var box = new LineEdit
        {
            Text = name,
            MaxLength = ProgramCheck.LongestRuleName,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        box.AddThemeStyleboxOverride("normal", ShellTheme.Block(ShellPalette.BgPanel, highlighted: true));
        box.AddThemeStyleboxOverride("focus", ShellTheme.Block(ShellPalette.BgPanel, highlighted: true));
        var done = false;
        void End(bool give)
        {
            if (done)
            {
                return;
            }

            done = true;
            var text = box.Text;
            box.QueueFree();
            if (!give || text.Trim() == name)
            {
                return;
            }

            // One check, the draft's: a refused name changes nothing and its words go to the reason line.
            string? refused = null;
            Give(e => refused = e.RenameRule(index, text));
            Said = refused;
            Edited();
        }

        box.TextSubmitted += _ => End(give: true);
        box.FocusExited += () => End(give: true);
        box.GuiInput += @event =>
        {
            if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
            {
                box.AcceptEvent();
                End(give: false);
            }
        };
        header.AddChild(box);
        box.GrabFocus();
        box.SelectAll();
    }

    /// <summary>One change to the draft. The first to a built-in program goes to a copy, where the selection still holds.</summary>
    private bool Give(Action<ProgramEditor> change)
    {
        Said = null;
        var changed = _screen.Edit(change);
        _of = _screen.Draft;
        return changed;
    }

    private void EmitRule(ProgramRule rule, int index)
    {
        var path = ProgramPath.Rule(index);
        var body = ProgramPath.List(path, ProgramPath.Body);
        BlockView header = null!;
        header = new BlockView(BlockKind.Control, rule.Name.ToUpperInvariant(), Array.Empty<Control>())
        {
            Means = ProgramWords.Rule,
            Drops = (data, _) => Into(data, body, 0, DropHint.After),

            // The first press selects the rule, for its MOVE UP and REMOVE RULE; a press on it selected renames it.
            OnSelected = () =>
            {
                if (_selected == path)
                {
                    BeginRename(header, index, rule.Name);
                }
                else
                {
                    Select(path);
                }
            },
        };

        var tools = new List<Control>();
        if (index > 0)
        {
            tools.Add(Ladder.SmallButton("MOVE UP", () => Change(e => e.MoveRule(index, index - 1))));
        }

        tools.Add(Ladder.SmallButton("REMOVE RULE", () => Change(e => e.RemoveRule(index))));
        Add(path, header, Array.Empty<Color>(), tools);
        EmitBody(body, Array.Empty<Color>(), BlockKind.Control);
    }

    /// <summary>The steps of a list, drawn a step in under a rule of the colour of the block <paramref name="over"/> them.</summary>
    private void EmitBody(string list, IReadOnlyList<Color> outer, BlockKind over)
    {
        var guides = outer.Append(BlockView.Fill(over)).ToList();
        var steps = ProgramPath.Steps(_drawn!, list)!;
        for (var i = 0; i < steps.Count; i++)
        {
            if (steps[i] is Branch)
            {
                EmitBranch(list, i, guides);
            }
            else
            {
                EmitAction(steps[i], list, i, guides);
            }
        }

        var strip = new BlockDropStrip(data => Into(data, list, steps.Count, DropHint.Before)?.Land, empty: steps.Count == 0);
        _ladder.AddChild(Ladder.Row(strip, guides, null));
    }

    private void EmitAction(RuleStep step, string list, int index, IReadOnlyList<Color> guides)
    {
        var path = ProgramPath.At(list, index);
        var view = new BlockView(BlockKind.Action, ProgramBlocks.Keyword(step), Slots(path), words: Words(step))
        {
            Means = About(path),
            Drag = () => new BlockDragData { Path = path },
            Drops = (data, down) => down > 0.5f
                ? Into(data, list, index + 1, DropHint.After)
                : Into(data, list, index, DropHint.Before),
            OnSelected = () => Select(path),
        };
        Add(path, view, guides, new[] { Remove(path) });

        // A target's stages are its own list, drawn under it a step in: each drags, drops, selects and is removed as any
        // step is, and an empty list keeps its strip so the first WHERE or SORT BY has somewhere to land.
        if (step is SetTarget)
        {
            EmitBody(ProgramPath.List(path, ProgramPath.Stages), guides, BlockKind.Action);
        }
    }

    /// <summary>
    /// A whole <c>IF</c>, <c>ELSE IF</c>, <c>ELSE</c>. Only the leading <c>IF</c> can be picked up, and it carries the
    /// whole of it: an <c>ELSE IF</c> dragged out with the choices after it would move what the player did not grab.
    /// </summary>
    private void EmitBranch(string list, int index, IReadOnlyList<Color> guides)
    {
        var lead = ProgramPath.At(list, index);
        var chain = new HashSet<string>();
        var path = lead;
        Branch branch;
        string otherwise;
        do
        {
            var at = path;
            branch = (Branch)ProgramPath.Step(_drawn!, at)!;
            var leads = at == lead;
            var kind = leads ? BlockKind.Control : BlockKind.Branch;
            var then = ProgramPath.List(at, ProgramPath.Then);
            var header = new BlockView(kind, leads ? "IF" : "ELSE IF", Slots(at), words: Words(branch))
            {
                Means = About(at),
                Drag = leads ? () => new BlockDragData { Path = at } : null,
                Drops = (data, down) => data.Block?.Step is Branch { If: var question } && (!leads || down is > Edge and < 1 - Edge)
                    ? _screen.Draft!.CanAsk(at, question)
                        ? new BlockDrop(DropHint.Replace, () => Change(e => e.SetCondition(at, question)))
                        : null
                    : leads && down <= 0.5f
                        ? Into(data, list, index, DropHint.Before)
                        : Into(data, then, 0, DropHint.After),
                OnSelected = () => Select(at),
            };
            Add(at, header, guides, leads
                ? new[] { Remove(at) }
                : new[] { Ladder.SmallButton("MOVE UP", () => Change(e => e.MoveChoiceUp(at))), Remove(at) });
            chain.Add(at);

            // An if any's where lines stand a step further in than what it does, as the program's text prints them, so neither list reads as the other's.
            if (branch.If is AnyMatches)
            {
                EmitBody(ProgramPath.List(at, ProgramPath.Stages), guides.Append(BlockView.Fill(kind)).ToList(), BlockKind.Action);
            }

            EmitBody(then, guides, kind);
            otherwise = ProgramPath.List(at, ProgramPath.Else);
            path = ProgramPath.At(otherwise, 0);
        }
        while (branch.ElseIf is not null);

        var tools = new List<Control> { Ladder.SmallButton("+ ELSE IF", () => Change(e => e.AddElseIf(lead))) };
        if (branch.Else is null)
        {
            tools.Add(Ladder.SmallButton("+ ELSE", () => Change(e => e.AddElse(lead))));
        }
        else
        {
            var plain = new BlockView(BlockKind.Branch, "ELSE", Array.Empty<Control>())
            {
                Means = ProgramWords.Else,
                Drops = (data, _) => Into(data, otherwise, 0, DropHint.After),
                OnSelected = () => Select(otherwise),
            };
            Add(otherwise, plain, guides, new[] { Remove(otherwise) });
            chain.Add(otherwise);
            EmitBody(otherwise, guides, BlockKind.Branch);
        }

        // The whole row is what hides, or its gutter would hold an empty line open under every if.
        var row = Ladder.Row(Buttons(tools), guides, null);
        _tools.Add((row, chain));
        _ladder.AddChild(row);
    }

    /// <summary>
    /// A drag put into a list before <paramref name="index"/>, or null where the draft would not take it.
    /// </summary>
    private BlockDrop? Into(BlockDragData data, string list, int index, DropHint hint)
    {
        var draft = _screen.Draft!;
        if (data.Block is { } block)
        {
            return draft.CanInsert(list, index, block.Step) ? new BlockDrop(hint, () => Change(e => e.Insert(list, index, block.Step))) : null;
        }

        return data.Path is { } path && draft.CanMove(path, list, index)
            ? new BlockDrop(hint, () => Change(e => e.Move(path, list, index)))
            : null;
    }

    private IReadOnlyList<Control> Slots(string path) =>
        _slots[path] = Read(path).Select((slot, i) => SlotControl.Build(slot, ProgramWords.Picked(slot, _screen.Catalog), (value, number) => Pick(path, i, value, number), Typing)).ToList();

    private void Pick(string path, int slot, string? value, long number)
    {
        // Off the rules as they are now: earlier numbers on this block were given without drawing it again.
        var before = Words();
        // The kind of a target or an if any goes through SetKind, which drops the stages the new kind cannot answer in the same edit.
        var changed = Give(e =>
        {
            if (ProgramPath.Weighs(ProgramPath.Step(e.Rules, path)) is not null && value is not null)
            {
                e.SetKind(path, new TargetKindId(value), _screen.Catalog);
            }
            else
            {
                e.Replace(path, ProgramBlocks.With(
                    ProgramPath.Step(e.Rules, path)!, slot, value, number, _screen.Type!.Value, _snapshot!, _screen.Catalog, Within(e.Rules, path)));
            }
        });
        if (!changed)
        {
            _drawn = null;
        }
        else if (value is null && Words().SequenceEqual(before))
        {
            _drawn = _screen.Draft!.Rules;
            foreach (var (built, now) in _slots[path].Zip(Read(path)))
            {
                SlotControl.Rehint(built, now);
            }
        }

        Edited();

        // "1 full run" and "2 full runs" are drawn differently, and only then is a number worth drawing for.
        List<string> Words() =>
            Read(path).Select(s => $"{s.Lead}|{s.Trail}|{string.Join('|', s.Options.Select(o => o.Label))}").ToList();
    }

    /// <summary>The controls of the draft's step at a path; a stage's offer what the kind of the target above it has.</summary>
    private IReadOnlyList<BlockSlot> Read(string path)
    {
        var rules = _screen.Draft!.Rules;
        return ProgramBlocks.Slots(ProgramPath.Step(rules, path)!, _screen.Type!.Value, _snapshot!, _screen.Catalog, Within(rules, path));
    }

    private TargetKind? Within(IReadOnlyList<ProgramRule> rules, string path) => ProgramBlocks.Within(rules, path, _screen.Catalog);

    private string? Words(RuleStep step) =>
        ProgramBlocks.Plain(step, _screen.Catalog) is { Length: > 0 } words ? words : null;

    private string About(string path) =>
        ProgramWords.About(ProgramPath.Step(_screen.Draft!.Rules, path)!, _screen.Type!.Value, Read(path), _screen.Catalog);

    private Control Remove(string path) => Ladder.SmallButton("REMOVE", () => Change(e => e.Remove(path)));

    private static Control Buttons(IEnumerable<Control> buttons)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        foreach (var button in buttons)
        {
            row.AddChild(button);
        }

        return row;
    }

    /// <summary>Puts a block on the ladder under the next number, and beside it the buttons it shows while it is selected.</summary>
    private void Add(string path, BlockView view, IReadOnlyList<Color> guides, IEnumerable<Control> buttons)
    {
        var tools = Buttons(buttons);
        _tools.Add((tools, new HashSet<string> { path }));
        _blocks.Add(path, (view, _blocks.Count + 1));
        _ladder.AddChild(Ladder.Row(view, guides, _blocks.Count, tools));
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
}
