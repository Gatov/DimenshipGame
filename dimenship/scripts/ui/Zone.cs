using System;
using System.Linq;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A host for exactly one panel, with a header carrying the panel picker and a collapse control.
/// Panels cannot be dragged between zones — that was a deliberate scope decision.
/// </summary>
public sealed partial class Zone : VBoxContainer
{
    private readonly ZoneKind _kind;
    private readonly PanelRegistry _registry;
    private readonly ShellContext _context;
    private readonly bool _showPicker;

    private Label _title = null!;
    private MenuButton _picker = null!;
    private MarginContainer _host = null!;
    private PanelBase? _current;
    private WorldSnapshot? _lastSnapshot;

    /// <summary>
    /// The registry panel to put back when a lent panel is reclaimed, or null while nothing is lent.
    /// What <see cref="Show"/> records instead of mounting while a panel is lent.
    /// </summary>
    private PanelId? _underneath;

    private bool _lent;

    public Zone(ZoneKind kind, PanelRegistry registry, ShellContext context, bool showPicker = true)
    {
        _kind = kind;
        _registry = registry;
        _context = context;
        _showPicker = showPicker;
    }

    public event Action<PanelId>? PanelChosen;

    public PanelId? CurrentId => _current?.Id;

    /// <summary>
    /// The panel mounted now, for a caller that reads one of its readings (the demo asks the Missions
    /// panel whether a trip is featured). Read afresh each time and never held: <see cref="Show"/>
    /// frees the panel it replaces, and a held one would be a freed node after the next switch.
    /// </summary>
    public PanelBase? Current => _current;

    public override void _Ready()
    {
        AddThemeConstantOverride("separation", 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;

        // A zone without a picker is the centre, whose view the rail chooses, and the rail's active
        // tab already names it a few pixels above: a heading here said BASE GRAPH twice and spent a
        // row of the graph's height doing it. Hidden rather than not built, so _title still exists.
        var header = new HBoxContainer { Visible = _showPicker };
        header.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(header);

        // A heading, not a state: amber here put the warning colour on every panel on screen.
        _title = new Label
        {
            VerticalAlignment = VerticalAlignment.Center,
            ThemeTypeVariation = ShellTheme.Micro,
        };
        header.AddChild(_title);

        header.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill });

        // The glyph alone: the header already names the panel, and a picker that repeated the word
        // would spend the header's whole right side saying it twice.
        _picker = new MenuButton
        {
            Icon = IconSlot.Load("control", "chevron_down"),
            TooltipText = "CHANGE PANEL",
            Visible = _showPicker,
        };
        _picker.GetPopup().IdPressed += OnPickerIdPressed;
        header.AddChild(_picker);

        _host = new MarginContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        AddChild(_host);

        RebuildPicker();
    }

    /// <summary>
    /// Mounts the named panel, replacing whatever was there. While a panel is lent the name is only
    /// remembered, and mounted when the lent panel is reclaimed: the shell applies a saved layout
    /// centre first, so a centre view that lends on mount (Robotics) would otherwise have its panel
    /// replaced by the layout's a moment later.
    /// </summary>
    public void Show(PanelId id)
    {
        if (_lent)
        {
            _underneath = id;
            return;
        }

        Mount(_registry.Create(id) ?? Unknown(id));
    }

    /// <summary>
    /// Mounts a panel a centre view built itself, in place of the registry panel shown now, until
    /// <see cref="Reclaim"/>. The panel is never in the registry, so the picker cannot offer it and a
    /// saved layout cannot name it, and the picker is hidden while it is up, so the player cannot
    /// swap the zone out from under the view that lent it. Lending twice replaces the first lent
    /// panel and keeps the registry panel remembered by the first.
    /// </summary>
    public void Lend(PanelBase panel)
    {
        if (!_lent)
        {
            _underneath = _current?.Id;
            _lent = true;
        }

        Mount(panel);
        _picker.Visible = false;
    }

    /// <summary>Frees the lent panel and mounts again the registry panel it stood in for.</summary>
    public void Reclaim()
    {
        if (!_lent)
        {
            return;
        }

        _lent = false;
        _picker.Visible = _showPicker;

        var id = _underneath;
        _underneath = null;

        if (id is { } underneath)
        {
            Show(underneath);
        }
        else
        {
            Unmount();
        }
    }

    private PanelBase Unknown(PanelId id) =>
        new PlaceholderPanel(
            id,
            "Unknown panel",
            $"No panel is registered under '{id}'. The layout named it, but nothing builds it.",
            _kind,
            ShellPalette.StateFault);

    private void Unmount()
    {
        if (_current is not null)
        {
            _current.OnUnmount();
            _host.RemoveChild(_current);
            _current.QueueFree();
            _current = null;
        }

        _title.Text = string.Empty;
    }

    private void Mount(PanelBase panel)
    {
        Unmount();

        _current = panel;
        _host.AddChild(panel);
        panel.OnMount(_context);
        _title.Text = panel.Title.ToUpperInvariant();

        // A newly mounted panel would otherwise wait for the next _Process tick to see any data,
        // and _Process only delivers when the snapshot reference changes — which never happens
        // while the simulation is paused. Re-deliver whatever we last saw immediately so a panel
        // switch while paused does not leave the panel blank indefinitely.
        if (_lastSnapshot is not null)
        {
            panel.OnSnapshot(_lastSnapshot);
        }
    }

    public void Deliver(WorldSnapshot snapshot)
    {
        _lastSnapshot = snapshot;
        _current?.OnSnapshot(snapshot);
    }

    private void RebuildPicker()
    {
        var popup = _picker.GetPopup();
        popup.Clear();

        var options = _registry.OfKind(_kind).OrderBy(d => d.Title).ToList();
        for (var i = 0; i < options.Count; i++)
        {
            popup.AddItem(options[i].Title, i);
            popup.SetItemMetadata(i, options[i].Id.Value);
        }
    }

    private void OnPickerIdPressed(long id)
    {
        var popup = _picker.GetPopup();
        var index = popup.GetItemIndex((int)id);
        if (index < 0)
        {
            return;
        }

        var value = popup.GetItemMetadata(index).AsString();
        if (!string.IsNullOrEmpty(value))
        {
            PanelChosen?.Invoke(new PanelId(value));
        }
    }
}
