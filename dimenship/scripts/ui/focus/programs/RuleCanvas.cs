using System;
using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The bot preview's rule ladder: every rule of the selected program, drawn as an indent ladder with a gutter
/// number per row, and rebuilt from the draft after every edit.
/// <para>
/// The tree is flattened into a flat list of rows, each carrying its own depth, rather than being
/// drawn as nested containers. A gutter that must stay at a constant x while its rows indent cannot
/// be a column of a nested layout, and the vertical rule marking a branch body is then one 2px rect
/// per row at a known x — which joins up across consecutive rows for free, provided the ladder's
/// row separation is zero and the rows carry their own breathing space in their padding.
/// </para>
/// <para>
/// The spec has this measured by <c>BlockLayout</c> in <c>Dimenship.Shell</c> and hit-tested by
/// <c>DropTarget</c>. That is the right answer for a custom-drawn canvas; this mock lets Godot's
/// containers do the arithmetic instead, and each block resolves its own drop.
/// </para>
/// </summary>
public sealed partial class RuleCanvas : ScrollContainer
{
    private VBoxContainer _ladder = null!;
    private ProgramDraft? _program;
    private StatementDraft? _selection;
    private List<StatementDraft>? _selectionOwner;
    private readonly List<(BlockView View, StatementDraft Statement)> _blocks = new();
    private int _number;

    /// <summary>Raised after the draft has been mutated, so the owner can record undo and rebuild.</summary>
    public Action? Edited { get; set; }

    /// <summary>The statement the player has selected, if any. Null when nothing is selected.</summary>
    public StatementDraft? Selection => _selection;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;

        _ladder = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };

        // Zero, so a branch's vertical rule is continuous down its body. The rows carry their own
        // separation in their block padding instead.
        _ladder.AddThemeConstantOverride("separation", 0);
        AddChild(_ladder);
    }

    /// <summary>
    /// Draws a different program. Named for what it does rather than <c>Show</c>, which is
    /// <see cref="CanvasItem"/>'s own and means something else entirely.
    /// </summary>
    public void SetProgram(ProgramDraft? program)
    {
        _program = program;
        _selection = null;
        _selectionOwner = null;
        Rebuild();
    }

    public void Rebuild()
    {
        foreach (var child in _ladder.GetChildren())
        {
            _ladder.RemoveChild(child);
            child.QueueFree();
        }

        if (_program is null)
        {
            _ladder.AddChild(Notice("NO PROGRAM SELECTED"));
            return;
        }

        _number = 1;
        _selectionOwner = null;
        _blocks.Clear();

        for (var i = 0; i < _program.Rules.Count; i++)
        {
            EmitRule(_program.Rules[i], i);
        }

        _ladder.AddChild(AddRuleFooter());
    }

    /// <summary>Removes the selected block and everything under it. Returns false when nothing is selected.</summary>
    public bool DeleteSelection()
    {
        if (_selection is null || _selectionOwner is null)
        {
            return false;
        }

        _selectionOwner.Remove(_selection);
        _selection = null;
        _selectionOwner = null;
        return true;
    }

    private void EmitRule(RuleDraft rule, int index)
    {
        // Written back through the slot values rather than bound: RuleDraft carries a plain int and
        // a plain long, and giving the model SlotValue-typed fields to suit one editor control
        // would be the view reaching into the model's shape.
        var priority = new SlotValue(rule.Priority);
        var cooldown = new SlotValue(rule.CooldownTicks);

        var header = new BlockView(
            BlockKind.Control,
            $"RULE {index + 1}",
            new[]
            {
                SlotControl.Build(new SlotSpec(SlotKind.Number, Lead: "priority", Max: 100), priority, Write),
                SlotControl.Build(new SlotSpec(SlotKind.Number, Lead: "cooldown", Trail: "ticks", Max: 100_000), cooldown, Write),
            });

        void Write()
        {
            rule.Priority = (int)priority.Number;
            rule.CooldownTicks = cooldown.Number;
            Edited?.Invoke();
        }

        _ladder.AddChild(Row(header, depth: 0, guides: null, numbered: true, trailing: RemoveRule(rule)));

        EmitRuleCondition(rule);

        var then = new BlockView(BlockKind.Control, "THEN", Array.Empty<Control>());
        _ladder.AddChild(Row(then, depth: 1, guides: null, numbered: false));

        EmitBody(rule.Then, depth: 2, guides: new List<Guide> { new(1, ShellPalette.BlockControl) });
    }

    /// <summary>
    /// A rule's gate. A null condition is an unconditional standing instruction — the spec's own
    /// wording — so it is drawn as exactly that and as a place to drop a condition, rather than as
    /// a missing block.
    /// </summary>
    private void EmitRuleCondition(RuleDraft rule)
    {
        var when = rule.When;

        Func<BlockDragData, float, BlockDrop?> gate = (payload, _) => payload.IsCondition
            ? new BlockDrop(DropHint.Replace, () =>
            {
                rule.When = payload.ToCondition();
                Edited?.Invoke();
            })
            : null;

        var block = when is null
            ? new BlockView(
                BlockKind.Condition, "EVERY TICK", Array.Empty<Control>(), note: "drop a condition here to gate this rule")
            {
                Drops = gate,
            }
            : new BlockView(
                BlockKind.Condition,
                ProgramVocabulary.Spec(when.Kind).Keyword,
                Slots(ProgramVocabulary.Spec(when.Kind), when.Slots),
                words: ProgramVocabulary.Spec(when.Kind).Words)
            {
                Drops = gate,
            };

        var trailing = when is null
            ? null
            : Ladder.SmallButton("CLEAR", () =>
            {
                rule.When = null;
                Edited?.Invoke();
            });

        _ladder.AddChild(Row(block, depth: 1, guides: null, numbered: true, trailing: trailing));
    }

    private void EmitBody(List<StatementDraft> body, int depth, List<Guide> guides)
    {
        foreach (var statement in body)
        {
            switch (statement)
            {
                case CommandDraft command:
                    EmitCommand(command, body, depth, guides);
                    break;

                case BranchDraft branch:
                    EmitBranch(branch, body, depth, guides);
                    break;
            }
        }

        var strip = new BlockDropStrip(
            payload => payload.IsStatement && !payload.WouldOrphan(body) ? () => Drop(payload, body, body.Count) : null,
            empty: body.Count == 0);
        _ladder.AddChild(Row(strip, depth, guides, numbered: false));
    }

    private void EmitCommand(
        CommandDraft command, List<StatementDraft> owner, int depth, List<Guide> guides)
    {
        var spec = ProgramVocabulary.Spec(command.Kind);

        var block = new BlockView(BlockKind.Action, spec.Keyword, Slots(spec, command.Slots), words: spec.Words)
        {
            Drag = () => new BlockDragData { Statement = command, Body = owner },
            Drops = (payload, down) => !payload.IsStatement || payload.WouldOrphan(owner) ? null
                : down > 0.5f
                    ? new BlockDrop(DropHint.After, () => Drop(payload, owner, owner.IndexOf(command) + 1))
                    : new BlockDrop(DropHint.Before, () => Drop(payload, owner, owner.IndexOf(command))),
            OnSelected = () => Select(command, owner),
        };

        Mark(block, command, owner);
        _ladder.AddChild(Row(block, depth, guides, numbered: true));
    }

    /// <summary>
    /// A whole <c>IF</c> / <c>ELSE IF</c> … / <c>ELSE</c> ladder. Only the leading <c>IF</c> is a
    /// drag source, and it carries the whole branch: dragging an <c>ELSE IF</c> and having the
    /// arms above it come too would be the canvas moving something the player did not grab.
    /// </summary>
    private void EmitBranch(
        BranchDraft branch, List<StatementDraft> owner, int depth, List<Guide> guides)
    {
        for (var i = 0; i < branch.Arms.Count; i++)
        {
            var arm = branch.Arms[i];
            var lead = i == 0;
            var spec = ProgramVocabulary.Spec(arm.When.Kind);
            var kind = lead ? BlockKind.Control : BlockKind.Branch;

            var header = new BlockView(kind, lead ? "IF" : "ELSE IF", Slots(spec, arm.When.Slots), words: spec.Words)
            {
                Drag = lead ? () => new BlockDragData { Statement = branch, Body = owner } : null,
                Drops = (payload, _) => payload.IsCondition
                    ? new BlockDrop(DropHint.Replace, () =>
                    {
                        arm.When = payload.ToCondition();
                        Edited?.Invoke();
                    })
                    : null,
                OnSelected = () => Select(lead ? branch : null, lead ? owner : null),
            };

            if (lead)
            {
                Mark(header, branch, owner);
            }

            _ladder.AddChild(Row(header, depth, guides, numbered: true, trailing: RemoveArm(branch, i)));
            EmitBody(arm.Then, depth + 1, Ladder.With(guides, depth, Colour(kind)));
        }

        var fallback = branch.Otherwise;
        if (fallback is not null)
        {
            var otherwise = new BlockView(
                BlockKind.Branch, "ELSE", Array.Empty<Control>(), note: "when no arm above matched")
            {
                OnSelected = () => Select(null, null),
            };

            _ladder.AddChild(Row(
                otherwise, depth, guides, numbered: true, trailing: Ladder.SmallButton("REMOVE", () =>
                {
                    branch.Otherwise = null;
                    Edited?.Invoke();
                })));

            EmitBody(fallback, depth + 1, Ladder.With(guides, depth, ShellPalette.BlockBranch));
        }

        _ladder.AddChild(Row(ArmFooter(branch), depth, guides, numbered: false));
    }

    private Control Row(Control content, int depth, List<Guide>? guides, bool numbered, Control? trailing = null) =>
        Ladder.Row(content, depth, guides, numbered ? _number++ : null, trailing);

    /// <summary>
    /// Moves or inserts a block. The removal happens before the insert and the index is corrected
    /// for it, so dragging a block downward inside its own list lands where the indicator was
    /// rather than one place short of it.
    /// </summary>
    private void Drop(BlockDragData payload, List<StatementDraft> target, int index)
    {
        var statement = payload.ToStatement();

        if (payload.Body is not null && payload.Statement is not null)
        {
            var from = payload.Body.IndexOf(payload.Statement);
            if (from >= 0)
            {
                payload.Body.RemoveAt(from);

                if (ReferenceEquals(payload.Body, target) && from < index)
                {
                    index--;
                }
            }
        }

        target.Insert(Math.Clamp(index, 0, target.Count), statement);
        _selection = statement;
        Edited?.Invoke();
    }

    private IReadOnlyList<Control> Slots(BlockSpec spec, IReadOnlyList<SlotValue> values) =>
        spec.Slots.Zip(values, (slot, value) => SlotControl.Build(slot, value, () => Edited?.Invoke())).ToList();

    private void Select(StatementDraft? statement, List<StatementDraft>? owner)
    {
        _selection = statement;
        _selectionOwner = owner;
        foreach (var (view, drawn) in _blocks)
        {
            view.SetSelected(ReferenceEquals(drawn, statement));
        }
    }

    private void Mark(BlockView block, StatementDraft statement, List<StatementDraft> owner)
    {
        _blocks.Add((block, statement));
        if (!ReferenceEquals(statement, _selection))
        {
            return;
        }

        _selectionOwner = owner;
        block.SetSelected(true);
    }

    private Control ArmFooter(BranchDraft branch)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);

        row.AddChild(Ladder.SmallButton("+ ELSE IF", () =>
        {
            branch.Arms.Add(new BranchArmDraft(
                ProgramVocabulary.NewCondition(ConditionKind.ContactDistance)));
            Edited?.Invoke();
        }));

        if (branch.Otherwise is null)
        {
            row.AddChild(Ladder.SmallButton("+ ELSE", () =>
            {
                branch.Otherwise = new List<StatementDraft>();
                Edited?.Invoke();
            }));
        }

        return row;
    }

    private Control AddRuleFooter()
    {
        var button = new Button
        {
            Text = "+ ADD NEW RULE",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        ShellTheme.ApplyGlass(button);
        Ladder.OnPress(button, () =>
        {
            _program?.Rules.Add(new RuleDraft());
            Edited?.Invoke();
        });

        return button;
    }

    private Control RemoveRule(RuleDraft rule) => Ladder.SmallButton("REMOVE RULE", () =>
    {
        _program?.Rules.Remove(rule);
        Edited?.Invoke();
    });

    /// <summary>
    /// The leading arm is never removable on its own: a branch without its <c>IF</c> is an
    /// <c>ELSE</c> with nothing to be the alternative to, which the language has no meaning for.
    /// Removing the whole branch is what selecting the <c>IF</c> and pressing Delete is for.
    /// </summary>
    private Control? RemoveArm(BranchDraft branch, int index) => index == 0
        ? null
        : Ladder.SmallButton("REMOVE", () =>
        {
            branch.Arms.RemoveAt(index);
            Edited?.Invoke();
        });

    private static Label Notice(string text)
    {
        var label = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        label.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        return label;
    }

    private static Color Colour(BlockKind kind) =>
        kind == BlockKind.Control ? ShellPalette.BlockControl : ShellPalette.BlockBranch;
}
