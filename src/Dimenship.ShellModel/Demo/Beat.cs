using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// What the director shows an objective or a jump: the snapshot, the mission program as it stands
/// in the Programs view, whether that view is on screen, and the director's own record of which
/// watch trips it has judged. The program and the open flag are shell state the kernel does not
/// have, which is why an objective can no longer be a function of the snapshot alone: "program the
/// bot" is a thing the player does in a view, and the world cannot see it until the craft is sent.
/// </summary>
/// <param name="Debriefed">The trips the director has already judged, so a fix is judged on the next trip and never on a stale one.</param>
/// <param name="LastDebrief">The latest judgement, or null before the first.</param>
/// <param name="LeadSubmittedAt">The tick the lead went to Mara (<see cref="Beat.SubmitsLead"/>), or null before it did. Her reply is timed from it.</param>
public sealed record DemoState(
    WorldSnapshot Snapshot,
    MissionProgram Program,
    bool ProgramOpen,
    IReadOnlySet<MissionId> Debriefed,
    DebriefRecord? LastDebrief,
    long? LeadSubmittedAt = null);

/// <summary>
/// One thing the player is asked to do, and the reading that says it is done. The predicate takes
/// a <see cref="DemoState"/>, so an objective ticks itself from what the kernel reports and what
/// the shell shows, and never from a button the player presses to say so. A checklist the player
/// ticks by hand is a checklist that can disagree with the vessel, and one that lies about
/// progress is worse than none.
/// <para>
/// A <paramref name="Suggested"/> objective ticks like any other and never holds the beat back: the
/// director moves on when every objective that is not suggested is ticked. It is how the wait for
/// Mara's reply offers work worth doing without making her timing wait on it (the 2026-12-14 demo
/// design, Decision 6). A beat that waited on a suggestion would turn the wait into a checklist,
/// and the point that the lawyer keeps her own time would be lost.
/// </para>
/// </summary>
public sealed record Objective(string Text, Func<DemoState, bool> Done, bool Suggested = false);

/// <summary>
/// What the debrief judges: the site whose trips it watches, and the stand-in that resolves a
/// program into an outcome. The resolver is handed in rather than named here so the director
/// stays the durable part (D5) and only the demo knows there is a corridor.
/// </summary>
public sealed record DebriefSource(StratumId Site, Func<MissionProgram, MissionOutcome> Resolve);

/// <summary>
/// One judged trip. <paramref name="Attempt"/> counts debriefs from 1 and
/// <paramref name="Failures"/> the ones so far (this one included) that were not recorded; the
/// fix hint is offered from the second failure, so a presenter who gets it right first or second
/// time is never nagged.
/// </summary>
public sealed record DebriefRecord(MissionId Mission, MissionOutcome Outcome, int Attempt, int Failures);

/// <summary>
/// How a beat is spent. A <see cref="Plate"/> is read and acknowledged, with nothing to do. A
/// <see cref="Directive"/> asks something of the vessel and is tracked until its objectives are
/// done. A <see cref="Debrief"/> is read like a plate, but the director first judges the latest
/// watch trip as it is entered. Members are appended, never inserted.
/// </summary>
public enum BeatKind { Plate, Directive, Debrief }

/// <summary>
/// One step of a guided sequence: what the screen says and what it asks. Everything the player
/// reads is authored data, and the director never inspects the words, so a rewrite of the text
/// cannot change how the sequence runs. <see cref="Hint"/> is held back until asked for, and is optional,
/// saying so by being null rather than empty.
/// <para>
/// <see cref="Art"/> names the line art a plate or briefing draws, as paths relative to
/// <c>res://assets/</c>, in the order they are drawn, and is empty for a beat that shows none (the
/// debrief). A plate pairs art <c>i</c> with sentence <c>i</c> of <see cref="Body"/>, so the intro's
/// four sentences have four drawings. The director never reads a path, so a redrawn plate cannot
/// change how the sequence runs; a path that names no file is caught by a test, not by a plate that
/// draws an empty frame in front of an audience.
/// </para>
/// <para>
/// <see cref="Next"/> names the beat to go to after this one (null, or a null result, means the
/// following beat), which is what lets the demo loop through a fix without a second director.
/// <see cref="OpensProgram"/> is a program key the overlay opens in the Programs view on
/// acknowledge; the director does nothing with it. <see cref="RecordsFlag"/> is a story flag recorded
/// through the kernel's <c>RecordStoryFlag</c> on the acknowledge that closes the beat's briefing or
/// plate, by the overlay and by <c>DemoPlaythrough</c> alike, and the director does nothing with it
/// either. Only the lawyer's plate carries one: Campaign has the story's locks on, and her request is
/// what opens the Native Strata a day behind.
/// </para>
/// <para>
/// <see cref="CloseText"/> is the words on a plate's close button, null for <c>CONTINUE</c>; the lead
/// plate's is <c>SUBMIT TO MARA</c>, because what the press means is a confirmation of what the
/// mission made certain, and the button should say so. <see cref="SubmitsLead"/> marks the beat whose
/// acknowledge sends the lead to Mara: the director remembers the tick, and her reply is timed from
/// it. The director reads that flag and never the button's words.
/// </para>
/// </summary>
public sealed record Beat(
    string Id,
    BeatKind Kind,
    string Kicker,
    string Title,
    IReadOnlyList<string> Body,
    IReadOnlyList<Objective> Objectives,
    string? Hint,
    IReadOnlyList<string> Art,
    Func<DemoState, string?>? Next = null,
    string? OpensProgram = null,
    string? RecordsFlag = null,
    string? CloseText = null,
    bool SubmitsLead = false)
{
    /// <summary>
    /// The flag this beat's acknowledge records, or null when it records none or the world already
    /// holds it. The overlay and the playthrough both ask this, so neither records twice: a second
    /// <c>RecordStoryFlag</c> is a refusal, which the shell would log and the playthrough would fail on.
    /// A world already holding it is reachable, by a jump back to the lawyer from a later checkpoint
    /// that the presenter acknowledges again.
    /// </summary>
    public string? FlagToRecord(WorldSnapshot snapshot) =>
        RecordsFlag is { } flag && !snapshot.StoryFlags.Contains(flag) ? flag : null;
}
