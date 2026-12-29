using Dimenship.Core.Content;

namespace Dimenship.Core.Trips;

/// <summary>A socket whose fitting broke, by its name on the frame, and what it was to its bot, which is what a report calls it.</summary>
public readonly record struct BrokenPart(string Socket, PartKind Kind);

/// <summary>
/// What a fight has done to one bot so far (drone swarm spec, Decisions 4 and 5): how far through its fittings the damage has
/// gone, and so what it can still do. Made for one trip as its <see cref="BotBuild"/> left, and thrown away with it.
/// <para>
/// A part an earlier trip broke is none of these: it takes no damage, supplies nothing and is not broken twice, wherever it would
/// have stood in the order, so <see cref="Broken"/> is what this trip did and a report never tells an old break as news. It is
/// remembered in one thing, that armour is read in percent of all that is fitted.
/// </para>
/// <para>
/// A fitting is whole or broken. Damage goes through them one at a time, armour first and the thruster last
/// (<see cref="Rank"/>), so that a beaten bot loses its use before its legs, and what is left of a shot that breaks one goes on to
/// the next. Nobody works out a break anywhere else: a report, a trace and a program that each did would one day differ about
/// the same bot.
/// </para>
/// <para>
/// The thruster has the first call on the power. A bot with a broken core is down only when the frame and whatever is whole
/// supply less than the thruster draws, whatever else would like some.
/// </para>
/// <para>
/// A fitting content gives no strength is read as one of 0, since every bot of every field has one of these and most are never
/// shot at. <see cref="FieldRun"/> refuses such a fitting where a swarm flies.
/// </para>
/// </summary>
internal sealed class BotDamage
{
    /// <summary>What was whole as it left, in the order it breaks.</summary>
    private readonly List<(string Socket, FittingDefinition Fitting)> _parts;

    private readonly long _framePower;

    /// <summary>How many of the parts are armour, which are always the first.</summary>
    private readonly int _plates;

    /// <summary>Where the last tool stands among the parts, or -1 for a bot that left without a whole one.</summary>
    private readonly int _lastTool;

    /// <summary>What the armour takes with every plate whole, those broken before it left too.</summary>
    private readonly long _armour;

    /// <summary>
    /// How many of the parts broken bring the bot down. One number for the whole trip, since what is left only ever supplies less and
    /// the thruster breaks last. 0 for a bot with nothing fitted, which nothing brings down.
    /// </summary>
    private readonly int _fatal;

    /// <summary>How many of the parts are broken, which are always the first.</summary>
    private int _broken;

    /// <summary>What the first whole part still takes.</summary>
    private long _left;

    private BotDamage(List<(string Socket, FittingDefinition Fitting)> parts, long brokenArmour, long framePower)
    {
        _parts = parts;
        _framePower = framePower;
        _plates = _parts.Count(p => p.Fitting.Part == PartKind.Armour);
        _lastTool = _parts.FindLastIndex(p => p.Fitting.Tool is not null);
        _left = _parts.Count > 0 ? StrengthOf(_parts[0].Fitting) : 0;
        _armour = LeftOf(_plates) + brokenArmour;
        _fatal = Enumerable.Range(1, _parts.Count).FirstOrDefault(IsDownWith);
        CannotFire = IsWithoutAGun();
    }

    /// <summary>The bot as it leaves, with whatever an earlier trip broke of it. Throws for an id the catalog has lost, as <see cref="BotReading.Of"/> does.</summary>
    public static BotDamage Of(ContentCatalog catalog, BotBuild build)
    {
        // OrderBy is stable, so two of one kind break in the order the frame has them.
        var fitted = BotBuilds.Fitted(catalog, build).OrderBy(p => Rank(p.Fitting.Part)).ToList();
        return new BotDamage(
            fitted.Where(p => !p.Broken).Select(p => (p.Socket, p.Fitting)).ToList(),
            fitted.Where(p => p.Broken && p.Fitting.Part == PartKind.Armour).Sum(p => StrengthOf(p.Fitting)),
            BotBuilds.FrameOf(catalog, build).Power);
    }

    /// <summary>The damage it still takes until it is down: every fitting's up to the one that fells it. 0 for one that is down.</summary>
    public long Strength => LeftOf(_fatal);

    public bool IsDown => _broken > 0 && _broken == _fatal;

    /// <summary>
    /// What is left of the armour, in percent, rounded down. 0 with none fitted. Armour no content gave a strength cannot be
    /// worn and reads whole.
    /// </summary>
    public int ArmourPercent => _armour > 0 ? (int)(LeftOf(_plates) * 100 / _armour) : _plates > 0 ? 100 : 0;

    /// <summary>
    /// Whether no armour is whole. Not a percent of 0, which is rounded down and is reached while the last plate still takes a little.
    /// </summary>
    public bool IsBare => _broken >= _plates;

    /// <summary>
    /// No whole weapon, or what is whole draws more than what is whole supplies. Kept, and worked out again as something breaks, since
    /// every shot and every program that asks would add the parts up on every tick.
    /// </summary>
    public bool CannotFire { get; private set; }

    /// <summary>Whether there is no whole tool to cut with, broken before the trip or on it.</summary>
    public bool ToolIsBroken => _broken > _lastTool;

    /// <summary>What this trip has broken, in the order it did.</summary>
    public IReadOnlyList<BrokenPart> Broken => _parts.Take(_broken).Select(p => new BrokenPart(p.Socket, p.Fitting.Part)).ToArray();

    /// <summary>
    /// Takes damage, and answers what it broke, in order. What is over when the bot goes down is nobody's: one that is down
    /// takes no more.
    /// </summary>
    public IReadOnlyList<BrokenPart> Take(long damage)
    {
        var before = _broken;
        while (damage > 0 && _broken < _fatal)
        {
            var taken = Math.Min(damage, _left);
            damage -= taken;
            _left -= taken;
            if (_left == 0)
            {
                _broken++;
                _left = _broken < _parts.Count ? StrengthOf(_parts[_broken].Fitting) : 0;
            }
        }

        if (before == _broken)
        {
            return Array.Empty<BrokenPart>();
        }

        CannotFire = IsWithoutAGun();
        return Broken.Skip(before).ToArray();
    }

    /// <summary>The order in which the parts break (Decision 4), camouflage after any armour, which has to come first (<see cref="_plates"/>). A part with no place here would never break, so a new one is given one.</summary>
    private static int Rank(PartKind part) => part switch
    {
        PartKind.Armour => 0,
        PartKind.Camouflage => 1,
        PartKind.Tool => 2,
        PartKind.Sensor => 3,
        PartKind.Power => 4,
        PartKind.Thruster => 5,
        _ => throw new ArgumentOutOfRangeException(nameof(part), part, "A part that has no place in the order they break."),
    };

    private static long StrengthOf(FittingDefinition fitting) => fitting.Strength ?? 0;

    /// <summary>What the first so many parts still take, the broken ones nothing.</summary>
    private long LeftOf(int parts)
    {
        long left = 0;
        for (var i = _broken; i < parts; i++)
        {
            left += i == _broken ? _left : StrengthOf(_parts[i].Fitting);
        }

        return left;
    }

    private bool IsWithoutAGun() =>
        !_parts.Skip(_broken).Any(p => p.Fitting.Tool?.Weapon is not null)
        || _framePower + _parts.Skip(_broken).Sum(p => p.Fitting.Power) < 0;

    /// <summary>
    /// Whether a bot with so many of its parts broken, one at least, cannot fly. One with none broken is never asked about: it may have
    /// left without a thruster or the power for it, and has then not been brought down by anybody.
    /// </summary>
    private bool IsDownWith(int broken)
    {
        var whole = _parts.Skip(broken).Select(p => p.Fitting).ToList();
        return whole.TrueForAll(f => f.Thruster is null) || !BotReading.Feeds(_framePower, whole);
    }
}
