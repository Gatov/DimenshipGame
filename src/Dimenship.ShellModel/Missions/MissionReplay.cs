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
/// It is the one clock in the Missions panel that is not the kernel's, and it may be, because no
/// craft is flying: a replay on the vessel's clock would stand still while the game is paused, which
/// is when a player stops to look at a trip. It counts whole milli-ticks, so a scrub to a moment and
/// a run up to it draw the same picture.
/// </para>
/// </summary>
public sealed class MissionReplay
{
    /// <summary>The speeds offered, in ticks a real second: the vessel's own running steps.</summary>
    private static readonly int[] Speeds = { 1, 5, 30 };

    private readonly MissionState _trip;

    /// <summary>The timed phases in order, each with the milli-tick it ends at, counted from the launch.</summary>
    private readonly (MissionPhase Phase, long End)[] _phases;

    private readonly long _length;
    private long _at;
    private int _speed = Array.IndexOf(Speeds, MissionPace.DemoSpeed);

    /// <param name="mission">The trip, which must be home: one still away is watched live, and one called back never left.</param>
    /// <param name="site">Its site, for the length of a transit.</param>
    public MissionReplay(MissionState mission, StratumDefinition site)
    {
        ArgumentNullException.ThrowIfNull(mission);
        ArgumentNullException.ThrowIfNull(site);
        if (mission.Phase != MissionPhase.Delivered)
        {
            throw new ArgumentException($"Mission {mission.Id} is {mission.Phase}; only a trip that is home can be replayed.", nameof(mission));
        }

        _trip = mission;

        var left = SimulationEngine.LaunchPreparationTicks;
        var work = left + site.TransitTicks;
        var home = work + mission.Work.WorkTicks;
        _length = TripClock.TripLength(site, mission.Work) * 1000;
        _phases = new[]
        {
            (MissionPhase.Preparing, left * 1000),
            (MissionPhase.Outbound, work * 1000),
            (MissionPhase.Working, home * 1000),
            (MissionPhase.Inbound, _length),
        };

        Mission = Standing();
    }

    public MissionId Id => _trip.Id;

    /// <summary>
    /// The mission as it stood at this moment: its phase and that phase's end. The same record until
    /// the phase changes, so a view may tell a new standing from an old one by reference.
    /// </summary>
    public MissionState Mission { get; private set; }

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
    public int Speed => Speeds[_speed];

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
            Playing = true;
            return;
        }

        Playing = !Playing;
    }

    /// <summary>The next speed, and after the fastest the slowest again.</summary>
    public void NextSpeed() => _speed = (_speed + 1) % Speeds.Length;

    /// <summary>
    /// Goes to <paramref name="permille"/> of the trip and keeps playing or standing as it was; a scrub to the very
    /// end stops there.
    /// </summary>
    public void Seek(int permille) => MoveTo(_length * Math.Clamp(permille, 0, 1000) / 1000);

    private void MoveTo(long at)
    {
        _at = Math.Clamp(at, 0, _length);
        Playing &= !AtEnd;

        var standing = Standing();
        if (standing.Phase != Mission.Phase)
        {
            Mission = standing;
        }
    }

    /// <summary>
    /// A phase ends on its last tick, not after it, as the kernel steps it (<c>AdvanceExpeditions</c>):
    /// at the very tick a phase ends the craft is already in the next.
    /// </summary>
    private MissionState Standing()
    {
        foreach (var (phase, end) in _phases)
        {
            if (_at < end)
            {
                return _trip with { Phase = phase, PhaseEndsAtTick = _trip.DepartedAtTick + (end / 1000) };
            }
        }

        return _trip;
    }
}
