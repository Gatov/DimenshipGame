namespace Dimenship.Core.Content;

/// <summary>A socket whose fitting broke, by its name on the frame, and the kind of it, which is what a report calls the part.</summary>
public readonly record struct BrokenPart(string Socket, SocketKind Kind);

/// <summary>
/// What a fight has done to one bot so far (drone swarm spec, Decisions 4 and 5): how far through its fittings the damage has
/// gone, and so what it can still do. Made for one trip as its <see cref="BotBuild"/> left, and thrown away with it.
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
    /// <summary>What is fitted, in the order it breaks.</summary>
    private readonly IReadOnlyList<(string Socket, FittingDefinition Fitting)> _parts;

    private readonly long _framePower;

    /// <summary>What the armour takes, whole.</summary>
    private readonly long _armour;

    /// <summary>How many of the parts are broken, which are always the first.</summary>
    private int _broken;

    /// <summary>What the first whole part still takes.</summary>
    private long _left;

    private BotDamage(IReadOnlyList<(string, FittingDefinition)> parts, long framePower)
    {
        _parts = parts;
        _framePower = framePower;
        _armour = _parts.Where(p => p.Fitting.Kind == SocketKind.Defense).Sum(p => StrengthOf(p.Fitting));
        _left = _parts.Count > 0 ? StrengthOf(_parts[0].Fitting) : 0;
        Strength = UntilDown();
    }

    /// <summary>The bot as it leaves: everything fitted is whole. Throws for an id the catalog has lost, as <see cref="BotReading.Of"/> does.</summary>
    public static BotDamage Of(ContentCatalog catalog, BotBuild build)
    {
        var frame = catalog.Item(build.Frame)?.Frame ?? throw new ArgumentException($"There is no frame '{build.Frame}'.", nameof(build));

        // OrderBy is stable, so two of one kind break in the order the frame has them.
        var parts = build.Sockets
            .Where(s => s.Fitting is not null)
            .Select(s => (s.Socket, catalog.Fitting(s.Fitting!.Value) ?? throw new ArgumentException($"There is no fitting '{s.Fitting}'.", nameof(build))))
            .OrderBy(p => Rank(p.Item2.Kind))
            .ToList();
        return new BotDamage(parts, frame.Power);
    }

    /// <summary>The damage it still takes until it is down: every fitting's up to the one that fells it. 0 for one that is down.</summary>
    public long Strength { get; private set; }

    public bool IsDown => IsDownWith(_broken);

    /// <summary>
    /// What is left of the armour, in percent, rounded down. 0 with none fitted. Armour no content gave a strength cannot be
    /// worn and reads whole.
    /// </summary>
    public int ArmourPercent
    {
        get
        {
            if (_armour == 0)
            {
                return _parts.Any(p => p.Fitting.Kind == SocketKind.Defense) ? 100 : 0;
            }

            long left = 0;
            for (var i = _broken; i < _parts.Count && _parts[i].Fitting.Kind == SocketKind.Defense; i++)
            {
                left += i == _broken ? _left : StrengthOf(_parts[i].Fitting);
            }

            return (int)(left * 100 / _armour);
        }
    }

    /// <summary>
    /// Whether no armour is whole. Not a percent of 0, which is rounded down and is reached while the last plate still takes a little.
    /// </summary>
    public bool IsBare => !_parts.Skip(_broken).Any(p => p.Fitting.Kind == SocketKind.Defense);

    /// <summary>No whole weapon, or what is whole draws more than what is whole supplies.</summary>
    public bool CannotFire =>
        !_parts.Skip(_broken).Any(p => p.Fitting.Tool?.Weapon is not null)
        || _framePower + _parts.Skip(_broken).Sum(p => p.Fitting.Power) < 0;

    /// <summary>What has broken, in the order it did.</summary>
    public IReadOnlyList<BrokenPart> Broken => _parts.Take(_broken).Select(p => new BrokenPart(p.Socket, p.Fitting.Kind)).ToArray();

    /// <summary>
    /// Takes damage, and answers what it broke, in order. What is over when the bot goes down is nobody's: one that is down
    /// takes no more.
    /// </summary>
    public IReadOnlyList<BrokenPart> Take(long damage)
    {
        var before = _broken;
        while (damage > 0 && !IsDown && _broken < _parts.Count)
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

        Strength = UntilDown();
        return before == _broken ? Array.Empty<BrokenPart>() : Broken.Skip(before).ToArray();
    }

    /// <summary>The order in which the kinds break (Decision 4). A kind with no place here would never break, so a new one is given one.</summary>
    private static int Rank(SocketKind kind) => kind switch
    {
        SocketKind.Defense => 0,
        SocketKind.Tool => 1,
        SocketKind.Sensor => 2,
        SocketKind.Power => 3,
        SocketKind.Thruster => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A kind of fitting that has no place in the order they break."),
    };

    private static long StrengthOf(FittingDefinition fitting) => fitting.Strength ?? 0;

    /// <summary>Whether a bot with so many of its parts broken cannot fly.</summary>
    private bool IsDownWith(int broken)
    {
        long supplied = _framePower;
        FittingDefinition? thruster = null;
        for (var i = broken; i < _parts.Count; i++)
        {
            var fitting = _parts[i].Fitting;
            supplied += Math.Max(0, fitting.Power);
            thruster = fitting.Thruster is null ? thruster : fitting;
        }

        // One that never had a thruster has not been brought down by anybody; it stays aboard.
        return broken > 0 && (thruster is null || supplied < Math.Max(0, -thruster.Power));
    }

    private long UntilDown()
    {
        if (IsDown)
        {
            return 0;
        }

        long strength = 0;
        for (var i = _broken; i < _parts.Count; i++)
        {
            strength += i == _broken ? _left : StrengthOf(_parts[i].Fitting);
            if (IsDownWith(i + 1))
            {
                break;
            }
        }

        return strength;
    }
}
