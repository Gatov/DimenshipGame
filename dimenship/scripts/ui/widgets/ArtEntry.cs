using System.Collections.Generic;
using System.Linq;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Where things stand on one drawing, as its library read it: a frame's sockets, the craft's bays or a scene's places when the sidecar and the
/// drawing beside it are good, or the warnings saying why not. <see cref="Art"/> is null exactly when there are warnings, which
/// <see cref="Of"/> sees to. The drawing itself is read by the library that rasterises it.
/// </summary>
public sealed record ArtEntry<T>(T? Art, IReadOnlyList<string> Warnings)
    where T : class
{
    /// <summary>
    /// What a library found in <paramref name="file"/>. Any warning withholds the art, since half a placement would put things in the
    /// wrong place in silence. Each is named by the file for whoever shows it, and pushed under what the library calls itself in the log.
    /// </summary>
    public static ArtEntry<T> Of(T? art, IReadOnlyList<string> warnings, string library, string file)
    {
        var named = warnings.Select(warning => $"{file}: {warning}").ToList();
        foreach (var warning in named)
        {
            GD.PushWarning($"{library}: {warning}");
        }

        return new ArtEntry<T>(named.Count == 0 ? art : null, named);
    }
}
