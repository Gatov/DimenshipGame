using System;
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
/// A feed of the Missions panel that is not featured, as a square card in the gallery (mission
/// monitor spec, Decision 4): a pad's card is its scene cropped to the point of interest, as a still,
/// with the phase word and a thin progress bar at its foot and an attention mark in its corner; the
/// events card is the count of events since the log was last featured and the latest line.
/// <para>
/// <b>A card is calm.</b> Its still is presented only when the feed's standing (the mission, its
/// phase, its sortie and its attention) differs from the one it last drew, and never per frame:
/// three thumbnails moving at full rate in the corner of the eye are three distractions with nothing
/// to say, and the proposal's rule is that stable things look stable. The still is drawn by the same
/// <see cref="MissionScene"/> the featured feed draws with, at the card's size and with
/// <see cref="MissionScene.Traced"/> off, and never captured through a second viewport, which would
/// starve the frost shader of the screen it samples and cost a render target per card.
/// </para>
/// <para>
/// The window is <see cref="PointOfInterest.Frame"/> of the card's own square around the scene's
/// focus, so a still jumps to where the action is rather than easing there: it is a still. Below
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

    private const int BarHeight = 3;
    private const int MarkSize = 8;

    /// <summary>The most a count reads before it stops counting: at speed a vessel emits thousands.</summary>
    private const long CountCap = 999;

    private readonly Func<MissionId, MissionProgram> _program;
    private readonly MissionScene? _scene;
    private readonly Label _title;
    private readonly Label _word;
    private readonly Label? _line;
    private readonly ProgressBar? _bar;
    private readonly Mark _mark;

    /// <summary>The standing the still was last presented for; null until the first.</summary>
    private (MissionId Mission, MissionPhase Phase, int Sortie, FeedAttention Attention)? _standing;

    private MissionId? _bound;
    private bool _hasScene;
    private int _side;

    public MissionCard(FeedKey key, string title, Func<MissionId, MissionProgram> program)
    {
        Key = key;
        _program = program;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        AddThemeStyleboxOverride("panel", ShellTheme.MonitorCard());

        if (!key.IsEvents)
        {
            _scene = new MissionScene { Traced = false };
            _scene.ProblemFound += FallBack;
            _scene.Resized += Recrop;
            AddChild(_scene);
        }

        var column = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        column.AddThemeConstantOverride("separation", 0);
        AddChild(column);

        var top = Strip();
        column.AddChild(top);

        var heading = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        heading.AddThemeConstantOverride("separation", ShellPalette.SpaceSm);
        top.AddChild(heading);

        _title = Line(title, ShellTheme.Tag);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        heading.AddChild(_title);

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

            _line = ShellTheme.Text("", ShellTheme.Micro);
            _line.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            _line.ClipText = true;
            _line.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
            _line.SizeFlagsVertical = SizeFlags.ExpandFill;
            _line.CustomMinimumSize = new Vector2(1, 0);
            body.AddChild(_line);
            return;
        }

        column.AddChild(new Control { MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ExpandFill });

        var foot = Strip();
        column.AddChild(foot);

        var footColumn = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        footColumn.AddThemeConstantOverride("separation", ShellPalette.SpaceXs);
        foot.AddChild(footColumn);

        _word = Line("", ShellTheme.Micro);
        footColumn.AddChild(_word);

        _bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1000,
            ShowPercentage = false,
            MouseFilter = MouseFilterEnum.Ignore,
            CustomMinimumSize = new Vector2(0, BarHeight),
        };
        _bar.AddThemeStyleboxOverride("fill", ShellTheme.MeterFill(ShellPalette.Projection, BarHeight));
        _bar.AddThemeStyleboxOverride("background", ShellTheme.MeterTrough(BarHeight));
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
    /// phase word follow only a change of standing.
    /// </summary>
    public void Show(MonitorFeed feed, long tick)
    {
        if (feed.Mission is not { } mission)
        {
            return;
        }

        var site = ShellContent.Catalog.Stratum(mission.Site);
        var moment = site is null ? null : TripClock.Of(mission, site, tick, 0);
        var sortie = moment is null ? 0 : MissionSorties.Of(mission.Work, moment.Phase, moment.PhasePermille)?.Current ?? 0;

        _mark.Attention = feed.Attention;
        if (_bar is not null)
        {
            _bar.Value = moment?.TripPermille ?? 0;
        }

        var standing = (mission.Id, mission.Phase, sortie, feed.Attention);
        if (standing == _standing)
        {
            return;
        }

        _standing = standing;
        _word.Text = Labels.Phase(mission, tick);

        if (_bound != mission.Id)
        {
            _bound = mission.Id;
            Bind(mission, site);
        }

        if (_hasScene && moment is not null)
        {
            _scene!.Present(mission, moment);
            Recrop();
        }
    }

    /// <summary>
    /// The events card: <paramref name="unseen"/> events since the log was last featured, and
    /// <paramref name="latest"/> worded as the log words it, in its standing's colour.
    /// </summary>
    public void ShowEvents(long unseen, SimEvent? latest)
    {
        _word.Text = unseen > CountCap ? $"{CountCap}+ NEW" : $"{unseen} NEW";

        if (_line is null)
        {
            return;
        }

        var text = latest is null ? "" : EventLogPanel.Plain(latest);
        if (_line.Text != text)
        {
            _line.Text = text;
            _line.AddThemeColorOverride("font_color", latest is null ? ShellPalette.TextPrimary : EventLogPanel.Tag(latest).Colour);
        }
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
        var timeline = site is null ? null : DemoTimelines.For(site.Id, _program(mission.Id), mission.Work);
        _hasScene = _scene is not null && site is not null && timeline is not null;

        if (_hasScene)
        {
            _scene!.Bind(site!, timeline!);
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

    /// <summary>The window of the card's own square around where the action is, taken whole: a still does not ease.</summary>
    private void Recrop()
    {
        if (_scene is null || !_hasScene || _scene.Canvas is not { } canvas || _scene.Focus is not { } focus)
        {
            return;
        }

        var shape = ((int)_scene.Size.X, (int)_scene.Size.Y);
        if (shape.Item1 > 0 && shape.Item2 > 0)
        {
            _scene.Crop = PointOfInterest.Frame(canvas, focus, shape);
        }
    }

    private static PanelContainer Strip()
    {
        var strip = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        strip.AddThemeStyleboxOverride("panel", ShellTheme.Scrim());
        return strip;
    }

    private static Label Line(string text, string style)
    {
        var label = ShellTheme.Text(text, style);
        label.ClipText = true;
        label.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        return label;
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
