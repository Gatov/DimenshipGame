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
    WeaponPart? Weapon = null)
{
    /// <summary>
    /// Reads a build whose ids the catalog has, and throws for one it lacks: skipped, a lost fitting would make a lighter and
    /// roomier bot. A build over its volume is still read, with a hold below nothing, since a screen shows one before it is
    /// refused.
    /// </summary>
    public static BotReading Of(ContentCatalog catalog, BotBuild build)
    {
        var frame = catalog.Item(build.Frame)?.Frame
            ?? throw new ArgumentException($"There is no frame '{build.Frame}'.", nameof(build));
        long used = 0;
        var mass = frame.Mass;
        var power = frame.Power;
        ToolPart? tool = null;
        ThrusterPart? thruster = null;

        foreach (var socket in build.Sockets)
        {
            if (socket.Fitting is not { } id)
            {
                continue;
            }

            var fitting = catalog.Fitting(id)
                ?? throw new ArgumentException($"There is no fitting '{id}'.", nameof(build));
            used += fitting.Volume;
            mass += fitting.Mass;
            power += fitting.Power;

            // A frame has at most one socket for each, which the loader holds it to.
            tool ??= fitting.Tool;
            thruster ??= fitting.Thruster;
        }

        return new BotReading(
            frame.Volume, used, frame.Volume - used, mass,
            thruster is null ? 0 : Accelerates(thruster.Force, mass),
            thruster?.TurnTicks ?? 0, tool?.CutsPerTick ?? 0, power, tool?.Purpose, thruster is not null, tool?.Weapon);
    }

    /// <summary>What a force gives a mass, in mm per tick per tick, rounded down: one sum for the reading and for the loader's cap on it.</summary>
    internal static long Accelerates(long force, long mass) => force * 1000 / mass;

    /// <summary>
    /// The first thing that keeps the bot from its work, or <see cref="BotLack.None"/>. A thruster and a hold are asked for
    /// only <paramref name="atField"/>: a timed site has no rocks for a bot to fly to and no loads for it to carry.
    /// </summary>
    public BotLack Lack(bool atField) =>
        Purpose is null ? BotLack.NoTool
        : Power < 0 ? BotLack.ShortOfPower
        : atField && Acceleration <= 0 ? BotLack.CannotFly
        : atField && Hold <= 0 ? BotLack.NoHold
        : BotLack.None;

    /// <summary>
    /// The same for a trip on <paramref name="field"/>, which knows more than that it is one. With a swarm there it steers
    /// (<see cref="Steering"/>), so a thruster that moves it at all is not enough, and it needs no hold: one with none
    /// still fights, and hauls nothing.
    /// </summary>
    public BotLack Lack(FieldRules field)
    {
        ArgumentNullException.ThrowIfNull(field);
        if (field.Swarm is null)
        {
            return Lack(atField: true);
        }

        var aboard = Lack(atField: false);
        return aboard == BotLack.None && Acceleration < Steering.LeastAcceleration ? BotLack.CannotFly : aboard;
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
