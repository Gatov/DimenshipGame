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
    /// <summary>The words of the command under the rules and of the large one on an empty canvas.</summary>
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
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        AddChild(column);

        column.AddChild(Header());
        column.AddChild(Runners());
        _note = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, ThemeTypeVariation = ShellTheme.Prose };
        _note.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        column.AddChild(_note);
        column.AddChild(ShellTheme.Divider());

        _canvas = new FacilityCanvas(_screen) { Edited = () => Pressed(), Typing = () => _apply.Disabled = _faulty };
        column.AddChild(_canvas);

        _rules = Line();
        column.AddChild(_rules);
        column.AddChild(Footer());

        _palette = new FacilityPalette();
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
            _palette.Refresh(type, snapshot, _screen.Catalog);
            AddRules();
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
        _note.Text = refused is not null ? Labels.Refusal(refused)
            : _screen.BuiltIn ? "Built in. The first change you make goes into a copy of your own."
            : _screen.Purpose is not null && _screen.TargetRunsShown ? "New bots start on this one, and every one at home keeps it. A trip under way flies the program it launched with."
            : runBy.Count > 1 ? $"A change here is a change for each {(_screen.Purpose is null ? "facility that runs it" : "bot that keeps it")}."
            : string.Empty;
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
    }

    /// <summary>Moves the mark to the line the target's job came from now. The only thing a plain tick changes here.</summary>
    public void MarkJob() => _canvas.MarkJob(_screen.JobStep);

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
        _rename.TextSubmitted += text =>
        {
            EndRename();
            Press(() => _screen.Rename(text));
        };
        _rename.FocusExited += EndRename;
        _rename.GuiInput += @event =>
        {
            if (@event is InputEventKey { Pressed: true, Keycode: Key.Escape })
            {
                _rename.AcceptEvent();
                EndRename();
            }
        };
        row.AddChild(_rename);

        _builtIn = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _builtIn.AddThemeStyleboxOverride("panel", ShellTheme.Chip(active: false));
        _builtIn.AddChild(ShellTheme.Text("BUILT-IN", ShellTheme.Micro));
        row.AddChild(_builtIn);

        _renameButton = Command("RENAME", () =>
        {
            _rename.Text = _name.Text;
            _name.Visible = false;
            _rename.Visible = true;
            _rename.GrabFocus();
            _rename.SelectAll();
        });
        row.AddChild(_renameButton);
        _cloneButton = Command("CLONE", () => Press(() => _screen.Clone()));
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
        _runBy = new Label
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            ThemeTypeVariation = ShellTheme.Micro,
        };
        row.AddChild(_runBy);
        _run = Command(string.Empty, () => Press(() => _screen.Run()));
        row.AddChild(_run);

        // Under the button, whom it does not reach: a bot takes a program only in the hangar.
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        column.AddChild(row);
        _away = ShellTheme.Text(string.Empty, ShellTheme.Micro);
        _away.HorizontalAlignment = HorizontalAlignment.Right;
        _away.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        column.AddChild(_away);
        return column;
    }

    private Control Footer()
    {
        var row = Line();
        _reason = new Label
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            VerticalAlignment = VerticalAlignment.Center,
            ThemeTypeVariation = ShellTheme.Micro,
        };
        row.AddChild(_reason);
        _revert = Command("REVERT", () => Press(() => _screen.Edit(e => e.Revert())), ShellTheme.ApplySecondary);
        row.AddChild(_revert);
        _apply = Command("APPLY", () => Press(() => _screen.Apply()), ShellTheme.ApplyPrimary);
        row.AddChild(_apply);
        return row;
    }

    private void AddRules()
    {
        ShellTheme.Clear(_rules);

        _rules.AddChild(Command(AddRuleText, () => Press(() => _screen.Edit(e => e.AddRule()))));
    }

    private void EndRename()
    {
        _rename.Visible = false;
        _name.Visible = true;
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

    /// <param name="look">The look of a command; null for the small controls, which wear the glass.</param>
    private static Button Command(string text, Action pressed, Action<Button>? look = null)
    {
        var button = new Button { Text = text };
        button.AddThemeColorOverride("font_disabled_color", ShellPalette.TextFaint);
        (look ?? ShellTheme.ApplyGlass)(button);
        Ladder.OnPress(button, pressed);
        return button;
    }
}
