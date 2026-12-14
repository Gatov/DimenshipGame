using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The launch holoscreen (<c>docs/superpowers/specs/2026-12-13-launch-holoscreen-design.md</c>,
/// Decisions 3, 5 and 6; direction C, <c>docs/mockups/launch-holoscreen/</c>): the flight plan of one
/// Launch Pad on the projector glass. The mission type, the site and the hangar's bots down a rail on
/// the left; the craft with its bays, the route and the site in the middle
/// (<see cref="FlightPlanStage"/>); the trip along the foot; CANCEL and CONFIRM LAUNCH.
/// <para>
/// It renders <see cref="LaunchComposer"/>, as <c>OperationsFocus</c> renders the Operations
/// composer: a press sets the composer's state, and the screen draws what the composer then says. It
/// adds no launch rule of its own (the spec's anti-goal). CONFIRM LAUNCH is enabled exactly while the
/// composer has a command, issues it through <see cref="ShellActions.Execute"/>, and a refusal is the
/// kernel's, worded by <see cref="Labels.Refusal"/>. Accepted, the screen closes, and the craft is in
/// the Missions panel preparing.
/// </para>
/// <para>
/// The composer is built afresh on each opening and refreshed on every snapshot, so a bot that
/// leaves the hangar while the screen is open (the other pad launched it) empties the bay and takes
/// the command away, and CONFIRM cannot launch a stale crew. <see cref="LaunchComposer.Sites"/>,
/// <see cref="LaunchComposer.Bays"/> and <see cref="LaunchComposer.Stock"/> are worked out on each
/// read, so each is read once per refresh and never per frame.
/// </para>
/// <para>
/// Modal, as the campaign intro is: a <see cref="Control"/> over the shell, never a
/// <see cref="Window"/> (the frost samples <c>SCREEN_UV</c>), with the accelerators held while it is
/// up, by the caller, which this releases by raising <see cref="Closed"/>. It does not pause the
/// vessel; the spec asks only that it hold the keys. It rises on a <see cref="GlassSlab"/> at
/// <see cref="GlassPace.Later"/>, and any key or mouse press during the rise finishes it and is spent
/// there, the presenter's keys excepted; with reduce motion on it opens whole. Space does nothing
/// while it is up, which a focused button would otherwise take as a press. Esc closes the bay
/// picker when one is open, and the screen otherwise, as CANCEL does.
/// </para>
/// <para>
/// <b>The content stays hidden while the glass rises</b>, and not merely transparent: the craft, the
/// thumbnails and the site are drawn through the projection shader, which writes its own colour and
/// ignores a modulate, so a transparent panel would still show them floating on the rising slab.
/// </para>
/// </summary>
public sealed partial class LaunchHoloscreen : Control
{
    /// <summary>The glass's widest, in pixels: past it the flight plan's parts drift apart.</summary>
    private const float MaxWidth = 1280f;

    /// <summary>
    /// The glass's width over its height, at most: the mockup's proportion, a little wider than 16:9
    /// gives up, because the flight plan is a row of craft, route and site under a header and over a
    /// readout, and at 16:9 on a short window the boxes of the two bays no longer cleared each other.
    /// </summary>
    private const float Aspect = 1.6f;

    /// <summary>The left rail's width: the type and site buttons and the hangar's rows.</summary>
    private const float RailWidth = 196f;

    private const int ThumbSize = 32;

    /// <summary>Each bot's frame, found once: the presets are rebuilt by every call to the library.</summary>
    private static readonly Dictionary<ItemId, FrameDef?> BotFrames = new();

    private readonly ShellContext _context;
    private readonly ExecutorId _pad;
    private readonly Control _frame;
    private readonly bool _whole;
    private readonly LaunchComposer _composer;
    private readonly string _padName;
    private readonly long? _craftHold;

    private ColorRect _scrim = null!;
    private GlassSlab _slab = null!;
    private PanelContainer _panel = null!;
    private VBoxContainer _column = null!;
    private Control[][] _rows = null!;

    private Label _kicker = null!;
    private Label _clock = null!;
    private Label _headline = null!;
    private VBoxContainer _kindList = null!;
    private Label _siteCaption = null!;
    private VBoxContainer _siteList = null!;
    private VBoxContainer _stockList = null!;
    private FlightPlanStage _stage = null!;
    private Label _tripTotal = null!;
    private Label _tripLine = null!;
    private Label _tripFast = null!;
    private TripBar _tripBar = null!;
    private Label _note = null!;
    private Label _refusal = null!;
    private Button _cancel = null!;
    private Button _confirm = null!;

    private readonly List<(MissionKind Kind, Button Button)> _kindButtons = new();
    private readonly List<(StratumId Site, Button Button)> _siteButtons = new();
    private MissionKind? _shownKind;
    private IReadOnlyList<HangarBot> _shownStock = Array.Empty<HangarBot>();
    private ItemId? _shownAboard;

    private IReadOnlyList<LaunchBay> _bays = Array.Empty<LaunchBay>();
    private IReadOnlyList<HangarBot> _stock = Array.Empty<HangarBot>();
    private WorldSnapshot? _snapshot;
    private FittingPicker? _picker;

    private long _elapsedMs;
    private bool _revealing = true;
    private bool _closed;

    /// <param name="context">The shell's surface: the command door the launch goes through.</param>
    /// <param name="pad">The Launch Pad the screen launches from, which its title names.</param>
    /// <param name="frame">The control to centre on and fit inside.</param>
    /// <param name="whole">Opens with the reveal already over: the player turned decorative motion down.</param>
    public LaunchHoloscreen(ShellContext context, ExecutorId pad, Control frame, bool whole)
    {
        _context = context;
        _pad = pad;
        _frame = frame;
        _whole = whole;
        Name = "LaunchHoloscreen";

        var scenario = ShellLaunch.Scenario ?? ShellContent.DefaultVessel;
        _composer = new LaunchComposer(ShellContent.Catalog, scenario, pad);
        _padName = $"PAD {MissionMonitorModel.PadsOf(ShellContent.Catalog, scenario).ToList().IndexOf(pad) + 1}";
        var archetype = scenario.Facilities.Single(f => f.Id == pad).Archetype;
        _craftHold = ShellContent.Catalog.Facility(archetype)?.CraftHold;
    }

    /// <summary>The screen has gone: CANCEL, Esc, a launch or the caller. The caller gives the keyboard back.</summary>
    public event Action? Closed;

    public override void _Ready()
    {
        // Anchors and offsets both, as the intro does: SetAnchorsPreset alone keeps the new control's
        // empty rect, and a scrim of no size dims nothing.
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        // Stop: the vessel behind is not for clicking while the screen is up.
        _scrim = new ColorRect { Color = ShellPalette.BgScrim, MouseFilter = MouseFilterEnum.Stop };
        _scrim.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_scrim);

        if (ShellBackdrop.CreateFrostMaterial() is { } scrimFrost)
        {
            _scrim.AddChild(new FrostPane(_scrim)
            {
                Name = "FrostPane",
                Material = scrimFrost,
                Radius = 0,
                ShowBehindParent = true,
                Modulate = ShellPalette.ScrimFrostModulate,
            });
        }

        _slab = new GlassSlab();
        AddChild(_slab);

        _panel = new PanelContainer { MouseFilter = MouseFilterEnum.Stop };
        _panel.AddThemeStyleboxOverride("panel", ShellTheme.Projector());
        _panel.Draw += () => ProjectorGlass.Draw(_panel, new Rect2(Vector2.Zero, _panel.Size));
        AddChild(_panel);

        _column = new VBoxContainer();
        _column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        _panel.AddChild(_column);

        var header = BuildHeader();
        var middle = BuildMiddle();
        var trip = BuildTrip();
        var commands = BuildCommands();

        _rows = new[] { header, new Control[] { middle }, new Control[] { trip }, new Control[] { commands } };

        _frame.ItemRectChanged += Place;
        Place();

        if (_whole)
        {
            _elapsedMs = Total;
        }

        Drive();
    }

    public override void _ExitTree() => _frame.ItemRectChanged -= Place;

    private static long Total => GlassMotion.Total(GlassPace.Later, hasArt: false);

    /// <summary>
    /// Refreshes the composer against <paramref name="snapshot"/> and draws what it says: the
    /// shell's per-snapshot delivery, and the first one as the screen opens.
    /// </summary>
    public void Deliver(WorldSnapshot snapshot)
    {
        _snapshot = snapshot;
        _composer.Refresh(snapshot);
        Render();
    }

    /// <summary>Closes the screen: CANCEL, Esc, an accepted launch, or a presenter jump leaving this world.</summary>
    public void Close()
    {
        if (_closed)
        {
            return;
        }

        _closed = true;
        Closed?.Invoke();
        QueueFree();
    }

    /// <summary>
    /// Finishes a reveal on any press, ahead of the GUI, except the presenter's keys, which pass to
    /// the shell untouched. Once whole, Space is swallowed (a focused button would take it as a press,
    /// and the accelerators it would otherwise reach are held), and Esc closes the picker or the
    /// screen. An echo is not a press, so a held key finishes a reveal once and does not then reach a
    /// button through its repeats.
    /// </summary>
    public override void _Input(InputEvent @event)
    {
        if (_closed)
        {
            return;
        }

        if (_revealing && Skips(@event))
        {
            GetViewport().SetInputAsHandled();
            _elapsedMs = Total;
            Drive();
            return;
        }

        if (@event is not InputEventKey { Pressed: true } key)
        {
            return;
        }

        if (key.Keycode == Key.Space)
        {
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode == Key.Escape && !key.Echo)
        {
            GetViewport().SetInputAsHandled();
            if (PickerOpen)
            {
                _picker!.Close();
            }
            else
            {
                Close();
            }
        }
    }

    private static bool Skips(InputEvent @event) => @event switch
    {
        InputEventKey { Pressed: true, Echo: false } key when ShellActions.IsPresenterKey(key.Keycode) => false,
        InputEventKey { Pressed: true, Echo: false } => true,
        InputEventMouseButton { Pressed: true } => true,
        _ => false,
    };

    /// <summary>
    /// Per frame while it reveals, and placed every frame: the panel is laid out the frame after it is
    /// built, and a window resized under the screen moves the centre column it stands on.
    /// </summary>
    public override void _Process(double delta)
    {
        if (_closed)
        {
            return;
        }

        if (_revealing)
        {
            _elapsedMs += FrameClock.StepMs(delta);
            Drive();
        }

        Place();
    }

    /// <summary>
    /// Draws the reveal at <see cref="_elapsedMs"/>: the scrim dims as the glass rises, the slab stands
    /// in for the panel until it settles, and then the rows flicker on top to bottom.
    /// </summary>
    private void Drive()
    {
        var moment = GlassMotion.At(GlassPace.Later, hasArt: false, _elapsedMs);
        var rising = moment.Stage == GlassStage.Rising;

        _scrim.Modulate = new Color(Colors.White, moment.RisePermille / 1000f);
        _panel.Modulate = rising ? Colors.Transparent : Colors.White;
        DemoOverlay.SetShown(_column, !rising);

        var target = _panel.GetGlobalRect();
        target.Position -= GlobalPosition;
        _slab.Place(target, 0, moment.RisePermille);

        for (var row = 0; row < _rows.Length; row++)
        {
            var on = GlassMotion.FlickerOn(moment.FlickerPermille, row, _rows.Length);
            foreach (var control in _rows[row])
            {
                control.Modulate = on ? Colors.White : Colors.Transparent;
            }
        }

        var was = _revealing;
        _revealing = moment.Stage != GlassStage.Settled;
        if (was && !_revealing)
        {
            FocusDefault();
        }
    }

    /// <summary>
    /// Sizes the glass to the centre column, less its inset and the emitter's reach, at no wider than
    /// <see cref="Aspect"/> and <see cref="MaxWidth"/>, and centres it with its emitter. Content that
    /// needs more height than that grows the glass rather than clip.
    /// </summary>
    private void Place()
    {
        var frame = _frame.GetGlobalRect();
        var room = frame.Size.Y - (2 * ShellPalette.Space2Xl) - ProjectorGlass.EmitterReach;
        var width = Mathf.Min(frame.Size.X - (2 * ShellPalette.Space2Xl), MaxWidth);
        var height = Mathf.Min(room, width / Aspect);

        _panel.CustomMinimumSize = new Vector2(width, height);
        _panel.ResetSize();

        var free = frame.Size - _panel.Size - new Vector2(0, ProjectorGlass.EmitterReach);
        var corner = frame.Position + new Vector2(free.X / 2, Mathf.Max(ShellPalette.Space2Xl, free.Y / 2));
        _panel.Position = corner - GlobalPosition;
    }

    private Control[] BuildHeader()
    {
        var kickerRow = new HBoxContainer();
        kickerRow.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        _column.AddChild(kickerRow);

        _kicker = ShellTheme.Text(_composer.Title, ShellTheme.Caption);
        _kicker.AddThemeColorOverride("font_color", ShellPalette.Projection);
        _kicker.AddThemeFontSizeOverride("font_size", ShellPalette.FontBody);
        kickerRow.AddChild(_kicker);
        kickerRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });

        // A reading in the fixed-width face, so the seconds cannot jitter the line; the caption's
        // colour and size as overrides, because a label carries one variation.
        _clock = ShellTheme.Text("", ShellTheme.Value);
        _clock.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        _clock.AddThemeFontSizeOverride("font_size", ShellPalette.FontBody);
        kickerRow.AddChild(_clock);

        _headline = ShellTheme.Text("", ShellTheme.Headline);
        _column.AddChild(_headline);

        var rule = new ColorRect
        {
            Color = ShellPalette.ProjectionGuide,
            CustomMinimumSize = new Vector2(0, 1),
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _column.AddChild(rule);

        return new Control[] { kickerRow, _headline, rule };
    }

    private Control BuildMiddle()
    {
        var middle = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        middle.AddThemeConstantOverride("separation", ShellPalette.Space2Xl);
        _column.AddChild(middle);

        var rail = new VBoxContainer { CustomMinimumSize = new Vector2(RailWidth, 0) };
        rail.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        middle.AddChild(rail);

        rail.AddChild(RailCaption("MISSION"));
        _kindList = new VBoxContainer();
        _kindList.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        rail.AddChild(_kindList);

        foreach (var kind in _composer.Kinds)
        {
            var button = RailButton(kind.ToString().ToUpperInvariant());
            button.Pressed += () => ChooseKind(kind);
            _kindList.AddChild(button);
            _kindButtons.Add((kind, button));
        }

        rail.AddChild(Spacer());
        _siteCaption = RailCaption("SITE");
        rail.AddChild(_siteCaption);
        _siteList = new VBoxContainer();
        _siteList.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        rail.AddChild(_siteList);

        rail.AddChild(Spacer());
        rail.AddChild(RailCaption("IN HANGAR"));
        _stockList = new VBoxContainer();
        _stockList.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        rail.AddChild(_stockList);

        _stage = new FlightPlanStage { BayChosen = OpenPicker };
        middle.AddChild(_stage);

        return middle;
    }

    private Control BuildTrip()
    {
        var well = new PanelContainer();
        well.AddThemeStyleboxOverride("panel", ShellTheme.GlassWell());
        _column.AddChild(well);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.Space2Xl);
        well.AddChild(row);

        var total = new VBoxContainer();
        total.AddThemeConstantOverride("separation", 0);
        row.AddChild(total);

        total.AddChild(ShellTheme.Text("TRIP AT ×1", ShellTheme.Caption));
        _tripTotal = ShellTheme.Text("", ShellTheme.Value);
        _tripTotal.AddThemeFontSizeOverride("font_size", ShellPalette.FontDisplay);
        _tripTotal.AddThemeColorOverride("font_color", ShellPalette.TextTitle);
        total.AddChild(_tripTotal);

        var detail = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        detail.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        row.AddChild(detail);

        var line = new HBoxContainer();
        detail.AddChild(line);

        _tripLine = ShellTheme.Text("", ShellTheme.Tag);
        _tripLine.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _tripLine.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        line.AddChild(_tripLine);

        _tripFast = ShellTheme.Text("", ShellTheme.Value);
        _tripFast.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        _tripFast.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        line.AddChild(_tripFast);

        _tripBar = new TripBar();
        detail.AddChild(_tripBar);

        return well;
    }

    private Control BuildCommands()
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceLg);
        _column.AddChild(row);

        _note = ShellTheme.Text($"On confirm the bot leaves the hangar and the craft lifts off from {Title(_padName)}.", ShellTheme.Note);
        _note.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _note.VerticalAlignment = VerticalAlignment.Center;
        _note.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        row.AddChild(_note);

        _refusal = ShellTheme.Text("", ShellTheme.Prose);
        _refusal.AddThemeColorOverride("font_color", ShellPalette.StateFault);
        _refusal.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _refusal.VerticalAlignment = VerticalAlignment.Center;
        _refusal.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _refusal.Visible = false;
        row.AddChild(_refusal);

        _cancel = new Button { Text = "CANCEL" };
        ShellTheme.ApplyGlass(_cancel);
        ShellTheme.ApplyCommand(_cancel);
        _cancel.Pressed += Close;
        row.AddChild(_cancel);

        _confirm = new Button { Text = "CONFIRM LAUNCH" };
        ShellTheme.ApplyProjected(_confirm);
        _confirm.Pressed += Confirm;
        row.AddChild(_confirm);

        return row;
    }

    /// <summary>
    /// Draws the composer. The rail's lists are rebuilt only when what they list changes (another kind,
    /// another count), so a snapshot that moved nothing in the hangar costs a few label writes.
    /// </summary>
    private void Render()
    {
        if (_closed || !IsNodeReady())
        {
            return;
        }

        var site = _composer.Site;
        var sites = _composer.Sites;
        _bays = _composer.Bays;
        _stock = _composer.Stock;
        var estimate = _composer.Estimate;

        if (_snapshot is { } snapshot)
        {
            _clock.Text = Units.FormatSimTime(snapshot.Tick);
        }

        _headline.Text = $"Send the craft to the {site.Label}";

        foreach (var (kind, button) in _kindButtons)
        {
            Mark(button, kind == _composer.Kind);
        }

        if (_shownKind != _composer.Kind)
        {
            _shownKind = _composer.Kind;
            RebuildSites(sites);
        }

        foreach (var (id, button) in _siteButtons)
        {
            Mark(button, id == site.Id);
        }

        // The rows say which bot is in bay 1, so a fill rebuilds them as a change of stock does.
        var aboard = _bays.Count > 0 ? _bays[0].Bot : null;
        if (!_stock.SequenceEqual(_shownStock) || aboard != _shownAboard)
        {
            _shownStock = _stock;
            _shownAboard = aboard;
            RebuildStock();
        }

        _stage.Show(_bays.Select(Face).ToList(), site, estimate, $"CRAFT · {_padName} · {_bays.Count} BAYS", PickerOpen ? 0 : -1);
        _picker?.Refresh(Choices());

        _tripTotal.Text = TripBar.Clock(estimate.Total);
        _tripFast.Text = $"{TripBar.Clock(estimate.Total / MissionPace.DemoSpeed)} AT ×{MissionPace.DemoSpeed}";
        _tripLine.Text = TripLine(site, estimate);
        _tripBar.Show(estimate);

        var ready = _composer.Command is not null;
        _confirm.Disabled = !ready;
        _confirm.FocusMode = ready ? FocusModeEnum.All : FocusModeEnum.None;
        _confirm.Modulate = ready ? Colors.White : ShellPalette.UnbuiltModulate;
    }

    /// <summary>"1 BOT · 4 ROUNDS OF SORTIES · HAUL 80 MATTER MIX", or a timed site's time on site.</summary>
    private string TripLine(StratumDefinition site, TripEstimate estimate)
    {
        var crew = _bays.Count(bay => bay.Bot is not null) is var bots && bots == 1 ? "1 BOT" : $"{bots} BOTS";
        if (site.Sortie is null)
        {
            return $"{crew} · {TripBar.Clock(estimate.Work)} ON SITE · NOTHING TO HAUL";
        }

        var work = SiteWork.Of(site, _craftHold);
        var haul = work.Item is { } item ? $" · HAUL {Units.FormatCompact(work.Amount)} {Labels.Item(item)}" : "";
        return $"{crew} · {estimate.Rounds} ROUNDS OF SORTIES{haul}";
    }

    /// <summary>A bay as its box draws it: its bot, or why it is empty (LEAVE EMPTY when the player emptied it), or why it is closed.</summary>
    private BayFace Face(LaunchBay bay)
    {
        if (!bay.Open)
        {
            return new BayFace(null, bay.Note, null, false);
        }

        if (bay.Bot is not { } bot)
        {
            return new BayFace(null, bay.Note ?? "LEAVE EMPTY", null, true);
        }

        var frame = BotFrame(bot);
        return new BayFace(Labels.Item(bot), frame?.Label.ToUpperInvariant(), frame is null ? null : FrameArt(frame), true);
    }

    private void RebuildSites(IReadOnlyList<StratumDefinition> sites)
    {
        foreach (var child in _siteList.GetChildren())
        {
            _siteList.RemoveChild(child);
            child.QueueFree();
        }

        _siteButtons.Clear();
        _siteCaption.Text = sites.Count == 1 ? "SITE · 1 OF 1" : $"SITE · {sites.Count}";

        foreach (var site in sites)
        {
            var id = site.Id;
            var button = RailButton(site.Label.ToUpperInvariant());
            button.Pressed += () => ChooseSite(id);
            _siteList.AddChild(button);
            _siteButtons.Add((id, button));

            var detail = Wrapped(SiteDetail(site));
            _siteList.AddChild(detail);
        }
    }

    /// <summary>What a site gives and how it is worked, under its button.</summary>
    private string SiteDetail(StratumDefinition site)
    {
        var work = SiteWork.Of(site, _craftHold);
        return work.Item is { } item
            ? $"{Units.FormatCompact(work.Amount)} {Labels.Item(item)} · {work.Sorties} SORTIES"
            : $"EVIDENCE · {TripBar.Clock(work.WorkTicks)} ON SITE";
    }

    private void RebuildStock()
    {
        foreach (var child in _stockList.GetChildren())
        {
            _stockList.RemoveChild(child);
            child.QueueFree();
        }

        foreach (var bot in _stock)
        {
            var usable = bot.Taken && bot.Free > 0;
            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
            _stockList.AddChild(row);

            var frame = BotFrame(bot.Item);
            row.AddChild(frame is null
                ? new Control { CustomMinimumSize = new Vector2(ThumbSize, ThumbSize) }
                : LineArtThumb.Create(FrameArt(frame), ThumbSize, usable ? ShellPalette.Projection : ShellPalette.TextFaint));

            var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
            text.AddThemeConstantOverride("separation", 0);
            row.AddChild(text);

            var name = ShellTheme.Text(Labels.Item(bot.Item), ShellTheme.Tag);
            name.AddThemeColorOverride("font_color", usable ? ShellPalette.TextTitle : ShellPalette.TextDim);
            text.AddChild(name);

            text.AddChild(Wrapped(StockLine(bot)));
        }
    }

    /// <summary>"×1 FREE · IN BAY 1", "×0 FREE", or the reason a bot cannot go: "×2 FREE · NOT FOR MINING".</summary>
    private string StockLine(HangarBot bot)
    {
        var aboard = _bays.Any(bay => bay.Bot == bot.Item) ? " · IN BAY 1" : "";
        var reason = bot.Note is null ? aboard : $" · {bot.Note}";
        return $"×{bot.Free} FREE{reason}";
    }

    /// <summary>The bay picker's rows: every bot the hangar holds, greyed with its reason where the bay cannot take it, then LEAVE EMPTY.</summary>
    private IReadOnlyList<PickerChoice> Choices()
    {
        var bay = _bays.Count > 0 ? _bays[0] : null;
        var choices = _stock.Select(bot =>
        {
            var frame = BotFrame(bot.Item);
            var usable = bot.Taken && bot.Free > 0;
            return new PickerChoice(
                Labels.Item(bot.Item),
                frame?.Label.ToUpperInvariant(),
                frame is null ? null : FrameArt(frame),
                usable,
                bot.Note ?? (bot.Free > 0 ? "IN HANGAR" : "NONE IN HANGAR"),
                $"×{bot.Free}",
                bay?.Bot == bot.Item);
        }).ToList();

        choices.Add(new PickerChoice(
            "LEAVE EMPTY",
            Subline: null,
            Art: null,
            Enabled: bay?.Bot is not null,
            Note: bay?.Bot is null ? "ALREADY EMPTY" : null,
            Chip: null,
            Current: false));

        return choices;
    }

    private bool PickerOpen => _picker is not null && IsInstanceValid(_picker) && !_picker.IsQueuedForDeletion();

    /// <summary>
    /// Opens the picker beside a bay's box. A press anywhere outside an open picker closes it first
    /// (<see cref="StagePopover"/>), so a press on another box opens that one in the same gesture.
    /// </summary>
    private void OpenPicker(int bay)
    {
        if (PickerOpen)
        {
            return;
        }

        var picker = new FittingPicker($"BAY {bay + 1} · CHOOSE A BOT", Choices())
        {
            Picked = index => Pick(index),
        };
        picker.Closed = () =>
        {
            if (ReferenceEquals(_picker, picker))
            {
                _picker = null;
                Render();
            }
        };

        _picker = picker;
        _stage.ShowPicker(picker, bay);
        picker.FocusFirst();
        Render();
    }

    /// <summary>Row <paramref name="index"/> of the picker: a bot from the hangar, or LEAVE EMPTY after the last.</summary>
    private void Pick(int index)
    {
        _composer.Fill(index < _stock.Count ? _stock[index].Item : null);
        ClearRefusal();
        _picker?.Close();
        Render();
    }

    private void ChooseKind(MissionKind kind)
    {
        if (kind != _composer.Kind)
        {
            _composer.ChooseKind(kind);
            ClearRefusal();
        }

        Render();
    }

    private void ChooseSite(StratumId site)
    {
        if (site != _composer.Site.Id)
        {
            _composer.ChooseSite(site);
            ClearRefusal();
        }

        Render();
    }

    /// <summary>
    /// Issues the composer's launch. Accepted, the screen closes and the craft is preparing; refused,
    /// the kernel's reason stands in the note's place until the player changes something.
    /// </summary>
    private void Confirm()
    {
        if (_composer.Command is not { } command)
        {
            return;
        }

        if (_context.Actions.Execute(command) is CommandRefused refused)
        {
            _refusal.Text = Labels.Refusal(refused);
            _refusal.Visible = true;
            _note.Visible = false;
            return;
        }

        Close();
    }

    private void ClearRefusal()
    {
        _refusal.Visible = false;
        _note.Visible = true;
    }

    /// <summary>
    /// Puts the keyboard on CONFIRM LAUNCH once the screen is whole, or on CANCEL when there is
    /// nothing to launch. Deferred, because a control refuses focus until it is laid out in a tree.
    /// </summary>
    private void FocusDefault() =>
        (_confirm.Disabled ? _cancel : _confirm).CallDeferred(Control.MethodName.GrabFocus);

    /// <summary>A selected rail entry reads pressed and bracketed, as the mockup's chosen mission is.</summary>
    private static void Mark(Button button, bool selected)
    {
        // Set whether or not it changed: a toggle button flips itself on the press, before the
        // composer has said which entry is chosen.
        button.SetPressedNoSignal(selected);
        button.AddThemeColorOverride("font_color", selected ? ShellPalette.TextTitle : ShellPalette.TextDim);
        button.QueueRedraw();
    }

    /// <summary>
    /// A type or site entry: a plain <see cref="Button"/> whose text starts with the entry's name in
    /// capitals, so the rehearsal's hands find it as they find every command.
    /// </summary>
    private static Button RailButton(string text)
    {
        var button = new Button
        {
            Text = text,
            ToggleMode = true,
            Alignment = HorizontalAlignment.Left,
            CustomMinimumSize = new Vector2(0, ShellPalette.ActionButtonHeight - ShellPalette.SpaceMd),
        };
        ShellTheme.ApplyGlass(button);
        button.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        button.Draw += () =>
        {
            if (button.ButtonPressed)
            {
                ProjectorGlass.DrawBrackets(button, new Rect2(Vector2.Zero, button.Size).Grow(-ShellPalette.SpaceSm));
            }
        };
        return button;
    }

    /// <summary>
    /// A note in the rail that wraps rather than widen it: a reason such as NOT FOR INVESTIGATION
    /// would otherwise push the rail, and with it the whole stage, sideways on a change of mission.
    /// </summary>
    private static Label Wrapped(string text)
    {
        var label = ShellTheme.Text(text, ShellTheme.Note);
        label.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.MouseFilter = MouseFilterEnum.Ignore;
        return label;
    }

    private static Label RailCaption(string text) => ShellTheme.Text(text, ShellTheme.Caption);

    private static Control Spacer() =>
        new() { CustomMinimumSize = new Vector2(0, ShellPalette.SpaceSm), MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>"Pad 1" from "PAD 1", for a sentence.</summary>
    private static string Title(string name) => $"Pad {name["PAD ".Length..]}";

    /// <summary>
    /// The frame a bot is built on, which is the drawing its thumbnail is cut from: the recipe-bound
    /// loadout preset whose recipe makes it. Null for a bot no preset makes, which then shows no picture.
    /// </summary>
    private static FrameDef? BotFrame(ItemId bot)
    {
        if (!BotFrames.TryGetValue(bot, out var frame))
        {
            frame = LoadoutLibrary.Create().FirstOrDefault(draft => draft.Recipe == bot.Value) is { } preset
                ? LoadoutCatalog.Frame(preset.FrameId)
                : null;
            BotFrames[bot] = frame;
        }

        return frame;
    }

    private static string FrameArt(FrameDef frame) => $"res://assets/loadouts/frames/{frame.Id}.svg";
}
