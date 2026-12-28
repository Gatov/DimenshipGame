using Dimenship.Core.Programs;

namespace Dimenship.Core.Content;

/// <summary>
/// What the fallen drones leave (drone swarm spec, Decision 14): a heap each, where it fell, which any bot with a hold loads
/// without a tool and carries home.
/// <para>
/// A heap is known by the number of the drone that left it. A bot works one as it works a rock: it stands beside it at a place of
/// its own, shares it with whoever else is there, and stops when it is full, the heap is gone or the craft's hold is spoken for.
/// </para>
/// </summary>
internal sealed partial class FieldTrip
{
    /// <summary>What is left of each drone's scrap, by its number, from 1. 0 while it flies; the place at 0 is not used.</summary>
    private readonly long[] _heaps;

    private bool IsScrap(TargetKindId kind) => _rules.Swarm is { } swarm && kind == swarm.ScrapKind;

    /// <summary>
    /// Whether a bot that still flies could carry anything. Where none can, what lies in the field is not waited for: a crew of
    /// fighters with no hold would circle over its own spoils to the work limit.
    /// </summary>
    private bool CanAnybodyCarry => _bots.Any(b => !b.IsDown && b.Lack == BotLack.None && b.Reading.Hold > 0);

    /// <summary>The same of cutting, which takes a whole tool besides: rocks nobody can cut any more are not waited for either.</summary>
    private bool CanAnybodyCut => _bots.Any(b => !b.IsDown && b.Lack == BotLack.None && b.Reading.Hold > 0 && b.CutsPerTick > 0);

    /// <summary>A tick of every load, in bay order, and the end of those that are done by it.</summary>
    private void Load(SwarmRules swarm, long tick)
    {
        foreach (var bot in _bots)
        {
            if (bot.Doing == LegKind.Load)
            {
                _heaps[bot.AtHeap] -= TakeAboard(bot, swarm.LoadsPerTick, _heaps[bot.AtHeap]);
            }
        }

        foreach (var bot in _bots)
        {
            if (bot.Doing == LegKind.Load && IsDoneTaking(bot, _heaps[bot.AtHeap]))
            {
                bot.End(tick + 1);
            }
        }
    }
}
