using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Godot;

namespace Dimenship.Ui;

/// <summary>What the strip's ASSEMBLE slot shows. Hidden for a template the factory has no recipe for.</summary>
public enum AssembleState
{
    Hidden,
    Ready,

    /// <summary>The first press has been made: the button reads CONFIRM ASSEMBLE.</summary>
    Armed,

    /// <summary>An order for the item is under way: a reading, not a button.</summary>
    Assembling,

    /// <summary>
    /// The planner would refuse the order because the hangar has no room left for the bot (Ruling
    /// F-1): the button reads HANGAR FULL and is disabled, rather than arming a press the kernel
    /// would only refuse. Read off the draft, never re-derived here.
    /// </summary>
    HangarFull,
}

/// <summary>
/// The template's overview: POWER BUDGET, STATS, BUILD COST, ASSEMBLE and a DETAILS toggle, stacked in
/// Robotics' side panel (<see cref="LoadoutSidePanel"/>), which shows it while no socket is selected.
/// <para>
/// It was a strip under the stage, one row wide, and moved into the side zone so the stage has the
/// centre's whole height; the type keeps its name. The side zone is a fixed width
/// (<see cref="ShellRoot.InspectorWidth"/>), so the sections are stacked and nothing here asks for
/// width. The six stats are rows in <see cref="StatFormat.Columns"/>'s order, POWER included, each
/// name on the left and its total flush right, as the side panel's statistics and the cost column
/// read; a zero is an em dash there and here (<see cref="StatFormat.Reading"/>). The bill is a
/// <see cref="CostBox"/>, the same the statistics use.
/// </para>
/// <para>
/// It shows the template as it stands and nothing else. It once previewed a hovered candidate too;
/// the panel hides it whenever candidates are listed, and their effect on the bot reads in the
/// panel's statistics instead (ON THIS BOT), so the preview's label and arithmetic are gone.
/// </para>
/// <para>
/// Every state is said in words as well as colour: an over-budget template reads
/// <c>OVER BUDGET BY 120</c>, a template with no core reads <c>NO POWER SOURCE</c>, and a cost
/// the vessel cannot cover reads <c>SHORT</c>. For a recipe-bound bot that means what the order's
/// draft is short of (<see cref="RecipeSupply"/>), and an input the draft makes instead reads where it
/// comes from (<c>FROM HYDROGEN</c>) in the caption's colour, as the cost box does.
/// </para>
/// <para>
/// For a recipe-bound template it also carries ASSEMBLE, which is built once and only shown or
/// relabelled, like the stat rows. It holds no gate and sends no command: the view owns both, and
/// this reports a press. DETAILS opens the per-fitting attribution, unchanged, in a drawer over the
/// stage. The stat rows are built once and only relabelled, because rows rebuilt on every refresh sat
/// beside the ones queued for freeing for a frame, doubling the section.
/// </para>
/// </summary>
public sealed partial class LoadoutStrip : PanelContainer
{
    private readonly VesselStock _stock;

    private BudgetBar _bar = null!;
    private Label _reading = null!;
    private readonly List<Label> _stats = new();
    private CostBox _cost = null!;
    private Button _details = null!;
    private bool _detailsOpen;
    private VBoxContainer _assemble = null!;
    private Button _assembleButton = null!;
    private Label _assembling = null!;
    private Label _assembleRefusal = null!;
    private AssembleState _assembleState = AssembleState.Hidden;
    private string? _assembleRefusalText;
    private AssemblyProgress? _assemblingProgress;

    public LoadoutStrip(VesselStock stock)
    {
        _stock = stock;
    }

    public Action<bool>? DetailsToggled { get; set; }

    /// <summary>Raised on each press of ASSEMBLE; the view's gate decides which press confirms.</summary>
    public Action? AssemblePressed { get; set; }

    public override void _Ready()
    {
        AddThemeStyleboxOverride("panel", ShellTheme.Box());

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(column);

        var power = Section(column, "Power Budget");

        _bar = new BudgetBar();
        power.AddChild(_bar);

        _reading = Trimmed(ShellPalette.FontBody);
        power.AddChild(_reading);

        column.AddChild(ShellTheme.Divider());

        var stats = Section(column, "Stats");

        foreach (var (header, _) in StatFormat.Columns)
        {
            // The template's POWER total is what the budget leaves over (supply less draw), where a
            // fitting's POWER is its draw; SPARE says which, beside the bar that shows the budget.
            stats.AddChild(StatRow(header == "POWER" ? "SPARE POWER" : header, out var total));
            _stats.Add(total);
        }

        column.AddChild(ShellTheme.Divider());

        _cost = new CostBox(_stock);
        column.AddChild(_cost);

        var actions = new HBoxContainer();
        actions.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        column.AddChild(actions);

        _assemble = new VBoxContainer { Visible = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _assemble.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        actions.AddChild(_assemble);

        _assembleButton = new Button { Text = "ASSEMBLE", FocusMode = FocusModeEnum.None };
        ShellTheme.ApplyGlass(_assembleButton);
        _assembleButton.Pressed += () => AssemblePressed?.Invoke();
        _assemble.AddChild(_assembleButton);

        // A reading, in the fixed-width face, with its size and colour as overrides: a label
        // carries one variation, and the palette names the colour.
        _assembling = ShellTheme.Text("ASSEMBLING", ShellTheme.Value);
        _assembling.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        _assembling.AddThemeColorOverride("font_color", ShellPalette.TextPrimary);
        _assembling.Visible = false;
        _assemble.AddChild(_assembling);

        _assembleRefusal = Trimmed(ShellPalette.FontMicro);
        _assembleRefusal.AddThemeColorOverride("font_color", ShellPalette.StateFault);
        _assembleRefusal.Visible = false;
        _assemble.AddChild(_assembleRefusal);

        // Right-aligned whether or not ASSEMBLE is shown beside it.
        actions.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        _details = new Button { Text = "DETAILS", ToggleMode = true, FocusMode = FocusModeEnum.None };
        ShellTheme.ApplyGlass(_details);
        _details.SetPressedNoSignal(_detailsOpen);
        _details.Toggled += open => DetailsToggled?.Invoke(open);
        actions.AddChild(_details);
    }

    /// <summary>
    /// Shows ASSEMBLE in one of its states, with the planner's refusal beneath it when there is
    /// one. Visibility and text are assigned only when they change, because this runs on every
    /// snapshot and a control rewritten per tick is one a press can land on mid-rewrite.
    /// </summary>
    /// <param name="progress">The order's steps while <see cref="AssembleState.Assembling"/>, read
    /// as ASSEMBLING · STEP 3 OF 5, so the reading moves while the factory works.</param>
    public void SetAssemble(AssembleState state, string? refusal, AssemblyProgress? progress = null)
    {
        if (!IsNodeReady())
        {
            return;
        }

        if (state != _assembleState)
        {
            _assembleState = state;
            _assemble.Visible = state != AssembleState.Hidden;
            _assembleButton.Visible = state is AssembleState.Ready or AssembleState.Armed or AssembleState.HangarFull;
            _assembleButton.Disabled = state == AssembleState.HangarFull;
            _assembling.Visible = state == AssembleState.Assembling;
            _assembleButton.Text = state switch
            {
                AssembleState.Armed => "CONFIRM ASSEMBLE",
                AssembleState.HangarFull => "HANGAR FULL",
                _ => "ASSEMBLE",
            };
        }

        if (state == AssembleState.Assembling && progress != _assemblingProgress)
        {
            _assemblingProgress = progress;
            _assembling.Text = progress is { Total: > 0 } p
                ? $"ASSEMBLING · STEP {Math.Min(p.Done + 1, p.Total)} OF {p.Total}"
                : "ASSEMBLING";
        }

        var shown = state is AssembleState.Ready or AssembleState.Armed ? refusal : null;

        if (shown != _assembleRefusalText)
        {
            _assembleRefusalText = shown;
            SetTrimmed(_assembleRefusal, shown ?? string.Empty);
            _assembleRefusal.Visible = shown is not null;
        }
    }

    /// <summary>
    /// Sets the toggle without raising <see cref="DetailsToggled"/>, for a view restoring its session
    /// state. Kept until <see cref="_Ready"/> when called before it: the view builds this in its own
    /// <c>_Ready</c> and only puts it in the tree once its side panel is lent.
    /// </summary>
    public void SetDetails(bool open)
    {
        _detailsOpen = open;

        if (IsNodeReady())
        {
            _details.SetPressedNoSignal(open);
        }
    }


    /// <param name="supply">Where each input of a recipe-bound template's order comes from, or null
    /// for a template only composed, whose cost compares with the hold as before.</param>
    public void Refresh(Rollup current, IReadOnlyList<InputSupply>? supply = null)
    {
        if (!IsNodeReady())
        {
            return;
        }

        _bar.Show(current.Supply, current.Draw, null, null);

        SetTrimmed(_reading, PowerReading(current));
        _reading.AddThemeColorOverride(
            "font_color", current.Draw > current.Supply ? ShellPalette.StateFault : ShellPalette.TextTitle);

        for (var i = 0; i < _stats.Count; i++)
        {
            _stats[i].Text = StatFormat.Reading(StatFormat.Columns[i].Read(current.Totals));
        }

        _cost.Refresh(current.Cost, supply);
    }

    private static Label Trimmed(int fontSize)
    {
        var label = new Label
        {
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            // A label ignores the mouse by default, and the tooltip is where a trimmed reading is whole.
            MouseFilter = MouseFilterEnum.Pass,
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        return label;
    }

    private static void SetTrimmed(Label label, string text)
    {
        label.Text = text;
        label.TooltipText = text;
    }

    /// <summary>
    /// One stat: its name on the left and its total flush right, the shape of
    /// <see cref="BoxSection.Row"/>, built once and relabelled. No icon: MASS has none, and five rows
    /// with one and a sixth without stood out of line, while the name beside every number already says
    /// what it is.
    /// </summary>
    private static Control StatRow(string header, out Label total)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);

        row.AddChild(ShellTheme.Text(header, ShellTheme.Caption));

        total = new Label
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ThemeTypeVariation = ShellTheme.Value,
        };
        total.AddThemeColorOverride("font_color", ShellPalette.TextTitle);
        row.AddChild(total);

        return row;
    }

    /// <summary>The power line, <c>580 / 600</c>, with OVER BUDGET or NO POWER SOURCE in words.</summary>
    public static string PowerReading(Rollup rollup) =>
        rollup.Supply <= 0 ? $"NO POWER SOURCE — {rollup.Draw} / 0"
        : rollup.Draw > rollup.Supply ? $"{rollup.Draw} / {rollup.Supply} — OVER BUDGET BY {rollup.Draw - rollup.Supply}"
        : $"{rollup.Draw} / {rollup.Supply}";

    private static VBoxContainer Section(Container parent, string caption)
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        parent.AddChild(column);

        var title = ShellTheme.Text(caption.ToUpperInvariant(), ShellTheme.Caption);
        column.AddChild(title);

        return column;
    }
}
