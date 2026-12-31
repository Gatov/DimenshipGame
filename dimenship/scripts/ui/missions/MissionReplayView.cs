using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Computing;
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
/// <para>
/// <b>Over the picture of a simulated fight stand its twenty swarms</b> (<see cref="SwarmStrip"/>; fighter programs spec, Decision 6), of which the one that
/// plays is marked. A press raises <see cref="FightPicked"/>, and what plays then is the model's to say. Where the console is short the strip goes after the lanes
/// (<see cref="ReplayLaneLayout.SwarmLineIn"/>).
/// </para>
/// <para>
/// <b>Under the lanes one line says what a bot is doing and which rule made it so</b> (Decisions 16 and 17; variant A of
/// <c>docs/art/trip-simulation/</c>, the owner's choice). The bot is the one the player pressed
/// (<see cref="MissionMonitorModel.PickedLane"/>), and before any press the one the picture follows, so the sentence is
/// never about a bot out of sight; its name on its lane is lit behind a pointer. The line has its place wherever the
/// lanes have and is empty outside the work, so nothing moves when a sentence comes, and it goes with the lanes. At
/// VERBOSE the rocks that bot's pick weighed stand over the picture's foot (<see cref="MissionFeedView.ShowWeighed"/>).
/// This view words nothing and works no cause out: the sentence and the rows are
/// <see cref="MissionMonitorModel.Reasons"/>', asked again only when the tick or the lane changes.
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

    /// <summary>The fights of a simulation, laid out by <see cref="Place"/> over the picture; hidden for every other replay.</summary>
    private readonly SwarmStrip _swarms;

    /// <summary>The model the replay is of: its lanes, its reasons and the lane picked are read from it, and a press on a lane told to it.</summary>
    private MissionMonitorModel? _model;

    /// <summary>The line under the lanes, laid out by <see cref="Place"/> with them, and its words.</summary>
    private readonly PanelContainer _sentence;
    private readonly Label _said;

    /// <summary>The room between the lanes' band, which ends in a margin of its own, and the sentence's box.</summary>
    private const int SentenceLead = 2;

    /// <summary>
    /// What the model was last asked with: the reasons, the pick, the lane the picture is on, the tick, whether the
    /// lanes show and whether the rows are wanted. A replay standing still asks nothing again, and one playing asks
    /// once a tick and not once a frame.
    /// </summary>
    private (ReplayReasons? Reasons, int? Picked, int? Followed, long Tick, bool Lanes, bool Verbose)? _asked;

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

    /// <summary>The gap between two controls of the row, which the legend's room is reckoned with.</summary>
    private const int RowGap = ShellPalette.SpaceMd;

    /// <summary>
    /// The handle is held: time waits for it. Were the replay left to run, it would pull the handle
    /// out from under a pointer that is standing still on the moment the player is looking for.
    /// </summary>
    private bool _dragging;

    /// <summary>The player pressed CLOSE. What stands in the main space next is the panel's to say.</summary>
    public event Action? Closed;

    /// <summary>The player asked for another of the simulation's twenty fights, by its place from 0.</summary>
    public event Action<int>? FightPicked;

    public MissionReplayView(ShellContext context)
    {
        _context = context;
        _body = new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore };
        _body.Resized += Place;
        AddChild(_body);

        _feed = new MissionFeedView(context.Catalog);
        _feed.MomentPressed += tick => GoTo(tick, hold: true);
        _body.AddChild(_feed);

        _swarms = new SwarmStrip { Visible = false };
        _swarms.Picked += swarm => FightPicked?.Invoke(swarm);
        _body.AddChild(_swarms);

        _lanesView = new ReplayLanesView { Visible = false };
        _lanesView.Pressed += (tick, mark) => GoTo(tick, hold: mark);
        _lanesView.LanePicked += lane => _model?.PickLane(lane);
        _body.AddChild(_lanesView);

        _sentence = new PanelContainer { Visible = false };
        _sentence.AddThemeStyleboxOverride("panel", ShellTheme.LineBox());
        _said = ShellTheme.Clipped("", ShellTheme.Tag);
        _said.VerticalAlignment = VerticalAlignment.Center;
        _said.MouseFilter = MouseFilterEnum.Ignore;
        _sentence.AddChild(_said);
        _body.AddChild(_sentence);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", RowGap);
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

        _time = ShellTheme.Reading(ShellPalette.FontMicro);
        _time.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(_time);

        _mark = ShellTheme.LitChip(SimulationWords.Mark);
        _mark.Visible = false;
        row.AddChild(_mark);

        _newer = ShellTheme.DashedChip(ReplayWords.NewerRules);
        _newer.TooltipText = ReplayWords.NewerRulesTip;
        _newer.Visible = false;
        row.AddChild(_newer);

        // Seen only beside a replay of a trip that offers its field, which is the one it opens the setup on.
        _simulate = new Button { Text = SimulationWords.Simulate, Visible = false };
        _simulate.Pressed += () => _context.Actions.SimulationRequested(_replay!.Mission.Id);
        row.AddChild(_simulate);

        _changeCrew = new Button { Text = SimulationWords.ChangeCrew, Visible = false };
        _changeCrew.Pressed += () => _context.Actions.SimulationRequested(null);
        row.AddChild(_changeCrew);

        // The scrub keeps the larger share of the spare width: it is the control, and a gift is a sentence.
        _gifts = new HBoxContainer { Visible = false, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 0.6f };
        row.AddChild(_gifts);

        var close = new Button { Text = "CLOSE", Icon = IconSlot.Load("control", "close") };
        close.Pressed += () => Closed?.Invoke();
        row.AddChild(close);
    }

    /// <summary>
    /// Shows the replay <paramref name="model"/> has open, of a trip from the pad <paramref name="padWord"/> names, over
    /// its lanes (<see cref="MissionMonitorModel.Lanes"/>). Called with every snapshot; a replay already showing is left
    /// where it stands. The snapshot is the vessel as it is now, which the row's offers are asked of.
    /// </summary>
    public void Show(string padWord, MissionMonitorModel model, WorldSnapshot snapshot)
    {
        if (model.Replay is not { } replay)
        {
            return;
        }

        _model = model;
        if (!ReferenceEquals(replay, _replay))
        {
            _replay = replay;
            _simulation = model.Simulation;
            _padWord = padWord;
            _shown = null;
            _row = null;
            _asked = null;
            _dragging = false;
            _feed.Forget();

            _lanesView.Show(model.Lanes);
            _newer.Visible = replay.UnderNewerRules;
            if (_simulation is { } simulation)
            {
                _swarms.Show(simulation);
            }

            Place();
            Present(replay, 0);
        }

        Offer(replay, snapshot);
    }

    /// <summary>
    /// Stands the picture over the lanes and the lanes over their sentence: the lanes at the height their bots need
    /// with the sentence's line under them, or neither where that would leave the picture under its least height.
    /// Never some of the lanes, and never the lanes without the line. A simulated fight's strip takes its height over the picture before
    /// the lanes ask for theirs.
    /// </summary>
    private void Place()
    {
        var gap = GetThemeConstant("separation");
        var over = _simulation?.Fights is null ? 0 : ReplayLaneLayout.SwarmLineIn((int)_body.Size.Y);
        var high = ReplayLaneLayout.HeightIn((int)_body.Size.Y - over - gap, _model?.Lanes?.All.Count ?? 0);
        var line = high > 0 ? ReplayLaneLayout.SentenceLine : 0;

        _swarms.Visible = over > 0;
        _swarms.Size = new Vector2(_body.Size.X, Math.Max(0, over - gap));
        _lanesView.Visible = high > 0;
        _lanesView.Position = new Vector2(0, _body.Size.Y - line - high);
        _lanesView.Size = new Vector2(_body.Size.X, high);
        _sentence.Visible = high > 0;
        _sentence.Position = new Vector2(0, _body.Size.Y - line + SentenceLead);
        _sentence.Size = new Vector2(_body.Size.X, Math.Max(0, line - SentenceLead));
        var under = high > 0 ? high + line + gap : 0;
        _feed.Beside = over + under;
        _feed.Position = new Vector2(0, over);
        _feed.Size = new Vector2(_body.Size.X, _body.Size.Y - over - under);
    }

    /// <summary>
    /// Shows what the model says of this moment (<see cref="MissionMonitorModel.Said"/>): the sentence in its line, the
    /// name to light on the lanes, and the rows over the picture's foot. Whose sentence it is, which name is lit and
    /// when there are rows are the model's to decide; this asks again only when what it asks with has changed, since a
    /// playing replay comes here every frame.
    /// </summary>
    private void Say(MissionReplay replay)
    {
        var asked = (_model?.Reasons, _model?.PickedLane, _feed.LaneOn, replay.TicksFromLaunch, _lanesView.Visible, _context.Verbose);
        if (asked == _asked)
        {
            return;
        }

        _asked = asked;
        var said = _model?.Said(_feed.LaneOn, replay.TicksFromLaunch, _lanesView.Visible, _context.Verbose) ?? ReplaySaid.Nothing;
        if (_said.Text != said.Sentence)
        {
            _said.Text = said.Sentence;

            // Cut short at the view's width and never wrapped, so the whole of it is here.
            _sentence.TooltipText = said.Sentence;
        }

        _feed.ShowWeighed(said.Rows);
        _lanesView.Mark(said.Marked);
    }

    /// <summary>
    /// Has the scrub give up the room the legend lacks right of <paramref name="end"/>, the scrub's end in the lanes'
    /// own x. The room there and the scrub's width are reckoned as they would be with nothing given, so the answer
    /// settles and does not chase itself: at once where the scrub alone stretches, and over a few frames while a GIVE
    /// button shares the row's spare width with it.
    /// </summary>
    private void GiveLegendRoom(float end)
    {
        var given = _legendRoom.Visible ? _legendRoom.Size.X + RowGap : 0f;
        var spare = _lanesView.Visible
            ? ReplayLaneLayout.LegendSpare(_lanesView.LegendNeed, _lanesView.Size.X - end - given, _scrub.Size.X + given)
            : 0f;
        if (_legendRoom.CustomMinimumSize.X != spare)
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
        _simulate.Visible = simulation is null
            && snapshot.Mission(replay.Mission.Id) is { } trip
            && TripLog.CanSimulate(trip, snapshot, _context.Catalog);

        // Off while the computer has no room for one, with the reason. CHANGE CREW never is: its simulation is open already.
        var hold = SimulationGate.Hold(snapshot);
        _simulate.Disabled = hold is not null;
        _simulate.TooltipText = hold?.Tip ?? "";
        _simulate.FocusMode = hold is null ? FocusModeEnum.All : FocusModeEnum.None;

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
            button.Pressed += () => _context.Actions.Execute(gift.Command);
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

            // The report stands once the craft is home, as a trip's does, and is the lanes': the report's lines, each with
            // the moment it is about. A trip with no lanes has no run and so no report.
            var report = MissionPhases.IsHome(replay.Mission.Phase) && _model?.Lanes is { } lanes ? lanes.Report : Array.Empty<ReportLine>();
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

        // Before the frame, so the picture marks a bot just pressed in the frame that says its sentence.
        _feed.Picked = _model?.PickedLane;
        _feed.Frame(delta, replay.Tick, replay.SubTickPermille, replay.MsPerTick, replay.MsPerTick);
        Say(replay);

        // Asked of the scrub each frame: the row's buttons come and go, and the scrub's ends with them.
        var start = _scrub.GlobalPosition.X - _lanesView.GlobalPosition.X + (ShellTheme.SliderGrabberSize / 2f);
        var end = start + _scrub.Size.X - ShellTheme.SliderGrabberSize;
        GiveLegendRoom(end);
        _lanesView.Between(start, end);
        _lanesView.Moment(replay.TicksFromLaunch, replay.SubTickPermille);
        Controls(replay);
    }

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
