using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Production;
using Dimenship.Core.Simulation;

namespace Dimenship.Core.Presentation;

/// <summary>
/// How an amount divides into a facility's runs, and why a run is no bigger, in words (batch size spec, Decision 10). Every run
/// takes the machine's own time whether it is full or not, so 20 Components take as long as 32: a player shown only the
/// amount could not see that, nor what to ask for instead. The utilization bar does not say it either, since a facility
/// making one Component at a time is always working.
/// <para>
/// Every number is <see cref="RunShape"/>'s, which is what the kernel makes a run by. Amounts are in pieces or kilograms and never
/// in lots, which are content's word and not the player's.
/// </para>
/// </summary>
public static class RunWords
{
    /// <summary>
    /// <c>1 RUN · 8 s</c>, <c>16 + 4 · 2 RUNS · 16 s</c> or <c>6 x 50 + 20 kg · 7 RUNS · 56 s</c>. A single run leaves its amount
    /// out, since it is the amount asked for.
    /// </summary>
    /// <param name="good">What is made, for its unit.</param>
    /// <param name="lot">How much of it one lot is, in milli-units.</param>
    /// <param name="shape">The recipe on the machine.</param>
    /// <param name="lots">How much is asked for, in lots.</param>
    public static string Of(ItemDefinition good, long lot, RunShape shape, long lots)
    {
        ArgumentNullException.ThrowIfNull(good);
        var (full, rest) = (lots / shape.FullRun, lots % shape.FullRun);
        var runs = full + (rest > 0 ? 1 : 0);
        var time = $"{Number(shape.TicksFor(lots))} s";
        if (runs <= 1)
        {
            return $"1 RUN · {time}";
        }

        var each = ItemQuantity.Digits(shape.FullRun * lot);
        var parts = full == 1 ? each : $"{Number(full)} x {each}";
        if (rest > 0)
        {
            parts += $" + {ItemQuantity.Digits(rest * lot)}";
        }

        return $"{parts}{(good.Unit == ItemUnit.Kilogram ? " kg" : string.Empty)} · {Number(runs)} RUNS · {time}";
    }

    /// <summary>
    /// <c>UP TO 16 A RUN · 150 kJ EACH</c>, or <c>UP TO 50 kg A RUN · 48 kJ A KG</c>. The energy is said because it is the reason: the
    /// machine delivers so much in a run, and a delicate thing takes more of it. Power is shown in MW and a tick is a second, so
    /// content's unit of energy is a kilojoule already.
    /// <para>
    /// The energy of a kilogram is rounded to a whole kilojoule, which only a recipe whose lot is not a whole kilogram needs.
    /// </para>
    /// </summary>
    public static string Most(ItemDefinition good, long lot, RunShape shape)
    {
        ArgumentNullException.ThrowIfNull(good);
        var weighed = good.Unit == ItemUnit.Kilogram;
        var energy = (shape.LotEnergy * Units.MilliPerUnit + lot / 2) / lot;
        var most = ItemQuantity.Digits(shape.FullRun * lot);
        return $"UP TO {most}{(weighed ? " kg" : string.Empty)} A RUN · {Number(energy)} kJ {(weighed ? "A KG" : "EACH")}";
    }

    private static string Number(long value) => value.ToString("N0", CultureInfo.InvariantCulture);
}
