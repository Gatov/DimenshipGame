using System;
using System.Collections.Generic;
using System.Linq;
using Dimenship.Core.Simulation;
using Dimenship.Shell;
using Dimenship.ShellModel.Robotics;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The middle of a bot's card: its frame drawn as projected line art, a <see cref="FittingBox"/> for each socket, and a leader
/// from each box to the part it sits in (bot equipment spec, Decision 10).
/// <para>
/// The drawing is the card's to name (<see cref="BotCard.Picture"/>): the frame, with every connector, or the lamp it becomes with camouflage, and the
/// tool that is fitted, planned or drafted. A bot is told by its tool, and a gun fitted under a miner's cone read as a refit that had not worked. Every
/// other fitting shows only in its box (<see cref="MountedArt"/>). The boxes stand where the frame's sidecar puts them and are <b>never moved</b> to avoid each other. A stage too
/// small for that says so, since a layout worked out here would be a second answer to where a box belongs. With no usable art
/// the boxes stand in a plain column under the problem, because a bot can be fitted without its picture.
/// </para>
/// <para>
/// The boxes are kept while the frame is the same, so a change to one does not take the keyboard's focus from it.
/// </para>
/// </summary>
public sealed partial class BotStage : Control
{
    private const string OverlapNotice = "BOXES OVERLAP AT THIS SIZE — WIDEN THE VIEW";

    /// <summary>Frames already warned about at some size, so a window drag warns once.</summary>
    private static readonly HashSet<ItemId> WarnedOverlap = new();

    /// <summary>Whether a box was found taller than it is placed for, which is one fault however many boxes and frames have it.</summary>
    private static bool _warnedTall;

    private readonly List<FittingBox> _boxes = new();

    private TextureRect _art = null!;
    private LeaderLayer _leaders = null!;
    private Label _notice = null!;

    private ItemId? _frame;
    private string _picture = string.Empty;
    private ArtEntry<FrameArt>? _entry;
    private IReadOnlyList<SocketBox> _shown = Array.Empty<SocketBox>();

    /// <summary>A box was clicked, or took the keyboard's focus.</summary>
    public required Action<string> SocketChosen { get; init; }

    /// <summary>A box was chosen with <c>Enter</c>, or <c>Tab</c> was pressed on the last: the focus moves on to the side panel's list.</summary>
    public required Action ListWanted { get; init; }

    /// <summary>The stage was clicked away from every box. A box takes its own click, so this never fires for one.</summary>
    public required Action BackgroundClicked { get; init; }

    public override void _Ready()
    {
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Pass;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        CustomMinimumSize = new Vector2(BotArt.SmallestStage.W, BotArt.SmallestStage.H);

        _art = new TextureRect
        {
            MouseFilter = MouseFilterEnum.Ignore,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
        };
        ProjectionGlow.Apply(_art, ProjectionGlow.Create());
        AddChild(_art);

        _leaders = new LeaderLayer();
        AddChild(_leaders);

        _notice = ShellTheme.Text(string.Empty, ShellTheme.Micro);
        _notice.MouseFilter = MouseFilterEnum.Ignore;
        _notice.AddThemeColorOverride("font_color", ShellPalette.StateWarn);
        AddChild(_notice);

        Resized += Place;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
        {
            BackgroundClicked();
        }
    }

    /// <param name="picture">The bot's drawing, on the same canvas and with the same ports whatever is fitted.</param>
    public void Show(ItemId frame, string picture, IReadOnlyList<SocketBox> boxes)
    {
        if (_frame != frame || !_shown.Select(b => b.Socket).SequenceEqual(boxes.Select(b => b.Socket)))
        {
            _frame = frame;
            _entry = FrameArtLibrary.For(frame, boxes.Select(b => b.Socket).ToList());
            Rebuild(boxes);
        }

        _shown = boxes;
        _picture = picture;
        for (var i = 0; i < boxes.Count; i++)
        {
            var box = boxes[i];
            _boxes[i].Refresh(
                box.Fitting is null ? null : box.Content,
                subline: null,
                box.Fitting is { } fitting ? LineArtThumb.AssetsRoot + BotArt.Fitting(fitting) : null,
                enabled: box.Fits,
                selected: box.Picked,
                mark: box.Tag,
                faulty: box.Broken,
                nothing: box.Content);
            _boxes[i].TooltipText = box.Content;
        }

        Place();
    }

    /// <summary>Puts the keyboard's focus on the box of <paramref name="socket"/>, if there is one that can take it.</summary>
    public void FocusBox(string socket)
    {
        for (var i = 0; i < _shown.Count; i++)
        {
            if (_shown[i].Socket == socket && _shown[i].Fits)
            {
                _boxes[i].GrabFocus();
            }
        }
    }

    private void Rebuild(IReadOnlyList<SocketBox> boxes)
    {
        foreach (var box in _boxes)
        {
            RemoveChild(box);
            box.QueueFree();
        }

        _boxes.Clear();
        var last = boxes.ToList().FindLastIndex(box => box.Fits);
        for (var i = 0; i < boxes.Count; i++)
        {
            var socket = boxes[i].Socket;
            var box = new FittingBox(i, boxes[i].Kind)
            {
                Chosen = _ => SocketChosen(socket),
                Focused = _ => SocketChosen(socket),
                KeyChosen = _ => ListWanted(),
                LeavesSpace = true,
                TabbedOut = i == last ? () => ListWanted() : null,
            };
            _boxes.Add(box);
            AddChild(box);
        }
    }

    private void Place()
    {
        // Not before the container has given a size: laid out at 0x0 every box lands on every other, and is warned about.
        if (_frame is not { } frame || _entry is not { } entry || Size.X <= 0 || Size.Y <= 0)
        {
            return;
        }

        _leaders.Position = Vector2.Zero;
        _leaders.Size = Size;

        if (entry.Art is not { } art)
        {
            Column(entry);
            return;
        }

        var stage = ((int)Size.X, (int)Size.Y);
        var fit = StageGeometry.Fit(art.Canvas, stage);

        _art.Visible = true;
        _art.Position = new Vector2(fit.OffsetX, fit.OffsetY);
        _art.Size = new Vector2(
            StageGeometry.Scale(art.Canvas.W, fit.ScalePermille), StageGeometry.Scale(art.Canvas.H, fit.ScalePermille));
        _art.Texture = FrameArtLibrary.Rasterise(_picture, fit.ScalePermille);

        var rects = new List<(int X, int Y, int W, int H)>();
        var leaders = new List<IReadOnlyList<(int X, int Y)>>();
        var picked = -1;
        for (var i = 0; i < _boxes.Count; i++)
        {
            // The library has checked that the sidecar places exactly this frame's sockets.
            var placement = art.Sockets.First(socket => socket.Id == _shown[i].Socket);
            var rect = StageGeometry.BoxRect(fit, placement.Box, (FittingBox.Width, FittingBox.Height), stage);
            Put(_boxes[i], rect);
            rects.Add(rect);
            leaders.Add(StageGeometry.Leader(rect, StageGeometry.ToStage(fit, placement.Anchor)));
            picked = _shown[i].Picked ? i : picked;
        }

        _leaders.Show(leaders, picked);

        var overlapping = StageGeometry.Problems(rects, leaders).Count > 0;
        Say(overlapping ? OverlapNotice : string.Empty, atTop: false);
        if (overlapping && WarnedOverlap.Add(frame))
        {
            GD.PushWarning($"Frame art '{frame}': boxes overlap or leaders cross at a {stage.Item1}x{stage.Item2} stage.");
        }
    }

    /// <summary>No art: the boxes in the frame's order down a plain column, and a second where the stage is short, under what is wrong.</summary>
    private void Column(ArtEntry<FrameArt> entry)
    {
        _art.Visible = false;
        _art.Texture = null;
        _leaders.Show(Array.Empty<IReadOnlyList<(int X, int Y)>>(), -1);
        Say($"FRAME ART UNAVAILABLE — {entry.Warnings[0]}", atTop: true);

        var top = (ShellPalette.SpaceMd * 2) + (int)_notice.GetCombinedMinimumSize().Y;
        var (x, y) = (ShellPalette.SpaceMd, top);
        foreach (var box in _boxes)
        {
            if (y + FittingBox.Height > Size.Y && y > top)
            {
                x += FittingBox.Width + ShellPalette.SpaceMd;
                y = top;
            }

            Put(box, (x, y, FittingBox.Width, FittingBox.Height));
            y += FittingBox.Height + ShellPalette.SpaceMd;
        }
    }

    private void Say(string text, bool atTop)
    {
        _notice.Text = text;
        var height = _notice.GetCombinedMinimumSize().Y;
        _notice.Position = new Vector2(ShellPalette.SpaceMd, atTop ? ShellPalette.SpaceMd : Size.Y - height - ShellPalette.SpaceMd);
        _notice.MoveToFront();
    }

    /// <summary>
    /// Stands a box in its rect. A font that makes its content taller than the geometry allows is warned of, since no test can
    /// measure one and the stage would cut the lowest box without a word.
    /// </summary>
    private static void Put(FittingBox box, (int X, int Y, int W, int H) rect)
    {
        box.Position = new Vector2(rect.X, rect.Y);
        box.Size = new Vector2(rect.W, rect.H);
        if (!_warnedTall && box.Size.Y > rect.H)
        {
            _warnedTall = true;
            GD.PushWarning($"A socket's box is {box.Size.Y} px tall and is placed as {rect.H}: StageGeometry.BoxHeight is too small.");
        }
    }
}
