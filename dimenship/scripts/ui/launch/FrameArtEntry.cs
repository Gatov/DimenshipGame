using System.Collections.Generic;
using Dimenship.Shell;

namespace Dimenship.Ui;

/// <summary>
/// One drawing with its placement sidecar, as loaded: both when they are good, or the warnings saying why not.
/// <see cref="Art"/> and <see cref="Svg"/> are null exactly when there are warnings.
/// </summary>
public sealed record FrameArtEntry(FrameArt? Art, string? Svg, IReadOnlyList<string> Warnings);
