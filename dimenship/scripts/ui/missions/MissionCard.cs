using System;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A feed of the Missions panel that is not featured, as a square card in the gallery (mission
/// monitor spec, Decision 4): a pad's card is its scene in the trip's own frame, everybody in it (trip camera spec), as a still, or the corridor's cropped to its bot,
/// with the phase word and a thin progress bar at its foot and an attention mark in its corner; the
/// events card is the count of events since the log was last featured and the latest line.
/// <para>
/// <b>A card is calm.</b> Its still is presented when the feed's standing (the mission, its
/// phase, what it has landed) differs from the one it last drew, and for a trip to a field once every <see cref="StepMs"/> besides while its clock runs, never per frame:
/// three thumbnails moving at full rate in the corner of the eye are three distractions with nothing
/// to say. Only on a change of standing, as it was, a card nearly always showed a bot at the craft, since that is where a load lands. The still is drawn by the same
/// <see cref="MissionScene"/> the featured feed draws with, at the card's size and with
/// <see cref="MissionScene.Traced"/> off, and never captured through a second viewport, which would
/// starve the frost shader of the screen it samples and cost a render target per card.
/// </para>
/// <para>
/// The window is the trip's frame for the card's own square (<see cref="MissionScene.FrameFor"/>), which holds everybody, with the bots as dots (<see cref="MissionScene.Simple"/>); the
/// corridor's is the square around its bot. It is taken whole and not eased to: it is a still. Below
/// <see cref="MinSide"/> the scene is dropped and the card keeps its words, because a still a few
/// dozen pixels across is a smudge that costs a raster.
/// </para>
/// </summary>
public sealed partial class MissionCard : PanelContainer
{
    /// <summary>The smallest side a card shows its still at, in pixels.</summary>
    public const int MinSide = 96;

    /// <summary>The largest side a card takes, however tall the console is.</summary>
    public const int MaxSide = 180;

    /// <summary>How long a still stands before the trip's next moment is drawn, in milliseconds of frame time: long enough that a card steps and never plays.</summary>
    private const int StepMs = 1500;

    private const int BarHeight = 3;
    private const int MarkSize = 8;

    /// <summary>The most a count reads before it stops counting: at speed a vessel emits thousands.</summary>
    private const long CountCap = 999;

    private readonly MissionScene? _scene;
    private readonly ContentCatalog _catalog;
    private readonly Label _word;
    private readonly Label? _line;
    private readonly ProgressBar? _bar;
    private readonly Mark _mark;

    /// <summary>The strips the name and the phase stand on, which the still's frame keeps clear of; null on the events card.</summary>
    private readonly PanelContainer? _top, _foot;

    /// <summary>The tick the still was last presented for, and the frame time since.</summary>
    private long _drawnTick;

    private long _sinceDrawnMs;

    /// <summary>
    /// The standing the still was last presented for; null until the first. The attention is not part
    /// of it: the mark follows the attention on its own, and the attention changes neither the words
    /// nor the scene.
    /// </summary>
    private (MissionId Mission, MissionPhase Phase, long Landed)? _standing;

    /// <summary>The latest event the events card last worded, so an unchanged one is not worded again.</summary>
    private SimEvent? _lastEvent;

    private bool _hasScene;
    private int _side;

    public MissionCard(ContentCatalog catalog, FeedKey key, string title)
    {
        _catalog = catalog;
        Key = key;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        AddThemeStyleboxOverride("panel", ShellTheme.MonitorCard());

        if (!key.IsEvents)
        {
            // The square the card's frame leaves, which the still is laid out in. The scene is not a child of
            // the card itself, because the card would size it and the crop for the new size would then lay it
            // out a second time; sized from here, it takes its size and its window in one layout.
            var stage = new Control { MouseFilter = MouseFilterEnum.Ignore };
            AddChild(stage);

            _scene = new MissionScene { Traced = false, Simple = true };
            _scene.ProblemFound += FallBack;
            stage.AddChild(_scene);
            stage.Resized += () => _scene.SetShape(stage.Size, WindowFor(stage.Size));
        }

        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 0);
        AddChild(column);

        var top = ShellTheme.ScrimStrip();
        column.AddChild(top);

        var heading = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        heading.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        top.AddChild(heading);

        var name = ShellTheme.Clipped(title, ShellTheme.Tag);
        name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        heading.AddChild(name);

        _mark = new Mark
        {
            MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(MarkSize, MarkSize),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Visible = false,
        };
        heading.AddChild(_mark);

        if (key.IsEvents)
        {
            // The words are the card: a count, then the latest line wrapped into what is left.
            var inset = new MarginContainer { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ExpandFill };
            inset.AddThemeConstantOverride("margin_left", ShellPalette.SpaceSm);
            inset.AddThemeConstantOverride("margin_right", ShellPalette.SpaceSm);
            column.AddChild(inset);

            var body = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
            body.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
            inset.AddChild(body);

            _word = ShellTheme.Text("", ShellTheme.Value);
            body.AddChild(_word);

            _line = ShellTheme.Clipped("", ShellTheme.Micro);
            _line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _line.SizeFlagsVertical = SizeFlags.ExpandFill;
            _line.CustomMinimumSize = new Vector2(1, 0);
            body.AddChild(_line);
            return;
        }

        column.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ExpandFill });

        var foot = ShellTheme.ScrimStrip();
        column.AddChild(foot);
        (_top, _foot) = (top, foot);

        var footColumn = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        footColumn.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        foot.AddChild(footColumn);

        _word = ShellTheme.Clipped("", ShellTheme.Micro);
        footColumn.AddChild(_word);

        _bar = ShellTheme.PermilleMeter(ShellPalette.Projection, BarHeight);
        footColumn.AddChild(_bar);
    }

    /// <summary>The feed this card stands for.</summary>
    public FeedKey Key { get; }

    /// <summary>Raised on a click: the panel features this feed, and a pad's card also selects its pad.</summary>
    public event Action<FeedKey>? Pressed;

    /// <summary>
    /// The card's side in pixels, as the gallery sized it. Below <see cref="MinSide"/> the still is
    /// hidden and the words stay.
    /// </summary>
    public void SetSide(int side)
    {
        _side = side;
        ApplySceneVisibility();
    }

    /// <summary>
    /// A pad's card for <paramref name="feed"/> at <paramref name="tick"/>. The bar follows every
    /// snapshot, because it is a reading at tick rate and not motion at frame rate; the still and the
    /// phase word follow a change of standing, and else the trip a step at a time (<see cref="StepMs"/>). A paused game moves no tick, and its cards stand still.
    /// </summary>
    public void Show(MonitorFeed feed, long tick)
    {
        if (feed.Mission is not { } mission)
        {
            return;
        }

        var site = _catalog.Stratum(mission.Site);
        var moment = site is null ? null : TripClock.Of(mission, site, tick, 0);
        var sub = site is null ? 0 : TripClock.PhaseSubPermille(mission, site, tick, 0);
        var landed = moment is null ? 0 : MissionProgress.Of(mission, moment.PhasePermille, sub)?.Landed ?? 0;

        _mark.Attention = feed.Attention;
        _bar!.Value = moment?.BarPermille ?? 0;

        var standing = (mission.Id, mission.Phase, landed);
        var steps = site?.Field is not null && tick != _drawnTick && _sinceDrawnMs >= StepMs;
        if (standing == _standing && !steps)
        {
            return;
        }

        var rebind = _standing?.Mission != mission.Id;
        _standing = standing;
        (_drawnTick, _sinceDrawnMs) = (tick, 0);
        _word.Text = Labels.ShortPhase(mission, tick);

        if (rebind)
        {
            Bind(mission, site);
        }
        else if (_hasScene)
        {
            _scene!.Reveal(mission);
        }

        if (_hasScene && moment is not null)
        {
            _scene!.Present(moment, CraftShift.Of(moment), sub);

            // Taken whole: a still does not ease.
            _scene.Crop = WindowFor(_scene.Size) ?? _scene.Crop;
        }
    }

    public override void _Process(double delta) => _sinceDrawnMs += FrameClock.StepMs(delta);

    /// <summary>
    /// The window of a still <paramref name="size"/> large at the moment presented: the trip's frame between the card's two strips, or for a trip with none the square around where the
    /// action is. The strips are measured, unlike a feed's: a card's never come and go.
    /// </summary>
    private (int X, int Y, int Width, int Height)? WindowFor(Vector2 size)
    {
        int Covers(PanelContainer strip) => size.Y > 0 ? Math.Min(400, Mathf.CeilToInt(strip.GetCombinedMinimumSize().Y * 1000f / size.Y)) : 0;

        return _scene!.FrameFor(new FrameShape((int)size.X, (int)size.Y, Covers(_top!), Covers(_foot!))) ?? _scene.WindowFor(size);
    }

    /// <summary>
    /// The events card: <paramref name="unseen"/> events since the log was last featured, and
    /// <paramref name="latest"/> worded as the log words it, in its standing's colour.
    /// </summary>
    public void ShowEvents(long unseen, SimEvent? latest, string? sentence)
    {
        _word.Text = unseen > CountCap ? $"{CountCap}+ NEW" : $"{unseen} NEW";

        if (_line is null || ReferenceEquals(latest, _lastEvent))
        {
            return;
        }

        _lastEvent = latest;
        EventLogPanel.ShowNews(_line, latest, sentence);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            AcceptEvent();
            Pressed?.Invoke(Key);
        }
    }

    private void Bind(MissionState mission, StratumDefinition? site)
    {
        var timeline = site is null ? null : SiteTimelines.For(mission, _catalog);
        _hasScene = timeline is not null;

        if (timeline is not null)
        {
            _scene!.Bind(site!, timeline, mission);
        }

        ApplySceneVisibility();
    }

    /// <summary>A scene that will not load leaves the card its words; the panel's featured view names the problem.</summary>
    private void FallBack()
    {
        _hasScene = false;
        ApplySceneVisibility();
    }

    private void ApplySceneVisibility()
    {
        if (_scene is not null)
        {
            _scene.Visible = _hasScene && _side >= MinSide;
        }
    }

    /// <summary>
    /// The attention mark in a card's corner (Decision 4): <see cref="ShellPalette.TextPrimary"/> for
    /// news the player has not seen, <see cref="ShellPalette.StateWarn"/> for a return waiting for
    /// room and <see cref="ShellPalette.StateFault"/> for trouble, and nothing at all when the feed
    /// asks for nothing. A drawn dot and not a glyph, because a glyph's shape would be the font's.
    /// </summary>
    private sealed partial class Mark : Control
    {
        private FeedAttention _attention;

        public FeedAttention Attention
        {
            get => _attention;
            set
            {
                if (value == _attention)
                {
                    return;
                }

                _attention = value;
                Visible = value != FeedAttention.None;
                QueueRedraw();
            }
        }

        public override void _Draw()
        {
            var colour = _attention switch
            {
                FeedAttention.Trouble => ShellPalette.StateFault,
                FeedAttention.Waiting => ShellPalette.StateWarn,
                _ => ShellPalette.TextPrimary,
            };

            DrawCircle(Size / 2f, Mathf.Min(Size.X, Size.Y) / 2f, colour, antialiased: true);
        }
    }
}
