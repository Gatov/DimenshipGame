using System;
using Dimenship.Core.Simulation;
using Dimenship.ShellModel.Demo;
using Dimenship.ShellModel.Missions;

namespace Dimenship.Ui;

/// <summary>
/// What the demo overlay may read or change outside itself: the speed a trip runs
/// at, whether the Missions panel is showing a trip, which trip it features, and how tall the
/// console stands. The overlay
/// takes these as delegates rather than reaching for <see cref="ShellContext"/>, the layout or the
/// <see cref="SimulationDriver"/> itself, so it still knows nothing of how the shell is built, and every reach it makes past a
/// snapshot goes through one seam. It changes no world: setting the speed and
/// raising the console are the shell's, not the kernel's.
/// </summary>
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
/// True raises the console, so the audience sees the trip's scene large: to <see cref="DemoHost.StageConsolePermille"/> of the
/// window over the base graph, and to <see cref="DemoHost.RaisedConsolePermille"/> beside any other view; false puts back the height it replaced (mission monitor
/// spec, Decision 9). Saved nowhere, as nothing in a demo shell is, and a second call with the same
/// value changes nothing while the view is the same, so the overlay asks every frame and need not count its own calls.
/// </param>
/// <param name="ReplayShown">
/// The console is showing the Missions panel with a trip played again in it (<see cref="MissionMonitorPanel.ReplayShown"/>). The demo
/// explains a lost fight on its replay, whose lanes leave the picture a strip at the console's everyday height.
/// </param>
/// <param name="FeatureTrip">
/// Features the given Launch Pad's feed in the Missions panel, as a selection of that pad does
/// (<see cref="MissionMonitorPanel.Feature"/>). The overlay calls it with the raise, once per trip,
/// so the trip the console is raised for is the one on screen whatever the presenter featured
/// before: the monitor's own rule keeps a launch a card while the player has chosen the log, and
/// the demo must not depend on which card the presenter last pressed. Nothing happens while the
/// console shows another panel, because a panel not mounted has nothing to feature.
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
/// some (<see cref="Beat.RecordsFlags"/>: the lawyer's chat, whose request opens the day-behind site in
/// Campaign, and the beats that ask for the scan and the first fight). A refusal is the shell's to report; the overlay moves on either way, as a press does.
/// </param>
/// <param name="ProgramsShown">
/// Whether the centre view is the Programs screen, whose top-right corner holds the blocks. The tracker stands in that
/// corner of every other view while the side column is hidden, and there it would cover the block the lesson asks for.
/// </param>
/// <param name="Facts">
/// What only the shell can say of the player's doings (<see cref="PublisherDemo.Facts"/>): whether an evidence bot has
/// its camera, whether a crew's replay was asked why, and whether the miners' lesson was tried in a simulation. A
/// reading and not a snapshot's, because a draft, a pick on a replay and a simulation are the shell's and no world
/// knows them.
/// </param>
/// <param name="OpenScreen">
/// Takes the player to where a directive's step is done, by the commands every other way there uses. The overlay calls it only
/// while the directive is tracked: under a briefing the shell's screens are not for use.
/// </param>
public sealed record DemoPorts(
    Action RunTrip,
    Func<bool> TripFeatured,
    Action<bool> RaiseConsole,
    Func<bool> ReplayShown,
    Action<ExecutorId> FeatureTrip,
    Action MakeWay,
    Action<string> RecordStoryFlag,
    Func<bool> ProgramsShown,
    Func<ShellFacts> Facts,
    Action<StepScreen> OpenScreen);
