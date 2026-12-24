namespace Dimenship.Shell;

/// <summary>
/// One star, at a share of the nebula's picture across and down, <paramref name="Radius"/> pixels large.
/// </summary>
public readonly record struct FieldStar(float X, float Y, float Radius, float Strength, float Phase, bool Twinkles)
{
    /// <summary>How strong it is drawn at <paramref name="ms"/> of frame time, 0 to 1: the same always, but for one that twinkles.</summary>
    public float Alpha(long ms) => Twinkles ? Strength * (0.6f + (0.4f * MathF.Sin((ms / 900f) + Phase))) : Strength;
}

/// <summary>One mote of drifting dust, at a share of its layer's span, <paramref name="Radius"/> pixels large, and how fast it drifts.</summary>
public readonly record struct FieldMote(float X, float Y, float Radius, float Alpha, float Drift);

/// <summary>
/// The motes of one depth. <paramref name="Depth"/> is how far they move for a camera that moves by 1: under 1 is behind
/// the field, over 1 is before it.
/// </summary>
public sealed record FieldDust(float Depth, bool InFront, IReadOnlyList<FieldMote> Motes)
{
    /// <summary>How far past each side of the view a mote goes before it comes back at the other, in pixels, so none is seen to jump.</summary>
    private const float Margin = 20f;

    /// <summary>
    /// Where <paramref name="mote"/> is in a view of <paramref name="view"/> pixels whose camera stands at
    /// <paramref name="camera"/>, <paramref name="ms"/> of frame time in. Worked out and not stepped, so a camera that comes
    /// back finds the dust it left and a layer costs no memory of where its motes were.
    /// </summary>
    public (float X, float Y) Place(in FieldMote mote, long ms, (float X, float Y) camera, (float Width, float Height) view)
    {
        var drifted = ms / 1000f * mote.Drift;
        return (
            Wrap(mote.X, -(camera.X * Depth) - (drifted * 2f), view.Width),
            Wrap(mote.Y, -(camera.Y * Depth) + (drifted * 0.4f), view.Height));
    }

    private static float Wrap(float share, float moved, float side)
    {
        var span = side + (2f * Margin);
        var at = ((share * span) + moved) % span;
        return (at < 0f ? at + span : at) - Margin;
    }
}

/// <summary>
/// An ice streak at one moment: the shares of the view it set out from, which way it goes (1 or -1), how far along it is,
/// 0 to 1, and how strong.
/// </summary>
public readonly record struct FieldStreak(float X, float Y, float Side, float Along, float Alpha);

/// <summary>A far flash at one moment: the shares of the view it is at, its radius in pixels and how strong it is.</summary>
public readonly record struct FieldFlash(float X, float Y, float Radius, float Alpha);

/// <summary>
/// What stands and drifts before the nebula of a trip's field (seeded rock field spec, Decision 11): stars fixed with it,
/// three depths of dust, and now and then a streak or a flash. The numbers are the approved mockup's
/// (<c>docs/art/rock-field/mockup.html</c>), but for when the first streak comes.
/// <para>
/// All of it comes of the trip's seed, so a replay flies through the sky the trip did, and it is shown from the launch, when
/// the rocks of the same seed must not be. Its numbers are therefore a stream of their own (<see cref="BackdropSequence"/>): read
/// off the seed as the field is grown, the first stars would stand where the first rocks are.
/// </para>
/// <para>
/// What moves is a function of the frame time it is given and never of the trip's moment: a sky that stopped with a pause
/// or ran five times faster at ×5 would read as something the trip does.
/// </para>
/// </summary>
public sealed class FieldBackdrop
{
    private const int StarCount = 170;

    private const float TwinkleShare = 0.15f;

    /// <summary>How often a streak and a flash come and how long each lasts, in frame milliseconds, and how long before the first
    /// of each. A streak at once would cross every time a trip or a replay is opened, and read as part of the opening.</summary>
    private const int StreakEveryMs = 13_000, StreakMs = 1_100, FirstStreakMs = 7_000, FlashEveryMs = 19_000, FlashMs = 1_800, FirstFlashMs = 13_000;

    private readonly int _events;

    private FieldBackdrop(IReadOnlyList<FieldStar> stars, IReadOnlyList<FieldDust> dust, int events)
    {
        Stars = stars;
        Dust = dust;
        _events = events;
    }

    public IReadOnlyList<FieldStar> Stars { get; }

    /// <summary>The dust, the farthest first.</summary>
    public IReadOnlyList<FieldDust> Dust { get; }

    /// <summary>The backdrop of the field grown from <paramref name="seed"/>.</summary>
    public static FieldBackdrop Of(ulong seed)
    {
        var next = new BackdropSequence(seed, BackdropSequence.Scattered);
        var stars = new FieldStar[StarCount];

        for (var i = 0; i < stars.Length; i++)
        {
            stars[i] = new FieldStar(
                next.Share(), next.Share(), 0.4f + (next.Share() * next.Share() * 1.3f), 0.15f + (next.Share() * 0.6f),
                next.Share() * MathF.Tau, next.Share() < TwinkleShare);
        }

        var dust = new[]
        {
            Layer(ref next, 70, 0.25f, inFront: false, radius: 0.5f, alpha: 0.22f, drift: 1f),
            Layer(ref next, 45, 0.55f, inFront: false, radius: 0.8f, alpha: 0.28f, drift: 1.7f),
            Layer(ref next, 14, 1.5f, inFront: true, radius: 1.7f, alpha: 0.12f, drift: 4f),
        };

        return new FieldBackdrop(stars, dust, (int)next.Next());
    }

    /// <summary>The streak crossing at <paramref name="ms"/> of frame time, or null between two.</summary>
    public FieldStreak? Streak(long ms)
    {
        if (Passing(ms, FirstStreakMs, StreakEveryMs, StreakMs) is not var (nth, along))
        {
            return null;
        }

        return new FieldStreak(
            Speck.Scatter(nth, _events, 1), Speck.Scatter(nth, _events, 2) * 0.6f, Speck.Scatter(nth, _events, 3) < 0.5f ? -1f : 1f,
            along, MathF.Sin(along * MathF.PI) * 0.55f);
    }

    /// <summary>The flash fading at <paramref name="ms"/> of frame time, or null between two.</summary>
    public FieldFlash? Flash(long ms)
    {
        if (Passing(ms, FirstFlashMs, FlashEveryMs, FlashMs) is not var (nth, along))
        {
            return null;
        }

        return new FieldFlash(
            Speck.Scatter(nth, _events, 5), Speck.Scatter(nth, _events, 6),
            10f + (70f * MathF.Sqrt(along)), 0.3f * (1f - along) * (1f - along));
    }

    /// <summary>
    /// Which of the rare things that come every <paramref name="every"/> milliseconds from <paramref name="first"/> on is
    /// under way at <paramref name="ms"/>, and how far through its <paramref name="lasts"/> it is, 0 to 1; null between two.
    /// </summary>
    private static (int Nth, float Along)? Passing(long ms, long first, long every, long lasts)
    {
        var since = ms - first;
        return since < 0 || since % every >= lasts ? null : ((int)(since / every), since % every / (float)lasts);
    }

    private static FieldDust Layer(ref BackdropSequence next, int count, float depth, bool inFront, float radius, float alpha, float drift)
    {
        var motes = new FieldMote[count];

        for (var i = 0; i < motes.Length; i++)
        {
            motes[i] = new FieldMote(
                next.Share(), next.Share(), radius * (0.7f + (next.Share() * 0.7f)), alpha * (0.5f + next.Share()),
                drift * (0.3f + next.Share()));
        }

        return new FieldDust(depth, inFront, motes);
    }
}

/// <summary>
/// The numbers a field's background is made of: SplitMix64 from a state that is the trip's seed, all 64 bits of it, mixed with
/// the name of a stream. Mixed before the first number is drawn, because the field's rocks are drawn from the same seed as it
/// stands, and a background that began there too would give their places away before the craft has seen them.
/// </summary>
internal struct BackdropSequence(ulong seed, ulong stream)
{
    /// <summary>The nebula's stream, and that of the stars, the dust and the rare things.</summary>
    public const ulong Nebula = 0x4E4542554C41, Scattered = 0x5354415253;

    /// <summary>SplitMix64's step from one state to the next.</summary>
    internal const ulong Step = 0x9E3779B97F4A7C15;

    private ulong _state = Mix(Mix(seed) ^ stream);

    public ulong Next() => Mix(_state += Step);

    /// <summary>The next number as one from 0 up to 1.</summary>
    public float Share() => (Next() >> 40) / (float)(1 << 24);

    /// <summary>SplitMix64's finaliser: numbers that are neighbours going in share nothing coming out.</summary>
    internal static ulong Mix(ulong z)
    {
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EB;
        return z ^ (z >> 31);
    }
}
