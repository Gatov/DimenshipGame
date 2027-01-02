namespace Dimenship.Shell;

/// <summary>A box in a drawing's own units, y down, as an SVG has it.</summary>
public readonly record struct InkBox(float Left, float Top, float Right, float Bottom)
{
    public float Width => Right - Left;

    public float Height => Bottom - Top;

    /// <summary>
    /// What the strokes of <paramref name="drawing"/> cover, half a stroke's width past their points included, or its whole
    /// canvas for a drawing with no strokes. A scan runs over this and not over the canvas: the lawyer stands in the middle
    /// of hers, and a scan that started at its foot would spend its first tenth on empty glass.
    /// </summary>
    public static InkBox Of(SvgDrawing drawing)
    {
        var box = new InkBox(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
        foreach (var stroke in drawing.Strokes)
        {
            var half = stroke.Width / 2f;
            foreach (var (x, y) in stroke.Points)
            {
                box = new InkBox(
                    Math.Min(box.Left, x - half), Math.Min(box.Top, y - half), Math.Max(box.Right, x + half), Math.Max(box.Bottom, y + half));
            }
        }

        return drawing.Strokes.Count > 0 ? box : new InkBox(0, 0, drawing.Canvas.Width, drawing.Canvas.Height);
    }
}

/// <summary>
/// One moment of a scan, in the units of the box it runs over.
/// </summary>
/// <param name="Row">The row the light stands on. What is below it is drawn, and what is above it is not.</param>
/// <param name="Tail">How far below the row a line is cold: hottest on the row, and no hotter than any other this far under it.</param>
/// <param name="Lit">Whether the light is on: between a drawing not begun and one that is whole.</param>
public readonly record struct ScanMoment(float Row, float Tail, bool Lit);

/// <summary>
/// How a drawing comes up off the projector (<c>2027-01-02-scan-reveal-design.md</c>): a row of light climbs it from the foot, what
/// the row has passed is drawn, and a line just drawn is hotter than the rest and cools. Pure, so that the reveal is tested with
/// no engine; the shader and the controls only draw what this answers.
/// <para>
/// It replaced a trace that drew one stroke after another in the file's order. That said a pen and not a projector, and at the
/// third of a second a trace may take nobody saw it do so: halfway through the corridor there were four long lines and no
/// corridor. A share of a scan is that share of the picture.
/// </para>
/// </summary>
public static class ScanReveal
{
    /// <summary>
    /// How long a scan takes, in frame milliseconds. Short enough that the drawing is there before the eye has settled on
    /// how it came: at 700 the scan was the thing watched, on a glass whose words are what is to be read.
    /// </summary>
    public const int Ms = 400;

    /// <summary>
    /// How long a line takes to cool once it is drawn, and so how long a whole drawing goes on changing. With
    /// <see cref="Ms"/> it is the tail's share of the height, 400 of 1000: the heat falls evenly along the tail
    /// (<c>projection.gdshader</c>), its faint half is hardly seen, and what is seen to glow is then about a quarter of
    /// the drawing. Lengthen a scan and this with it, or the band of heat narrows to the row.
    /// </summary>
    public const int CoolMs = 160;

    /// <summary>
    /// How hot a line is on the row: wholly the palette's hot colour, with the light a hot line throws round it at full
    /// strength. At half, the colour alone was hot and the glow could not be told from a line at rest, so the
    /// heat was seen only as the row itself.
    /// </summary>
    public const int HeatPermille = 1000;

    /// <summary>
    /// The scan over what stands between <paramref name="top"/> and <paramref name="bottom"/>, <paramref name="permille"/> of the
    /// way up (clamped to 0..1000) and, once it is whole, <paramref name="sinceWholeMs"/> after that.
    /// <para>
    /// <b>The tail is a share of the height and not a time</b>, the share a scan of <see cref="Ms"/> climbs while a line cools, so a
    /// shorter scan has the same picture at the same permille and a caller need not say how long its own is. Once
    /// the drawing is whole the row goes on up past it, out of sight, until the last line is cold
    /// (<see cref="Cold"/>): a heat that stopped with the scan would leave the top of every drawing to go out at once.
    /// </para>
    /// </summary>
    public static ScanMoment At(float top, float bottom, int permille, long sinceWholeMs = 0)
    {
        permille = Math.Clamp(permille, 0, 1000);
        var height = Math.Max(0f, bottom - top);
        var tail = height * CoolMs / Ms;
        var past = permille < 1000 ? 0f : tail * Math.Clamp(sinceWholeMs, 0, CoolMs) / CoolMs;
        return new ScanMoment(bottom - (height * permille / 1000f) - past, tail, permille is > 0 and < 1000);
    }

    /// <summary>Whether every line of a drawing whole for <paramref name="sinceWholeMs"/> is cold, and nothing is left to draw again.</summary>
    public static bool Cold(long sinceWholeMs) => sinceWholeMs >= CoolMs;
}
