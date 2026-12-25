using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A recipe drawn in item icons on a card: the inputs in declaration order, an arrow, the output
/// (<c>[matter mix] → [basic metals]</c>), and during a changeover the recipe being loaded after a
/// <c>»</c> (the base graph icons spec, Decision 3). In words the same line read
/// <c>FACTORY · BASIC METALS FROM MATTER MIX</c> and was cut to an ellipsis on every card, and a
/// changeover's two recipes side by side were cut before the second began.
/// <para>
/// <c>»</c> and not the spec's <c>⇒</c>: the console's faces are IBM Plex, which certainly carries the
/// Latin-1 guillemet and may not carry the arrow, and a missing glyph draws as a box.
/// </para>
/// <para>
/// The row is rebuilt only when the recipes change, never per snapshot, so a factory working the
/// same recipe for an hour makes no nodes at all after its first refresh. The words stay in the
/// inspector's SETUP row, beside the output's icon, which is where the player learns these icons.
/// </para>
/// </summary>
public sealed partial class RecipeRow : HBoxContainer
{
    private readonly ContentCatalog _catalog;

    private SchematicId? _current;
    private SchematicId? _next;
    private bool _set;

    public RecipeRow(ContentCatalog catalog)
    {
        _catalog = catalog;
        AddThemeConstantOverride("separation", ShellPalette.SpaceSm / 2);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    /// <summary>
    /// Shows <paramref name="current"/>, and <paramref name="next"/> after it while a changeover loads
    /// it. A first setup has no current recipe, and shows the next alone rather than a dangling
    /// <c>»</c>. The caller shows a facility with neither in words instead: there is nothing to draw.
    /// </summary>
    public void Set(SchematicId? current, SchematicId? next)
    {
        if (_set && _current == current && _next == next)
        {
            return;
        }

        _set = true;
        _current = current;
        _next = next;

        foreach (var child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        if (current is { } from)
        {
            Recipe(from);
        }

        if (next is { } to)
        {
            if (current is not null)
            {
                Word("»");
            }

            Recipe(to);
        }
    }

    private void Recipe(SchematicId id)
    {
        // What a bot takes is its own order's to say, so a factory set up for a frame shows the frame alone.
        if (JobRecipe.FrameOf(id) is { } frame)
        {
            Item(frame);
            return;
        }

        if (!_catalog.Schematics.TryGet(id, out var schematic))
        {
            // A recipe the catalog lost is save drift the loader reports; its id is still better than
            // an empty row.
            Word(id.Value.ToUpperInvariant());
            return;
        }

        foreach (var input in schematic.Inputs)
        {
            Item(input.Item);
        }

        Word("→");
        Item(schematic.Output.Item);
    }

    private void Item(ItemId item) =>
        AddChild(new IconSlot("item", item.Value, IconSlot.RowSize, ShellPalette.TextDim));

    private void Word(string text)
    {
        var label = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
        label.AddThemeColorOverride("font_color", ShellPalette.TextDim);
        label.AddThemeFontSizeOverride("font_size", ShellPalette.FontMicro);
        AddChild(label);
    }
}
