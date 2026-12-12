using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Dimenship.Shell;

/// <summary>
/// One open polyline of a drawing, in the artwork's own units. A closed shape repeats its first
/// point last, so a tracer walks every stroke the same way and never has to ask whether to close it.
/// </summary>
/// <param name="Points">At least two points.</param>
/// <param name="Width">
/// The stroke's width after every transform on the way to it: the authored width times the square
/// root of the transform's absolute determinant, so a group scaled by two draws twice as thick.
/// </param>
public sealed record SvgStroke(IReadOnlyList<(float X, float Y)> Points, float Width);

/// <summary>A line-art SVG read as strokes, in document order.</summary>
/// <param name="Canvas">The <c>viewBox</c> size; the artwork's units run from 0 to this.</param>
public sealed record SvgDrawing((int Width, int Height) Canvas, IReadOnlyList<SvgStroke> Strokes);

/// <summary>Outcome of reading one SVG. <see cref="Drawing"/> is null exactly when there are warnings.</summary>
public sealed record SvgDrawingResult(SvgDrawing? Drawing, IReadOnlyList<string> Warnings);

/// <summary>
/// Reads one of the game's hand-written line-art SVGs into polylines, so the shell can draw it on
/// like a laser trace (publisher demo plan 6) and then show the finished picture from the same file.
/// Engine-free on purpose: a tracer is only as trustworthy as its reading, and this part can be
/// tested without booting Godot.
/// <para>
/// The <b>traceable subset</b> is elements <c>svg</c>, <c>g</c>, <c>path</c>, <c>line</c>,
/// <c>polyline</c>, <c>polygon</c>, <c>rect</c> (with <c>rx</c>/<c>ry</c>), <c>circle</c> and
/// <c>ellipse</c>; path commands <c>M L H V C S Q T A Z</c>, absolute and relative; and the
/// attributes <c>viewBox</c>, <c>transform</c> (<c>translate</c>, <c>rotate</c>, <c>scale</c>,
/// <c>matrix</c>), <c>stroke</c>, <c>stroke-width</c> and <c>stroke-dasharray</c>, the last three
/// inherited, and <c>display="none"</c>. SVG's default stroke is none, so a shape with no
/// <c>stroke</c> on it or any ancestor is not traced (the finished picture draws nothing for it
/// either), and <c>stroke="none"</c> skips one. A <c>fill</c> other than <c>none</c> is refused.
/// Also refused, because each changes the finished raster and not the trace, or moves its
/// dashes, are <c>style</c>, <c>stroke-dashoffset</c>, <c>pathLength</c>, <c>opacity</c>,
/// <c>stroke-opacity</c>, <c>visibility</c>, <c>clip-path</c>, <c>mask</c>, <c>marker-start</c>,
/// <c>marker-mid</c>, <c>marker-end</c> and <c>filter</c>. Attributes that change nothing a stroke
/// shows (caps, joins, width, height, id) are ignored.
/// </para>
/// <para>
/// Anything else that would change the trace is <b>refused by name</b> rather than skipped: a
/// shape dropped in silence traces a drawing the artist did not draw, and nobody watching a
/// trace can tell a missing shape from an intended gap. A refusal is a warning and the whole
/// drawing is withheld, never a partial one, so the caller can fall back to the finished picture,
/// which is always complete. Warnings are collected, not thrown on the first, so an author sees
/// every problem in one run.
/// </para>
/// <para>
/// Curves and arcs are flattened to straight segments (see <see cref="FlattenStep"/>), and a dashed
/// stroke becomes one <see cref="SvgStroke"/> per dash, so the tracer meets nothing but short
/// straight lines.
/// </para>
/// </summary>
public static class SvgStrokes
{
    /// <summary>
    /// The length a flattened segment aims at, in artwork units. A curve becomes
    /// <c>max(2, min(64, ceil(length / FlattenStep)))</c> segments: coarse enough that the trace
    /// stays cheap, capped so one long path cannot cost a frame, and never fewer than two so a curve
    /// is never a single straight chord.
    /// </summary>
    public const float FlattenStep = 4f;

    /// <summary>The fewest segments a circle or an ellipse gets, so a small one still reads as round.</summary>
    private const int MinRoundSegments = 16;

    private const int MaxSegments = 64;

    public static SvgDrawingResult Parse(string? svg)
    {
        if (string.IsNullOrWhiteSpace(svg))
        {
            return Refused("the SVG is empty");
        }

        XDocument document;
        try
        {
            // DTDs are prohibited: this reads files the game ships, and an entity declaration in
            // one is never line art.
            var settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null };
            using var reader = XmlReader.Create(new StringReader(svg), settings);
            document = XDocument.Load(reader);
        }
        catch (XmlException e)
        {
            return Refused($"the SVG is not valid XML: {e.Message}");
        }

        var root = document.Root;
        if (root is null || root.Name.LocalName != "svg")
        {
            return Refused("the root element is not 'svg'");
        }

        var warnings = new List<string>();
        var canvas = ReadViewBox(root, warnings);
        var strokes = new List<SvgStroke>();
        var walker = new Walker(strokes, warnings);
        walker.Walk(root, State.Initial, isRoot: true);

        return warnings.Count > 0 || canvas is null
            ? new SvgDrawingResult(null, warnings)
            : new SvgDrawingResult(new SvgDrawing(canvas.Value, strokes), warnings);
    }

    private static SvgDrawingResult Refused(string warning) => new(null, new[] { warning });

    /// <summary>
    /// The canvas comes from <c>viewBox</c> alone: <c>width</c> and <c>height</c> are the size a
    /// file asks to be shown at, and the shell scales the artwork to its own panel anyway. Only
    /// <c>0 0 W H</c> with positive integers is accepted, the same canvas rule the placement files
    /// keep, so a placed point and a traced one are in one coordinate space.
    /// </summary>
    private static (int Width, int Height)? ReadViewBox(XElement root, List<string> warnings)
    {
        var text = root.Attribute("viewBox")?.Value;
        if (text is null)
        {
            warnings.Add("'svg' has no viewBox");
            return null;
        }

        var scanner = new Scanner(text);
        if (!scanner.TryNumbers(out var numbers) || numbers.Count != 4
            || numbers.Any(n => n != Math.Floor(n) || Math.Abs(n) > int.MaxValue)
            || numbers[0] != 0 || numbers[1] != 0 || numbers[2] <= 0 || numbers[3] <= 0)
        {
            warnings.Add($"'svg' viewBox \"{text}\" is not '0 0 W H' with positive integers");
            return null;
        }

        return ((int)numbers[2], (int)numbers[3]);
    }

    /// <summary>A 2x3 affine matrix as SVG writes it: x' = ax + cy + e, y' = bx + dy + f.</summary>
    private readonly record struct Matrix(double A, double B, double C, double D, double E, double F)
    {
        public static readonly Matrix Identity = new(1, 0, 0, 1, 0, 0);

        /// <summary>This matrix applied after <paramref name="inner"/>: a child's own transform sits inside its parent's.</summary>
        public Matrix Times(Matrix inner) => new(
            A * inner.A + C * inner.B,
            B * inner.A + D * inner.B,
            A * inner.C + C * inner.D,
            B * inner.C + D * inner.D,
            A * inner.E + C * inner.F + E,
            B * inner.E + D * inner.F + F);

        public (double X, double Y) Apply(double x, double y) => (A * x + C * y + E, B * x + D * y + F);

        public double Scale => Math.Sqrt(Math.Abs(A * D - B * C));
    }

    /// <summary>What a child inherits from its parent: where it is, and how its strokes are drawn.</summary>
    private sealed record State(Matrix Matrix, double Width, double[]? Dashes, bool NoStroke)
    {
        /// <summary>SVG's own default: a shape with no <c>stroke</c> on it or any ancestor draws none.</summary>
        public static readonly State Initial = new(Matrix.Identity, 1, null, true);
    }

    private sealed class Walker(List<SvgStroke> strokes, List<string> warnings)
    {
        public void Walk(XElement element, State parent, bool isRoot = false)
        {
            var name = element.Name.LocalName;

            if (!isRoot && !Subset.Contains(name))
            {
                warnings.Add($"element '{name}' is outside the traceable subset");
                return;
            }

            if (!isRoot && name == "svg")
            {
                warnings.Add("a nested 'svg' is outside the traceable subset");
                return;
            }

            // Each of these changes what the finished picture shows or where its dashes fall, and
            // none is read, so tracing past one would draw a different picture from the finished one.
            foreach (var refused in ChangesTheStroke)
            {
                if (element.Attribute(refused) is not null)
                {
                    warnings.Add($"'{name}' carries a {refused} attribute, which is outside the traceable subset");
                    return;
                }
            }

            // A fill is no stroke, but the finished picture would show it and the trace would not,
            // so a fill that is not none is a drawing the tracer cannot draw faithfully.
            if (element.Attribute("fill") is { } fill && fill.Value.Trim() != "none")
            {
                warnings.Add($"'{name}' carries a fill of \"{fill.Value}\", and only fill=\"none\" is inside the traceable subset");
                return;
            }

            if (element.Attribute("display")?.Value.Trim() == "none")
            {
                return;
            }

            var state = ReadState(element, name, parent);
            if (state is null)
            {
                return;
            }

            switch (name)
            {
                case "svg":
                case "g":
                    foreach (var child in element.Elements())
                    {
                        Walk(child, state);
                    }

                    break;
                case "path":
                    Path(element, state);
                    break;
                case "line":
                    Line(element, state);
                    break;
                case "polyline":
                case "polygon":
                    Poly(element, state, closed: name == "polygon");
                    break;
                case "rect":
                    Rect(element, state);
                    break;
                case "circle":
                case "ellipse":
                    Round(element, state, name);
                    break;
            }
        }

        /// <summary>
        /// The first three move or rescale the dashes; the rest change the finished raster (a fainter,
        /// hidden, clipped, masked, filtered or marked picture) and not the trace, so tracing past
        /// one would draw one picture and the crossfade would pop in another.
        /// </summary>
        private static readonly string[] ChangesTheStroke =
        [
            "style", "stroke-dashoffset", "pathLength",
            "opacity", "stroke-opacity", "visibility", "clip-path", "mask",
            "marker-start", "marker-mid", "marker-end", "filter",
        ];

        private static readonly HashSet<string> Subset =
            ["svg", "g", "path", "line", "polyline", "polygon", "rect", "circle", "ellipse"];

        private State? ReadState(XElement element, string name, State parent)
        {
            var matrix = parent.Matrix;
            var width = parent.Width;
            var dashes = parent.Dashes;
            var noStroke = parent.NoStroke;
            var ok = true;

            if (element.Attribute("transform") is { } transform)
            {
                if (ParseTransform(transform.Value, out var own, out var problem))
                {
                    matrix = parent.Matrix.Times(own);
                }
                else
                {
                    warnings.Add($"'{name}' transform \"{transform.Value}\": {problem}");
                    ok = false;
                }
            }

            if (element.Attribute("stroke") is { } stroke)
            {
                noStroke = stroke.Value.Trim() == "none";
            }

            if (element.Attribute("stroke-width") is { } sw)
            {
                if (TryNumber(sw.Value, out var w) && w >= 0)
                {
                    width = w;
                }
                else
                {
                    warnings.Add($"'{name}' stroke-width \"{sw.Value}\" is not a non-negative number");
                    ok = false;
                }
            }

            if (element.Attribute("stroke-dasharray") is { } da)
            {
                if (TryDashes(da.Value, out var parsed))
                {
                    dashes = parsed;
                }
                else
                {
                    warnings.Add($"'{name}' stroke-dasharray \"{da.Value}\" is not a list of non-negative numbers");
                    ok = false;
                }
            }

            return ok ? new State(matrix, width, dashes, noStroke) : null;
        }

        private void Line(XElement e, State s)
        {
            if (Num(e, "x1", 0) is not { } x1 || Num(e, "y1", 0) is not { } y1
                || Num(e, "x2", 0) is not { } x2 || Num(e, "y2", 0) is not { } y2)
            {
                return;
            }

            Emit(new List<(double, double)> { (x1, y1), (x2, y2) }, s);
        }

        private void Poly(XElement e, State s, bool closed)
        {
            var text = e.Attribute("points")?.Value ?? "";
            var scanner = new Scanner(text);
            if (!scanner.TryNumbers(out var numbers) || numbers.Count % 2 != 0)
            {
                warnings.Add($"'{e.Name.LocalName}' points \"{text}\" is not a list of x,y pairs");
                return;
            }

            var points = new List<(double, double)>();
            for (var i = 0; i < numbers.Count; i += 2)
            {
                points.Add((numbers[i], numbers[i + 1]));
            }

            if (closed && points.Count > 0)
            {
                points.Add(points[0]);
            }

            Emit(points, s);
        }

        private void Rect(XElement e, State s)
        {
            if (Num(e, "x", 0) is not { } x || Num(e, "y", 0) is not { } y
                || Num(e, "width", 0) is not { } w || Num(e, "height", 0) is not { } h
                || OptionalNum(e, "rx") is not { } rxOpt || OptionalNum(e, "ry") is not { } ryOpt)
            {
                return;
            }

            if (w <= 0 || h <= 0)
            {
                return;
            }

            // SVG: a missing radius takes the other's value; both are capped at half the side.
            var rx = rxOpt.Value ?? ryOpt.Value ?? 0;
            var ry = ryOpt.Value ?? rxOpt.Value ?? 0;
            rx = Math.Min(Math.Max(rx, 0), w / 2);
            ry = Math.Min(Math.Max(ry, 0), h / 2);

            if (rx <= 0 || ry <= 0)
            {
                Emit(new List<(double, double)> { (x, y), (x + w, y), (x + w, y + h), (x, y + h), (x, y) }, s);
                return;
            }

            var scale = s.Matrix.Scale;
            var points = new List<(double, double)> { (x + rx, y) };
            points.Add((x + w - rx, y));
            Arc(points, x + w - rx, y, rx, ry, 0, false, true, x + w, y + ry, scale);
            points.Add((x + w, y + h - ry));
            Arc(points, x + w, y + h - ry, rx, ry, 0, false, true, x + w - rx, y + h, scale);
            points.Add((x + rx, y + h));
            Arc(points, x + rx, y + h, rx, ry, 0, false, true, x, y + h - ry, scale);
            points.Add((x, y + ry));
            Arc(points, x, y + ry, rx, ry, 0, false, true, x + rx, y, scale);
            Emit(points, s);
        }

        private void Round(XElement e, State s, string name)
        {
            if (Num(e, "cx", 0) is not { } cx || Num(e, "cy", 0) is not { } cy)
            {
                return;
            }

            double rx;
            double ry;
            if (name == "circle")
            {
                if (Num(e, "r", 0) is not { } r)
                {
                    return;
                }

                rx = ry = r;
            }
            else
            {
                if (OptionalNum(e, "rx") is not { } rxOpt || OptionalNum(e, "ry") is not { } ryOpt)
                {
                    return;
                }

                rx = rxOpt.Value ?? ryOpt.Value ?? 0;
                ry = ryOpt.Value ?? rxOpt.Value ?? 0;
            }

            if (rx <= 0 || ry <= 0)
            {
                return;
            }

            var circumference = Math.PI * (rx + ry) * s.Matrix.Scale;
            var segments = Math.Max(MinRoundSegments, SegmentsFor(circumference));
            var points = new List<(double, double)>();
            for (var i = 0; i < segments; i++)
            {
                var t = 2 * Math.PI * i / segments;
                points.Add((cx + rx * Math.Cos(t), cy + ry * Math.Sin(t)));
            }

            points.Add(points[0]);
            Emit(points, s);
        }

        // ---- path ---------------------------------------------------------------------------

        private void Path(XElement e, State s)
        {
            var d = e.Attribute("d")?.Value;
            if (d is null)
            {
                return;
            }

            var subpaths = new List<List<(double, double)>>();
            try
            {
                ReadPath(d, s.Matrix.Scale, subpaths);
            }
            catch (PathException ex)
            {
                warnings.Add($"'path' d: {ex.Message}");
                return;
            }

            foreach (var subpath in subpaths)
            {
                Emit(subpath, s);
            }
        }

        private sealed class PathException(string message) : Exception(message);

        private static void ReadPath(string d, double scale, List<List<(double, double)>> subpaths)
        {
            var scanner = new Scanner(d);
            List<(double, double)>? current = null;
            double x = 0, y = 0, startX = 0, startY = 0;
            double ctrlX = 0, ctrlY = 0;
            var previous = ' ';
            var command = ' ';

            void Finish()
            {
                if (current is { Count: >= 2 })
                {
                    subpaths.Add(current);
                }

                current = null;
            }

            void LineTo(double nx, double ny)
            {
                current ??= [(x, y)];
                current.Add((nx, ny));
                x = nx;
                y = ny;
            }

            double Read(string what)
            {
                if (!scanner.TryNumber(out var n))
                {
                    throw new PathException($"'{command}' expected {what} at position {scanner.Position}");
                }

                return n;
            }

            while (true)
            {
                scanner.SkipSeparators();
                if (scanner.AtEnd)
                {
                    break;
                }

                var c = scanner.Peek;
                if (char.IsLetter(c))
                {
                    if ("MmLlHhVvCcSsQqTtAaZz".IndexOf(c) < 0)
                    {
                        throw new PathException($"command '{c}' is outside the traceable subset");
                    }

                    command = c;
                    scanner.Advance();
                    if (subpaths.Count == 0 && current is null && char.ToUpperInvariant(command) != 'M')
                    {
                        throw new PathException($"the path starts with '{command}', not a move");
                    }
                }
                else if (command == ' ' || char.ToUpperInvariant(command) == 'Z')
                {
                    throw new PathException($"a number where a command was expected at position {scanner.Position}");
                }

                var relative = char.IsLower(command);
                var ox = relative ? x : 0;
                var oy = relative ? y : 0;
                var thisCommand = char.ToUpperInvariant(command);

                switch (thisCommand)
                {
                    case 'M':
                    {
                        var nx = Read("x") + ox;
                        var ny = Read("y") + oy;
                        Finish();
                        x = startX = nx;
                        y = startY = ny;
                        current = [(x, y)];
                        // Further pairs after a move are lines, per the SVG grammar.
                        command = relative ? 'l' : 'L';
                        break;
                    }

                    case 'L':
                    {
                        var nx = Read("x") + ox;
                        var ny = Read("y") + oy;
                        LineTo(nx, ny);
                        break;
                    }

                    case 'H':
                        LineTo(Read("x") + ox, y);
                        break;
                    case 'V':
                        LineTo(x, Read("y") + oy);
                        break;
                    case 'C':
                    {
                        var x1 = Read("x1") + ox;
                        var y1 = Read("y1") + oy;
                        var x2 = Read("x2") + ox;
                        var y2 = Read("y2") + oy;
                        var nx = Read("x") + ox;
                        var ny = Read("y") + oy;
                        Cubic(ref current, x, y, x1, y1, x2, y2, nx, ny, scale);
                        ctrlX = x2;
                        ctrlY = y2;
                        x = nx;
                        y = ny;
                        break;
                    }

                    case 'S':
                    {
                        var smooth = previous is 'C' or 'S';
                        var x1 = smooth ? 2 * x - ctrlX : x;
                        var y1 = smooth ? 2 * y - ctrlY : y;
                        var x2 = Read("x2") + ox;
                        var y2 = Read("y2") + oy;
                        var nx = Read("x") + ox;
                        var ny = Read("y") + oy;
                        Cubic(ref current, x, y, x1, y1, x2, y2, nx, ny, scale);
                        ctrlX = x2;
                        ctrlY = y2;
                        x = nx;
                        y = ny;
                        break;
                    }

                    case 'Q':
                    {
                        var x1 = Read("x1") + ox;
                        var y1 = Read("y1") + oy;
                        var nx = Read("x") + ox;
                        var ny = Read("y") + oy;
                        Quadratic(ref current, x, y, x1, y1, nx, ny, scale);
                        ctrlX = x1;
                        ctrlY = y1;
                        x = nx;
                        y = ny;
                        break;
                    }

                    case 'T':
                    {
                        var smooth = previous is 'Q' or 'T';
                        var x1 = smooth ? 2 * x - ctrlX : x;
                        var y1 = smooth ? 2 * y - ctrlY : y;
                        var nx = Read("x") + ox;
                        var ny = Read("y") + oy;
                        Quadratic(ref current, x, y, x1, y1, nx, ny, scale);
                        ctrlX = x1;
                        ctrlY = y1;
                        x = nx;
                        y = ny;
                        break;
                    }

                    case 'A':
                    {
                        var rx = Read("rx");
                        var ry = Read("ry");
                        var rotation = Read("rotation");
                        if (!scanner.TryFlag(out var large) || !scanner.TryFlag(out var sweep))
                        {
                            throw new PathException($"'{command}' expected an arc flag of 0 or 1 at position {scanner.Position}");
                        }

                        var nx = Read("x") + ox;
                        var ny = Read("y") + oy;
                        current ??= [(x, y)];
                        Arc(current, x, y, rx, ry, rotation, large, sweep, nx, ny, scale);
                        x = nx;
                        y = ny;
                        break;
                    }

                    case 'Z':
                        if (current is not null)
                        {
                            if (current[^1] != (startX, startY))
                            {
                                current.Add((startX, startY));
                            }

                            Finish();
                        }

                        x = startX;
                        y = startY;
                        break;
                }

                previous = thisCommand;
            }

            Finish();
        }

        private static void Cubic(
            ref List<(double, double)>? current, double x0, double y0, double x1, double y1,
            double x2, double y2, double x3, double y3, double scale)
        {
            current ??= [(x0, y0)];
            var polygon = Dist(x0, y0, x1, y1) + Dist(x1, y1, x2, y2) + Dist(x2, y2, x3, y3);
            var n = SegmentsFor(polygon * scale);
            for (var i = 1; i <= n; i++)
            {
                var t = (double)i / n;
                var u = 1 - t;
                current.Add((
                    u * u * u * x0 + 3 * u * u * t * x1 + 3 * u * t * t * x2 + t * t * t * x3,
                    u * u * u * y0 + 3 * u * u * t * y1 + 3 * u * t * t * y2 + t * t * t * y3));
            }

            current[^1] = (x3, y3);
        }

        private static void Quadratic(
            ref List<(double, double)>? current, double x0, double y0, double x1, double y1,
            double x2, double y2, double scale)
        {
            current ??= [(x0, y0)];
            var polygon = Dist(x0, y0, x1, y1) + Dist(x1, y1, x2, y2);
            var n = SegmentsFor(polygon * scale);
            for (var i = 1; i <= n; i++)
            {
                var t = (double)i / n;
                var u = 1 - t;
                current.Add((u * u * x0 + 2 * u * t * x1 + t * t * x2, u * u * y0 + 2 * u * t * y1 + t * t * y2));
            }

            current[^1] = (x2, y2);
        }

        /// <summary>
        /// Appends an arc's points (not its start) by the SVG implementation notes' endpoint-to-centre
        /// conversion. Radii too small to span the endpoints are scaled up until they just do, as the
        /// spec says, and a zero radius or a repeated endpoint degrades to a line or nothing.
        /// </summary>
        private static void Arc(
            List<(double, double)> points, double x0, double y0, double rx, double ry, double rotationDegrees,
            bool large, bool sweep, double x1, double y1, double scale)
        {
            rx = Math.Abs(rx);
            ry = Math.Abs(ry);

            if (x0 == x1 && y0 == y1)
            {
                return;
            }

            if (rx == 0 || ry == 0)
            {
                points.Add((x1, y1));
                return;
            }

            var phi = rotationDegrees * Math.PI / 180;
            var cos = Math.Cos(phi);
            var sin = Math.Sin(phi);
            var dx = (x0 - x1) / 2;
            var dy = (y0 - y1) / 2;
            var x1p = cos * dx + sin * dy;
            var y1p = -sin * dx + cos * dy;

            var lambda = x1p * x1p / (rx * rx) + y1p * y1p / (ry * ry);
            if (lambda > 1)
            {
                var k = Math.Sqrt(lambda);
                rx *= k;
                ry *= k;
            }

            var rx2 = rx * rx;
            var ry2 = ry * ry;
            var numerator = rx2 * ry2 - rx2 * y1p * y1p - ry2 * x1p * x1p;
            var denominator = rx2 * y1p * y1p + ry2 * x1p * x1p;
            var coefficient = Math.Sqrt(Math.Max(0, numerator / denominator)) * (large == sweep ? -1 : 1);
            var cxp = coefficient * rx * y1p / ry;
            var cyp = -coefficient * ry * x1p / rx;
            var cx = cos * cxp - sin * cyp + (x0 + x1) / 2;
            var cy = sin * cxp + cos * cyp + (y0 + y1) / 2;

            var theta1 = Math.Atan2((y1p - cyp) / ry, (x1p - cxp) / rx);
            var theta2 = Math.Atan2((-y1p - cyp) / ry, (-x1p - cxp) / rx);
            var delta = theta2 - theta1;
            if (!sweep && delta > 0)
            {
                delta -= 2 * Math.PI;
            }
            else if (sweep && delta < 0)
            {
                delta += 2 * Math.PI;
            }

            var length = Math.Abs(delta) * (rx + ry) / 2 * scale;
            var n = SegmentsFor(length);
            for (var i = 1; i <= n; i++)
            {
                var t = theta1 + delta * i / n;
                var ex = rx * Math.Cos(t);
                var ey = ry * Math.Sin(t);
                points.Add((cos * ex - sin * ey + cx, sin * ex + cos * ey + cy));
            }

            points[^1] = (x1, y1);
        }

        private static double Dist(double x0, double y0, double x1, double y1) =>
            Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));

        // ---- emitting ------------------------------------------------------------------------

        /// <summary>Transforms a shape's points, applies its dashes, and records the strokes it makes.</summary>
        private void Emit(List<(double X, double Y)> userPoints, State s)
        {
            var scale = s.Matrix.Scale;
            var width = s.Width * scale;
            if (s.NoStroke || width <= 0 || userPoints.Count < 2)
            {
                return;
            }

            var points = userPoints.Select(p => s.Matrix.Apply(p.X, p.Y)).ToList();

            if (s.Dashes is null)
            {
                strokes.Add(new SvgStroke(points.Select(Narrow).ToArray(), (float)width));
                return;
            }

            // Dashes are measured along what is drawn, so they are scaled with the drawing.
            var dashes = s.Dashes.Select(v => v * scale).ToArray();
            foreach (var dash in Dash(points, dashes))
            {
                strokes.Add(new SvgStroke(dash.Select(Narrow).ToArray(), (float)width));
            }
        }

        private static (float, float) Narrow((double X, double Y) p) => ((float)p.X, (float)p.Y);

        /// <summary>
        /// Cuts a polyline into its dashes. The pattern starts at the first point, an odd-length
        /// array has been doubled already, and a dash with no length (a dash that begins exactly at
        /// the end, or an authored zero) is dropped: a stroke of one point is nothing to trace.
        /// </summary>
        private static IEnumerable<List<(double X, double Y)>> Dash(List<(double X, double Y)> points, double[] dashes)
        {
            var index = 0;
            var on = true;
            var remaining = dashes[0];
            List<(double X, double Y)>? current = [points[0]];

            for (var i = 1; i < points.Count; i++)
            {
                var a = points[i - 1];
                var b = points[i];
                var length = Dist(a.X, a.Y, b.X, b.Y);
                var position = 0.0;

                while (true)
                {
                    var left = length - position;
                    if (remaining > left)
                    {
                        remaining -= left;
                        if (on && current is not null && current[^1] != b)
                        {
                            current.Add(b);
                        }

                        break;
                    }

                    position += remaining;
                    var t = length == 0 ? 0 : position / length;
                    var at = (a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
                    if (on)
                    {
                        current!.Add(at);
                        if (HasLength(current))
                        {
                            yield return current;
                        }

                        current = null;
                    }
                    else
                    {
                        current = [at];
                    }

                    on = !on;
                    index = (index + 1) % dashes.Length;
                    remaining = dashes[index];
                }
            }

            if (on && current is not null && HasLength(current))
            {
                yield return current;
            }
        }

        private static bool HasLength(List<(double X, double Y)> points)
        {
            for (var i = 1; i < points.Count; i++)
            {
                if (points[i] != points[0])
                {
                    return true;
                }
            }

            return false;
        }

        // ---- attributes ----------------------------------------------------------------------

        /// <summary>A number attribute, or <paramref name="fallback"/> when absent; null (with a warning) when malformed.</summary>
        private double? Num(XElement e, string attribute, double fallback)
        {
            if (e.Attribute(attribute) is not { } a)
            {
                return fallback;
            }

            if (TryNumber(a.Value, out var n))
            {
                return n;
            }

            warnings.Add($"'{e.Name.LocalName}' {attribute} \"{a.Value}\" is not a number");
            return null;
        }

        /// <summary>
        /// A number attribute that may be absent. The outer null is "malformed" (already warned); the
        /// inner null is "not given", which a rounded rect and an ellipse each read as the other
        /// radius.
        /// </summary>
        private (double? Value, bool Present)? OptionalNum(XElement e, string attribute) =>
            e.Attribute(attribute) is null
                ? (null, false)
                : Num(e, attribute, 0) is { } n ? (n, true) : null;
    }

    private static int SegmentsFor(double length) =>
        Math.Max(2, Math.Min(MaxSegments, (int)Math.Ceiling(length / FlattenStep)));

    private static bool TryNumber(string text, out double value)
    {
        var scanner = new Scanner(text);
        scanner.SkipSeparators();
        if (scanner.TryNumber(out value))
        {
            scanner.SkipSeparators();
            return scanner.AtEnd;
        }

        return false;
    }

    /// <summary>A dash array: non-negative lengths, an odd count repeated once, <c>none</c> or all zeros meaning solid.</summary>
    private static bool TryDashes(string text, out double[]? dashes)
    {
        dashes = null;
        if (text.Trim() == "none")
        {
            return true;
        }

        var scanner = new Scanner(text);
        if (!scanner.TryNumbers(out var numbers) || numbers.Count == 0 || numbers.Any(n => n < 0))
        {
            return false;
        }

        if (numbers.Sum() > 0)
        {
            var list = numbers.ToList();
            if (list.Count % 2 == 1)
            {
                list.AddRange(numbers);
            }

            dashes = list.ToArray();
        }

        return true;
    }

    /// <summary>
    /// Reads a <c>transform</c> list. The functions compose left to right, so the last one named is
    /// applied to the point first, which is what SVG means by it.
    /// </summary>
    private static bool ParseTransform(string text, out Matrix matrix, out string problem)
    {
        matrix = Matrix.Identity;
        problem = "";
        var position = 0;

        while (true)
        {
            while (position < text.Length && (char.IsWhiteSpace(text[position]) || text[position] == ','))
            {
                position++;
            }

            if (position >= text.Length)
            {
                return true;
            }

            var nameStart = position;
            while (position < text.Length && char.IsLetter(text[position]))
            {
                position++;
            }

            var name = text[nameStart..position];
            while (position < text.Length && char.IsWhiteSpace(text[position]))
            {
                position++;
            }

            var close = text.IndexOf(')', position);
            if (name.Length == 0 || position >= text.Length || text[position] != '(' || close < 0)
            {
                problem = "not a list of functions";
                return false;
            }

            if (!new Scanner(text[(position + 1)..close]).TryNumbers(out var a))
            {
                problem = $"{name} has an argument that is not a number";
                return false;
            }

            position = close + 1;

            Matrix? own = (name, a.Count) switch
            {
                ("translate", 1) => new Matrix(1, 0, 0, 1, a[0], 0),
                ("translate", 2) => new Matrix(1, 0, 0, 1, a[0], a[1]),
                ("scale", 1) => new Matrix(a[0], 0, 0, a[0], 0, 0),
                ("scale", 2) => new Matrix(a[0], 0, 0, a[1], 0, 0),
                ("rotate", 1) => Rotation(a[0]),
                ("rotate", 3) => new Matrix(1, 0, 0, 1, a[1], a[2]).Times(Rotation(a[0])).Times(new Matrix(1, 0, 0, 1, -a[1], -a[2])),
                ("matrix", 6) => new Matrix(a[0], a[1], a[2], a[3], a[4], a[5]),
                _ => null,
            };

            if (own is null)
            {
                problem = name is "translate" or "scale" or "rotate" or "matrix"
                    ? $"{name} takes a different number of arguments than {a.Count}"
                    : $"'{name}' is outside the traceable subset (translate, rotate, scale, matrix)";
                return false;
            }

            matrix = matrix.Times(own.Value);
        }
    }

    private static Matrix Rotation(double degrees)
    {
        var r = degrees * Math.PI / 180;
        var cos = Math.Cos(r);
        var sin = Math.Sin(r);
        return new Matrix(cos, sin, -sin, cos, 0, 0);
    }

    /// <summary>
    /// A cursor over SVG's number syntax, which allows <c>1.5.5</c> and <c>1-2</c> and arc flags run
    /// together (<c>011</c>), so splitting on whitespace would read a valid path as nonsense.
    /// </summary>
    private sealed class Scanner(string text)
    {
        private int _position;

        public int Position => _position;

        public bool AtEnd => _position >= text.Length;

        public char Peek => text[_position];

        public void Advance() => _position++;

        public void SkipSeparators()
        {
            while (_position < text.Length && (char.IsWhiteSpace(text[_position]) || text[_position] == ','))
            {
                _position++;
            }
        }

        public bool TryNumber(out double value)
        {
            SkipSeparators();
            value = 0;
            var start = _position;
            var i = _position;

            if (i < text.Length && text[i] is '+' or '-')
            {
                i++;
            }

            var digits = 0;
            while (i < text.Length && char.IsAsciiDigit(text[i]))
            {
                i++;
                digits++;
            }

            if (i < text.Length && text[i] == '.')
            {
                i++;
                while (i < text.Length && char.IsAsciiDigit(text[i]))
                {
                    i++;
                    digits++;
                }
            }

            if (digits == 0)
            {
                return false;
            }

            if (i < text.Length && text[i] is 'e' or 'E')
            {
                var j = i + 1;
                if (j < text.Length && text[j] is '+' or '-')
                {
                    j++;
                }

                if (j < text.Length && char.IsAsciiDigit(text[j]))
                {
                    while (j < text.Length && char.IsAsciiDigit(text[j]))
                    {
                        j++;
                    }

                    i = j;
                }
            }

            if (!double.TryParse(text.AsSpan(start, i - start), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                || double.IsNaN(value) || double.IsInfinity(value))
            {
                return false;
            }

            _position = i;
            return true;
        }

        /// <summary>Reads every remaining number; false if anything else is left over.</summary>
        public bool TryNumbers(out List<double> numbers)
        {
            numbers = [];
            while (true)
            {
                SkipSeparators();
                if (AtEnd)
                {
                    return true;
                }

                if (!TryNumber(out var n))
                {
                    return false;
                }

                numbers.Add(n);
            }
        }

        /// <summary>An arc flag is one character, <c>0</c> or <c>1</c>, with no separator needed after it.</summary>
        public bool TryFlag(out bool flag)
        {
            SkipSeparators();
            flag = false;
            if (AtEnd || text[_position] is not ('0' or '1'))
            {
                return false;
            }

            flag = text[_position] == '1';
            _position++;
            return true;
        }
    }
}
