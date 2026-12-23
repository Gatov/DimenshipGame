using Dimenship.Shell;

namespace Dimenship.ShellModel.Story;

/// <summary>
/// One message: who says it and its words. It carries no time. Home stamps were shown until 2026-12-22, and at the
/// story's 1:30 they could not agree with the ship: seventy home minutes between her answer and her reply are a day and a
/// half aboard, which the demo plays in eight ship minutes, and a lawyer's chat stamped the evening after the murder put
/// 02:14 in a stratum a day behind well past her dawn. The words carry the clock instead (dawn, one day, the night
/// falling further behind), and the story document keeps the times the scenes are meant at.
/// </summary>
public sealed record ChatLine(string Who, string Words);

/// <summary>
/// An exchange with somebody at home, which plays by itself and is watched (demo wins Mara over spec, Decision 4).
/// <paramref name="Kicker"/> heads the glass it is shown on outside the demo, as an intro's does; the demo's own plate
/// draws the title alone. <paramref name="Art"/> is a drawing's name and not a path (<see cref="StoryArt.PathOf"/>).
/// <para>
/// It is not a <c>ScenarioIntro</c>, whose paragraphs have no speaker and no time, and it is the player's to read and
/// never to answer: there is no choice in it, so nothing it says can be missed or got wrong.
/// </para>
/// </summary>
public sealed record StoryChat(string Kicker, string Title, string Art, IReadOnlyList<ChatLine> Lines)
{
    /// <summary>How long each message stays before the next one comes (<see cref="ChatPace"/>), message by message.</summary>
    public IReadOnlyList<int> HoldsMs { get; } = Lines.Select(line => ChatPace.HoldMs(line.Words.Length)).ToArray();
}

/// <summary>
/// The chats with Mara Quell, written once. The lawyer's is shown in two places, the demo's <c>lawyer</c> beat and the
/// glass a campaign with story locks opens once its first mining trip is home (with the Vessel menu's <i>Lawyer's
/// request</i>, which shows it again), and both read it from here: a copy in each would let a rewrite of one leave a
/// publisher and a player with two different Maras. The words are the story's, from <c>docs/design/story.md</c>, where a
/// change to them starts.
/// </summary>
public static class StoryChats
{
    /// <summary>The player, as a chat names them. The story gives them no name and no gender.</summary>
    public const string Me = "ME";

    public const string Mara = "MARA";

    /// <summary>
    /// Mara's doubt, which is what the evidence mission answers. Acknowledging it is what opens the Native Strata · a day
    /// behind in a campaign with story locks (<see cref="LawyerRequest"/>).
    /// </summary>
    public static StoryChat Lawyer { get; } = FromMara(
        new ChatLine(Me, "I didn't kill Varn."),
        new ChatLine(Mara, "Everyone says that. The records say you did, and they close the case at dawn."),
        new ChatLine(Me, "The records are forged."),
        new ChatLine(Mara, "There's a clip: you holding the stairwell door for a cleaner, Ruta Lind, in the corridor outside his lab, 02:14. Nobody even took her statement."),
        new ChatLine(Me, "I was never in that corridor."),
        new ChatLine(Mara, "Why should I trust you?"));

    /// <summary>
    /// What she says to the recording: not evidence, but a question she can ask, and one that does not give the answer
    /// away. She asks how Ruta got her cart through, never whether anyone was with her.
    /// </summary>
    public static StoryChat Answer { get; } = FromMara(
        new ChatLine(Me, "That corridor, that night. She's alone in it, and she props the door open herself."),
        new ChatLine(Mara, "That's no evidence. A door can open differently in another world. But I can ask her how she got her cart through."));

    /// <summary>Her reply once the cleaner has answered, which the demo ends on: she takes the case.</summary>
    public static StoryChat Reply { get; } = FromMara(
        new ChatLine(Mara, "I asked Ruta how she got her cart through that door. She jammed it with her mop, because nobody was there to hold it. She broke the handle doing it."),
        new ChatLine(Mara, "She'll be a witness for the defense. I'm taking your case. The first hearing is in one day."),
        new ChatLine(Mara, "Use that day well. The longer you wait, the further behind that night falls, and strata that far back are harder to reach."));

    private static StoryChat FromMara(params ChatLine[] lines) =>
        new("A MESSAGE FROM HOME", "MARA QUELL \u00b7 HOME", "lawyer", lines);
}
