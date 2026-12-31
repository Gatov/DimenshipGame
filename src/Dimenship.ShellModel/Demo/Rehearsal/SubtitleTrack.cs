using System.Globalization;
using System.Text;

namespace Dimenship.ShellModel.Demo;

/// <summary>
/// The lines said during a rehearsal, as a subtitle file (SubRip). It is written as the demo plays, because when a line is said depends on the run: a line
/// laid over a finished video by hand would drift the first time a beat took a second longer.
/// </summary>
public sealed class SubtitleTrack
{
    /// <summary>The longest row, in characters. Two of them are read at a glance and leave the console's picture clear at 1920 wide.</summary>
    public const int RowLength = 48;

    private const int RowsPerCue = 2;

    private readonly List<(long StartMs, long EndMs, string Text)> _cues = new();

    /// <summary>When the line being said ends, from the start of the video; 0 before any.</summary>
    public long BusyUntilMs { get; private set; }

    /// <summary>Says <paramref name="line"/> at <paramref name="atMs"/>, or once the line before it has ended: nobody says two things at once.</summary>
    public void Say(PresenterLine line, long atMs)
    {
        ArgumentNullException.ThrowIfNull(line);
        var start = Math.Max(atMs, BusyUntilMs);
        var cues = Split(line.Words);
        var words = cues.Sum(PresenterLine.CountWords);
        var said = 0;
        foreach (var cue in cues)
        {
            var from = start + (line.Ms * said / words);
            said += PresenterLine.CountWords(cue);
            _cues.Add((from, start + (line.Ms * said / words), cue));
        }

        BusyUntilMs = start + line.Ms;
    }

    public string ToSrt()
    {
        var file = new StringBuilder();
        for (var i = 0; i < _cues.Count; i++)
        {
            var (start, end, text) = _cues[i];
            file.Append(CultureInfo.InvariantCulture, $"{i + 1}\n{Stamp(start)} --> {Stamp(end)}\n{string.Join('\n', Rows(text))}\n\n");
        }

        return file.ToString();
    }

    private static string Stamp(long ms) => TimeSpan.FromMilliseconds(ms).ToString(@"hh\:mm\:ss\,fff", CultureInfo.InvariantCulture);

    /// <summary>
    /// The words in cues of two rows at most: as many whole sentences as fit, and a sentence too long for one cue at its commas, and only then between words.
    /// Broken anywhere else, a cue ends on half a thought and the audience waits for the rest instead of looking at the game.
    /// </summary>
    private static List<string> Split(string words) => Pack(Parts(words, ". "), sentence => Pack(Parts(sentence, ", "), part => Pack(part.Split(' '), word => new List<string> { word })));

    private static List<string> Pack(IEnumerable<string> parts, Func<string, List<string>> breakUp)
    {
        var cues = new List<string>();
        foreach (var part in parts)
        {
            if (cues.Count > 0 && Fits($"{cues[^1]} {part}"))
            {
                cues[^1] = $"{cues[^1]} {part}";
            }
            else
            {
                cues.AddRange(Fits(part) ? new List<string> { part } : breakUp(part));
            }
        }

        return cues;
    }

    /// <summary>The text cut after each <paramref name="mark"/>, whose sign stays with what it ends.</summary>
    private static string[] Parts(string text, string mark) =>
        text.Replace(mark, $"{mark[0]}\n", StringComparison.Ordinal).Split('\n');

    private static bool Fits(string text) => Rows(text).Count <= RowsPerCue;

    private static List<string> Rows(string text)
    {
        var rows = new List<string>();
        foreach (var word in text.Split(' '))
        {
            if (rows.Count > 0 && rows[^1].Length + 1 + word.Length <= RowLength)
            {
                rows[^1] += $" {word}";
            }
            else
            {
                rows.Add(word);
            }
        }

        return rows;
    }
}
