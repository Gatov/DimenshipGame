using System;
using System.Collections.Generic;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Draws the graph's edges and hosts its node cards.
/// <para>
/// A plain <see cref="Control"/>, deliberately not a container: a container lays out every
/// <see cref="Control"/> child, which would fight the explicit positions
/// <see cref="GraphGrid.Rect"/> gives each card. It is a <see cref="Control"/> rather than
/// a <c>Node2D</c> — which <c>FrostPane</c> chose for the same reason — because cards must be
/// focusable and take GUI input, and a <c>Node2D</c>'s children cannot be.
/// </para>
/// <para>
/// It takes no input itself. Cards, being deeper in the tree, get first refusal on a click, and
/// everything they do not consume falls through to the viewport that owns pan, zoom and edge
/// hit-testing.
/// </para>
/// </summary>
public sealed partial class GraphCanvas : Control
{
    /// <summary>
    /// One drawn route. <paramref name="BackId"/> is the opposing line when two routes join the
    /// same pair of storages: they are merged into one double-headed edge rather than drawn as
    /// two lines a few pixels apart, because that is what the player means by "the link".
    /// <paramref name="Forward"/> and <paramref name="Back"/> are the two directions' conveyors, each
    /// with its own arrowhead, fill reading and cargo, because one of them can be stuck full while the
    /// other runs empty. There is deliberately no merged fill: the worse-of-two rule that suits the
    /// shared stroke (<see cref="Band"/>) would report a jam on the side that has none.
    /// <paramref name="Built"/> is false when the route it draws — or the back leg it is merged
    /// with — is not: an authored interconnect nothing has commissioned yet. An unbuilt route
    /// never carries live throughput, so its <see cref="Band"/> is always <see
    /// cref="FlowBand.Idle"/>, and without this flag it would be indistinguishable from a built
    /// line nothing happens to be using right now — two very different states on the graph.
    /// <paramref name="EndsBuilt"/> is false when either card the edge joins is an unbuilt
    /// facility. Such an edge is dimmed like that card but keeps its solid stroke if the line
    /// itself is built: the dash says the line is not there yet, the alpha says it leads nowhere
    /// usable yet, and a built feed into an empty slot drawn at full strength read as a working
    /// route the moment the card beside it read as absent. That dimming holds only while the edge
    /// is quiet (<see cref="Faded"/>). A feed carrying a construction unit into the slot, or frozen
    /// with one aboard, is the one line doing real work there, and fading its load or its fault
    /// would hide the reading the player needs most.
    /// <paramref name="Clamp"/> marks a docking clamp: a Launch Pad joined to its hangar, which is
    /// one structure and not a line. It is drawn as a short solid stroke in
    /// <see cref="ShellPalette.ClampLine"/>, and never as a belt: no band, no arrowheads, no fill
    /// reading, no word and no cargo, because the pad reads the hangar directly and nothing ever
    /// travels along it. It is not a line the player can select, either.
    /// </summary>
    public sealed record Edge(
        string Id,
        string? BackId,
        IReadOnlyList<(int X, int Y)> Points,
        Belt Forward,
        Belt? Back,
        bool Built,
        bool EndsBuilt,
        bool Clamp = false)
    {
        /// <summary>
        /// The shared polyline's band: the worse of the two directions' when both exist. Each arrowhead
        /// keeps its own direction's, so a busy A→B leg does not light the idle B→A tip.
        /// </summary>
        public FlowBand Band =>
            Back is null ? Forward.Band : (FlowBand)Math.Max((int)Forward.Band, (int)Back.Band);

        /// <summary>
        /// Whether the whole edge draws at <see cref="ShellPalette.UnbuiltModulate"/>. An unbuilt
        /// line always does. A built line into an unbuilt slot does only while both its directions
        /// are idle and their belts are empty: a belt still draining after its source ran dry
        /// loads nothing, and it is working all the same.
        /// </summary>
        public bool Faded =>
            !Built ||
            (!EndsBuilt &&
             Band == FlowBand.Idle &&
             Forward.FillPermille == 0 &&
             (Back?.FillPermille ?? 0) == 0);
    }

    /// <summary>
    /// One direction's belt as the graph draws it: how hard it works, how much of it is loaded, and
    /// what it carries, slot by slot, for <see cref="BeltLayer"/> to draw moving along it.
    /// </summary>
    public sealed record Belt(FlowBand Band, long FillPermille, IReadOnlyList<BeltParcel> Parcels, long LengthTicks)
    {
        /// <summary>A clamp's, which is no belt.</summary>
        public static readonly Belt None = new(FlowBand.Idle, 0, Array.Empty<BeltParcel>(), 0);

        /// <summary>
        /// <see cref="FlowBand.Blocked"/> is the kernel's blocked status, which for a line means exactly a
        /// head it cannot put down and nothing else, so it is the one reading that says the cargo is not
        /// moving.
        /// </summary>
        public bool Frozen => Band == FlowBand.Blocked;
    }

    private const float LineWidth = 2f;

    /// <summary>
    /// An idle route is drawn finer than a working one. Width is the second channel, beside
    /// <see cref="ShellPalette.FlowIdle"/>, that keeps a vessel of a dozen quiet lines from
    /// out-drawing the cards: the wiring is there to be traced, not looked at first.
    /// </summary>
    private const float IdleLineWidth = 1.5f;

    /// <summary>A selected edge is thicker, not haloed and not recoloured: its colour is a live
    /// reading, and selection must not overwrite what the player selected it to read.</summary>
    private const float SelectionWidth = 3f;

    private const float ArrowLength = 8f;

    /// <summary>How far back from a corner the arc starts, and how far past it the arc ends.</summary>
    private const float ElbowRadius = 6f;

    /// <summary>How far back from an arrowhead its belt-fill reading sits, and how far to the
    /// side. Clear of the tip and clear of the stroke, so a merged pair's two readings never
    /// collide with each other or with the line between them.</summary>
    private const float FillLabelBack = 20f;

    private const float FillLabelSide = 11f;

    /// <summary>Drops a reading's baseline so its text is centred on the point it is placed at, and the width a centred reading is laid out in.</summary>
    private const float FillLabelBaseline = 4f;

    private const float FillLabelLevelWidth = 40f;

    /// <summary>Segments per elbow arc. Eight matches the corner detail the styleboxes use.</summary>
    private const int ElbowSegments = 8;

    private readonly BeltLayer _belts = new() { Name = "Belts" };

    private IReadOnlyList<Edge> _edges = Array.Empty<Edge>();
    private string? _selected;
    private bool _detailed;

    public IReadOnlyList<Edge> Edges => _edges;

    public override void _Ready()
    {
        // Cards are children and must receive clicks; the canvas itself never does.
        MouseFilter = MouseFilterEnum.Ignore;

        // The first child, so the cards added after it draw over the cargo, as they do the routes.
        AddChild(_belts);
    }

    /// <summary>Where the belt markers read the fraction of a tick from.</summary>
    public void BindTickPhase(Func<float> phase) => _belts.BindPhase(phase);

    public void SetEdges(IReadOnlyList<Edge> edges)
    {
        _edges = edges;
        QueueRedraw();
        RefreshBelts();
    }

    public void SetSelected(string? edgeId)
    {
        if (_selected == edgeId)
        {
            return;
        }

        _selected = edgeId;
        QueueRedraw();
        RefreshBelts();
    }

    /// <summary>
    /// Whether every line's cargo draws as item icons rather than pips: the closer zoom steps,
    /// where an icon is large enough to read and the graph is no longer the whole vessel at once.
    /// </summary>
    public void SetDetailed(bool detailed)
    {
        if (_detailed == detailed)
        {
            return;
        }

        _detailed = detailed;
        RefreshBelts();
    }

    private bool IsSelected(Edge edge) =>
        edge.Id == _selected || (edge.BackId is not null && edge.BackId == _selected);

    /// <summary>
    /// One run per direction per edge, on the same rounded path the stroke is drawn along. A
    /// direction whose belt is empty still gets none: there is nothing to draw on it.
    /// </summary>
    private void RefreshBelts()
    {
        var runs = new List<BeltLayer.Run>();

        foreach (var edge in _edges)
        {
            // A clamp carries nothing, and the belt layer never hears of one.
            if (edge.Clamp ||
                edge.Points.Count < 2 ||
                (edge.Forward.Parcels.Count == 0 && (edge.Back?.Parcels.Count ?? 0) == 0))
            {
                continue;
            }

            var path = Rounded(Corners(edge));
            var detailed = _detailed || IsSelected(edge);

            if (edge.Forward.Parcels.Count > 0)
            {
                runs.Add(Run(edge, path, edge.Forward, detailed));
            }

            if (edge.Back is { Parcels.Count: > 0 } back)
            {
                var reversed = (Vector2[])path.Clone();
                Array.Reverse(reversed);
                runs.Add(Run(edge, reversed, back, detailed));
            }
        }

        _belts.SetRuns(runs);
    }

    /// <summary>
    /// A marker takes its direction's band colour, like the arrowhead it travels towards. A belt
    /// draining after its source ran dry loads nothing and so bands idle, but its cargo is moving
    /// all the same, and drawing it in the idle colour would bury the one thing moving on the line.
    /// </summary>
    private static BeltLayer.Run Run(Edge edge, Vector2[] path, Belt belt, bool detailed) =>
        new(
            path,
            belt.Parcels,
            belt.LengthTicks,
            belt.Frozen,
            Shade(edge, ColorOf(belt.Band == FlowBand.Idle ? FlowBand.Low : belt.Band)),
            detailed);

    /// <summary>
    /// A colour as an edge draws it: dimmed the same way an unbuilt card is, alpha only, through the one
    /// shared modulate rather than a second faded colour ramp for edges.
    /// </summary>
    private static Color Shade(Edge edge, Color colour) =>
        edge.Faded ? colour * ShellPalette.UnbuiltModulate : colour;

    private static Vector2[] Corners(Edge edge)
    {
        var corners = new Vector2[edge.Points.Count];
        for (var i = 0; i < edge.Points.Count; i++)
        {
            corners[i] = new Vector2(edge.Points[i].X, edge.Points[i].Y);
        }

        return corners;
    }

    public static Color ColorOf(FlowBand band) => band switch
    {
        FlowBand.Low => ShellPalette.FlowLow,
        FlowBand.Normal => ShellPalette.FlowNormal,
        FlowBand.High => ShellPalette.FlowHigh,
        FlowBand.Blocked => ShellPalette.FlowBlocked,
        _ => ShellPalette.FlowIdle,
    };

    public override void _Draw()
    {
        var font = GetThemeDefaultFont();

        foreach (var edge in _edges)
        {
            if (edge.Points.Count < 2)
            {
                continue;
            }

            var corners = Corners(edge);

            // Rounded at draw time only. GraphGeometry keeps returning the straight polyline and
            // the hit test keeps measuring it, because that is what its unit tests cover and an
            // arc in the hit path would buy nothing a click can feel.
            var points = Rounded(corners);

            // A clamp is structure: one solid stroke, dimmed with an unbuilt pad like the card it
            // joins, and nothing else drawn on it.
            if (edge.Clamp)
            {
                DrawPolyline(points, Shade(edge, ShellPalette.ClampLine), ShellPalette.ClampWidth, antialiased: true);
                continue;
            }

            var color = Shade(edge, ColorOf(edge.Band));
            var selected = IsSelected(edge);

            // A route nothing has commissioned is dashed, in the vocabulary an unbuilt card already
            // wears: the two factory interconnects ship unbuilt beside unbuilt slots, and a language
            // that covered the cards but not the lines between them would be saying two different
            // things about one condition. Width is untouched — a dashed edge still thickens when it
            // is selected, because selection is about which line the player is reading, not what
            // state it is in.
            var idle = edge.Band == FlowBand.Idle;
            var width = selected ? SelectionWidth : idle ? IdleLineWidth : LineWidth;

            if (edge.Built)
            {
                DrawPolyline(points, color, width, antialiased: true);
            }
            else
            {
                ShellTheme.DrawDashedPolyline(this, points, color, width);
            }

            Tip(font, corners[^2], corners[^1], edge.Forward, Shade(edge, ColorOf(edge.Forward.Band)));
            if (edge.Back is { } back)
            {
                Tip(font, corners[1], corners[0], back, Shade(edge, ColorOf(back.Band)));
            }

            // No band word along the edge: the stroke's colour already says the band (the legend
            // names it), and the word was written over the fill reading on short routes.
        }
    }

    /// <summary>
    /// The same polyline with a quarter-arc at every interior corner. Each corner is replaced by a
    /// quadratic curve from a point <see cref="ElbowRadius"/> back along the incoming segment to a
    /// point the same distance along the outgoing one, with the corner itself as the control point.
    /// A corner whose shorter neighbouring segment cannot spare the radius is rounded by half that segment —
    /// an arc wider than the segment it rounds would bow the line away from where the edge runs — and only one beside a
    /// segment of no length keeps its hard turn.
    /// </summary>
    private static Vector2[] Rounded(IReadOnlyList<Vector2> corners)
    {
        var points = new List<Vector2>(corners.Count + (ElbowSegments * (corners.Count - 2)))
        {
            corners[0],
        };

        for (var i = 1; i < corners.Count - 1; i++)
        {
            var corner = corners[i];
            var into = corners[i - 1] - corner;
            var outOf = corners[i + 1] - corner;
            var radius = Mathf.Min(ElbowRadius, Mathf.Min(into.Length(), outOf.Length()) / 2f);

            if (radius <= 0f)
            {
                points.Add(corner);
                continue;
            }

            var start = corner + (into.Normalized() * radius);
            var end = corner + (outOf.Normalized() * radius);

            for (var step = 0; step <= ElbowSegments; step++)
            {
                var t = (float)step / ElbowSegments;
                points.Add(start.Lerp(corner, t).Lerp(corner.Lerp(end, t), t));
            }
        }

        points.Add(corners[^1]);
        return points.ToArray();
    }

    /// <summary>
    /// The end of one direction: its arrowhead, and beside it how full that direction's belt is. Beside
    /// the tip and not once for the edge, because a merged edge is two belts and they fill
    /// independently — which is the whole reason the reading is per side.
    /// <para>
    /// A belt carrying anything at all reads at least one percent. Rounding a live load down to
    /// nothing would say the line is empty at the exact moment it has started to back up.
    /// </para>
    /// </summary>
    private void Tip(Font font, Vector2 from, Vector2 to, Belt belt, Color color)
    {
        var direction = (to - from).Normalized();
        if (direction == Vector2.Zero)
        {
            return;
        }

        var back = to - (direction * ArrowLength);
        var side = new Vector2(-direction.Y, direction.X) * (ArrowLength * 0.45f);

        DrawPolygon(
            new[] { to, back + side, back - side },
            new[] { color, color, color });

        if (belt.FillPermille <= 0)
        {
            return;
        }

        var text = $"{Math.Max(1, belt.FillPermille / 10)}%";
        var along = to - (direction * FillLabelBack);

        if (Mathf.Abs(direction.Y) >= Mathf.Abs(direction.X))
        {
            // A vertical run: the reading stands on the screen's right of the line, left-aligned and
            // clear of it, in both directions of travel. Beside the line on the travel's right, as it
            // was, it landed on the belt's own pips on a downward run and was written across the stroke.
            DrawString(
                font,
                new Vector2(along.X + FillLabelSide, along.Y + FillLabelBaseline),
                text,
                HorizontalAlignment.Left,
                width: -1,
                fontSize: ShellPalette.FontMicro,
                modulate: color);
            return;
        }

        // A level run has no right side to stand on, so the reading sits over the line, centred.
        DrawString(
            font,
            new Vector2(along.X - (FillLabelLevelWidth / 2f), along.Y - FillLabelSide + FillLabelBaseline),
            text,
            HorizontalAlignment.Center,
            width: FillLabelLevelWidth,
            fontSize: ShellPalette.FontMicro,
            modulate: color);
    }
}
