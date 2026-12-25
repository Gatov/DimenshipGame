using Dimenship.Core.Content;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Content;

/// <summary>
/// The name a new bot is given and the names a player may type. The order of the names is pinned because it is a rule of
/// play: the same campaign played again must name its bots alike.
/// </summary>
public class BotDesignationTests
{
    private static readonly string[] Rhymes =
    [
        "K8", "B3", "Q2", "T3", "Y5", "D3", "A8", "G3", "U2", "P3", "I5", "C3", "J8", "V3", "E3", "Z3",
    ];

    private static string First(char frame, char? tool, long serial) =>
        BotDesignation.For(frame, tool, serial, _ => false);

    private static List<string> Candidates(int from, int count) =>
        Enumerable.Range(from, count).Select(i => BotDesignation.Candidate('H', 'M', i)).ToList();

    [Test]
    public void TheFirstNames_AreTheRhymingPairs_InTheirOrder()
    {
        Assert.That(First('H', 'M', 1), Is.EqualTo("HM-K8"));
        Assert.That(First('H', 'M', 2), Is.EqualTo("HM-B3"));
        Assert.That(First('H', 'M', 3), Is.EqualTo("HM-Q2"));
        Assert.That(Candidates(0, 16), Is.EqualTo(Rhymes.Select(pair => "HM-" + pair)));
    }

    [Test]
    public void ABotBuiltWithNoTool_TakesTheFramesLetterAlone()
    {
        Assert.That(First('H', null, 1), Is.EqualTo("H-K8"));
    }

    [Test]
    public void TheFirst260Candidates_AreEveryLetterAndDigitPair_Once()
    {
        var everyPair =
            from letter in Enumerable.Range('A', 26)
            from digit in Enumerable.Range('0', 10)
            select $"HM-{(char)letter}{(char)digit}";

        Assert.That(Candidates(0, 260), Is.EquivalentTo(everyPair));
    }

    [Test]
    public void TheNamesAfterTheRhymes_AreNotInAlphabeticalOrder()
    {
        var names = Candidates(16, 244);

        Assert.That(
            names.Take(8),
            Is.EqualTo(new[] { "HM-K7", "HM-V4", "HM-G1", "HM-Q8", "HM-B5", "HM-M2", "HM-W9", "HM-H6" }));
        for (var i = 1; i < names.Count; i++)
        {
            Assert.That(names[i][3], Is.Not.EqualTo(names[i - 1][3]), $"{names[i - 1]} then {names[i]}");
        }
    }

    [Test]
    public void Past260_ANameGainsLetters_AndNoTwoOfTheFirst20000AreAlike()
    {
        Assert.That(BotDesignation.Candidate('H', 'M', 260), Is.EqualTo("HM-K8A"));
        Assert.That(BotDesignation.Candidate('H', 'M', 261), Is.EqualTo("HM-B3A"));
        Assert.That(BotDesignation.Candidate('H', 'M', 260 * 26), Is.EqualTo("HM-K8Z"));
        Assert.That(BotDesignation.Candidate('H', 'M', 260 * 27), Is.EqualTo("HM-K8AA"));
        Assert.That(BotDesignation.Candidate('H', 'M', 260 * 53), Is.EqualTo("HM-K8BA"));

        var names = Candidates(0, 20000);
        Assert.That(names.Distinct().Count(), Is.EqualTo(20000));
        Assert.That(names.Select(BotDesignation.Check), Is.All.EqualTo(NameProblem.None));
    }

    [Test]
    public void ANameInUse_IsSkipped_EvenWhenThePlayerTypedItInSmallLetters()
    {
        var crew = new List<string> { "hm-b3" };
        bool Taken(string name) => crew.Any(other => BotDesignation.Same(other, name));

        Assert.That(BotDesignation.For('H', 'M', 1, Taken), Is.EqualTo("HM-K8"));
        Assert.That(BotDesignation.For('H', 'M', 2, Taken), Is.EqualTo("HM-Q2"));

        crew.Add("HM-Q2");
        Assert.That(BotDesignation.For('H', 'M', 2, Taken), Is.EqualTo("HM-T3"));
    }

    [Test]
    public void LettersIAndO_AreUsed()
    {
        var pairs = Candidates(0, 260).Select(name => name[3]).ToList();

        Assert.That(pairs.Count(letter => letter == 'I'), Is.EqualTo(10));
        Assert.That(pairs.Count(letter => letter == 'O'), Is.EqualTo(10));
        Assert.That(First('I', 'O', 1), Is.EqualTo("IO-K8"));
    }

    [Test]
    public void ALetterThatIsNotACapital_AndASerialBelowOne_AreRefused()
    {
        foreach (var letter in new[] { 'h', '1', '-', ' ', '\u0416' })
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => First(letter, 'M', 1), $"frame '{letter}'");
            Assert.Throws<ArgumentOutOfRangeException>(() => First('H', letter, 1), $"tool '{letter}'");
        }

        Assert.Throws<ArgumentOutOfRangeException>(() => First('H', 'M', 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => First('H', 'M', -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => BotDesignation.Candidate('H', 'M', -1));
        Assert.Throws<ArgumentNullException>(() => BotDesignation.For('H', 'M', 1, null!));
    }

    [Test]
    public void Tidy_TrimsAndClosesUpSpaces()
    {
        Assert.That(BotDesignation.Tidy("  Big \t  Kitty \n"), Is.EqualTo("Big Kitty"));
        Assert.That(BotDesignation.Tidy("Kitty"), Is.EqualTo("Kitty"));
        Assert.That(BotDesignation.Tidy("   "), Is.Empty);
        Assert.That(BotDesignation.Tidy(null), Is.Empty);
    }

    [TestCase("Kitty", NameProblem.None)]
    [TestCase("M-Alpha", NameProblem.None)]
    [TestCase("Big Kitty 2", NameProblem.None)]
    [TestCase("\u041C\u0443\u0440\u043A\u0430", NameProblem.None)]
    [TestCase("ABCDEFGHIJKLMNOP", NameProblem.None)]
    [TestCase("  ABCDEFGHIJKLMNOP  ", NameProblem.None)]
    [TestCase("ABCDEFGHIJKLMNOPQ", NameProblem.TooLong)]
    [TestCase("ABCDEFGHIJKLMNOP/", NameProblem.TooLong)]
    [TestCase(null, NameProblem.Empty)]
    [TestCase("", NameProblem.Empty)]
    [TestCase(" \t ", NameProblem.Empty)]
    [TestCase("M/Alpha", NameProblem.BadCharacter)]
    [TestCase("Kitty \U0001F431", NameProblem.BadCharacter)]
    public void Check_RefusesAnEmptyName_ALongOne_AndAStrangeCharacter_AndAllowsKittyAndMAlpha(
        string? name, NameProblem expected)
    {
        Assert.That(BotDesignation.Check(name), Is.EqualTo(expected));
    }

    [Test]
    public void Same_IgnoresCaseAndOuterSpaces()
    {
        Assert.That(BotDesignation.Same("HM-K8", "  hm-k8 "), Is.True);
        Assert.That(BotDesignation.Same("Big  Kitty", "big kitty"), Is.True);
        Assert.That(BotDesignation.Same("HM-K8", "HM-K7"), Is.False);
        Assert.That(BotDesignation.Same("Kitty", null), Is.False);
    }

    [Test, SetCulture("tr-TR")]
    public void Same_ReadsIAlike_OnATurkishMachine()
    {
        Assert.That(BotDesignation.Same("KITTY", "kitty"), Is.True);
    }
}
