using System;
using System.Collections.Generic;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A small button for each of a few choices, with a caption before them if they need one, wrapping where they do not fit: the frames a new bot can be
/// built on, and what the column beside a program's rules shows. Filled in place, as <see cref="RosterList"/> is and for its reason.
/// </summary>
public sealed partial class ChoiceButtons : HBoxContainer
{
    private readonly string? _caption;
    private readonly bool _marks;
    private HFlowContainer _buttons = null!;

    /// <param name="caption">Null where the choices say by themselves what is chosen.</param>
    /// <param name="marks">Whether one of the choices is the one there now, and is drawn pressed.</param>
    public ChoiceButtons(string? caption, bool marks)
    {
        _caption = caption;
        _marks = marks;
    }

    /// <summary>Raised with the index of the choice pressed.</summary>
    public required Action<int> Chosen { get; init; }

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        if (_caption is not null)
        {
            var caption = ShellTheme.Text(_caption, ShellTheme.Caption);
            caption.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            AddChild(caption);
        }

        _buttons = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _buttons.AddThemeConstantOverride("h_separation", ShellPalette.SpaceSm);
        _buttons.AddThemeConstantOverride("v_separation", ShellPalette.SpaceSm);
        AddChild(_buttons);
    }

    public void Refresh(IReadOnlyList<(string Text, bool Marked)> choices)
    {
        ShellTheme.Rows(_buttons, choices.Count, () =>
        {
            var button = new Button { ToggleMode = _marks };
            ShellTheme.ApplyGlass(button);
            Ladder.OnPress(button, () => Chosen(button.GetIndex()));
            return button;
        });
        for (var i = 0; i < choices.Count; i++)
        {
            var button = _buttons.GetChild<Button>(i);
            button.Text = choices[i].Text;
            if (_marks)
            {
                // A press on the marked one lifts it, and nothing changes that would draw it again but this.
                button.SetPressedNoSignal(choices[i].Marked);
            }
        }
    }
}
