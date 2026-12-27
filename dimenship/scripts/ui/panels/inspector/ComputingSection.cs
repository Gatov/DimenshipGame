using Dimenship.Core.Simulation;
using Dimenship.ShellModel;
using Dimenship.ShellModel.Computing;
using Dimenship.ShellModel.Inspector;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The vessel's computer in the inspector
/// (<c>docs/superpowers/specs/2026-12-26-central-computing-card-design.md</c>, Decisions 5 to 7): its two figures as
/// tiles, a sentence on what it is for, and a box a service with the button that service will have.
/// <para>
/// It has no rows. A row is recycled by position and cannot hold a button, and a figure worth a tile is not one line
/// among many. Everything it says is <see cref="ComputingReport"/>'s; this draws it.
/// </para>
/// <para>
/// <b>A service that cannot be pressed has a disabled button and no handler.</b> The button is there so the player sees
/// what the machine will do, and it cannot be pressed, so there is nothing to wire and nothing that could go unanswered.
/// The change that gives a service its press adds its handler to <c>ShellActions</c> and connects it here. Until then
/// the boxes are built from the table as a vessel with nothing to fly reads it (<see cref="ComputingServices.BeforeAnyField"/>),
/// in which no service can be pressed.
/// </para>
/// </summary>
public sealed partial class ComputingSection : InspectorSection
{
    private readonly Tile _compute;
    private readonly Tile _power;
    private readonly Label _purpose;

    public ComputingSection()
        : this(
            new Tile(ComputingReport.ComputeCaption, new StageIcon("status", "rate")),
            new Tile(ComputingReport.PowerCaption, new StageIcon("status", "energy")),
            Wrapped(ShellTheme.Prose))
    {
    }

    private ComputingSection(Tile compute, Tile power, Label purpose)
        : base(under: [Tiles(compute, power), purpose, ShellTheme.Text(ComputingReport.ServicesHeading, ShellTheme.Note), Services()])
    {
        _compute = compute;
        _power = power;
        _purpose = purpose;
    }

    public override void Refresh(WorldSnapshot snapshot, InspectorView view)
    {
        base.Refresh(snapshot, view);
        if (view.Computing is not { } report)
        {
            return;
        }

        _compute.Set(report.Compute, report.ComputeUnit);
        _power.Set(report.Power, report.PowerUnit);
        _purpose.Text = report.Purpose;
    }

    /// <summary>The two tiles side by side, sharing the panel's width, which is fixed: neither may ask for any.</summary>
    private static HBoxContainer Tiles(Tile compute, Tile power)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        row.AddChild(compute);
        row.AddChild(power);
        return row;
    }

    /// <summary>
    /// One box a service, in the table's order. Built once from the table and never from a view, as every section's
    /// controls are: the services are the build's, and a box made again on a snapshot would drop a press in progress.
    /// The table read is the one in which Simulation is held, since nothing here answers its press yet: a live button
    /// that did nothing would teach the player that buttons here do nothing.
    /// </summary>
    private static VBoxContainer Services()
    {
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        foreach (var service in ComputingServices.BeforeAnyField)
        {
            list.AddChild(ServiceBox(service));
        }

        return list;
    }

    private static PanelContainer ServiceBox(ComputingService service)
    {
        var box = new PanelContainer();
        box.AddThemeStyleboxOverride("panel", ShellTheme.Box());

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        box.AddChild(column);

        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        column.AddChild(head);
        head.AddChild(new IconSlot(service.Icon.Domain, service.Icon.Name, IconSlot.RowSize, ShellPalette.TextDim));

        var name = ShellTheme.Text(service.Label.ToUpperInvariant(), ShellTheme.Strong);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        head.AddChild(name);
        head.AddChild(StateChip(service));

        var does = Wrapped(ShellTheme.Prose);
        does.Text = service.Does;
        column.AddChild(does);

        // The main command's look whether or not it can be pressed: a disabled command has no fill in any look, so one
        // that cannot reads as a place a command will be, and the same button fills the day it can.
        var command = new Button { Text = service.Command, Disabled = !service.CanPress };
        ShellTheme.ApplyPrimary(command);
        if (!service.CanPress)
        {
            command.TooltipText = service.Tip ?? string.Empty;

            // Out of the Tab order: focus resting on a button that does nothing would take Space from the pause.
            command.FocusMode = FocusModeEnum.None;
        }

        column.AddChild(command);
        return box;
    }

    /// <summary>The service's state beside its name: the accent when it is ready, the quiet chip when it is not.</summary>
    private static PanelContainer StateChip(ComputingService service)
    {
        var chip = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        chip.AddThemeStyleboxOverride("panel", ShellTheme.Chip(active: service.CanPress));

        var state = ShellTheme.Text(service.State, service.CanPress ? ShellTheme.Micro : ShellTheme.Note);
        if (service.CanPress)
        {
            // Dark on the accent fill, as a main command's text is.
            ShellTheme.Tint(state, ShellPalette.BgBase);
        }

        chip.AddChild(state);
        return chip;
    }

    /// <summary>A label that wraps and never asks for width, since the side zone is as wide as its content's minimum.</summary>
    private static Label Wrapped(string variation) => new()
    {
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        ThemeTypeVariation = variation,
    };

    /// <summary>One figure: what it is, the number large, and its unit under it.</summary>
    private sealed partial class Tile : PanelContainer
    {
        private readonly Label _number;
        private readonly Label _unit;

        public Tile(string caption, StageIcon icon)
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill;
            AddThemeStyleboxOverride("panel", ShellTheme.Tile());

            var column = new VBoxContainer();
            column.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
            AddChild(column);

            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
            column.AddChild(head);
            head.AddChild(new IconSlot(icon.Domain, icon.Name, IconSlot.RowSize, ShellPalette.TextDim));
            head.AddChild(ShellTheme.Text(caption, ShellTheme.Caption));

            // A reading, so the fixed-width face; its size and colour are overrides because a label carries one variation.
            _number = new Label
            {
                ThemeTypeVariation = ShellTheme.Value,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            };
            _number.AddThemeFontSizeOverride("font_size", ShellPalette.FontNumeric);
            _number.AddThemeColorOverride("font_color", ShellPalette.TextTitle);
            column.AddChild(_number);

            _unit = ShellTheme.Text(string.Empty, ShellTheme.Caption);
            column.AddChild(_unit);
        }

        public void Set(string number, string unit)
        {
            _number.Text = number;
            _unit.Text = unit;
        }
    }
}
