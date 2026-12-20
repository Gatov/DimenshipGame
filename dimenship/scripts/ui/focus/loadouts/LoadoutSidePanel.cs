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
/// and under it AVAILABLE FRAMES, the frames the template could be built on, listed as a socket's
/// fittings are; it replaced the CHANGE FRAME popover. A list of every fitted fitting was tried there
/// and dropped: the stage already shows each socket's fitting in its box. With a socket selected the
/// overview is hidden and
/// the panel has two sections: on top what is fitted there now (its readings, its build cost against
/// the vessel's stock and its note), and under it every fitting the socket accepts, then
/// <c>CLEAR SOCKET</c>, each with the change choosing it would make. Pressing one fits it through the
/// view's own choice, so it is one undo step; hovering one previews it through the view's copy-only
/// preview, as the popover this replaces did.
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
/// width: names, stat changes and notes wrap, and the column
/// scrolls vertically. A recipe-bound bot's candidates are listed for reading, disabled, under the
/// locked caption, because the factory's recipe fixes its fittings and ASSEMBLE builds that recipe.
/// </para>
/// </summary>
public sealed partial class LoadoutSidePanel : PanelBase
{
    /// <summary>Never registered: it exists for <see cref="PanelBase.Id"/> and nothing else.</summary>
    private static readonly PanelId LentId = new("robotics_fittings");

    private const string LockedCaption = "FACTORY RECIPE · LOCKED";

    private readonly VesselStock _stock;

    private VBoxContainer _column = null!;
    private VBoxContainer _summaryHost = null!;
    private CostBox? _equippedCost;
    private IReadOnlyList<ItemCost> _equippedCostLines = Array.Empty<ItemCost>();

    /// <summary>
    /// What the rows were last built from. The template is mutated in place, so its reference says
    /// nothing; a refresh per snapshot that rebuilt the rows regardless would take the hover and the
    /// focus from the row under the player's pointer, as <see cref="FittingPicker.Refresh"/> notes.
    /// </summary>
    private string? _shown;

    public LoadoutSidePanel(VesselStock stock) => _stock = stock;

    public override PanelId Id => LentId;

    public override string Title => "Loadout";

    /// <summary>A frame was pressed in the overview's AVAILABLE FRAMES.</summary>
    public Action<FrameDef>? FrameChosen { get; set; }

    /// <summary>OVERVIEW was pressed: back to the template's overview.</summary>
    public Action? BackRequested { get; set; }

    /// <summary>A candidate was pressed: the fitting's id, or null for <c>CLEAR SOCKET</c>.</summary>
    public Action<string?>? FittingChosen { get; set; }

    /// <summary>A candidate was hovered or focused: the fitting's id, or null for <c>CLEAR SOCKET</c>.</summary>
    public Action<string?>? Previewed { get; set; }

    public Action? PreviewCleared { get; set; }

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

        // The overview, shown only while no socket is selected.
        _summaryHost = new VBoxContainer();
        sections.AddChild(_summaryHost);

        // A selected socket's two sections.
        _column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        sections.AddChild(_column);
    }

    /// <summary>
    /// Puts the view's <see cref="LoadoutStrip"/> in the panel, as the overview shown while no socket is selected. The view
    /// builds it in its own <c>_Ready</c>, before this panel exists, and keeps refreshing it; the panel
    /// only hosts it, and frees it with itself when the zone reclaims it.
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
    /// Shows <paramref name="template"/> with <paramref name="socket"/> selected, or only the overview
    /// for a socket below zero. The rows are rebuilt only when what they say has changed; the equipped
    /// fitting's cost is compared with the stock again on every call, because the stock moves under it.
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
            socket = -1;
        }

        _summaryHost.Visible = socket < 0;

        var shown = $"{template.FrameId}|{string.Join(",", template.Fitted.Select(f => f ?? "-"))}|{socket}|{template.RecipeBound}";

        if (shown != _shown)
        {
            _shown = shown;
            ShellTheme.Clear(_column);
            _equippedCost = null;

            if (socket >= 0)
            {
                Socket(frame, template, socket);
            }
            else
            {
                Frames(frame, template);
            }
        }

        _equippedCost?.Refresh(_equippedCostLines, null);
    }

    /// <summary>
    /// What a socket's picker lists: every fitting of its kind, then <c>CLEAR SOCKET</c>, disabled and
    /// marked <c>ALREADY EMPTY</c> on an empty socket. Each subline is what choosing the row would
    /// change against what is fitted now. Compatibility is the catalog's
    /// (<see cref="LoadoutCatalog.OfKind"/>), so there is no incompatible row to list and explain. A
    /// locked template's rows are all disabled, its fitted one still marked.
    /// </summary>
    public static IReadOnlyList<PickerChoice> SocketChoices(SocketDef socket, string? fitted, bool locked)
    {
        var current = LoadoutCatalog.Fitting(fitted);
        var baseline = current?.Delta ?? default;

        var choices = LoadoutCatalog.OfKind(socket.Kind)
            .Select(fitting => new PickerChoice(
                fitting.Label,
                StatFormat.Change(fitting.Delta - baseline),
                LoadoutCatalog.FittingArtPath(fitting.Id),
                Enabled: !locked,
                Note: null,
                Chip: fitting.Id == fitted ? "FITTED" : null,
                Current: fitting.Id == fitted))
            .ToList();

        choices.Add(new PickerChoice(
            "CLEAR SOCKET",
            StatFormat.Change(default(StatBlock) - baseline),
            Art: null,
            Enabled: !locked && fitted is not null,
            Note: null,
            Chip: fitted is null ? "ALREADY EMPTY" : null,
            Current: false));

        return choices;
    }

    /// <summary>
    /// The overview's second section, under the summary: every frame the template could be built on,
    /// as a socket's candidates are listed, the current one marked. Each row says how many sockets the
    /// frame has and what a swap to it would keep and drop (<see cref="CarryOverLine"/>), then the
    /// frame's note, so the cost of a swap is read before it is made. A recipe-bound bot's rows are
    /// disabled under the locked caption. There is no preview on the strip: a frame swap changes every
    /// socket at once, and the carry-over line is the reading the old chooser gave for it too.
    /// </summary>
    private void Frames(FrameDef current, LoadoutDraft template)
    {
        var available = BoxSection.Create("Available frames", out var rows);
        _column.AddChild(available);

        if (template.RecipeBound)
        {
            rows.AddChild(Wrapped(LockedCaption, ShellTheme.Caption));
        }

        foreach (var frame in LoadoutCatalog.Frames)
        {
            var isCurrent = frame.Id == current.Id;
            var sockets = $"{frame.Sockets.Count} SOCKETS";
            var carry = isCurrent ? sockets : $"{sockets} · {CarryOverLine(current, template.Fitted, frame)}";

            var choice = new PickerChoice(
                frame.Label,
                $"{carry}\n{frame.Note}",
                LoadoutCatalog.FrameArtPath(frame.Id),
                Enabled: !template.RecipeBound,
                Note: null,
                Chip: isCurrent ? "CURRENT" : null,
                Current: isCurrent);

            var chosen = frame;
            rows.AddChild(new PickerRow(choice, sublineOnHover: false, glass: false, wrap: true, wide: true)
            {
                Chosen = () => Later(() => FrameChosen?.Invoke(chosen)),
            });
        }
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

    private void Socket(FrameDef frame, LoadoutDraft template, int socket)
    {
        var def = frame.Sockets[socket];
        var fitted = socket < template.Fitted.Count ? template.Fitted[socket] : null;
        var fitting = LoadoutCatalog.Fitting(fitted);

        var back = new Button
        {
            Text = "← OVERVIEW",
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
        };
        ShellTheme.ApplyGlass(back);
        back.Pressed += () => Later(() => BackRequested?.Invoke());
        _column.AddChild(back);

        _column.AddChild(Wrapped($"{LoadoutCatalog.Label(def.Kind).ToUpperInvariant()} SOCKET", ShellTheme.Caption));

        _column.AddChild(Equipped(fitting));

        var available = BoxSection.Create("Available for this socket", out var rows);
        _column.AddChild(available);

        // Listed for reading, every row disabled: the recipe fixes a factory bot's fittings.
        if (template.RecipeBound)
        {
            rows.AddChild(Wrapped(LockedCaption, ShellTheme.Caption));
        }

        var fittings = LoadoutCatalog.OfKind(def.Kind).Select(f => (string?)f.Id).Append(null).ToList();
        var choices = SocketChoices(def, fitted, template.RecipeBound);

        for (var i = 0; i < choices.Count; i++)
        {
            var id = fittings[i];
            rows.AddChild(new PickerRow(choices[i], sublineOnHover: false, glass: false, wrap: true)
            {
                Chosen = () => Later(() => FittingChosen?.Invoke(id)),
                Previewed = () => Previewed?.Invoke(id),
                Left = () => PreviewCleared?.Invoke(),
            });
        }
    }

    /// <summary>
    /// The top section: the fitted fitting's picture and name, each of its six readings as the change
    /// it makes to the frame, its build cost against the vessel's stock, and its note.
    /// </summary>
    private Control Equipped(FittingDef? fitting)
    {
        var box = BoxSection.Create("Equipped", out var body);

        if (fitting is null)
        {
            body.AddChild(Wrapped("EMPTY SOCKET — NOTHING FITTED", ShellTheme.Note));
            _equippedCostLines = Array.Empty<ItemCost>();
            return box;
        }

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        body.AddChild(head);

        head.AddChild(LineArtThumb.Create(LoadoutCatalog.FittingArtPath(fitting.Id), 48, ShellPalette.Projection));

        var name = Wrapped(fitting.Label, ShellTheme.Strong);
        name.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        head.AddChild(name);

        foreach (var (header, read) in StatFormat.Columns)
        {
            body.AddChild(BoxSection.Row(header, StatFormat.Signed(read(fitting.Delta))));
        }

        _equippedCostLines = fitting.Cost;
        _equippedCost = new CostBox(_stock);
        body.AddChild(_equippedCost);

        var note = Wrapped(fitting.Note, ShellTheme.Prose);
        body.AddChild(note);

        return box;
    }

    /// <summary>
    /// Runs a press's consequence once input handling is over. Every press here changes what the
    /// panel lists, so acted on at once it would remove the row being pressed from the tree inside
    /// its own input handler, and the hover it loses there would clear a preview in the middle of the
    /// refresh the press started.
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
