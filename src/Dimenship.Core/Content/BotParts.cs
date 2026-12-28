using Dimenship.Core.Simulation;

namespace Dimenship.Core.Content;

/// <summary>
/// What a socket takes (bot equipment spec, Decision 1). There is no cargo kind: a bot's hold is the space its fittings leave
/// (<see cref="BotReading.Hold"/>), so a pod bought to carry more would be a second answer to the same question. Appended to,
/// never reordered.
/// </summary>
public enum SocketKind
{
    Tool,
    Thruster,
    Power,

    /// <summary>On the frames already, though no fitting of the kind ships.</summary>
    Sensor,

    /// <summary>On the frames already, though no fitting of the kind ships.</summary>
    Defense,
}

/// <summary>
/// One place on a frame for one fitting. It is known by its <see cref="Name"/> and never by its position, because a frame's
/// sockets will be put in a new order one day and a saved position would then move every fitting without a word.
/// </summary>
public sealed record SocketDefinition(string Name, SocketKind Kind);

/// <summary>
/// What a bot item is before anything is fitted (bot equipment spec, Decision 1): how much space and mass it has, what it
/// gives in power by itself, what it takes to build, and its sockets in the order content lists them.
/// <para>
/// It hangs on the item (<see cref="ItemDefinition.Frame"/>) and has no id or label of its own, because a frame <i>is</i> the
/// bot item: stock in a hangar and on a line is counted by item, and the roster is held to that count. It says nothing of
/// what the bot is for, which its tool alone does (<see cref="ToolPart.Purpose"/>).
/// </para>
/// <para>
/// <see cref="Volume"/> and <see cref="Mass"/> are milli-kilograms, volume being counted in the load it would hold;
/// <see cref="Power"/> is in thousandths of what a screen shows. <see cref="Letter"/> begins the name of a bot built on it.
/// </para>
/// </summary>
public sealed record FrameDefinition(
    char Letter,
    long Volume,
    long Mass,
    long Power,
    IReadOnlyList<ItemAmount> Cost,
    EnergyAmount Energy,
    IReadOnlyList<SocketDefinition> Sockets);

/// <summary>
/// Something that goes in one kind of socket (bot equipment spec, Decision 1). It is no item: nothing makes one to stock and
/// no storage holds one, so its <see cref="Cost"/> and <see cref="Energy"/> are what fitting it adds to the job that
/// builds or refits a bot.
/// <para>
/// <see cref="Power"/> is signed: a core supplies and anything else draws. <see cref="Tool"/> is set exactly on a tool and
/// <see cref="Thruster"/> exactly on a thruster, so that a reader never meets a thruster with no force or a core that cuts.
/// </para>
/// </summary>
public sealed record FittingDefinition(
    FittingId Id,
    string Label,
    SocketKind Kind,
    long Volume,
    long Mass,
    long Power,
    IReadOnlyList<ItemAmount> Cost,
    EnergyAmount Energy,
    ToolPart? Tool,
    ThrusterPart? Thruster);

/// <summary>
/// What a tool adds: the work it is for, how much of a target it cuts in a tick, in milli-units, which is 0 for a tool that
/// cuts nothing, and what it is as a weapon, or null for a tool that is none.
/// </summary>
public sealed record ToolPart(PurposeId Purpose, long CutsPerTick, WeaponPart? Weapon = null);

/// <summary>
/// What a weapon is (drone swarm spec, Decisions 8 and 9), a bot's tool or what a drone is built with.
/// <see cref="BestRange"/> is the distance its flier circles a target at, in millimetres.
/// <para>
/// It has no damage, no far range and no speed of its own to turn yet, and nothing fires it: the range is here ahead of them
/// because <see cref="Steering.Circle"/> has to be given one, and the weapon alone sets it (Decision 11).
/// </para>
/// </summary>
public sealed record WeaponPart(long BestRange);

/// <summary>What a thruster adds: its force in kg·mm per tick², and the ticks of a flight it spends turning, whatever the mass.</summary>
public sealed record ThrusterPart(long Force, long TurnTicks);

/// <summary>
/// The work a tool does (bot equipment spec, Decision 1), and so what a bot is for: the kinds of target its programs may name,
/// the letter that follows the frame's in a new bot's name, and the <b>basic set</b> of each frame it can be built on, at most
/// one a frame.
/// <para>
/// Content and not an enum, so gas or combat is a catalog edit. A purpose is asked of the tool and never of the frame, since
/// either frame may carry any tool.
/// </para>
/// </summary>
public sealed record PurposeDefinition(
    PurposeId Id,
    string Label,
    char Letter,
    IReadOnlyList<TargetKindId> Targets,
    IReadOnlyList<BotBuild> BasicSets)
{
    /// <summary>What a bot on <paramref name="frame"/> is fitted with for this purpose, or null where the purpose has no set for it.</summary>
    public BotBuild? BasicSet(ItemId frame) => BasicSets.FirstOrDefault(set => set.Frame == frame);
}

/// <summary>
/// The largest numbers the loader takes for a part. <see cref="BotReading"/> adds a bot's volumes, masses and powers and
/// multiplies a force by a thousand, all in <see cref="long"/>, and past these a sum could wrap into a bot that flies.
/// </summary>
public static class BotPartLimits
{
    /// <summary>A volume or a mass, in milli-kilograms: 1,000 tonnes.</summary>
    public const long MostKilograms = 1_000_000_000;

    /// <summary>A power figure, drawn or supplied.</summary>
    public const long MostPower = 1_000_000_000;

    /// <summary>A thruster's force.</summary>
    public const long MostForce = 1_000_000_000_000;
}
