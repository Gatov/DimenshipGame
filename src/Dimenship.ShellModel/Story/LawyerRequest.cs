using Dimenship.Core.Simulation;
using Dimenship.Core.State;

namespace Dimenship.ShellModel.Story;

/// <summary>
/// When the lawyer's chat (<see cref="StoryChats.Lawyer"/>) is due, and how a site the story still holds back is worded (launch
/// holoscreen spec, step C). The kernel never decides when a story beat happens; it only remembers
/// that one did, through <see cref="RecordStoryFlag"/>. This is the shell's side of that split: a
/// pure reading of the snapshot that says the beat has come, which the shell answers by playing the
/// chat and recording <see cref="Flag"/>.
/// <para>
/// It holds nothing and reads no clock, so a save made before the flag loads with the chat still
/// due and one made after loads with it spent, by the world's flags alone, and nothing about "the
/// chat was seen" has to be kept a second way.
/// </para>
/// </summary>
public static class LawyerRequest
{
    /// <summary>
    /// The story flag the lawyer's request records: the Native Strata · a day behind's <c>unlock</c> in
    /// <c>strata.json</c>. Carried as a string because this project names no content tree; a rename
    /// in content fails <c>TheFlagTheShellRecords_IsTheOneTheDayBehindWaitsFor</c>.
    /// </summary>
    public const string Flag = "lawyer_request";

    /// <summary>
    /// The tag on the launch holoscreen of what the story keeps closed, a mission type or a site. One held for want of good
    /// coordinates carries <see cref="Dimenship.ShellModel.Computing.ScanWords.NoCoordinates"/>, or the player would wait for a request that is not coming.
    /// </summary>
    public const string Awaiting = "AWAITING A REQUEST";

    /// <summary>
    /// True once the lawyer's chat should play: the campaign honours story locks, the flag is not
    /// yet recorded, and some mining trip has been <see cref="MissionPhase.Delivered"/>. A trip
    /// cancelled while preparing never flew and does not count. In Sandbox
    /// (<see cref="WorldSnapshot.StoryLocks"/> false) it is never due, so the chat never plays there.
    /// </summary>
    public static bool Due(WorldSnapshot snapshot) =>
        snapshot.StoryLocks
        && !snapshot.StoryFlags.Contains(Flag)
        && snapshot.Missions.Any(m => m.Kind == MissionKind.Mining && m.Phase == MissionPhase.Delivered);

    /// <summary>
    /// Why a site waiting for <paramref name="flag"/> is closed, in the player's words: the lawyer
    /// for her own flag, and the story in general for any other, so a flag added to content later
    /// is worded at once and never shown as its id.
    /// </summary>
    public static string Reason(string flag) =>
        flag == Flag ? "Opens when the lawyer asks for evidence." : "Opens later in the story.";
}
