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
/// ASSEMBLE builds that recipe. The evidence bot's tool is the exception, where the player fits its camera.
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

    /// <summary>The container the rows stand in: a hover holds only while the pointer is over it.</summary>
    private Control? _list;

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
    private int _socketIndex = None;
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

    /// <summary>
    /// Whether what is listed is for reading only: a recipe-bound bot's frames, and every socket of it but the open one
    /// (<see cref="LoadoutDraft.CanFit"/>).
    /// </summary>
    private bool Locked => _template is { } template
        && (_socketDef is null ? template.RecipeBound : !template.CanFit(_socketIndex));

    public override void _Ready()
    {
        MouseExited += PanelExited;

        // As the Facility Inspector does it: a column as tall as its content would push the side
        // zone past the window, so it scrolls, vertically only.
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            // The bar's width is kept whether or not it is shown: a bar appearing as a taller frame's
            // statistics were hovered narrowed the whole panel, and every reading in it moved.
            VerticalScrollMode = ScrollContainer.ScrollMode.Reserve,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        AddChild(scroll);

        // A gutter beside the scroll bar, so a reading flush right never touches it.
        var gutter = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        gutter.AddThemeConstantOverride("margin_right", ShellPalette.SpaceSm);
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
    /// <c>KEEPS TOOL · SENSOR · POWER — DROPS CARGO</c>: the socket ids whose fittings a swap
    /// carries, then the ids of fitted sockets it loses, upper-cased with the rest of the line (<see cref="LoadoutDraft.CarryOver"/>'s rule,
    /// read out rather than discovered).
    /// </summary>
    public static string CarryOverLine(FrameDef from, IReadOnlyList<string?> fitted, FrameDef to)
    {
        var carried = LoadoutDraft.CarryOver(from, fitted, to);

        var kept = to.Sockets
            .Where((_, i) => carried[i] is not null)
            .Select(socket => socket.Id.ToUpperInvariant())
            .ToList();

        var dropped = from.Sockets
            .Where((socket, i) => i < fitted.Count && fitted[i] is not null && !kept.Contains(socket.Id.ToUpperInvariant()))
            .Select(socket => socket.Id.ToUpperInvariant())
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
        _socketIndex = None;

        var available = BoxSection.Create("Available frames", out var rows);
        _column.AddChild(available);
        _list = rows;

        if (Locked)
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
        _socketIndex = socket;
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
        _list = rows;

        if (Locked)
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
            LitByOwner = true,

            // Greyed when it can never be taken, yet still highlighted to be read.
            Muted = Locked,
            Entered = () => Hover(index),
            Exited = () => Unhover(index),
            Picked = () => Pick(index),
            Chosen = () => Take(take),
        };

        _rows.Add(row);
        rows.AddChild(row);
    }

    /// <summary>
    /// Gives the keyboard focus to the marked row, so a keyboard player who pressed <c>Enter</c> on a
    /// socket's box is in its list at once rather than a Tab through the console away. The arrow keys
    /// then move through the rows, each one's statistics following, and <c>Enter</c> takes it.
    /// </summary>
    public void FocusList()
    {
        var selected = _picked != None ? _picked : Resting;
        var row = selected >= 0 && selected < _rows.Count && _rows[selected].FocusMode == FocusModeEnum.All
            ? _rows[selected]
            : _rows.FirstOrDefault(r => r.FocusMode == FocusModeEnum.All);

        row?.GrabFocus();
    }

    private void Take(Action take)
    {
        if (!Locked)
        {
            Later(TakeKeepingFocus(take));
        }
    }

    /// <summary>
    /// Taking a choice rebuilds the rows, and the focused row with them, which left a keyboard player
    /// with no focus at all: the arrows did nothing and <c>Esc</c> skipped the socket's box. When the
    /// focus was in the panel it goes to the newly marked row (<see cref="FocusList"/>).
    /// </summary>
    private Action TakeKeepingFocus(Action take)
    {
        var focused = GetViewport().GuiGetFocusOwner() is { } owner && IsAncestorOf(owner);

        return () =>
        {
            take();

            if (focused && IsInstanceValid(this) && IsInsideTree())
            {
                FocusList();
            }
        };
    }

    private void Hover(int index)
    {
        _hovered = index;
        ShowDetails();
    }

    /// <summary>
    /// When a hover ends. While the pointer is still over the list it is between rows, and the next
    /// row's entry will move the highlight. Once it leaves the list, a row that was clicked takes the
    /// statistics back, so the pointer crossing other rows on its way to FIT cannot leave the button
    /// naming the last of them (it read CLEAR SOCKET over a clicked Salvage Cutter, and would have
    /// emptied the socket). With nothing clicked the hovered row holds until another is hovered or the
    /// pointer leaves the panel, since dropping it turned FIT into FITTED NOW under the pointer. Only
    /// the row that is highlighted can end its own highlight, since moving from one row to the next can
    /// report the new row's entry before the old row's exit.
    /// </summary>
    private void Unhover(int index)
    {
        if (_hovered != index || Contains(_list))
        {
            return;
        }

        if (_picked != None || !Contains(this))
        {
            ClearHover();
        }
    }

    /// <summary>
    /// The panel's own exit. Godot raises it on entering a child as well (the child covers the panel),
    /// so it counts only once the pointer is outside the panel's rectangle.
    /// </summary>
    private void PanelExited()
    {
        if (_hovered != None && !Contains(this))
        {
            ClearHover();
        }
    }

    private static bool Contains(Control? control) =>
        control is not null
        && IsInstanceValid(control)
        && control.IsVisibleInTree()
        && new Rect2(Vector2.Zero, control.Size).HasPoint(control.GetLocalMousePosition());

    private void ClearHover()
    {
        _hovered = None;
        ShowDetails();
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

    /// <summary>The row whose statistics are shown: hovered (or focused), else clicked, else what the template has now.</summary>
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
    /// Marks the clicked row (else what the template has now), and draws the highlighted choice's
    /// statistics under the list. Redraws nothing when the highlight has not moved, since a hover and a
    /// focus can both report one row.
    /// </summary>
    private void ShowDetails()
    {
        var selected = _picked != None ? _picked : Resting;
        for (var i = 0; i < _rows.Count; i++)
        {
            _rows[i].SetSelected(i == selected);
            _rows[i].SetLit(i == _hovered);
        }

        var index = Highlighted;

        if (_details is null || _template is null || index == _detailed)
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
                FrameDetails(_template, LoadoutCatalog.Frames[index], _frame);
            }
        }
        else if (index >= 0 && index < _fittingIds.Count)
        {
            FittingDetails(_template, _fittingIds[index]);
        }

        _detailCost?.Refresh(_detailCostLines, null);
    }

    /// <summary>
    /// A frame's statistics: its picture and name, USE THIS FRAME, what the bot would read on it with
    /// its fittings carried over (ON THIS BOT, now → with it), what the frame gives with every socket
    /// empty (its <c>Baseline</c>), what a swap would keep and drop, its build cost against the
    /// vessel's stock, and its note. ON THIS BOT is left out for the current frame, because the
    /// overview above the list already reads the same totals, and repeated they pushed the frame's cost
    /// and note below the fold.
    /// </summary>
    private void FrameDetails(LoadoutDraft template, FrameDef frame, FrameDef current)
    {
        var isCurrent = frame.Id == current.Id;

        var body = Body(isCurrent ? "Current frame" : "Selected frame", "Frame");
        Head(body, LoadoutCatalog.FrameArtPath(frame.Id), frame.Label, wide: true);
        Action(body, "USE THIS FRAME", isCurrent ? "THE CURRENT FRAME" : null, () => FrameChosen?.Invoke(frame));
        body.AddChild(Wrapped($"{frame.Sockets.Count} SOCKETS", ShellTheme.Caption));

        if (!isCurrent)
        {
            var with = template.Clone();
            with.Refit(current, frame);
            OnThisBot(body, template, with);
        }

        Part(body, "THE FRAME, EVERY SOCKET EMPTY", frame.Baseline);

        if (!isCurrent)
        {
            body.AddChild(Wrapped(CarryOverLine(current, template.Fitted, frame), ShellTheme.Micro));
        }

        Cost(body, frame.Cost);
        body.AddChild(Wrapped(frame.Note, ShellTheme.Prose));
    }

    /// <summary>
    /// A fitting's statistics: its picture and name, FIT, what the bot would read with it in this
    /// socket (ON THIS BOT, now → with it), what the fitting gives (its <c>Delta</c>), its build cost
    /// against the vessel's stock, and its note. <c>CLEAR SOCKET</c> shows the bot with the socket
    /// emptied. The change against what is fitted is not repeated here: the row already says it.
    /// </summary>
    private void FittingDetails(LoadoutDraft template, string? id)
    {
        var fitting = LoadoutCatalog.Fitting(id);
        var isFitted = id == _fitted;

        var body = Body(isFitted ? "Equipped" : "Selected", fitting is null ? "Socket" : "Fitting");

        if (fitting is not null)
        {
            Head(body, LoadoutCatalog.FittingArtPath(fitting.Id), fitting.Label, wide: false);
        }
        else
        {
            EmptyHead(body);
        }

        Action(
            body,
            fitting is null ? "CLEAR SOCKET" : $"FIT {fitting.Label.ToUpperInvariant()}",
            isFitted ? (fitting is null ? "THE SOCKET IS EMPTY" : "FITTED NOW") : null,
            () => FittingChosen?.Invoke(id));

        LoadoutDraft? with = null;
        if (!isFitted && _socketIndex >= 0 && _socketIndex < template.Fitted.Count)
        {
            with = template.Clone();
            with.Fitted[_socketIndex] = id;
        }

        OnThisBot(body, template, with);

        if (fitting is not null)
        {
            Part(body, "THE FITTING ITSELF", fitting.Delta);
            // A bill the factory never charges would stand beside the button that fits it.
            if (template.RecipeBound && !Locked)
            {
                body.AddChild(Wrapped("THE BOT'S COST DOES NOT CHANGE", ShellTheme.Micro));
            }
            else
            {
                Cost(body, fitting.Cost);
            }

            body.AddChild(Wrapped(fitting.Note, ShellTheme.Prose));
        }
    }

    /// <summary>
    /// The statistics' box, under the list. Its title says once whether the choice is what the
    /// template has: on a recipe-bound bot, which has no action slot, in words (<c>EQUIPPED</c>,
    /// <c>SELECTED FRAME</c>); otherwise the slot says it (<c>FITTED NOW</c>) and the title only names
    /// the kind, since a title and a slot saying the same thing read twice.
    /// </summary>
    private VBoxContainer Body(string state, string kind)
    {
        var box = BoxSection.Create(Locked ? state : kind, out var body);
        _details!.AddChild(box);
        return body;
    }

    /// <summary>
    /// The choice's command, inside its box under the picture and name, in a slot of fixed height. Every
    /// head in one list is one height (a frame's drawing, a fitting's square thumbnail, and for CLEAR
    /// SOCKET the same square with a cross, <see cref="EmptyHead"/>), so the button stands at the same
    /// place whichever row of the list is highlighted, while the name fits two lines; what follows the
    /// slot changes height, and moves nothing above it. Where the choice is what the template has, the slot says so in
    /// words and holds no button, because a disabled button read almost as an enabled one. A
    /// recipe-bound bot has no slot at all: the list's caption says it is locked, once, and the box's
    /// title says which row is equipped. The button is <see cref="ShellTheme.ApplyPrimary"/>, a solid
    /// fill, so it never reads as one more row; a name too long for it is cut and whole in its tooltip.
    /// </summary>
    private void Action(VBoxContainer body, string text, string? standing, Action take)
    {
        if (Locked)
        {
            return;
        }

        if (standing is not null)
        {
            // As tall as the button, so the slot is one height either way.
            var slot = new CenterContainer
            {
                CustomMinimumSize = new Vector2(0, ShellPalette.ActionButtonHeight),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
            };
            slot.AddChild(ShellTheme.Text(standing, ShellTheme.Caption));
            body.AddChild(slot);
            return;
        }

        var button = new Button
        {
            Text = text,
            TooltipText = text,
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
        };
        ShellTheme.ApplyPrimary(button);
        button.Pressed += () => Later(TakeKeepingFocus(take));
        body.AddChild(button);
    }

    /// <summary>
    /// ON THIS BOT: the bot's power budget and stat totals now, and, for a choice not yet taken, what
    /// they would be with it (<c>580 / 600 → 600 / 600</c>), rolled up from a copy of the template,
    /// never the template, so a look can never become an edit. The verdict is said in words, in the
    /// fault colour when the choice would put the bot over budget, so a template can be brought back
    /// under budget from a socket without returning to the overview.
    /// </summary>
    private static void OnThisBot(VBoxContainer body, LoadoutDraft template, LoadoutDraft? with)
    {
        var now = LoadoutRollup.Of(template);
        var after = with is null ? null : LoadoutRollup.Of(with);
        var shown = after ?? now;

        body.AddChild(ShellTheme.Text("ON THIS BOT", ShellTheme.Caption));

        var power = after is null
            ? $"{now.Draw} / {now.Supply}"
            : $"{now.Draw} / {now.Supply} → {after.Draw} / {after.Supply}";
        body.AddChild(BoxSection.Row(
            "POWER", power, shown.Draw > shown.Supply ? ShellPalette.StateFault : null));

        // Compared as words, so a choice that leaves the bot over budget by less reads as the gain it is.
        var verdict = after is null || VerdictWords(after) == VerdictWords(now)
            ? VerdictWords(shown)
            : now.Verdict == Verdict.OverBudget && after.Verdict == Verdict.OverBudget
                ? $"{VerdictWords(now)} → BY {after.Draw - after.Supply}"
                : $"{VerdictWords(now)} → {VerdictWords(after)}";
        var line = Wrapped(verdict, ShellTheme.Micro);
        line.AddThemeColorOverride("font_color", VerdictText.Colour(shown.Verdict));
        body.AddChild(line);

        foreach (var (header, read) in StatFormat.Columns)
        {
            if (header == "POWER")
            {
                continue;
            }

            var before = read(now.Totals);
            var value = after is null || read(after.Totals) == before
                ? StatFormat.Reading(before)
                : $"{StatFormat.Reading(before)} → {StatFormat.Reading(read(after.Totals))}";
            body.AddChild(BoxSection.Row(header, value));
        }
    }

    private static string VerdictWords(Rollup rollup) =>
        rollup.Verdict == Verdict.OverBudget ? $"OVER BUDGET BY {rollup.Draw - rollup.Supply}" : VerdictText.Of(rollup.Verdict);

    /// <summary>
    /// What the part gives on its own, on one line naming only the stats it touches, signed as a
    /// contribution is (<see cref="StatFormat.Summary"/>), so a frame's and a fitting's read alike.
    /// </summary>
    private static void Part(VBoxContainer body, string caption, StatBlock stats)
    {
        body.AddChild(ShellTheme.Text(caption, ShellTheme.Caption));
        body.AddChild(Wrapped(StatFormat.Summary(stats), ShellTheme.Micro));
    }

    private static void Head(VBoxContainer body, string art, string label, bool wide)
    {
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        body.AddChild(head);

        head.AddChild(wide
            ? LineArtThumb.Create(art, new Vector2(96, 58), ShellPalette.Projection)
            : LineArtThumb.Create(art, FittingThumb, ShellPalette.Projection));

        var name = Wrapped(label, ShellTheme.Strong);
        name.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        head.AddChild(name);
    }

    /// <summary>
    /// CLEAR SOCKET's picture and name: a cross in a square the size of a fitting's thumbnail, and
    /// EMPTY SOCKET. Without it the action slot under it stood about 50px higher than a fitting's, and a
    /// pointer that set off for FIT met plain text where the button had been.
    /// </summary>
    private static void EmptyHead(VBoxContainer body)
    {
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        body.AddChild(head);

        var mark = new CenterContainer { CustomMinimumSize = new Vector2(FittingThumb, FittingThumb) };
        var cross = ShellTheme.Text("×", ShellTheme.Heading);
        cross.AddThemeColorOverride("font_color", ShellPalette.TextFaint);
        mark.AddChild(cross);
        head.AddChild(mark);

        var name = Wrapped("EMPTY SOCKET", ShellTheme.Strong);
        name.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        head.AddChild(name);
    }

    /// <summary>A fitting's thumbnail, square, in the statistics' head.</summary>
    private const int FittingThumb = 48;

    private void Cost(VBoxContainer body, IReadOnlyList<ItemCost> cost)
    {
        _detailCostLines = cost;
        _detailCost = new CostBox(_stock);
        body.AddChild(_detailCost);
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
