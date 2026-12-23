namespace Dimenship.Shell;

/// <summary>One drawing of a rig: its artwork, that artwork's canvas, and the point it turns about.</summary>
public sealed record RigPiece(string Id, string Artwork, (int Width, int Height) Canvas, (int X, int Y) Pivot);

/// <summary>
/// One piece as it hangs on the rig. <see cref="At"/> is its joint on the parent's own canvas, and
/// <see cref="Folded"/> where the joint goes when the part is put away, or null for one that never is.
/// </summary>
public sealed record RigPart(string Id, string Piece, string? Parent, (int X, int Y) At, (int X, int Y)? Folded);

/// <summary>
/// An actor drawn in jointed pieces, posed by code: the evidence bot and the cleaner. Its parts are in drawing order,
/// which is not parent order, because a far leg hangs from a body it is drawn behind.
/// </summary>
/// <param name="ScalePermille">Scene units in one artwork unit, in permille, so a piece may be drawn at any size.</param>
public sealed record RigArt(string Rig, int ScalePermille, IReadOnlyList<RigPiece> Pieces, IReadOnlyList<RigPart> Parts)
{
    /// <summary>The one part that hangs from nothing.</summary>
    public RigPart Root => Parts.Single(p => p.Parent is null);

    public RigPiece PieceOf(RigPart part) => Pieces.Single(p => p.Id == part.Piece);
}

/// <summary>Outcome of reading a rig's file. <see cref="Art"/> is null exactly when there are warnings.</summary>
public sealed record RigLoadResult(RigArt? Art, IReadOnlyList<string> Warnings);

/// <summary>
/// Reads a rig's placement file (<c>assets/missions/glyphs/{rig}.json</c>) on <see cref="SceneArtSerializer"/>'s
/// contract: every problem is a warning that names the part, and any problem yields no rig, because a leg hung from a
/// defaulted joint would be drawn somewhere beside its body and look like a fault of the walk.
/// </summary>
public static class RigSerializer
{
    private sealed record Dto(string? Notes, string? Rig, int? ScalePermille, List<PieceDto?>? Pieces, List<PartDto?>? Parts);

    private sealed record PieceDto(string? Id, string? Artwork, ArtSidecar.SizeDto? Canvas, ArtSidecar.PointDto? Pivot);

    private sealed record PartDto(string? Id, string? Piece, string? Parent, ArtSidecar.PointDto? At, ArtSidecar.PointDto? Folded);

    public static RigLoadResult Load(string? json)
    {
        if (ArtSidecar.Parse<Dto>(json, out var failure) is not { } dto)
        {
            return new RigLoadResult(null, new[] { failure! });
        }

        var warnings = new List<string>();
        var rig = ArtSidecar.Required(dto.Rig, "rig", warnings);
        if (dto.ScalePermille is not > 0)
        {
            warnings.Add("scalePermille must be positive");
        }

        var pieces = ReadPieces(dto.Pieces, warnings);
        var parts = ReadParts(dto.Parts, pieces, warnings);
        return warnings.Count > 0 || rig is null
            ? new RigLoadResult(null, warnings)
            : new RigLoadResult(new RigArt(rig, dto.ScalePermille!.Value, pieces, parts), warnings);
    }

    private static List<RigPiece> ReadPieces(List<PieceDto?>? dtos, List<string> warnings)
    {
        var pieces = new List<RigPiece>();
        foreach (var dto in dtos ?? new List<PieceDto?>())
        {
            var id = dto?.Id ?? "";
            if (!ArtSidecar.IdPattern.IsMatch(id) || pieces.Any(p => p.Id == id))
            {
                warnings.Add($"piece '{id}' has no id of its own");
                continue;
            }

            var artwork = ArtSidecar.Required(dto!.Artwork, $"artwork for piece '{id}'", warnings);
            var canvas = ArtSidecar.ReadCanvas(dto.Canvas, warnings);
            var pivot = ArtSidecar.Point(dto.Pivot, $"piece '{id}' pivot", warnings);
            if (artwork is null || canvas is not { } size || pivot is not { } at)
            {
                continue;
            }

            if (!On(at, size))
            {
                warnings.Add($"piece '{id}' turns about a point off its canvas");
            }

            pieces.Add(new RigPiece(id, artwork, size, at));
        }

        return pieces;
    }

    private static List<RigPart> ReadParts(List<PartDto?>? dtos, List<RigPiece> pieces, List<string> warnings)
    {
        var parts = new List<RigPart>();
        foreach (var dto in dtos ?? new List<PartDto?>())
        {
            var id = dto?.Id ?? "";
            if (!ArtSidecar.IdPattern.IsMatch(id) || parts.Any(p => p.Id == id))
            {
                warnings.Add($"part '{id}' has no id of its own");
                continue;
            }

            if (pieces.All(p => p.Id != dto!.Piece))
            {
                warnings.Add($"part '{id}' is drawn with '{dto!.Piece}', which is no piece");
                continue;
            }

            var at = dto!.Parent is null ? (0, 0) : ArtSidecar.Point(dto.At, $"part '{id}' joint", warnings);
            var folded = dto.Folded is null ? null : ArtSidecar.Point(dto.Folded, $"part '{id}' folded joint", warnings);
            if (at is { } joint)
            {
                parts.Add(new RigPart(id, dto.Piece!, dto.Parent, joint, folded));
            }
        }

        if (parts.Count(p => p.Parent is null) != 1)
        {
            warnings.Add("a rig has exactly one part with no parent");
        }

        foreach (var part in parts.Where(p => p.Parent is not null))
        {
            if (parts.FirstOrDefault(p => p.Id == part.Parent) is not { } parent)
            {
                warnings.Add($"part '{part.Id}' hangs from '{part.Parent}', which is no part");
            }
            else if (!On(part.At, pieces.Single(p => p.Id == parent.Piece).Canvas))
            {
                warnings.Add($"part '{part.Id}' hangs from a point off '{parent.Id}'");
            }
            else if (Circles(part, parts))
            {
                warnings.Add($"part '{part.Id}' hangs from itself");
            }
        }

        return parts;
    }

    private static bool Circles(RigPart part, List<RigPart> parts)
    {
        var at = part;
        for (var i = 0; i <= parts.Count; i++)
        {
            if (parts.FirstOrDefault(p => p.Id == at.Parent) is not { } parent)
            {
                return false;
            }

            at = parent;
        }

        return true;
    }

    private static bool On((int X, int Y) point, (int Width, int Height) canvas) =>
        point.X >= 0 && point.Y >= 0 && point.X <= canvas.Width && point.Y <= canvas.Height;
}

/// <summary>
/// Where a posed part's pivot stands in scene units, how far it is turned in radians, and how much of its width shows,
/// from 1 through 0 to -1 as the rig turns round.
/// </summary>
public readonly record struct PlacedPart(RigPart Part, double X, double Y, double Angle, double Mirror);

/// <summary>Stands a rig's parts where its joints, the angles and the folds put them.</summary>
public static class RigPose
{
    /// <summary>
    /// Every part in drawing order. <paramref name="angles"/> are the parts' own turns, by id, and
    /// <paramref name="folds"/> how far each is put away, 0 to 1; a part neither names hangs as it was drawn.
    /// </summary>
    public static IReadOnlyList<PlacedPart> Place(
        RigArt art, (double X, double Y) root, double rootAngle, double heading,
        IReadOnlyDictionary<string, double>? angles = null, IReadOnlyDictionary<string, double>? folds = null)
    {
        ArgumentNullException.ThrowIfNull(art);
        var placed = new Dictionary<string, PlacedPart>();
        return art.Parts.Select(Of).ToList();

        PlacedPart Of(RigPart part)
        {
            if (placed.TryGetValue(part.Id, out var done))
            {
                return done;
            }

            var own = angles is not null && angles.TryGetValue(part.Id, out var angle) ? angle : 0;
            PlacedPart at;
            if (part.Parent is null)
            {
                at = new PlacedPart(part, root.X, root.Y, rootAngle + own, heading);
            }
            else
            {
                var parentPart = art.Parts.Single(p => p.Id == part.Parent);
                var parent = Of(parentPart);
                var pivot = art.PieceOf(parentPart).Pivot;
                var fold = part.Folded is not null && folds is not null && folds.TryGetValue(part.Id, out var share) ? share : 0;
                var (toX, toY) = part.Folded ?? part.At;
                var x = (part.At.X + ((toX - part.At.X) * fold) - pivot.X) * heading * art.ScalePermille / 1000d;
                var y = (part.At.Y + ((toY - part.At.Y) * fold) - pivot.Y) * art.ScalePermille / 1000d;
                var (sin, cos) = Math.SinCos(parent.Angle);
                at = new PlacedPart(part, parent.X + (x * cos) - (y * sin), parent.Y + (x * sin) + (y * cos), parent.Angle + own, heading);
            }

            placed[part.Id] = at;
            return at;
        }
    }
}
