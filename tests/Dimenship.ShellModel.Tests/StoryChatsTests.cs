using Dimenship.Shell;
using Dimenship.ShellModel.Story;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The three chats with Mara, word for word as <c>docs/Story v0.1.md</c> has them, so a change of a word starts there
/// and fails here until both are changed.
/// </summary>
public class StoryChatsTests
{
    private static (string, string, string)[] Lines(StoryChat chat) =>
        chat.Lines.Select(l => (l.Who, l.Words, l.HomeTime)).ToArray();

    [Test]
    public void TheLawyer_EndsByAskingWhySheShouldTrustHim()
    {
        Assert.That(Lines(StoryChats.Lawyer), Is.EqualTo(new[]
        {
            ("ME", "I didn't kill Varn.", "22:10"),
            ("MARA", "Everyone says that. The records say you did, and they close the case at dawn.", "22:11"),
            ("ME", "The records are forged.", "22:12"),
            ("MARA", "There's a clip: you and a cleaner, in the corridor outside his lab, 02:14.", "22:13"),
            ("ME", "I was never in that corridor.", "22:14"),
            ("MARA", "Why should I trust you?", "22:15"),
        }));
    }

    [Test]
    public void TheAnswer_IsThatSheWillAskTheCleaner()
    {
        Assert.That(Lines(StoryChats.Answer), Is.EqualTo(new[]
        {
            ("ME", "That corridor, that night. She's alone in it.", "22:40"),
            ("MARA", "That's no evidence. But I can ask her.", "22:41"),
        }));
    }

    [Test]
    public void TheReply_TakesTheCase_AndSetsTheHearing()
    {
        Assert.That(Lines(StoryChats.Reply), Is.EqualTo(new[]
        {
            ("MARA", "Her name is Ruta Lind. She remembers that corridor, and she was alone in it. She'll be a witness for the defense.", "23:50"),
            ("MARA", "I'm taking your case. The first hearing is in one day.", "23:51"),
            ("MARA", "Use that day well. The longer you wait, the further behind that night falls, and strata that far back are harder to reach.", "23:52"),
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
