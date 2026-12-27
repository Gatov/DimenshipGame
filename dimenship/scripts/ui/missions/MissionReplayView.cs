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
/// A finished trip played again in the Missions panel's main space (mission replay spec, Decision 4):
/// the featured feed's own picture over a row that plays, paces, scrubs and closes it.
/// <para>
/// The picture is a <see cref="MissionFeedView"/> and not a second way to draw a trip, so a replay
/// shows what the player saw. It is this view's own one and not the panel's: a feed is bound by
/// mission id, and the last trip home and its replay have the same id, so one feed for both would
/// go from the landing to the launch without knowing it had been handed another showing.
/// </para>
/// <para>
/// The time is <see cref="MissionReplay"/>'s, run on by this view's frames. The vessel's clock is not
/// read, so the replay plays while the game is paused, and the controls that play, pace, scrub and close it change
/// nothing in the world, which is why they do not go through <see cref="ShellActions"/>.
/// </para>
/// <para>
/// <b>A simulation is played here too, and can never be taken for a trip</b> (trip simulation spec, Decisions 9, 10 and
/// 12). The feed's header opens with a filled <c>SIMULATION</c> chip, its scene line says no craft was sent, a dashed
/// edge stands round the picture, and the same chip stands in the row of controls, which no size of the view drops,
/// where the header goes when the view is short. Its report is the simulation's own, the comparison with the trip as
/// flown first and every bot named as a virtual one. Beside it stand CHANGE CREW, which opens the setup as it was left,
/// and a GIVE button for each bot whose virtual copy flew another program than the bot keeps: the one command a
/// simulation leads to, sent through <see cref="ShellActions.Execute"/>. A real trip's replay offers SIMULATE where its
/// line in the log does.
/// </para>
/// <para>
/// <b>Under the picture stand the trip's lanes, a flown trip's and a simulation's alike</b> (Decisions 13 to 15;
/// <see cref="ReplayLanesView"/>): made once as the replay opens, from the trip it was opened on, since the replay's own
/// record is the trip at the moment on screen. A press on a lane goes to that place as the scrub would; a press on a
/// mark, or on a line of the report that is about a moment, goes to its tick and holds the replay there. The lanes
/// take their height from the picture and are given up whole where it would be left too short to follow
/// (<see cref="ReplayLaneLayout.HeightIn"/>), so the picture and the lanes share a plain control this view lays out:
/// in a box the lanes' height would be a minimum, the console could not be dragged shorter than it, and they would
/// never go. A replay whose trip took another length than it plays wears <see cref="ReplayWords.NewerRules"/> in the
/// row, where SIMULATION stands, and as the scene's line.
/// </para>
/// </summary>
public sealed partial class MissionReplayView : VBoxContainer
{
    /// <summary>Wide enough for the longer of PLAY and PAUSE, so the row does not shift under the pointer as one becomes the other.</summary>
    private const int PlayWidth = 84;

    /// <summary>Wide enough for the longest speed, for the same reason.</summary>
    private const int SpeedWidth = 48;

    private readonly ShellContext _context;
    private readonly MissionFeedView _feed;

    /// <summary>The picture over the lanes, laid out by <see cref="Place"/> and by no container.</summary>
    private readonly Control _body;
    private readonly ReplayLanesView _lanesView;

    /// <summary>The lanes of the trip being played, or null for one with none: a site with no field, the corridor's.</summary>
    private ReplayLanes? _lanes;

    /// <summary>The words of a replay flown under other rules than its trip, in the row every size of the view keeps.</summary>
    private readonly PanelContainer _newer;
    private readonly Button _play;
    private readonly Button _speed;
    private readonly HSlider _scrub;
    private readonly Label _time;

    /// <summary>The word that says this is a simulation, in the one row every size of the view keeps.</summary>
    private readonly PanelContainer _mark;

    private readonly Button _simulate;
    private readonly Button _changeCrew;

    /// <summary>The GIVE buttons, sharing the row's spare width with the scrub so a long program's name cannot widen the console.</summary>
    private readonly HBoxContainer _gifts;

    private MissionReplay? _replay;

    /// <summary>The simulation <see cref="_replay"/> plays, or null while it plays a trip the vessel flew.</summary>
    private SimulatedTrip? _simulation;

    /// <summary>The gifts the row shows, so its buttons are built again only when they change.</summary>
    private IReadOnlyList<ProgramGift> _offered = Array.Empty<ProgramGift>();

    /// <summary>The trip SIMULATE opens the setup on: the one being replayed, while its field is on offer.</summary>
    private MissionId? _again;

    /// <summary>The vessel as last delivered. Set before any replay is.</summary>
    private WorldSnapshot _snapshot = null!;
    private string _padWord = "";

    /// <summary>The standing the feed last took, which it is handed again only when the phase changes.</summary>
    private MissionState? _shown;

    /// <summary>What the row last showed, so its words are built only when they change and not every frame.</summary>
    private (bool Playing, int Speed, long Tick)? _row;

    /// <summary>
    /// Empty room right of the scrub, as wide as the legend lacks there (<see cref="ReplayLaneLayout.LegendSpare"/>).
    /// The legend stands right of the scrub's end and the scrub is the one control of the row that stretches, so
    /// without it the legend has the width of the clock and the buttons and no more, at any size of window.
    /// </summary>
    private readonly Control _legendRoom;

    /// <summary>
    /// The handle is held: time waits for it. Were the replay left to run, it would pull the handle
    /// out from under a pointer that is standing still on the moment the player is looking for.
    /// </summary>
    private bool _dragging;

    /// <summary>The player pressed CLOSE. What stands in the main space next is the panel's to say.</summary>
    public event Action? Closed;

    public MissionReplayView(ShellContext context)
    {
        _context = context;
        _body = new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        _body.Resized += Place;
        AddChild(_body);

        _feed = new MissionFeedView(context.Catalog);
        _feed.MomentPressed += tick => GoTo(tick, hold: true);
        _body.AddChild(_feed);

        _lanesView = new ReplayLanesView { Visible = false };
        _lanesView.Pressed += (tick, mark) => GoTo(tick, hold: mark);
        _body.AddChild(_lanesView);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(row);

        _play = new Button { CustomMinimumSize = new Vector2(PlayWidth, 0) };
        _play.Pressed += () => _replay?.TogglePlay();
        row.AddChild(_play);

        _speed = new Button
        {
            CustomMinimumSize = new Vector2(SpeedWidth, 0),
            TooltipText = "How fast the replay runs. The vessel keeps its own speed.",
        };
        _speed.Pressed += () => _replay?.NextSpeed();
        row.AddChild(_speed);

        _scrub = new HSlider
        {
            MinValue = 0,
            MaxValue = 1000,
            Step = 1,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        _scrub.DragStarted += () => _dragging = true;
        _scrub.DragEnded += _ => _dragging = false;
        _scrub.ValueChanged += value => _replay?.Seek((int)value);
        row.AddChild(_scrub);

        _legendRoom = new Control { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        row.AddChild(_legendRoom);

        _time = ShellTheme.Text("", ShellTheme.Value);
        _time.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        _time.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(_time);

        _mark = ShellTheme.LitChip(SimulationWords.Mark);
        _mark.Visible = false;
        row.AddChild(_mark);

        _newer = ShellTheme.DashedChip(ReplayWords.NewerRules);
        _newer.TooltipText = ReplayWords.NewerRulesTip;
        _newer.Visible = false;
        row.AddChild(_newer);

        _simulate = new Button { Text = SimulationWords.Simulate, Visible = false };
        _simulate.Pressed += () =>
        {
            if (_again is { } trip)
            {
                _context.Actions.SimulationRequested(trip);
            }
        };
        row.AddChild(_simulate);

        _changeCrew = new Button { Text = SimulationWords.ChangeCrew, Visible = false };
        _changeCrew.Pressed += () => _context.Actions.SimulationRequested(null);
        row.AddChild(_changeCrew);

        // The scrub keeps the larger share of the spare width: it is the control, and a gift is a sentence.
        _gifts = new HBoxContainer { Visible = false, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 0.6f };
        _gifts.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        row.AddChild(_gifts);

        var close = new Button { Text = "CLOSE", Icon = IconSlot.Load("control", "close") };
        close.Pressed += () => Closed?.Invoke();
        row.AddChild(close);
    }

    /// <summary>
    /// Shows <paramref name="replay"/> of a trip from the pad <paramref name="padWord"/> names.
    /// Called with every snapshot; a replay already showing is left where it stands. The snapshot says what the trip's
    /// bots are called.
    /// </summary>
    public void Show(string padWord, MissionReplay replay, WorldSnapshot snapshot, SimulatedTrip? simulation)
    {
        _snapshot = snapshot;
        if (!ReferenceEquals(replay, _replay))
        {
            _replay = replay;
            _simulation = simulation;
            _padWord = padWord;
            _shown = null;
            _row = null;
            _dragging = false;
            _feed.Forget();

            // Named as the vessel names its bots now, once: a bot renamed while its replay stands keeps the old name here
            // until the replay is opened again, as the report already shown does.
            _lanes = simulation is not null
                ? simulation.Lanes(snapshot)
                : _context.Catalog.Stratum(replay.Trip.Site) is { } site
                    ? MissionMonitorModel.LanesOf(replay.Trip, site, snapshot)
                    : null;
            _lanesView.Show(_lanes);
            _newer.Visible = replay.UnderNewerRules;
            Place();
            Present(replay, 0);
        }

        Offer(replay, snapshot);
    }

    /// <summary>
    /// Stands the picture over the lanes: the lanes at the height their bots need, or not at all where that would leave
    /// the picture under its least height. Never some of them.
    /// </summary>
    private void Place()
    {
        var gap = GetThemeConstant("separation");
        var high = ReplayLaneLayout.HeightIn((int)_body.Size.Y - gap, _lanes?.Bots.Count ?? 0);

        _lanesView.Visible = high > 0;
        _lanesView.Position = new Vector2(0, _body.Size.Y - high);
        _lanesView.Size = new Vector2(_body.Size.X, high);
        _feed.Position = Vector2.Zero;
        _feed.Beside = high > 0 ? high + gap : 0;
        _feed.Size = new Vector2(_body.Size.X, _body.Size.Y - _feed.Beside);
    }

    /// <summary>
    /// Has the scrub give up the room the legend lacks right of <paramref name="end"/>, the scrub's end in the lanes'
    /// own x. The room there and the scrub's width are reckoned as they would be with nothing given, so the answer
    /// does not move from frame to frame.
    /// </summary>
    private void GiveLegendRoom(float end)
    {
        var given = _legendRoom.Visible ? _legendRoom.Size.X + _legendRoom.GetParentControl().GetThemeConstant("separation") : 0f;
        var spare = _lanesView.Visible
            ? ReplayLaneLayout.LegendSpare(_lanesView.LegendNeed, _lanesView.Size.X - end - given, _scrub.Size.X + given)
            : 0f;
        if (spare > 0f != _legendRoom.Visible || _legendRoom.CustomMinimumSize.X != spare)
        {
            _legendRoom.CustomMinimumSize = new Vector2(spare, 0);
            _legendRoom.Visible = spare > 0f;
        }
    }

    /// <summary>Goes to <paramref name="tick"/> of the trip, and stands there when a mark or a line of the report asked.</summary>
    private void GoTo(long tick, bool hold)
    {
        if (_replay is not { } replay)
        {
            return;
        }

        replay.SeekTick(tick);
        if (hold)
        {
            replay.Hold();
        }
    }

    /// <summary>
    /// What the row offers beside its controls, asked of the vessel as it is now on every snapshot: a bot comes home, is
    /// given the program or loses it to a delete while the replay stands, and a gift must follow each.
    /// </summary>
    private void Offer(MissionReplay replay, WorldSnapshot snapshot)
    {
        var simulation = _simulation;
        _mark.Visible = simulation is not null;
        _changeCrew.Visible = simulation is not null;

        // Asked of the trip as the vessel has it: the replay's own record is the trip at the moment on screen, which is
        // not home until its end. A simulation's record is no trip of the vessel's, so it finds none.
        _again = simulation is null
            && snapshot.Missions.FirstOrDefault(m => m.Id == replay.Mission.Id) is { } trip
            && TripLog.CanSimulate(trip, _context.Catalog)
                ? trip.Id
                : null;
        _simulate.Visible = _again is not null;

        var gifts = simulation is null ? Array.Empty<ProgramGift>() : ProgramGift.Of(simulation.Crew, snapshot);
        if (gifts.SequenceEqual(_offered))
        {
            return;
        }

        _offered = gifts;
        ShellTheme.Clear(_gifts);
        _gifts.Visible = gifts.Count > 0;
        foreach (var gift in gifts)
        {
            var can = gift.Refused is null;

            // Clipped and sharing the spare width, so its full words are its tooltip while it can be pressed, and
            // the reason it cannot while it cannot.
            var button = new Button
            {
                Text = gift.Label,
                ClipText = true,
                TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Disabled = !can,
                TooltipText = gift.Refused ?? gift.Label,
                FocusMode = can ? FocusModeEnum.All : FocusModeEnum.None,
            };

            // Disabled while the kernel would refuse it, so a press is taken; the next snapshot drops the button.
            var command = gift.Command;
            button.Pressed += () => _context.Actions.Execute(command);
            _gifts.AddChild(button);
        }
    }

    /// <summary>
    /// Runs the replay on by a frame and draws it, only while it can be seen: one behind a collapsed
    /// console waits where the player left it, where the live feed has a kernel to catch up with.
    /// </summary>
    public override void _Process(double delta)
    {
        if (_replay is not { } replay || !IsVisibleInTree())
        {
            return;
        }

        if (!_dragging)
        {
            replay.Step(FrameClock.StepMs(delta));
        }

        Present(replay, delta);
    }

    private void Present(MissionReplay replay, double delta)
    {
        if (!ReferenceEquals(replay.Mission, _shown))
        {
            // No ticker: the pad's latest news is about today and not about the trip on screen.
            _shown = replay.Mission;

            // The report stands once the craft is home, as a trip's does. With lanes it is theirs, the same lines with
            // the moment each is about; a trip with none has the plain one. A simulation's is its own either way.
            var home = replay.Mission.Phase == MissionPhase.Delivered;
            var report = !home ? Array.Empty<ReportLine>()
                : _lanes is { } lanes ? lanes.Report
                : Plain(_simulation is { } flown ? flown.Report(_snapshot) : MissionMonitorModel.ReportOf(replay.Mission, _snapshot));
            if (_simulation is not null)
            {
                _feed.Show(
                    _padWord, replay.Mission, report, latest: null, sentence: null,
                    source: SimulationWords.Source, mark: SimulationWords.Mark);
            }
            else
            {
                _feed.Show(
                    $"REPLAY · {_padWord}", replay.Mission, report, latest: null, sentence: null,
                    source: replay.UnderNewerRules ? ReplayWords.NewerRules : null);
            }
        }

        _feed.Frame(delta, replay.Tick, replay.SubTickPermille, replay.MsPerTick);

        // Asked of the scrub each frame: the row's buttons come and go, and the scrub's ends with them.
        var start = _scrub.GlobalPosition.X - _lanesView.GlobalPosition.X + (ShellTheme.SliderGrabberSize / 2f);
        var end = start + _scrub.Size.X - ShellTheme.SliderGrabberSize;
        GiveLegendRoom(end);
        _lanesView.Between(start, end);
        _lanesView.Moment(replay.TicksFromLaunch, replay.SubTickPermille);
        Controls(replay);
    }

    private static IReadOnlyList<ReportLine> Plain(IReadOnlyList<string> lines) =>
        lines.Select(line => new ReportLine(line, null)).ToList();

    private void Controls(MissionReplay replay)
    {
        if (!_dragging)
        {
            _scrub.SetValueNoSignal(replay.Permille);
        }

        var row = (replay.Playing, replay.Speed, replay.Tick);
        if (row == _row)
        {
            return;
        }

        if (_row?.Playing != replay.Playing)
        {
            _play.Text = replay.Playing ? "PAUSE" : "PLAY";
            _play.Icon = IconSlot.Load("control", replay.Playing ? "pause" : "play");
        }

        _row = row;
        _speed.Text = $"×{replay.Speed}";

        // The campaign's own time at this moment of the trip, as the log's lines give it.
        _time.Text = Units.FormatSimTime(replay.Tick);
    }
}
