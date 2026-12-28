using Dimenship.Core.Presentation;
using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.ShellModel.Tests;

/// <summary>What the shell says of a facility the computer has no micro-cores for, beside one that is short of power.</summary>
public class StandingWordsTests
{
    private static string Explain(PostponeReason reason) =>
        StandingWords.Explain(new ExecutorCondition(ExecutorStanding.Throttled, reason, null, null, 0, 0));

    [Test]
    public void AThrottledFacility_IsToldWhichOfTheTwoItLacks()
    {
        Assert.That(Explain(PostponeReason.InsufficientEnergy), Does.Contain("power").And.Not.Contain("micro-cores"));
        Assert.That(Explain(PostponeReason.ComputeDeferred), Is.EqualTo(
            "Throttled: the computer has too few micro-cores free for its next batch. It starts by itself, in its turn, as others finish."));
    }

    [Test]
    public void ASlotWhoseUnitWaitsForMicroCores_Waits_AndSaysForWhat()
    {
        Assert.That(
            (StandingWords.Verb(PostponeReason.ComputeDeferred), StandingWords.Describe(PostponeReason.ComputeDeferred)),
            Is.EqualTo(("WAITING", "NO MICRO-CORES FREE")));
    }
}
