using System;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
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
/// read, so the replay plays while the game is paused, and the controls here change nothing in the
/// world, which is why they do not go through <see cref="ShellActions"/>.
/// </para>
/// </summary>
public sealed partial class MissionReplayView : VBoxContainer
{
    /// <summary>Wide enough for the longer of PLAY and PAUSE, so the row does not shift under the pointer as one becomes the other.</summary>
    private const int PlayWidth = 84;

    /// <summary>Wide enough for the longest speed, for the same reason.</summary>
    private const int SpeedWidth = 48;

    private readonly MissionFeedView _feed;
    private readonly Button _play;
    private readonly Button _speed;
    private readonly HSlider _scrub;
    private readonly Label _time;

    private MissionReplay? _replay;
    private string _padWord = "";

    /// <summary>The standing the feed last took, which it is handed again only when the phase changes.</summary>
    private MissionState? _shown;

    /// <summary>
    /// The handle is held: time waits for it. Were the replay left to run, it would pull the handle
    /// out from under a pointer that is standing still on the moment the player is looking for.
    /// </summary>
    private bool _dragging;

    /// <summary>The player pressed CLOSE. What stands in the main space next is the panel's to say.</summary>
    public event Action? Closed;

    public MissionReplayView(ContentCatalog catalog)
    {
        _feed = new MissionFeedView(catalog) { SizeFlagsVertical = SizeFlags.ExpandFill };
        AddChild(_feed);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(row);

        _play = new Button { CustomMinimumSize = new Vector2(PlayWidth, 0) };
        _play.Pressed += () =>
        {
            _replay?.TogglePlay();
            Controls();
        };
        row.AddChild(_play);

        _speed = new Button
        {
            CustomMinimumSize = new Vector2(SpeedWidth, 0),
            TooltipText = "How fast the replay runs. The vessel keeps its own speed.",
        };
        _speed.Pressed += () =>
        {
            _replay?.NextSpeed();
            Controls();
        };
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

        _time = ShellTheme.Text("", ShellTheme.Value);
        _time.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        _time.VerticalAlignment = VerticalAlignment.Center;
        row.AddChild(_time);

        var close = new Button { Text = "CLOSE", Icon = IconSlot.Load("control", "close") };
        close.Pressed += () => Closed?.Invoke();
        row.AddChild(close);
    }

    /// <summary>
    /// Shows <paramref name="replay"/> of a trip from the pad <paramref name="padWord"/> names.
    /// Called with every snapshot; a replay already showing is left where it stands.
    /// </summary>
    public void Show(string padWord, MissionReplay replay)
    {
        if (ReferenceEquals(replay, _replay))
        {
            return;
        }

        _replay = replay;
        _padWord = padWord;
        _shown = null;
        _dragging = false;
        Present(0);
    }

    /// <summary>
    /// Runs the replay on by a frame and draws it, only while it can be seen: one behind a collapsed
    /// console waits where the player left it, where the live feed has a kernel to catch up with.
    /// </summary>
    public override void _Process(double delta)
    {
        if (_replay is null || !IsVisibleInTree())
        {
            return;
        }

        if (!_dragging)
        {
            _replay.Step(FrameClock.StepMs(delta));
        }

        Present(delta);
    }

    private void Present(double delta)
    {
        if (_replay is not { } replay)
        {
            return;
        }

        if (!ReferenceEquals(replay.Mission, _shown))
        {
            // No ticker: the pad's latest news is about today and not about the trip on screen.
            _shown = replay.Mission;
            _feed.Show($"REPLAY · {_padWord}", replay.Mission, latest: null, sentence: null);
        }

        _feed.Frame(delta, replay.Tick, replay.SubTickPermille, replay.MsPerTick);
        Controls();
    }

    /// <summary>The row as the replay stands. Each is set only when it changes, since this runs every frame.</summary>
    private void Controls()
    {
        if (_replay is not { } replay)
        {
            return;
        }

        var play = replay.Playing ? "PAUSE" : "PLAY";
        if (_play.Text != play)
        {
            _play.Text = play;
            _play.Icon = IconSlot.Load("control", replay.Playing ? "pause" : "play");
        }

        var speed = $"×{replay.Speed}";
        if (_speed.Text != speed)
        {
            _speed.Text = speed;
        }

        // The campaign's own time at this moment of the trip, as the log's lines give it.
        var time = Units.FormatSimTime(replay.Tick);
        if (_time.Text != time)
        {
            _time.Text = time;
        }

        if (!_dragging)
        {
            _scrub.SetValueNoSignal(replay.Permille);
        }
    }
}
