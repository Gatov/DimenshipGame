using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Content;
using Dimenship.Shell;
using Dimenship.ShellModel.Launch;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// One bay as the stage draws it: a name over the bot's art, or why it is empty or closed. <paramref name="Chip"/> is a
/// lit word after the name, for a setup that must mark what a bay holds (a simulation's <c>VIRTUAL</c>).
/// </summary>
public sealed record BayFace(string? Name, string? Subline, string? Art, bool Open, string? Chip = null);

/// <summary>
/// The centre of the launch holoscreen, the flight plan of direction C (launch holoscreen spec,
/// Decisions 3 and 6; mockups <c>C-flight-plan.png</c> and <c>C4-flight-plan-4bays.png</c>): the
/// craft, its bays as boxes on leader lines as a frame's sockets are in Robotics, a dotted route out
/// and back, and the site in a hex window inside a ring of one segment for the work, split into a lane per bot
/// aboard: a run's bots keep no common rounds, so the ring no longer cuts the work into them.
/// <para>
/// The bays are placed by <see cref="BayLayout"/> over the craft's sidecar (<see cref="CraftBayArt"/>):
/// bays 1 and 2 where the sidecar puts them, 3 and 4 in a second column starboard of them, above and
/// below the hull and clear of the route (the 4-bay mockup), and past four a strip
/// of slots under the craft. Box positions scale with the drawing and box sizes do not, as a frame's
/// sockets' do, and a collision is reported in one line by <see cref="StageGeometry.Problems"/> and
/// <b>never moved</b>, because an automatic layout would be a second, unauthored answer to where a box
/// belongs. A sidecar that will not load, or gives a bay no anchor, costs the drawing and not the
/// launch: the boxes stand in a plain column under a line naming the problem.
/// </para>
/// <para>
/// What is drawn is the craft's own glyph, the one the Missions feed stands on a scene, and the site's
/// own scene (a <see cref="MissionScene"/> with <see cref="MissionScene.Traced"/> off and no actors,
/// as a Missions card draws one), so the screen previews the trip with the drawings the trip is then
/// watched in. It decides nothing: the bays, the site and the estimate are the composer's, handed in.
/// </para>
/// </summary>
public sealed partial class FlightPlanStage : Control
{
    private const string OverlapNotice = "BAY BOXES OVERLAP AT THIS SIZE — WIDEN THE WINDOW";

    private const int BoxWidth = FittingBox.Width;

    /// <summary>The space between the two columns of bays, and between two slots in the strip, in pixels.</summary>
    private const int BoxGap = ShellPalette.SpaceMd;

    /// <summary>
    /// A bay's picture fills the box's width under its name, as the mockup draws it: a bot's frame
    /// drawing is wide, and in the socket box's 64px square it was a third of the box.
    /// </summary>
    private static readonly Vector2 BayArt = new(BoxWidth - (2 * ShellPalette.SpaceMd), 80);

    private static readonly int BoxHeight = FittingBox.HeightFor(subline: true, (int)BayArt.Y);

    /// <summary>The shortest route between the craft's cradle and the ring, in pixels: a route any shorter is a dash, not a journey.</summary>
    private const float RouteMin = 72f;

    /// <summary>How far a leg's time stands off the route, in pixels, so the dots never run through it.</summary>
    private const float RouteLabelGap = 6f;

    /// <summary>Room outside the ring for a round's label, in pixels.</summary>
    private const float RingLabelRoom = 22f;

    /// <summary>How far outside the hex window the ring runs, in pixels.</summary>
    private const float RingGap = 10f;

    /// <summary>The gap between two rounds on the ring, in radians: a ring of four reads as four.</summary>
    private const float RoundGap = 0.18f;

    /// <summary>How far apart two lanes of one round run on the ring, in pixels: two bots read as two lines.</summary>
    private const float LanePitch = 5f;

    /// <summary>The craft's largest share of the stage's height, so a tall window does not grow it past its bays.</summary>
    private const float CraftShare = 0.62f;

    /// <summary>The ring's preferred radius as a share of the stage's height and of its width.</summary>
    private const float RingShareOfHeight = 0.36f;

    private const float RingShareOfWidth = 0.17f;

    /// <summary>
    /// Where the craft's starboard cradle is, as a share of its drawing's width: the jaws of
    /// <c>craft.svg</c> stand out at 117 of its 128 units, and the route leaves from them.
    /// </summary>
    private const float CradleShare = 0.92f;

    /// <summary>The spacing of the route's dots, and their radius, in pixels.</summary>
    private const float DotPitch = 7f;

    private const float DotRadius = 1.3f;

    private const float ArrowSize = 6f;

    /// <summary>Box collisions already warned about, so a window drag warns once.</summary>
    private static bool _warnedOverlap;

    private readonly List<FittingBox> _boxes = new();
    private readonly List<BayFace?> _faces = new();
    private readonly List<Label> _roundLabels = new();

    private TextureRect _craft = null!;
    private HexWindow _hex = null!;
    private MissionScene _scene = null!;
    private FlightLines _lines = null!;
    private LeaderLayer _leaders = null!;
    private Label _notice = null!;
    private Label _craftCaption = null!;
    private Label _siteName = null!;
    private Label _work = null!;
    private Label _out = null!;
    private Label _back = null!;

    private FrameArtEntry _entry = null!;
    private StratumDefinition? _site;
    private TripEstimate _estimate;
    private IReadOnlyList<int> _lanes = new[] { 1 };
    private int _selected = -1;
    private StageFit _fit;
    private float _craftCentreX;

    private FittingPicker? _picker;
    private int _pickerBay = -1;

    /// <summary>A bay's box was pressed, with its index from 0.</summary>
    public Action<int>? BayChosen { get; set; }

    /// <summary>How many bay boxes to draw: the composer's bays, one per bay of the pad's craft.</summary>
    public required int Bays { get; init; }

    public override void _Ready()
    {
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Pass;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;

        _entry = CraftBayArt.Load();

        _craft = new TextureRect
        {
            MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        };
        ProjectionGlow.Apply(_craft, ProjectionGlow.Create());
        AddChild(_craft);

        _hex = new HexWindow();
        AddChild(_hex);

        _scene = new MissionScene { Traced = false };
        _hex.AddChild(_scene);

        _lines = new FlightLines();
        AddChild(_lines);

        // The console stage's quiet guide colour all but vanishes on the lit glass.
        _leaders = new LeaderLayer { Line = ShellPalette.ProjectionLine };
        AddChild(_leaders);

        _craftCaption = Caption(ShellTheme.Caption);
        _siteName = Caption(ShellTheme.Tag);
        _work = Reading();
        _out = Reading();
        _back = Reading();

        for (var bay = 0; bay < Bays; bay++)
        {
            var box = new FittingBox(bay, $"BAY {bay + 1}", subline: true, glass: true, artArea: BayArt)
            {
                Chosen = index => BayChosen?.Invoke(index),
            };
            _boxes.Add(box);
            _faces.Add(null);
            AddChild(box);
        }

        _notice = new Label { MouseFilter = MouseFilterEnum.Ignore };
        _notice.AddThemeColorOverride("font_color", ShellPalette.StateWarn);
        _notice.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        AddChild(_notice);

        Resized += Layout;
    }

    /// <summary>
    /// Draws one refresh of the composer: the bays, the site and its trip. <paramref name="lanes"/> is
    /// how many bots fly in each segment of the ring, one entry per segment, which it draws as lanes. A rock field's
    /// bots fly the whole work at once, so it is one entry, the crew; the ring keeps its segments from when a field was
    /// flown in even rounds of sorties. A bay whose face is unchanged is not refreshed and a site already bound
    /// is not bound again, so a snapshot that moved nothing on the screen redraws nothing.
    /// </summary>
    public void Show(
        IReadOnlyList<BayFace> bays,
        StratumDefinition site,
        TripEstimate estimate,
        IReadOnlyList<int> lanes,
        string craftCaption,
        int selected,
        string? siteName = null)
    {
        var relayout = selected != _selected;
        _selected = selected;
        _craftCaption.Text = craftCaption;

        for (var i = 0; i < _boxes.Count; i++)
        {
            var face = i < bays.Count ? bays[i] : new BayFace(null, null, null, false);
            if (face != _faces[i] || relayout)
            {
                _faces[i] = face;
                _boxes[i].Refresh(face.Name, face.Subline, face.Art, face.Open, i == selected, chip: face.Chip);
            }
        }

        if (site != _site)
        {
            _site = site;

            // The site's scene with nobody on it: a preview of where the craft goes, not a trip.
            _scene.Bind(site, new MissionTimeline(Array.Empty<TimelineEvent>()), null);
            relayout = true;
        }

        // The site's name, or what the setup calls it: a simulation's says whose field it is.
        var name = siteName ?? site.Label.ToUpperInvariant();
        if (name != _siteName.Text)
        {
            _siteName.Text = name;
            relayout = true;
        }

        if (!lanes.SequenceEqual(_lanes))
        {
            _lanes = lanes.ToList();
            relayout = true;
        }

        if (estimate != _estimate)
        {
            _estimate = estimate;
            _out.Text = $"OUT {TripClock.Text(estimate.Out)}";
            _back.Text = $"BACK {TripClock.Text(estimate.Back)}";
            // A field's work that is not a sample is a field already seen, whose work is known to the second.
            _work.Text = site.Field is not null ? TripWords.Work(estimate) : $"ON SITE {TripClock.Text(estimate.Work)}";
            relayout = true;
        }

        if (relayout)
        {
            Layout();
        }
    }

    /// <summary>Opens <paramref name="picker"/> beside a bay's box, on whichever side has room, and keeps it there as the stage resizes.</summary>
    public void ShowPicker(FittingPicker picker, int bay)
    {
        AddChild(picker);
        _picker = picker;
        _pickerBay = bay;
        PlacePicker();
    }

    private void PlacePicker()
    {
        if (_picker is null || !IsInstanceValid(_picker) || _picker.IsQueuedForDeletion())
        {
            _picker = null;
            return;
        }

        var minimum = _picker.GetCombinedMinimumSize();
        var size = ((int)minimum.X, (int)minimum.Y);
        var box = _boxes[_pickerBay];
        var boxRect = ((int)box.Position.X, (int)box.Position.Y, (int)box.Size.X, (int)box.Size.Y);
        var rect = StageGeometry.PopoverRect(boxRect, size, (int)_craftCentreX, ((int)Size.X, (int)Size.Y));

        const float margin = 12f;
        _picker.NotchOnLeft = rect.X > boxRect.Item1;
        _picker.NotchY = Math.Clamp(
            box.Position.Y + (box.Size.Y / 2) - rect.Y, margin, Math.Max(margin, minimum.Y - margin));
        _picker.Position = new Vector2(rect.X, rect.Y);
        _picker.Size = new Vector2(rect.W, rect.H);
        _picker.MoveToFront();
        _picker.QueueRedraw();
    }

    /// <summary>
    /// Lays the stage out for its size. The craft is scaled so its two bay boxes clear each other
    /// where the stage is tall enough, and no larger than leaves the ring its share of the width; the
    /// boxes stand where the sidecar puts them at that scale; the ring takes what is left of the right
    /// of the stage; and the route runs between the cradle and the ring.
    /// </summary>
    private void Layout()
    {
        if (!IsNodeReady() || Size.X <= 0 || Size.Y <= 0)
        {
            return;
        }

        var (w, h) = (Size.X, Size.Y);
        var labelHeight = _siteName.GetCombinedMinimumSize().Y;
        var ringPreferred = Mathf.Min((h / 2) - labelHeight - RingGap - ShellPalette.SpaceSm, Mathf.Min(RingShareOfHeight * h, RingShareOfWidth * w));

        _leaders.Position = Vector2.Zero;
        _leaders.Size = Size;
        _lines.Position = Vector2.Zero;
        _lines.Size = Size;

        var cradle = _entry.Art is not { } art ? Fallback(_entry.Warnings[0])
            : Anchorless(art) is { } bay ? Fallback($"craft.json: bay {bay} has no anchor")
            : Bays > BayLayout.MostBoxed ? PlaceStrip(art, w, h, ringPreferred)
            : PlaceCraft(art, w, h, ringPreferred);

        var radius = Mathf.Max(
            Mathf.Min(ringPreferred, ((w - RingLabelRoom - (cradle.X + RouteMin)) / 2) - RingGap),
            ShellPalette.Space2Xl);
        var centre = new Vector2(w - RingLabelRoom - radius - RingGap, h / 2);
        PlaceSite(centre, radius);
        PlaceRoute(cradle, centre, radius + RingGap);

        PlacePicker();
    }

    /// <summary>
    /// The first bay the sidecar gives no anchor, or null. Which bays need one does not depend on the
    /// scale, so the sizes handed in are only placeholders.
    /// </summary>
    private int? Anchorless(FrameArt art) =>
        BayLayout.Place(art, Bays, BoxWidth, BoxHeight, BoxGap).Problems
            .Where(problem => problem.Kind == StageProblemKind.NoAnchor)
            .Select(problem => (int?)(problem.First + 1))
            .FirstOrDefault();

    /// <summary>
    /// The craft and its boxes at the scale the stage allows; answers the cradle, where the route
    /// leaves. The scale is set by bays 1 and 2, whose boxes the sidecar authors; bays 3 and 4 stand a
    /// column starboard of them, over and under the hull, and take no room of their own to port.
    /// </summary>
    private Vector2 PlaceCraft(FrameArt art, float w, float h, float ringPreferred)
    {
        var authored = art.Sockets
            .Where(socket => Enumerable.Range(1, Math.Min(Bays, BayLayout.Authored)).Any(bay => socket.Id == BayLayout.SocketId(bay)))
            .ToList();
        var left = authored.Min(socket => socket.Box.X);
        var top = authored.Min(socket => socket.Box.Y);
        var bottom = authored.Max(socket => socket.Box.Y);
        var spread = Mathf.Max(bottom - top, 1);

        // The boxes clear each other from this scale up; the stage's height and width set the most.
        var clear = (BoxHeight + ShellPalette.SpaceMd) / (float)spread;
        var tallest = Mathf.Min((h - BoxHeight - ShellPalette.SpaceMd) / spread, CraftShare * h / art.Canvas.H);
        var widest = (w - (BoxWidth / 2f) - RouteMin - (2 * (ringPreferred + RingGap)) - RingLabelRoom) / (art.Canvas.W - left);
        var scale = Mathf.Min(widest, tallest);
        if (scale < clear)
        {
            scale = Mathf.Min(clear, tallest);
        }

        var permille = Mathf.Max(1, (int)(scale * 1000));
        var size = FitCraft(art, permille, (BoxWidth / 2) - StageGeometry.Scale(left, permille), h);

        // The plan in the drawing's units, the box and the gap converted at this scale, so the second
        // column stands a box and a gap from the first on screen.
        var plan = BayLayout.Place(art, Bays, Unscale(BoxWidth, permille), Unscale(BoxHeight, permille), Unscale(BoxGap, permille));

        var stage = ((int)w, (int)h);
        var rects = new List<(int X, int Y, int W, int H)>();
        var leaders = new List<IReadOnlyList<(int X, int Y)>>();

        for (var i = 0; i < _boxes.Count; i++)
        {
            // Anchorless has already checked that every bay here has a box and an anchor.
            var placement = plan.Bays[i];
            var rect = StageGeometry.BoxRect(_fit, placement.Box!.Value, (BoxWidth, BoxHeight), stage);
            Place(_boxes[i], rect);
            rects.Add(rect);
            leaders.Add(StageGeometry.Leader(rect, StageGeometry.ToStage(_fit, placement.Anchor!.Value)));
        }

        _leaders.Show(leaders, _selected);
        WarnIfOverlapping(StageGeometry.Problems(rects, leaders).Count > 0, stage);

        Centre(_craftCaption, new Vector2(_craftCentreX, _fit.OffsetY + size.Y + ShellPalette.SpaceXs), below: true);
        return new Vector2(_fit.OffsetX + (size.X * CradleShare), h / 2);
    }

    /// <summary>
    /// Past four bays (<see cref="BayLayout"/>): the craft on the left with no leaders, and every bay a
    /// slot in a strip under it, in bay order, as wide as the stage lets it run.
    /// </summary>
    private Vector2 PlaceStrip(FrameArt art, float w, float h, float ringPreferred)
    {
        var captionHeight = _craftCaption.GetCombinedMinimumSize().Y;
        var room = h - BoxHeight - captionHeight - (3 * ShellPalette.SpaceMd);
        var widest = (w - RouteMin - (2 * (ringPreferred + RingGap)) - RingLabelRoom) / art.Canvas.W;
        var scale = Mathf.Max(0.1f, Mathf.Min(Mathf.Min(widest, room / art.Canvas.H), CraftShare * h / art.Canvas.H));
        var permille = Mathf.Max(1, (int)(scale * 1000));
        var size = FitCraft(art, permille, 0, room + ShellPalette.SpaceMd);

        _leaders.Show(Array.Empty<IReadOnlyList<(int X, int Y)>>(), -1);
        Centre(_craftCaption, new Vector2(_craftCentreX, _fit.OffsetY + size.Y + ShellPalette.SpaceXs), below: true);

        var y = (int)(h - BoxHeight);
        for (var i = 0; i < _boxes.Count; i++)
        {
            Place(_boxes[i], (i * (BoxWidth + BoxGap), y, BoxWidth, BoxHeight));
        }

        ShowNotice(string.Empty, atTop: false);
        return new Vector2(_fit.OffsetX + (size.X * CradleShare), _fit.OffsetY + (size.Y / 2));
    }

    /// <summary>The craft's drawing at <paramref name="permille"/>, its left edge at <paramref name="x"/> and centred down a band <paramref name="height"/> tall; answers its size.</summary>
    private Vector2 FitCraft(FrameArt art, int permille, int x, float height)
    {
        _fit = new StageFit(permille, x, (int)(height / 2) - StageGeometry.Scale(art.Canvas.H / 2, permille));

        var size = new Vector2(StageGeometry.Scale(art.Canvas.W, permille), StageGeometry.Scale(art.Canvas.H, permille));
        _craft.Visible = true;
        _craft.Position = new Vector2(_fit.OffsetX, _fit.OffsetY);
        _craft.Size = size;
        _craft.Texture = _entry.Svg is { } svg ? SvgRaster.Rasterise("glyph:craft", svg, permille) : null;
        _craftCentreX = _fit.OffsetX + (size.X / 2);
        _craftCaption.Visible = true;
        return size;
    }

    /// <summary>A length in pixels as the drawing's units at <paramref name="permille"/>, the inverse of <see cref="StageGeometry.Scale"/>.</summary>
    private static int Unscale(int pixels, int permille) => (int)((long)pixels * 1000 / permille);

    private void WarnIfOverlapping(bool overlapping, (int W, int H) stage)
    {
        ShowNotice(overlapping ? OverlapNotice : string.Empty, atTop: false);
        if (overlapping && !_warnedOverlap)
        {
            _warnedOverlap = true;
            GD.PushWarning($"Craft art: bay boxes overlap or leaders cross at a {stage.W}x{stage.H} stage.");
        }
    }

    /// <summary>No drawing: the boxes in bay order down a column, under a line naming the problem.</summary>
    private Vector2 Fallback(string problem)
    {
        _craft.Visible = false;
        _craft.Texture = null;
        _leaders.Show(Array.Empty<IReadOnlyList<(int X, int Y)>>(), -1);
        ShowNotice($"CRAFT ART UNAVAILABLE — {problem}", atTop: true);

        var y = (ShellPalette.SpaceMd * 2) + (int)_notice.GetCombinedMinimumSize().Y;
        foreach (var box in _boxes)
        {
            Place(box, (0, y, BoxWidth, BoxHeight));
            y += BoxHeight + ShellPalette.SpaceMd;
        }

        _craftCentreX = BoxWidth;
        _craftCaption.Visible = false;
        return new Vector2(BoxWidth + ShellPalette.SpaceLg, Size.Y / 2);
    }

    private void PlaceSite(Vector2 centre, float radius)
    {
        var hexRadius = radius - RingGap;
        var hexHeight = hexRadius * Mathf.Sqrt(3f);
        _hex.Position = centre - new Vector2(hexRadius, hexHeight / 2);
        _hex.Size = new Vector2(2 * hexRadius, hexHeight);
        _hex.QueueRedraw();

        // The window of the scene in the hex's shape. A field's rocks are not in its artwork (they are the trip's, unseen
        // until the craft arrives), so the middle of that drawing is nearly empty: the window is about the scene's dock,
        // which its sidecar places, with the station it belongs to on one side and the near field on the other. With
        // nobody on the scene that dock is its focus. A timed site's work is at the middle of its drawing, as the
        // corridor's corner is.
        var shape = ((int)_hex.Size.X, (int)_hex.Size.Y);
        (int X, int Y, int Width, int Height)? crop = _scene.Canvas is { } canvas && shape.Item1 > 0 && shape.Item2 > 0
            ? PointOfInterest.Frame(
                canvas, (_site?.Field is null ? null : _scene.Focus) ?? (canvas.Width / 2, canvas.Height / 2), shape)
            : null;
        _scene.Position = Vector2.Zero;
        _scene.SetShape(_hex.Size, crop);

        var rounds = _lanes.Count;
        _lines.Ring(centre, radius, hexRadius, _lanes);

        Centre(_siteName, centre - new Vector2(0, radius + ShellPalette.SpaceXs), below: false);
        Centre(_work, centre + new Vector2(0, radius + ShellPalette.SpaceXs), below: true);
        PlaceRoundLabels(centre, radius, rounds);
    }

    /// <summary>R1, R2, … beside each round's segment, clockwise from the top; none for a single round, which is the whole ring.</summary>
    private void PlaceRoundLabels(Vector2 centre, float radius, int rounds)
    {
        var shown = rounds > 1 ? rounds : 0;
        while (_roundLabels.Count < shown)
        {
            _roundLabels.Add(Reading());
        }

        for (var i = 0; i < _roundLabels.Count; i++)
        {
            var label = _roundLabels[i];
            label.Visible = i < shown;
            if (!label.Visible)
            {
                continue;
            }

            label.Text = $"R{i + 1}";
            var angle = FlightLines.RoundStart(i, rounds) + (FlightLines.RoundSpan(rounds) / 2);
            var at = centre + (Vector2.FromAngle(angle) * (radius + (RingLabelRoom / 2) + ShellPalette.SpaceXs));
            label.Size = label.GetCombinedMinimumSize();
            label.Position = at - (label.Size / 2);
        }
    }

    private void PlaceRoute(Vector2 cradle, Vector2 centre, float radius)
    {
        var start = cradle + new Vector2(ShellPalette.SpaceSm, 0);
        var outEnd = centre + (Vector2.FromAngle(Mathf.DegToRad(-150)) * radius);
        var backStart = centre + (Vector2.FromAngle(Mathf.DegToRad(150)) * radius);
        var lift = Mathf.Abs(outEnd.X - start.X) * 0.35f;

        var outward = new Bezier(start - new Vector2(0, ShellPalette.SpaceSm), new Vector2((start.X + outEnd.X) / 2, Mathf.Min(start.Y, outEnd.Y) - lift), outEnd);
        var homeward = new Bezier(backStart, new Vector2((start.X + backStart.X) / 2, Mathf.Max(start.Y, backStart.Y) + lift), start + new Vector2(0, ShellPalette.SpaceSm));
        _lines.Route(outward, homeward);

        // Each leg's time stands clear of its curve, over the outward leg's highest point and under the
        // homeward leg's lowest: at the curve's midpoint the dots, rising or falling across the
        // label's width, ran straight through it.
        Centre(_out, outward.Extreme(highest: true) - new Vector2(0, RouteLabelGap), below: false);
        Centre(_back, homeward.Extreme(highest: false) + new Vector2(0, RouteLabelGap), below: true);
    }

    private void ShowNotice(string text, bool atTop)
    {
        _notice.Text = text;
        var height = _notice.GetCombinedMinimumSize().Y;
        _notice.Position = new Vector2(0, atTop ? 0 : Size.Y - height);
        _notice.Size = _notice.GetCombinedMinimumSize();
        _notice.MoveToFront();
    }

    /// <summary>Stands <paramref name="label"/> centred on <paramref name="at"/>, with its top there (<paramref name="below"/>) or its bottom.</summary>
    private static void Centre(Label label, Vector2 at, bool below)
    {
        label.Size = label.GetCombinedMinimumSize();
        label.Position = new Vector2(at.X - (label.Size.X / 2), below ? at.Y : at.Y - label.Size.Y);
    }

    private static void Place(Control control, (int X, int Y, int W, int H) rect)
    {
        control.Position = new Vector2(rect.X, rect.Y);
        control.Size = new Vector2(rect.W, rect.H);
    }

    private Label Caption(string variation)
    {
        var label = ShellTheme.Text("", variation);
        label.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(label);
        return label;
    }

    /// <summary>A small reading on the stage: a leg's time, a round's number.</summary>
    private Label Reading()
    {
        var label = ShellTheme.Text("", ShellTheme.Value);
        label.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        label.AddThemeColorOverride("font_color", ShellPalette.Projection);
        label.MouseFilter = MouseFilterEnum.Ignore;
        AddChild(label);
        return label;
    }

    /// <summary>A quadratic curve, which is all a route out and back needs.</summary>
    private readonly record struct Bezier(Vector2 From, Vector2 Control, Vector2 To)
    {
        public Vector2 At(float t) =>
            ((1 - t) * (1 - t) * From) + (2 * (1 - t) * t * Control) + (t * t * To);

        /// <summary>The curve's highest point on screen, or its lowest.</summary>
        public Vector2 Extreme(bool highest)
        {
            const int samples = 32;
            var best = From;
            for (var k = 1; k <= samples; k++)
            {
                var point = At(k / (float)samples);
                if (highest ? point.Y < best.Y : point.Y > best.Y)
                {
                    best = point;
                }
            }

            return best;
        }
    }

    /// <summary>
    /// The site's window: a hexagon that clips the scene inside it (<see cref="CanvasItem.ClipChildren"/>),
    /// so the drawing is seen through a port rather than as a strip with its corners cut off.
    /// <para>
    /// <b>Nothing it stands in may clip by its children too.</b> The engine runs one such clip at a time: inside another it
    /// drops this one and draws its mask as a plain shape over the scene, a solid white hexagon.
    /// </para>
    /// </summary>
    private sealed partial class HexWindow : Control
    {
        public HexWindow()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            ClipChildren = ClipChildrenMode.Only;
        }

        public override void _Draw() => DrawColoredPolygon(Corners(Size / 2, Size.X / 2), Colors.White);

        /// <summary>A hexagon's corners, flat top and bottom, its points left and right.</summary>
        public static Vector2[] Corners(Vector2 centre, float radius) =>
            Enumerable.Range(0, 6).Select(k => centre + (Vector2.FromAngle(k * Mathf.Tau / 6) * radius)).ToArray();
    }

    /// <summary>
    /// The lines between the controls: the hex's outline, the ring of rounds and the dotted route
    /// with its arrowheads. A drawing layer and nothing else; it takes no input.
    /// </summary>
    private sealed partial class FlightLines : Control
    {
        private Vector2 _centre;
        private float _radius;
        private float _hexRadius;
        private IReadOnlyList<int> _lanes = Array.Empty<int>();
        private Bezier? _out;
        private Bezier? _back;

        public FlightLines() => MouseFilter = MouseFilterEnum.Ignore;

        /// <summary>Where round <paramref name="i"/> of <paramref name="rounds"/> starts, clockwise from the top.</summary>
        public static float RoundStart(int i, int rounds) =>
            -Mathf.Pi / 2 + (RoundGap / 2) + (i * Mathf.Tau / rounds);

        public static float RoundSpan(int rounds) => (Mathf.Tau / rounds) - RoundGap;

        /// <summary>The hex and the ring: one segment per entry of <paramref name="lanes"/>, split into that many lanes.</summary>
        public void Ring(Vector2 centre, float radius, float hexRadius, IReadOnlyList<int> lanes)
        {
            (_centre, _radius, _hexRadius, _lanes) = (centre, radius, hexRadius, lanes);
            QueueRedraw();
        }

        public void Route(Bezier outward, Bezier homeward)
        {
            (_out, _back) = (outward, homeward);
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (_radius > 0)
            {
                var hex = HexWindow.Corners(_centre, _hexRadius);
                var outline = hex.Append(hex[0]).ToArray();
                DrawPolyline(outline, ShellPalette.GlassGlow, 5f, antialiased: true);
                DrawPolyline(outline, ShellPalette.Projection, 1.5f, antialiased: true);

                var rounds = _lanes.Count;
                for (var i = 0; i < rounds; i++)
                {
                    var (from, span) = rounds > 1 ? (RoundStart(i, rounds), RoundSpan(rounds)) : (0f, Mathf.Tau);
                    Segment(from, span, Math.Max(1, _lanes[i]));
                }
            }

            if (_out is { } outward)
            {
                Dots(outward);
            }

            if (_back is { } homeward)
            {
                Dots(homeward);
            }
        }

        /// <summary>
        /// One round's segment: a single thick arc for one bot, or as many thin concentric arcs as bots
        /// fly in the round, centred on the ring, so a crew reads as lanes and a short last round as
        /// fewer of them (the 4-bay mockup's ring).
        /// </summary>
        private void Segment(float from, float span, int lanes)
        {
            if (lanes == 1)
            {
                DrawArc(_centre, _radius, from, from + span, 48, ShellPalette.GlassGlow, 8f, antialiased: true);
                DrawArc(_centre, _radius, from, from + span, 48, ShellPalette.Projection, 3f, antialiased: true);
                return;
            }

            DrawArc(_centre, _radius, from, from + span, 48, ShellPalette.GlassGlow, (lanes * LanePitch) + 4f, antialiased: true);
            for (var lane = 0; lane < lanes; lane++)
            {
                var r = _radius + ((lane - ((lanes - 1) / 2f)) * LanePitch);
                DrawArc(_centre, r, from, from + span, 48, ShellPalette.Projection, 1.5f, antialiased: true);
            }
        }

        /// <summary>The route as dots at an even pitch along the curve, and an arrowhead where it arrives.</summary>
        private void Dots(Bezier curve)
        {
            const int samples = 64;
            var travelled = 0f;
            var previous = curve.From;
            DrawCircle(previous, DotRadius, ShellPalette.Projection);

            for (var k = 1; k <= samples; k++)
            {
                var point = curve.At(k / (float)samples);
                travelled += point.DistanceTo(previous);
                previous = point;
                if (travelled >= DotPitch)
                {
                    travelled = 0;
                    DrawCircle(point, DotRadius, ShellPalette.Projection);
                }
            }

            var heading = (curve.To - curve.At(0.95f)).Normalized();
            var side = new Vector2(-heading.Y, heading.X) * (ArrowSize / 2);
            var tip = curve.To;
            var heel = tip - (heading * ArrowSize);
            DrawPolyline(new[] { heel + side, tip, heel - side }, ShellPalette.Projection, 1.5f, antialiased: true);
        }
    }
}
