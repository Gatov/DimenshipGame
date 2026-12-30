using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Missions;

/// <summary>
/// A finished trip played again (mission replay spec, Decision 5): where the replay stands, and the
/// mission as the snapshot carried it at that moment, which is all <see cref="TripClock"/> and the
/// feed need to draw it.
/// <para>
/// <b>Nothing is recorded and nothing is simulated.</b> The mission's record holds the whole run
/// (<see cref="MissionState.Run"/>), worked out by the kernel from the crew and programs it left
/// with, and a phase is a span of ticks, so the trip at any tick is a reading. Stored frames were
/// rejected: they would be a second copy of the trip that could disagree with the first.
/// </para>
/// <para>
/// <b>It knows its field from the launch</b>, as the live trip did not (seeded rock field spec, Decision 9): the trip is
/// home, so its length is no secret and it counts home all the way. Its rocks still wait for the craft, because a scene
/// draws them by the phase (<see cref="TripMoment.FieldSeen"/>).
/// </para>
/// <para>
/// It is the one clock in the Missions panel that is not the kernel's, and it may be, because no
/// craft is flying: a replay on the vessel's clock would stand still while the game is paused, which
/// is when a player stops to look at a trip. It counts whole milli-ticks, so a scrub to a moment and
/// a run up to it draw the same picture.
/// </para>
/// </summary>
public sealed class MissionReplay
{
    private readonly MissionState _trip;
    private readonly StratumDefinition _site;

    /// <summary>The mission as it stood in each timed phase, in order, with the milli-tick the phase ends at, counted from the launch.</summary>
    private readonly List<(long End, MissionState Mission)> _standings = new();

    private readonly long _length;
    private long _at;
    private int _speed = Array.IndexOf(MissionPace.RunningSpeeds, MissionPace.DemoSpeed);

    /// <param name="mission">The trip, which must be home: one still away is watched live, and one called back never left.</param>
    /// <param name="site">Its site, for the length of a transit.</param>
    public MissionReplay(MissionState mission, StratumDefinition site)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(site);
        if (!MissionPhases.IsHome(mission.Phase))
        {
            throw new ArgumentException($"Mission {mission.Id} is {mission.Phase}; only a trip that is home can be replayed.", nameof(mission));
        }

        _trip = mission;
        _site = site;

        foreach (var phase in TripClock.TimedPhases)
        {
            _length += TripClock.LengthOf(phase, site, mission.Work) * 1000;
            _standings.Add((_length, mission with { Phase = phase, PhaseEndsAtTick = mission.DepartedAtTick + (_length / 1000) }));
        }
    }

    /// <summary>
    /// The mission as it stood at this moment: its phase and that phase's end, and at the end the trip
    /// itself, delivered or lost. The same record until the phase changes, so a view may tell a new standing from
    /// an old one by reference.
    /// <para>
    /// A phase ends on its last tick, not after it, as the kernel steps it (<c>AdvanceExpeditions</c>): at
    /// the very tick a phase ends the craft is already in the next.
    /// </para>
    /// </summary>
    public MissionState Mission
    {
        get
        {
            foreach (var (end, mission) in _standings)
            {
                if (_at < end)
                {
                    return mission;
                }
            }

            return _trip;
        }
    }

    /// <summary>Launch to landing, in ticks, as the trip flies under today's rules.</summary>
    public long Length => _length / 1000;

    /// <summary>
    /// The trip took another number of ticks than this replay does (trip simulation spec, Decision 15): the rules have
    /// changed since it flew, and what plays is the trip as they fly it today. A replay is worked out with today's
    /// catalog and keeps no record of the flight, so the tick the craft docked (<see cref="MissionState.DockedAtTick"/>)
    /// and whether its crew was lost are the witnesses, and a retune that leaves both as they were goes unsaid. Never true of a simulation, which
    /// docked nowhere: it was flown under today's rules to begin with.
    /// </summary>
    public bool UnderNewerRules => FliesOtherwise(_trip, _site);

    /// <summary>
    /// Whether a trip that is home flies otherwise under today's rules: it took another number of ticks than it would now, or its crew was
    /// lost and today is not, or the other way round. Whoever reads a past trip's run for what happened asks this first, since the run is today's.
    /// False for one that docked nowhere, which is a simulation.
    /// </summary>
    public static bool FliesOtherwise(MissionState trip, StratumDefinition site)
    {
        ArgumentNullException.ThrowIfNull(trip);
        ArgumentNullException.ThrowIfNull(site);
        return trip.DockedAtTick is { } docked
            && (docked - trip.DepartedAtTick != TripClock.TripLength(site, trip.Work!)
                || (trip.Run is { } run && run.Lost != (trip.Phase == MissionPhase.Lost)));
    }

    /// <summary>How many whole ticks after the launch this moment is: what <see cref="SeekTick"/> takes.</summary>
    public long TicksFromLaunch => _at / 1000;

    /// <summary>
    /// Stops time where it stands, until PLAY. A press on a mark or on a line of the report sends the replay to a moment
    /// and holds it there: left running, the moment the player asked to see would be gone before they had looked.
    /// </summary>
    public void Hold() => Playing = false;

    /// <summary>
    /// Runs as fast as <paramref name="other"/> does: the speed is the player's for what they are watching, and going on to the next of twenty fights
    /// would otherwise put it back each time.
    /// </summary>
    public void KeepSpeedOf(MissionReplay other)
    {
        ArgumentNullException.ThrowIfNull(other);
        _speed = other._speed;
    }

    /// <summary>The tick this moment was, on the clock of the trip's own day.</summary>
    public long Tick => _trip.DepartedAtTick + (_at / 1000);

    /// <summary>How far this moment is into the next tick, in permille.</summary>
    public int SubTickPermille => (int)(_at % 1000);

    /// <summary>How far through the trip this moment is, for the scrub bar.</summary>
    public int Permille => (int)(_at * 1000 / _length);

    /// <summary>Whether time is running. False at the end, whatever was pressed before it.</summary>
    public bool Playing { get; private set; } = true;

    /// <summary>The craft is home: the replay has stopped and its mission reads as delivered.</summary>
    public bool AtEnd => _at >= _length;

    /// <summary>Ticks a real second.</summary>
    public int Speed => MissionPace.RunningSpeeds[_speed];

    /// <summary>Real milliseconds a tick, which times the craft's shift as the live feed's does (<see cref="CraftShift.At"/>).</summary>
    public int MsPerTick => 1000 / Speed;

    /// <summary>
    /// Runs the replay for <paramref name="ms"/> real milliseconds, a frame's capped step
    /// (<c>FrameClock.StepMs</c>). A millisecond at ×1 is a milli-tick, so nothing is rounded.
    /// </summary>
    public void Step(long ms)
    {
        if (Playing)
        {
            MoveTo(_at + (ms * Speed));
        }
    }

    /// <summary>PLAY and PAUSE. At the end it plays from the launch again: there is nothing after the end to play.</summary>
    public void TogglePlay()
    {
        if (AtEnd)
        {
            MoveTo(0);
        }

        Playing = !Playing;
    }

    /// <summary>The next speed, and after the fastest the slowest again.</summary>
    public void NextSpeed() => _speed = (_speed + 1) % MissionPace.RunningSpeeds.Length;

    /// <summary>
    /// Goes to <paramref name="permille"/> of the trip and keeps playing or standing as it was; a scrub to the very
    /// end stops there.
    /// </summary>
    public void Seek(int permille) => MoveTo(_length * Math.Clamp(permille, 0, 1000) / 1000);

    /// <summary>
    /// Goes to the start of the tick <paramref name="ticksFromLaunch"/> after the launch, exactly, and keeps playing or
    /// standing as it was. It is how a replay is sent to a moment the trip's report names: a permille of a long trip is
    /// several ticks wide, so <see cref="Seek"/> would land beside the moment and not on it. Past either end is that end.
    /// </summary>
    public void SeekTick(long ticksFromLaunch) => MoveTo(Math.Clamp(ticksFromLaunch, 0, Length) * 1000);

    private void MoveTo(long at)
    {
        _at = Math.Clamp(at, 0, _length);
        Playing &= !AtEnd;
    }
}
