using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.State;
using Dimenship.ShellModel.Story;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// What only the shell can say of the player's doings, read by the caller and handed to the director with the snapshot
/// (demo shows why spec, Decision 3). No snapshot holds any of them: a camera may be only in the draft on
/// the Robotics screen, a replay changes nothing of the world, and of a simulation the kernel knows that one is open and not what it
/// flew. <c>default</c> is nothing done.
/// <para>
/// One value and not a parameter a fact, so a caller that reads them hands all of them or none: the overlay, the
/// fast-forward and the playthrough each ask the director, and one that forgot a flag would tick a line the others do not.
/// Each must last once it holds, as any objective's reading must, which is the caller's to see to
/// (<see cref="PublisherDemo.Facts"/>).
/// </para>
/// </summary>
/// <param name="CameraFitted">Whether an evidence bot has its camera, drawn, ordered or made (<see cref="PublisherDemo.CameraFitted"/>).</param>
/// <param name="HoverEngineFitted">Whether one has its hover engine, the same three ways (<see cref="PublisherDemo.HoverEngineFitted"/>).</param>
/// <param name="CamouflageFitted">Whether one has its camouflage, the same three ways (<see cref="PublisherDemo.CamouflageFitted"/>).</param>
/// <param name="AskedWhy">Whether a bot was picked on the replay of a trip a crew flew (<c>MissionMonitorModel.AskedACrewWhy</c>).</param>
/// <param name="TriedLesson">Whether a simulation was run whose every copy flew the miners' lesson (<see cref="PublisherDemo.TriesTheLesson"/>).</param>
/// <param name="AskedFightWhy">Whether a lane was picked on the replay of a fight (<c>MissionMonitorModel.AskedAFightWhy</c>).</param>
/// <param name="TriedFight">Whether twenty swarms were fought by copies that all stay in the fight (<see cref="PublisherDemo.TriesTheFight"/>).</param>
public readonly record struct ShellFacts(
    bool CameraFitted = false, bool HoverEngineFitted = false, bool CamouflageFitted = false, bool AskedWhy = false, bool TriedLesson = false,
    bool AskedFightWhy = false, bool TriedFight = false);

/// <summary>
/// What the director shows an objective: the snapshot, and the things the kernel cannot say,
/// when the lead went to Mara and what the shell alone knows the player did (<see cref="ShellFacts"/>).
/// It once carried the program on screen and the trips a debrief had judged too. An evidence mission is uploaded with the bot now, so
/// nothing else the player does outside the vessel decides a beat.
/// </summary>
/// <param name="LeadSubmittedAt">The tick the lead went to Mara (<see cref="Beat.SubmitsLead"/>), or null before it did. Her reply is timed from it.</param>
/// <param name="Facts">The shell's facts. The caller's to read, because no snapshot knows them.</param>
public sealed record DemoState(WorldSnapshot Snapshot, long? LeadSubmittedAt = null, ShellFacts Facts = default)
{
    /// <summary>Whether an evidence bot has its camera (<see cref="ShellFacts.CameraFitted"/>), so the evidence beat's line reads as it is said.</summary>
    public bool CameraFitted => Facts.CameraFitted;
}

/// <summary>
/// One thing the player is asked to do, and the reading that says it is done. The predicate takes
/// a <see cref="DemoState"/>, so an objective ticks itself from what the kernel reports and what
/// the shell shows, and never from a button the player presses to say so. A checklist the player
/// ticks by hand is a checklist that can disagree with the vessel, and one that lies about
/// progress is worse than none.
/// <para>
/// A <paramref name="Suggested"/> objective ticks like any other and never holds the beat back: the
/// director moves on when every objective that is not suggested is ticked. It was how the wait for
/// Mara's reply offered work worth doing (the 2026-12-14 demo design, Decision 6), until that work became the miners'
/// lesson, which has to be done to be learnt. The two lessons on a bot's program have two each: a tool they offer, the trip's replay or a
/// simulation, is suggested, where the lesson itself is required.
/// </para>
/// <para>
/// An <paramref name="Awaited"/> objective comes on the story's own clock and not from anything the player does: Mara's
/// reply. Fast-forward runs toward it with nothing under way aboard (<see cref="DemoDirector.ReplyPending"/>), which it
/// must not do for a step that waits on the player, since that press would run an hour past them.
/// </para>
/// <para>
/// <paramref name="Hint"/> says how the step is done, and stands under it while the player works
/// (<see cref="Beat.HintedObjectives"/>). <see cref="Beat.Hint"/> cannot do that: it is the briefing's, and goes
/// with it, so a player asked to write a program would have lost the words before the screen they speak of was open.
/// </para>
/// <para>
/// <paramref name="Screen"/> is where the step is done, and null for one that is only waited for. It is the step's and not
/// the beat's, because one directive sends the player to Robotics for a bot and then to the pad to launch it.
/// </para>
/// </summary>
public sealed record Objective(
    string Text, Func<DemoState, bool> Done, bool Suggested = false, string? Hint = null, bool Awaited = false, StepScreen? Screen = null);

/// <summary>The screens a directive's step can be done on.</summary>
public enum StepScreenKind { LaunchPad, Robotics, Programs, CentralComputing }

/// <summary>
/// Where a step is done, for the button that takes the player there. Programs opens on <paramref name="Facility"/> or on
/// the bots of <paramref name="Purpose"/>: opened on whatever was last looked at, it would show the player another
/// machine's program under a directive about this one. The others need neither: a vessel has one computer, and which Launch Pad is
/// <see cref="Dimenship.ShellModel.Launch.LaunchPadChoice"/>'s to say.
/// </summary>
public sealed record StepScreen(StepScreenKind Kind, ExecutorId? Facility = null, PurposeId? Purpose = null);

/// <summary>
/// How a beat is spent. A <see cref="Plate"/> is read and acknowledged, with nothing to do, and a <see cref="Chat"/> is
/// watched and acknowledged the same way; the two differ only in how they are drawn, which the director never asks. A
/// <see cref="Directive"/> asks something of the vessel and is tracked until its objectives are done.
/// </summary>
public enum BeatKind { Plate, Directive, Chat }

/// <summary>
/// A briefing for a world the beat's own words are untrue of. It reads the snapshot and nothing else, so a briefing jumped to by a checkpoint says what it
/// would have said there.
/// </summary>
public sealed record BodyWhen(Func<WorldSnapshot, bool> Holds, IReadOnlyList<string> Body);

/// <summary>
/// One step of a guided sequence: what the screen says and what it asks. Everything the player
/// reads is authored data, and the director never inspects the words, so a rewrite of the text
/// cannot change how the sequence runs. <see cref="Hint"/> is held back until asked for, and is optional,
/// saying so by being null rather than empty.
/// <para>
/// <see cref="Art"/> names the line art a plate or briefing draws, as paths relative to
/// <c>res://assets/</c>, in the order they are drawn. A plate pairs art <c>i</c> with sentence <c>i</c> of <see cref="Body"/>, so the intro's
/// four sentences have four drawings. The director never reads a path, so a redrawn plate cannot
/// change how the sequence runs; a path that names no file is caught by a test, not by a plate that
/// draws an empty frame in front of an audience.
/// </para>
/// <para>
/// <see cref="RecordsFlags"/> are the story flags recorded through the kernel's <c>RecordStoryFlag</c> on
/// the acknowledge that closes the beat's briefing or
/// plate, by the overlay and by <c>DemoPlaythrough</c> alike, and the director does nothing with
/// them. Campaign has the story's locks on, and a beat carries the flags of what it asks for next: the lawyer's chat
/// opens the Native Strata a day behind, and the wait for Mara's reply opens the scan for a site and the first fight, which it asks for at once.
/// </para>
/// <para>
/// <see cref="CloseText"/> is the words on a plate's close button, null for <c>CONTINUE</c>; the lead
/// plate's is <c>SUBMIT TO MARA</c>, because what the press means is a confirmation of what the
/// mission made certain, and the button should say so. <see cref="SubmitsLead"/> marks the beat whose
/// acknowledge sends the lead to Mara: the director remembers the tick, and her reply is timed from
/// it. The director reads that flag and never the button's words.
/// </para>
/// <para>
/// <see cref="Chat"/> is what a <see cref="BeatKind.Chat"/> beat shows, and null on every other. Its words are there and
/// <see cref="Body"/> is empty, so a message is written once.
/// </para>
/// <para>
/// <see cref="OtherBodies"/> are the briefings said in place of <see cref="Body"/> where the player's own doings make it untrue: a crew that won
/// must not be told it came home with nothing. A view asks <see cref="BodyOn"/> once, as the briefing rises, so that no sentence changes under a reader.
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
    string? CloseText = null,
    bool SubmitsLead = false,
    StoryChat? Chat = null)
{
    /// <summary>The story flags its acknowledge records, in this order, and none for most.</summary>
    public IReadOnlyList<string> RecordsFlags { get; init; } = Array.Empty<string>();

    /// <summary>The briefings said in place of <see cref="Body"/>, each where its reading holds, and the first that does.</summary>
    public IReadOnlyList<BodyWhen> OtherBodies { get; init; } = Array.Empty<BodyWhen>();

    /// <summary>
    /// The flags this beat's acknowledge records, less those the world already
    /// holds. The overlay and the playthrough both ask this, so neither records twice: a second
    /// <c>RecordStoryFlag</c> is a refusal, which the shell would log and the playthrough would fail on.
    /// A world already holding one is reachable, by a jump back to the lawyer from a later checkpoint
    /// that the presenter acknowledges again.
    /// </summary>
    public IReadOnlyList<string> FlagsToRecord(WorldSnapshot snapshot) => RecordsFlags.Where(flag => !snapshot.StoryFlags.Contains(flag)).ToList();

    /// <summary>What the briefing says over this world: the first of <see cref="OtherBodies"/> that holds, else <see cref="Body"/>.</summary>
    public IReadOnlyList<string> BodyOn(WorldSnapshot snapshot) => OtherBodies.FirstOrDefault(other => other.Holds(snapshot))?.Body ?? Body;

    /// <summary>
    /// Where the player goes next: the screen of the first open step that must be done, or null when that step is only
    /// waited for or none is left. Never a later step's in its place, which would send the player past the one they are
    /// on, and never a suggested step's, since a tool on offer must not hide the way to the work the beat waits for.
    /// </summary>
    public StepScreen? ScreenFor(IReadOnlyList<bool> ticks) => NextRequired(ticks)?.Screen;

    /// <summary>
    /// The first open step that is not suggested, or null once every step that must be done is ticked, which is when the
    /// director moves on. One reading for both, so the button cannot point at a step the director no longer waits for.
    /// </summary>
    internal Objective? NextRequired(IReadOnlyList<bool> ticks)
    {
        for (var i = 0; i < Objectives.Count && i < ticks.Count; i++)
        {
            if (!ticks[i] && !Objectives[i].Suggested)
            {
                return Objectives[i];
            }
        }

        return null;
    }

    /// <summary>
    /// The objectives whose hints are shown while the beat is tracked, in the checklist's order: the first open step
    /// that is not suggested, if it has a hint, and every open suggested step that stands straight before it with no
    /// ticked step between (demo shows why spec, Decision 2). Empty once every step that must be done is ticked.
    /// <para>
    /// The step that must be done is one at a time, because the hints of later steps name controls that are not on
    /// screen yet, and never a later one in place of a step that has none, which would send the player past the step
    /// they are on. A suggested step never hides it: a tool is offered and the work is required, so a player who reads
    /// only the first hint would not learn how to do what the beat waits for. And a suggested step left open behind a
    /// ticked one has no hint, since the player has gone on without it and its words would send them back.
    /// </para>
    /// </summary>
    public IReadOnlyList<int> HintedObjectives(IReadOnlyList<bool> ticks)
    {
        var hinted = new List<int>();
        for (var i = 0; i < Objectives.Count && i < ticks.Count; i++)
        {
            if (ticks[i])
            {
                // The open suggestions gathered so far stand behind a ticked step.
                hinted.Clear();
                continue;
            }

            if (Objectives[i].Hint is not null)
            {
                hinted.Add(i);
            }

            if (!Objectives[i].Suggested)
            {
                return hinted;
            }
        }

        return Array.Empty<int>();
    }
}
