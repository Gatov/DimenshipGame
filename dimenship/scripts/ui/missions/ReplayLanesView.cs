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
/// <para>
/// <b>A press also says which bot it was on</b> (<see cref="LanePicked"/>; Decision 17, variant A of the same folder): on
/// a lane, on a mark of it, or on its name, which moves nothing, so the player can ask about another bot at the moment
/// on screen. Which lane the sentence under the lanes is about is its host's to say (<see cref="Mark"/>), and that
/// lane's name is lit behind a pointer.
/// </para>
/// </summary>
public sealed partial class ReplayLanesView : Control
{
    /// <summary>A legend entry's swatch, and the gap to its word.</summary>
    private static readonly Vector2 Swatch = new(16, 9);

    /// <summary>The room a transit's words keep to each side, under which the box is drawn without them.</summary>
    private const float TransitInset = 6f;

    /// <summary>The narrowest span that gives up a unit for the seam before it.</summary>
    private const float SeamLeast = 3f;

    /// <summary>The room the legend keeps from the scrub's end, and from the view's right edge.</summary>
    private const float LegendLead = ShellPalette.SpaceLg;
    private const float LegendTrail = ShellPalette.SpaceSm;

    private ReplayLanes? _lanes;
    private float _left;
    private float _right;
    private long _tick;
    private int _subTickPermille;

    /// <summary>
    /// The line down every lane at the moment on screen, a control of its own that is moved and never drawn again: a
    /// playing replay moves it every frame, and drawn with the lanes it had every span, name and mark drawn again
    /// several times for each pixel it went.
    /// </summary>
    private readonly MomentLine _moment = new();

    /// <summary>
    /// The legend of the lanes shown, measured once for them and again when the theme changes: the replay view asks
    /// <see cref="LegendNeed"/> every frame, and a font is not asked the width of the same seven words sixty times a
    /// second.
    /// </summary>
    private LegendOf? _legend;

    /// <summary>The legend's entries, a kind each and then the pip's (no tone), the width of each with its swatch, and the room they need.</summary>
    private sealed record LegendOf((string Word, LaneTone? Tone)[] Entries, float[] Widths, float Need);

    /// <summary>The button is down on a lane: moving the pointer scrubs.</summary>
    private bool _scrubbing;

    /// <summary>
    /// The player pressed the lanes: the tick from the launch they mean, and whether it was a mark they pressed (and so
    /// the moment a line of the report is about) or a place on a lane.
    /// </summary>
    public event Action<long, bool>? Pressed;

    /// <summary>The player pressed on a bot's lane, on a mark of it or on its name: the lane's number, from 0.</summary>
    public event Action<int>? LanePicked;

    /// <summary>The lane whose name is marked as the one the sentence is about, or null for none.</summary>
    private int? _marked;

    /// <summary>The pointer before a marked name: how wide it is, and the room to the name.</summary>
    private const float PointerWide = 4f;
    private const float PointerGap = 3f;

    public ReplayLanesView()
    {
        // Not clipped: the first lane's pips stand half over the band's top edge. A name is cut to its room as it is drawn.
        MouseFilter = MouseFilterEnum.Stop;
        Resized += QueueRedraw;
        AddChild(_moment);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationThemeChanged)
        {
            _legend = null;
        }
    }

    /// <summary>Shows <paramref name="lanes"/>, or nothing for a trip that has none.</summary>
    public void Show(ReplayLanes? lanes)
    {
        if (ReferenceEquals(lanes, _lanes))
        {
            return;
        }

        _lanes = lanes;
        _legend = null;
        _scrubbing = false;
        PlaceMoment();
        QueueRedraw();
    }

    /// <summary>Marks the name of <paramref name="lane"/> as the one the sentence under the lanes is about; null marks none.</summary>
    public void Mark(int? lane)
    {
        if (lane != _marked)
        {
            _marked = lane;
            QueueRedraw();
        }
    }

    /// <summary>Where the scrub bar's handle stands at the trip's start and at its end, in this view's own x.</summary>
    public void Between(float left, float right)
    {
        if (left == _left && right == _right)
        {
            return;
        }

        (_left, _right) = (left, right);
        PlaceMoment();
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
            return _lanes is { All.Count: > 0 } lanes ? Legend(lanes).Need : 0f;
        }
    }

    private LegendOf Legend(ReplayLanes lanes)
    {
        if (_legend is { } measured)
        {
            return measured;
        }

        var font = GetThemeDefaultFont();
        var entries = lanes.Kinds.Select(kind => (ReplayWords.Of(kind), (LaneTone?)LaneLook.ToneOf(kind))).Append((ReplayWords.Mark, null)).ToArray();
        var widths = Array.ConvertAll(
            entries, entry => Swatch.X + ShellPalette.SpaceSm + font.GetStringSize(entry.Item1, HorizontalAlignment.Left, -1, ShellPalette.FontMicro).X);
        var wide = ReplayLaneLayout.LegendWidth(widths, ReplayLaneLayout.LegendRows(lanes.All.Count));
        return _legend = new LegendOf(entries, widths, wide > 0f ? LegendLead + wide + LegendTrail : 0f);
    }

    /// <summary>The moment on screen: <paramref name="tick"/> ticks from the launch and a share of the next.</summary>
    public void Moment(long tick, int subTickPermille)
    {
        if (tick == _tick && subTickPermille == _subTickPermille)
        {
            return;
        }

        (_tick, _subTickPermille) = (tick, subTickPermille);
        PlaceMoment();
    }

    /// <summary>Stands the moment's line where its tick does, as tall as the band, or hides it with nothing to stand on.</summary>
    private void PlaceMoment()
    {
        _moment.Visible = Shown is not null;
        if (Shown is { } lanes)
        {
            _moment.Position = new Vector2(X(_tick + (_subTickPermille / 1000d)), 0f);
            _moment.Size = new Vector2(1f, ReplayLaneLayout.Height(lanes.All.Count));
        }
    }

    private float X(double tick) => ReplayLaneLayout.X(tick, _lanes!.Length, _left, _right);

    /// <summary>The lanes as drawn, or null where nothing is: with none, with none in them, or before the scrub's ends are known.</summary>
    private ReplayLanes? Shown => _lanes is { All.Count: > 0 } && _right > _left ? _lanes : null;

    /// <summary>Whether lanes are drawn. For the rehearsal, which waits for a replay's lanes before it presses one.</summary>
    public bool ShowsLanes => Shown is not null;

    /// <summary>Where the pip of a mark at tick <paramref name="at"/> stands on lane <paramref name="lane"/> of <paramref name="count"/>: on the lane's top edge.</summary>
    private Vector2 Pip(int lane, long at, int count) => new(X(at), ReplayLaneLayout.LaneTop(lane, count));

    /// <summary>Where tick <paramref name="at"/> stands on the middle of the bar of lane <paramref name="lane"/> of <paramref name="count"/>: under its pip, half a lane down.</summary>
    private Vector2 MidLane(int lane, long at, int count) => Pip(lane, at, count) + new Vector2(0f, ReplayLaneLayout.LaneHeight(count) / 2f);

    /// <summary>
    /// Where mark <paramref name="mark"/> of lane <paramref name="lane"/> stands, both from 0: on the lane's top edge,
    /// where its pip is drawn. Null with no lanes shown, or for a lane or a mark they do not hold. For the rehearsal,
    /// whose press on a lane is a real click at a place: one it worked out from numbers of its own would go on pressing
    /// where a lane once stood.
    /// </summary>
    public Vector2? PlaceOfMark(int lane, int mark) =>
        Shown is { } lanes && lane >= 0 && lane < lanes.All.Count && mark >= 0 && mark < lanes.All[lane].Marks.Count
            ? Pip(lane, lanes.All[lane].Marks[mark].At, lanes.All.Count)
            : null;

    /// <summary>
    /// The place on lane <paramref name="lane"/> nearest before its mark <paramref name="mark"/> that a press takes for
    /// the lane and for no mark, by the test a press is put to (<see cref="MarkAt"/>), down to the start of the work.
    /// Null where <see cref="PlaceOfMark"/> is, and with no such place. For the rehearsal's press on what the bot was
    /// doing before it chose: a count of ticks is a few pixels in a narrow window, and a press that near is a second
    /// press on the mark.
    /// </summary>
    public Vector2? PlaceBeforeMark(int lane, int mark)
    {
        if (Shown is not { } lanes || PlaceOfMark(lane, mark) is null)
        {
            return null;
        }

        for (var tick = lanes.All[lane].Marks[mark].At - 1; tick >= lanes.WorkStart; tick--)
        {
            var place = MidLane(lane, tick, lanes.All.Count);
            if (MarkAt(place) is null)
            {
                return place;
            }
        }

        return null;
    }

    private static Color Colour(LaneTone tone) => tone switch
    {
        LaneTone.Travel => ShellPalette.LaneTravel,
        LaneTone.Work => ShellPalette.LaneWork,
        LaneTone.Handover => ShellPalette.LaneHandover,
        LaneTone.Lost => ShellPalette.LaneLost,
        LaneTone.Burdened => ShellPalette.LaneBurdened,
        LaneTone.Quiet => ShellPalette.LaneQuiet,
        LaneTone.Fallen => ShellPalette.LaneFallen,
        _ => throw new ArgumentOutOfRangeException(nameof(tone), tone, "A tone with no colour."),
    };

    public override void _Draw()
    {
        if (Shown is not { } lanes)
        {
            return;
        }

        var count = lanes.All.Count;
        var compact = ReplayLaneLayout.Compact(count);
        var high = ReplayLaneLayout.LaneHeight(count);
        var font = GetThemeDefaultFont();

        DrawTransit(font, 0, lanes.WorkStart, count);
        DrawTransit(font, lanes.WorkEnd, lanes.Length, count);

        var nameSize = compact ? ShellPalette.FontLaneCompact : ShellPalette.FontMicro;
        for (var i = 0; i < count; i++)
        {
            var bot = lanes.All[i];
            var top = ReplayLaneLayout.LaneTop(i, count);
            // The marked name stands right of its pointer, so the pointer never lies over a letter.
            var marked = i == _marked;
            var nameAt = ShellPalette.SpaceSm + (marked ? PointerWide + PointerGap : 0f);
            if (marked)
            {
                var mid = top + (high / 2f);
                var reach = Mathf.Min(PointerWide, high / 2f);
                DrawColoredPolygon(
                    [new Vector2(ShellPalette.SpaceSm, mid - reach), new Vector2(ShellPalette.SpaceSm + PointerWide, mid), new Vector2(ShellPalette.SpaceSm, mid + reach)],
                    ShellPalette.TextTitle);
            }

            DrawString(
                font, new Vector2(nameAt, Baseline(font, nameSize, top, high)), bot.Name,
                HorizontalAlignment.Left, Mathf.Max(1f, _left - ShellPalette.SpaceMd - nameAt), nameSize,
                marked ? ShellPalette.TextTitle : ShellPalette.TextDim);

            string? before = null;
            foreach (var span in bot.Spans)
            {
                // A span of no length (a work of none) is still a hairline, so the lane says what its bot did.
                var from = X(span.Start);
                var wide = Mathf.Max(1f, X(span.End) - from);

                // Two that touch and differ only in whom they are with would be one bar without a seam between them.
                var seam = before is not null && span.Whom is not null && wide >= SeamLeast ? 1f : 0f;
                DrawSwatch(new Rect2(from + seam, top, wide - seam, high), LaneLook.ToneOf(span.Kind));
                before = span.Whom;
            }
        }

        // Over every span, so a mark at the seam of two is not half under the later one.
        for (var i = 0; i < count; i++)
        {
            foreach (var mark in lanes.All[i].Marks)
            {
                DrawPip(Pip(i, mark.At, count), compact);
            }
        }

        DrawLegend(font, lanes, count, compact);
    }

    /// <summary>The moment's line and the cap over it, drawn once at its own left edge and stood by its place.</summary>
    private sealed partial class MomentLine : Control
    {
        public MomentLine()
        {
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Draw()
        {
            DrawLine(new Vector2(0f, 1f), new Vector2(0f, Size.Y - 1f), ShellPalette.LaneMark, 1f);
            DrawColoredPolygon([new Vector2(-3.5f, 0f), new Vector2(3.5f, 0f), new Vector2(0f, 4f)], ShellPalette.LaneMark);
        }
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
        var legend = Legend(lanes);

        var left = _right + LegendLead;
        var rows = ReplayLaneLayout.LegendRows(count);
        var places = ReplayLaneLayout.Legend(legend.Widths, rows, Size.X - left - LegendTrail);
        var top = (ReplayLaneLayout.Height(count) - (Math.Min(rows, legend.Entries.Length) * ReplayLaneLayout.TextLine)) / 2f;

        for (var i = 0; i < places.Count; i++)
        {
            var at = new Vector2(left + places[i].X, top + (places[i].Row * ReplayLaneLayout.TextLine));
            var swatch = new Rect2(at + new Vector2(0, (ReplayLaneLayout.TextLine - Swatch.Y) / 2f), Swatch);
            if (legend.Entries[i].Tone is { } tone)
            {
                DrawSwatch(swatch, tone);
            }
            else
            {
                DrawPip(swatch.GetCenter(), compact);
            }

            DrawString(
                font, new Vector2(at.X + Swatch.X + ShellPalette.SpaceSm, Baseline(font, size, at.Y, ReplayLaneLayout.TextLine)),
                legend.Entries[i].Word, HorizontalAlignment.Left, -1, size, ShellPalette.TextDim);
        }
    }

    /// <summary>The baseline that stands a line of <paramref name="size"/> in the middle of a band from <paramref name="top"/>.</summary>
    private static float Baseline(Font font, int size, float top, float high) =>
        top + ((high + font.GetAscent(size) - font.GetDescent(size)) / 2f);

    /// <summary>Whether <paramref name="x"/> is over the lanes themselves, and not over the names or the legend.</summary>
    private bool OverLanes(float x) => x >= _left - ReplayLaneLayout.MarkReach && x <= _right + ReplayLaneLayout.MarkReach;

    /// <summary>The lane whose name is under <paramref name="at"/>, left of the lanes themselves, or -1.</summary>
    private int NameAt(Vector2 at) =>
        _lanes is { } lanes && at.X >= 0f && !OverLanes(at.X) && at.X < _left ? ReplayLaneLayout.LaneAt(at.Y, lanes.All.Count) : -1;

    /// <summary>The mark the pointer means at <paramref name="at"/>, with its lane's number, or null.</summary>
    private (int Lane, LaneMark Mark)? MarkAt(Vector2 at)
    {
        if (_lanes is not { } lanes || !OverLanes(at.X))
        {
            return null;
        }

        var lane = ReplayLaneLayout.MarkLaneAt(at.Y, lanes.All.Count);
        if (lane < 0)
        {
            return null;
        }

        var marks = lanes.All[lane].Marks;
        var mark = ReplayLaneLayout.MarkAt(marks.Select(m => X(m.At)).ToList(), at.X);
        return mark < 0 ? null : (lane, marks[mark]);
    }

    /// <summary>
    /// A mark's tooltip is what the lanes say of it (<see cref="ReplayLanes.MarkTip"/>), and any other place's what they
    /// say of the tick and the lane under the pointer (<see cref="ReplayLanes.Tip"/>). Which tick and which lane that
    /// is are <see cref="ReplayLaneLayout"/>'s.
    /// </summary>
    public override string _GetTooltip(Vector2 atPosition)
    {
        if (_lanes is not { } lanes || _right <= _left)
        {
            return "";
        }

        if (MarkAt(atPosition) is { } hit)
        {
            return lanes.MarkTip(hit.Lane, hit.Mark.At);
        }

        var tick = ReplayLaneLayout.TickUnder(atPosition.X, lanes.Length, _left, _right);
        return tick >= 0 && ReplayLaneLayout.InBand(atPosition.Y, lanes.All.Count)
            ? lanes.Tip(ReplayLaneLayout.LaneAt(atPosition.Y, lanes.All.Count), tick)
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
                // The lane first, so whoever hears the tick already knows whose moment it is. A press in a gap or on a
                // transit's box between two lanes is on no bot: the replay goes to the place and nobody is picked.
                if (MarkAt(button.Position) is { } hit)
                {
                    LanePicked?.Invoke(hit.Lane);
                    Pressed?.Invoke(hit.Mark.At, true);
                }
                else
                {
                    if (ReplayLaneLayout.LaneAt(button.Position.Y, lanes.All.Count) is >= 0 and var lane)
                    {
                        LanePicked?.Invoke(lane);
                    }

                    _scrubbing = true;
                    Pressed?.Invoke(ReplayLaneLayout.TickAt(button.Position.X, lanes.Length, _left, _right), false);
                }

                AcceptEvent();
                break;

            case InputEventMouseButton { ButtonIndex: MouseButton.Left } button when NameAt(button.Position) is >= 0 and var named:
                LanePicked?.Invoke(named);
                AcceptEvent();
                break;

            case InputEventMouseMotion motion:
                MouseDefaultCursorShape = OverLanes(motion.Position.X) || NameAt(motion.Position) >= 0 ? CursorShape.PointingHand : CursorShape.Arrow;
                if (_scrubbing)
                {
                    Pressed?.Invoke(ReplayLaneLayout.TickAt(motion.Position.X, lanes.Length, _left, _right), false);
                }

                break;
        }
    }
}
