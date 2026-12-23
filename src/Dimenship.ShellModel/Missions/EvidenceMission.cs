namespace Dimenship.ShellModel.Missions;

/// <summary>
/// What the game says of an evidence bot's mission, in the two places it says it: the Programs view and the launch
/// screen (demo wins Mara over spec, Decision 1). The mission is pre-coded and the player writes none of it, so this
/// sentence is all there is to show; one constant, so the two places cannot come to say different things. What the
/// uploaded mission does is <c>DemoTimelines.DayBehind</c>.
/// </summary>
public static class EvidenceMission
{
    public const string Uploaded = "MISSION IS UPLOADED";
}
