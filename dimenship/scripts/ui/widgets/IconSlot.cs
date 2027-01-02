using Dimenship.Shell;
using Dimenship.ShellModel;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// A fixed-size slot holding one flat vector icon, tinted from <see cref="ShellPalette"/>.
/// <para>
/// The size is the slot's, never the artwork's: a slot reserves its space whether or not anything
/// is in it, so a missing file leaves a gap of the right shape instead of collapsing the layout
/// around it or drawing a broken-texture placeholder. Icons carry no colour of their own — one
/// that did would be a colour literal outside the palette — so every one of them is tinted here.
/// </para>
/// </summary>
public sealed partial class IconSlot : TextureRect
{
    /// <summary>A graph node card and the inspector header.</summary>
    public const int CardSize = 40;

    /// <summary>An item row, a resource table row, an alert severity.</summary>
    public const int RowSize = 16;

    /// <summary>
    /// Where the icons live, by domain: <c>facility</c>, <c>item</c>, <c>status</c>, <c>control</c>.
    /// One place, so a renamed folder is one edit rather than a hunt through every card.
    /// </summary>
    private const string Root = "res://assets/icons";

    /// <summary>
    /// The path currently shown. Slots that track live state are told their icon on every
    /// snapshot, and reloading the same file sixty times a second — or re-pushing the same
    /// missing-file warning that often — would be the cost of not remembering.
    /// </summary>
    private string? _shown;

    public IconSlot(string domain, string name, int size, Color tint)
        : this(size, tint) => SetIcon(domain, name);

    /// <summary>
    /// An empty slot, for a site that only learns which icon it wants once a snapshot arrives.
    /// It still reserves its space, so a row does not reflow when its first icon appears.
    /// </summary>
    public IconSlot(int size, Color tint)
    {
        CustomMinimumSize = new Vector2(size, size);
        StretchMode = StretchModeEnum.KeepAspectCentered;
        ExpandMode = ExpandModeEnum.IgnoreSize;
        MouseFilter = MouseFilterEnum.Ignore;
        Modulate = tint;

        // Shrunk on both axes, or the slot is exactly as tall as whatever row it lands in and the
        // artwork scales up to fill it: the importer renders these at svg/scale=2.0, so there is
        // plenty of texture to stretch and a 16px row icon comes out 40px tall in a tall row.
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    /// <summary>
    /// Loads an icon for a site that is not a slot — a <see cref="Button"/>'s own icon, which the
    /// button draws and tints itself. Null when the file is missing, which every caller renders as
    /// no icon rather than as a broken texture.
    /// </summary>
    public static Texture2D? Load(string domain, string name) => Load($"{Root}/{domain}/{name}.svg");

    /// <summary>
    /// A slot for art that is not an icon — a fitting's standalone image — loaded from a
    /// full <c>res://</c> path on the same quiet terms as an icon: missing is an empty slot of the
    /// right size, never a fault, and it is tinted from the palette like everything else.
    /// </summary>
    public static IconSlot FromPath(string path, int size, Color tint)
    {
        var slot = new IconSlot(size, tint);
        slot.SetPath(path);
        return slot;
    }

    /// <summary>Swaps the icon shown, for a slot whose subject changes between snapshots.</summary>
    public void SetIcon(string domain, string name) => SetPath($"{Root}/{domain}/{name}.svg");

    /// <summary>
    /// Shows a stage's or an item's icon, and empties the slot for none. Whether an empty slot then shows is the
    /// caller's to say: one line hides it, and a row beside others keeps its space.
    /// </summary>
    public void SetIcon(StageIcon? icon)
    {
        if (icon is { } shown)
        {
            SetIcon(shown.Domain, shown.Name);
        }
        else
        {
            Clear();
        }
    }

    /// <summary>
    /// How much larger than its slot a glyph is rasterised. The icons import at twice their size for the same reason: the base
    /// graph zooms to twice its resting size, and a picture made at the slot's own would be stretched soft there.
    /// </summary>
    private const int GlyphOversample = 2;

    /// <summary>
    /// Shows the mission glyph called <paramref name="name"/> (<c>miner</c>, <c>craft_small</c>) flat and tinted, as an icon is:
    /// a bot or the craft on a card of the base graph, where everything is an icon. Its file is kept as source, which
    /// <see cref="SetPath"/> cannot load, so it is rasterised here. A missing glyph is an empty slot, warned once by the library.
    /// </summary>
    public void SetGlyph(string name)
    {
        var shown = $"glyph:{name}";
        if (_shown == shown)
        {
            return;
        }

        _shown = shown;
        var permille = (int)(GlyphOversample * CustomMinimumSize.X * 1000 / MissionGlyphs.Side(name));
        Texture = MissionArtLibrary.GlyphTexture(name, permille);
    }

    /// <summary>Gives the slot another size, for one whose card learns what it holds only from a snapshot. Before the art, which is made for the size.</summary>
    public void Resize(int size) => CustomMinimumSize = new Vector2(size, size);

    /// <summary>Swaps the art shown by full path, with the same remembered-path guard.</summary>
    public void SetPath(string path)
    {
        if (_shown == path)
        {
            return;
        }

        _shown = path;
        Texture = Load(path);
    }

    /// <summary>Empties the slot without collapsing it, for a row that has nothing to show.</summary>
    public void Clear()
    {
        _shown = null;
        Texture = null;
    }

    /// <summary>Retints an existing slot, for an icon whose colour tracks a live state.</summary>
    public void SetTint(Color tint) => Modulate = tint;

    // Loaded rather than preloaded, and null-checked rather than trusted: a missing icon is an
    // empty slot by specification, and ResourceLoader is the only load that says so quietly.
    private static Texture2D? Load(string path)
    {
        if (ResourceLoader.Exists(path))
        {
            return ResourceLoader.Load<Texture2D>(path);
        }

        GD.PushWarning($"Icon '{path}' is missing; its slot is drawn empty.");
        return null;
    }
}
