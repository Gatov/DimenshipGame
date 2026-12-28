using Dimenship.Core.Content;
using Dimenship.Core.State;

namespace Dimenship.Core.Tests.Simulation;

/// <summary>
/// A test site with a swarm on it (drone swarm spec, step 2 of <i>What is built, in order</i>). Nothing of a fight ships yet,
/// so its kinds, purpose, programs and numbers are written here, and every number is made up.
/// </summary>
internal static class SwarmVessel
{
    public static readonly TargetKindId Enemy = new("enemy");
    public static readonly ProgramId Guard = new("guard");

    public static readonly SwarmRules Swarm = new(
        Enemy, Guard, Distance: 250_000, Ring: 120_000, Fewest: 3, Most: 5, Near: 20_000, Far: 40_000, SprintTicks: 3,
        new DroneDefinition(Acceleration: 8_000, new WeaponPart(BestRange: 40_000)));
}
