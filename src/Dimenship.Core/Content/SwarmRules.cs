using Dimenship.Core.State;

namespace Dimenship.Core.Content;

/// <summary>
/// What a drone of a swarm is (drone swarm spec, Decision 9): plain numbers of its site and no build of the catalog's frames
/// and fittings. A drone nobody can build, store or refit would otherwise stand in the bot tier, where every rule about
/// hangars and orders would have to learn to leave it out.
/// <para>
/// <see cref="Acceleration"/> is in millimetres per tick per tick, as a bot's is. It has no turning: a flier that is steered
/// spends no ticks on one. <see cref="Strength"/> is the damage it takes before it is down, all of it one number where a bot has
/// a fitting to break at a time, and <see cref="Scrap"/> what it then leaves where it fell, in milli-units, which may be nothing.
/// </para>
/// </summary>
public sealed record DroneDefinition(long Acceleration, WeaponPart Weapon, long Strength, long Scrap);

/// <summary>
/// What a site says about the swarm its fields hold (drone swarm spec, Decisions 1, 9 and 10): the rules the drones are grown
/// by and never the drones, so each trip meets another swarm of the same make, as it finds another field of rocks.
/// <para>
/// Distances are in millimetres. The ship the swarm guards lies <see cref="Distance"/> straight out from the craft's first
/// dock, and does nothing. <see cref="Fewest"/> to <see cref="Most"/> drones are grown <see cref="Near"/> to <see cref="Far"/>
/// from it, on any side, and circle it that far out. <see cref="Ring"/> is how far from the ship a drone sees everybody. Outside it
/// a drone sees only a bot that could shoot at its swarm (fighter programs spec, Decision 2), so a bot gets away by getting out of the ring and out of
/// its own gun's reach, and not by speed alone. The craft lies outside it always.
/// </para>
/// <para>
/// <see cref="Kind"/> is the kind of target the fliers of the two crews are to each other's programs: a drone to a bot, and a
/// bot to a drone. <see cref="Program"/> is the one program every drone runs, by its id in
/// <see cref="ContentCatalog.SwarmPrograms"/>. <see cref="SprintTicks"/> is the one number that gives every flier of the
/// field its top speed, a bot's too (<see cref="Trips.Steering.TopSpeed"/>).
/// </para>
/// <para>
/// <see cref="ScrapKind"/> is the kind of target a fallen drone's scrap is, and <see cref="LoadsPerTick"/> how much of it a bot
/// takes aboard in a tick, in milli-units. The site says it and no tool does, since any bot loads scrap (Decision 14).
/// </para>
/// </summary>
public sealed record SwarmRules(
    TargetKindId Kind,
    ProgramId Program,
    long Distance,
    long Ring,
    int Fewest,
    int Most,
    long Near,
    long Far,
    long SprintTicks,
    TargetKindId ScrapKind,
    long LoadsPerTick,
    DroneDefinition Drone)
{
    /// <summary>What a program asks an enemy's strength by: the word of the kind in <c>targets.json</c>.</summary>
    internal const string StrengthProperty = "strength";

    /// <summary>What a program asks whom an enemy aims at by (fighter programs spec, Decision 8).</summary>
    public const string AimsProperty = "aims";

    /// <summary>The enemy aims at the flier that asks.</summary>
    public const string AimsAtThis = "this";

    /// <summary>At another of its crew.</summary>
    public const string AimsAtFriend = "friend";

    public const string AimsAtNobody = "nobody";

    /// <summary>
    /// What <see cref="AimsProperty"/> answers, in the order the editor offers it. The words are the engine's and the kind only declares them, so
    /// the loader holds a kind that has it to exactly these: one it knew and the engine did not would match nothing, in silence.
    /// </summary>
    public static readonly IReadOnlyList<string> AimsValues = new[] { AimsAtThis, AimsAtFriend, AimsAtNobody };

    /// <summary>
    /// The most drones a swarm may have. Each weighs every bot, and each bot every drone, on every tick of a trip worked out
    /// whole at its launch, and the run keeps where each of them was at every tick.
    /// </summary>
    public const int MostDrones = 32;

    /// <summary>
    /// The properties a flier carries for a picker to ask, beside the engine's own: the damage it can still take until it is
    /// down, and whom it aims at. The loader holds the swarm's kind to declaring nothing else, as it holds a field's rocks and the swarm's scrap to
    /// <see cref="FieldRock.Carried"/>.
    /// </summary>
    public static readonly IReadOnlyList<string> Carried = new[] { StrengthProperty, AimsProperty };

    /// <summary>The most scrap a trip can find there, in milli-units: every drone of the largest swarm down.</summary>
    public long MostScrap => ScrapOf(Most);

    /// <summary>What so many drones leave, all of them down.</summary>
    public long ScrapOf(int drones) => drones * Drone.Scrap;

    /// <summary>
    /// What a trip's seed is turned by for its drones. Drawn from the seed itself, a drone's place would be made of the very
    /// numbers a rock's load and place are, and a field with both would have the one follow the other.
    /// </summary>
    private const ulong OwnSequence = 0x5A17_ED0C_93B6_42F1;

    /// <summary>
    /// Half the side of the square a drone's direction is drawn on. Long beside any distance of a field, so that cutting the
    /// direction's length to a whole number moves no place by a millimetre.
    /// </summary>
    private const long HalfSide = 1_000_000;

    /// <summary>Where the ship lies.</summary>
    public FieldPoint Ship => new(Distance, 0);

    /// <summary>
    /// How far from the ship the drone grown at <paramref name="home"/> circles it while it has nobody to fight: as far as it was grown, so that a
    /// swarm keeps the spread the seed gave it. One grown on the ship itself has no circle, and is given the smallest.
    /// </summary>
    public long PatrolOf(FieldPoint home) => Math.Max(1, Ship.DistanceTo(home));

    /// <summary>Whether a place is inside the ring, its edge included.</summary>
    public bool Guards(FieldPoint place) => Ship.DistanceTo(place) <= Ring;

    /// <summary>
    /// Where the drones of a seed are as the craft arrives, the nearest to the dock first: a drone's number, from 1, is its place here. The
    /// order of the draws is part of the save format, as <see cref="FieldRules.Grow"/>'s is: how many, then for each drone
    /// in turn, for each place tried, how far from the ship, which side of a square round it and how far along that side.
    /// <para>
    /// A direction off a square and not an angle, because there is none in whole numbers. The corners come up a little less
    /// often than the middles of the sides, which nobody can see in a swarm.
    /// </para>
    /// </summary>
    public IReadOnlyList<FieldPoint> Grow(ulong seed)
    {
        var sequence = new SeededSequence(seed ^ OwnSequence);
        var count = Fewest + sequence.Below(Most - Fewest + 1);
        var drones = new List<FieldPoint>();
        while (drones.Count < count)
        {
            drones.Add(FieldRules.Apart(() => DrawPlace(sequence), drones, FieldRules.BotWidth));
        }

        // OrderBy is stable, so drones at one distance stay in the order drawn.
        var dock = new FieldPoint(0, 0);
        return drones.OrderBy(d => d.DistanceTo(dock)).ToArray();
    }

    private FieldPoint DrawPlace(SeededSequence sequence)
    {
        var from = Near + sequence.Below(Far - Near + 1);
        var side = sequence.Below(4);
        var along = -HalfSide + sequence.Below(2 * HalfSide);
        var toward = side switch
        {
            0 => new FieldPoint(HalfSide, along),
            1 => new FieldPoint(-along, HalfSide),
            2 => new FieldPoint(-HalfSide, -along),
            _ => new FieldPoint(along, -HalfSide),
        };
        var length = toward.DistanceTo(new FieldPoint(0, 0));
        return new FieldPoint(Ship.X + toward.X * from / length, Ship.Y + toward.Y * from / length);
    }
}
