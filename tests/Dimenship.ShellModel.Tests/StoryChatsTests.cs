using Dimenship.Shell;
using Dimenship.ShellModel.Story;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The three chats with Mara, word for word as <c>docs/design/story.md</c> has them, so a change of a word starts there
/// and fails here until both are changed.
/// </summary>
public class StoryChatsTests
{
    private static (string, string)[] Lines(StoryChat chat) =>
        chat.Lines.Select(l => (l.Who, l.Words)).ToArray();

    [Test]
    public void TheLawyer_EndsByAskingWhySheShouldTrustHim()
    {
        Assert.That(Lines(StoryChats.Lawyer), Is.EqualTo(new[]
        {
            ("ME", "I didn't kill Varn."),
            ("MARA", "Everyone says that. The records say you did, and they close the case at dawn."),
            ("ME", "The records are forged."),
            ("MARA", "There's a clip: you holding the stairwell door for a cleaner, Ruta Lind, in the corridor outside his lab, 02:14. Nobody even took her statement."),
            ("ME", "I was never in that corridor."),
            ("MARA", "Why should I trust you?"),
        }));
    }

    [Test]
    public void TheAnswer_IsThatSheWillAskTheCleaner_WithoutGivingTheAnswerAway()
    {
        Assert.That(Lines(StoryChats.Answer), Is.EqualTo(new[]
        {
            ("ME", "That corridor, that night. She's alone in it, and she props the door open herself."),
            ("MARA", "That's no evidence. A door can open differently in another world. But I can ask her how she got her cart through."),
        }));
    }

    [Test]
    public void TheReply_TakesTheCase_AndSetsTheHearing()
    {
        Assert.That(Lines(StoryChats.Reply), Is.EqualTo(new[]
        {
            ("MARA", "I asked Ruta how she got her cart through that door. She jammed it with her mop, because nobody was there to hold it. She broke the handle doing it."),
            ("MARA", "She'll be a witness for the defense. I'm taking your case. The first hearing is in one day."),
            ("MARA", "Use that day well. The longer you wait, the further behind that night falls, and strata that far back are harder to reach."),
        }));
    }

    [Test]
    public void EveryChat_IsHeadedAsHers_AndStaysAsLongAsItTakesToRead()
    {
        foreach (var chat in new[] { StoryChats.Lawyer, StoryChats.Answer, StoryChats.Reply })
        {
            Assert.That(chat.Kicker, Is.EqualTo("A MESSAGE FROM HOME"));
            Assert.That(chat.Title, Is.EqualTo("MARA QUELL \u00b7 HOME"));
            Assert.That(chat.Art, Is.EqualTo("lawyer"));
            Assert.That(chat.HoldsMs, Is.EqualTo(chat.Lines.Select(l => ChatPace.HoldMs(l.Words.Length))));
        }
    }
}
