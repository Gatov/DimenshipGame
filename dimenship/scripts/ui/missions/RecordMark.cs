using Godot;

namespace Dimenship.Ui;

/// <summary>
/// The recording's viewfinder: four lit corner brackets around its rect, and over its top left
/// corner a lamp at <see cref="LampPermille"/> of full strength beside the word REC and the recording's time. Drawn in the
/// projection colour, because it is the bot's own sight and not a fault.
/// <para>
/// The word and the heavier stroke came from the demo's first review as a publisher would see it:
/// two thin brackets beside the bot were the whole of the moment the trip was sent for, and read
/// as part of the corridor's drawing. A card's frame is too small for a word
/// (<see cref="WordedSidePx"/>), so there it keeps the brackets and the lamp alone.
/// </para>
/// </summary>
public sealed partial class RecordMark : Control
{
    /// <summary>The least the frame may measure across on screen, in pixels, for the frame to carry its word.</summary>
    public const float WordedSidePx = 80f;

    private const float LineWidth = 3f;
    private const string Word = "REC";

    /// <summary>How bright the lamp is, 0 to 1000, read off the trip's moment.</summary>
    public int LampPermille { get; set; } = 1000;

    /// <summary>Whether the frame says REC beside its lamp: false where the scene is drawn too small to read it.</summary>
    public bool Worded { get; set; } = true;

    /// <summary>
    /// The recording's clock, said after the word. In the header alone the half hour went by unseen: whoever watches the
    /// frame watches this.
    /// </summary>
    public string Timecode { get; set; } = "";

    public override void _Draw()
    {
        var arm = Mathf.Min(Size.X, Size.Y) / 4f;
        var w = Size.X;
        var h = Size.Y;
        var colour = ShellPalette.Projection;

        DrawPolyline(new[] { new Vector2(0, arm), Vector2.Zero, new Vector2(arm, 0) }, colour, LineWidth, antialiased: true);
        DrawPolyline(new[] { new Vector2(w - arm, 0), new Vector2(w, 0), new Vector2(w, arm) }, colour, LineWidth, antialiased: true);
        DrawPolyline(new[] { new Vector2(w, h - arm), new Vector2(w, h), new Vector2(w - arm, h) }, colour, LineWidth, antialiased: true);
        DrawPolyline(new[] { new Vector2(arm, h), new Vector2(0, h), new Vector2(0, h - arm) }, colour, LineWidth, antialiased: true);

        var lamp = new Color(colour, colour.A * LampPermille / 1000f);

        if (!Worded)
        {
            DrawCircle(new Vector2(arm * 0.9f, arm * 0.9f), Mathf.Max(2f, arm / 4f), lamp);
            return;
        }

        // The lamp and the word sit on the frame's top edge, outside it, so they never cover
        // whoever the frame holds.
        var font = GetThemeDefaultFont();
        var size = ShellPalette.FontBody;
        var radius = size / 3f;
        var baseline = -ShellPalette.SpaceSm;
        DrawCircle(new Vector2(radius, baseline - radius), radius, lamp);
        DrawString(font, new Vector2((radius * 2f) + ShellPalette.SpaceSm, baseline), Timecode.Length == 0 ? Word : $"{Word}  {Timecode}", HorizontalAlignment.Left, -1, size, colour);
    }
}
