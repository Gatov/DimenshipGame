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
/// The template's summary: POWER BUDGET, STATS, BUILD COST, ASSEMBLE and a DETAILS toggle, stacked as
/// the top section of Robotics' side panel (<see cref="LoadoutSidePanel"/>), above the fittings. It
/// shows the template as it stands and, while a candidate fitting is previewed, what that candidate
/// would change — hatched on the bar, and as <c>+n</c> / <c>−n</c> beside each stat and cost figure it
/// moves.
/// <para>
/// It was a strip under the stage, one row wide. It moved into the side zone so the stage has the
/// centre's whole height and the readings stand beside the list whose previews move them; the type
/// keeps its name. The side zone is a fixed width (<see cref="ShellRoot.InspectorWidth"/>), so the
/// sections are stacked and nothing here asks for width: the power readings trim, and a stat keeps a
/// reserved width for its total and its delta whether or not one is shown.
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
/// relabelled, like the stat cells. It holds no gate and sends no command: the view owns both, and
/// this reports a press.
/// </para>
/// <para>
/// The per-fitting attribution the old stat table showed is not lost: DETAILS opens it, unchanged,
/// in a drawer over the stage.
/// </para>
/// <para>
/// <b>Its height never shrinks under a hover.</b> The fittings list stands below it, so a bill that
/// lost a line when a preview ended would lift every row under the pointer, and the row then under
/// it would preview and add the line back: the list would flicker. The bill keeps as many rows as it
/// has shown since <see cref="ResetReserve"/>, padding with blank ones, and the view resets it only on
/// a change of template, frame or socket, when the list is rebuilt anyway. The stat cells are built
/// once and only relabelled, because cells rebuilt on every refresh sat beside the ones queued for
/// freeing for a frame, doubling the section.
/// </para>
/// </summary>
public sealed partial class LoadoutStrip : PanelContainer
{
    private readonly VesselStock _stock;

    private BudgetBar _bar = null!;
    private Label _reading = null!;
    private Label _preview = null!;
    private readonly List<(Label Total, Label Change)> _stats = new();
    private VBoxContainer _cost = null!;
    private Button _details = null!;
    private bool _detailsOpen;

    /// <summary>The most bill lines shown since <see cref="ResetReserve"/>; see the summary.</summary>
    private int _costRows;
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

        _preview = Trimmed(ShellPalette.FontMicro);
        _preview.AddThemeColorOverride("font_color", ShellPalette.TextPrimary);
        power.AddChild(_preview);

        column.AddChild(ShellTheme.Divider());

        var stats = Section(column, "Stats");

        var totalWidth = Width(TotalReserve, ShellPalette.FontBody);
        var changeWidth = Width(ChangeReserve, ShellPalette.FontMicro);

        foreach (var (header, icon, _) in StatFormat.Compact)
        {
            stats.AddChild(StatCell(header, icon, totalWidth, changeWidth, out var total, out var change));
            _stats.Add((total, change));
        }

        column.AddChild(ShellTheme.Divider());

        var cost = Section(column, "Build Cost");

        _cost = new VBoxContainer();
        _cost.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        cost.AddChild(_cost);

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

    /// <summary>
    /// Lets the bill's height fall back to what it shows now. Called on a change of template, frame or
    /// socket, when the list under it is rebuilt anyway; see the summary for why never on a hover.
    /// </summary>
    public void ResetReserve() => _costRows = 0;

    /// <param name="supply">Where each input of a recipe-bound template's order comes from, or null
    /// for a template only composed, whose cost compares with the hold as before.</param>
    public void Refresh(Rollup current, Rollup? preview, IReadOnlyList<InputSupply>? supply = null)
    {
        if (!IsNodeReady())
        {
            return;
        }

        _bar.Show(current.Supply, current.Draw, preview?.Supply, preview?.Draw);

        SetTrimmed(_reading, PowerReading(current));
        _reading.AddThemeColorOverride(
            "font_color", current.Draw > current.Supply ? ShellPalette.StateFault : ShellPalette.TextTitle);
        // A space, never empty, so the line keeps its height whether or not a preview is up and the
        // list below does not move as the pointer crosses it.
        SetTrimmed(_preview, preview is null ? " " : PreviewReading(current, preview));

        for (var i = 0; i < _stats.Count; i++)
        {
            var read = StatFormat.Compact[i].Read;
            var value = read(current.Totals);
            var change = preview is null ? 0 : read(preview.Totals) - value;

            _stats[i].Total.Text = StatFormat.Plain(value);
            _stats[i].Change.Text = change != 0 ? StatFormat.Signed(change) : string.Empty;
        }

        ShellTheme.Clear(_cost);

        var lines = CostLines(current, preview).ToList();
        _costRows = Math.Max(_costRows, lines.Count);

        foreach (var (item, amount, change) in lines)
        {
            var source = supply?.FirstOrDefault(s => s.Input.Item.Value == item);
            var note = source switch
            {
                { Source: InputSource.Made } => (Labels.MadeFrom(source.MadeFrom), false),
                { Source: InputSource.Short } => ("SHORT", true),
                null when amount > _stock.Held(item) => ("SHORT", true),
                _ => ((string Text, bool Warn)?)null,
            };

            _cost.AddChild(Cell(
                string.Empty,
                ("item", item),
                Labels.Quantity(new ItemId(item), amount),
                change != 0 ? (change > 0 ? "+" : string.Empty) + Labels.Quantity(new ItemId(item), change) : null,
                note));
        }

        // Blank rows of a line's own height, so the section is as tall as the longest bill since the
        // last reset; see the summary.
        for (var i = lines.Count; i < _costRows; i++)
        {
            var blank = Cell(string.Empty, null, " ", null, null);
            blank.Modulate = Colors.Transparent;
            _cost.AddChild(blank);
        }
    }

    /// <summary>The widest total and change a stat cell keeps room for; the mock's totals run to four digits.</summary>
    private const string TotalReserve = "00000";
    private const string ChangeReserve = "+00000";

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

    private float Width(string sample, int fontSize) =>
        Mathf.Ceil(GetThemeFont("font", "Label").GetStringSize(sample, HorizontalAlignment.Left, -1, fontSize).X);

    /// <summary>
    /// One stat, with its total and change labels held open at a reserved width, so a preview's
    /// delta appearing or a total gaining a digit relabels the cell without resizing it.
    /// </summary>
    private static Control StatCell(string header, string? icon, float totalWidth, float changeWidth, out Label total, out Label change)
    {
        var cell = new HBoxContainer();
        cell.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        cell.AddChild(icon is null
            ? new IconSlot(IconSlot.RowSize, ShellPalette.TextPrimary)
            : new IconSlot("status", icon, IconSlot.RowSize, ShellPalette.TextPrimary));

        // The name takes the rest of the row, so the totals of the stacked cells line up on the right.
        var name = ShellTheme.Text(header, ShellTheme.Caption);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        cell.AddChild(name);

        total = new Label
        {
            CustomMinimumSize = new Vector2(totalWidth, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            ThemeTypeVariation = ShellTheme.Strong,
        };
        cell.AddChild(total);

        change = new Label
        {
            CustomMinimumSize = new Vector2(changeWidth, 0),
            ThemeTypeVariation = ShellTheme.Micro,
        };
        cell.AddChild(change);

        return cell;
    }

    private static string PowerReading(Rollup rollup) =>
        rollup.Supply <= 0 ? $"NO POWER SOURCE — {rollup.Draw} / 0"
        : rollup.Draw > rollup.Supply ? $"{rollup.Draw} / {rollup.Supply} — OVER BUDGET BY {rollup.Draw - rollup.Supply}"
        : $"{rollup.Draw} / {rollup.Supply}";

    /// <summary>
    /// The preview's own reading, and — only when the candidate would change the verdict — what it
    /// would change it to, in words.
    /// </summary>
    private static string PreviewReading(Rollup current, Rollup preview)
    {
        var line = $"PREVIEW {preview.Draw} / {preview.Supply}";

        if (preview.Verdict == current.Verdict)
        {
            return line;
        }

        var verdict = preview.Verdict == Verdict.OverBudget
            ? $"OVER BUDGET BY {preview.Draw - preview.Supply}"
            : VerdictText.Of(preview.Verdict);

        // The line already opens on PREVIEW; saying it twice spent a fixed-width line on the repeat.
        return $"{line} · {verdict}";
    }

    /// <summary>
    /// The current bill in its own order, then anything only the preview would add, each with the
    /// change the preview makes to it. Zero-amount lines are kept while previewed so a fitting that
    /// would remove an item's last line shows it going to zero rather than vanishing.
    /// </summary>
    private static IEnumerable<(string Item, long Amount, long Change)> CostLines(Rollup current, Rollup? preview)
    {
        var previewed = preview?.Cost.ToDictionary(line => line.ItemId, line => line.Amount)
            ?? new Dictionary<string, long>();
        var seen = new HashSet<string>();

        foreach (var line in current.Cost)
        {
            seen.Add(line.ItemId);
            var after = preview is null ? line.Amount : previewed.GetValueOrDefault(line.ItemId);
            yield return (line.ItemId, line.Amount, after - line.Amount);
        }

        if (preview is null)
        {
            yield break;
        }

        foreach (var line in preview.Cost)
        {
            if (!seen.Contains(line.ItemId))
            {
                yield return (line.ItemId, 0, line.Amount);
            }
        }
    }

    private static VBoxContainer Section(Container parent, string caption)
    {
        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        parent.AddChild(column);

        var title = ShellTheme.Text(caption.ToUpperInvariant(), ShellTheme.Caption);
        column.AddChild(title);

        return column;
    }

    /// <param name="note">A word after the reading: <c>SHORT</c> in the warning colour, or where an
    /// input comes from in the caption's, which is information and not a fault.</param>
    private static Control Cell(
        string header, (string Domain, string Name)? icon, string value, string? change, (string Text, bool Warn)? note)
    {
        var cell = new HBoxContainer();
        cell.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);

        if (header.Length > 0)
        {
            var name = ShellTheme.Text(header, ShellTheme.Caption);
            cell.AddChild(name);
        }

        cell.AddChild(icon is { } glyph
            ? new IconSlot(glyph.Domain, glyph.Name, IconSlot.RowSize, ShellPalette.TextPrimary)
            : new IconSlot(IconSlot.RowSize, ShellPalette.TextPrimary));

        // The quantity takes the rest of the row, so a SHORT or a source stands at the right edge.
        var reading = ShellTheme.Text(value, ShellTheme.Strong);
        reading.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        cell.AddChild(reading);

        if (change is not null)
        {
            var delta = ShellTheme.Text(change, ShellTheme.Micro);
            cell.AddChild(delta);
        }

        if (note is { Warn: true } warn)
        {
            var warning = new Label { Text = warn.Text };
            warning.AddThemeColorOverride("font_color", ShellPalette.StateWarn);
            warning.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
            cell.AddChild(warning);
        }
        else if (note is { } source)
        {
            cell.AddChild(ShellTheme.Text(source.Text, ShellTheme.Caption));
        }

        return cell;
    }
}
