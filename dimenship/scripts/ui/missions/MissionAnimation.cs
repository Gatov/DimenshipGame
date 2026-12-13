using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One trip drawn as projected line art on glass: a header with the site, the phase and the trip
/// time left, over a <see cref="MissionScene"/> that stands the craft, the bot and the patrol where
/// <see cref="StagePose"/> puts them (publisher demo, Plan 5).
/// <para>
/// It draws and decides nothing. Where an actor stands is the pose's, which is the timeline's,
/// which for the archive is the walk the debrief judges; when a moment is drawn is the caller's,
/// from <see cref="TripClock"/> and so from the kernel's ticks. A panel with a clock of its own
/// would drift from the mission the first time the presenter paused, and a panel that placed an
/// actor itself would be a second answer to where the bot was when the alarm went off.
/// </para>
/// <para>
/// The stage is the scene's (the trace on as a trip opens, the glyphs, the marks); what stays here
/// is the glass around it. Text is never drawn through the scene's projection materials, so the
/// header stays sharp, and nothing here names a colour.
/// </para>
/// <para>
/// A scene that will not load (<see cref="MissionScene.Problem"/>) replaces the stage with one line
/// naming the problem and a meter of the trip. The panel still shows: a broken file costs the art
/// and not the trip (D11).
/// </para>
/// </summary>
public sealed partial class MissionAnimation : PanelContainer
{
    private const int MeterHeight = 6;

    private readonly Label _title;
    private readonly Label _phase;
    private readonly Label _left;

    private readonly MissionScene _scene;

    private readonly VBoxContainer _fallback;
    private readonly Label _problem;
    private readonly ProgressBar _meter;

    private StratumDefinition? _site;

    /// <summary>The moment last drawn, so a paused trip is not drawn again sixty times a second.</summary>
    private TripMoment? _presented;

    private string? _shownWord;
    private long _shownLeft = -1;

    public MissionAnimation()
    {
        // Child zero, so the frost draws beneath everything added after it, as BriefingPanel does.
        if (ShellBackdrop.CreateFrostMaterial() is { } frost)
        {
            AddChild(new FrostPane(this) { Name = "FrostPane", Material = frost });
        }

        AddThemeStyleboxOverride("panel", ShellTheme.Briefing());

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        AddChild(column);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", ShellPalette.SpaceLg);
        column.AddChild(header);

        _title = ShellTheme.Text("", ShellTheme.Caption);
        _title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _title.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(_title);

        _phase = ShellTheme.Text("", ShellTheme.Value);
        _phase.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(_phase);

        _left = ShellTheme.Text("", ShellTheme.Value);
        _left.VerticalAlignment = VerticalAlignment.Center;
        header.AddChild(_left);

        _scene = new MissionScene
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        _scene.ProblemFound += FallBack;
        column.AddChild(_scene);

        _fallback = new VBoxContainer { Visible = false, SizeFlagsVertical = SizeFlags.ExpandFill };
        _fallback.AddThemeConstantOverride("separation", ShellPalette.SpaceMd);
        column.AddChild(_fallback);

        _problem = ShellTheme.Text("", ShellTheme.Note);
        _problem.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _fallback.AddChild(_problem);

        _meter = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1000,
            ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, MeterHeight),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        _meter.AddThemeStyleboxOverride("fill", ShellTheme.MeterFill(ShellPalette.Projection, MeterHeight));
        _meter.AddThemeStyleboxOverride("background", ShellTheme.MeterTrough(MeterHeight));
        _fallback.AddChild(_meter);
    }

    /// <summary>
    /// Lays the panel out for one trip to <paramref name="site"/>, acted out by
    /// <paramref name="timeline"/>. Called once per trip and never per frame, because only here
    /// does the scene change, and checking a scene's places against a timeline every frame would
    /// be the same answer sixty times a second.
    /// </summary>
    public void Bind(StratumDefinition site, MissionTimeline timeline)
    {
        _site = site;
        _shownWord = null;
        _shownLeft = -1;
        _presented = null;

        _title.Text = $"MISSION · {Labels.Site(site.Id)}";
        _meter.Value = 0;

        // Shown before the scene is bound, because a scene that cannot load says so while it binds
        // and the fallback it asks for must be the last word, not one this would then undo.
        _scene.Visible = true;
        _fallback.Visible = false;
        _problem.Text = "";

        _scene.Bind(site, timeline);
    }

    /// <summary>
    /// Replaces the stage with one line naming the scene's problem and the meter. The scene has
    /// dropped its art, so it asks for no height (<see cref="MissionScene.HeightFor"/>) and the next
    /// resize does not retry it. Hiding the stage changes the panel's minimum, which is what tells
    /// the overlay to place it again at the short height.
    /// </summary>
    private void FallBack()
    {
        _scene.Visible = false;
        _fallback.Visible = true;
        _problem.Text = $"SCENE UNAVAILABLE — {_scene.Problem}";
    }

    /// <summary>
    /// Asks for the stage height that keeps the bound scene's canvas aspect across a panel
    /// <paramref name="width"/> wide, inside the glass's own margins, so the caller sizes the panel
    /// to its minimum and the scene fills it without letterbox bars. In fallback the stage is
    /// hidden and asks for nothing, so the panel shrinks to the header, the problem line and the
    /// meter: kept at the scene's height, it was a slab of empty glass with one line at its top.
    /// </summary>
    public void FitWidth(float width)
    {
        var inner = width - GetThemeStylebox("panel").GetMinimumSize().X;
        _scene.CustomMinimumSize = new Vector2(0, Mathf.Floor(_scene.HeightFor(inner)));
    }

    /// <summary>
    /// Draws <paramref name="mission"/> at <paramref name="tick"/> and <paramref name="permille"/>
    /// of the next (<see cref="TripClock.Of"/>, over the site <see cref="Bind"/> was given). Called
    /// per frame while the panel is shown, and cheap enough for it: the glyph textures are rasterised on
    /// <see cref="Bind"/> and resize only, a moment already drawn is not drawn again, and a frame
    /// moves glyphs and rewrites a label only when its text changed.
    /// <para>
    /// The time left is derived from the moment rather than handed in as a tick: the trip's
    /// length less <see cref="TripMoment.TripPermille"/> of it. A permille is finer than a tick on
    /// every trip under a thousand ticks long, and where it is not the floor makes the reading
    /// round up, so <c>00:00</c> shows on the landing and not a tick before it. Taking the tick
    /// as well would be a second clock the caller could hand in out of step with the first.
    /// </para>
    /// <para>
    /// A cancelled or lost trip has no moment (<see cref="TripClock.Of"/> answers null for both),
    /// and draws nothing; <see cref="TripOnScreen.Pick"/> never answers one.
    /// </para>
    /// </summary>
    public void Present(MissionState mission, long tick, int permille)
    {
        if (_site is null
            || TripClock.Of(mission, _site, tick, permille) is not { } moment
            || moment == _presented)
        {
            return;
        }

        _presented = moment;
        _scene.Present(mission, moment);

        if (_scene.Pose is not { } pose)
        {
            return;
        }

        var word = pose.Alarm
            ? "ALARM"
            : TripHeader.Word(PhaseWord(moment.Phase), MissionSorties.Of(mission.Work, moment.Phase, moment.PhasePermille));
        if (word != _shownWord)
        {
            _shownWord = word;
            _phase.Text = word;
        }

        var length = TripClock.TripLength(_site, mission.Work);
        var left = length - (moment.TripPermille * length / 1000);
        if (left != _shownLeft)
        {
            _shownLeft = left;
            _left.Text = Clock(left);
        }

        _meter.Value = moment.TripPermille;
    }

    /// <summary>
    /// The pad's own phase words (<see cref="Labels.Phase"/>), but for the time on site: the panel
    /// is showing what the bot does there, so it reads <c>ON SITE</c> where the pad reads <c>WORKING</c>.
    /// </summary>
    private static string PhaseWord(MissionPhase phase) =>
        phase == MissionPhase.Working ? "ON SITE" : Labels.Phase(phase);

    /// <summary>Simulated time as <c>mm:ss</c>. A trip is minutes long, so it never needs the hour.</summary>
    private static string Clock(long ticks) => string.Create(
        CultureInfo.InvariantCulture,
        $"{ticks / Units.TicksPerMinute:00}:{ticks % Units.TicksPerMinute:00}");
}
