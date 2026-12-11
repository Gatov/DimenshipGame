using System;
using Dimenship.ShellModel.Demo;

namespace Dimenship.Ui;

/// <summary>
/// What the demo overlay may ask of the shell beyond a snapshot: the Programs mock's current
/// Archive Retrieval, whether that program is on screen, and a way to put it there. The overlay
/// takes these as delegates rather than reaching for <see cref="ShellContext"/> and the layout
/// itself, so it still knows nothing of how the shell is laid out, and so a director that watches
/// the program read it through one seam. It reads shell state and opens a view; it changes no world.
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
public sealed record DemoPorts(
    Func<MissionProgram> Program,
    Func<bool> ProgramOpen,
    Action<string> OpenProgram);
