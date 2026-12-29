using System;
using System.Linq;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel;
using Dimenship.ShellModel.Computing;
using Dimenship.ShellModel.Inspector;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The vessel's computer in the inspector
/// (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 9, over
/// <c>docs/superpowers/specs/2026-12-26-central-computing-card-design.md</c>, Decisions 5 to 7): how busy it is and what it draws as tiles, the last
/// ten minutes as a chart, where the micro-cores go as rows, a sentence on what it is for, and a box a service with the button that service
/// has or will have.
/// <para>
/// A row is recycled by position and cannot hold a button, and a figure worth a tile is not one line among many, so only the three
/// shares are rows (<see cref="InspectorView.Tail"/>). Everything it says is <see cref="ComputingReport"/>'s; this draws it.
/// </para>
/// <para>
/// <b>A service that cannot be pressed has a disabled button, and one nothing answers has no handler.</b> The button is
/// there so the player sees what the machine will do. Whether it can be pressed, its state and the reason it cannot are
/// the report's, read on every refresh (trip simulation spec, Decision 11): Simulation is held until a trip has come
/// home from a rock field and while its micro-cores are not free, its SIMULATE opens the setup on the report's <c>Field</c>, the
/// latest, through <c>ShellActions.SimulationRequested</c>, and while one is open the same button is CLOSE SIMULATION,
/// <c>ShellActions.SimulationClosed</c>. Research's SCAN FOR SITES is a <see cref="StartScan"/> once the story has opened the scan, and is off only
/// while one is under way (<c>docs/superpowers/specs/2026-12-29-computer-scans-for-sites-design.md</c>, Decisions 2 and 9). A
/// service added to the table has a disabled button, whatever the report says, until it is given its press here, so no button here is ever
/// pressed to no effect.
/// </para>
/// </summary>
public sealed partial class ComputingSection : InspectorSection
{
    /// <summary>The chart's height on the panel, three times a row's: tall enough to read a bar's share off.</summary>
    private const int ChartHeight = 48;

    private readonly ShellContext _context;
    private readonly Tile _use;
    private readonly Tile _power;
    private readonly BusyChartView _chart;
    private readonly ServiceBox[] _services;

    /// <summary>
    /// How long the button is deaf after CLOSE SIMULATION, in milliseconds: longer than a double-click. It reads SIMULATE a frame after the
    /// press, so the second click would open the setup again and take back the micro-cores the first gave up.
    /// </summary>
    private const ulong DeafAfterClosingMs = 600;

    /// <summary>When the player last closed a simulation here, on the engine's clock, since the game's own may be paused.</summary>
    private ulong? _closedAtMs;

    /// <summary>The trip whose field SIMULATE opens on, as the last report had it (<c>ComputingReport.Field</c>).</summary>
    private MissionId? _field;

    /// <summary>Whether a simulation is open, as the last report had it: what the button then says is what it does.</summary>
    private bool _simulating;

    public ComputingSection(ShellContext context)
        : this(
            context,
            new Tile(ComputingReport.UseCaption, new StageIcon("status", "rate")),
            new Tile(ComputingReport.PowerCaption, new StageIcon("status", "energy")),
            new BusyChartView(ChartHeight),
            ComputingServices.All.Select(service => new ServiceBox(service)).ToArray())
    {
        foreach (var box in _services.Where(box => box.Command == SimulationWords.Simulate))
        {
            box.Pressed = () =>
            {
                if (_simulating)
                {
                    context.Actions.SimulationClosed();
                    _closedAtMs = Time.GetTicksMsec();
                }
                else if (_closedAtMs is not { } closed || Time.GetTicksMsec() - closed > DeafAfterClosingMs)
                {
                    context.Actions.SimulationRequested(_field);
                    return;
                }

                // A pressed button keeps the focus, and Space, which the player means for the pause, would press it again as SIMULATE.
                context.Actions.FocusReleased();
            };
        }

        foreach (var box in _services.Where(box => box.Command == ComputingServices.Research))
        {
            box.Pressed = () =>
            {
                // The answer is dropped because a refusal would have nothing to tell. The button is off while a scan is under way and before
                // there is a site to scan for, so only a second press before the next refresh is refused, and its scan has started.
                context.Actions.Execute(new StartScan());

                // As above: a short scan is over while the player still watches the panel, and Space would then start another.
                context.Actions.FocusReleased();
            };
        }
    }

    private ComputingSection(ShellContext context, Tile use, Tile power, BusyChartView chart, ServiceBox[] services)
        : base(
            between: [Tiles(use, power), chart],
            under:
            [
                Wrapped(ShellTheme.Prose, ComputingReport.Purpose),
                ShellTheme.Text(ComputingReport.ServicesHeading, ShellTheme.Note),
                Services(services),
            ])
    {
        _context = context;
        _use = use;
        _power = power;
        _chart = chart;
        _services = services;
    }

    public override void Refresh(WorldSnapshot snapshot, InspectorView view)
    {
        base.Refresh(snapshot, view);
        if (view.Computing is not { } report)
        {
            return;
        }

        _use.Set(report.CardUse, report.PanelUse, report.IsOver ? ShellPalette.StateWarn : ShellPalette.TextTitle);
        _power.Set(report.Power, ComputingReport.PowerUnit, ShellPalette.TextTitle);
        _chart.Show(_context.Parked.Get<BusyChart>());
        _field = report.Field;
        _simulating = report.SimulationOpen;

        // A vessel's services are the table's, in its order, so a box takes the report's entry at its own place.
        var services = report.Services;
        for (var i = 0; i < _services.Length && i < services.Count; i++)
        {
            _services[i].Show(services[i]);
        }
    }

    /// <summary>The two tiles side by side, sharing the panel's width, which is fixed: neither may ask for any.</summary>
    private static HBoxContainer Tiles(Tile use, Tile power)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        row.AddChild(use);
        row.AddChild(power);
        return row;
    }

    /// <summary>
    /// One box a service, in the table's order. The boxes are built once and never from a view, as every section's
    /// controls are: the services are the build's, and a box made again on a snapshot would drop a press in progress.
    /// </summary>
    private static VBoxContainer Services(ServiceBox[] services)
    {
        var list = new VBoxContainer();
        list.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        foreach (var service in services)
        {
            list.AddChild(service);
        }

        return list;
    }

    /// <summary>
    /// One service: its name and its state beside it, what it does, what it needs of the computer, its command, and under that what it has under
    /// way and what it last found. What never changes (the name and the icon) is set as it is built; the rest is shown again from the report on
    /// every refresh.
    /// <para>
    /// The last three lines come and go, so they stand under the command: above it, a press would push the button from under the pointer.
    /// One with nothing to say is hidden and takes no room, or a service that finds nothing would stand on empty lines.
    /// </para>
    /// </summary>
    private sealed partial class ServiceBox : PanelContainer
    {
        private readonly PanelContainer _chip;
        private readonly Label _state;
        private readonly Label _does;
        private readonly Label _needs;
        private readonly Button _command;
        private readonly Label _progress;
        private readonly Label _find;
        private readonly Label _findState;
        private readonly VBoxContainer _found;
        private ComputingService? _shown;

        /// <summary>Whether the chip was last drawn lit, or null before it was drawn.</summary>
        private bool? _lit;
        private Action? _pressed;

        public ServiceBox(ComputingService service)
        {
            Command = service.Command;
            AddThemeStyleboxOverride("panel", ShellTheme.Box());

            var column = new VBoxContainer();
            column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
            AddChild(column);

            var head = new HBoxContainer();
            head.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
            column.AddChild(head);
            head.AddChild(new IconSlot(service.Icon.Domain, service.Icon.Name, IconSlot.RowSize, ShellPalette.TextDim));

            var name = ShellTheme.Text(service.Label.ToUpperInvariant(), ShellTheme.Strong);
            name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            name.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            head.AddChild(name);

            // The service's state beside its name: the accent when it is ready or at work, the quiet chip when it is neither.
            _chip = new PanelContainer { SizeFlagsVertical = SizeFlags.ShrinkCenter };
            _state = new Label();
            _chip.AddChild(_state);
            head.AddChild(_chip);

            _does = Wrapped(ShellTheme.Prose, string.Empty);
            column.AddChild(_does);
            _needs = Wrapped(ShellTheme.Caption, string.Empty);
            column.AddChild(_needs);

            // The main command's look whether or not it can be pressed: a disabled command has no fill in any look, so
            // one that cannot reads as a place a command will be, and the same button fills the day it can.
            _command = new Button { Text = service.Command };
            ShellTheme.ApplyPrimary(_command);
            _command.Pressed += () => _pressed?.Invoke();
            column.AddChild(_command);

            _progress = Wrapped(ShellTheme.Caption, string.Empty);
            column.AddChild(_progress);

            // What was found and what it is still worth are one thing said in two lines, so they stand closer than the rest.
            _found = new VBoxContainer();
            _found.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
            column.AddChild(_found);
            _find = Wrapped(ShellTheme.Tag, string.Empty);
            _found.AddChild(_find);
            _findState = Wrapped(ShellTheme.Caption, string.Empty);
            _found.AddChild(_findState);

            Show(service);
        }

        /// <summary>The command's word in the table, by which the section knows which service a box is. The button's own may change.</summary>
        public string Command { get; }

        /// <summary>What the command does. A service nothing answers has none, and its button is never enabled.</summary>
        public Action? Pressed
        {
            set
            {
                _pressed = value;
                if (_shown is { } shown)
                {
                    _shown = null;
                    Show(shown);
                }
            }
        }

        public void Show(ComputingService service)
        {
            if (service == _shown)
            {
                return;
            }

            _shown = service;
            var can = service.CanPress && _pressed is not null;
            _does.Text = service.Does;
            _needs.Text = service.Needs;
            Say(_progress, service.Progress);
            Say(_find, service.Find);
            Say(_findState, service.FindState);

            // A container with nothing in sight is still a gap in the column.
            _found.Visible = _find.Visible || _findState.Visible;
            _command.Text = service.Command;
            _command.Disabled = !can;
            _command.TooltipText = can ? string.Empty : service.Tip ?? string.Empty;

            // Out of the Tab order while it does nothing: focus resting there would take Space from the pause.
            _command.FocusMode = can ? FocusModeEnum.All : FocusModeEnum.None;

            _state.Text = service.State;
            Light(service.IsLit);
        }

        /// <summary>
        /// The chip's look, set only when it changes: a time under the command is another service on nearly every snapshot, and each override
        /// makes the panel lay itself out again.
        /// </summary>
        private void Light(bool lit)
        {
            if (lit == _lit)
            {
                return;
            }

            _lit = lit;
            _chip.AddThemeStyleboxOverride("panel", ShellTheme.Chip(active: lit));
            _state.ThemeTypeVariation = lit ? ShellTheme.Micro : ShellTheme.Note;
            if (lit)
            {
                // Dark on the accent fill, as a main command's text is.
                ShellTheme.Tint(_state, ShellPalette.BgBase);
            }
            else
            {
                _state.RemoveThemeColorOverride("font_color");
            }
        }

        private static void Say(Label line, string text)
        {
            line.Text = text;
            line.Visible = text.Length > 0;
        }
    }

    /// <summary>A label that wraps and never asks for width, since the side zone is as wide as its content's minimum.</summary>
    private static Label Wrapped(string variation, string text) => new()
    {
        Text = text,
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
            column.AddChild(_number);

            _unit = ShellTheme.Text(string.Empty, ShellTheme.Caption);
            column.AddChild(_unit);
        }

        public void Set(string number, string unit, Color colour)
        {
            _number.Text = number;
            _unit.Text = unit;
            ShellTheme.Tint(_number, colour);
        }
    }
}
