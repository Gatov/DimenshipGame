namespace Dimenship.ShellModel.Demo;

/// <summary>
/// One thing the presenter says. <paramref name="Step"/> is how the words of the autopilot's move begin that it is said on, and null for a line said as the
/// beat's glass has settled: a name of the move's own would be a second list to keep in step with the moves.
/// </summary>
public sealed record PresenterLine(string BeatId, string? Step, string Words)
{
    /// <summary>What a word takes at 150 words a minute, a calm speaker's pace to a room that hears English as a second language.</summary>
    private const long WordMs = 400;

    private const long LeastMs = 1_500;

    /// <summary>How long it takes to say.</summary>
    public long Ms => Math.Max(LeastMs, CountWords(Words) * WordMs);

    internal static int CountWords(string words) => words.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
}

/// <summary>
/// What the presenter says over the demo, in the order it is said (<c>docs/superpowers/specs/2026-12-30-pgc-demo-fights-design.md</c>). The presenter's
/// sheet holds the same words, and the subtitles of the rehearsal video are made of these, so the video never teaches a line the sheet has not.
/// <para>
/// Nothing is said over the intro, the lawyer's messages or Mara's reply: those are read, and a voice over them is one the audience has to choose against.
/// </para>
/// </summary>
public static class PresenterLines
{
    public static IReadOnlyList<PresenterLine> All { get; } = new PresenterLine[]
    {
        new("build_pad", null, "He left with the ship half built. At home every section needed cranes and weeks. Here it weighs nothing, and the machines aboard can finish it."),
        new("build_pad", "press BUILD", "I place an order. The factory makes the parts and a line carries them across. I supervise. I do not place each piece."),
        new("rift", null, "This is the loop the game stands on. I send a machine somewhere I cannot go, and what it brings back pays for the next one."),
        new("rift", "watch the trip", "I cannot steer it once it leaves. What you see is the simulation, not an animation played over it."),
        new("rift", "read the event log", "And it is not a camera. Only the bots' logs come back, and the monitor redraws the trip from them. The art and the music are placeholders."),
        new("automate_pad", null, "I have just done that by hand, and I do not want to do it again. So I tell the pad: if you carry cargo, unload it."),
        new("automate_pad", "drag UNLOAD", "That is a program, two lines of it. What you read there is what runs."),
        new("evidence_bot", null, "She has a clip of me in that corridor, and I have my word. But in a stratum that runs a day behind, that night has not happened yet."),
        new("evidence_bot", "press the TOOL box", "It needs a camera. And the next part makes it pass for a ceiling light."),
        new("watch", "press CONFIRM LAUNCH", "It was never going to fight anything. Its whole job is not to be seen. Count the lights: one of them is mine."),
        new("lead", null, "She is alone. In the clip they have at home, I am walking beside her."),
        new("answer", null, "It is not proof. Every record can be forged; that is how I was framed. What a person saw cannot be. So the bot brings back who to ask."),
        new("prepare", null, "Her answer takes an hour at home and more than a day here, and that time is mine."),
        new("prepare", "press CONFIRM ASSEMBLE", "The computer looks for a wreck, the miner flies, the factory copies my fighter. Three orders, and the ship works by itself."),
        new("ship_wreck", null, "Now something that fights back."),
        new("ship_wreck", "watch the fight", "I gave my orders before they left. From here I can only watch."),
        new("fix_fighters", null, "Three drones down, one left, and they came home with nothing. I was not there, so I ask."),
        new("fix_fighters", "press the lane", "Go home if armour is under thirty percent. They were not beaten. I told them to run."),
        new("fix_fighters", "press REMOVE", "So I take that line out."),
        new("fix_fighters", "read the twenty fights", "Before I risk them again, the computer flies twenty swarms. Twelve wins of twenty as they were. Twenty of twenty now. And ten broken parts where there were none: it has a price, and I see it before I pay it."),
        new("fix_fighters", "press CONFIRM LAUNCH", "The same bots, the same guns, one line less."),
        new("fix_fighters", "read the fight's report", "They won. And they bring back more than metal: the way the drones fly. My fighters can learn it."),
    };

    /// <summary>The line said on the move of <paramref name="beatId"/> whose words are <paramref name="move"/>, or as its glass has settled for null; null where nothing is said.</summary>
    public static PresenterLine? At(string beatId, string? move) =>
        All.FirstOrDefault(line => line.BeatId == beatId
            && (line.Step is null ? move is null : move?.StartsWith(line.Step, StringComparison.Ordinal) == true));
}
