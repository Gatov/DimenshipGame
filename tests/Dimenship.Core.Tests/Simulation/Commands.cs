using Dimenship.Core.Simulation;
using NUnit.Framework;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>A command as a test gives one that it needs to happen. Test support.</summary>
internal static class Commands
{
    /// <summary>Runs a command that must be accepted, failing in the words of its refusal, and answers what it came to.</summary>
    public static CommandAccepted Accept(SimulationEngine engine, Command command)
    {
        var result = engine.Execute(command);
        Assert.That(result, Is.TypeOf<CommandAccepted>(), (result as CommandRefused)?.Reason);
        return (CommandAccepted)result;
    }
}
