using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Missions;
using Dimenship.ShellModel.Story;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The launch holoscreen (<c>docs/superpowers/specs/2026-12-13-launch-holoscreen-design.md</c>,
/// Decisions 3, 5 and 6; direction C, <c>docs/art/launch-holoscreen/</c>): the flight plan of one
/// Launch Pad on the projector glass. The mission type, the site and the hangar's bots down a rail on
/// the left; the craft with its bays, the route and the site in the middle
/// (<see cref="FlightPlanStage"/>); the trip along the foot; CANCEL and CONFIRM LAUNCH.
/// <para>
/// It renders <see cref="LaunchComposer"/>: a press sets the composer's state, and the screen draws what the composer then says. It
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
/// <para>
/// <b>A mission type or site the story still holds back is drawn, never hidden</b> (spec Decision 4,
/// step C), as the mockup draws Investigation in the Introduction: dashed glass with nothing in it,
/// a lock, <see cref="LawyerRequest.Awaiting"/> and the composer's reason in a sentence beneath.
/// Which entries are locked is the composer's (<see cref="LaunchComposer.KindLock"/>,
/// <see cref="LaunchComposer.SiteLock"/>), read on every refresh, so the screen adds no lock rule
/// and an entry the story opens while the screen is up opens with the next snapshot. A locked entry
/// takes no press: a type is not a button while locked, and a site is a disabled one.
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
    private const float RailWidth = 240f;

    /// <summary>A bot's picture in the hangar's rows: about the mockup's, wide because the frames are.</summary>
    private static readonly Vector2 BotThumb = new(80, 50);

    /// <summary>How many of the hangar's bots the rail shows whole before the rest are scrolled to (<see cref="StockHeight"/>).</summary>
    private const int StockCards = 2;

    /// <summary>A site's scene in its rail entry: a window as wide as the scenes are.</summary>
    private static readonly Vector2 SiteThumb = new(64, 52);

    /// <summary>The room under a site's name for its two detail lines.</summary>
    private const int SiteDetailRoom = 30;

    private readonly ShellContext _context;
    private readonly ExecutorId _pad;
    private readonly Control _frame;
    private readonly bool _whole;
    private readonly LaunchComposer _composer;

    private ColorRect _scrim = null!;
    private GlassSlab _slab = null!;
    private PanelContainer _panel = null!;
    private VBoxContainer _column = null!;
    private Control[][] _rows = null!;

    private Label _kicker = null!;
    private Label _clock = null!;
    private Label _tripCaption = null!;
    private Label _headline = null!;
    private VBoxContainer _kindList = null!;
    private Label _siteCaption = null!;
    private VeiledRow _middle = null!;
    private VBoxContainer _siteList = null!;
    private ScrollContainer _stockScroll = null!;
    private VBoxContainer _stockList = null!;
    private FlightPlanStage _stage = null!;
    private Label _tripTotal = null!;
    private Label _tripSaving = null!;
    private Label _tripLine = null!;
    private Label _tripFast = null!;
    private TripBar _tripBar = null!;
    private Label _note = null!;
    private Label _refusal = null!;
    private Button _cancel = null!;
    private Button _confirm = null!;

    private readonly List<(MissionKind Kind, Button Button, Control Locked, Label Reason)> _kindButtons = new();
    private readonly List<(StratumId Site, Button Button, Label Detail)> _siteButtons = new();
    private MissionKind? _shownKind;
    private IReadOnlyList<(HangarBot Bot, string? Status)>? _shownStock;

    private IReadOnlyList<LaunchBay> _bays = Array.Empty<LaunchBay>();
    private IReadOnlyList<HangarBot> _stock = Array.Empty<HangarBot>();
    private WorldSnapshot? _snapshot;
    private FittingPicker? _picker;
    private int _pickerBay;

    /// <summary>The bots the open picker lists, by row, so a press names the bot the player read and not the one now at its place.</summary>
    private IReadOnlyList<HangarBot> _offered = Array.Empty<HangarBot>();

    /// <summary>Whether the open picker chooses the bay's program (BAY 2 · CHOOSE A PROGRAM) rather than its bot.</summary>
    private bool _pickingProgram;

    private long _elapsedMs;
    private bool _revealing = true;
    private bool _closed;

    /// <param name="context">The shell's surface: the command door the launch goes through.</param>
    /// <param name="snapshot">The vessel as the screen opens over it; each later one arrives through <see cref="Deliver"/>.</param>
    /// <param name="pad">The Launch Pad the screen launches from, which its title names.</param>
    /// <param name="frame">The control to centre on and fit inside.</param>
    /// <param name="whole">Opens with the reveal already over: the player turned decorative motion down.</param>
    public LaunchHoloscreen(ShellContext context, WorldSnapshot snapshot, ExecutorId pad, Control frame, bool whole)
    {
        _context = context;
        _pad = pad;
        _frame = frame;
        _whole = whole;
        Name = "LaunchHoloscreen";

        _composer = new LaunchComposer(context.Catalog, snapshot, pad);
    }

    /// <summary>The screen has gone: CANCEL, Esc, a launch or the caller. The caller gives the keyboard back.</summary>
    public event Action? Closed;

    /// <summary>
    /// The glass is still rising or its rows still flickering on, and a press now only finishes the
    /// reveal. Read by the rehearsal's autopilot, which waits it out as a presenter waits for the
    /// glass: a press it made sooner would be spent on the reveal and the mission type left unchosen.
    /// </summary>
    public bool Revealing => _revealing;

    /// <summary>
    /// The kernel's refusal of the last CONFIRM LAUNCH as the screen words it, or null while none
    /// stands. Read by the rehearsal's autopilot, so a launch it could not make is reported with the
    /// sentence the presenter would have read, and not only as a screen that stayed open.
    /// </summary>
    public string? Refusal => _refusal is { Visible: true } shown ? shown.Text : null;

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

            // The projection-shaded art ignores the modulate that flickers the row's text, so the
            // middle row is veiled as well, and shows its craft, site and pictures with its words.
            if (_rows[row].Contains(_middle))
            {
                _middle.Veil(lit: on, settled: moment.Stage == GlassStage.Settled);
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

        _kicker = ShellTheme.Text(_composer.Title, ShellTheme.Strong);
        _kicker.AddThemeColorOverride("font_color", ShellPalette.Projection);
        kickerRow.AddChild(_kicker);
        kickerRow.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });

        // A reading in the fixed-width face, so the seconds cannot jitter the line, at the theme's
        // body size; dim as an override, because a label carries one variation.
        _clock = ShellTheme.Text("", ShellTheme.Value);
        _clock.AddThemeColorOverride("font_color", ShellPalette.TextDim);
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
        _middle = new VeiledRow { SizeFlagsVertical = SizeFlags.ExpandFill };
        _middle.AddThemeConstantOverride("separation", ShellPalette.Space2Xl);
        _column.AddChild(_middle);
        var middle = _middle;

        var rail = new VBoxContainer { CustomMinimumSize = new Vector2(RailWidth, 0) };
        rail.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        middle.AddChild(rail);

        rail.AddChild(RailCaption("MISSION"));
        _kindList = new VBoxContainer();
        _kindList.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        rail.AddChild(_kindList);

        // Each type has its button and its locked card, and a refresh shows whichever is true now.
        foreach (var kind in _composer.Kinds)
        {
            var name = kind.ToString().ToUpperInvariant();
            var button = RailButton(name);
            button.Pressed += () => ChooseKind(kind);
            _kindList.AddChild(button);

            var (locked, reason) = LockedEntry(name);
            locked.Visible = false;
            _kindList.AddChild(locked);
            _kindButtons.Add((kind, button, locked, reason));
        }

        rail.AddChild(Spacer());
        _siteCaption = RailCaption("SITE");
        rail.AddChild(_siteCaption);
        _siteList = new VBoxContainer();
        _siteList.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        rail.AddChild(_siteList);

        // The hangar stands at the foot of the rail, so the rail runs the stage's height as the
        // mockup's does, and does not stop a third of the way down beside it.
        rail.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        rail.AddChild(RailCaption("IN HANGAR"));
        _stockScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        rail.AddChild(_stockScroll);
        _stockList = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _stockList.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        _stockScroll.AddChild(_stockList);

        _stage = new FlightPlanStage { BayChosen = OpenPicker, Bays = _composer.Bays.Count };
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

        // TYPICAL TRIP over a field's range, TRIP AT ×1 over a timed site's exact length.
        _tripCaption = ShellTheme.Text("", ShellTheme.Caption);
        total.AddChild(_tripCaption);

        // The trip, and beside it what the crew saves against the one-bot ghost: "2:10 −1:20".
        var reading = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Begin };
        reading.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        total.AddChild(reading);

        _tripTotal = ShellTheme.Text("", ShellTheme.Value);
        _tripTotal.AddThemeFontSizeOverride("font_size", ShellPalette.FontDisplay);
        _tripTotal.AddThemeColorOverride("font_color", ShellPalette.TextTitle);
        reading.AddChild(_tripTotal);

        _tripSaving = ShellTheme.Text("", ShellTheme.Value);
        _tripSaving.AddThemeFontSizeOverride("font_size", ShellPalette.FontHeading);
        _tripSaving.AddThemeColorOverride("font_color", ShellPalette.Projection);
        _tripSaving.VerticalAlignment = VerticalAlignment.Bottom;
        _tripSaving.SizeFlagsVertical = SizeFlags.Fill;
        _tripSaving.Visible = false;
        reading.AddChild(_tripSaving);

        // On the trip's baseline: bottom-aligned, the smaller face's shorter descent stood it lower.
        var face = _tripTotal.GetThemeFont("font");
        _tripSaving.AddThemeStyleboxOverride("normal", new StyleBoxEmpty
        {
            ContentMarginBottom = face.GetDescent(ShellPalette.FontDisplay) - face.GetDescent(ShellPalette.FontHeading),
        });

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

        _note = ShellTheme.Text(Note(1), ShellTheme.Note);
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
        ShellTheme.ApplySecondary(_cancel);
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

        foreach (var (kind, button, locked, reason) in _kindButtons)
        {
            var why = _composer.KindLock(kind);
            button.Visible = why is null;
            locked.Visible = why is not null;
            reason.Text = why ?? "";
            Mark(button, kind == _composer.Kind);
        }

        if (_shownKind != _composer.Kind)
        {
            _shownKind = _composer.Kind;
            RebuildSites(sites);
        }

        foreach (var (id, button, detail) in _siteButtons)
        {
            var why = _composer.SiteLock(id);
            if (button.Disabled != why is not null)
            {
                button.Disabled = why is not null;
                button.TooltipText = why ?? "";
                detail.Text = why is null ? SiteDetail(sites.First(s => s.Id == id)) : LawyerRequest.Awaiting + "\n" + why;
                button.QueueRedraw();
            }

            Mark(button, id == site.Id);
        }

        // The rows say which bay holds a bot and which bots the site takes, so a fill, a change of seat and another type
        // rebuild them as a change of stock does.
        var rail = _stock.Select(bot => (bot, StockStatus(bot))).ToList();
        if (_shownStock is null || !rail.SequenceEqual(_shownStock))
        {
            _shownStock = rail;
            RebuildStock(rail);
        }

        _stage.Show(_bays.Select(Face).ToList(), site, estimate, Lanes(site), CraftCaption(), PickerOpen ? _pickerBay : -1);
        if (PickerOpen)
        {
            _picker!.Refresh(Choices());
        }

        // A field's trip has no length to give before the craft has seen the field, so it is given the range the crew
        // makes over the sample fields; what is one number beside it (the saving, the ×5 reading, the bar) is of the
        // middle one, and says TYPICALLY or ABOUT where it could be read as a promise.
        var field = estimate.Sampled;
        var usually = field ? "TYPICALLY " : "";
        _tripCaption.Text = field ? "TYPICAL TRIP" : "TRIP AT ×1";
        _tripTotal.Text = field
            ? $"{TripClock.Text(estimate.Typical.Shortest)} TO {TripClock.Text(estimate.Typical.Longest)}"
            : TripClock.Text(estimate.Total);
        _tripSaving.Visible = estimate.Saving > 0;
        var saving = $"\u2212{TripClock.Text(Math.Max(0, estimate.Saving))}";
        _tripSaving.Text = field ? $"ABOUT {saving}" : saving;
        // The mission's line is the one place this screen says what the bot will do, so it is lit, where the line it
        // stands in for is only a reminder.
        _note.Text = _composer.MissionNote ?? Note(_composer.Crew);
        _note.ThemeTypeVariation = _composer.MissionNote is null ? ShellTheme.Note : ShellTheme.Tag;
        _tripFast.Text = $"{usually}{TripClock.Text(estimate.Total / MissionPace.DemoSpeed)} AT ×{MissionPace.DemoSpeed}";
        _tripLine.Text = TripLine(site, estimate);
        _tripBar.Show(estimate);

        var ready = _composer.Command is not null;
        _confirm.Disabled = !ready;
        _confirm.FocusMode = ready ? FocusModeEnum.All : FocusModeEnum.None;
        _confirm.Modulate = ready ? Colors.White : ShellPalette.UnbuiltModulate;
    }

    /// <summary>"2 BOTS · TYPICALLY 2:12 AMONG THE ROCKS · HAUL 8,000 KG MATTER MIX", or a timed site's time on site.</summary>
    private string TripLine(StratumDefinition site, TripEstimate estimate)
    {
        var bots = _bays.Count(bay => bay.Bot is not null);
        if (bots == 0 && _bays.Any(bay => bay.Open))
        {
            // Nothing aboard is nothing to promise: no haul, no time on site, only what is missing.
            return "NO BOT ABOARD · FILL BAY 1 TO LAUNCH";
        }

        var crew = bots switch
        {
            0 => "NO BOT NEEDED",
            1 => "1 BOT",
            _ => $"{bots} BOTS",
        };
        if (site.Field is null)
        {
            return $"{crew} · {TripClock.Text(estimate.Work)} ON SITE · NOTHING TO HAUL";
        }

        var haul = string.Concat(SiteWork.MostYields(site, _composer.Dock)
            .Select(y => $" · HAUL {Labels.ShortQuantity(y.Item, y.Quantity)} {Labels.Item(y.Item)}"));
        return $"{crew} · TYPICALLY {TripClock.Text(estimate.Work)} AMONG THE ROCKS{haul}";
    }

    /// <summary>
    /// How many bots fly, for the ring's lanes: one entry, the crew aboard at a rock field that can work there (one when
    /// nobody can or the bays are empty, as the estimate counts it), whose bots fly the whole work at once on their programs; a timed site is one lane,
    /// the whole ring. The ring once drew a field's even rounds; a run has none.
    /// </summary>
    private IReadOnlyList<int> Lanes(StratumDefinition site) =>
        new[] { site.Field is null ? 1 : Math.Max(1, _stock.Count(bot => bot.Aboard && bot.Lack is null)) };

    /// <summary>"CRAFT · PAD 1 · 2 BAYS", or "… · 1 OF 2 BAYS FILLED" once a bot is aboard, as the 4-bay mockup counts them.</summary>
    private string CraftCaption()
    {
        var crew = _composer.Crew;
        return crew == 0
            ? $"CRAFT · {_composer.PadName} · {_bays.Count} BAYS"
            : $"CRAFT · {_composer.PadName} · {crew} OF {_bays.Count} BAYS FILLED";
    }

    /// <summary>The line beside CANCEL, in the crew's number.</summary>
    private string Note(int crew) => crew > 1
        ? $"On confirm the bots leave the hangar and the craft lifts off from {Title(_composer.PadName)}."
        : $"On confirm the bot leaves the hangar and the craft lifts off from {Title(_composer.PadName)}.";


    /// <summary>
    /// A bay as its box draws it: its bot by name (with SAVES NO TIME under it when the bot adds no round, and what it lacks,
    /// NO THRUSTER, when it will stay aboard), or
    /// why it is closed, or, empty, what would fill it: ADD A BOT while a spare bot of the site's type
    /// is free, and ASSEMBLE ONE IN ROBOTICS while none is. LEAVE EMPTY is the picker's choice and not
    /// a face, because a bay the player emptied is still a bay a press can fill.
    /// </summary>
    private BayFace Face(LaunchBay bay)
    {
        if (!bay.Open)
        {
            return new BayFace(null, bay.Note, null, false);
        }

        if (_stock.FirstOrDefault(row => row.Id == bay.Bot) is not { } bot)
        {
            return new BayFace(
                null, bay.Note ?? (_composer.BotsFor(bay.Number).Any(b => !b.Refused) ? "ADD A BOT" : LaunchComposer.AssembleOne), null, true);
        }

        var picture = BotPicture.Of(bot.Kind);
        var program = ProgramName(bay);
        return new BayFace(
            bot.Name,
            bay.Note ?? (program is null ? picture?.Frame.ToUpperInvariant() : $"PROGRAM: {program}"),
            picture?.Art,
            true);
    }

    /// <summary>The program bay <paramref name="bay"/>'s bot flies, upper-cased, or null for one that flies none.</summary>
    private string? ProgramName(LaunchBay bay) =>
        bay.Program is { } id ? _composer.ProgramsFor(bay.Number).FirstOrDefault(p => p.Id == id)?.Name.ToUpperInvariant() : null;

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
            var (button, detail) = SiteEntry(site);
            button.Pressed += () => ChooseSite(id);
            _siteList.AddChild(button);
            _siteButtons.Add((id, button, detail));
        }
    }

    /// <summary>
    /// A site as the rail offers it, as the mockup draws it: the site's own scene in a small window on
    /// the left (a <see cref="MissionScene"/> with <see cref="MissionScene.Traced"/> off and nobody on
    /// it, as a Missions card draws one, so the thumbnail is the place the craft will be watched at),
    /// its name, and what it gives under the name. Still a plain <see cref="Button"/> whose text
    /// starts with the site's name, so the rehearsal's hands find it as they find every command.
    /// <para>
    /// While the story holds the site back it is disabled and drawn as dashed glass, its two detail
    /// lines saying <see cref="LawyerRequest.Awaiting"/> and the reason, which its tooltip carries
    /// whole in case the rail's width clips it. <see cref="Render"/> sets that, and hands back the
    /// detail line so it can.
    /// </para>
    /// </summary>
    private (Button Button, Label Detail) SiteEntry(StratumDefinition site)
    {
        var inset = (int)SiteThumb.X + ShellPalette.SpaceMd;
        var button = RailButton(site.Label.ToUpperInvariant(), inset: inset, below: SiteDetailRoom);
        button.CustomMinimumSize = new Vector2(0, SiteThumb.Y + (2 * ShellPalette.SpaceMd));
        button.ClipText = true;

        var closed = ShellTheme.GlassCard(selected: false, open: false);
        closed.ContentMarginLeft += inset;
        closed.ContentMarginBottom += SiteDetailRoom;
        button.AddThemeStyleboxOverride("disabled", closed);
        button.Draw += () =>
        {
            if (button.Disabled)
            {
                DrawDashedBox(button, button.Size);
            }
        };

        var scene = new MissionScene { Traced = false, MouseFilter = MouseFilterEnum.Ignore };
        scene.Position = new Vector2(ShellPalette.SpaceMd, ShellPalette.SpaceMd);
        button.AddChild(scene);

        // Bound once it is in the tree, as a card binds its scene: bound before, it drew nothing.
        // The window is about the middle of the drawing, where both shipped scenes have their work,
        // as the flight plan's hex frames it.
        scene.Ready += () =>
        {
            scene.Bind(site, new MissionTimeline(Array.Empty<TimelineEvent>()), null);
            var shape = ((int)SiteThumb.X, (int)SiteThumb.Y);
            scene.SetShape(
                SiteThumb,
                scene.Canvas is { } canvas ? PointOfInterest.Frame(canvas, (canvas.Width / 2, canvas.Height / 2), shape) : null);
        };

        var detail = ShellTheme.Text(SiteDetail(site), ShellTheme.Note);
        detail.MouseFilter = MouseFilterEnum.Ignore;
        detail.ClipText = true;
        button.AddChild(detail);
        button.Resized += () =>
        {
            var left = SiteThumb.X + (2 * ShellPalette.SpaceMd);
            var height = detail.GetCombinedMinimumSize().Y;
            detail.Position = new Vector2(left, button.Size.Y - ShellPalette.SpaceMd - height - ShellPalette.SpaceXs);
            detail.Size = new Vector2(Mathf.Max(0, button.Size.X - left - ShellPalette.SpaceMd), height);
        };

        return (button, detail);
    }

    /// <summary>
    /// A mission type the story still holds back, as the mockup draws Investigation: dashed glass with
    /// nothing in it, a lock beside the type's name, <see cref="LawyerRequest.Awaiting"/> beneath, and
    /// the reason in a sentence under that, wrapped to the rail. A panel and not a disabled button,
    /// because a button lays out one line of text and the reason is a sentence; and a panel takes no
    /// press, which is what a locked type must do. It stops the mouse, so a click on it does not fall
    /// through to the glass. The reason is set on each refresh, from the composer.
    /// </summary>
    private static (Control Card, Label Reason) LockedEntry(string name)
    {
        var card = new DashedPanel { MouseFilter = MouseFilterEnum.Stop };
        card.AddThemeStyleboxOverride("panel", ShellTheme.GlassCard(selected: false, open: false));

        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        card.AddChild(column);

        var head = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        head.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        column.AddChild(head);
        head.AddChild(new IconSlot("control", "lock", IconSlot.RowSize - 4, ShellPalette.TextFaint));

        // At the rail buttons' size, so the type's name does not shrink as it locks.
        var title = new Label { Text = name, MouseFilter = MouseFilterEnum.Ignore };
        title.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        head.AddChild(title);

        var tag = ShellTheme.Text(LawyerRequest.Awaiting, ShellTheme.Note);
        column.AddChild(tag);

        var reason = ShellTheme.Text("", ShellTheme.Prose);
        reason.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        reason.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        reason.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        reason.MouseFilter = MouseFilterEnum.Ignore;
        column.AddChild(reason);

        return (card, reason);
    }

    /// <summary>
    /// A closed glass box's dashed outline, over a stylebox that gave its border up
    /// (<see cref="ShellTheme.GlassCard"/> not open), as a closed bay's is drawn.
    /// </summary>
    private static void DrawDashedBox(CanvasItem node, Vector2 size)
    {
        const float inset = 1f;
        var far = size - new Vector2(inset, inset);
        ShellTheme.DrawDashedPolyline(
            node,
            new[] { new Vector2(inset, inset), new Vector2(far.X, inset), far, new Vector2(inset, far.Y), new Vector2(inset, inset) },
            ShellPalette.ProjectionLine,
            1f);
    }

    /// <summary>A panel that draws <see cref="DrawDashedBox"/> over its own box: a locked mission type.</summary>
    private sealed partial class DashedPanel : PanelContainer
    {
        public override void _Draw() => DrawDashedBox(this, Size);
    }

    /// <summary>What a site gives and how it is worked, under its button.</summary>
    private string SiteDetail(StratumDefinition site)
    {
        if (site.Field is { } field)
        {
            var most = SiteWork.MostYields(site, _composer.Dock).FirstOrDefault();
            return $"{Labels.ShortQuantity(most.Item, most.Quantity)} {Labels.Item(most.Item)}\n{field.Fewest} TO {field.Most} ROCKS";
        }

        return site.Yields.Count == 0
            ? $"EVIDENCE\n{TripClock.Text(site.WorkTicks ?? 0)} ON SITE"
            : $"{TripClock.Text(site.WorkTicks ?? 0)} ON SITE";
    }

    private void RebuildStock(IReadOnlyList<(HangarBot Bot, string? Status)> rail)
    {
        foreach (var child in _stockList.GetChildren())
        {
            _stockList.RemoveChild(child);
            child.QueueFree();
        }

        if (rail.Count == 0)
        {
            _stockList.AddChild(RowNote("NO BOT IN THE HANGAR"));
        }

        foreach (var (bot, status) in rail)
        {
            var usable = !bot.Refused;

            // A glass card per bot, as the mockup's hangar draws them, and a picture a player can
            // tell a hauler from a rover by.
            var card = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
            card.AddThemeStyleboxOverride("panel", ShellTheme.GlassCard(selected: false));
            _stockList.AddChild(card);

            var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
            card.AddChild(row);

            var picture = BotPicture.Of(bot.Kind);
            row.AddChild(picture is null
                ? new Control { CustomMinimumSize = BotThumb }
                : LineArtThumb.Create(picture.Art, BotThumb, usable ? ShellPalette.Projection : ShellPalette.TextFaint));

            var text = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
            text.AddThemeConstantOverride("separation", 0);
            row.AddChild(text);

            var name = ShellTheme.Text(bot.Name, ShellTheme.Tag);
            name.AddThemeColorOverride("font_color", usable ? ShellPalette.TextTitle : ShellPalette.TextDim);
            text.AddChild(name);

            text.AddChild(RowNote(Labels.Item(bot.Kind)));
            if (status is not null)
            {
                text.AddChild(RowNote(status));
            }
        }

        _stockScroll.CustomMinimumSize = new Vector2(0, StockHeight());
    }

    /// <summary>
    /// How tall the hangar's list stands: all of it while it is short, else its first cards and half the next, which shows
    /// that there are more to scroll to. The glass is as tall as what it holds (<see cref="Place"/>), so a list that grew
    /// a card for each bot would push CONFIRM LAUNCH off the foot of a small screen.
    /// </summary>
    private float StockHeight()
    {
        var height = 0f;
        for (var i = 0; i < _stockList.GetChildCount(); i++)
        {
            var card = _stockList.GetChild<Control>(i).GetCombinedMinimumSize().Y;
            var gap = i == 0 ? 0 : ShellPalette.SpaceSm;
            if (i == StockCards)
            {
                return height + gap + (card / 2);
            }

            height += gap + card;
        }

        return height;
    }

    /// <summary>
    /// The reason a bot cannot go (WAITING FOR REFIT, NO TOOL, SHORT OF POWER, or NOT FOR MINING when its tool is for other work), or the bay that
    /// holds it (IN BAY 1), whose box says what it lacks, or what would keep it aboard, or nothing.
    /// </summary>
    private string? StockStatus(HangarBot bot) =>
        bot.Refused ? bot.Lack ?? LaunchComposer.NotFor(_composer.Kind)
        : _bays.FirstOrDefault(bay => bay.Bot == bot.Id) is { } bay ? $"IN BAY {bay.Number}"
        : bot.Lack;

    /// <summary>
    /// A line of a hangar row, one fact per line and clipped, never wrapped: a wrapped label reports
    /// its height only after its width is known, and the row it sat in was laid out a line short, so
    /// the reason ran out under the card's border.
    /// </summary>
    private static Label RowNote(string text)
    {
        var label = ShellTheme.Text(text, ShellTheme.Note);
        label.ClipText = true;
        label.MouseFilter = MouseFilterEnum.Ignore;
        return label;
    }

    /// <summary>
    /// The open picker's rows, for its bay: the bots it may take, by name and kind (bots are individuals spec, Decision 5),
    /// each over the program it keeps, or over the reason it cannot do its work, and greyed where the site refuses it for that
    /// (bot equipment spec, Decision 6), then LEAVE EMPTY. With none to list, one greyed row says so and what would help.
    /// </summary>
    private IReadOnlyList<PickerChoice> Choices()
    {
        var bay = _pickerBay < _bays.Count ? _bays[_pickerBay] : null;
        if (_pickingProgram)
        {
            return ProgramChoices(bay);
        }

        _offered = _composer.BotsFor(_pickerBay + 1);
        var choices = _offered.Select(bot =>
        {
            var picture = BotPicture.Of(bot.Kind);
            var kept = bot.Program is { } id ? _snapshot?.Program(id)?.Label.ToUpperInvariant() : null;
            return new PickerChoice(
                $"{bot.Name} · {Labels.Item(bot.Kind)}",
                bot.Lack ?? (kept is null ? picture?.Frame.ToUpperInvariant() : $"PROGRAM: {kept}"),
                picture?.Art,
                Enabled: !bot.Refused,
                Note: null,
                Chip: null,
                Current: bay?.Bot == bot.Id);
        }).ToList();
        if (choices.Count == 0)
        {
            choices.Add(new PickerChoice("NO BOT FREE", LaunchComposer.AssembleOne, null, false, null, null, false));
        }

        choices.Add(new PickerChoice(
            "LEAVE EMPTY",
            Subline: null,
            Art: null,
            Enabled: bay?.Bot is not null,
            Note: bay?.Bot is null ? "ALREADY EMPTY" : null,
            Chip: null,
            Current: false));

        // A bot that flies a program offers to change it, after LEAVE EMPTY, so the bot rows keep their places.
        if (bay is not null && ProgramName(bay) is { } program)
        {
            choices.Add(new PickerChoice($"PROGRAM: {program}", "CHOOSE ANOTHER", null, true, null, null, false));
        }

        return choices;
    }

    /// <summary>
    /// The program picker's rows for <paramref name="bay"/>: those for what its bot is for, the shipped ones first, the one it
    /// flies marked (mining bot programs spec, Decision 7).
    /// </summary>
    private IReadOnlyList<PickerChoice> ProgramChoices(LaunchBay? bay) =>
        bay is null
            ? Array.Empty<PickerChoice>()
            : _composer.ProgramsFor(bay.Number)
                .Select(p => new PickerChoice(
                    p.Name.ToUpperInvariant(), p.BuiltIn ? "BUILT IN" : "WRITTEN ABOARD", null, true, null, null, p.Id == bay.Program))
                .ToList();

    private bool PickerOpen => _picker is not null && IsInstanceValid(_picker) && !_picker.IsQueuedForDeletion();

    /// <summary>
    /// Opens the picker beside a bay's box. A press anywhere outside an open picker closes it first
    /// (<see cref="StagePopover"/>), so a press on another box opens that one in the same gesture.
    /// </summary>
    private void OpenPicker(int bay) => OpenPicker(bay, program: false);

    private void OpenPicker(int bay, bool program)
    {
        if (PickerOpen)
        {
            return;
        }

        _pickerBay = bay;
        _pickingProgram = program;
        var title = program ? $"BAY {bay + 1} · CHOOSE A PROGRAM" : $"BAY {bay + 1} · CHOOSE A BOT";
        var picker = new FittingPicker(title, Choices(), glass: true)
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

    /// <summary>
    /// Row <paramref name="index"/> of the picker, for the bay it opened on: a bot from the hangar, or
    /// LEAVE EMPTY after the last. A fill the composer refuses changes nothing, and the picker closes.
    /// A program is the bot's own to keep, so choosing one is sent to the vessel at once and not kept for the launch.
    /// </summary>
    private void Pick(int index)
    {
        var bay = _pickerBay;
        if (_pickingProgram)
        {
            var programs = _composer.ProgramsFor(bay + 1);
            var change = index < programs.Count ? _composer.ProgramChange(bay + 1, programs[index].Id) : null;
            _picker?.Close();
            Send(change);
            return;
        }

        // One greyed row stands for none, which no press reaches.
        var leaveEmpty = Math.Max(1, _offered.Count);
        if (index > leaveEmpty)
        {
            // PROGRAM: …, after LEAVE EMPTY: the bot's picker gives way to its program's, on the same bay.
            _picker?.Close();
            OpenPicker(bay, program: true);
            return;
        }

        _composer.Fill(bay + 1, index < leaveEmpty ? _offered[index].Id : null);
        ClearRefusal();
        _picker?.Close();
        Render();
    }

    /// <summary>
    /// Sends a command that is not the launch and draws the vessel it left. Refused, the kernel's reason stands where a
    /// launch's would.
    /// </summary>
    private void Send(Command? command)
    {
        ClearRefusal();
        if (command is not null && _context.Actions.Execute(command) is CommandRefused refused)
        {
            Refuse(refused);
        }

        Render();
    }

    private void Refuse(CommandRefused refused)
    {
        _refusal.Text = Labels.Refusal(refused);
        _refusal.Visible = true;
        _note.Visible = false;
    }

    private void ChooseKind(MissionKind kind)
    {
        // A locked type is refused by the composer and changes nothing; it has no button to press
        // while locked, so this is the net and not the rule.
        if (kind != _composer.Kind && _composer.ChooseKind(kind))
        {
            ClearRefusal();
        }

        Render();
    }

    private void ChooseSite(StratumId site)
    {
        if (site != _composer.Site.Id && _composer.ChooseSite(site))
        {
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
            Refuse(refused);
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
    /// capitals, so the rehearsal's hands find it as they find every command, drawn as glass and
    /// bracketed while chosen (<see cref="ShellTheme.ApplyGlassEntry"/>).
    /// </summary>
    private static Button RailButton(string text, int inset = 0, int below = 0)
    {
        var button = new Button
        {
            Text = text,
            ToggleMode = true,
            Alignment = HorizontalAlignment.Left,
            CustomMinimumSize = new Vector2(0, ShellPalette.ActionButtonHeight - ShellPalette.SpaceSm),
        };
        ShellTheme.ApplyGlassEntry(button, inset, below);
        button.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        return button;
    }

    private static Label RailCaption(string text) => ShellTheme.Text(text, ShellTheme.Caption);

    private static Control Spacer() =>
        new() { CustomMinimumSize = new Vector2(0, ShellPalette.SpaceSm), MouseFilter = MouseFilterEnum.Ignore };

    /// <summary>"Pad 1" from "PAD 1", for a sentence.</summary>
    private static string Title(string name) => $"Pad {name["PAD ".Length..]}";

    /// <summary>
    /// The middle row, which carries the projection-shaded art: the craft, the site and the pictures.
    /// That art ignores a modulate (the shader writes its own colour), so the row cannot be flickered on
    /// by its modulate as the text rows are. While the screen reveals, the row clips its children to
    /// what it draws itself (<see cref="CanvasItem.ClipChildren"/>), and draws nothing until its flicker
    /// lights it, which hides the art without hiding the row, so nothing beside it moves. Once the
    /// glass has settled the clip is switched off, because a clip renders the row through a canvas
    /// group every frame for nothing.
    /// </summary>
    private sealed partial class VeiledRow : HBoxContainer
    {
        private bool _lit;
        private bool _veiled = true;

        public VeiledRow() => ClipChildren = ClipChildrenMode.Only;

        public void Veil(bool lit, bool settled)
        {
            if (settled)
            {
                if (_veiled)
                {
                    _veiled = false;
                    ClipChildren = ClipChildrenMode.Disabled;
                    QueueRedraw();
                }

                return;
            }

            if (lit != _lit)
            {
                _lit = lit;
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            // The mask, and only while veiling: with the clip off this would be a white slab.
            if (_veiled && _lit)
            {
                DrawRect(new Rect2(Vector2.Zero, Size), Colors.White);
            }
        }
    }
}
