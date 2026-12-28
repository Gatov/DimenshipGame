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

    /// <summary>Each heap with anything left, as <see cref="RocksLeft"/> has the rocks.</summary>
    private List<TargetCandidate> HeapsLeft(Unit unit, TargetKindId kind)
    {
        var locks = Locks(unit, kind, _drones.Length);
        var candidates = new List<TargetCandidate>();
        for (var heap = 1; heap < _heaps.Length; heap++)
        {
            if (_heaps[heap] > 0)
            {
                candidates.Add(new TargetCandidate(heap, new Dictionary<string, long>
                {
                    [TargetProperties.Distance.Id] = unit.Motion.At.DistanceTo(_drones[heap - 1].Motion.At),
                    [TargetProperties.Locks.Id] = locks[heap],
                    [FieldRock.LoadProperty] = _heaps[heap],
                }, NoTags));
            }
        }

        return candidates;
    }

    /// <summary>A tick of every load, in bay order, and the end of those that are done by it.</summary>
    private void Load(SwarmRules swarm, long tick)
    {
        foreach (var bot in _bots)
        {
            if (bot.Doing == LegKind.Load)
            {
                var room = Math.Min(bot.Reading.Hold - bot.Cargo, _hold - _spokenFor);
                var taken = Math.Min(Math.Min(swarm.LoadsPerTick, room), _heaps[bot.AtHeap]);
                bot.Cargo += taken;
                _heaps[bot.AtHeap] -= taken;
                _spokenFor += taken;
            }
        }

        foreach (var bot in _bots)
        {
            if (bot.Doing == LegKind.Load && (bot.Cargo >= bot.Reading.Hold || _heaps[bot.AtHeap] == 0 || _spokenFor >= _hold))
            {
                bot.End(tick + 1);
            }
        }
    }
}
