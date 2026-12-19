using System.Collections.Generic;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The Evidence Bot's program, edited as it was before facilities had programs of their own: rules with a priority,
/// and the blocks of a mission (facility programs spec, Decision 9).
/// <para>
/// <b>A preview.</b> The kernel does not know this program. The Evidence Bot's trip to the corridor is judged by it
/// (<c>CorridorWatch</c>), nothing else reads it, and closing the game forgets it. Bots get programs the kernel runs
/// in a later stage; do not build that on this model.
/// </para>
/// </summary>
public sealed partial class MissionEditor : HSplitContainer
{
    /// <summary>
    /// Bounded, and for this mount only: the list is parked on the shell, and the way back through its edits is not.
    /// </summary>
    private const int UndoLimit = 64;

    private readonly List<ProgramDraft> _programs;
    private readonly List<ProgramDraft> _undo = new();
    private readonly List<ProgramDraft> _redo = new();

    private RuleCanvas _canvas = null!;
    private Label _name = null!;
    private Label _version = null!;

    /// <summary>The draft as it stood before the edit in progress. What an undo entry is made of.</summary>
    private ProgramDraft? _baseline;

    /// <param name="programs">The shell's own list, changed in place: the view is freed on every change of view.</param>
    public MissionEditor(List<ProgramDraft> programs)
    {
        _programs = programs;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
    }

    private ProgramDraft Current => _programs[0];

    public override void _Ready()
    {
        AddChild(Editor());
        AddChild(new BlockPalette());
        _baseline = Current.Clone();
        _canvas.SetProgram(Current);
        RefreshHeader();
    }

    public bool DeleteSelection()
    {
        if (!_canvas.DeleteSelection())
        {
            return false;
        }

        RecordEdit();
        return true;
    }

    public void Undo() => Step(_undo, _redo);

    public void Redo() => Step(_redo, _undo);

    private Control Editor()
    {
        var column = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);

        column.AddChild(Header());
        column.AddChild(Tabs());
        column.AddChild(ShellTheme.Divider());

        _canvas = new RuleCanvas { Edited = RecordEdit };
        column.AddChild(_canvas);

        return column;
    }

    private Control Header()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);

        var caption = ShellTheme.Text("PROGRAM:", ShellTheme.Caption);
        row.AddChild(caption);

        _name = new Label
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            ThemeTypeVariation = ShellTheme.Heading,
        };
        row.AddChild(_name);

        var chip = new PanelContainer();
        chip.AddThemeStyleboxOverride("panel", ShellTheme.Chip(active: false));
        _version = new Label();
        _version.ThemeTypeVariation = ShellTheme.Micro;
        chip.AddChild(_version);
        row.AddChild(chip);

        var preview = new PanelContainer();
        preview.AddThemeStyleboxOverride("panel", ShellTheme.Chip(active: false));
        preview.AddChild(ShellTheme.Text("PREVIEW", ShellTheme.Micro));
        row.AddChild(preview);

        // Stated in words beside the control, not left as a greyed button the player has to guess
        // at. Activation is disabled because there is nothing to activate into — the runtime this
        // mock exists to justify has not been built.
        var reason = ShellTheme.Text("CONCEPT — NO RUNTIME TO ACTIVATE INTO", ShellTheme.Caption);
        row.AddChild(reason);

        var activate = new Button
        {
            Text = "ACTIVATE",
            Disabled = true,
            FocusMode = FocusModeEnum.None,
        };
        row.AddChild(activate);

        return row;
    }

    /// <summary>
    /// <c>RULES</c> and the five tabs whose subsystems do not exist, rendered disabled rather than
    /// hidden so their positions stay where they will be when those subsystems ship.
    /// </summary>
    private static Control Tabs()
    {
        var strip = new HBoxContainer();
        strip.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        strip.AddChild(Tab("RULES", active: true));

        foreach (var title in new[] { "PARAMETERS", "NOTES", "VARIABLES", "PERMISSIONS", "FUNCTIONS" })
        {
            strip.AddChild(Tab(title, active: false));
        }

        return strip;
    }

    private static Button Tab(string text, bool active)
    {
        var tab = new Button
        {
            Text = text,
            Disabled = !active,
            FocusMode = active ? FocusModeEnum.All : FocusModeEnum.None,
        };

        ShellTheme.ApplyGlass(tab);
        tab.AddThemeFontSizeOverride("font_size", ShellPalette.FontHeading);
        tab.AddThemeColorOverride("font_disabled_color", ShellPalette.TextFaint);

        if (active)
        {
            tab.AddThemeStyleboxOverride(
                "normal", ShellTheme.Block(ShellPalette.BgGlass, highlighted: true));
            tab.AddThemeColorOverride("font_color", ShellPalette.TextTitle);
        }

        return tab;
    }

    /// <summary>
    /// Records the state as it was before this edit, then redraws. The baseline is what makes an
    /// undo entry possible at all: the draft is mutated in place by whatever control changed it, so
    /// by the time this is called the only copy of the previous state is the one kept here.
    /// </summary>
    private void RecordEdit()
    {
        if (_baseline is not null)
        {
            _undo.Add(_baseline);

            if (_undo.Count > UndoLimit)
            {
                _undo.RemoveAt(0);
            }
        }

        _redo.Clear();
        _baseline = Current.Clone();

        _canvas.Rebuild();
        RefreshHeader();
    }

    /// <summary>
    /// Undo and redo are the same move in opposite directions: take the top of one stack, push what
    /// is on screen onto the other, and swap the draft the library holds.
    /// </summary>
    private void Step(List<ProgramDraft> from, List<ProgramDraft> to)
    {
        if (from.Count == 0)
        {
            return;
        }

        var restored = from[^1];
        from.RemoveAt(from.Count - 1);
        to.Add(Current.Clone());

        _programs[0] = restored;
        _baseline = restored.Clone();

        _canvas.SetProgram(restored);
        RefreshHeader();
    }

    private void RefreshHeader()
    {
        _name.Text = Current.Name;
        _version.Text = Current.Version;
    }
}
