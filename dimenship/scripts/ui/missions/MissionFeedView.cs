using System;
using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The Missions panel's featured feed: one pad's trip as a <see cref="MissionScene"/> filling the
/// whole view, with its readings laid over it on scrim strips (mission monitor spec, Decision 3).
/// <para>
/// <b>The scene fills the view and follows the action; it is never letterboxed.</b> The window shown
/// is <see cref="PointOfInterest.Frame"/> of the view's own shape around the scene's
/// <see cref="MissionScene.Focus"/>, so a tall console pans along the scene's whole height and a short
/// one is a full-width slice around the drone. A fitted scene was rejected by the owner's mock: in
/// the default console it used a third of the width and the readings sat on the art. The camera
/// eases toward its target, closing 1 - 0.5^(step / <see cref="EaseHalfLifeMs"/>) of the gap per
/// frame of <see cref="FrameClock"/> time, so a focus passing from the bot to the craft is a pan and
/// never a cut; a new trip (<see cref="MissionScene.Bind"/>) snaps it, because easing in from the
/// last trip's rock would pan across a scene the player never saw.
/// </para>
/// <para>
/// <b>The readings are thin and never beside the picture.</b> A header (pad, site, phase word, sortie,
/// and the time until the craft is home), a cargo bar and a ticker of the pad's latest event take at
/// most <see cref="OverlayPermille"/> of the view's height between them. When the view is too short
/// for both, the bottom strip goes first and then the header, rather than covering more of the scene:
/// statistics are welcome, pictures first (the owner's direction, made a number).
/// </para>
/// <para>
/// It decides nothing about what is featured, which is <see cref="MissionMonitorModel"/>'s, and keeps
/// no clock: the moment it draws is <see cref="TripClock"/>'s over the tick and the driver's share
/// of the next that its host hands <see cref="Frame"/>, so a paused trip stands still and a landing
/// on screen is the kernel's landing.
/// </para>
/// </summary>
public sealed partial class MissionFeedView : Control
{
    /// <summary>The camera's half-life toward its target, in frame milliseconds: a pan of a few hundred.</summary>
    public const int EaseHalfLifeMs = 120;

    /// <summary>The most of the view's height the overlays may cover, in permille.</summary>
    public const int OverlayPermille = 200;

    private const int BarWidth = 96;
    private const int BarHeight = 4;

    private readonly Func<MissionId, MissionProgram> _program;

    private readonly MissionScene _scene;
    private readonly Label _problem;

    private readonly PanelContainer _header;
    private readonly Label _title;
    private readonly Label _homeCaption;
    private readonly Label _home;

    private readonly PanelContainer _footer;
    private readonly Label _barCaption;
    private readonly Label _barValue;
    private readonly ProgressBar _bar;
    private readonly Label _ticker;

    private MissionState? _mission;
    private StratumDefinition? _site;
    private string _padWord = "";

    /// <summary>Whether the bound trip has a scene that drew: false for a site with none, or one that fell back.</summary>
    private bool _hasScene;

    /// <summary>
    /// The window's corner in canvas units, unrounded so a slow ease still moves; null until the first
    /// frame of a trip, which takes its target whole.
    /// </summary>
    private (double X, double Y)? _camera;

    /// <summary>
    /// Set by a new trip and cleared by the first frame that frames a presented moment: the camera
    /// takes that frame whole. Cleared any sooner, it would frame the dock (where a trip not yet
    /// presented rests) and then ease from there to the drone, a pan across a scene just opened.
    /// </summary>
    private bool _snap;

    /// <summary>The kernel's moment the readings were last written for, and the moment the scene last drew (paced, outside a demo).</summary>
    private TripMoment? _shown, _shownScene;

    /// <summary>The bound trip's timeline, which <see cref="PacedSortie"/> reads for a sortie's steps.</summary>
    private MissionTimeline? _timeline;

    /// <summary>
    /// Real milliseconds spent in the sortie under way, summed from <see cref="FrameClock.StepMs"/>
    /// while the clock runs, and the sortie they belong to (<see cref="PacedSortie"/>). They start at 0
    /// only for a sortie change seen while the clock ran continuously at one speed. Whenever that
    /// continuity was lost they are re-seeded from the real time the kernel has already spent in the
    /// slot, so the drone is neither flown out from the dock for a rock the kernel left nor left behind
    /// it. Lost means: a new trip, the feed shown again after being hidden (no frame last frame), the
    /// clock running again after a paused frame (a pause, with <c>.</c> steps in it, moves the kernel
    /// and not these), or a different <c>msPerTick</c> from the last frame's (a speed change).
    /// </summary>
    private long _msInSortie;
    private int _sortie = -1;

    /// <summary>The last paced frame's <c>msPerTick</c> and engine frame number, for telling a continuous clock from a broken one. -1 is "no frame yet".</summary>
    private int _lastMsPerTick = -1;
    private ulong _lastFrame;

    public MissionFeedView(Func<MissionId, MissionProgram> program)
    {
        _program = program;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += Relayout;

        _scene = new MissionScene { Traced = true };
        _scene.ProblemFound += FallBack;
        AddChild(_scene);

        _problem = ShellTheme.Text("", ShellTheme.Note);
        _problem.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _problem.HorizontalAlignment = HorizontalAlignment.Center;
        _problem.VerticalAlignment = VerticalAlignment.Center;
        _problem.Visible = false;
        AddChild(_problem);

        _header = Strip();
        var top = Row();
        _header.AddChild(top);

        _title = Line(ShellTheme.Caption);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(_title);

        _homeCaption = ShellTheme.Text("", ShellTheme.Caption);
        _homeCaption.VerticalAlignment = VerticalAlignment.Center;
        top.AddChild(_homeCaption);

        _home = Reading();
        top.AddChild(_home);

        _footer = Strip();
        var bottom = Row();
        _footer.AddChild(bottom);

        _barCaption = ShellTheme.Text("", ShellTheme.Caption);
        _barCaption.VerticalAlignment = VerticalAlignment.Center;
        bottom.AddChild(_barCaption);

        _barValue = Reading();
        bottom.AddChild(_barValue);

        _bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1000,
            ShowPercentage = false,
            MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(BarWidth, BarHeight),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        _bar.AddThemeStyleboxOverride("fill", ShellTheme.MeterFill(ShellPalette.Projection, BarHeight));
        _bar.AddThemeStyleboxOverride("background", ShellTheme.MeterTrough(BarHeight));
        bottom.AddChild(_bar);

        _ticker = Line(ShellTheme.Micro);
        _ticker.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _ticker.HorizontalAlignment = HorizontalAlignment.Right;
        bottom.AddChild(_ticker);

        AddChild(_header);
        AddChild(_footer);
    }

    /// <summary>
    /// Shows <paramref name="mission"/> from the pad <paramref name="padWord"/> names, with
    /// <paramref name="latest"/>, the latest event naming that pad, on the ticker. Called per
    /// snapshot; a mission it has not shown before is bound afresh, which snaps the camera and traces
    /// the scene on.
    /// </summary>
    public void Show(string padWord, MissionState mission, SimEvent? latest)
    {
        _padWord = padWord;

        if (_mission?.Id != mission.Id)
        {
            Bind(mission);
        }

        _mission = mission;

        var ticker = latest is null ? "" : EventLogPanel.Plain(latest);
        if (_ticker.Text != ticker)
        {
            _ticker.Text = ticker;
            _ticker.AddThemeColorOverride("font_color", latest is null ? ShellPalette.TextPrimary : EventLogPanel.Tag(latest).Colour);
        }
    }

    /// <summary>
    /// Forgets the trip it shows, so the next <see cref="Show"/> binds afresh whatever mission it is
    /// handed: the scene traced on, the camera snapped and the timeline rebuilt. The panel calls it
    /// when the world is replaced (a demo jump), because mission ids come from the saved ledger and a
    /// relaunch after a jump back re-mints the id it had, which <see cref="Show"/> alone would read as
    /// the trip already bound and go on drawing the old walk. Until the next <see cref="Show"/>,
    /// <see cref="Frame"/> draws nothing.
    /// </summary>
    public void Forget()
    {
        _mission = null;
        _site = null;
        _timeline = null;
    }

    /// <summary>
    /// Draws the trip at <paramref name="tick"/> and <paramref name="subTickPermille"/> of the next
    /// and moves the camera by one frame of <paramref name="delta"/>. Called every frame while the
    /// feed is featured: the scene skips a moment it has drawn, and a camera at rest sets nothing.
    /// <para>
    /// A mined site's sortie is drawn in real seconds, <paramref name="msPerTick"/> a tick
    /// (<see cref="PacedSortie"/>), while the readings stay the kernel's; a <paramref name="msPerTick"/>
    /// of 0, which is a pause and a demo shell, draws the kernel's moment as it is.
    /// </para>
    /// </summary>
    public void Frame(double delta, long tick, int subTickPermille, int msPerTick)
    {
        if (_mission is null || _site is null)
        {
            return;
        }

        if (TripClock.Of(_mission, _site, tick, subTickPermille) is not { } moment)
        {
            // A trip with no moment (cancelled before it left, or lost) has no clock to read: the
            // scene keeps the last frame it drew, and the readings say how it ended rather than go on
            // counting down to a homecoming that will not happen.
            Ended(_mission, _site);
        }
        else
        {
            var step = FrameClock.StepMs(delta);
            var drawn = Paced(moment, _mission, step, msPerTick);

            if (_hasScene && drawn != _shownScene)
            {
                _shownScene = drawn;
                _scene.Present(_mission, drawn);
            }

            // The readings follow the kernel's moment and not the drawn one: the sortie is the same
            // in both, and the rest of what they say is the kernel's.
            if (moment != _shown)
            {
                _shown = moment;
                Readings(_mission, _site, moment);
            }
        }

        Camera(FrameClock.StepMs(delta));
    }

    /// <summary>
    /// The moment the scene draws for <paramref name="moment"/>: the kernel's, paced in real seconds
    /// within a mined sortie. The sortie's clock starts over when the sortie changes, and runs only
    /// while a tick takes time, so a pause stands the drone where the kernel has it. The clock is
    /// seeded from where the kernel is in the slot, never from 0, whenever its continuity was lost
    /// (see <see cref="_msInSortie"/>), and starts at 0 only for a sortie change seen while it ran
    /// continuously at one speed. Only a Working moment counts, because another phase's permille names
    /// no sortie.
    /// </summary>
    private TripMoment Paced(TripMoment moment, MissionState mission, long stepMs, int msPerTick)
    {
        var frame = Engine.GetProcessFrames();
        var continuous = msPerTick > 0 && msPerTick == _lastMsPerTick && frame == _lastFrame + 1;
        (_lastMsPerTick, _lastFrame) = (msPerTick, frame);

        if (moment.Phase != MissionPhase.Working)
        {
            return moment;
        }

        var work = mission.Work;
        var sortie = work.SortieAt(moment.PhasePermille);
        var changed = sortie != _sortie;
        var seed = !continuous || _sortie < 0;
        if (changed)
        {
            (_sortie, _msInSortie) = (sortie, 0);
        }

        if (msPerTick > 0)
        {
            if (seed)
            {
                _msInSortie = (moment.PhasePermille - work.SlotStart(sortie)) * work.WorkTicks * msPerTick / 1000;
            }
            else if (!changed)
            {
                _msInSortie += stepMs;
            }
        }

        return _timeline is null ? moment : PacedSortie.Moment(moment, work, _timeline, _msInSortie, msPerTick);
    }

    private void Bind(MissionState mission)
    {
        _site = ShellContent.Catalog.Stratum(mission.Site);
        _shown = null;
        _shownScene = null;
        _msInSortie = 0;
        _sortie = -1;
        _lastMsPerTick = -1;
        _camera = null;
        _snap = true;

        // Every reading is the new trip's from here, or nothing: a header, bar or ticker left over
        // from the last trip (perhaps another pad's) would describe a craft that is not on screen.
        // The first frame writes the header and bar, and Show writes the ticker straight after this.
        Set(_title, $"{_padWord} · {Labels.Site(mission.Site)} · {Labels.Phase(mission.Phase)}");
        Set(_homeCaption, "");
        Set(_home, "");
        Set(_barCaption, "");
        Set(_barValue, "");
        _bar.Value = 0;
        Set(_ticker, "");

        var timeline = _site is null ? null : DemoTimelines.For(_site.Id, _program(mission.Id), mission.Work);
        _timeline = timeline;

        // Shown before the scene is bound, because a scene that cannot load says so while it binds
        // and the fallback it asks for must be the last word, not one this would then undo.
        _hasScene = timeline is not null;
        _scene.Visible = _hasScene;
        _problem.Visible = !_hasScene;
        _problem.Text = _hasScene ? "" : $"NO SCENE FOR {Labels.Site(mission.Site)}";

        if (_site is not null && timeline is not null)
        {
            _scene.Bind(_site, timeline);
        }

        // A scene bound into a view already sized frames itself now, before its first frame draws.
        Camera(0);
    }

    /// <summary>
    /// The scene could not be drawn (<see cref="MissionScene.Problem"/>): it gives up its art and the
    /// view names the problem in its place, with the readings still over it, so a broken file costs
    /// the picture and not the trip (D11).
    /// </summary>
    private void FallBack()
    {
        _hasScene = false;
        _scene.Visible = false;
        _problem.Visible = true;
        _problem.Text = $"SCENE UNAVAILABLE — {_scene.Problem}";
    }

    /// <summary>
    /// The header, the bar and the ticker's caption for one moment. The phase word is the pad's own
    /// (<see cref="Labels.Phase(MissionPhase)"/>), but ALARM while the pose has the alarm going, so a
    /// presenter reads the alarm in the header as the ring goes up on the scene; the sortie is <see cref="MissionSorties"/>' reading of the same working
    /// permille the drone flies by, so the header never names a sortie the scene is not showing.
    /// </summary>
    private void Readings(MissionState mission, StratumDefinition site, TripMoment moment)
    {
        var word = _hasScene && _scene.Pose is { Alarm: true } ? "ALARM" : Labels.Phase(moment.Phase);
        var sorties = MissionSorties.Of(mission.Work, moment.Phase, moment.PhasePermille);
        var title = $"{_padWord} · {Labels.Site(site.Id)} · {word}";
        if (moment.Phase == MissionPhase.Working && sorties is not null)
        {
            title += $" · {TripHeader.Sortie(sorties)}";
        }

        Set(_title, title);

        var landed = moment.Phase is MissionPhase.Unloading or MissionPhase.Delivered;
        var length = TripClock.TripLength(site, mission.Work);
        Set(_homeCaption, landed ? "LANDED" : "HOME IN");
        Set(_home, landed ? "" : Clock(length - (moment.TripPermille * length / 1000)));

        // The cargo landed in the craft of the site's amount, where the site is mined by sorties;
        // a timed site (the archive) carries no amount, so its one bar is the trip's progress.
        if (sorties is not null && sorties.Amount > 0)
        {
            Set(_barCaption, "CARGO");
            Set(_barValue, $"{Units.FormatCompact(sorties.Mined)}/{Units.FormatCompact(sorties.Amount)}");
            _bar.Value = sorties.Mined * 1000 / sorties.Amount;
        }
        else
        {
            Set(_barCaption, "TRIP");
            Set(_barValue, Units.FormatPermille(moment.TripPermille));
            _bar.Value = moment.TripPermille;
        }
    }

    /// <summary>
    /// The readings of a trip that ended without landing: its phase word in the header (CANCELLED,
    /// LOST), no time until home and an empty bar, because nothing came back.
    /// </summary>
    private void Ended(MissionState mission, StratumDefinition site)
    {
        Set(_title, $"{_padWord} · {Labels.Site(site.Id)} · {Labels.Phase(mission.Phase)}");
        Set(_homeCaption, "");
        Set(_home, "");
        Set(_barCaption, "");
        Set(_barValue, "");
        _bar.Value = 0;
        _shown = null;
    }

    /// <summary>
    /// Moves the window one frame of <paramref name="stepMs"/> toward the frame around the focus.
    /// Its size is the view's shape at once, and only its corner eases, so a resize never shows a
    /// window of the wrong shape and a drag of the console does not swim. A step of zero takes the
    /// target's size at once and keeps the corner (a resize); a new trip takes the target whole.
    /// </summary>
    private void Camera(long stepMs)
    {
        if (!_hasScene || _scene.Canvas is not { } canvas)
        {
            return;
        }

        var shape = ((int)Size.X, (int)Size.Y);
        if (shape.Item1 <= 0 || shape.Item2 <= 0)
        {
            return;
        }

        var focus = _scene.Focus ?? (canvas.Width / 2, canvas.Height / 2);
        var target = PointOfInterest.Frame(canvas, focus, shape);

        double x = target.X, y = target.Y;
        if (_camera is null || _snap)
        {
            _snap = _shown is null;
        }
        else if (_camera is { } at && stepMs > 0)
        {
            var share = 1d - Math.Pow(0.5d, stepMs / (double)EaseHalfLifeMs);
            x = at.X + ((target.X - at.X) * share);
            y = at.Y + ((target.Y - at.Y) * share);

            // Settled within half a unit is settled: an ease is asymptotic, and a window creeping a
            // fraction it can never show would ask the scene to lay itself out every frame for good.
            if (Math.Abs(target.X - x) < 0.5d && Math.Abs(target.Y - y) < 0.5d)
            {
                (x, y) = (target.X, target.Y);
            }
        }
        else if (_camera is { } held)
        {
            // A resize mid-trip keeps the corner where it was, clamped into the canvas at the new
            // size, and lets the next frame ease on from there instead of jumping to the target.
            x = Math.Clamp(held.X, 0, canvas.Width - target.Width);
            y = Math.Clamp(held.Y, 0, canvas.Height - target.Height);
        }

        _camera = (x, y);
        _scene.Crop = ((int)Math.Round(x), (int)Math.Round(y), target.Width, target.Height);
    }

    /// <summary>
    /// The scene to the whole view and the window to the view's new shape in the same frame, then the
    /// strips to the overlay rule, so a drag of the console never shows a frame of the old window
    /// stretched to the new size.
    /// </summary>
    private void Relayout()
    {
        _scene.Position = Vector2.Zero;
        _scene.Size = Size;
        _problem.Position = Vector2.Zero;
        _problem.Size = Size;
        Camera(0);

        var allowed = Size.Y * OverlayPermille / 1000f;
        var header = _header.GetCombinedMinimumSize().Y;
        var footer = _footer.GetCombinedMinimumSize().Y;

        _header.Visible = header <= allowed;
        _footer.Visible = header + footer <= allowed;

        _header.Position = Vector2.Zero;
        _header.Size = new Vector2(Size.X, header);
        _footer.Position = new Vector2(0, Size.Y - footer);
        _footer.Size = new Vector2(Size.X, footer);
    }

    private static void Set(Label label, string text)
    {
        if (label.Text != text)
        {
            label.Text = text;
        }
    }

    private static PanelContainer Strip()
    {
        var strip = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        strip.AddThemeStyleboxOverride("panel", ShellTheme.Scrim());
        return strip;
    }

    private static HBoxContainer Row()
    {
        var row = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        return row;
    }

    /// <summary>
    /// A single micro line that clips rather than widening the strip it sits in. Only for a label
    /// that expands: a clipped label asks for no width, so one that does not expand is drawn at none.
    /// </summary>
    private static Label Line(string style)
    {
        var label = ShellTheme.Text("", style);
        label.ClipText = true;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        label.VerticalAlignment = VerticalAlignment.Center;
        return label;
    }

    /// <summary>
    /// A reading in the value face at micro size: the strips are a line of micro text each, and a
    /// reading at body size would make the header taller than the overlay rule allows at the
    /// console's default height.
    /// </summary>
    private static Label Reading()
    {
        var label = ShellTheme.Text("", ShellTheme.Value);
        label.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        label.VerticalAlignment = VerticalAlignment.Center;
        return label;
    }

    /// <summary>Simulated time as <c>mm:ss</c>. A trip is minutes long, so it never needs the hour.</summary>
    private static string Clock(long ticks) => string.Create(
        CultureInfo.InvariantCulture,
        $"{ticks / Units.TicksPerMinute:00}:{ticks % Units.TicksPerMinute:00}");
}
