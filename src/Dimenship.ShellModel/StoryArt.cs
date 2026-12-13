namespace Dimenship.ShellModel;

/// <summary>
/// Where the story's line art is, for content that names a drawing rather than a file. A campaign
/// intro paragraph names its drawing as <c>intro_1</c> (<see cref="Dimenship.Core.Content.IntroParagraph.Art"/>),
/// and this answers the path, relative to <c>res://assets/</c>, that the shell's art library loads
/// and that a demo beat names directly.
/// <para>
/// The story's drawings live with the demo's, in <c>assets/demo/</c>, because the demo drew them
/// first and still shows them on its intro plate. One rule for both is what keeps the Introduction
/// and the demo drawing the same picture for the same sentence: a second folder, or a convention
/// written out in the shell, would be one more copy of the art to drift. The content tree names no
/// folder, because a path in content is one the loader cannot check and the kernel cannot resolve.
/// </para>
/// </summary>
public static class StoryArt
{
    /// <summary>The path, relative to <c>res://assets/</c>, of the drawing named <paramref name="art"/>.</summary>
    public static string PathOf(string art) => $"demo/{art}.svg";
}
