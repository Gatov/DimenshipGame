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
    private readonly IReadOnlyList<Color> _guides;

    public LadderIndent(IReadOnlyList<Color> guides)
    {
        _guides = guides;
        MouseFilter = MouseFilterEnum.Ignore;
        CustomMinimumSize = new Vector2(guides.Count * Ladder.IndentWidth, 0);
    }

    public override void _Draw()
    {
        for (var i = 0; i < _guides.Count; i++)
        {
            DrawRect(new Rect2(i * Ladder.IndentWidth, 0, Ladder.GuideWidth, Size.Y), _guides[i]);
        }
    }
}
