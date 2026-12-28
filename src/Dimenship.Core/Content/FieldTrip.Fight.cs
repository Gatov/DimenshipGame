namespace Dimenship.Core.Content;

/// <summary>
/// The shooting (drone swarm spec, Decisions 3 to 6): who fires, what it does, and who falls.
/// <para>
/// A tick's shots are all worked out first, from where everybody was and how they went as the tick began, and land at its end,
/// after everybody has moved. So a flier shot down has fired its own shot of that tick, two may bring each other down, and no
/// crew gains by being listed first. Whoever is brought down flies the tick out and is down from the next.
/// </para>
/// </summary>
internal sealed partial class FieldTrip
{
    private readonly List<Shot> _shots = new();

    /// <summary>
    /// Whether nobody who left is still flying. Only then is everything lost (Decision 6), so a bot that never left does not
    /// save the rest, and a trip nobody left on loses nothing.
    /// </summary>
    private bool IsLost => _bots.Any(b => b.EverLeft) && _bots.All(b => b.IsDown || !b.EverLeft);

    /// <summary>
    /// A shot of everyone who is engaged, has a gun that works, has reloaded, and has its target in reach. A gun reloads whatever
    /// its flier does meanwhile. A shot is fired though it will do nothing, at a target too far or too fast to follow: a
    /// flier that waited for a better one would be choosing, and choosing is its program's.
    /// </summary>
    private IReadOnlyList<Shot> Fire(long tick)
    {
        var fired = _shots.Count;
        foreach (var unit in _units)
        {
            if (unit.Doing != LegKind.Engage || unit.CannotFire || unit.ReloadedAt > tick)
            {
                continue;
            }

            var weapon = unit.Weapon!;
            var enemy = unit.Target!.Value.Number;
            var target = OthersOf(unit)[enemy - 1];
            if (weapon.Reaches(unit.Motion, target.Motion))
            {
                unit.ReloadedAt = tick + weapon.FireTicks;
                _shots.Add(new Shot(tick, unit is Drone, NumberOf(unit), enemy, weapon.Hit(unit.Motion, target.Motion)));
            }
        }

        return _shots.GetRange(fired, _shots.Count - fired);
    }

    /// <summary>A flier's place in its crew, from 1, which is how the other crew's program and the shots know it.</summary>
    private int NumberOf(Unit unit) => unit is Bot ? Array.IndexOf(_bots, unit) + 1 : Array.IndexOf(_drones, unit) + 1;

    /// <summary>The tick's shots land, in the order they are listed, and whoever they were too much for falls.</summary>
    private void Land(IReadOnlyList<Shot> shots, long tick)
    {
        foreach (var shot in shots)
        {
            Unit target = shot.ByDrone ? _bots[shot.Target - 1] : _drones[shot.Target - 1];

            // Two may have fired at one, and the first been enough.
            if (target.IsDown)
            {
                continue;
            }

            if (target is Bot bot)
            {
                bot.Damage.Take(shot.Damage);
            }
            else if (target is Drone drone)
            {
                drone.Take(shot.Damage);
                _heaps[shot.Target] = drone.Strength == 0 ? _rules.Swarm!.Drone.Scrap : 0;
            }

            if (target.Strength == 0)
            {
                Fall(target, tick + 1);
            }
        }
    }

    /// <summary>
    /// Down, where it is. What it was doing ends, what it carried is gone, and the room that cargo had in the craft's hold is
    /// free again for somebody else's.
    /// </summary>
    private void Fall(Unit unit, long tick)
    {
        if (unit is Bot bot)
        {
            if (bot.Doing == LegKind.Cut)
            {
                EndCut(bot, tick);
            }

            EndNoMatch(bot, tick);
            EndHeld(bot);
            _spokenFor -= bot.Cargo;
        }

        unit.Fall(tick);
    }
}
