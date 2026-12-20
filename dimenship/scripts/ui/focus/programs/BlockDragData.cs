using Dimenship.Core.Programs;
using Dimenship.ShellModel.Programs;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// What is being dragged on a facility's program: either a step being moved, or a fresh block being pulled
/// off the palette.
/// <para>
/// A <see cref="RefCounted"/> because Godot's drag payload is a <c>Variant</c>, and a Variant
/// carries a <see cref="GodotObject"/> but not a plain C# object. Ref-counted rather than a bare
/// object so an abandoned drag frees itself.
/// </para>
/// </summary>
public sealed partial class BlockDragData : RefCounted
{
    /// <summary>The block being dragged off a facility's palette.</summary>
    public ProgramBlock? Block { get; set; }

    /// <summary>The step of a facility's program being moved (<see cref="ProgramPath"/>).</summary>
    public string? Path { get; set; }

    /// <summary>
    /// What a drag carries, or null for anything that is not a block, which is how a drag from outside the editor is
    /// refused rather than crashed on.
    /// </summary>
    public static BlockDragData? From(Variant data) =>
        data.VariantType == Variant.Type.Object ? data.AsGodotObject() as BlockDragData : null;
}
