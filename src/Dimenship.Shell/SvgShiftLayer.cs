using System.Xml;
using System.Xml.Linq;

namespace Dimenship.Shell;

/// <summary>
/// A plate drawing split in two at its shift layer: <see cref="Rest"/>, what stays on the plate, and
/// <see cref="Layer"/>, what leaves it by dimensional shift once its sentence is read
/// (<see cref="PlateShift"/>), each a whole SVG on the drawing's own canvas, and
/// <see cref="Centre"/> and <see cref="Radius"/>, the circle the layer's strokes stand in, which the
/// ripple contracts onto.
/// </summary>
public sealed record SvgShiftLayer(string Rest, string Layer, (float X, float Y) Centre, float Radius)
{
    /// <summary>The <c>id</c> a drawing gives the group that shifts out.</summary>
    public const string Id = "shift";

    /// <summary>
    /// Splits <paramref name="svg"/> at its <c>g id="shift"</c>, or answers null for a drawing with
    /// none, one that is not well-formed, or one whose layer traces nothing.
    /// <para>
    /// <b>The layer is a child of the root and nothing deeper</b>, because a group inside another
    /// would carry its ancestors' transforms and strokes, and copying those out by hand is a second
    /// reading of the SVG beside <see cref="SvgStrokes"/>. A nested one is not a shift layer, and the
    /// drawing traces and shows whole, as any other does. The two halves keep the root's attributes,
    /// so they inherit the same stroke and fit the same canvas, and stacked they are the whole drawing:
    /// the plate traces the whole, shows the two halves the moment the shift begins, and lets the
    /// layer go.
    /// </para>
    /// <para>
    /// The split was chosen over two files named side by side by the beat: a drawing and its
    /// vanishing part are one picture, traced as one, and a beat naming five drawings for four
    /// sentences would pair the fourth sentence with the vessel.
    /// </para>
    /// </summary>
    public static SvgShiftLayer? Split(string? svg)
    {
        if (string.IsNullOrWhiteSpace(svg))
        {
            return null;
        }

        XDocument document;
        try
        {
            using var reader = SvgSource.Open(svg);
            document = XDocument.Load(reader);
        }
        catch (XmlException)
        {
            return null;
        }

        if (document.Root is not { } root)
        {
            return null;
        }

        var layer = root.Elements().FirstOrDefault(e => e.Name.LocalName == "g" && (string?)e.Attribute("id") == Id);
        if (layer is null)
        {
            return null;
        }

        var rest = new XElement(root);
        rest.Elements().First(e => e.Name.LocalName == "g" && (string?)e.Attribute("id") == Id).Remove();

        var alone = new XElement(root.Name, root.Attributes(), new XElement(layer));
        var restSvg = rest.ToString(SaveOptions.DisableFormatting);
        var layerSvg = alone.ToString(SaveOptions.DisableFormatting);

        if (SvgStrokes.Parse(layerSvg).Drawing is not { Strokes.Count: > 0 } drawing)
        {
            return null;
        }

        var points = drawing.Strokes.SelectMany(s => s.Points).ToList();
        var minX = points.Min(p => p.X);
        var maxX = points.Max(p => p.X);
        var minY = points.Min(p => p.Y);
        var maxY = points.Max(p => p.Y);

        // The circle round the layer's narrower extent: the intro's vessel is a ring with blades above
        // and below, and a ripple sized to the blades would cross into the drawings either side.
        var radius = Math.Min(maxX - minX, maxY - minY) / 2f;
        var centre = RingCentre(layer) ?? ((minX + maxX) / 2f, (minY + maxY) / 2f);
        return new SvgShiftLayer(restSvg, layerSvg, centre, radius);
    }

    /// <summary>
    /// The centre of the layer's largest untransformed circle, or null if it has none: a vessel drawn
    /// as a ring shifts out from the ring's centre, where the middle of its outline would sit off to
    /// the side of a prow longer than its core unit (the intro's by 14 units).
    /// </summary>
    private static (float X, float Y)? RingCentre(XElement layer)
    {
        if (layer.Attribute("transform") is not null)
        {
            return null;
        }

        var largest = layer.Elements()
            .Where(e => e.Name.LocalName == "circle" && e.Attribute("transform") is null)
            .Select(e => (X: Number(e, "cx"), Y: Number(e, "cy"), R: Number(e, "r")))
            .Where(c => c.X is not null && c.Y is not null && c.R is not null)
            .OrderByDescending(c => c.R)
            .FirstOrDefault();

        return largest.R is null ? null : (largest.X!.Value, largest.Y!.Value);
    }

    private static float? Number(XElement e, string name) =>
        float.TryParse((string?)e.Attribute(name), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value)
            ? value
            : null;
}
