using System;
using System.Collections.Generic;
using Dimenship.Core.Trips;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The twenty fights of a simulation over the picture of the one that plays (<c>2026-12-29-fighter-programs-worth-writing-design.md</c>, Decision 6): a small
/// numbered button each, in the colour of how it came out, and after them how all of them did beside the crew as flown.
/// <para>
/// It decides nothing: the outcome is the run's, every word <see cref="SimulationWords"/>', and which fight plays the model's
/// (<see cref="MissionMonitorModel.WatchFight"/>). The colour is never alone, since a button's tooltip says the outcome, what it cost, and how the crew as
/// flown did against the same swarm.
/// </para>
/// <para>
/// It is laid out by <see cref="MissionReplayView"/> and stands in no box of the replay's: a box would make its width a minimum the console could not be
/// dragged under. The sentence takes the width that is left and is cut there, whole in its tooltip.
/// </para>
/// </summary>
public sealed partial class SwarmStrip : HBoxContainer
{
    private const int ButtonWidth = 22;

    private readonly List<Button> _buttons = new();
    private readonly Label _totals;
    private SimulatedFights? _fights;

    /// <summary>The player asked for one of the twenty, by its place from 0.</summary>
    public event Action<int>? Picked;

    public SwarmStrip()
    {
        AddThemeConstantOverride("separation", ShellPalette.SpaceXs / 2);
        _totals = ShellTheme.Clipped("", ShellTheme.Tag);
        _totals.VerticalAlignment = VerticalAlignment.Center;
        _totals.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _totals.MouseFilter = MouseFilterEnum.Pass;
        AddChild(_totals);
    }

    /// <summary>Lists the fights <paramref name="trip"/> is one of, with its own marked. The buttons are kept while the twenty are the same, so the one just pressed keeps the focus.</summary>
    public void Show(SimulatedTrip trip)
    {
        if (trip.Fights is not { } fights)
        {
            return;
        }

        if (!ReferenceEquals(fights, _fights))
        {
            _fights = fights;
            foreach (var button in _buttons)
            {
                RemoveChild(button);
                button.QueueFree();
            }

            _buttons.Clear();
            foreach (var one in fights.Trips)
            {
                var button = new Button { Text = $"{one.Swarm + 1}", TooltipText = one.Compared, CustomMinimumSize = new Vector2(ButtonWidth, 0) };
                button.Pressed += () => Picked?.Invoke(one.Swarm);
                AddChild(button);
                _buttons.Add(button);
            }

            // After the buttons, with a gap of its own: the first word would otherwise read as one more number.
            MoveChild(_totals, _buttons.Count);
            _totals.Text = $"  {fights.Words}";
            _totals.TooltipText = fights.Words;
        }

        for (var swarm = 0; swarm < _buttons.Count; swarm++)
        {
            ShellTheme.ApplyNumber(_buttons[swarm], ColourOf(SimulationWords.Outcome(fights.Trips[swarm].Run)), chosen: swarm == trip.Swarm);
        }
    }

    /// <summary>The colour of how a fight came out (<see cref="SimulationWords.Outcome"/>), for one of the twenty and for a flown fight's report alike.</summary>
    public static Color ColourOf(string outcome) => outcome switch
    {
        SimulationWords.Won => ShellPalette.StateOk,
        SimulationWords.NotWon => ShellPalette.StateWarn,
        _ => ShellPalette.StateFaultLit,
    };
}
