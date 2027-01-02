using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.Trips;
using Dimenship.Shell;

namespace Dimenship.ShellModel.Missions;

/// <summary>A place on a scene, or a way across it, in thousandths of a scene unit: whole numbers, since this project holds no float.</summary>
public readonly record struct StagePoint(long X, long Y);

/// <summary>What a flier of a fight is doing, as far as a drawing tells it.</summary>
public enum FlierDoing
{
    /// <summary>In the craft, and not drawn.</summary>
    Aboard,

    /// <summary>On its way somewhere, or standing in space.</summary>
    Out,

    /// <summary>After a flier of the other crew.</summary>
    Fighting,

    /// <summary>Taking scrap aboard.</summary>
    Loading,

    /// <summary>Putting its load into the craft.</summary>
    Unloading,

    /// <summary>Lying where it fell.</summary>
    Down,
}

/// <summary>
/// Which way a flier is turned, part way through a tick: from the way its thruster pushed at the tick's start toward the way it pushes at the
/// next, two directions of any length and never nothing. Two and a share, and not one direction between them, because a flier that brakes turns
/// half round, and halfway between two opposite directions there is none: the drawing turns through the angle (<see cref="StageMarks.Turn"/>).
/// </summary>
public readonly record struct FlierNose(StagePoint From, StagePoint To, int Permille);

/// <summary>
/// One flier at one moment: where it is, which way it is turned, which way its gun points (a direction of any length, or null for a gun with nobody
/// to point at, which then lies along the nose), what it does, and how full it is in permille. A bot is full of cargo, and a drone that is down of
/// the scrap still left of it; a drone that flies holds 0. <see cref="PushPermille"/> is how hard a bot's thruster pushes, of its fullest, and nothing
/// where that turns no hull either. A drone's is always 0, because it is drawn with no flame: red ones would be taken for the red of its shots.
/// </summary>
public readonly record struct FlierPose(StagePoint At, FlierNose Nose, StagePoint? Aim, FlierDoing Doing, int FullPermille, int PushPermille = 0);

/// <summary>
/// One shot in the tick it is fired, from where its shooter is to where its target is at the moment drawn. <see cref="Told"/> is whether it did
/// any damage: one fired from too far or too wide may do none.
/// </summary>
public readonly record struct ShotPose(StagePoint From, StagePoint To, bool ByDrone, bool Told, int AgePermille);

/// <summary>What a <see cref="FlashPose"/> marks.</summary>
public enum FlashKind
{
    /// <summary>A fitting of one of our bots broke, and it flies on.</summary>
    Broken,

    BotDown,

    DroneDown,
}

/// <summary>A break or a fall just gone, where it happened, and how far through its <see cref="FightStage.FlashTicks"/> it is.</summary>
public readonly record struct FlashPose(StagePoint At, FlashKind Kind, int AgePermille);

/// <summary>Everything of a fight there is to draw at one moment, each crew in its own order.</summary>
public sealed record FightPose(
    IReadOnlyList<FlierPose> Bots, IReadOnlyList<FlierPose> Drones, IReadOnlyList<ShotPose> Shots, IReadOnlyList<FlashPose> Flashes);

/// <summary>
/// A fight as a stage draws it (drone swarm spec, Decision 16): the ship and the ring round it, and at any moment of the work every flier, every
/// shot, and every break and fall.
/// <para>
/// <b>It reads the run and works nothing out</b> (<see cref="FieldRun"/>). A place is the kernel's at that milli-tick, a shot is one it lists, and a
/// break is drawn off the very note the report words, so the picture, the lane's mark and the line of the report are one moment. A drawing that
/// worked out for itself who was in range would one day show a hit that did not happen, in the one thing the player reads to learn why they lost.
/// </para>
/// <para>
/// A fight is no lane of <see cref="TimelineEvent"/>s as a mining trip is: those go from one place to another, and a steered flight goes between no
/// two places. So <see cref="MissionTimeline.Fight"/> holds this, and the timeline's lanes are empty.
/// </para>
/// <para>
/// A moment past the work is the craft's way home. The bots that come home are aboard, those that are down with them; the crew of a lost trip lies
/// where it fell, among the drones, because the craft left without it.
/// </para>
/// </summary>
public sealed class FightStage
{
    /// <summary>How long a break or a fall is marked for, in ticks from its line's own.</summary>
    public const int FlashTicks = 3;

    private readonly FieldRun _run;
    private readonly (int X, int Y) _dock;
    private readonly IReadOnlyList<(long At, FlashKind Kind, FieldPoint Where)> _flashes;
    private readonly ILookup<long, Shot> _shots;

    /// <summary>
    /// The moment last asked for. A feed asks where to look, which lane it is on and what to draw several times a frame, and each is the one pose.
    /// It is only kept, never read for another moment, so the stage is still a function of the moment it is asked.
    /// </summary>
    private (long MilliTick, FightPose Pose)? _last;

    /// <summary>
    /// The least part of its full thrust, as one over this, that turns a flier. A flight at its top speed is corrected by a millimetre here and there,
    /// which is rounding and no push, and a flier turned by it would spin on the way.
    /// </summary>
    private const int LeastPush = 10;

    /// <summary>By flier, the bots before the drones, and by tick: the way its thruster pushes, or pushed last.</summary>
    private readonly IReadOnlyList<StagePoint[]> _noses;

    /// <summary>By bot and by tick: how hard its thruster pushes, in permille of its fullest, and 0 under <see cref="LeastPush"/>.</summary>
    private readonly IReadOnlyList<int[]> _pushes;

    /// <summary>By bot, the weapon it left with, or null; empty for a stage nobody told.</summary>
    private readonly IReadOnlyList<FittingId?> _weapons;

    /// <summary>
    /// The stage of <paramref name="run"/>, whose field is counted from <paramref name="dock"/> of the scene at one unit to a metre: the scale at which
    /// a fight all round the ship fits the scene's height, where a rock field, which lies along it, is drawn half as large again.
    /// <paramref name="weapons"/> is what each bot has to shoot with, in the run's order, which the run itself does not say.
    /// </summary>
    public FightStage(FieldRun run, (int X, int Y) dock, IReadOnlyList<FittingId?>? weapons = null)
    {
        ArgumentNullException.ThrowIfNull(run);
        var swarm = run.Swarm ?? throw new ArgumentException("A run with no swarm has no fight to stage.", nameof(run));
        _run = run;
        _dock = dock;
        _weapons = weapons ?? Array.Empty<FittingId?>();
        Ship = On(swarm.Ship);
        Ring = swarm.Ring;
        _shots = run.Shots.ToLookup(shot => shot.At);
        _flashes = run.Report.Select(FlashOf).OfType<(long, FlashKind, FieldPoint)>().ToList();
        _noses = Enumerable.Range(0, run.Bots.Count)
            .Select(bot => NosesOf(run.BotPath(bot).Count, tick => run.BotThrust(bot, tick), run.Accelerates(bot), new StagePoint(1, 0)))
            .Concat(Enumerable.Range(0, run.Drones.Count)
                .Select(drone => NosesOf(run.DronePath(drone).Count, tick => run.DroneThrust(drone, tick), swarm.Drone.Acceleration, new StagePoint(-1, 0))))
            .ToList();
        _pushes = Enumerable.Range(0, run.Bots.Count)
            .Select(bot => Enumerable.Range(0, run.BotPath(bot).Count).Select(tick => PushOf(run.BotThrust(bot, tick), run.Accelerates(bot))).ToArray())
            .ToList();
    }

    /// <summary>Where the ship lies.</summary>
    public StagePoint Ship { get; }

    /// <summary>How far round it the drones see everybody, in thousandths of a scene unit.</summary>
    public long Ring { get; }

    /// <summary>The weapon of <paramref name="bot"/>, by its place in the run, broken or whole, or null for one with none or of which nothing was said.</summary>
    public FittingId? WeaponOf(int bot) => bot >= 0 && bot < _weapons.Count ? _weapons[bot] : null;

    /// <summary>How many lanes a replay of this trip has: the bots', then the drones'.</summary>
    private int Lanes => _run.Bots.Count + _run.Drones.Count;

    /// <summary>The fight at <paramref name="milliTick"/> since the craft arrived, which may be past the end of the work (<see cref="MissionTimeline.SinceArrival"/>).</summary>
    public FightPose At(long milliTick)
    {
        if (_last is not { } last || last.MilliTick != milliTick)
        {
            _last = last = (milliTick, PoseAt(milliTick));
        }

        return last.Pose;
    }

    private FightPose PoseAt(long milliTick)
    {
        var tick = milliTick / Units.MilliPerTick;
        var shots = IsOver(milliTick)
            ? Array.Empty<ShotPose>()
            : _shots[tick].Select(shot => new ShotPose(
                On(PlaceOf(shot.ByDrone, shot.Shooter - 1, milliTick)),
                On(PlaceOf(!shot.ByDrone, shot.Target - 1, milliTick)),
                shot.ByDrone, shot.Damage > 0, (int)(milliTick % Units.MilliPerTick))).ToArray();
        return new FightPose(
            Enumerable.Range(0, _run.Bots.Count).Select(bot => Bot(bot, milliTick)).ToArray(),
            Enumerable.Range(0, _run.Drones.Count).Select(drone => Drone(drone, milliTick)).ToArray(),
            shots,
            _flashes.Where(flash => milliTick >= flash.At * Units.MilliPerTick && milliTick < (flash.At + FlashTicks) * Units.MilliPerTick)
                .Select(flash => new FlashPose(On(flash.Where), flash.Kind, (int)((milliTick - (flash.At * Units.MilliPerTick)) / FlashTicks)))
                .ToArray());
    }

    /// <summary>
    /// The lane a viewer is on (<c>ReplayLanes.All</c>): <paramref name="picked"/> when the trip has it, a drone's too, else the first bot that is out,
    /// still flies and is in the picture, <paramref name="canvas"/> units wide and high, else the first that flies, else the first that is out, else the
    /// first. The picture ends and a flight away from the fight need not (<see cref="Maneuver.BreakDistance"/>), so a viewer that went with the first
    /// bot would leave the fight for an empty edge.
    /// </summary>
    public int LaneOn(int? picked, long milliTick, (int Width, int Height) canvas)
    {
        if (picked is { } lane && lane >= 0 && lane < Lanes)
        {
            return lane;
        }

        var bots = At(milliTick).Bots.Select((pose, bot) => (Bot: bot, pose.Doing, pose.At)).Where(b => b.Doing != FlierDoing.Aboard).ToList();
        var flying = bots.Where(b => b.Doing != FlierDoing.Down).ToList();
        return flying.Where(b => IsOn(canvas, b.At)).Concat(flying).Concat(bots).Select(b => b.Bot).FirstOrDefault();
    }

    private static bool IsOn((int Width, int Height) canvas, StagePoint at) =>
        at.X >= 0 && at.Y >= 0 && at.X <= canvas.Width * 1000L && at.Y <= canvas.Height * 1000L;

    /// <summary>Whether the work has ended and the craft is on its way home, or never had a tick of it.</summary>
    private bool IsOver(long milliTick) => milliTick >= _run.WorkTicks * Units.MilliPerTick;

    private FlierPose Bot(int bot, long milliTick)
    {
        var over = IsOver(milliTick);
        var left = over && !_run.ComesHome(bot);
        var aimed = LastOf(_run.Outcomes[bot].DownAt, milliTick);
        var doing = left ? FlierDoing.Down : over ? FlierDoing.Aboard : DoingOf(_run.LegAt(bot, milliTick).Kind, aboard: FlierDoing.Aboard);
        return new FlierPose(
            On(_run.Place(bot, milliTick)),
            Nose(bot, aimed),
            Aim(isDrone: false, bot, aimed),
            doing,
            left ? 0 : ShellMath.Permille(_run.Carried(bot, milliTick), _run.Carries(bot)),
            doing is FlierDoing.Out or FlierDoing.Fighting ? Push(bot, milliTick) : 0);
    }

    private FlierPose Drone(int drone, long milliTick)
    {
        var down = _run.DroneDownAt(drone) is { } fell && milliTick >= fell * Units.MilliPerTick;
        var aimed = LastOf(_run.DroneDownAt(drone), milliTick);
        return new FlierPose(
            On(_run.DronePlace(drone, milliTick)),
            Nose(_run.Bots.Count + drone, aimed),
            Aim(isDrone: true, drone, aimed),
            down ? FlierDoing.Down : IsOver(milliTick) ? FlierDoing.Out : DoingOf(_run.DroneLegAt(drone, milliTick).Kind, aboard: FlierDoing.Out),
            down ? ShellMath.Permille(_run.ScrapLeft(drone, milliTick), _run.Swarm!.Drone.Scrap) : 0);
    }

    private static FlierDoing DoingOf(LegKind kind, FlierDoing aboard) => kind switch
    {
        LegKind.Docked => aboard,
        LegKind.Engage => FlierDoing.Fighting,
        LegKind.Load => FlierDoing.Loading,
        LegKind.Unload => FlierDoing.Unloading,
        LegKind.Down => FlierDoing.Down,
        _ => FlierDoing.Out,
    };

    /// <summary>
    /// Which way a flier is turned: the way its thruster pushes it, since that is the only way it has to push, so one that brakes flies tail first and
    /// one that circles leans into its turn. Its gun is on a turret and points elsewhere (<see cref="Aim"/>). One that is not pushed keeps the way it
    /// had, as does one that is down and a drone left behind (<see cref="LastOf"/>). The fight itself has no noses, and spends no time on turning one.
    /// </summary>
    private FlierNose Nose(int flier, long moment)
    {
        var noses = _noses[flier];
        var tick = (int)Math.Min(moment / Units.MilliPerTick, noses.Length - 1);
        return new FlierNose(noses[tick], noses[Math.Min(tick + 1, noses.Length - 1)], (int)(moment % Units.MilliPerTick));
    }

    /// <summary>How hard a bot is pushed, part way from one tick's push to the next as its nose is, so a flame grows and does not jump.</summary>
    private int Push(int bot, long milliTick)
    {
        var pushes = _pushes[bot];
        var tick = (int)Math.Min(milliTick / Units.MilliPerTick, pushes.Length - 1);
        var (from, to) = (pushes[tick], pushes[Math.Min(tick + 1, pushes.Length - 1)]);
        return from + (int)((to - from) * (milliTick % Units.MilliPerTick) / Units.MilliPerTick);
    }

    /// <summary>A thrust as a share of the fullest, and nothing where it is too small to turn a hull (<see cref="LeastPush"/>): a flame must not say what the hull does not.</summary>
    private static int PushOf(FieldVelocity thrust, long acceleration) =>
        IsPush(thrust, acceleration) ? (int)Math.Min(1000, thrust.Speed * 1000 / acceleration) : 0;

    private static bool IsPush(FieldVelocity thrust, long acceleration) => acceleration > 0 && thrust.Speed * LeastPush >= acceleration;

    /// <summary>Which way a flier's gun points: at whoever it is after, or still shoots at in a retreat, or null. That of one that fell stays where it was (<see cref="LastOf"/>).</summary>
    private StagePoint? Aim(bool isDrone, int flier, long moment)
    {
        var leg = isDrone ? _run.DroneLegAt(flier, moment) : _run.LegAt(flier, moment);
        if (leg.Kind is not (LegKind.Engage or LegKind.Retreat) || leg.Rock == 0)
        {
            return null;
        }

        var at = PlaceOf(isDrone, flier, moment);
        var enemy = PlaceOf(!isDrone, leg.Rock - 1, moment);
        return enemy == at ? null : new StagePoint(enemy.X - at.X, enemy.Y - at.Y);
    }

    /// <summary>Where a flier of either crew is, by its place in that crew.</summary>
    private FieldPoint PlaceOf(bool isDrone, int flier, long milliTick) => isDrone ? _run.DronePlace(flier, milliTick) : _run.Place(flier, milliTick);

    /// <summary>
    /// The moment itself, or the last instant before the flier fell or the work ended: at the tick of either the leg is already another, and there is no
    /// thrust to turn it.
    /// </summary>
    private long LastOf(long? downAt, long milliTick) =>
        Math.Clamp(milliTick, 0, Math.Max(0, (Math.Min(downAt ?? long.MaxValue / Units.MilliPerTick, _run.WorkTicks) * Units.MilliPerTick) - 1));

    /// <summary>For each of <paramref name="ticks"/> the way a flier is pushed on it, or was last, or before its first push the way of that one.</summary>
    private static StagePoint[] NosesOf(int ticks, Func<int, FieldVelocity> thrust, long acceleration, StagePoint unpushed)
    {
        var noses = new StagePoint?[ticks];
        for (var tick = 0; tick < ticks; tick++)
        {
            var push = thrust(tick);
            noses[tick] = IsPush(push, acceleration) ? new StagePoint(push.X, push.Y) : tick > 0 ? noses[tick - 1] : null;
        }

        var first = noses.FirstOrDefault(nose => nose is not null) ?? unpushed;
        return noses.Select(nose => nose ?? first).ToArray();
    }

    /// <summary>What a line of the report marks on the stage, where it happened, or null for a line about anything else.</summary>
    private (long At, FlashKind Kind, FieldPoint Where)? FlashOf(RunNote note)
    {
        FlashKind? kind = note.Kind switch
        {
            RunNoteKind.ArmourLost or RunNoteKind.PartBroken => FlashKind.Broken,
            RunNoteKind.BotDown => FlashKind.BotDown,
            RunNoteKind.DroneDown => FlashKind.DroneDown,
            _ => null,
        };
        if (kind is not { } flash || note.At is not { } at)
        {
            return null;
        }

        var moment = at * Units.MilliPerTick;
        return (at, flash, flash == FlashKind.DroneDown ? _run.DronePlace(note.Drone - 1, moment) : _run.Place(BotOf(note.Bay), moment));
    }

    private int BotOf(int bay) => Enumerable.Range(0, _run.Bays.Count).Single(bot => _run.Bays[bot] == bay);

    /// <summary>A place of the kernel's, in millimetres from the dock, on the scene, a metre to a unit.</summary>
    private StagePoint On(FieldPoint at) => new((_dock.X * 1000L) + at.X, (_dock.Y * 1000L) + at.Y);
}
