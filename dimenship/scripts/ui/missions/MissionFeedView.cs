using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The Missions panel's featured feed: one pad's trip as a <see cref="MissionScene"/> filling the
/// whole view, with its readings laid over it on scrim strips (mission monitor spec, Decision 3).
/// <para>
/// <b>The scene fills the view and is never letterboxed.</b> A fitted scene was rejected by the owner's mock: in
/// the default console it used a third of the width and the readings sat on the art.
/// </para>
/// <para>
/// <b>A trip to a field is shown in one frame that holds everybody</b> (trip camera spec): taken as the craft arrives, widened when somebody comes near its edge,
/// never closed in, and eased to (<see cref="FrameEase"/>). It follows nobody: with more than one bot out, a camera on one of them shows whatever stands around it and pans whenever another
/// takes its place.
/// </para>
/// <para>
/// The corridor's camera is on its one bot. Its window is <see cref="PointOfInterest.Frame"/> of the view's own shape around <see cref="MissionScene.Focus"/>, snapped there for a new
/// trip, and after that it stands still while the bot is comfortably in view and goes after it only when it comes within
/// <see cref="FollowMarginPermille"/> of an edge (<see cref="PointOfInterest.Follow"/>), closing 1 - 0.5^(step / <see cref="EaseHalfLifeMs"/>) of the gap per frame
/// of <see cref="FrameClock"/> time.
/// </para>
/// <para>
/// <b>The readings are thin and never beside the picture.</b> A header (pad, site, phase word, what has landed
/// and is aboard, and the time until the craft is at its field and then until it is home), a cargo bar and a ticker of the pad's latest event take at
/// most <see cref="OverlayPermille"/> of the view's height between them (of the view's and its lanes' together in a replay, <see cref="Beside"/>). When the view is too short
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
    /// <summary>
    /// How much of the view's height a trip's frame leaves clear at the top and at the bottom, in permille (trip camera spec, Decision 3). Fixed, and not the strips measured: one that
    /// comes and goes would move the camera.
    /// </summary>
    private const int StripPermille = 100;

    /// <summary>The half-life of the corridor's camera toward its target, in frame milliseconds: a pan of a few hundred.</summary>
    public const int EaseHalfLifeMs = 120;

    /// <summary>
    /// How near an edge of the window the focus may come before the camera follows it, in permille
    /// of the window's width and height: a quarter, so the drone works anywhere in the middle half
    /// of the view with the scene standing still around it.
    /// </summary>
    public const int FollowMarginPermille = 250;

    /// <summary>
    /// The most of the showing's height the overlays may cover, in permille: the view's own, and with it what stands
    /// under the view as part of the same showing (<see cref="Beside"/>).
    /// </summary>
    public const int OverlayPermille = 200;

    private const int BarWidth = 96;
    private const int BarHeight = 4;

    /// <summary>What the header and the bar show, so their words are built only when it changes and not on every new moment.</summary>
    private readonly record struct Shown(MissionPhase Phase, long? Carried, CovertPose? Covert, TripCountdown? Left, long Bar);

    private readonly ContentCatalog _catalog;
    private readonly MissionScene _scene;
    private readonly Label _problem;

    private readonly PanelContainer _header;
    private readonly Label _title;

    /// <summary>
    /// What kind of showing this is when it is no trip of the vessel's: a filled chip that opens the header, and a dashed
    /// edge round the whole picture (trip simulation spec, Decision 9; variant B of <c>docs/art/trip-simulation/</c>).
    /// Hidden and undrawn for every trip the vessel flew, live or played again. The header goes when the view is too
    /// short for it, so whoever shows a mark keeps the word somewhere that does not: the replay's row of controls.
    /// </summary>
    private readonly PanelContainer _mark;
    private readonly Control _edge;
    private string? _marked;

    /// <summary>
    /// What the picture is (demo teaches the miners spec, Decision 5; World Rules §4.3): no picture crosses from a site, so
    /// the scene is drawn from what the bots' logs say, and the feed says so for as long as it draws one. Beside the title
    /// and in the quiet role, because it explains the drawing and is no news of the trip.
    /// </summary>
    public const string Source = "RECONSTRUCTED FROM BOT LOGS";

    /// <summary>
    /// The narrowest view, in pixels, whose header has room for <see cref="Source"/> without cutting the title short. A
    /// marked view is wider by its mark before it shows the line (<see cref="FitSource"/>), since the mark stands first.
    /// </summary>
    private const int SourceWidth = 640;

    private readonly Label _source;
    private readonly Label _homeCaption;
    private readonly Label _home;

    private readonly PanelContainer _footer;

    /// <summary>
    /// The landed trip's report (mining bot programs spec, Decision 6), a strip above the footer: one line a note, in the
    /// micro body role, from <see cref="MissionMonitorModel.ReportOf"/>. Shown once the craft is home and until the pad's
    /// next trip takes the feed, which is when the feed's mission changes.
    /// <para>
    /// <b>A line that is about a moment is a link to it</b> (trip simulation spec, Decision 14): drawn as the event log
    /// draws a link, in the accent and underlined, and a press raises <see cref="MomentPressed"/>. Only a replay hands
    /// such lines; a pad's live feed has no moment to go to, hands none, and its lines are plain labels.
    /// </para>
    /// </summary>
    private readonly PanelContainer _report;

    private readonly GridContainer _reportLines;

    /// <summary>The line that counts the ones left out, second in the grid and hidden while the report fits whole.</summary>
    private Label _reportMore = null!;
    private IReadOnlyList<ReportLine> _reportShown = Array.Empty<ReportLine>();

    /// <summary>
    /// The rocks a bot's pick weighed (trip simulation spec, Decision 17; variant A of <c>docs/art/trip-simulation/</c>),
    /// in columns over the picture's foot where the report stands at a trip's end: a replay hands them at VERBOSE and
    /// during the work, the report stands once the craft is home, so the two never share the place. They take their room
    /// from the picture alone (<see cref="ReplayLaneLayout.Verbose"/>), and a live feed is handed none.
    /// </summary>
    private readonly WeighedRows _weighed;

    /// <summary>The player pressed a line of the report that is about a moment: the tick from the launch it names.</summary>
    public event Action<long>? MomentPressed;

    /// <summary>The most of the view's height the strips may cover with the report beside them, in permille.</summary>
    private const int ReportPermille = 450;

    /// <summary>
    /// The height of what stands under this view as part of the same showing, which is a replay's lanes: the strips'
    /// two limits are reckoned over this view and that together. The lanes take their height from the picture, and
    /// with the limits reckoned over what is left the cargo strip went at the console's usual height and the report
    /// with it, which is where a replay's links to its moments are. So the lanes cost the picture height and no words.
    /// </summary>
    public float Beside
    {
        get => _beside;
        set
        {
            if (value != _beside)
            {
                _beside = value;
                Relayout();
            }
        }
    }

    private float _beside;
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
    /// The corridor's: the window's corner in canvas units, unrounded so a slow ease still moves; null until a presented
    /// moment of the trip is framed, and until then every frame takes its target whole. Kept any sooner, it
    /// would be the dock's (where a trip not yet presented rests), and the camera would then ease from there
    /// to the drone, a pan across a scene just opened.
    /// </summary>
    private (double X, double Y)? _camera;

    /// <summary>
    /// The camera of a trip to a field on its way to the frame it is given (<see cref="MissionScene.FrameFor"/>), and the time since the arrival at the last moment it was
    /// given one for. Null for a trip not yet seen at any moment, whose first frame is taken whole.
    /// </summary>
    private readonly FrameEase _ease = new();

    private long? _framedAt;

    /// <summary>The moment, and the whole tick of its phase, that <see cref="Readings"/> were last worked out for.</summary>
    private (TripMoment Moment, long? PhaseTick)? _shown;

    /// <summary>What the header and the bar last showed; null after a bind or an ending, so the next reading writes them.</summary>
    private Shown? _readings;

    /// <summary>Whether the bound trip's ending is written (<see cref="Ended"/>), so it is written once.</summary>
    private bool _ended;

    /// <summary>The latest event the ticker last worded, so an unchanged one is not worded again.</summary>
    private SimEvent? _lastEvent;

    public MissionFeedView(ContentCatalog catalog)
    {
        _catalog = catalog;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Ignore;
        Resized += Relayout;

        _scene = new MissionScene { Traced = true, Live = true };
        _scene.ProblemFound += FallBack;
        AddChild(_scene);

        _problem = ShellTheme.Wrapped("", ShellTheme.Note);
        _problem.HorizontalAlignment = HorizontalAlignment.Center;
        _problem.VerticalAlignment = VerticalAlignment.Center;
        _problem.Visible = false;
        AddChild(_problem);

        _header = ShellTheme.ScrimStrip();
        var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _header.AddChild(top);

        _mark = ShellTheme.LitChip("");
        _mark.Visible = false;
        top.AddChild(_mark);

        _title = Line(ShellTheme.Caption);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        top.AddChild(_title);

        _source = ShellTheme.Text(Source, ShellTheme.Micro);
        _source.VerticalAlignment = VerticalAlignment.Center;
        top.AddChild(_source);

        _homeCaption = ShellTheme.Text("", ShellTheme.Caption);
        _homeCaption.VerticalAlignment = VerticalAlignment.Center;
        top.AddChild(_homeCaption);

        _home = Reading();
        top.AddChild(_home);

        _footer = ShellTheme.ScrimStrip();
        var bottom = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        _footer.AddChild(bottom);

        _barCaption = ShellTheme.Text("", ShellTheme.Caption);
        _barCaption.VerticalAlignment = VerticalAlignment.Center;
        bottom.AddChild(_barCaption);

        _barValue = Reading();
        bottom.AddChild(_barValue);

        _bar = ShellTheme.PermilleMeter(ShellPalette.Projection, BarHeight, BarWidth);
        _bar.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        bottom.AddChild(_bar);

        _ticker = Line(ShellTheme.Micro);
        _ticker.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _ticker.HorizontalAlignment = HorizontalAlignment.Right;
        bottom.AddChild(_ticker);

        _report = ShellTheme.ScrimStrip();
        _reportLines = new GridContainer { MouseFilter = MouseFilterEnum.Ignore };
        _reportLines.AddThemeConstantOverride("h_separation", ShellPalette.SpaceMd);
        _report.AddChild(_reportLines);
        _report.Visible = false;

        _weighed = new WeighedRows { Visible = false };

        AddChild(_header);
        AddChild(_report);
        AddChild(_weighed);
        AddChild(_footer);

        // Last, so the edge is drawn over the scene and the strips alike.
        _edge = new Control { MouseFilter = MouseFilterEnum.Ignore };
        _edge.Draw += DrawEdge;
        AddChild(_edge);
    }

    /// <summary>The dashed edge of a marked view, half a line in from the view's own so none of it is clipped.</summary>
    private void DrawEdge()
    {
        if (_marked is not null)
        {
            const float line = 1.5f;
            ShellTheme.DrawDashedBox(_edge, _edge.Size, inset: line / 2f, ShellPalette.Projection, line);
        }
    }

    /// <summary>Shows the scene line where there is a scene for it to be about and the header has room for it.</summary>
    private void FitSource() => _source.Visible = _hasScene
        && Size.X >= SourceWidth + (_mark.Visible ? _mark.GetCombinedMinimumSize().X + ShellPalette.SpaceMd : 0f);

    /// <summary>Shows <paramref name="lines"/> in the report strip, rebuilding it only when they change.</summary>
    private void ShowReport(IReadOnlyList<ReportLine> lines)
    {
        if (lines.SequenceEqual(_reportShown))
        {
            return;
        }

        _reportShown = lines;
        ShellTheme.Clear(_reportLines);
        foreach (var line in lines)
        {
            // How a fight came out is what the audience waits for, so it is a size up and in its own colour.
            var label = ShellTheme.Text(line.Text, line.Outcome is null ? ShellTheme.Micro : ShellTheme.Strong);
            if (line.Outcome is { } outcome)
            {
                label.AddThemeColorOverride("font_color", SwarmStrip.ColourOf(outcome));
            }

            label.ClipText = true;
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            label.MouseFilter = MouseFilterEnum.Ignore;
            if (line.At is { } at)
            {
                Link(label, at);
            }

            _reportLines.AddChild(label);
        }

        _reportMore = ShellTheme.Text(string.Empty, ShellTheme.Micro);
        _reportMore.Visible = false;
        _reportMore.MouseFilter = MouseFilterEnum.Ignore;
        _reportMore.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _reportLines.AddChild(_reportMore);
        _reportLines.MoveChild(_reportMore, Math.Min(1, lines.Count));

        Relayout();
    }

    /// <summary>
    /// Shows <paramref name="rows"/> over the picture's foot, the heading first and then a rock each
    /// (<see cref="ReplayReasons.Listed"/>), each lit by its tone, or takes them away when there are none. Asked every
    /// frame by a replay, so unchanged rows are left as they stand, and the feed is laid out again only when their
    /// strip changes height: the heading's tick changes with every tick of a playing replay, and nothing else does.
    /// </summary>
    public void ShowWeighed(IReadOnlyList<ReasonRow> rows)
    {
        if (_weighed.Take(rows))
        {
            Relayout();
        }
    }

    /// <summary>
    /// The lane whose bot or drone is marked in the picture (<see cref="MissionScene.Picked"/>); null, which is every live feed, marks nobody.
    /// </summary>
    public int? Picked
    {
        get => _scene.Picked;
        set => _scene.Picked = value;
    }

    /// <summary>The lane of the bot the viewer is on at the moment drawn, or null with no scene or before a first frame.</summary>
    public int? LaneOn => _hasScene ? _scene.LaneOn : null;

    /// <summary>
    /// Makes <paramref name="label"/> a link to the tick <paramref name="at"/>: the one thing in the feed that takes
    /// the pointer. The strips it stands in let clicks through, which does not keep a child of theirs from taking one.
    /// </summary>
    private void Link(Label label, long at)
    {
        label.AddThemeColorOverride("font_color", ShellPalette.Accent);
        label.MouseFilter = MouseFilterEnum.Stop;
        label.MouseDefaultCursorShape = CursorShape.PointingHand;
        label.Draw += () =>
        {
            var font = label.GetThemeFont("font");
            var size = label.GetThemeFontSize("font_size");
            var wide = Mathf.Min(label.Size.X, font.GetStringSize(label.Text, HorizontalAlignment.Left, -1, size).X);
            var y = ((label.Size.Y + font.GetAscent(size) - font.GetDescent(size)) / 2f) + 1.5f;
            label.DrawLine(new Vector2(0, y), new Vector2(wide, y), ShellPalette.Accent, 1f);
        };
        label.GuiInput += @event =>
        {
            if (@event is InputEventMouseButton { ButtonIndex: MouseButton.Left, Pressed: true })
            {
                // Accepted first: whoever hears the press may rebuild the report, and this label with it.
                label.AcceptEvent();
                MomentPressed?.Invoke(at);
            }
        };
    }

    /// <summary>
    /// Shows <paramref name="mission"/> from the pad <paramref name="padWord"/> names, with
    /// <paramref name="latest"/>, the latest news naming that pad, on the ticker in
    /// <paramref name="sentence"/>'s words. Called per snapshot; a mission it has not shown before is
    /// bound afresh, which snaps the camera and brings the scene up again. The one it is showing is not bound again when its
    /// craft arrives and its run is known: the scene takes the field where it stands (<see cref="MissionScene.Reveal"/>).
    /// <paramref name="report"/> is the trip's report, a line each (<see cref="MissionMonitorModel.ReportOf"/>, or a
    /// replay's <see cref="ReplayLanes.Report"/>, whose lines about a moment are links to it). It is handed
    /// over in words because the bots' names in it are the snapshot's, which this view does not see.
    /// <paramref name="source"/> is the scene line, <see cref="Source"/> when null; <paramref name="mark"/> is the word of
    /// a showing that is no trip of the vessel's, and null for every trip that is.
    /// </summary>
    public void Show(
        string padWord, MissionState mission, IReadOnlyList<ReportLine> report, SimEvent? latest, string? sentence,
        string? source = null, string? mark = null)
    {
        _padWord = padWord;
        Set(_source, source ?? Source);
        if (mark != _marked)
        {
            _marked = mark;
            _mark.Visible = mark is not null;
            _mark.GetChild<Label>(0).Text = mark ?? "";
            FitSource();
            _edge.QueueRedraw();
        }

        if (_mission?.Id != mission.Id)
        {
            Bind(mission);
        }
        else if (_hasScene)
        {
            _scene.Reveal(mission);
        }

        _mission = mission;
        ShowReport(report);

        if (!ReferenceEquals(latest, _lastEvent))
        {
            _lastEvent = latest;
            EventLogPanel.ShowNews(_ticker, latest, sentence);
        }
    }

    /// <summary>
    /// Makes the next <see cref="Show"/> bind afresh, even of the mission already bound: a trip played
    /// again from its launch is a new showing, and one mission id cannot say so.
    /// </summary>
    public void Forget() => _mission = null;

    /// <summary>
    /// Draws the trip at <paramref name="tick"/> and <paramref name="subTickPermille"/> of the next
    /// and moves the camera by one frame of <paramref name="delta"/>. Called every frame while the
    /// feed is featured: the scene skips a moment it has drawn, and a camera at rest sets nothing.
    /// <para>
    /// A rock field's trip is drawn on the kernel's clock, as the run flies it (mining bot programs spec, Decision 9); only
    /// the craft's shift is timed in real seconds, <paramref name="msPerTick"/> a tick (<see cref="CraftShift.At"/>), and a
    /// <paramref name="msPerTick"/> of 0, which is a demo shell, draws the kernel's moment as it is.
    /// </para>
    /// <para>
    /// <paramref name="runningMsPerTick"/> is the real length of a tick at the speed the trip is played at, a demo's too: the camera must keep up with
    /// the bots there as anywhere (<see cref="FrameEase"/>).
    /// </para>
    /// </summary>
    public void Frame(double delta, long tick, int subTickPermille, int msPerTick, int runningMsPerTick)
    {
        if (_mission is null || _site is null)
        {
            return;
        }

        if (TripClock.Of(_mission, _site, tick, subTickPermille) is not { } moment)
        {
            // A trip with no moment (cancelled before it left) has no clock to read: the
            // scene keeps the last frame it drew, and the readings say how it ended rather than go on
            // counting down to a homecoming that will not happen.
            Ended(_mission, _site);
        }
        else
        {
            // A field's trip is drawn on the kernel's clock, as the run flies it (mining bot programs spec, Decision 9). The
            // craft's shift is read from the same clock, so it lasts its real time whatever the transit's length.
            var sub = TripClock.PhaseSubPermille(_mission, _site, tick, subTickPermille);
            if (_hasScene)
            {
                _scene.Present(moment, CraftShift.At(moment, _mission, _site, tick, subTickPermille, msPerTick), sub);
            }

            // And again as each whole tick of the phase is reached, which is when a load lands or is cut: a permille of the
            // work is part of a tick, and the header would trail the rocks until the next one.
            var shown = (moment, TripClock.PhaseMilliTicks(_mission, _site, tick, subTickPermille) / 1000);
            if (shown != _shown || (_hasScene && _scene.Pose?.Covert != _readings?.Covert))
            {
                _shown = shown;
                Readings(_mission, _site, moment, tick, sub);
            }
        }

        Camera(FrameClock.StepMs(delta), runningMsPerTick);
    }

    private void Bind(MissionState mission)
    {
        _site = _catalog.Stratum(mission.Site);
        _shown = null;
        _ended = false;
        _camera = null;
        _framedAt = null;

        // Every reading is the new trip's from here, or nothing: a header, bar or ticker left over
        // from the last trip (perhaps another pad's) would describe a craft that is not on screen.
        // The first frame writes the header and bar, and Show writes the ticker straight after this.
        Set(_title, Title(mission.Site, Labels.Phase(mission.Phase)));
        ClearReadings();
        Set(_ticker, "");
        _lastEvent = null;

        var timeline = _site is null ? null : SiteTimelines.For(mission, _catalog);

        // Shown before the scene is bound, because a scene that cannot load says so while it binds
        // and the fallback it asks for must be the last word, not one this would then undo.
        ShowScene(timeline is null ? $"NO SCENE FOR {Labels.Site(mission.Site)}" : null);

        if (_site is not null && timeline is not null)
        {
            _scene.Bind(_site, timeline, mission);
        }

        // A scene bound into a view already sized frames itself now, before its first frame draws.
        Camera(0, 0);
    }

    /// <summary>
    /// The scene could not be drawn (<see cref="MissionScene.Problem"/>): it gives up its art and the
    /// view names the problem in its place, with the readings still over it, so a broken file costs
    /// the picture and not the trip (D11).
    /// </summary>
    private void FallBack() => ShowScene($"SCENE UNAVAILABLE — {_scene.Problem}");

    /// <summary>Shows the scene, or in its place <paramref name="problem"/>, the words for why there is none.</summary>
    private void ShowScene(string? problem)
    {
        _hasScene = problem is null;
        _scene.Visible = _hasScene;
        FitSource();
        ShellTheme.Say(_problem, problem);
    }

    /// <summary>
    /// The header, the bar and the ticker's caption for one moment. The phase word is the pad's own
    /// (<see cref="Labels.Phase(MissionPhase)"/>), but RECORDING while
    /// the bot records, with whether it is disguised and what its recorder's clock reads: the half hour it films in half a
    /// minute is told by those numerals, and that it is hiding is told in words and never by its colour alone. What has landed and
    /// what is aboard are <see cref="MissionProgress"/>' reading of the same moment of the work the miners fly by, so the
    /// header never counts a load the scene has not put down.
    /// </summary>
    private void Readings(MissionState mission, StratumDefinition site, TripMoment moment, long tick, int phaseSubPermille)
    {
        var covert = _hasScene ? _scene.Pose?.Covert : null;
        var progress = MissionProgress.Of(mission, moment.PhasePermille, phaseSubPermille);
        var left = TripClock.Countdown(mission, site, tick);

        // The cargo landed in the craft of the hold, where the site is a rock field;
        // a timed site (the corridor) carries no amount, so its one bar is the trip's progress. A field not yet seen has no
        // cargo to measure either, and its bar is the way there.
        var cargo = progress is { Hold: > 0 } ? progress : null;
        var key = new Shown(moment.Phase, progress?.Carried, covert, left, cargo?.Landed ?? moment.BarPermille);
        if (key == _readings)
        {
            return;
        }

        _readings = key;

        var title = Title(site.Id, Word(moment.Phase, covert));
        if (moment.Phase == MissionPhase.Working && progress is not null)
        {
            title += $" · {TripHeader.Progress(progress)}";
        }

        Set(_title, title);

        Set(_homeCaption, left is { } counting ? TripHeader.Caption(counting) : TripHeader.Over(moment.Phase));
        Set(_home, left is { } until ? TripClock.Text(until.Ticks) : "");

        if (cargo is not null)
        {
            Set(_barCaption, "CARGO");
            // A site with an amount names its item; one that did not would read as a bare number,
            // Labels' guard for an id it does not know, rather than as a unit the item lacks.
            var item = mission.Work?.Item ?? default;
            Set(_barValue, $"{Labels.ShortQuantity(item, cargo.Landed)}/{Labels.ShortQuantity(item, cargo.Hold)}");
            _bar.Value = ShellMath.Permille(cargo.Landed, cargo.Hold);
        }
        else
        {
            Set(_barCaption, moment.TripPermille is null ? "TO SITE" : "TRIP");
            Set(_barValue, Units.FormatPermille(moment.BarPermille));
            _bar.Value = moment.BarPermille;
        }
    }

    /// <summary>The header's word for a moment: the phase, or what a covert bot is doing.</summary>
    private static string Word(MissionPhase phase, CovertPose? covert) => covert switch
    {
        { Recording: true, Disguised: true } => $"RECORDING · DISGUISED · {covert.Timecode}",
        { Recording: true } => $"RECORDING · {covert.Timecode}",
        _ => Labels.Phase(phase),
    };

    /// <summary>
    /// The readings of a trip that ended before it left: its phase word in the header (CANCELLED), no time
    /// until home and an empty bar, because nothing went out. Written once a trip: the frame calls it every
    /// frame such a trip stays featured.
    /// </summary>
    private void Ended(MissionState mission, StratumDefinition site)
    {
        if (_ended)
        {
            return;
        }

        _ended = true;
        Set(_title, Title(site.Id, Labels.Phase(mission.Phase)));
        ClearReadings();
        _shown = null;
    }

    /// <summary>Empties the time until home and the bar, which only a moment of a trip under way writes again.</summary>
    private void ClearReadings()
    {
        Set(_homeCaption, "");
        Set(_home, "");
        Set(_barCaption, "");
        Set(_barValue, "");
        _bar.Value = 0;
        _readings = null;
    }

    /// <summary>The header's words: the pad, the site and <paramref name="word"/> (<see cref="Word"/>).</summary>
    private string Title(StratumId site, string word) => $"{_padWord} · {Labels.Site(site)} · {word}";

    /// <summary>
    /// Moves the camera by one frame of <paramref name="stepMs"/>. A trip to a field eases to the frame it is given (trip camera spec, Decision 6), and takes it whole where nobody
    /// watched it get there: at the first moment of a trip, a moment that was jumped to, and under reduce motion. The corridor's window follows its bot: its size is the
    /// view's shape at once, and only its corner eases.
    /// </summary>
    private void Camera(long stepMs, int msPerTick)
    {
        if (!_hasScene || _scene.FrameFor(Shape) is not { } frame)
        {
            _scene.Crop = Window(stepMs) ?? _scene.Crop;
            return;
        }

        var now = _scene.SinceArrival;
        if (_framedAt is not { } was || now is not { } at || FieldReveal.IsJump(was, at) || Settings.Current.Graphics.ReduceMotion)
        {
            _ease.Cut(frame);
        }
        else
        {
            _ease.Step(frame, stepMs, msPerTick);
        }

        _framedAt = now;
        _scene.Look(_ease.At!.Value, _ease.Settled);
    }

    /// <summary>The view as a frame is worked out for it: a tenth of its height at the top and at the bottom is kept clear for the strips, whatever they come to.</summary>
    private FrameShape Shape => new((int)Size.X, (int)Size.Y, StripPermille, StripPermille);

    /// <summary>
    /// The window <see cref="Camera"/> shows after one frame of <paramref name="stepMs"/>, with the
    /// camera moved to it; null with no scene or a view with no area, which leaves the camera alone.
    /// </summary>
    private (int X, int Y, int Width, int Height)? Window(long stepMs)
    {
        if (!_hasScene || _scene.Canvas is not { } canvas || _scene.WindowFor(Size) is not { } target)
        {
            return null;
        }

        double x = target.X, y = target.Y;
        if (_camera is { } at && stepMs > 0)
        {
            // Where the camera follows to from where it stands, which is where it stands while the
            // focus is far enough from every edge: the target centred on the focus is only a snap's.
            var focus = _scene.Focus ?? (canvas.Width / 2, canvas.Height / 2);
            var current = ((int)Math.Round(at.X), (int)Math.Round(at.Y), target.Width, target.Height);
            target = _scene.InView is { } span
                ? PointOfInterest.Hold(canvas, current, focus, span, FollowMarginPermille)
                : PointOfInterest.Follow(canvas, current, focus, FollowMarginPermille);

            var share = 1d - Math.Pow(0.5d, stepMs / (double)EaseHalfLifeMs);
            x = at.X + ((target.X - at.X) * share);
            y = at.Y + ((target.Y - at.Y) * share);

            // Settled within half a unit is settled: an ease is asymptotic, and a window creeping a
            // fraction it can never show would ask the scene to move every frame for good.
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

        if (_camera is not null || _shown is not null)
        {
            _camera = (x, y);
        }

        return ((int)Math.Round(x), (int)Math.Round(y), target.Width, target.Height);
    }

    /// <summary>
    /// The scene to the whole view and the window to the view's new shape in the same frame, then the
    /// strips to the overlay rule, so a drag of the console never shows a frame of the old window
    /// stretched to the new size.
    /// </summary>
    private void Relayout()
    {
        if (_hasScene && _scene.FrameFor(Shape) is { } frame)
        {
            // Whole and not eased to: a drag of the console would otherwise swim after the pointer. Only for a new size, since a strip that
            // came or went changes nothing in the frame, and the verbose rows come in the very frame the craft arrives: a cut there would
            // take away the opening.
            if (_scene.Size != Size)
            {
                _ease.Cut(frame);
                _scene.SetShape(Size, frame);
            }
        }
        else
        {
            _scene.SetShape(Size, Window(0) ?? _scene.Crop);
        }

        _problem.Size = Size;

        var reckoned = Size.Y + _beside;
        var allowed = reckoned * OverlayPermille / 1000f;
        var header = _header.GetCombinedMinimumSize().Y;
        var footer = _footer.GetCombinedMinimumSize().Y;

        FitSource();
        _header.Visible = header <= allowed;
        _edge.Size = Size;
        _edge.QueueRedraw();
        _footer.Visible = header + footer <= allowed;

        _header.Size = new Vector2(Size.X, header);
        _footer.Position = new Vector2(0, Size.Y - footer);
        _footer.Size = new Vector2(Size.X, footer);

        // The report stands on the footer, and only where the strips still leave most of the scene in sight.
        var room = (reckoned * ReportPermille / 1000f) - header - footer;
        var report = _reportShown.Count > 0 ? ReportHeight(room) : 0f;
        _report.Visible = _reportShown.Count > 0 && _footer.Visible && report <= room;
        _report.Position = new Vector2(0, Size.Y - footer - report);
        _report.Size = new Vector2(Size.X, report);

        // The rows stand on the footer too, in whatever of the picture the two strips leave.
        var under = _footer.Visible ? footer : 0f;
        var weighed = _weighed.Fit(Size.X, Size.Y - (_header.Visible ? header : 0f) - under);
        _weighed.Visible = weighed > 0f;
        _weighed.Position = new Vector2(0, Size.Y - under - weighed);
        _weighed.Size = new Vector2(Size.X, weighed);

        _scene.Covered = (
            _header.Visible ? header : 0f,
            under + (_report.Visible ? report : 0f) + weighed);
    }

    /// <summary>
    /// The verbose rows, drawn: a scrim as wide as the view and the rows on it a column at a time, as
    /// <see cref="ReplayLaneLayout.Verbose"/> stands them. It draws strings and builds no label, because the rows
    /// change with every decision of the bot picked and a replay scrubbed across a trip crosses dozens.
    /// </summary>
    private sealed partial class WeighedRows : Control
    {
        private static readonly StyleBoxFlat Back = ShellTheme.Scrim();

        private IReadOnlyList<ReasonRow> _rows = Array.Empty<ReasonRow>();

        /// <summary>The room last given by <see cref="Fit"/>, which rows taken since are planned in.</summary>
        private float _width;
        private float _room;

        /// <summary>How the rows held stand in that room, and the cells that makes of them (<see cref="ReplayReasons.Shown"/>).</summary>
        private VerboseRows _plan;
        private IReadOnlyList<ReasonRow> _cells = Array.Empty<ReasonRow>();

        public WeighedRows()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            ClipContents = true;
        }

        /// <summary>
        /// Takes <paramref name="rows"/> to show and stands them in the room last given; true when their strip is
        /// another height for it, which is when the feed around it has to be laid out again.
        /// </summary>
        public bool Take(IReadOnlyList<ReasonRow> rows)
        {
            if (rows.SequenceEqual(_rows))
            {
                return false;
            }

            var high = _plan.Rows;
            _rows = rows;
            Plan();
            return _plan.Rows != high;
        }

        /// <summary>
        /// Decides how the rows stand in a view <paramref name="width"/> wide with <paramref name="room"/> of height,
        /// and answers the height of their strip: 0 for no rows, or where not even the first and a count of the rest fit.
        /// </summary>
        public float Fit(float width, float room)
        {
            _width = width;
            _room = room;
            Plan();
            return ReplayLaneLayout.VerboseHeight(_plan.Rows);
        }

        /// <summary>A column is as wide as the widest row, and one wider than the view is one column, cut.</summary>
        private void Plan()
        {
            var plan = default(VerboseRows);
            if (_rows.Count > 0)
            {
                var font = GetThemeDefaultFont();
                var widest = _rows.Max(row => font.GetStringSize(row.Text, HorizontalAlignment.Left, -1, ShellPalette.FontMicro).X);
                plan = ReplayLaneLayout.Verbose(_rows.Count, widest, _width, _room);
            }

            _plan = plan;
            _cells = ReplayReasons.Shown(_rows, plan);
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (_cells.Count == 0)
            {
                return;
            }

            DrawStyleBox(Back, new Rect2(Vector2.Zero, Size));

            var font = GetThemeDefaultFont();
            var size = ShellPalette.FontMicro;
            var wide = (Size.X - (2 * ReplayLaneLayout.VerboseInsetX) - ((_plan.Columns - 1) * ReplayLaneLayout.VerboseGap)) / _plan.Columns;
            var baseline = (ReplayLaneLayout.TextLine + font.GetAscent(size) - font.GetDescent(size)) / 2f;
            for (var i = 0; i < _cells.Count; i++)
            {
                var at = new Vector2(
                    ReplayLaneLayout.VerboseInsetX + ((i / _plan.Rows) * (wide + ReplayLaneLayout.VerboseGap)),
                    ReplayLaneLayout.VerboseInsetY + ((i % _plan.Rows) * ReplayLaneLayout.TextLine) + baseline);
                DrawString(font, at, _cells[i].Text, HorizontalAlignment.Left, Mathf.Max(1f, wide), size, Colour(_cells[i].Tone));
            }
        }

        /// <summary>
        /// The rock chosen and the heading are the brightest, the rocks left behind it lit, the refused dim: the eye
        /// finds the one row the pick came down to without reading sixteen.
        /// </summary>
        private static Color Colour(RowTone tone) => tone switch
        {
            RowTone.Heading or RowTone.Chosen => ShellPalette.TextTitle,
            RowTone.Refused => ShellPalette.TextDim,
            _ => ShellPalette.TextPrimary,
        };
    }

    /// <summary>
    /// The report's height, its lines in as few columns side by side as bring it within <paramref name="room"/> and never
    /// more than hold the longest line whole. Two bots on Nearest Rock leave two to eight lines, and at the console's
    /// usual height a single column of more than three was over the limit, so the longest reports were not shown at all.
    /// Where the most columns there are do not hold it, its middle is left out, as <see cref="ReportLine.LeftOut"/> says.
    /// </summary>
    private float ReportHeight(float room)
    {
        LeaveOut(0);
        var widest = _reportLines.GetChildren().OfType<Label>()
            .Max(line => line.GetThemeFont("font").GetStringSize(line.Text, HorizontalAlignment.Left, -1, line.GetThemeFontSize("font_size")).X);
        var most = Math.Max(1, (int)(Size.X / (widest + (2 * ShellPalette.SpaceMd))));

        _reportLines.Columns = 1;
        while (_report.GetCombinedMinimumSize().Y > room && _reportLines.Columns < most)
        {
            _reportLines.Columns++;
        }

        for (var rows = (_reportShown.Count - 1) / _reportLines.Columns; rows > 0 && _report.GetCombinedMinimumSize().Y > room; rows--)
        {
            if (ReportLine.LeftOut(_reportShown.Count, rows * _reportLines.Columns) is not { } left)
            {
                break;
            }

            LeaveOut(left);
        }

        return _report.GetCombinedMinimumSize().Y;
    }

    /// <summary>Hides <paramref name="count"/> of the report's lines after the first and counts them in their place, or shows them all for 0.</summary>
    private void LeaveOut(int count)
    {
        _reportMore.Text = count > 0 ? ReplayWords.MoreLines(count) : string.Empty;
        _reportMore.Visible = count > 0;
        var at = 0;
        foreach (var line in _reportLines.GetChildren().OfType<Label>().Where(line => line != _reportMore))
        {
            line.Visible = at == 0 || at > count;
            at++;
        }
    }

    private static void Set(Label label, string text)
    {
        if (label.Text != text)
        {
            label.Text = text;
        }
    }

    /// <summary>
    /// A single micro line that clips rather than widening the strip it sits in. Only for a label
    /// that expands: a clipped label asks for no width, so one that does not expand is drawn at none.
    /// </summary>
    private static Label Line(string style)
    {
        var label = ShellTheme.Clipped("", style);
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
        var label = ShellTheme.Reading(ShellPalette.FontMicro);
        label.VerticalAlignment = VerticalAlignment.Center;
        return label;
    }
}
