namespace Dimenship.Core.Content;

/// <summary>
/// Why a bot cannot do its work (bot equipment spec, Decision 3). Appended to, never reordered, and so not in the order the lacks are
/// told in, which <see cref="BotReading"/> alone decides: a broken tool is told before a bot that cannot fly.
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

    /// <summary>Nothing to hide it, at a site where it has to pass for something (camouflage spec, Decision 4).</summary>
    NoCamouflage,

    /// <summary>The same with camouflage fitted and broken, which a repair mends.</summary>
    BrokenCamouflage,

    /// <summary>No thruster that hovers, at a site with gravity (frame sizes spec, Decision 8). One that is there and broken is <see cref="BrokenThruster"/>.</summary>
    NoHoverEngine,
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
/// supplies what the thruster draws, which it has the first call on. <see cref="RepairedPower"/> and <see cref="RepairedAcceleration"/> are
/// what the two would be with every broken part whole, and tell a bot that wants a repair from one that never could.
/// <see cref="Armour"/> is what its whole plates take between them before anything under them is hurt. <see cref="HasCamouflage"/> is
/// whether whole camouflage is fitted, and <see cref="CamouflageIsBroken"/> whether broken camouflage is. <see cref="Hovers"/> is whether its
/// thruster is one that holds it up under gravity, whole or broken, as <see cref="HasThruster"/> is of any.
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
    WeaponPart? Weapon,
    bool ToolIsBroken,
    bool IsFed,
    long RepairedPower,
    long RepairedAcceleration,
    long Armour,
    bool HasCamouflage,
    bool CamouflageIsBroken,
    bool Hovers)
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
        var repairedPower = frame.Power;
        ToolPart? tool = null;
        ThrusterPart? thruster = null;
        var toolIsBroken = false;
        var thrusterIsBroken = false;
        var camouflageIsBroken = false;

        foreach (var (_, fitting, broken) in BotBuilds.Fitted(catalog, build))
        {
            used += fitting.Volume;
            mass += fitting.Mass;
            repairedPower += fitting.Power;
            if (!broken)
            {
                whole.Add(fitting);
            }

            // A frame has at most one socket for each, which the loader holds it to.
            tool ??= fitting.Tool;
            thruster ??= fitting.Thruster;
            toolIsBroken |= broken && fitting.Tool is not null;
            thrusterIsBroken |= broken && fitting.Thruster is not null;
            camouflageIsBroken |= broken && fitting.IsCamouflage;
        }

        var repairedAcceleration = thruster is null ? 0 : Accelerates(thruster.Force, mass);
        return new BotReading(
            frame.Volume, used, frame.Volume - used, mass, thrusterIsBroken ? 0 : repairedAcceleration,
            thruster?.TurnTicks ?? 0, toolIsBroken ? 0 : tool?.CutsPerTick ?? 0, frame.Power + whole.Sum(f => f.Power), tool?.Purpose,
            thruster is not null, tool?.Weapon, toolIsBroken, Feeds(frame.Power, whole), repairedPower, repairedAcceleration,
            whole.Where(f => f.Part == PartKind.Armour).Sum(f => f.Strength ?? 0),
            whole.Any(f => f.IsCamouflage), camouflageIsBroken, thruster is { Hovers: true });
    }

    /// <summary>
    /// What a build is for: its tool's purpose, or null with no tool. By itself, for a caller that asks nothing else, since a snapshot asks it
    /// of every bot on every tick.
    /// </summary>
    public static PurposeId? PurposeOf(ContentCatalog catalog, BotBuild build)
    {
        PurposeId? purpose = null;
        foreach (var (_, fitting, _) in BotBuilds.Fitted(catalog, build))
        {
            purpose ??= fitting.Tool?.Purpose;
        }

        return purpose;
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
    /// only <paramref name="atField"/>: a timed site has no rocks for a bot to fly to and no loads for it to carry. One with gravity asks for an
    /// engine all the same, which is the site's to say (<see cref="Lack(StratumDefinition)"/>).
    /// </summary>
    public BotLack Lack(bool atField) =>
        Lack(needsTool: true, isShort: Power < 0, leastAcceleration: atField ? 1 : 0, needsHold: atField);

    /// <summary>
    /// The same for a trip on <paramref name="field"/>, which knows more than that it is one. With a swarm there it steers
    /// (<see cref="Trips.Steering"/>), so a thruster that moves it at all is not enough, and it needs no hold: one with none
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

        var weaponIsBroken = ToolIsBroken && Weapon is not null;
        return Lack(needsTool: !weaponIsBroken, isShort: weaponIsBroken ? !IsFed : Power < 0, FieldRules.LeastAcceleration, needsHold: false);
    }

    /// <summary>
    /// The same for a trip to <paramref name="site"/>, whichever way it authors its work. What the site itself asks for is told last, the
    /// engine and then the disguise: a bot that could not film if it were hidden wants its camera first.
    /// </summary>
    public BotLack Lack(StratumDefinition site)
    {
        ArgumentNullException.ThrowIfNull(site);
        if (site.Field is { } field)
        {
            return Lack(field);
        }

        var lack = Lack(needsTool: true, isShort: Power < 0, leastAcceleration: site.HasGravity && Hovers ? 1 : 0, needsHold: false);
        return lack != BotLack.None ? lack
            : site.HasGravity && !Hovers ? BotLack.NoHoverEngine
            : site.Disguise is null || HasCamouflage ? BotLack.None
            : CamouflageIsBroken ? BotLack.BrokenCamouflage
            : BotLack.NoCamouflage;
    }

    /// <summary>
    /// The one order the lacks are told in, whatever the trip asks for. A part is called broken only where a whole one would do. Nor is a bot short
    /// of power for what a broken part would draw were it whole: <paramref name="isShort"/> is of the bot as it stands.
    /// </summary>
    private BotLack Lack(bool needsTool, bool isShort, long leastAcceleration, bool needsHold) =>
        Purpose is null ? BotLack.NoTool
        : isShort && RepairedPower < 0 ? BotLack.ShortOfPower
        : needsTool && ToolIsBroken ? BotLack.BrokenTool
        : isShort ? BotLack.BrokenPowerCore
        : RepairedAcceleration < leastAcceleration ? BotLack.CannotFly
        : Acceleration < leastAcceleration ? BotLack.BrokenThruster
        : needsHold && Hold <= 0 ? BotLack.NoHold
        : BotLack.None;

    /// <summary>
    /// What it lacks with no site chosen, for a screen that shows the bot by itself: each site of its purpose is asked as a launch there
    /// would ask it (<see cref="Lack(StratumDefinition)"/>), and one that would send it out is enough. Asked for a thruster and a hold whatever its
    /// work, a bot built for a timed site alone would read as broken and a fighter with no hold as kept at home, and never asked, a miner that
    /// can fly nowhere would read as ready.
    /// </summary>
    public BotLack LackAtItsWork(ContentCatalog catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        var sites = catalog.Strata.Where(site => site.Purpose == Purpose && Purpose is not null).ToList();
        return sites.Count == 0 ? Lack(atField: false)
            : sites.Any(site => Lack(site) == BotLack.None) ? BotLack.None
            : Lack(sites[0]);
    }
}
