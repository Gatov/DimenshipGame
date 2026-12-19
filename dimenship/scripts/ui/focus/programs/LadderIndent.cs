using System.Collections.Generic;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The blank space to the left of a block, and the branch rules running through it. It draws
/// its own guides rather than each branch drawing a tall rect behind its body, because a tall
/// rect would have to be positioned against a layout that has not run yet.
/// </summary>
public sealed partial class LadderIndent : Control
{
    private readonly List<Guide> _guides;

    public LadderIndent(int depth, List<Guide>? guides)
    {
        _guides = guides is null ? new List<Guide>() : new List<Guide>(guides);
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(depth * Ladder.IndentWidth, 0);
    }

    public override void _Draw()
    {
        foreach (var guide in _guides)
        {
            DrawRect(new Rect2(guide.Column * Ladder.IndentWidth, 0, Ladder.GuideWidth, Size.Y), guide.Colour);
        }
    }
}
