namespace Dimenship.ShellModel.Missions;

/// <summary>
/// The speed a demo trip is tuned to be watched at. The demo's two sites are authored so a whole
/// trip (preparation, out, work, home) lasts between 35 and 55 seconds of wall time at this speed;
/// run the same trip at ×1 and it takes five times as long, and the animation, which spans the
/// whole trip, is simply slower, never out of step with the kernel.
/// <para>
/// The value must be one of <c>SimulationDriver.Speeds</c> (<c>{ 0, 1, 5, 30 }</c>), which lives in
/// the Godot assembly and which this one cannot see. A value the driver cannot select would make
/// the retune a promise nobody can keep at the table, so changing either means changing both.
/// </para>
/// </summary>
public static class MissionPace
{
    /// <summary>Simulated seconds per wall second that a demo trip is timed for.</summary>
    public const int DemoSpeed = 5;
}
