using System.Xml;

namespace Dimenship.Shell;

/// <summary>
/// Whether an SVG source is well-formed XML, which is the one thing the engine's rasteriser cannot
/// be trusted to check for itself: Godot 4.7.1's <c>Image.LoadSvgFromString</c> crashes the whole
/// process on malformed text (an unterminated comment, a truncated file) instead of returning an
/// error. A broken drawing would then take the meeting's build down rather than cost one picture,
/// so every source is asked here first and only a well-formed one is handed on.
/// <para>
/// This is deliberately not <see cref="SvgStrokes"/>' question. A drawing outside the traceable
/// subset (it has <c>&lt;text&gt;</c>, say) is well-formed and rasterises fine, and refusing it here
/// would withhold a picture that is perfectly showable. The reader is set up the way
/// <see cref="SvgStrokes.Parse"/> sets its own: DTDs prohibited and no resolver, so a source can
/// declare no entity and reach no file or address, and one that tries is not well-formed here.
/// </para>
/// </summary>
public static class SvgSource
{
    /// <summary>
    /// True only when the whole of <paramref name="svg"/> reads without an <see cref="XmlException"/>
    /// and has a root element. Null, empty and whitespace are not well-formed.
    /// </summary>
    public static bool IsWellFormed(string? svg)
    {
        if (string.IsNullOrWhiteSpace(svg))
        {
            return false;
        }

        try
        {
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(new StringReader(svg), settings);
            var sawRoot = false;
            while (reader.Read())
            {
                sawRoot |= reader.NodeType == XmlNodeType.Element;
            }

            return sawRoot;
        }
        catch (XmlException)
        {
            return false;
        }
    }
}
