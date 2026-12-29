using System.Globalization;
using Dimenship.Core.Content;
using Dimenship.Core.Simulation;
using Dimenship.Core.Trips;

namespace Dimenship.Core.Presentation;

/// <summary>
/// A quantity of one item written in that item's own unit: <c>300 kg</c> of a weighed material,
/// <c>×2</c> of a counted one. It is the one place the unit is applied, so a sentence about
/// an amount (the kernel's refusals, the wait cause, the event log) cannot call a bot a quantity
/// of <c>1.000</c> beside ore that reads the same way.
/// <para>
/// Whole units get thousands separators and the fraction keeps only the digits it needs, so
/// nothing is rounded away and nothing is padded: <c>0.25 kg</c>, never <c>0.250</c>. All of it is
/// integer arithmetic under <see cref="CultureInfo.InvariantCulture"/>, because a separator that
/// followed the machine's culture would make one refusal read two ways on two laptops, and a
/// kernel sentence is part of what a replay compares.
/// </para>
/// </summary>
public static class ItemQuantity
{
    /// <summary>
    /// The quantity with every digit it needs: <c>8,000 kg</c>, <c>×0.25</c>, <c>-×300</c>. The
    /// sign leads the whole reading, before the count's multiplication sign, so a negative count is
    /// not mistaken for a negative multiplier.
    /// </summary>
    public static string Format(ItemDefinition item, long milliUnits) =>
        Write(item.Unit, milliUnits, wholeOnly: false);

    /// <summary>
    /// <see cref="Format"/> without the fraction once there is a whole unit to read, truncated
    /// toward zero: <c>6,199 kg</c> for 6,199.6. For a sentence that sits in a feed, where a
    /// stock of thousands of kilograms is not made clearer by the grams. Below one whole unit the
    /// fraction is all there is, and dropping it would write a real quantity as <c>0 kg</c>.
    /// </summary>
    public static string Short(ItemDefinition item, long milliUnits) =>
        Write(item.Unit, milliUnits, wholeOnly: Math.Abs(milliUnits / Units.MilliPerUnit) >= 1);

    /// <summary>
    /// A weight that is no one item's, with every digit, as <see cref="Format"/> writes it: <c>200 kg</c>, <c>248.75 kg</c>.
    /// Every digit because it is the difference of amounts written beside it, and a shortened one would not add up. What a recipe loses
    /// (<see cref="RecipeLoss"/>) is weighed matter that is no longer any item, and naming an input to borrow its unit
    /// would make the sentence's arithmetic depend on which input happened to come first.
    /// </summary>
    public static string Kilograms(long milliKilograms) =>
        Write(ItemUnit.Kilogram, milliKilograms, wholeOnly: false);

    /// <summary>
    /// How much of an amount is made: <c>16/20</c>, <c>250/1,000 kg</c>. The unit is said once and a count wears no sign, because
    /// two of either in one short reading are noise.
    /// </summary>
    public static string OutOf(ItemDefinition item, long made, long asked) =>
        $"{Digits(made)}/{Plain(item, asked)}";

    /// <summary>A quantity with its unit and no sign, for a line whose words already say it is a count: <c>16</c>, <c>50 kg</c>.</summary>
    public static string Plain(ItemDefinition item, long milliUnits) => item.Unit == ItemUnit.Kilogram ? $"{Digits(milliUnits)} kg" : Digits(milliUnits);

    private static string Write(ItemUnit unit, long milliUnits, bool wholeOnly)
    {
        // Both parts of a negative quantity are negative, so they are negated singly: negating the
        // quantity would overflow at long.MinValue, and a quotient of zero has no sign of its own.
        var negative = milliUnits < 0;
        var whole = milliUnits / Units.MilliPerUnit;
        var fraction = milliUnits % Units.MilliPerUnit;
        if (negative)
        {
            whole = -whole;
            fraction = -fraction;
        }

        var digits = Digits(whole, wholeOnly ? 0 : fraction);
        var sign = negative ? "-" : string.Empty;
        return unit == ItemUnit.Kilogram ? $"{sign}{digits} kg" : $"{sign}×{digits}";
    }

    /// <summary>
    /// The digits of a quantity that is not negative, for a line that says its unit once for several of them (a trip's
    /// report, <see cref="RunNote"/>).
    /// </summary>
    public static string Digits(long milliUnits) => Digits(milliUnits / Units.MilliPerUnit, milliUnits % Units.MilliPerUnit);

    private static string Digits(long whole, long fraction)
    {
        var digits = whole.ToString("N0", CultureInfo.InvariantCulture);
        return fraction == 0 ? digits : $"{digits}.{fraction.ToString("000", CultureInfo.InvariantCulture).TrimEnd('0')}";
    }
}
