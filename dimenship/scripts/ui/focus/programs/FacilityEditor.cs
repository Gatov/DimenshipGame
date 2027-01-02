using System;
using System.Linq;
using Dimenship.Core.Programs;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel;
using Dimenship.ShellModel.Programs;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One facility program: its name and who runs it, its rules, and the blocks to drop into them (facility programs
/// spec, Decisions 8 and 9). Every press is <see cref="ProgramScreen"/>'s, and this draws what came of it.
/// </summary>
public sealed partial class FacilityEditor : HSplitContainer
{
    /// <summary>The words of the command over the rules and of the one on an empty canvas.</summary>
    public const string AddRuleText = "+ ADD RULE";

    private readonly ProgramScreen _screen;
    private readonly SubjectGate<ProgramId> _delete = new();

    private Label _name = null!;
    private LineEdit _rename = null!;
    private PanelContainer _builtIn = null!;
    private Button _renameButton = null!;
    private Button _cloneButton = null!;
    private ConfirmRow _deleteRow = null!;
    private Label _runBy = null!;
    private Button _run = null!;
    private Label _away = null!;
    private Control _recordRow = null!;
    private Label _record = null!;
    private Label _note = null!;
    private FacilityCanvas _canvas = null!;
    private HBoxContainer _rules = null!;
    private Button _apply = null!;
    private Button _revert = null!;
    private Label _reason = null!;
    private FacilityPalette _palette = null!;

    private bool _faulty;

    public FacilityEditor(ProgramScreen screen)
    {
        _screen = screen;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
    }

    /// <summary>Something was pressed: the lists beside this are to be drawn again too.</summary>
    public required Action Pressed { get; init; }

    public override void _Ready()
    {
        var column = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        AddChild(column);

        column.AddChild(Header());
        column.AddChild(Runners());
        _note = ShellTheme.Wrapped(string.Empty, ShellTheme.Prose);
        _note.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        column.AddChild(_note);
        column.AddChild(ShellTheme.Divider());

        // Over the rules and not under them, where it was the last thing on the screen and looked at last.
        _rules = Line();
        _rules.AddChild(ShellTheme.Text("RULES", ShellTheme.Caption));
        _rules.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        _rules.AddChild(Ladder.Button(AddRuleText, AddRule, ShellTheme.ApplySecondary));
        column.AddChild(_rules);

        _canvas = new FacilityCanvas(_screen) { Edited = () => Pressed(), Typing = () => _apply.Disabled = _faulty };
        column.AddChild(_canvas);

        column.AddChild(Footer());

        _palette = new FacilityPalette(_screen);
        AddChild(_palette);
    }

    /// <summary>
    /// Draws the program on screen. <paramref name="afresh"/> when another kind of facility is picked, or what can be
    /// put in a block has changed: the blocks offered are then others, and the ones drawn offer other things.
    /// </summary>
    public void Refresh(WorldSnapshot snapshot, bool afresh)
    {
        if (_screen.Draft is not { } draft || _screen.Type is not { } type)
        {
            return;
        }

        if (afresh)
        {
            _palette.Refresh(snapshot);
        }

        var program = _screen.Shown is { } shown ? snapshot.Program(shown) : null;
        _name.Text = program?.Label ?? draft.Name;
        _builtIn.Visible = _screen.BuiltIn;
        _renameButton.Visible = !_screen.BuiltIn;
        _cloneButton.Visible = _screen.Shown is not null;

        var runBy = program is null ? Array.Empty<string>() : ProgramTargets.RunBy(snapshot, program.Id);
        _runBy.Text = _screen.Shown is null ? "NOBODY, NOT APPLIED YET" : runBy.Count == 0 ? "NOBODY" : string.Join(", ", runBy).ToUpperInvariant();
        var held = _screen.Held;
        _deleteRow.Visible = !_screen.BuiltIn;
        _delete.See(Subject);
        _deleteRow.Refresh(
            "DELETE",
            "CONFIRM DELETE",
            _delete.Armed,
            disabled: held,
            resting: CommandLook.Secondary,
            confirming: CommandLook.Destructive,
            tooltip: !held ? string.Empty
                : _screen.Purpose is null ? "A program somebody runs cannot be deleted." : "A program a bot keeps or starts on cannot be deleted.");

        _run.Visible = program is not null && !_screen.TargetRunsShown && (_screen.Target is not null || _screen.Purpose is not null);
        _run.Text = _screen.Target is { } target
            ? $"RUN ON {snapshot.LabelOf(target).ToUpperInvariant()}"
            : "GIVE TO ALL";
        var away = _screen.KeptAway;
        _away.Text = string.Join("\n", away);
        _away.Visible = away.Count > 0;

        var refused = _screen.Refused;
        var about = _screen.BuiltIn ? "Built in. The first change you make goes into a copy of your own."
            : _screen.Purpose is not null && _screen.TargetRunsShown ? "New bots start on this one, and every one at home keeps it. A trip under way flies the program it launched with."
            : runBy.Count > 1 ? $"A change here is a change for each {(_screen.Purpose is null ? "facility that runs it" : "bot that keeps it")}."
            : string.Empty;
        _note.Text = refused is not null ? Labels.Refusal(refused)
            : string.Join(" ", new[] { about, _screen.TacticsNote }.Where(words => words.Length > 0));
        _note.Visible = _note.Text.Length > 0;
        _note.AddThemeColorOverride("font_color", refused is null ? ShellPalette.TextDim : ShellPalette.StateFault);

        _canvas.Refresh(snapshot, afresh);

        // An empty canvas has the command in its middle (EmptyPrompt).
        _rules.Visible = draft.Rules.Count > 0;
        var faults = draft.Faults(_screen.Catalog);
        _faulty = faults.Count > 0;
        var faultShown = _canvas.ShowFaults(faults);
        _reason.Text = _canvas.Said ?? faultShown ?? (_screen.BuiltIn || !draft.Changed ? string.Empty : "NOT APPLIED");
        // A list left empty is unfinished and reads in the warning colour, as NOT APPLIED does; only what is written
        // wrong reads as a fault. APPLY waits for both.
        var wrong = faults.Any(f => !f.IsEmptyList);
        _reason.AddThemeColorOverride("font_color", wrong || _canvas.Said is not null ? ShellPalette.StateFault : ShellPalette.StateWarn);
        _apply.Disabled = _faulty || !draft.Changed;
        _revert.Disabled = !draft.Changed;
        MarkJob();
        MarkRecord();
    }

    /// <summary>Moves the mark to the line the target's job came from now.</summary>
    public void MarkJob() => _canvas.MarkJob(_screen.JobStep);

    /// <summary>
    /// Says how the program's fights came out. Apart from <see cref="Refresh"/>, as the job's mark is: a trip comes home while the player types a
    /// number, and drawing the editor again would take the box from under the hand.
    /// </summary>
    public void MarkRecord()
    {
        var text = string.Join("\n", _screen.RecordLines);
        _record.Text = text;
        _recordRow.Visible = text.Length > 0;
    }

    public bool DeleteSelection() => _canvas.DeleteSelection();

    public void Undo() => Press(() => _screen.Edit(e => e.Undo()));

    public void Redo() => Press(() => _screen.Edit(e => e.Redo()));

    /// <summary>What DELETE is armed for. A new program has no id, and only one is on screen, so any stand-in does.</summary>
    private ProgramId Subject => _screen.Shown ?? new ProgramId("new");

    private Control Header()
    {
        var row = Line();
        _name = new Label
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            ThemeTypeVariation = ShellTheme.Heading,
        };
        row.AddChild(_name);

        _rename = new LineEdit
        {
            Visible = false,
            MaxLength = ProgramCheck.LongestName,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        Ladder.WireRename(_rename, _name, text => Press(() => _screen.Rename(text)));
        row.AddChild(_rename);

        _builtIn = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _builtIn.AddThemeStyleboxOverride("panel", ShellTheme.Chip(active: false));
        _builtIn.AddChild(ShellTheme.Text("BUILT-IN", ShellTheme.Micro));
        row.AddChild(_builtIn);

        _renameButton = Ladder.Button("RENAME", () => Ladder.BeginRename(_rename, _name));
        row.AddChild(_renameButton);
        _cloneButton = Ladder.Button("CLONE", () => Press(() => _screen.Clone()));
        row.AddChild(_cloneButton);
        _deleteRow = new ConfirmRow(wide: false);
        _deleteRow.Pressed += () =>
        {
            // The row takes no focus, so it is let go here: a name being typed ends, as it does on any other
            // button of this screen, instead of staying open over the program shown next.
            GetViewport().GuiReleaseFocus();
            if (_delete.Press(Subject))
            {
                Press(() => _screen.Delete());
            }
            else
            {
                _deleteRow.SetArmed(true);
            }
        };
        _deleteRow.BackPressed += () => _delete.Disarm();
        row.AddChild(_deleteRow);
        return row;
    }

    private Control Runners()
    {
        var row = Line();
        row.AddChild(ShellTheme.Text("RUN BY", ShellTheme.Caption));
        _runBy = ShellTheme.Wrapped(string.Empty, ShellTheme.Micro);
        _runBy.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(_runBy);
        _run = Ladder.Button(string.Empty, () => Press(() => _screen.Run()));
        row.AddChild(_run);

        // Under the button, whom it does not reach: a bot takes a program only in the hangar.
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        column.AddChild(row);
        _away = ShellTheme.Wrapped(string.Empty, ShellTheme.Micro);
        _away.HorizontalAlignment = HorizontalAlignment.Right;
        column.AddChild(_away);

        _recordRow = Line();
        _recordRow.AddChild(ShellTheme.Text("RECORD", ShellTheme.Caption));
        _record = ShellTheme.Wrapped(string.Empty, ShellTheme.Micro);
        _record.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _recordRow.AddChild(_record);
        _recordRow.Visible = false;
        column.AddChild(_recordRow);
        return column;
    }

    private Control Footer()
    {
        var row = Line();
        _reason = ShellTheme.Wrapped(string.Empty, ShellTheme.Micro);
        _reason.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _reason.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(_reason);
        _revert = Ladder.Button("REVERT", () => Press(() => _screen.Edit(e => e.Revert())), ShellTheme.ApplySecondary);
        row.AddChild(_revert);
        _apply = Ladder.Button("APPLY", () => Press(() => _screen.Apply()), ShellTheme.ApplyPrimary);
        row.AddChild(_apply);
        return row;
    }

    private void AddRule()
    {
        Press(() => _screen.Edit(e => e.AddRule()));
        _canvas.ShowLast();
    }

    private void Press(Action press)
    {
        press();
        Pressed();
    }

    private static HBoxContainer Line()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        return row;
    }
}
