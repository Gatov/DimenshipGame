namespace Dimenship.Core.Content;

/// <summary>
/// A vessel's computer as content (<c>docs/superpowers/specs/2026-12-28-central-computing-micro-cores-design.md</c>, Decision 2).
/// Every amount of micro-cores is in thousandths of one, as the kernel's other quantities are, and power is in milli-watts.
/// <para>
/// A computer and not figures on the scenario, so that a bigger one is another entry and an upgrade changes one id.
/// </para>
/// </summary>
/// <param name="Capacity">Its micro-cores.</param>
/// <param name="PowerDraw">What it draws to be on.</param>
/// <param name="PowerPerCore">What each whole micro-core in use adds to that.</param>
/// <param name="PerProgramStep">What one step of a facility's program uses.</param>
/// <param name="Simulation">What an open simulation uses, and what has to be free to open one.</param>
/// <param name="Research">What research will need (#142). Nothing runs yet; the sizing rule and the panel read it.</param>
public sealed record ComputerDefinition(
    ComputerId Id,
    string Label,
    long Capacity,
    long PowerDraw,
    long PowerPerCore,
    long PerProgramStep,
    long Simulation,
    long Research)
{
    /// <summary>
    /// What it draws with <paramref name="inUse"/> in use, rounded down to a whole unit of power. The one place the sum is
    /// made: a second would let the loader pass a vessel that the tick then finds a unit short.
    /// </summary>
    public long DrawAt(long inUse) => PowerDraw + PowerPerCore * inUse / 1_000;
}
