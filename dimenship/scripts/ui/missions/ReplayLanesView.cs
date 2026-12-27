using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Shell;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A replay's lanes, drawn (trip simulation spec, Decisions 13 and 14; look A of <c>docs/art/trip-simulation/</c>): a
/// flat bar a bot between the scene and the row of controls, its spans in a tone a kind, a pip where a line of the
/// report is about a moment, the two transits as one plain box across every lane, and a line down all of them at the
/// moment on screen.
/// <para>
/// <b>It draws what it is handed and decides nothing.</b> What a bot did and when is <see cref="ReplayLanes"/>'s, every
/// word <see cref="ReplayWords"/>', and where a lane, a tick, a mark and the legend stand is
/// <see cref="ReplayLaneLayout"/>'s, which has the tests this file cannot have. A tone's colour is the palette's. It
/// knows no kind of span: it asks <see cref="LaneLook.ToneOf"/>, so a mode with other kinds is drawn by this view as
/// it stands.
/// </para>
/// <para>
/// <b>A tick stands under the scrub bar's handle for it</b>: its host hands in the scrub's two ends
/// (<see cref="Between"/>) as it finds them, since the row's buttons come and go and the lanes keep no width of their
/// own. The bots' names stand left of the scrub's start and the legend right of its end, over the row's buttons, where
/// the band has nothing else to show.
/// </para>
/// <para>
/// A press on a lane is a press on the scrub at that place, and the replay plays or stands as it did; held and moved,
/// it scrubs. A press on a mark asks for the mark's own tick and says it was a mark, which its host answers by holding
/// the replay there (<see cref="Pressed"/>). It changes nothing itself, the replay included.
/// </para>
/// </summary>
public sealed partial class ReplayLanesView : Control
{
    /// <summary>A legend entry's swatch, and the gap to its word.</summary>
    private static readonly Vector2 Swatch = new(16, 9);

    /// <summary>The room a transit's words keep to each side, under which the box is drawn without them.</summary>
    private const float TransitInset = 6f;

    private ReplayLanes? _lanes;
    private float _left;
    private float _right;
    private long _tick;
    private int _subTickPermille;

    /// <summary>The button is down on a lane: moving the pointer scrubs.</summary>
    private bool _scrubbing;

    /// <summary>
    /// The player pressed the lanes: the tick from the launch they mean, and whether it was a mark they pressed (and so
    /// the moment a line of the report is about) or a place on a lane.
    /// </summary>
    public event Action<long, bool>? Pressed;

    public ReplayLanesView()
    {
        // Not clipped: the first lane's pips stand half over the band's top edge. A name is cut to its room as it is drawn.
        MouseFilter = MouseFilterEnum.Stop;
        Resized += QueueRedraw;
    }

    /// <summary>Shows <paramref name="lanes"/>, or nothing for a trip that has none.</summary>
    public void Show(ReplayLanes? lanes)
    {
        if (ReferenceEquals(lanes, _lanes))
        {
            return;
        }

        _lanes = lanes;
        _scrubbing = false;
        QueueRedraw();
    }

    /// <summary>Where the scrub bar's handle stands at the trip's start and at its end, in this view's own x.</summary>
    public void Between(float left, float right)
    {
        if (left == _left && right == _right)
        {
            return;
        }

        (_left, _right) = (left, right);
        QueueRedraw();
    }

    /// <summary>
    /// The room the legend needs right of the scrub's end, its own spacing included, and nothing with no lanes. The
    /// replay view asks it so the scrub can give the room up (<see cref="ReplayLaneLayout.LegendSpare"/>).
    /// </summary>
    public float LegendNeed
    {
        get
        {
            if (_lanes is not { Bots.Count: > 0 } lanes)
            {
                return 0f;
            }

            var wide = ReplayLaneLayout.LegendWidth(LegendWidths(GetThemeDefaultFont(), lanes), ReplayLaneLayout.LegendRows(lanes.Bots.Count));
            return wide > 0f ? ShellPalette.SpaceLg + wide + ShellPalette.SpaceSm : 0f;
        }
    }

    /// <summary>The legend's words, a kind each and then the pip's.</summary>
    private static List<string> LegendWords(ReplayLanes lanes) => lanes.Kinds.Select(ReplayWords.Of).Append(ReplayWords.Mark).ToList();

    /// <summary>The width of each entry of the legend, swatch and word together.</summary>
    private static List<float> LegendWidths(Font font, ReplayLanes lanes) => LegendWords(lanes)
        .Select(word => Swatch.X + ShellPalette.SpaceSm + font.GetStringSize(word, HorizontalAlignment.Left, -1, ShellPalette.FontMicro).X)
        .ToList();

    /// <summary>The moment on screen: <paramref name="tick"/> ticks from the launch and a share of the next.</summary>
    public void Moment(long tick, int subTickPermille)
    {
        if (tick == _tick && subTickPermille == _subTickPermille)
        {
            return;
        }

        (_tick, _subTickPermille) = (tick, subTickPermille);
        QueueRedraw();
    }

    private float X(double tick) => ReplayLaneLayout.X(tick, _lanes!.Length, _left, _right);

    private static Color Colour(LaneTone tone) => tone switch
    {
        LaneTone.Travel => ShellPalette.LaneTravel,
        LaneTone.Work => ShellPalette.LaneWork,
        LaneTone.Handover => ShellPalette.LaneHandover,
        LaneTone.Lost => ShellPalette.LaneLost,
        LaneTone.Burdened => ShellPalette.LaneBurdened,
        LaneTone.Quiet => ShellPalette.LaneQuiet,
        _ => throw new ArgumentOutOfRangeException(nameof(tone), tone, "A tone with no colour."),
    };

    public override void _Draw()
    {
        if (_lanes is not { } lanes || lanes.Bots.Count == 0 || _right <= _left)
        {
            return;
        }

        var count = lanes.Bots.Count;
        var compact = ReplayLaneLayout.Compact(count);
        var high = ReplayLaneLayout.LaneHeight(count);
        var font = GetThemeDefaultFont();

        DrawTransit(font, 0, lanes.WorkStart, count);
        DrawTransit(font, lanes.WorkEnd, lanes.Length, count);

        var nameSize = compact ? ShellPalette.FontLaneCompact : ShellPalette.FontMicro;
        for (var i = 0; i < count; i++)
        {
            var bot = lanes.Bots[i];
            var top = ReplayLaneLayout.LaneTop(i, count);
            DrawString(
                font, new Vector2(ShellPalette.SpaceSm, Baseline(font, nameSize, top, high)), bot.Name,
                HorizontalAlignment.Left, Mathf.Max(1f, _left - ShellPalette.SpaceMd - ShellPalette.SpaceSm), nameSize, ShellPalette.TextDim);

            foreach (var span in bot.Spans)
            {
                // A span of no length (a work of none) is still a hairline, so the lane says what its bot did.
                var from = X(span.Start);
                var bar = new Rect2(from, top, Mathf.Max(1f, X(span.End) - from), high);
                DrawSwatch(bar, LaneLook.ToneOf(span.Kind));
            }
        }

        // Over every span, so a mark at the seam of two is not half under the later one.
        for (var i = 0; i < count; i++)
        {
            foreach (var mark in lanes.Bots[i].Marks)
            {
                DrawPip(new Vector2(X(mark.At), ReplayLaneLayout.LaneTop(i, count)), compact);
            }
        }

        DrawLegend(font, lanes, count, compact);

        var now = X(_tick + (_subTickPermille / 1000d));
        var foot = ReplayLaneLayout.Height(count) - 1f;
        DrawLine(new Vector2(now, 1f), new Vector2(now, foot), ShellPalette.LaneMark, 1f);
        DrawColoredPolygon([new Vector2(now - 3.5f, 0f), new Vector2(now + 3.5f, 0f), new Vector2(now, 4f)], ShellPalette.LaneMark);
    }

    /// <summary>A span's bar, or a legend's swatch of it: the tone's fill, and a hairline round the one that is too dark to see.</summary>
    private void DrawSwatch(Rect2 bar, LaneTone tone)
    {
        DrawRect(bar, Colour(tone));
        if (tone == LaneTone.Quiet && bar.Size.X >= 2f)
        {
            DrawRect(bar.Grow(-0.5f), ShellPalette.LaneEdge, filled: false, width: 1f);
        }
    }

    /// <summary>One of the two transits: a plain box across every lane, with its words where it has the room.</summary>
    private void DrawTransit(Font font, long from, long to, int count)
    {
        if (to <= from)
        {
            return;
        }

        var box = new Rect2(X(from), ReplayLaneLayout.Margin, X(to) - X(from), ReplayLaneLayout.Height(count) - (2 * ReplayLaneLayout.Margin));
        if (box.Size.X < 2f)
        {
            return;
        }

        DrawRect(box, ShellPalette.BgPanel);
        DrawRect(box.Grow(-0.5f), ShellPalette.LaneEdge, filled: false, width: 1f);

        var size = ShellPalette.FontMicro;
        var wide = font.GetStringSize(ReplayWords.Transit, HorizontalAlignment.Left, -1, size).X;
        if (box.Size.Y >= font.GetHeight(size) && box.Size.X >= wide + (2 * TransitInset))
        {
            DrawString(
                font, new Vector2(box.Position.X + ((box.Size.X - wide) / 2f), Baseline(font, size, box.Position.Y, box.Size.Y)),
                ReplayWords.Transit, HorizontalAlignment.Left, -1, size, ShellPalette.TextFaint);
        }
    }

    /// <summary>A mark: a square on its corner, on the lane's top edge, with a dark rim so it reads on any tone.</summary>
    private void DrawPip(Vector2 at, bool compact)
    {
        var reach = compact ? 3.5f : 5f;
        DrawColoredPolygon(Diamond(at, reach + 1f), ShellPalette.BgBase);
        DrawColoredPolygon(Diamond(at, reach), ShellPalette.LaneMark);
    }

    private static Vector2[] Diamond(Vector2 at, float reach) =>
        [at + new Vector2(0, -reach), at + new Vector2(reach, 0), at + new Vector2(0, reach), at + new Vector2(-reach, 0)];

    /// <summary>
    /// The legend, right of the scrub's end: a swatch and a word for each kind the lanes hold, then the pip. Where it
    /// would not all fit, none of it is drawn (<see cref="ReplayLaneLayout.Legend"/>); the replay view has the scrub
    /// give it room first (<see cref="LegendNeed"/>).
    /// </summary>
    private void DrawLegend(Font font, ReplayLanes lanes, int count, bool compact)
    {
        var size = ShellPalette.FontMicro;
        var words = LegendWords(lanes);
        var widths = LegendWidths(font, lanes);

        var left = _right + ShellPalette.SpaceLg;
        var rows = ReplayLaneLayout.LegendRows(count);
        var places = ReplayLaneLayout.Legend(widths, rows, Size.X - left - ShellPalette.SpaceSm);
        var top = (ReplayLaneLayout.Height(count) - (Math.Min(rows, words.Count) * ReplayLaneLayout.LegendLine)) / 2f;

        for (var i = 0; i < places.Count; i++)
        {
            var at = new Vector2(left + places[i].X, top + (places[i].Row * ReplayLaneLayout.LegendLine));
            var swatch = new Rect2(at + new Vector2(0, (ReplayLaneLayout.LegendLine - Swatch.Y) / 2f), Swatch);
            if (i < lanes.Kinds.Count)
            {
                DrawSwatch(swatch, LaneLook.ToneOf(lanes.Kinds[i]));
            }
            else
            {
                DrawPip(swatch.GetCenter(), compact);
            }

            DrawString(
                font, new Vector2(at.X + Swatch.X + ShellPalette.SpaceSm, Baseline(font, size, at.Y, ReplayLaneLayout.LegendLine)),
                words[i], HorizontalAlignment.Left, -1, size, ShellPalette.TextDim);
        }
    }

    /// <summary>The baseline that stands a line of <paramref name="size"/> in the middle of a band from <paramref name="top"/>.</summary>
    private static float Baseline(Font font, int size, float top, float high) =>
        top + ((high + font.GetAscent(size) - font.GetDescent(size)) / 2f);

    /// <summary>Whether <paramref name="x"/> is over the lanes themselves, and not over the names or the legend.</summary>
    private bool OverLanes(float x) => x >= _left - ReplayLaneLayout.MarkReach && x <= _right + ReplayLaneLayout.MarkReach;

    /// <summary>The mark the pointer means at <paramref name="at"/>, with its lane, or null.</summary>
    private (BotLane Lane, LaneMark Mark)? MarkAt(Vector2 at)
    {
        if (_lanes is not { } lanes || !OverLanes(at.X))
        {
            return null;
        }

        var lane = ReplayLaneLayout.MarkLaneAt(at.Y, lanes.Bots.Count);
        if (lane < 0)
        {
            return null;
        }

        var marks = lanes.Bots[lane].Marks;
        var mark = ReplayLaneLayout.MarkAt(marks.Select(m => X(m.At)).ToList(), at.X);
        return mark < 0 ? null : (lanes.Bots[lane], marks[mark]);
    }

    /// <summary>
    /// A mark's tooltip is its line of the report, and every line where several are about one tick; a span's is its
    /// kind and its length; a transit's is its word.
    /// </summary>
    public override string _GetTooltip(Vector2 atPosition)
    {
        if (_lanes is not { } lanes || _right <= _left)
        {
            return "";
        }

        if (MarkAt(atPosition) is { } hit)
        {
            return string.Join("\n", hit.Lane.Marks.Where(mark => mark.At == hit.Mark.At).Select(mark => mark.Text));
        }

        if (atPosition.X < _left || atPosition.X > _right)
        {
            return "";
        }

        var tick = (double)(atPosition.X - _left) / (_right - _left) * lanes.Length;
        var lane = ReplayLaneLayout.LaneAt(atPosition.Y, lanes.Bots.Count);
        if (tick < lanes.WorkStart || tick >= lanes.WorkEnd)
        {
            return atPosition.Y >= ReplayLaneLayout.Margin && atPosition.Y < ReplayLaneLayout.Height(lanes.Bots.Count) - ReplayLaneLayout.Margin
                ? ReplayWords.Transit
                : "";
        }

        return lane >= 0 && lanes.Bots[lane].Spans.FirstOrDefault(span => tick >= span.Start && tick < span.End) is { } under
            ? ReplayWords.Span(under.Kind, under.End - under.Start)
            : "";
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_lanes is not { } lanes || _right <= _left)
        {
            return;
        }

        switch (@event)
        {
            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button when !button.Pressed:
                _scrubbing = false;
                break;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button when OverLanes(button.Position.X):
                if (MarkAt(button.Position) is { } hit)
                {
                    Pressed?.Invoke(hit.Mark.At, true);
                }
                else
                {
                    _scrubbing = true;
                    Pressed?.Invoke(ReplayLaneLayout.TickAt(button.Position.X, lanes.Length, _left, _right), false);
                }

                AcceptEvent();
                break;

            case InputEventMouseMotion motion:
                MouseDefaultCursorShape = OverLanes(motion.Position.X) ? CursorShape.PointingHand : CursorShape.Arrow;
                if (_scrubbing)
                {
                    Pressed?.Invoke(ReplayLaneLayout.TickAt(motion.Position.X, lanes.Length, _left, _right), false);
                }

                break;
        }
    }
}
