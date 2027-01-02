namespace Dimenship.Shell;

/// <summary>
/// How the game occupies the display. Three named modes rather than a pair of booleans
/// (fullscreen, borderless): the fourth combination — borderless windowed — is a mode nobody asks
/// for, and a player who picks it by accident gets a window they cannot move.
/// </summary>
public enum WindowMode
{
    Windowed,

    /// <summary>A full-screen window with no decorations. Alt-tabs instantly; shares the GPU.</summary>
    BorderlessFullscreen,

    /// <summary>The display handed to the game alone. Lower latency, slower to alt-tab out of.</summary>
    ExclusiveFullscreen,
}

/// <summary>
/// A window size in pixels. A record struct rather than the engine's vector type because this
/// assembly must not reference an engine, and rather than a bare pair because a settings file that
/// mixed up width and height would be a silent bug rather than a compile error.
/// </summary>
public readonly record struct ScreenSize(int Width, int Height)
{
    public override string ToString() => $"{Width}x{Height}";
}

/// <summary>
/// What the player chose about how the game is drawn.
/// <para>
/// <see cref="UiScalePermille"/> is permille like every other ratio in this repository — 1000 is
/// 100%. It matters more here than a list of effect toggles would: the console is 11 to 13px text laid
/// out against a 1920x1080 design, and on a dense laptop panel that is the first thing a player
/// needs to change.
/// </para>
/// <para>
/// <see cref="FrostedPanels"/> is meaningful only while <see cref="Backdrop"/> is on. The frost is
/// a blur *of* the backdrop image, so with no backdrop there is nothing to blur; the two are kept
/// as separate fields anyway, so that turning the backdrop off and on again restores the frost
/// choice the player actually made instead of silently resetting it.
/// </para>
/// <para>
/// <see cref="ReduceMotion"/> turns decorative motion off: what stands on the projector glass (the start screen, the campaign
/// intro, the launch) then appears whole, its glass already up and its drawings already drawn, instead of rising, tracing and
/// flickering on, and the backdrops, the mission scene's own motion and the pulse round a selected card stand still (<c>docs/superpowers/specs/2026-12-12-projection-panel-and-campaign-intro-design.md</c>,
/// Decision 9). The demo's glass does not read it, because a presenter shows that motion on
/// purpose and runs the demo on a machine they set up. It is a graphics setting rather than a gameplay one because it is about how things
/// are drawn. It does not reach the belt pips' glide, which is information rather than decoration:
/// a player who turns motion down still needs to see which lines are carrying.
/// </para>
/// </summary>
public sealed record GraphicsSettings(
    WindowMode Mode,
    ScreenSize Resolution,
    int UiScalePermille,
    bool Backdrop,
    bool FrostedPanels,
    bool ReduceMotion);

/// <summary>
/// What the player chose about volume. Levels are permille of linear amplitude, converted to
/// decibels at the point of use — storing decibels instead would make a slider's travel
/// non-linear in the file and unreadable to anyone editing it by hand.
/// <para>
/// The enabled flags are mute switches, kept separate from the levels for the reason every mixer
/// keeps them separate: muting must not destroy the level the player spent time setting.
/// </para>
/// </summary>
public sealed record SoundSettings(
    int MasterVolumePermille,
    int MusicVolumePermille,
    bool MusicEnabled,
    int EffectsVolumePermille,
    bool EffectsEnabled);

/// <summary>
/// What the player chose about how the game is played, as against how it is drawn or heard.
/// <para>
/// <see cref="AskBeforeSkip"/> is whether the status bar's SKIP asks before it jumps the clock
/// (<c>docs/superpowers/specs/2027-01-02-skip-to-the-next-event-design.md</c>, Decisions 9 and 10). It is on until the player
/// ticks DON'T ASK AGAIN: a press moves the clock by up to an hour and cannot be taken back, so the first one is explained.
/// It is a preference of this machine and no part of a save, because it is about the player's hands and not about a world,
/// and a world opened on another machine must not bring an answer nobody there gave.
/// </para>
/// </summary>
public sealed record GameplaySettings(bool AskBeforeSkip);

/// <summary>
/// Everything the settings menu can change, and the whole of what <c>user://settings.json</c>
/// holds. Process-wide and not part of a save: these are preferences about this machine, and a
/// world carried to another one must not bring a resolution with it.
/// <para>
/// The gameplay group holds one flag, and gains one only when something reads it: a field invented ahead of its
/// reader would ship a settings file whose values do nothing.
/// </para>
/// </summary>
public sealed record SettingsState(GraphicsSettings Graphics, SoundSettings Sound, GameplaySettings Gameplay)
{
    /// <summary>
    /// What a player who has never opened this menu gets. The resolution matches the design size
    /// in <c>project.godot</c>, and the volumes start below unity so that the first sound the
    /// game ever plays has somewhere to go up.
    /// </summary>
    public static readonly SettingsState Defaults = new(
        new GraphicsSettings(
            WindowMode.Windowed,
            new ScreenSize(1920, 1080),
            UiScalePermille: 1000,
            Backdrop: true,
            FrostedPanels: true,
            ReduceMotion: false),
        new SoundSettings(
            MasterVolumePermille: 800,
            MusicVolumePermille: 800,
            MusicEnabled: true,
            EffectsVolumePermille: 800,
            EffectsEnabled: true),
        new GameplaySettings(AskBeforeSkip: true));
}
