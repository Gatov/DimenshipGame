using System;
using Dimenship.Shell;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The background of a trip's field (seeded rock field spec, Decision 11): its nebula and stars, fixed to the view, dust
/// that drifts and slides by the camera at three depths, and now and then a streak or a flash. It stands under everything a
/// <see cref="MissionScene"/> draws but for <see cref="Front"/>, the nearest dust, which the scene lays over its actors.
/// <para>
/// It keeps frame time of its own, because it is the one part of a feed that has nothing to do with the trip: a pause, a
/// scrub and a speed change leave it as it was. Reduce motion holds that time and hides what is rare; the dust still slides
/// by the camera, which moves because a miner does. A card's (<see cref="Live"/> off) is a still of the nebula and the stars.
/// </para>
/// <para>
/// <b>The nebula is made on a worker thread and never waited for.</b> The layer holds the print of its own trip and looks at
/// it each frame until it is there (<see cref="NebulaShelf{T}"/>), so a layer that is freed, or bound to another trip
/// while the worker is busy, has nothing left that could be handed the wrong picture. Until then the stars stand on the
/// panel's own ground, and the nebula comes up behind them over <see cref="FadeMs"/>.
/// </para>
/// <para>Each star and mote is a small soft texture and not a circle (<see cref="SoftDots"/>).</para>
/// </summary>
public sealed partial class FieldBackdropLayer : Control
{
    /// <summary>How long the nebula takes to come up, in frame milliseconds.</summary>
    private const int FadeMs = 300;

    /// <summary>What a streak crosses while it lasts, and its tail, in pixels, and how wide it is.</summary>
    private static readonly Vector2 StreakRun = new(260f, 70f), StreakTail = new(95f, 26f);

    private const float StreakWidth = 1.2f;

    /// <summary>How far past its own radius a dot's soft edge goes, in pixels, so one smaller than a pixel does not blink as it moves.</summary>
    private const float SoftEdge = 0.6f;

    /// <summary>
    /// <see cref="ShellPalette.NebulaHues"/> in plain bytes, which is all the worker reads. Turned into them here, as the first
    /// layer is made on the main thread, so that no Godot type is touched off it. It must stay above <see cref="Nebulas"/>:
    /// statics are set in the order they stand.
    /// </summary>
    private static readonly ((byte R, byte G, byte B) First, (byte R, byte G, byte B) Second)[] Hues =
        Array.ConvertAll(ShellPalette.NebulaHues, hue => (Bytes(hue.First), Bytes(hue.Second)));

    /// <summary>The nebulas made lately, for every feed and card of the process.</summary>
    private static readonly NebulaShelf<ImageTexture> Nebulas = new(Render, Develop);

    /// <summary>Whether the shelf has been told to let go as the tree's root leaves, which one layer does for all.</summary>
    private static bool _clearsAtExit;

    private readonly Sheet _sky, _drift;

    private FieldBackdrop? _backdrop;
    private NebulaShelf<ImageTexture>.Print? _print;
    private Vector2 _camera;

    /// <summary>Frame milliseconds since <see cref="Bind"/>, which everything that moves here goes by.</summary>
    private long _ms;

    /// <summary>Frame milliseconds the nebula has been coming up for.</summary>
    private long _fadeMs;

    private bool _still;

    public FieldBackdropLayer()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        TextureFilter = TextureFilterEnum.Linear;
        Visible = false;

        _sky = new Sheet(DrawSky);
        _drift = new Sheet(DrawDrift);
        Front = new Sheet(DrawFront) { Visible = false, TextureFilter = TextureFilterEnum.Linear };
        AddChild(_sky);
        AddChild(_drift);
    }

    /// <summary>The dust before the field, for the scene to lay over its actors and under its readings. The scene's to free.</summary>
    public Control Front { get; }

    /// <summary>Whether this is a feed's, which drifts and twinkles, and not a card's still. Set before <see cref="Bind"/>.</summary>
    public bool Live { get; set; }

    /// <summary>Shows the background of the field grown from <paramref name="seed"/>, or none for a trip with no field.</summary>
    public void Bind(ulong? seed)
    {
        _backdrop = seed is { } known ? FieldBackdrop.Of(known) : null;
        _print = seed is { } asked ? Nebulas.Ask(asked) : null;
        _ms = 0;
        _fadeMs = 0;
        Visible = _backdrop is not null;
        Front.Visible = Visible && Live;
        SetProcess(Visible);
        Redraw();
    }

    /// <summary>Lays it over a view of <paramref name="size"/> whose camera stands at <paramref name="camera"/>, in pixels.</summary>
    public void Look(Vector2 size, Vector2 camera)
    {
        if (size == Size && camera == _camera)
        {
            return;
        }

        var resized = size != Size;
        _camera = camera;
        Size = _sky.Size = _drift.Size = Front.Size = size;

        if (resized)
        {
            Redraw();
        }
        else
        {
            // The nebula and the stars are the view's and not the field's: only the dust slides by.
            _drift.QueueRedraw();
            Front.QueueRedraw();
        }
    }

    public override void _EnterTree()
    {
        if (!_clearsAtExit)
        {
            // The textures outlive every view and must not outlive the engine that holds them.
            _clearsAtExit = true;
            GetTree().Root.TreeExiting += Nebulas.Clear;
            GetTree().Root.TreeExiting += SoftDots.Clear;
        }
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree())
        {
            return;
        }

        var step = FrameClock.StepMs(delta);
        var still = !Live || Settings.Current.Graphics.ReduceMotion;

        if (_fadeMs < FadeMs && _print?.Picture is not null)
        {
            _fadeMs = still ? FadeMs : _fadeMs + step;
            QueueRedraw();
        }

        if (!still || still != _still)
        {
            _ms += still ? 0 : step;
            _still = still;
            _drift.QueueRedraw();
            Front.QueueRedraw();
        }

        // A still is done once its nebula is up, or is known never to come.
        if (!Live && (_fadeMs >= FadeMs || _print is not { IsWaiting: true }))
        {
            SetProcess(false);
        }
    }

    public override void _Draw()
    {
        if (_print?.Picture is { } nebula)
        {
            var shown = Mathf.Min(1f, _fadeMs / (float)FadeMs);
            DrawTextureRect(nebula, Sky(), false, new Color(1f, 1f, 1f, ShellPalette.NebulaStrength * shown));
        }
    }

    private void Redraw()
    {
        QueueRedraw();
        _sky.QueueRedraw();
        _drift.QueueRedraw();
        Front.QueueRedraw();
    }

    /// <summary>
    /// Where the nebula's picture is laid: over the whole view, its middle in the view's. The stars stand on it by the same
    /// rectangle, so a resize never slides them across it and a card shows the middle of its feed's sky and not all of it, squeezed.
    /// </summary>
    private Rect2 Sky()
    {
        var picture = new Vector2(NebulaPicture.Width, NebulaPicture.Height);
        var size = picture * Mathf.Max(Size.X / picture.X, Size.Y / picture.Y);
        return new Rect2((Size - size) / 2f, size);
    }

    /// <summary>The stars that never change, which are drawn once a size.</summary>
    private void DrawSky(Sheet on) => DrawStars(on, twinkling: false);

    private void DrawDrift(Sheet on)
    {
        if (!Live || _backdrop is null)
        {
            return;
        }

        DrawStars(on, twinkling: true);

        if (!_still)
        {
            DrawRare(on, _backdrop);
        }

        DrawDust(on, inFront: false);
    }

    private void DrawFront(Sheet on) => DrawDust(on, inFront: true);

    private void DrawStars(Sheet on, bool twinkling)
    {
        if (_backdrop is null)
        {
            return;
        }

        var sky = Sky();

        for (var i = 0; i < _backdrop.Stars.Count; i++)
        {
            var star = _backdrop.Stars[i];

            // On a still nothing twinkles, so there they are all drawn with the rest.
            if ((Live && star.Twinkles) == twinkling)
            {
                Dot(on, sky.Position + (new Vector2(star.X, star.Y) * sky.Size), star.Radius, star.Alpha(_ms), ShellPalette.BackdropStar);
            }
        }
    }

    private void DrawDust(Sheet on, bool inFront)
    {
        for (var i = 0; i < (_backdrop?.Dust.Count ?? 0); i++)
        {
            var layer = _backdrop!.Dust[i];

            for (var m = 0; layer.InFront == inFront && m < layer.Motes.Count; m++)
            {
                var mote = layer.Motes[m];
                var (x, y) = layer.Place(mote, _ms, (_camera.X, _camera.Y), (Size.X, Size.Y));
                Dot(on, new Vector2(x, y), mote.Radius, mote.Alpha, ShellPalette.BackdropDust);
            }
        }
    }

    private void DrawRare(Sheet on, FieldBackdrop backdrop)
    {
        var light = ShellPalette.BackdropStar;

        if (backdrop.Flash(_ms) is { } flash)
        {
            var reach = Vector2.One * flash.Radius;
            on.DrawTextureRect(SoftDots.Glow, new Rect2((new Vector2(flash.X, flash.Y) * Size) - reach, reach * 2f), false, new Color(light, flash.Alpha));
        }

        if (backdrop.Streak(_ms) is { } streak)
        {
            var way = new Vector2(streak.Side, 1f);
            var head = (new Vector2(streak.X, streak.Y) * Size) + (StreakRun * way * streak.Along);
            on.DrawPolylineColors(
                [head, head - (StreakTail * way)], [new Color(light, streak.Alpha), new Color(light, 0f)], StreakWidth, antialiased: true);
        }
    }

    /// <summary>A dot of <paramref name="radius"/> pixels: one that covers less than a pixel is dimmed by how much less.</summary>
    private void Dot(Sheet on, Vector2 at, float radius, float alpha, Color colour)
    {
        var reach = Vector2.One * (radius + SoftEdge);
        var covered = Mathf.Min(1f, Mathf.Pi * radius * radius);
        on.DrawTextureRect(SoftDots.Mote, new Rect2(at - reach, reach * 2f), false, new Color(colour, colour.A * alpha * covered));
    }

    /// <summary>The worker's half: bytes and nothing of the engine's.</summary>
    private static byte[] Render(ulong seed)
    {
        var (first, second) = Hues[NebulaPicture.Hue(seed)];
        return NebulaPicture.Render(seed, first, second);
    }

    private static (byte R, byte G, byte B) Bytes(Color colour) => ((byte)colour.R8, (byte)colour.G8, (byte)colour.B8);

    /// <summary>The main thread's half.</summary>
    private static ImageTexture Develop(byte[] picture) =>
        Texture(NebulaPicture.Width, NebulaPicture.Height, Image.Format.Rgb8, picture);

    internal static ImageTexture Texture(int width, int height, Image.Format format, byte[] pixels)
    {
        using var image = Image.CreateFromData(width, height, false, format, pixels);

        // No GPU keeps three bytes a pixel: left as it is, the engine converts it and warns of it.
        image.Convert(Image.Format.Rgba8);
        return ImageTexture.CreateFromImage(image);
    }

    /// <summary>
    /// One sheet of the layer, drawn on by <paramref name="draw"/>. Apart from one another because the engine keeps what a
    /// node drew until it is asked again: the still stars are then drawn once and not with every frame of the dust.
    /// </summary>
    private sealed partial class Sheet : Control
    {
        private readonly Action<Sheet> _draw;

        public Sheet(Action<Sheet> draw)
        {
            _draw = draw;
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Draw() => _draw(this);
    }
}

/// <summary>
/// The soft white discs that stars, motes, specks of dust and flashes are drawn with, tinted as each is drawn.
/// <para>
/// A texture and not a circle, because the engine makes a polygon of each antialiased circle and draws it on its own, about
/// 25 microseconds a dot, where one texture drawn three hundred times goes to the GPU as one.
/// </para>
/// <para>
/// Made at the first use, once for the process and not once a view, and let go as the tree's root leaves
/// (<see cref="Clear"/>), because a texture must not outlive the engine that holds it.
/// </para>
/// </summary>
internal static class SoftDots
{
    /// <summary>How far past its own radius a speck's rectangle goes, in pixels, which puts the middle of its edge on that radius, about.</summary>
    public const float SpeckEdge = 0.5f;

    /// <summary>The pictures' sizes in pixels: a dot's, and a flash's, which is drawn far larger.</summary>
    private const int DotSide = 16, GlowSide = 64;

    private static ImageTexture? _mote, _speck, _glow;

    /// <summary>A star's or a mote's: soft from a third of the way out.</summary>
    public static ImageTexture Mote => _mote ??= Radial(DotSide, away => Mathf.SmoothStep(1f, 0.35f, away));

    /// <summary>A speck of dust's or gas's, crisper: it is something in the scene and not behind it.</summary>
    public static ImageTexture Speck => _speck ??= Radial(DotSide, away => Mathf.SmoothStep(1f, 0.6f, away));

    /// <summary>A flash's.</summary>
    public static ImageTexture Glow => _glow ??= Radial(GlowSide, away => 1f - away);

    public static void Clear() => _mote = _speck = _glow = null;

    /// <summary>A white disc whose strength is <paramref name="strength"/> of the way out from its middle, 0 to 1.</summary>
    private static ImageTexture Radial(int side, Func<float, float> strength)
    {
        var pixels = new byte[side * side * 4];

        for (var i = 0; i < side * side; i++)
        {
            var from = new Vector2((i % side) + 0.5f, (i / side) + 0.5f) - (Vector2.One * side / 2f);
            pixels[i * 4] = pixels[(i * 4) + 1] = pixels[(i * 4) + 2] = 255;
            pixels[(i * 4) + 3] = (byte)(255f * strength(Mathf.Min(1f, from.Length() * 2f / side)));
        }

        return FieldBackdropLayer.Texture(side, side, Image.Format.Rgba8, pixels);
    }
}
