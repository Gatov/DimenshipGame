using System.Collections.Generic;
using Dimenship.ShellModel.Demo;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A beat's objectives, one row each, marked ✓ once the director has latched it and ○ until then.
/// The briefing panel and the corner tracker both show it, and it is one control rather than two
/// copies so the two cannot word or mark one objective differently while the player looks from
/// one to the other.
/// <para>
/// Rows are rebuilt only by <see cref="Bind"/>, when the beat changes, because that is the only
/// time their number can. <see cref="Refresh"/> rewrites marks in place, and only those that
/// changed: rebuilding per snapshot would allocate a row of nodes several times a second for a
/// list that changes a handful of times in the whole demo.
/// </para>
/// <para>
/// It takes no input, and every container in it says so. A container passes mouse events by
/// default, and in the tracker, which floats over the working shell, a passing row would swallow
/// the click meant for the card beneath it.
/// </para>
/// </summary>
public sealed partial class ObjectiveChecklist : VBoxContainer
{
    private const string Done = "✓";
    private const string Open = "○";

    private readonly List<Label> _marks = new();
    private readonly List<bool> _shown = new();

    public ObjectiveChecklist()
    {
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>Lays out one row per objective of <paramref name="beat"/>, every one open.</summary>
    public void Bind(Beat beat)
    {
        foreach (var child in GetChildren())
        {
            // Removed before freeing: QueueFree is deferred, and a row left in place would be laid
            // out for a frame beside the beat that replaced it.
            RemoveChild(child);
            child.QueueFree();
        }

        _marks.Clear();
        _shown.Clear();

        foreach (var objective in beat.Objectives)
        {
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            AddChild(row);

            var mark = ShellTheme.Text(Open, ShellTheme.Strong);
            mark.AddThemeColorOverride("font_color", ShellPalette.TextFaint);
            row.AddChild(mark);

            // Unstyled: the theme's own label, primary at body size, which is the plain caption
            // the rest of the console is made of.
            row.AddChild(new Label
            {
                Text = objective.Text,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            });

            _marks.Add(mark);
            _shown.Add(false);
        }
    }

    /// <summary>
    /// Marks each row from the director's latch. A tick is drawn in <see cref="ShellPalette.StateOk"/>
    /// and an open one in <see cref="ShellPalette.TextFaint"/>; the glyph says it as well, so the
    /// checklist never carries its state by colour alone.
    /// </summary>
    public void Refresh(IReadOnlyList<bool> ticks)
    {
        for (var i = 0; i < _marks.Count && i < ticks.Count; i++)
        {
            if (_shown[i] == ticks[i])
            {
                continue;
            }

            _shown[i] = ticks[i];
            _marks[i].Text = ticks[i] ? Done : Open;
            _marks[i].AddThemeColorOverride(
                "font_color", ticks[i] ? ShellPalette.StateOk : ShellPalette.TextFaint);
        }
    }
}
