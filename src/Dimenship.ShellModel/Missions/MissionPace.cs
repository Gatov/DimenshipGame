namespace Dimenship.ShellModel.Missions;

/// <summary>
/// The speed a demo trip is tuned to be watched at. The demo's two sites are authored so a whole
/// trip (preparation, out, work, home) lasts between 35 and 55 seconds of wall time at this speed;
/// run the same trip at ×1 and it takes five times as long, and the animation, which spans the
/// whole trip, is simply slower, never out of step with the kernel.
/// <para>
/// The value must be one of <see cref="RunningSpeeds"/>, which <c>SimulationDriver.Speeds</c> is built
/// from. A value the driver cannot select would make the retune a promise nobody can keep at the table.
/// </para>
/// </summary>
public static class MissionPace
{
    /// <summary>Simulated seconds per wall second that a demo trip is timed for.</summary>
    public const int DemoSpeed = 5;

    /// <summary>
    /// The speeds the player may run time at, in ticks a real second: the vessel's, which adds its pause
    /// before them, and a replay's (<see cref="MissionReplay"/>). Here because the driver is in the Godot
    /// assembly, which this one cannot see.
    /// </summary>
    public static readonly int[] RunningSpeeds = { 1, DemoSpeed, 30 };
}
