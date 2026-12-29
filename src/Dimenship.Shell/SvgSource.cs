using System.Xml;
using System.Xml.Linq;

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
/// would withhold a picture that is perfectly showable. It and <see cref="SvgStrokes.Parse"/> read
/// through the one reader <see cref="Open"/> builds, so the two cannot drift apart on what a source
/// may reach.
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
            using var reader = Open(svg);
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

    /// <summary>The source's root element, or null with what is wrong with its XML.</summary>
    internal static XElement? Root(string svg, out string problem)
    {
        try
        {
            using var reader = Open(svg);
            problem = "";
            return XDocument.Load(reader).Root;
        }
        catch (XmlException e)
        {
            problem = e.Message;
            return null;
        }
    }

    /// <summary>
    /// The reader every SVG in the shell is read through: DTDs prohibited and no resolver, so a
    /// source, which as line art needs no entity, can declare none and reach no file or address.
    /// Written once, because a second copy of these settings is one that a later edit leaves open.
    /// </summary>
    private static XmlReader Open(string svg) =>
        XmlReader.Create(
            new StringReader(svg),
            new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
}
