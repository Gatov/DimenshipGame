using System.Reflection;
using Dimenship.ShellModel.Missions;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>
/// The words a simulation is told apart by (trip simulation spec, Decision 7, and the owner's choice of 2026-12-27: a
/// lit band that says SIMULATION, and a chip on every bot that says VIRTUAL).
/// </summary>
[TestFixture]
public sealed class SimulationWordsTests
{
    [Test]
    public void ABot_IsVirtual_WhereverItIsNamed()
    {
        Assert.That(SimulationWords.Virtual, Is.EqualTo("VIRTUAL"));
        Assert.That(SimulationWords.Copy("HM-K8"), Is.EqualTo("HM-K8 (VIRTUAL)"));
        Assert.That(SimulationWords.Crew(1), Is.EqualTo("1 VIRTUAL BOT"));
        Assert.That(SimulationWords.Crew(2), Is.EqualTo("2 VIRTUAL BOTS"));
        Assert.That(SimulationWords.AddAVirtualBot, Is.EqualTo("ADD A VIRTUAL BOT"));
        Assert.That(SimulationWords.NoBotAboard, Is.EqualTo("NO BOT ABOARD · FILL A BAY TO RUN"));
    }

    /// <summary>
    /// One word for the thing wherever the player reads it. "Copy" is left to the one sentence that says "virtual"
    /// before it; a second word for the same bot would read as a second kind of bot.
    /// </summary>
    [Test]
    public void NoWordThePlayerReads_CallsABotACopy_ButTheSentenceThatSaysVirtualFirst()
    {
        var constants = typeof(SimulationWords)
            .GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(f => f.IsLiteral && f.FieldType == typeof(string))
            .Select(f => (string)f.GetRawConstantValue()!)
            .ToList();
        var made = new[]
        {
            SimulationWords.Title("Shallow Rift"), SimulationWords.Copy("HM-K8"), SimulationWords.Crew(2),
            SimulationWords.Readout(149, 217), SimulationWords.Compared(149, 217, 8_000_000, 8_000_000),
            SimulationWords.Give("Big Rocks First", "HM-K8"), SimulationWords.IsAway("HM-K8", "PAD 1"),
            SimulationWords.Fields(2), SimulationWords.Line(2, 99, 8_000_000, 8_000_000),
            SimulationWords.ProgramPickerTitle(1), SimulationWords.Keeps("HM-K8"), SimulationWords.FlewIt("PAD 1"),
            SimulationWords.RocksAsFound(9), SimulationWords.FieldOf("Shallow Rift", "T+04:31:02"),
        };

        Assert.That(constants, Is.Not.Empty);
        Assert.That(
            constants.Concat(made).Where(w => w != SimulationWords.NothingIsSent),
            Has.None.Matches<string>(w => w.Contains("COPY", StringComparison.OrdinalIgnoreCase)));
        Assert.That(SimulationWords.NothingIsSent, Is.EqualTo("Nothing is sent. Virtual copies of your bots fly a field a past trip found."));
    }

    [Test]
    public void TheReadout_IsItsCaptionItsLengthAndTheTripAsFlown()
    {
        Assert.That(SimulationWords.ThisField, Is.EqualTo("THIS FIELD"));
        Assert.That(SimulationWords.AsFlown(217), Is.EqualTo("AS FLOWN 3:37"));
        Assert.That(SimulationWords.Readout(149, 217), Is.EqualTo("THIS FIELD 2:29 · AS FLOWN 3:37"));
    }

    [Test]
    public void TheTripsLine_SaysTheCrewTheWorkAndWhatLands_BesideWhatTheFlownTripLanded()
    {
        Assert.That(
            SimulationWords.Line(2, 99, 8_000_000, 7_200_000),
            Is.EqualTo("2 VIRTUAL BOTS · 1:39 AMONG THE ROCKS · LANDS 8,000 KG · AS FLOWN 7,200 KG"));
        Assert.That(SimulationWords.Line(1, 60, 0, 0), Does.StartWith("1 VIRTUAL BOT · 1:00 AMONG THE ROCKS"));
    }

    [Test]
    public void TheSetupsOwnCaptions()
    {
        Assert.That(SimulationWords.Fields(1), Is.EqualTo("FIELD · 1 PAST TRIP"));
        Assert.That(SimulationWords.Fields(3), Is.EqualTo("FIELD · 3 PAST TRIPS"));
        Assert.That(SimulationWords.RocksAsFound(1), Is.EqualTo("1 ROCK, AS FOUND"));
        Assert.That(SimulationWords.RocksAsFound(9), Is.EqualTo("9 ROCKS, AS FOUND"));
        Assert.That(SimulationWords.FieldOf("Shallow Rift", "T+04:31:02"), Is.EqualTo("SHALLOW RIFT · THE FIELD OF T+04:31:02"));
        Assert.That(SimulationWords.FlewIt("PAD 1"), Is.EqualTo("AS PAD 1 FLEW IT"));
        Assert.That(SimulationWords.ProgramPickerTitle(2), Is.EqualTo("BAY 2 · CHOOSE A PROGRAM FOR THE VIRTUAL BOT"));
        Assert.That(SimulationWords.Keeps("HM-K8"), Is.EqualTo("HM-K8 KEEPS THIS"));
        Assert.That(SimulationWords.VirtualBotFlies, Is.EqualTo("THE VIRTUAL BOT FLIES THIS"));
        Assert.That(SimulationWords.NoBotForTheField, Is.EqualTo("NO BOT FOR THIS FIELD"));
    }
}
