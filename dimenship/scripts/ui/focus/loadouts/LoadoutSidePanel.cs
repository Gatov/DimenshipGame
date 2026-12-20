using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Robotics' side panel (issue #93): what the stage's selection is, in the side zone the Facility
/// Inspector stood in, describing a vessel facility beside a loadout it had nothing to say about.
/// <para>
/// With no socket selected it shows the template's overview: the view's <see cref="LoadoutStrip"/>
/// (power budget, stats, build cost, ASSEMBLE, DETAILS), handed over with <see cref="ShowSummary"/>,
/// then AVAILABLE FRAMES, the frames the template could be built on, then the statistics of the
/// highlighted frame. With a socket selected the overview is hidden, and the panel lists the
/// fittings the socket accepts, then <c>CLEAR SOCKET</c>, then the statistics of the highlighted
/// fitting. A list of every fitted fitting was tried in the overview and dropped: the stage already
/// shows each socket's fitting in its box.
/// </para>
/// <para>
/// <b>The highlighted choice is not what is fitted.</b> The statistics follow the row under the
/// pointer or keyboard focus, else the row last clicked, else what the template has now (the current
/// frame, the fitted fitting). A single click only highlights; <c>FIT</c> / <c>USE THIS FRAME</c> under
/// the statistics, a double-click or <c>Enter</c> takes it, through the view's own choice, so it is
/// one undo step. The statistics are a frame's <c>Baseline</c> or a fitting's <c>Delta</c>, its build
/// cost against the vessel's stock, its note, and the change it would make against what the template
/// has now (<see cref="StatFormat.Change"/>). They stand <b>under</b> the list, so a hover that changes
/// their height never moves the row under the pointer; above it, each hover would have shifted the
/// rows, and the row then under the pointer would have changed what they showed.
/// </para>
/// <para>
/// <b>Lent, never registered.</b> <see cref="LoadoutsFocus"/> builds it and lends it to the side zone
/// (<see cref="ShellActions.SideLent"/>) for as long as it is mounted. Its id is in no registry, so the
/// zone's picker cannot offer it and <c>user://layout.json</c> can never name it: a player who opens
/// Robotics returns to the base graph with the panel they had. Nothing here reads the snapshot; the
/// view pushes what it shows, which is why <see cref="OnSnapshot"/> does nothing.
/// </para>
/// <para>
/// The side zone is a fixed width (<see cref="ShellRoot.InspectorWidth"/>), so nothing here asks for
/// width: names, stat changes and notes wrap, and the column scrolls vertically. A recipe-bound bot's
/// frames and candidates are listed greyed (<see cref="PickerRow.Muted"/>) and can be highlighted and
/// read, but not taken: the caption says
/// FACTORY RECIPE · LOCKED and the button is disabled, because the recipe fixes its build and
/// ASSEMBLE builds that recipe.
/// </para>
/// </summary>
public sealed partial class LoadoutSidePanel : PanelBase
{
    /// <summary>Never registered: it exists for <see cref="PanelBase.Id"/> and nothing else.</summary>
    private static readonly PanelId LentId = new("robotics_fittings");

    private const string LockedCaption = "FACTORY RECIPE · LOCKED";

    private const int None = -1;

    private readonly VesselStock _stock;
    private readonly List<PickerRow> _rows = new();

    private VBoxContainer _column = null!;
    private VBoxContainer _summaryHost = null!;
    private VBoxContainer? _details;
    private CostBox? _detailCost;
    private IReadOnlyList<ItemCost> _detailCostLines = Array.Empty<ItemCost>();

    /// <summary>
    /// What the rows were last built from. The template is mutated in place, so its reference says
    /// nothing; a refresh per snapshot that rebuilt the rows regardless would take the hover and the
    /// focus from the row under the player's pointer, as <see cref="FittingPicker.Refresh"/> notes.
    /// </summary>
    private string? _shown;

    // What the rows list, kept from the last rebuild so a highlight can describe its row.
    private LoadoutDraft? _template;
    private FrameDef? _frame;
    private SocketDef? _socketDef;
    private string? _fitted;
    private IReadOnlyList<string?> _fittingIds = Array.Empty<string?>();

    /// <summary>The row last clicked, or <see cref="None"/>. Cleared when the rows are rebuilt.</summary>
    private int _picked = None;

    /// <summary>The row under the pointer or keyboard focus, or <see cref="None"/>.</summary>
    private int _hovered = None;

    /// <summary>The row the statistics were last drawn for, so a repeated highlight redraws nothing.</summary>
    private int _detailed = None;

    public LoadoutSidePanel(VesselStock stock) => _stock = stock;

    public override PanelId Id => LentId;

    public override string Title => "Loadout";

    /// <summary>A frame was taken: USE THIS FRAME, a double-click or <c>Enter</c> on its row.</summary>
    public Action<FrameDef>? FrameChosen { get; set; }

    /// <summary>OVERVIEW was pressed: back to the template's overview.</summary>
    public Action? BackRequested { get; set; }

    /// <summary>A fitting was taken: its id, or null for <c>CLEAR SOCKET</c>.</summary>
    public Action<string?>? FittingChosen { get; set; }

    private bool Locked => _template?.RecipeBound == true;

    public override void _Ready()
    {
        // As the Facility Inspector does it: a column as tall as its content would push the side
        // zone past the window, so it scrolls, vertically only.
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        AddChild(scroll);

        // A gutter for the scroll bar, so a reading flush right is never drawn under it.
        var gutter = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        gutter.AddThemeConstantOverride("margin_right", ShellPalette.SpaceMd);
        scroll.AddChild(gutter);

        var sections = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        sections.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        gutter.AddChild(sections);

        // The overview's summary, shown only while no socket is selected.
        _summaryHost = new VBoxContainer();
        sections.AddChild(_summaryHost);

        // The list of choices and, under it, the highlighted one's statistics.
        _column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        sections.AddChild(_column);
    }

    /// <summary>
    /// Puts the view's <see cref="LoadoutStrip"/> in the panel, as the overview's summary, shown while
    /// no socket is selected. The view builds it in its own <c>_Ready</c>, before this panel exists, and
    /// keeps refreshing it; the panel only hosts it, and frees it with itself when the zone reclaims it.
    /// </summary>
    public void ShowSummary(Control summary)
    {
        if (summary.GetParent() is { } parent)
        {
            parent.RemoveChild(summary);
        }

        _summaryHost.AddChild(summary);
    }

    /// <summary>The view pushes what this shows; see the summary.</summary>
    public override void OnSnapshot(WorldSnapshot snapshot)
    {
    }

    /// <summary>
    /// Shows <paramref name="template"/> with <paramref name="socket"/> selected, or the overview for a
    /// socket below zero. The rows are rebuilt only when what they say has changed, and a rebuild
    /// drops the highlight, so after a fit the statistics describe what is now fitted. The highlighted
    /// choice's cost is compared with the stock again on every call, because the stock moves under it.
    /// </summary>
    public void Refresh(LoadoutDraft template, int socket)
    {
        if (!IsNodeReady())
        {
            return;
        }

        var frame = LoadoutCatalog.Frame(template.FrameId);
        if (socket >= frame.Sockets.Count)
        {
            socket = None;
        }

        _summaryHost.Visible = socket < 0;

        var shown = $"{template.FrameId}|{string.Join(",", template.Fitted.Select(f => f ?? "-"))}|{socket}|{template.RecipeBound}";

        if (shown != _shown)
        {
            _shown = shown;
            _template = template;
            _frame = frame;
            _picked = None;
            _hovered = None;
            _detailed = None;

            ShellTheme.Clear(_column);
            _rows.Clear();
            _details = null;
            _detailCost = null;

            if (socket >= 0)
            {
                Socket(frame, template, socket);
            }
            else
            {
                Frames(frame, template);
            }

            _details = new VBoxContainer();
            _details.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
            _column.AddChild(_details);

            ShowDetails();
        }

        _detailCost?.Refresh(_detailCostLines, null);
    }

    /// <summary>
    /// What a socket's list holds: every fitting of its kind, then <c>CLEAR SOCKET</c>, disabled and
    /// marked <c>ALREADY EMPTY</c> on an empty socket. Each subline is what taking the row would change
    /// against what is fitted now. Compatibility is the catalog's (<see cref="LoadoutCatalog.OfKind"/>),
    /// so there is no incompatible row to list and explain.
    /// </summary>
    public static IReadOnlyList<PickerChoice> SocketChoices(SocketDef socket, string? fitted)
    {
        var current = LoadoutCatalog.Fitting(fitted);
        var baseline = current?.Delta ?? default;

        var choices = LoadoutCatalog.OfKind(socket.Kind)
            .Select(fitting => new PickerChoice(
                fitting.Label,
                StatFormat.Change(fitting.Delta - baseline),
                LoadoutCatalog.FittingArtPath(fitting.Id),
                Enabled: true,
                Note: null,
                Chip: fitting.Id == fitted ? "FITTED" : null,
                Current: fitting.Id == fitted))
            .ToList();

        choices.Add(new PickerChoice(
            "CLEAR SOCKET",
            StatFormat.Change(default(StatBlock) - baseline),
            Art: null,
            Enabled: fitted is not null,
            Note: null,
            Chip: fitted is null ? "ALREADY EMPTY" : null,
            Current: false));

        return choices;
    }

    /// <summary>
    /// <c>KEEPS tool · sensor · power — DROPS investigation</c>: the socket ids whose fittings a swap
    /// carries, then the ids of fitted sockets it loses (<see cref="LoadoutDraft.CarryOver"/>'s rule,
    /// read out rather than discovered).
    /// </summary>
    public static string CarryOverLine(FrameDef from, IReadOnlyList<string?> fitted, FrameDef to)
    {
        var carried = LoadoutDraft.CarryOver(from, fitted, to);

        var kept = to.Sockets
            .Where((_, i) => carried[i] is not null)
            .Select(socket => socket.Id)
            .ToList();

        var dropped = from.Sockets
            .Where((socket, i) => i < fitted.Count && fitted[i] is not null && !kept.Contains(socket.Id))
            .Select(socket => socket.Id)
            .ToList();

        if (kept.Count == 0 && dropped.Count == 0)
        {
            return "NOTHING FITTED TO CARRY";
        }

        var keeps = kept.Count > 0 ? $"KEEPS {string.Join(" · ", kept)}" : "KEEPS NOTHING";

        return dropped.Count > 0 ? $"{keeps} — DROPS {string.Join(" · ", dropped)}" : keeps;
    }

    /// <summary>
    /// The overview's list: every frame the template could be built on, the current one marked, each
    /// with its socket count and what a swap to it would keep and drop (<see cref="CarryOverLine"/>).
    /// </summary>
    private void Frames(FrameDef current, LoadoutDraft template)
    {
        _socketDef = null;

        var available = BoxSection.Create("Available frames", out var rows);
        _column.AddChild(available);

        if (template.RecipeBound)
        {
            rows.AddChild(Wrapped(LockedCaption, ShellTheme.Caption));
        }

        for (var i = 0; i < LoadoutCatalog.Frames.Count; i++)
        {
            var frame = LoadoutCatalog.Frames[i];
            var isCurrent = frame.Id == current.Id;
            var sockets = $"{frame.Sockets.Count} SOCKETS";

            var choice = new PickerChoice(
                frame.Label,
                isCurrent ? sockets : $"{sockets} · {CarryOverLine(current, template.Fitted, frame)}",
                LoadoutCatalog.FrameArtPath(frame.Id),
                Enabled: true,
                Note: null,
                Chip: isCurrent ? "CURRENT" : null,
                Current: isCurrent);

            AddRow(rows, choice, i, wide: true, take: () => FrameChosen?.Invoke(frame));
        }
    }

    /// <summary>A selected socket's list: the fittings it accepts, then <c>CLEAR SOCKET</c>.</summary>
    private void Socket(FrameDef frame, LoadoutDraft template, int socket)
    {
        _socketDef = frame.Sockets[socket];
        _fitted = socket < template.Fitted.Count ? template.Fitted[socket] : null;
        _fittingIds = LoadoutCatalog.OfKind(_socketDef.Kind).Select(f => (string?)f.Id).Append(null).ToList();

        var back = new Button
        {
            Text = "← OVERVIEW",
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
        };
        ShellTheme.ApplyGlass(back);
        back.Pressed += () => Later(() => BackRequested?.Invoke());
        _column.AddChild(back);

        _column.AddChild(Wrapped($"{LoadoutCatalog.Label(_socketDef.Kind).ToUpperInvariant()} SOCKET", ShellTheme.Caption));

        var available = BoxSection.Create("Available for this socket", out var rows);
        _column.AddChild(available);

        if (template.RecipeBound)
        {
            rows.AddChild(Wrapped(LockedCaption, ShellTheme.Caption));
        }

        var choices = SocketChoices(_socketDef, _fitted);

        for (var i = 0; i < choices.Count; i++)
        {
            var id = _fittingIds[i];
            AddRow(rows, choices[i], i, wide: false, take: () => FittingChosen?.Invoke(id));
        }
    }

    /// <summary>
    /// One row: a hover or focus highlights it while it lasts, a click highlights it until another,
    /// and a double-click or <c>Enter</c> takes it. Taking is deferred (<see cref="Later"/>) and refused
    /// for a locked template, whose rows are for reading.
    /// </summary>
    private void AddRow(VBoxContainer rows, PickerChoice choice, int index, bool wide, Action take)
    {
        var row = new PickerRow(choice, sublineOnHover: false, glass: false, wrap: true, wide: wide)
        {
            SelectFirst = true,

            // Greyed when it can never be taken, yet still highlighted to be read.
            Muted = Locked,
            Previewed = () => Hover(index),
            Left = () => Unhover(index),
            Picked = () => Pick(index),
            Chosen = () => Take(take),
        };

        _rows.Add(row);
        rows.AddChild(row);
    }

    private void Take(Action take)
    {
        if (!Locked)
        {
            Later(take);
        }
    }

    private void Hover(int index)
    {
        _hovered = index;
        ShowDetails();
    }

    /// <summary>
    /// Only the row that is highlighted can end its own highlight: moving from one row to the next can
    /// report the new row's entry before the old row's exit.
    /// </summary>
    private void Unhover(int index)
    {
        if (_hovered == index)
        {
            _hovered = None;
            ShowDetails();
        }
    }

    private void Pick(int index)
    {
        _picked = index;
        ShowDetails();
    }

    /// <summary>What the template has now: the current frame's row, or the fitted fitting's.</summary>
    private int Resting =>
        _socketDef is null
            ? IndexOfFrame(_frame)
            : _fittingIds.ToList().IndexOf(_fitted);

    /// <summary>The row whose statistics are shown: hovered, else clicked, else what the template has now.</summary>
    private int Highlighted =>
        _hovered != None ? _hovered
        : _picked != None ? _picked
        : Resting;

    private static int IndexOfFrame(FrameDef? frame)
    {
        for (var i = 0; i < LoadoutCatalog.Frames.Count; i++)
        {
            if (LoadoutCatalog.Frames[i].Id == frame?.Id)
            {
                return i;
            }
        }

        return None;
    }

    /// <summary>
    /// Marks the clicked row (else what the template has now) as selected, and draws the highlighted
    /// choice's statistics under the list. Redraws nothing when the highlight has not moved, since a
    /// hover and a focus can both report one row.
    /// </summary>
    private void ShowDetails()
    {
        var selected = _picked != None ? _picked : Resting;
        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].SetSelected(i == selected);
        }

        var index = Highlighted;

        if (_details is null || index == _detailed)
        {
            return;
        }

        _detailed = index;
        ShellTheme.Clear(_details);
        _detailCost = null;
        _detailCostLines = Array.Empty<ItemCost>();

        if (_socketDef is null)
        {
            if (index >= 0 && index < LoadoutCatalog.Frames.Count && _frame is not null)
            {
                FrameDetails(LoadoutCatalog.Frames[index], _frame);
            }
        }
        else if (index >= 0 && index < _fittingIds.Count)
        {
            FittingDetails(_fittingIds[index]);
        }

        _detailCost?.Refresh(_detailCostLines, null);
    }

    /// <summary>
    /// A frame's statistics: its picture and name, its socket count, its <c>Baseline</c> (the readings
    /// with every socket empty), what a swap to it would change and carry, its build cost against the
    /// vessel's stock, its note, and USE THIS FRAME.
    /// </summary>
    private void FrameDetails(FrameDef frame, FrameDef current)
    {
        var isCurrent = frame.Id == current.Id;
        var box = BoxSection.Create(isCurrent ? "Current frame" : "Selected frame", out var body);
        _details!.AddChild(box);

        Head(body, LoadoutCatalog.FrameArtPath(frame.Id), frame.Label, wide: true);
        body.AddChild(Wrapped($"{frame.Sockets.Count} SOCKETS · BASELINE WITH EVERY SOCKET EMPTY", ShellTheme.Caption));

        foreach (var (header, read) in StatFormat.Columns)
        {
            body.AddChild(BoxSection.Row(header, StatFormat.Plain(read(frame.Baseline))));
        }

        if (!isCurrent && _template is not null)
        {
            Change(body, "AGAINST THE CURRENT FRAME", StatFormat.Change(frame.Baseline - current.Baseline));
            body.AddChild(Wrapped(CarryOverLine(current, _template.Fitted, frame), ShellTheme.Micro));
        }

        Cost(body, frame.Cost);
        body.AddChild(Wrapped(frame.Note, ShellTheme.Prose));

        TakeButton(body, "USE THIS FRAME", enabled: !isCurrent && !Locked, () => FrameChosen?.Invoke(frame));
    }

    /// <summary>
    /// A fitting's statistics: its picture and name, its readings as the change it makes to the frame
    /// (<c>Delta</c>), what taking it would change against what is fitted now, its build cost against
    /// the vessel's stock, its note, and FIT. <c>CLEAR SOCKET</c> shows what emptying would change.
    /// </summary>
    private void FittingDetails(string? id)
    {
        var fitting = LoadoutCatalog.Fitting(id);
        var fitted = LoadoutCatalog.Fitting(_fitted);
        var isFitted = id == _fitted;

        var box = BoxSection.Create(isFitted ? "Equipped" : "Selected", out var body);
        _details!.AddChild(box);

        if (fitting is null)
        {
            body.AddChild(Wrapped(isFitted ? "EMPTY SOCKET — NOTHING FITTED" : "CLEAR SOCKET — LEAVE IT EMPTY", ShellTheme.Note));
        }
        else
        {
            Head(body, LoadoutCatalog.FittingArtPath(fitting.Id), fitting.Label, wide: false);

            foreach (var (header, read) in StatFormat.Columns)
            {
                body.AddChild(BoxSection.Row(header, StatFormat.Signed(read(fitting.Delta))));
            }
        }

        if (!isFitted)
        {
            Change(body, "AGAINST WHAT IS FITTED", StatFormat.Change((fitting?.Delta ?? default) - (fitted?.Delta ?? default)));
        }

        if (fitting is not null)
        {
            Cost(body, fitting.Cost);
            body.AddChild(Wrapped(fitting.Note, ShellTheme.Prose));
        }

        TakeButton(body, fitting is null ? "CLEAR SOCKET" : "FIT", enabled: !isFitted && !Locked, () => FittingChosen?.Invoke(id));
    }

    private static void Head(VBoxContainer body, string art, string label, bool wide)
    {
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        body.AddChild(head);

        head.AddChild(wide
            ? LineArtThumb.Create(art, new Vector2(96, 58), ShellPalette.Projection)
            : LineArtThumb.Create(art, 48, ShellPalette.Projection));

        var name = Wrapped(label, ShellTheme.Strong);
        name.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        head.AddChild(name);
    }

    private static void Change(VBoxContainer body, string caption, string change)
    {
        body.AddChild(ShellTheme.Text(caption, ShellTheme.Caption));
        body.AddChild(Wrapped(change, ShellTheme.Micro));
    }

    private void Cost(VBoxContainer body, IReadOnlyList<ItemCost> cost)
    {
        _detailCostLines = cost;
        _detailCost = new CostBox(_stock);
        body.AddChild(_detailCost);
    }

    private static void TakeButton(VBoxContainer body, string text, bool enabled, Action take)
    {
        var button = new Button
        {
            Text = text,
            Disabled = !enabled,
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ShrinkEnd,
        };
        ShellTheme.ApplyGlass(button);
        button.Pressed += () => Later(take);
        body.AddChild(button);
    }

    /// <summary>
    /// Runs a press's consequence once input handling is over. Every press that takes a choice
    /// changes what the panel lists, so acted on at once it would remove the row or button being
    /// pressed from the tree inside its own input handler.
    /// </summary>
    private static void Later(Action action) => Callable.From(action).CallDeferred();

    /// <summary>A label that wraps inside the zone's width instead of asking for more.</summary>
    private static Label Wrapped(string text, string variation)
    {
        var label = ShellTheme.Text(text, variation);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        return label;
    }
}
