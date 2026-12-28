namespace Dimenship.Core.Content;

/// <summary>
/// Why a bot cannot do its work, in the order it is told (bot equipment spec, Decision 3). Appended to, never reordered.
/// </summary>
public enum BotLack
{
    None,
    NoTool,
    ShortOfPower,

    /// <summary>No thruster, or one too weak to move the mass (<see cref="BotReading.HasThruster"/> says which).</summary>
    CannotFly,
    NoHold,

    /// <summary>
    /// The tool is broken (drone swarm spec, Decision 7). This and the two below are told only where a whole part in its place would do:
    /// a bot that would still be too heavy with a new thruster is told that, and not sent for a repair that changes nothing.
    /// </summary>
    BrokenTool,

    /// <summary>A core is broken, and what is left is too little.</summary>
    BrokenPowerCore,
    BrokenThruster,
}

/// <summary>
/// Everything a bot can do, worked out from its frame and what is fitted (bot equipment spec, Decision 3). The one place it
/// is worked out, and never stored: a figure kept on a bot would go on saying what an older catalog said.
/// <para>
/// <see cref="Hold"/> is the <see cref="Volume"/> of the frame less the space its fittings have <see cref="Used"/>, so more
/// equipment is less cargo. <see cref="Mass"/> is the frame's and the fittings' and never the load's, so a bot flies home as
/// fast as it flew out. <see cref="Acceleration"/> is the thruster's force over that mass, in millimetres per tick per tick,
/// rounded down, and 0 with no thruster. <see cref="Power"/> is the frame's baseline and what the cores supply, less what the
/// rest draws, and below 0 is short. <see cref="Purpose"/>, <see cref="CutsPerTick"/> and <see cref="Weapon"/> are the tool's.
/// </para>
/// <para>
/// A broken fitting is read for its space and its mass and does nothing else: a broken core supplies nothing, a broken thruster moves
/// nothing, a broken tool cuts nothing, and none of them draws power. A broken tool is still that tool, so the purpose stays, and so
/// does the weapon, whose range is the one its bot circles at whether or not it fires. <see cref="IsFed"/> is whether what is whole
/// supplies what the thruster draws, which it has the first call on. <see cref="Mended"/> is the same bot with every broken part whole,
/// null where none is, and is what tells a bot that wants a repair from one that never could.
/// </para>
/// </summary>
public sealed record BotReading(
    long Volume,
    long Used,
    long Hold,
    long Mass,
    long Acceleration,
    long TurnTicks,
    long CutsPerTick,
    long Power,
    PurposeId? Purpose,
    bool HasThruster,
    WeaponPart? Weapon = null,
    bool ToolIsBroken = false,
    bool IsFed = true,
    BotReading? Mended = null)
{
    /// <summary>
    /// Reads a build whose ids the catalog has, and throws for one it lacks. A build over its volume is still read, with a hold below nothing, since a screen shows one before it is
    /// refused.
    /// </summary>
    public static BotReading Of(ContentCatalog catalog, BotBuild build)
    {
        var frame = BotBuilds.FrameOf(catalog, build);
        var whole = new List<FittingDefinition>();
        long used = 0;
        var mass = frame.Mass;
        ToolPart? tool = null;
        ThrusterPart? thruster = null;
        var toolIsBroken = false;
        var thrusterIsBroken = false;

        foreach (var (_, fitting, broken) in BotBuilds.Fitted(catalog, build))
        {
            used += fitting.Volume;
            mass += fitting.Mass;
            if (!broken)
            {
                whole.Add(fitting);
            }

            // A frame has at most one socket for each, which the loader holds it to.
            tool ??= fitting.Tool;
            thruster ??= fitting.Thruster;
            toolIsBroken |= broken && fitting.Tool is not null;
            thrusterIsBroken |= broken && fitting.Thruster is not null;
        }

        return new BotReading(
            frame.Volume, used, frame.Volume - used, mass,
            thruster is null || thrusterIsBroken ? 0 : Accelerates(thruster.Force, mass),
            thruster?.TurnTicks ?? 0, toolIsBroken ? 0 : tool?.CutsPerTick ?? 0, frame.Power + whole.Sum(f => f.Power), tool?.Purpose,
            thruster is not null, tool?.Weapon, toolIsBroken, Feeds(frame.Power, whole), build.IsBroken() ? Of(catalog, build.Repaired()) : null);
    }

    /// <summary>
    /// Whether a frame and the fittings still <paramref name="whole"/> supply what the thruster among them draws, whatever else would
    /// like some; with no thruster there, that much is so. The one sum of who can fly on what is left, asked of a bot before it leaves and
    /// of one being shot at: two would have a bot launched that is down as it sets off.
    /// </summary>
    internal static bool Feeds(long framePower, IEnumerable<FittingDefinition> whole)
    {
        long supplied = framePower, drawn = 0;
        foreach (var fitting in whole)
        {
            supplied += Math.Max(0, fitting.Power);
            drawn += fitting.Thruster is null ? 0 : Math.Max(0, -fitting.Power);
        }

        return supplied >= drawn;
    }

    /// <summary>What a force gives a mass, in mm per tick per tick, rounded down: one sum for the reading and for the loader's cap on it.</summary>
    internal static long Accelerates(long force, long mass) => force * 1000 / mass;

    /// <summary>
    /// The first thing that keeps the bot from its work, or <see cref="BotLack.None"/>. A thruster and a hold are asked for
    /// only <paramref name="atField"/>: a timed site has no rocks for a bot to fly to and no loads for it to carry.
    /// </summary>
    public BotLack Lack(bool atField) =>
        Aboard is var aboard && aboard != BotLack.None ? aboard
        : ToolIsBroken ? BotLack.BrokenTool
        : Power < 0 ? BotLack.BrokenPowerCore
        : atField && CannotFly(1) is var flight && flight != BotLack.None ? flight
        : atField && Hold <= 0 ? BotLack.NoHold
        : BotLack.None;

    /// <summary>
    /// What it lacks anywhere that a repair would not give it. It is short of power only if it is so as it stands: a broken part draws
    /// nothing, and what a whole one would draw keeps no bot from work it can do.
    /// </summary>
    private BotLack Aboard => Purpose is null ? BotLack.NoTool
        : Power < 0 && (Mended ?? this).Power < 0 ? BotLack.ShortOfPower
        : BotLack.None;

    /// <summary>Why it does not move by at least so much, or nothing: too weak a thruster or none, and then a broken one.</summary>
    private BotLack CannotFly(long least) =>
        (Mended ?? this).Acceleration < least ? BotLack.CannotFly : Acceleration < least ? BotLack.BrokenThruster : BotLack.None;

    /// <summary>
    /// The same for a trip on <paramref name="field"/>, which knows more than that it is one. With a swarm there it steers
    /// (<see cref="Steering"/>), so a thruster that moves it at all is not enough, and it needs no hold: one with none
    /// still fights, and hauls nothing. Nor is a broken weapon a lack there (Decision 7): its bot leaves as long as it can fly, power for
    /// anything but the thruster is no matter to it, and what it does out there is its program's.
    /// </summary>
    public BotLack Lack(FieldRules field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (field.Swarm is null)
        {
            return Lack(atField: true);
        }

        var aboard = !ToolIsBroken || Weapon is null ? Lack(atField: false)
            : IsFed ? BotLack.None
            : Aboard == BotLack.None ? BotLack.BrokenPowerCore
            : Aboard;
        return aboard == BotLack.None ? CannotFly(Steering.LeastAcceleration) : aboard;
    }

    /// <summary>
    /// <see cref="Lack(bool)"/> with no site chosen, for a screen that shows the bot by itself: it is asked for a thruster and a hold
    /// when some site of its purpose is a field. Asked of every bot, they would have one built for a timed site alone read as
    /// broken, and never asked, a miner that can fly nowhere would read as ready.
    /// </summary>
    public BotLack LackAtItsWork(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        return Lack(atField: Purpose is { } work && catalog.Strata.Any(site => site.Purpose == work && site.Field is not null));
    }
}
