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
    /// A control of a facility's block. It holds nothing: what is picked goes to <paramref name="changed"/>, as the id
    /// for a list or the number for a number, and the rules answer what the control then shows.
    /// <paramref name="typing"/> says a number is being typed and not yet given.
    /// </summary>
    public static Control Build(BlockSlot slot, Action<string?, long> changed, Action typing)
    {
        // Transparent to the mouse, so a press on the words between two slots falls through to the
        // block and starts a drag. Only the slot's own control takes a press.
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);

        if (slot.Lead.Length > 0)
        {
            row.AddChild(Word(slot.Lead));
        }

        row.AddChild(slot.Options.Count == 0
            ? Number(slot.Min, slot.Max, slot.Number, slot.Unit, amount => changed(null, amount), typing)
            : Choice(slot.Options, slot.Value, id => changed(id, 0)));

        if (slot.Trail.Length > 0)
        {
            row.AddChild(Word(slot.Trail));
        }

        if (slot.Use == SlotUse.Unit)
        {
            // Last and there even when empty, so a number given without drawing the block again finds it (Rehint).
            row.AddChild(Word(slot.Hint));
        }

        return row;
    }

    /// <summary>
    /// Puts a control's hint in line with <paramref name="slot"/>. A block is not drawn again for each number, which would take
    /// the arrow from under the pointer, and a hint left alone would go on saying what the last number came to.
    /// </summary>
    public static void Rehint(Control built, BlockSlot slot)
    {
        if (slot.Use == SlotUse.Unit)
        {
            built.GetChild<Label>(-1).Text = slot.Hint;
        }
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

    /// <summary>
    /// A list with what is stored selected. It is always one of the options: <see cref="ProgramBlocks.Slots"/> puts in
    /// an item the program names even when nothing new may name it, since a program naming something that has gone is
    /// precisely the thing the player has to see.
    /// </summary>
    private static Control Choice(IReadOnlyList<SlotOption> options, string stored, Action<string> picked)
    {
        var button = new OptionButton { FocusMode = Control.FocusModeEnum.All };
        foreach (var option in options)
        {
            button.AddItem(option.Label);
        }

        button.Selected = options.TakeWhile(o => o.Id != stored).Count();
        button.ItemSelected += index => picked(options[(int)index].Id);
        return button;
    }

    /// <summary>
    /// A bounded number. The field clamps at the slot's own bounds, so a value outside the range
    /// its author validated cannot be produced from the editor at all.
    /// </summary>
    private static Control Number(long min, long max, long value, string? unit, Action<long> changed, Action typing)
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
        box.GetLineEdit().TextChanged += _ => typing();

        return box;
    }
}
