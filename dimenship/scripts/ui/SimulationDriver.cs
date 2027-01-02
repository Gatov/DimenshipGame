using System;
using System.Linq;
using Dimenship.Core.Orders;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;
using Godot;

namespace Dimenship.Ui;

/// <summary>
/// Owns the kernel and decides how much time it is given. Everything the kernel is forbidden
/// to know about — wall-clock delta, pause, speed multiplier, failure recovery — lives here.
/// </summary>
public sealed partial class SimulationDriver : Node
{
    /// <summary>Index 0 is paused. The remaining entries are the selectable multipliers.</summary>
    public static readonly int[] Speeds = MissionPace.RunningSpeeds.Prepend(0).ToArray();

    /// <summary>
    /// Not readonly, because a demo checkpoint replaces the world whole (<see cref="Load"/>): the
    /// alternative, editing a live engine's state into another, is how a restored world would end
    /// up holding an index built from the one before it.
    /// </summary>
    private SimulationEngine _engine = SimulationEngine.NewGame(ShellContent.Catalog, ShellLaunch.Playing);

    private double _accumulator;

    /// <summary>
    /// A new Sandbox opens paused (UX-03): the first thing a player does on a vessel is look at
    /// it, and a simulation that started without them has spent their first minute before they
    /// found the controls. <see cref="_resumeIndex"/> is ×1, so the first PLAY runs at normal speed.
    /// A Campaign sets ×1 on opening instead (<c>DemoHost.Start</c>), so a presenter never starts the clock
    /// in front of an audience.
    /// </summary>
    private int _speedIndex;

    private int _resumeIndex = 1;

    /// <summary>
    /// How many events the last completion scan has already accounted for.
    /// <see cref="WorldSnapshot.RecentEvents"/> is a bounded window, not a log, so a scan has to
    /// know how much of it is new since the last look rather than re-reading the whole window
    /// every time and resetting the speed again for an event already handled.
    /// </summary>
    private long _lastCheckedEventTotal;

    public WorldSnapshot Snapshot => _engine.Snapshot;

    public int Speed => Speeds[_speedIndex];

    public bool IsPaused => _speedIndex == 0;

    /// <summary>
    /// The multiplier the clock runs at, or would resume at while paused: never 0, so a reading paced
    /// by it (the craft's shift, <c>CraftShift.At</c>) stands still through a pause where it was, rather
    /// than falling back to the kernel's own moment for as long as the pause lasts.
    /// </summary>
    public int RunningSpeed => Speeds[IsPaused ? _resumeIndex : _speedIndex];

    /// <summary>
    /// How far the wall clock has got towards the next tick, from <c>0</c> to just under <c>1</c>.
    /// Zero while paused or faulted, so anything drawn from it shows the kernel's own positions
    /// exactly whenever time is not moving. It is a reading for the eye only — the base graph's
    /// belt parcels glide by it between ticks — and lives here, beside the accumulator, because the
    /// kernel has no notion of a fraction of a tick and must never be given one.
    /// </summary>
    public float TickPhase => FaultMessage is null && !IsPaused ? (float)Math.Clamp(_accumulator, 0, 1) : 0f;

    /// <summary>Non-null once the kernel has thrown. The driver stays stopped until restart.</summary>
    public string? FaultMessage { get; private set; }

    public override void _Process(double delta)
    {
        if (FaultMessage is not null || IsPaused)
        {
            return;
        }

        _accumulator += delta * Speed;

        var ticks = (long)_accumulator;
        if (ticks <= 0)
        {
            return;
        }

        _accumulator -= ticks;
        SafeAdvance(ticks);
    }

    /// <summary>
    /// Pauses, and stays paused if already. Sets the speed index directly rather than through
    /// <see cref="TogglePause"/>, which would resume the sim instead if it happened to already be
    /// paused: the caller is not asking for whichever state is not current, it is asking for paused.
    /// The campaign intro calls it on opening and nothing resumes on closing: a story worth stopping
    /// the screen for is worth stopping time for, and resuming on close would start the clock the
    /// moment the player stopped reading.
    /// </summary>
    public void Pause()
    {
        if (!IsPaused)
        {
            SetIndex(0);
            _accumulator = 0;
        }
    }

    public void TogglePause()
    {
        SetIndex(IsPaused ? _resumeIndex : 0);

        // Dropping the fraction avoids a burst of catch-up ticks on resume.
        _accumulator = 0;
    }

    /// <summary>
    /// The status bar's SKIP (<c>docs/superpowers/specs/2027-01-02-skip-to-the-next-event-design.md</c>, Decisions 2, 4
    /// and 5): takes the clock to the end of the first wait to end, an hour at most, and answers the ticks it asked for. Where
    /// the wait ends is <see cref="FastForward"/>'s rule and none of this driver's, which only runs the loop, a tick at a
    /// time, so the tick that ends the wait is the last one advanced.
    /// <para>
    /// It lands as a finished order does, at ×1, or still paused with PLAY returning to ×1, whatever ended the wait: a
    /// clock that jumped to a craft's return and then ran on at ×30 would be past the next thing before the player had
    /// looked at this one. Paused or running, it advances, as <see cref="AdvanceTicks"/> does; refused once the kernel
    /// has faulted, and a fault part way stops it where it stands.
    /// </para>
    /// </summary>
    /// <param name="objectiveReady">Whether a Campaign's director would tick an objective on a snapshot; never, outside one.</param>
    /// <param name="storyPending">Whether a Campaign's reply is on its way, which is run to with nothing else under way.</param>
    public long Skip(Func<WorldSnapshot, bool> objectiveReady, bool storyPending)
    {
        if (FaultMessage is not null)
        {
            return 0;
        }

        var advanced = FastForward.Run(
            () => _engine.Snapshot,
            () => AdvanceTicks(1),
            objectiveReady,
            storyPending: storyPending,
            throughTrips: false);

        if (advanced > 0)
        {
            ResetToNormalSpeed();
        }

        return advanced;
    }

    /// <summary>
    /// Advances a fixed number of ticks regardless of pause state, for debug time-skips and the presses that run a wait
    /// out. It deliberately ignores the pause gate: a debug affordance that
    /// silently does nothing while the sim happens to be running is worse than useless, because
    /// the failure looks like the simulation being wrong rather than the tool not firing. Still
    /// refuses once the kernel has faulted.
    /// </summary>
    public void AdvanceTicks(long ticks)
    {
        if (FaultMessage is not null || ticks <= 0)
        {
            return;
        }

        SafeAdvance(ticks);
    }

    /// <summary>
    /// Replaces the world with <paramref name="state"/>, as a checkpoint does. A new engine is built
    /// over it, because the engine's dictionaries are indexes rebuilt from state and a live one
    /// would keep the old world's. The driver is left paused (every load resumes paused), with
    /// <see cref="_resumeIndex"/> as it was so PLAY still returns to the speed the player chose.
    /// The fault, the accumulated fraction of a tick and the event count the plan-completion scan
    /// has seen are all reset: the count is set from the new snapshot, so the events the loaded
    /// world already holds cannot be read as new and reset the speed of a run that has not started.
    /// </summary>
    public void Load(WorldState state)
    {
        _engine = new SimulationEngine(ShellContent.Catalog, state);
        _speedIndex = 0;
        _accumulator = 0;
        FaultMessage = null;
        _lastCheckedEventTotal = _engine.Snapshot.TotalEventsEmitted;
    }

    public void SpeedUp()
    {
        if (_speedIndex < Speeds.Length - 1)
        {
            SetIndex(_speedIndex + 1);
        }
    }

    public void SpeedDown()
    {
        if (_speedIndex > 0)
        {
            SetIndex(_speedIndex - 1);
        }
    }

    public void SetSpeed(int speed)
    {
        var index = Array.IndexOf(Speeds, speed);
        if (index >= 0)
        {
            SetIndex(index);
        }
    }

    /// <summary>
    /// A read-only plan for <paramref name="request"/> against the kernel's live state, the engine's
    /// <see cref="SimulationEngine.PlanOrder"/>, which the inspector's MAKE HERE, BUILD,
    /// ORDER and the Robotics screen read before they place it. After a fault the plan comes back
    /// refused with the fault's words rather than a read into state that may no longer be consistent. It
    /// never changes anything, so it never rebuilds <see cref="Snapshot"/>.
    /// </summary>
    public OrderPlan PlanOrder(OrderRequest request) =>
        FaultMessage is null
            ? _engine.PlanOrder(request)
            : new OrderPlan(request, null, Array.Empty<Ingredient>(), false, 0, FaultMessage);

    /// <summary>
    /// The shell's one door for changing the world other than by time: every player command goes
    /// through <see cref="SimulationEngine.Execute"/> here, the same door a controller will use, so
    /// the player never has a command a program cannot have (C0;
    /// <c>docs/superpowers/specs/2026-10-09-kernel-command-surface-design.md</c>).
    /// <para>
    /// A command the kernel refuses (a stale plan id, a plan that finished a tick ago) comes back
    /// as <see cref="CommandRefused"/> and the game runs on: it is an answer, not a fault. Anything
    /// else the kernel throws is a broken invariant and faults the driver, as a tick that throws
    /// does. Refuses once the kernel has already faulted, like every other entry point.
    /// </para>
    /// </summary>
    public CommandResult Execute(Command command)
    {
        if (FaultMessage is not null)
        {
            return new CommandRefused(command, FaultMessage);
        }

        CommandResult result;
        try
        {
            result = _engine.Execute(command);
        }
        catch (Exception e)
        {
            Fault(e);
            return new CommandRefused(command, FaultMessage!);
        }

        // An order its free stock already covers, or one a cancel just finished, can complete inside
        // the command itself, so this is checked here too rather than only after Advance.
        CheckOrderCompleted();
        return result;
    }

    /// <summary>
    /// Single path for every _speedIndex mutation. Keeps _resumeIndex pointed at the most
    /// recent non-zero speed, so TogglePause always has a meaningful multiplier to return to.
    /// </summary>
    private void SetIndex(int index)
    {
        _speedIndex = index;
        if (index != 0)
        {
            _resumeIndex = index;
        }
    }

    private void SafeAdvance(long ticks)
    {
        try
        {
            _engine.Advance(ticks);
        }
        catch (Exception e)
        {
            Fault(e);
            return;
        }

        CheckOrderCompleted();
    }

    private void Fault(Exception e)
    {
        _speedIndex = 0;
        FaultMessage = $"Simulation fault at tick {_engine.Snapshot.Tick}: {e.GetType().Name}: {e.Message}";
        GD.PushError(FaultMessage);
    }

    /// <summary>
    /// Watches <see cref="WorldSnapshot.RecentEvents"/> for an <see cref="EventCode.OrderCompleted"/>
    /// the player has not seen yet, and on the first one found resets the speed to ×1, in every mode:
    /// the completion is the player's next turn, and a clock left at ×30 runs past it before they have
    /// looked. It resets rather than pauses, because a game that stops its own clock leaves the player
    /// (or a presenter, in front of an audience) pressing Space after every completion; a per-mode
    /// rule (Sandbox pausing, Campaign resetting) was dropped for one event meaning two things.
    /// Only the events emitted since the last look are scanned —
    /// <see cref="WorldSnapshot.TotalEventsEmitted"/> against the window's own length says how many of
    /// the trailing entries are new — so a completion already reacted to is never reacted to twice, and a big multi-tick <see cref="SimulationEngine.Advance"/> that emitted more
    /// events than the window holds still catches the completion as long as it is still in the
    /// window when this runs.
    /// </summary>
    private void CheckOrderCompleted()
    {
        var snapshot = _engine.Snapshot;
        var events = snapshot.RecentEvents;
        var unseen = Math.Min(snapshot.TotalEventsEmitted - _lastCheckedEventTotal, events.Count);
        _lastCheckedEventTotal = snapshot.TotalEventsEmitted;

        for (var back = 1; back <= unseen; back++)
        {
            if (events[^back].Code == EventCode.OrderCompleted)
            {
                ResetToNormalSpeed();
                return;
            }
        }
    }

    /// <summary>
    /// ×1 whether it was ×5, ×30 or already ×1. While paused, only the speed PLAY returns to: the
    /// player's PAUSE, a jump and the campaign intro are not a completion's to undo, and an order a
    /// command finishes from free stock must not start a stopped clock. The fraction of a tick is
    /// kept, because nothing stopped.
    /// </summary>
    private void ResetToNormalSpeed()
    {
        if (IsPaused)
        {
            _resumeIndex = 1;
        }
        else
        {
            SetIndex(1);
        }
    }
}
