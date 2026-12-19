using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.ShellModel.Programs;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One editable value in a block, with the words either side of it. Every slot is a dropdown or a
/// bounded number field and there is no free text anywhere in the editor, which is what makes a
/// syntactically invalid program impossible to construct — the player cannot type a target that
/// does not exist or a comparison the language has no member for.
/// <para>
/// Built as a function rather than a node subclass: a slot has no state of its own, and a class per
/// slot kind would be several classes that each hold one control.
/// </para>
/// </summary>
public static class SlotControl
{
    /// <summary>Wide enough that a six-figure quantity does not clip its own spinner.</summary>
    private const int NumberWidth = 96;

    /// <summary>
    /// A slot and its surrounding words. <paramref name="onChanged"/> fires after the value has
    /// been written, so the caller can rebuild and record an undo entry from the new state.
    /// </summary>
    public static Control Build(SlotSpec spec, SlotValue value, Action onChanged) => Build(
        spec.Lead, spec.Trail,
        spec.Kind == SlotKind.Number
            ? Number(spec.Min, spec.Max, value.Number, null, amount =>
            {
                value.Number = amount;
                onChanged();
            })
            : Choice(ProgramVocabulary.OptionsFor(spec.Kind).Select(o => (o.Id, o.Label)).ToList(), value.Id, id =>
            {
                value.Id = id;
                onChanged();
            }));

    /// <summary>
    /// A control of a facility's block. It holds nothing: what is picked goes to <paramref name="changed"/>, as the id
    /// for a list or the number for a number, and the rules answer what the control then shows.
    /// <paramref name="typing"/> says a number is being typed and not yet given.
    /// </summary>
    public static Control Build(BlockSlot slot, Action<string?, long> changed, Action typing) => Build(
        slot.Lead, slot.Trail,
        slot.Options.Count == 0
            ? Number(slot.Min, slot.Max, slot.Number, slot.Unit, amount => changed(null, amount), typing)
            : Choice(slot.Options.Select(o => (o.Id, o.Label)).ToList(), slot.Value, id => changed(id, 0)));

    private static Control Build(string lead, string trail, Control control)
    {
        // Transparent to the mouse, so a press on the words between two slots falls through to the
        // block and starts a drag. Only the slot's own control takes a press.
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);

        if (lead.Length > 0)
        {
            row.AddChild(Word(lead));
        }

        row.AddChild(control);

        if (trail.Length > 0)
        {
            row.AddChild(Word(trail));
        }

        return row;
    }

    /// <summary>
    /// Connective text between slots. Dim and not uppercased: it is neither a label nor a value but
    /// the sentence the block reads as, and shouting it would make the block harder to scan, not
    /// easier.
    /// </summary>
    private static Label Word(string text)
    {
        var label = new Label
        {
            Text = text,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            ThemeTypeVariation = ShellTheme.Caption,
        };
        return label;
    }

    private static Control Choice(IReadOnlyList<(string Id, string Label)> options, string stored, Action<string> picked)
    {
        var button = new OptionButton { FocusMode = Control.FocusModeEnum.All };
        Populate(button, options, stored);
        button.ItemSelected += index =>
        {
            if (index >= 0 && index < options.Count)
            {
                picked(options[(int)index].Id);
            }
        };

        return button;
    }

    /// <summary>
    /// Fills the dropdown and selects the stored value. A stored id no longer offered is
    /// added as a disabled entry and selected, rather than quietly snapping to the first option:
    /// a program naming something that has gone is precisely the thing the player has to see.
    /// </summary>
    private static void Populate(OptionButton button, IReadOnlyList<(string Id, string Label)> options, string stored)
    {
        var selected = -1;
        for (var i = 0; i < options.Count; i++)
        {
            button.AddItem(options[i].Label, i);
            if (options[i].Id == stored)
            {
                selected = i;
            }
        }

        if (selected >= 0)
        {
            button.Selected = selected;
            return;
        }

        button.AddItem($"[{stored}]", options.Count);
        button.SetItemDisabled(button.ItemCount - 1, true);
        button.Selected = button.ItemCount - 1;
    }

    /// <summary>
    /// A bounded number. The field clamps at the slot's own bounds, so a value outside the range
    /// its author validated cannot be produced from the editor at all.
    /// </summary>
    private static Control Number(long min, long max, long value, string? unit, Action<long> changed, Action? typing = null)
    {
        var box = new NumberBox
        {
            MinValue = min,
            MaxValue = max,
            Step = 1,
            Value = Math.Clamp(value, min, max),
            Suffix = unit ?? string.Empty,
            CustomMinimumSize = new Vector2(NumberWidth, 0),
            FocusMode = Control.FocusModeEnum.All,

            // Committed on focus loss as well as on Enter. A number the player typed and then
            // clicked away from has been decided; discarding it would be the editor disagreeing.
            UpdateOnTextChanged = false,
        };

        var shown = value;
        box.ValueChanged += amount =>
        {
            var clamped = (long)Math.Clamp(amount, min, max);
            if (clamped == shown)
            {
                return;
            }

            shown = clamped;
            changed(clamped);
        };
        if (typing is not null)
        {
            box.GetLineEdit().TextChanged += _ => typing();
        }

        return box;
    }
}
