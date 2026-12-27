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
/// A suggested objective (<see cref="Objective.Suggested"/>; the miners' lesson has two) is worded
/// <c>Suggested · </c> and drawn faint, ticked or not, so a presenter reads at a glance which line
/// the beat waits for: the one in full strength. The mark is the same ○ and ✓ as any other's.
/// </para>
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
/// <para>
/// The tracker's shows a hint under each step the model says has one standing (<see cref="Beat.HintedObjectives"/>):
/// the step the player must do next, and an open suggested step before it. The briefing's does not: its HINT button
/// gives the beat's, and a hint already standing there would leave the button nothing to reveal.
/// </para>
/// </summary>
public sealed partial class ObjectiveChecklist : VBoxContainer
{
    private const string Done = "✓";

    /// <summary>What a suggested objective's text begins with.</summary>
    private const string SuggestedPrefix = "Suggested · ";
    private const string Open = "○";

    private readonly List<Label> _marks = new();
    private readonly List<bool> _shown = new();

    /// <summary>Each objective's hint, hidden until the model says it stands; null for one with none.</summary>
    private readonly List<Label?> _hints = new();

    private readonly bool _showsHints;
    private Beat? _bound;

    /// <summary>The rows' size, or null for the theme's own: the tracker's corner rows are body size, a briefing's are larger.</summary>
    private readonly int? _fontSize;

    /// <param name="fontSize">
    /// The rows' font size, or null to keep the theme's. A briefing on the projector glass sets
    /// <see cref="ShellPalette.FontBriefing"/>, so its objectives sit beside a body at plate size
    /// without reading as its footnotes.
    /// </param>
    /// <param name="hints">Whether the hints that stand are shown, each under its step.</param>
    public ObjectiveChecklist(int? fontSize = null, bool hints = false)
    {
        _fontSize = fontSize;
        _showsHints = hints;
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

        _bound = beat;
        _marks.Clear();
        _shown.Clear();
        _hints.Clear();

        foreach (var objective in beat.Objectives)
        {
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            AddChild(row);

            var mark = ShellTheme.Text(Open, ShellTheme.Strong);
            mark.AddThemeColorOverride("font_color", ShellPalette.TextFaint);
            row.AddChild(mark);

            // Unstyled: the theme's own label, primary at body size, which is the plain caption
            // the rest of the console is made of.
            var text = new Label
            {
                Text = objective.Suggested ? $"{SuggestedPrefix}{objective.Text}" : objective.Text,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            if (objective.Suggested)
            {
                text.AddThemeColorOverride("font_color", ShellPalette.TextFaint);
            }

            // The hint shares the text's column, so it starts where the words it explains start and not under the mark.
            var words = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
            words.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
            row.AddChild(words);
            words.AddChild(text);

            Label? hint = null;
            if (_showsHints && objective.Hint is { } how)
            {
                hint = ShellTheme.Text(how, ShellTheme.Prose);
                hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
                hint.AddThemeColorOverride("font_color", ShellPalette.Projection);
                hint.Visible = false;
                words.AddChild(hint);
            }

            if (_fontSize is { } size)
            {
                mark.AddThemeFontSizeOverride("font_size", size);
                text.AddThemeFontSizeOverride("font_size", size);
            }

            _marks.Add(mark);
            _shown.Add(false);
            _hints.Add(hint);
        }

        ShowHint(_shown);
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

        ShowHint(ticks);
    }

    private void ShowHint(IReadOnlyList<bool> ticks)
    {
        var standing = _bound?.HintedObjectives(ticks) ?? System.Array.Empty<int>();
        for (var i = 0; i < _hints.Count; i++)
        {
            var stands = false;
            for (var k = 0; k < standing.Count && !stands; k++)
            {
                stands = standing[k] == i;
            }

            if (_hints[i] is { } hint && hint.Visible != stands)
            {
                hint.Visible = stands;
            }
        }
    }
}
