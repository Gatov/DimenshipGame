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

    /// <summary>For armour or for camouflage, so a bot has one or the other (<see cref="PartKind"/> tells them apart).</summary>
    Defense,
}

/// <summary>
/// What a fitting is to the bot that carries it: the kind of its socket, but for the defense socket, which takes two things
/// (camouflage spec, Decision 2). Whoever means armour asks this. By the socket alone a disguised bot would show an armour
/// figure, and a fighter's program would send it out as a plated one.
/// </summary>
public enum PartKind
{
    Tool,
    Thruster,
    Power,
    Sensor,
    Armour,
    Camouflage,
}

/// <summary>
/// One place on a frame for one fitting. It is known by its <see cref="Name"/> and never by its position, because a frame's
/// sockets will be put in a new order one day and a saved position would then move every fitting without a word.
/// </summary>
public sealed record SocketDefinition(string Name, SocketKind Kind);

/// <summary>
/// How large a frame is, which says what may be fitted on it (frame sizes spec, Decision 1). A class of its own and not read off
/// <see cref="FrameDefinition.Volume"/>, because a retune of a frame's space would then move parts on and off it without a word.
/// Nothing saves one: a build is its frame and its fittings, and the catalog says the rest.
/// </summary>
public enum FrameSize
{
    Small,
    Large,
}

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
/// <para>
/// <see cref="Size"/> is which fittings it takes, and its space how many of them: a part that is small enough to go in may still be
/// one that a frame of this size does not carry.
/// </para>
/// </summary>
public sealed record FrameDefinition(
    char Letter,
    FrameSize Size,
    long Volume,
    long Mass,
    long Power,
    IReadOnlyList<ItemAmount> Cost,
    EnergyAmount Energy,
    IReadOnlyList<SocketDefinition> Sockets)
{
    /// <summary>
    /// Whether it takes a fitting made for frames of <paramref name="size"/>, null being any. Asked here alone, so the build rule, the
    /// loader and a screen that moves a build to another frame cannot answer apart.
    /// </summary>
    public bool Takes(FrameSize? size) => size is null || size == Size;
}

/// <summary>
/// Something that goes in one kind of socket (bot equipment spec, Decision 1). It is no item: nothing makes one to stock and
/// no storage holds one, so its <see cref="Cost"/> and <see cref="Energy"/> are what fitting it adds to the job that
/// builds or refits a bot.
/// <para>
/// <see cref="Power"/> is signed: a core supplies and anything else draws. <see cref="Tool"/> is set exactly on a tool and
/// <see cref="Thruster"/> exactly on a thruster, so that a reader never meets a thruster with no force or a core that cuts.
/// </para>
/// <para>
/// <see cref="Strength"/> is the damage it takes before it breaks (drone swarm spec, Decision 4), and null where content gives
/// none, which it need not while no bot that carries it can be shot at. It is no 0: a fitting that broke at a touch would be
/// a number somebody forgot, and would look like one somebody chose.
/// </para>
/// <para>
/// <see cref="Unlock"/> is the story flag it waits for (Decision 20), and never set on a tool, which is closed with the work it is for
/// (<see cref="StoryLock"/>).
/// </para>
/// <para>
/// <see cref="IsCamouflage"/> is a defense fitting that hides its bot and stops nothing (camouflage spec, Decision 1). What it
/// looks like is the site's to name (<see cref="StratumDefinition.Disguise"/>) and not its own, or every new look would be a refit.
/// </para>
/// <para>
/// <see cref="Size"/> is the one size of frame it goes on (frame sizes spec, Decision 2), and null for a fitting that goes on any. It is
/// the size and never a frame's id, so a third frame is held to the rules the day it is declared.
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
    ThrusterPart? Thruster,
    long? Strength = null,
    string? Unlock = null,
    bool IsCamouflage = false,
    FrameSize? Size = null)
{
    /// <summary>What it is to its bot, which its socket's kind does not say of the defense one.</summary>
    public PartKind Part => Kind switch
    {
        SocketKind.Tool => PartKind.Tool,
        SocketKind.Thruster => PartKind.Thruster,
        SocketKind.Power => PartKind.Power,
        SocketKind.Sensor => PartKind.Sensor,
        SocketKind.Defense => IsCamouflage ? PartKind.Camouflage : PartKind.Armour,
        _ => throw new ArgumentOutOfRangeException(nameof(Kind), Kind, "A socket kind whose fittings are no part."),
    };
}

/// <summary>
/// Something camouflage can pass for (<c>catalog/patterns.json</c>; camouflage spec, Decision 3). Content of its own and not a
/// word on the fitting, so that a site which needs another look needs no other part.
/// </summary>
public sealed record PatternDefinition(PatternId Id, string Label);

/// <summary>
/// What a tool adds: the work it is for, how much of a target it cuts in a tick, in milli-units, which is 0 for a tool that
/// cuts nothing, and what it is as a weapon, or null for a tool that is none.
/// </summary>
public sealed record ToolPart(PurposeId Purpose, long CutsPerTick, WeaponPart? Weapon = null);

/// <summary>
/// What a thruster adds: its force in kg·mm per tick², and the ticks of a flight it spends turning, whatever the mass.
/// <paramref name="Hovers"/> is one that holds a bot up where things weigh something (<see cref="StratumDefinition.HasGravity"/>). It is the
/// part's to say and not read off its size: the two agree today, and a small thruster for the void would pass for an engine by it.
/// </summary>
public sealed record ThrusterPart(long Force, long TurnTicks, bool Hovers = false);

/// <summary>
/// The work a tool does (bot equipment spec, Decision 1), and so what a bot is for: the kinds of target its programs may name,
/// the letter that follows the frame's in a new bot's name, and the <b>basic set</b> of each frame it can be built on, at most
/// one a frame.
/// <para>
/// Content and not an enum, so gas or combat is a catalog edit. A purpose is asked of the tool and never of the frame, since
/// two frames may carry the same tool, and one frame carries tools of several purposes.
/// </para>
/// <para>
/// <see cref="Unlock"/> is the story flag this work waits for, with every tool and program for it, or null for one open from the start
/// (drone swarm spec, Decision 20). It is authored and not read off the sites that want the work: an investigation's site may wait while its
/// bots are built.
/// </para>
/// </summary>
public sealed record PurposeDefinition(
    PurposeId Id,
    string Label,
    char Letter,
    IReadOnlyList<TargetKindId> Targets,
    IReadOnlyList<BotBuild> BasicSets,
    string? Unlock = null)
{
    /// <summary>
    /// The tactics its programs may set, in the order the editor offers them: none for work that is no fight. An init property, since
    /// most work has none and would say so at every place that makes a purpose.
    /// </summary>
    public IReadOnlyList<TacticId> Tactics { get; init; } = Array.Empty<TacticId>();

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

    /// <summary>
    /// A fitting's or a drone's strength, and a shot's damage. A bot's strengths are added up, and a shot's damage is multiplied by
    /// two shares in permille.
    /// </summary>
    public const long MostStrength = 1_000_000_000;

    /// <summary>
    /// How fast a gun turns, in millionths of a radian a tick: more than a whole turn, past which there is nothing left to follow.
    /// It is multiplied by the square of a range (<see cref="Trips.Gunnery.Hit"/>).
    /// </summary>
    public const long MostTurnSpeed = 10_000_000;
}
