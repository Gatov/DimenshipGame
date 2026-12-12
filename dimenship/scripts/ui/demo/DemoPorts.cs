using System;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;

namespace Dimenship.Ui;

/// <summary>
/// What the demo overlay may read or change outside itself: the Programs mock's current Archive
/// Retrieval, whether that program is on screen and a way to put it there, how far the clock is
/// between ticks, and the speed a trip runs at. The overlay takes these as delegates rather than
/// reaching for <see cref="ShellContext"/>, the layout or the <see cref="SimulationDriver"/>
/// itself, so it still knows nothing of how the shell is built, and every reach it makes past a
/// snapshot goes through one seam. It changes no world: opening a view and setting the speed are
/// the shell's, not the kernel's.
/// <para>
/// <see cref="Program"/> is converted afresh on each call and is never cached by the caller: the
/// director captures the program a trip launched with, and a cached conversion would be the same
/// object after the player edited the draft, or a stale one before.
/// </para>
/// </summary>
/// <param name="Program">
/// Archive Retrieval as the player has it in the Programs mock, through <see cref="MissionDraftBridge.ToMission"/>;
/// the preset while the mock has not been opened, because a program nobody has touched is the shipped one.
/// </param>
/// <param name="ProgramOpen">The active focus view is Programs and it is showing Archive Retrieval.</param>
/// <param name="OpenProgram">Selects the program with the given key in Programs and brings that view up.</param>
/// <param name="TickPhasePermille">
/// <see cref="SimulationDriver.TickPhase"/> in permille, rounded down to 0..999, for
/// <see cref="TripClock.Of"/>. Zero while paused, so a paused trip is drawn at the kernel's exact
/// tick. The float stops at the port: the overlay and the trip clock see only the integer.
/// </param>
/// <param name="RunTrip">
/// Sets the vessel running at <see cref="MissionPace.DemoSpeed"/>, from a pause too. The overlay
/// calls it once per trip, as the trip first comes on screen, because an animation over a still
/// vessel is a still screen (D11); afterwards the speed is the presenter's.
/// </param>
public sealed record DemoPorts(
    Func<MissionProgram> Program,
    Func<bool> ProgramOpen,
    Action<string> OpenProgram,
    Func<int> TickPhasePermille,
    Action RunTrip);
