using System.Collections.Generic;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Inspector;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Everything about whatever is selected in the focus view. <see cref="InspectorModel"/> answers what that is; the panel
/// draws the heading and hands the rest to the <see cref="InspectorSection"/> of its subject. It chooses the section and
/// knows nothing else about it, so a new kind of subject is a section and a case of the model, and no branch here.
/// </summary>
public sealed partial class FacilityInspectorPanel : PanelBase
{
    private readonly Dictionary<InspectorSubject, InspectorSection> _sections = new();

    // Set by the mount, which a zone makes before it delivers a snapshot.
    private ShellContext _context = null!;
    private InspectorModel _model = null!;
    private VBoxContainer _column = null!;
    private IconSlot _icon = null!;
    private Label _title = null!;
    private Label _subtitle = null!;

    /// <summary>The selection the sections' armed presses, open cards and refusals belong to. A different one resets them.</summary>
    private string? _shownFor;

    public override PanelId Id => ShellRoot.FacilityInspectorId;

    public override string Title => "Facility Inspector";

    /// <summary>
    /// The sections are made here and not in <see cref="_Ready"/>, because their controls send commands and the context
    /// they send through arrives after it (<c>Zone.Show</c> adds the panel, then mounts it).
    /// </summary>
    public override void OnMount(ShellContext context)
    {
        _context = context;
        if (_sections.Count > 0)
        {
            return;
        }

        _model = new InspectorModel(context.Catalog, context.Scenario, context.PlanOrder);
        _sections[InspectorSubject.Orders] = new OrdersSection(context);
        _sections[InspectorSubject.Slot] = new SlotSection(context);
        _sections[InspectorSubject.Pad] = new PadSection(context);
        _sections[InspectorSubject.Room] = new RoomSection(context);
        _sections[InspectorSubject.MainHold] = new MainHoldSection(context);
        _sections[InspectorSubject.Readings] = new InspectorSection();
        _sections[InspectorSubject.Computing] = new ComputingSection(context);
        foreach (var section in _sections.Values)
        {
            _column.AddChild(section);
        }
    }

    public override void _Ready()
    {
        // A room's queue, program and time above its storage stand taller than a 1080-line screen, and a panel as
        // tall as its content would push the console under it off the window. So the column scrolls, vertically only,
        // and nothing in it may ask for width.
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

        var column = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        gutter.AddChild(column);
        _column = column;

        // The header is built like a node card's: the same icon at the same size beside the same
        // title, so the selected thing looks like the thing that was clicked on the graph.
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        column.AddChild(head);

        _icon = new IconSlot(IconSlot.CardSize, ShellPalette.TextDim);
        head.AddChild(_icon);

        var heading = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        heading.AddThemeConstantOverride("separation", 0);
        head.AddChild(heading);

        // Every label here wraps rather than widening the panel: the side zone is as wide as its content's minimum,
        // so a long name would move the graph beside it from one selection to the next (ShellRoot.InspectorWidth).
        _title = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _title.AddThemeColorOverride("font_color", ShellPalette.TextPrimary);
        _title.AddThemeFontSizeOverride("font_size", ShellPalette.FontHeading);
        heading.AddChild(_title);

        _subtitle = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _subtitle.ThemeTypeVariation = ShellTheme.Note;
        heading.AddChild(_subtitle);
    }

    public override void OnSnapshot(WorldSnapshot snapshot)
    {
        var selection = _context.CurrentSelection;
        if (selection?.Id != _shownFor)
        {
            _shownFor = selection?.Id;
            foreach (var section in _sections.Values)
            {
                section.Reset();
            }
        }

        var view = _model.For(snapshot, selection, _context.Verbose);
        _title.Text = view.Title.ToUpperInvariant();
        _subtitle.Text = view.Subtitle;
        if (view.Icon is { } icon)
        {
            _icon.SetIcon(icon.Domain, icon.Name);
        }
        else
        {
            _icon.Clear();
        }

        _sections[view.Subject].Refresh(snapshot, view);
        foreach (var (subject, section) in _sections)
        {
            var show = subject == view.Subject;
            if (section.Visible && !show)
            {
                section.Reset();
            }

            section.Visible = show;
        }
    }
}
