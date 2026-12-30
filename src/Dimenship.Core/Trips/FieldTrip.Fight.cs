using Dimenship.Core.Content;

namespace Dimenship.Core.Trips;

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
    /// <summary>Every shot of the trip so far, in the order fired.</summary>
    private readonly List<Shot> _shots = new();

    /// <summary>
    /// Whether nobody who left is still flying. Only then is everything lost (Decision 6), so a bot that never left does not
    /// save the rest, and a trip nobody left on loses nothing. Asked on every tick, so a field with nobody to shoot is answered first.
    /// </summary>
    private bool IsLost => _drones.Length > 0 && Array.Exists(_bots, b => b.EverLeft) && Array.TrueForAll(_bots, b => b.IsDown || !b.EverLeft);

    /// <summary>
    /// A shot of everyone who is engaged, or retreats with an enemy still its target, has a gun that works, has reloaded, and has its target in reach. A gun reloads whatever
    /// its flier does meanwhile. A shot is fired though it will do nothing, at a target too far or too fast to follow: a
    /// flier that waited for a better one would be choosing, and choosing is its program's.
    /// </summary>
    private void Fire(long tick)
    {
        foreach (var unit in _units)
        {
            if (unit.Doing is not (LegKind.Engage or LegKind.Retreat) || EnemyOf(unit) is not { } enemy || unit.CannotFire || unit.ReloadedAt > tick)
            {
                continue;
            }

            var weapon = unit.Weapon!;
            var target = OthersOf(unit)[enemy - 1];
            if (weapon.Reaches(unit.Motion, target.Motion))
            {
                unit.ReloadedAt = tick + weapon.FireTicks;
                var shares = weapon.Shares(unit.Motion, target.Motion);
                _shots.Add(new Shot(tick, unit is Drone, NumberOf(unit), enemy, weapon.Hit(shares), shares));
            }
        }
    }

    /// <summary>A flier's place in its crew, from 1, which is how the other crew's program and the shots know it.</summary>
    private int NumberOf(Unit unit) => unit is Bot ? Array.IndexOf(_bots, unit) + 1 : Array.IndexOf(_drones, unit) + 1;

    /// <summary>
    /// The tick's shots, which are those from <paramref name="first"/> on, land in the order they are listed, and whoever they were too
    /// much for falls.
    /// </summary>
    private void Land(int first, long tick)
    {
        for (var i = first; i < _shots.Count; i++)
        {
            var shot = _shots[i];
            Unit target = shot.ByDrone ? _bots[shot.Target - 1] : _drones[shot.Target - 1];

            // Two may have fired at one, and the first been enough.
            if (target.IsDown)
            {
                continue;
            }

            if (target is Bot bot)
            {
                NoteBroken(bot, bot.Damage.Take(shot.Damage), tick + 1);
            }
            else if (target is Drone drone)
            {
                drone.Take(shot.Damage);
                if (drone.Strength == 0)
                {
                    _notes.Add((tick + 1, new RunNote(RunNoteKind.DroneDown, _bots[shot.Shooter - 1].Bay, At: tick + 1, Drone: shot.Target)));
                }
            }

            if (target.Strength == 0)
            {
                Fall(target, tick + 1);
            }
            else if (target is Bot { Doing: LegKind.Cut, CanCut: false } toolless)
            {
                // Its laser is gone from under it, and a cut that takes nothing would never end.
                EndCut(toolless, tick + 1);
            }
        }
    }

    /// <summary>
    /// A line for each fitting one shot broke. Two plates are one armour, told of as the last is gone, and the break that felled the
    /// bot is told by that alone.
    /// </summary>
    private void NoteBroken(Bot bot, IReadOnlyList<BrokenPart> broke, long tick)
    {
        for (var i = 0; i < broke.Count; i++)
        {
            var part = broke[i].Kind;
            if (bot.Damage.IsDown && i == broke.Count - 1)
            {
                Note(RunNoteKind.BotDown, part);
            }
            else if (part != PartKind.Armour)
            {
                Note(RunNoteKind.PartBroken, part);
            }
            else if (bot.Damage.IsBare && (i == broke.Count - 1 || broke[i + 1].Kind != PartKind.Armour))
            {
                Note(RunNoteKind.ArmourLost, part);
            }
        }

        void Note(RunNoteKind kind, PartKind part) => _notes.Add((tick, new RunNote(kind, bot.Bay, At: tick, Parts: new[] { part })));
    }

    /// <summary>
    /// How the fight left the crew: that nobody came back from it, or what is broken of each bot that did, a kind of part named once
    /// however many of it broke. Not both, since what is broken of a bot that is gone is nobody's to repair.
    /// </summary>
    private void NoteTheReturn(bool lost, List<RunNote> report)
    {
        if (lost)
        {
            report.Add(new RunNote(_bots.All(b => b.EverLeft) ? RunNoteKind.EveryBotDown : RunNoteKind.EveryBotOutDown));
            return;
        }

        // What this trip broke, and not what it left with broken: that was told by the trip that broke it.
        foreach (var bot in _bots.Where(b => b.Damage.Broken.Count > 0))
        {
            report.Add(new RunNote(RunNoteKind.CameHomeBroken, bot.Bay, Parts: bot.Damage.Broken.Select(p => p.Kind).Distinct().ToArray()));
        }
    }

    /// <summary>
    /// Down, where it is. What it was doing ends, what it carried is gone, and the room that cargo had in the craft's hold is
    /// free again for somebody else's. A drone leaves its scrap.
    /// </summary>
    private void Fall(Unit unit, long tick)
    {
        if (unit is Bot bot)
        {
            EndNoMatch(bot, tick);
            EndHeld(bot);
            _spokenFor -= bot.Cargo;
        }
        else
        {
            _heaps[NumberOf(unit)] = _rules.Swarm!.Drone.Scrap;
        }

        unit.Fall(tick);
    }
}
