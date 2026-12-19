using Dimenship.Shell;

namespace Dimenship.ShellModel.Story;

/// <summary>
/// One message: who says it, its words, and the time at home it was sent. Home time and never the ship's, because the
/// status bar shows the ship's clock beside the chat and that clock has not moved between two messages; it also shows
/// the evening running toward the dawn the case closes at.
/// </summary>
public sealed record ChatLine(string Who, string Words, string HomeTime);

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
/// publisher and a player with two different Maras. The words are the story's, from <c>docs/Story v0.1.md</c>, where a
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
        new ChatLine(Me, "I didn't kill Varn.", "22:10"),
        new ChatLine(Mara, "Everyone says that. The records say you did, and they close the case at dawn.", "22:11"),
        new ChatLine(Me, "The records are forged.", "22:12"),
        new ChatLine(Mara, "There's a clip: you and a cleaner, in the corridor outside his lab, 02:14.", "22:13"),
        new ChatLine(Me, "I was never in that corridor.", "22:14"),
        new ChatLine(Mara, "Why should I trust you?", "22:15"));

    /// <summary>What she says to the recording: not evidence, but a question she can ask.</summary>
    public static StoryChat Answer { get; } = FromMara(
        new ChatLine(Me, "That corridor, that night. She's alone in it.", "22:40"),
        new ChatLine(Mara, "That's no evidence. But I can ask her.", "22:41"));

    /// <summary>Her reply once the cleaner has answered, which the demo ends on: she takes the case.</summary>
    public static StoryChat Reply { get; } = FromMara(
        new ChatLine(Mara, "Her name is Ruta Lind. She remembers that corridor, and she was alone in it. She'll be a witness for the defense.", "23:50"),
        new ChatLine(Mara, "I'm taking your case. The first hearing is in one day.", "23:51"),
        new ChatLine(Mara, "Use that day well. The longer you wait, the further behind that night falls, and strata that far back are harder to reach.", "23:52"));

    private static StoryChat FromMara(params ChatLine[] lines) =>
        new("A MESSAGE FROM HOME", "MARA QUELL \u00b7 HOME", "lawyer", lines);
}
