using System;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;

namespace Dimenship.Ui;

/// <summary>
/// What the demo overlay may read or change outside itself: the Programs mock's current Archive
/// Retrieval, whether that program is on screen and a way to put it there, the speed a trip runs
/// at, whether the Missions panel is showing a trip, which trip it features, and how tall the
/// console stands. The overlay
/// takes these as delegates rather than reaching for <see cref="ShellContext"/>, the layout or the
/// <see cref="SimulationDriver"/> itself, so it still knows nothing of how the shell is built, and every reach it makes past a
/// snapshot goes through one seam. It changes no world: opening a view, setting the speed and
/// raising the console are the shell's, not the kernel's.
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
/// <param name="RunTrip">
/// Sets the vessel running at <see cref="MissionPace.DemoSpeed"/>, from a pause too. The overlay
/// calls it once per trip, as the trip first comes on screen, because an animation over a still
/// vessel is a still screen (D11); afterwards the speed is the presenter's.
/// </param>
/// <param name="TripFeatured">
/// The console is showing the Missions panel and its featured feed is a pad's trip under way
/// (<see cref="MissionMonitorPanel.FeaturedTrip"/>): the trip is on screen. False while the console
/// is collapsed or shows another panel, because then nobody is watching the craft, and the
/// rehearsal's still-screen rule (<see cref="DemoGlance.TripShown"/>) must not credit a trip the
/// audience cannot see as the game moving.
/// </param>
/// <param name="RaiseConsole">
/// True raises the console to <see cref="ShellRoot.RaisedConsolePermille"/> of the window, so the
/// audience sees the trip's scene large; false puts back the height it replaced (mission monitor
/// spec, Decision 9). Saved nowhere, as nothing in a demo shell is, and a second call with the same
/// value changes nothing, so the overlay need not count its own calls.
/// </param>
/// <param name="FeatureTrip">
/// Features the given Launch Pad's feed in the Missions panel, as a selection of that pad does
/// (<see cref="MissionMonitorPanel.Feature"/>). The overlay calls it with the raise, once per trip,
/// so the trip the console is raised for is the one on screen whatever the presenter featured
/// before: the monitor's own rule keeps a launch a card while the player has chosen the log, and
/// the demo must not depend on which card the presenter last pressed. Nothing happens while the
/// console shows another panel, because a panel not mounted has nothing to feature.
/// </param>
/// <param name="KeysHeldElsewhere">
/// Whether something other than this overlay holds the shell's accelerators: the settings menu, the
/// campaign intro or the launch holoscreen. The overlay's release writes it rather than false, because
/// <see cref="ShellActions.Suspended"/> is one flag with several writers, and a briefing acknowledged
/// while the holoscreen is open over it would otherwise hand Space back to a vessel the player cannot
/// see. It leaves the overlay's own hold out, or the overlay's release would always find itself.
/// </param>
/// <param name="MakeWay">
/// Closes what the shell has open that a briefing or plate would otherwise come up under: the launch
/// holoscreen, through its own close, so the keys it held are handed on as every close hands them
/// (Ruling F-3). The overlay calls it as it starts holding input, and never learns what was open: a
/// beat that completes while the player has LAUNCH up (a bot assembling under it) once raised its
/// briefing beneath the screen, where the presenter could not read it and Space did nothing.
/// </param>
/// <param name="RecordStoryFlag">
/// Records a story flag through the shell's one command path, on the acknowledge of a beat that names
/// one (<see cref="Beat.RecordsFlag"/>: the lawyer's plate, whose request opens the Archive in
/// Campaign). A refusal is the shell's to report; the overlay moves on either way, as a press does.
/// </param>
public sealed record DemoPorts(
    Func<MissionProgram> Program,
    Func<bool> ProgramOpen,
    Action<string> OpenProgram,
    Action RunTrip,
    Func<bool> TripFeatured,
    Action<bool> RaiseConsole,
    Action<ExecutorId> FeatureTrip,
    Func<bool> KeysHeldElsewhere,
    Action MakeWay,
    Action<string> RecordStoryFlag);
