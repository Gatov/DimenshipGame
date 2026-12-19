using System.Collections.Generic;
using Dimenship.ShellModel.Demo;

namespace Dimenship.Ui;

/// <summary>
/// The Evidence Bot's programs, which are one: Corridor Watch. No facility runs it and the kernel does not know
/// it. What a facility runs is the vessel's own (<c>WorldSnapshot.Programs</c>).
/// </summary>
public static class ProgramLibrary
{
    public static List<ProgramDraft> Create() => new()
    {
        CorridorWatchProgram(CorridorWatch.Preset),
    };

    /// <summary>
    /// The evidence bot's plan for the Native Strata · a day behind, which the demo hands the
    /// presenter. It is built from <see cref="CorridorWatch.Preset"/>
    /// rather than written out again here, so the draft the player edits and the program the
    /// resolver walks begin as one and the same program and cannot drift apart. Its two rules are
    /// what the bot is for (target the nearest objective, which its Evidence Collector then walks
    /// into reach of and records) and when it comes home, and neither reads a hostile.
    /// <para>
    /// It takes the program as a parameter, and is public, so the presenter kit can put a
    /// checkpoint's program (the fixed one, at the beats after the fix) in this entry's place with
    /// the same name, scope and key the library gives the preset. A second builder for that entry
    /// would be a second place for the two to drift.
    /// </para>
    /// </summary>
    public static ProgramDraft CorridorWatchProgram(MissionProgram program)
    {
        var draft = MissionDraftBridge.ToDraft(
            program,
            name: "Corridor Watch",
            description: "The evidence bot's plan for the Native Strata · a day behind.",
            scope: "Evidence Bot",
            key: CorridorWatch.Key);

        draft.Tier = "Basic";
        draft.Reliability = "Untested";
        draft.Version = "v1.0";
        return draft;
    }
}
